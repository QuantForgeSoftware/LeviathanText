using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Imaging;
using LeviathanText.Layout;
using LeviathanText.Recognition;
using SkiaSharp;

namespace LeviathanText.Application;

/// <summary>One recognized line and the exact crop checksum used for selection and persistence.</summary>
public sealed record GuardedOcrLine(
    int Left, int Top, int Right, int Bottom, string Text,
    IReadOnlyList<GraphemeConfidence> Confidence, string CropSha256);

/// <summary>Evaluated candidate summary recorded in the recovery selection receipt.</summary>
public sealed record GuardedOcrCandidateInfo(
    string Name, int Lines, double MeanConfidence, double SumConfidence, int Glyphs, bool Evaluated,
    string SkipReason = "");

/// <summary>Selected guarded page reading plus its deterministic receipt data.</summary>
public sealed record GuardedPageOcrResult(
    IReadOnlyList<GuardedOcrLine> Lines,
    LayoutResult ChosenLayout,
    string Chosen,
    string Reason,
    string PrimaryReason,
    double ConfidenceGainThreshold,
    double RepairConfidenceGainThreshold,
    IReadOnlyList<GuardedOcrCandidateInfo> Candidates,
    IOcrLineBatch Batch);

/// <summary>
/// Shared source-guarded candidate generation and raw-model confidence comparison for
/// both standalone image OCR and project recognition. No transcription, reference row
/// count, folio ID or selectable test data enters the decision.
/// </summary>
public static class GuardedPageOcr
{
    public const double ConfidenceGainThreshold = .07;
    public const double RepairConfidenceGainThreshold = .04;
    public const double PrimaryMeanConfidenceSkipThreshold = .95;

    private sealed record Candidate(
        string Name,
        LayoutResult Layout,
        LineSlopeCropper.Correction? Slope,
        List<GuardedOcrLine>? Lines = null,
        IOcrLineBatch? Batch = null,
        int SelectedCount = 0,
        double MeanConfidence = 0,
        double SumConfidence = 0,
        int GlyphCount = 0,
        string SkipReason = "");

    private static List<GuardedOcrLine> Recognize(
        IOcrLineModel model, SKBitmap page, LayoutResult layout,
        LineSlopeCropper.Correction? slope, TargetLeafReadingOrder? layoutOptions,
        out IOcrLineBatch batch, out int selectedCount, out double meanConfidence,
        out double sumConfidence, out int glyphCount)
    {
        var selected = layoutOptions?.Apply(layout.Lines, page.Width, page.Height,
            line => new(line.Left, line.Top, line.Bottom)) ?? layout.Lines;
        selectedCount = selected.Count;
        batch = model.StartBatch();
        var entries = new List<GuardedOcrLine>();
        var cropHashes = new string[selected.Count];
        for (int index = 0; index < selected.Count; index++)
        {
            var line = selected[index];
            var points = new[]
            {
                new SKPoint(line.Left, line.Top), new SKPoint(line.Right, line.Top),
                new SKPoint(line.Right, line.Bottom), new SKPoint(line.Left, line.Bottom),
            };
            var tilted = slope is null ? null : LineSlopeCropper.TryExtract(page, points, slope);
            var extracted = tilted ?? LineCropper.Extract(page, points);
            try
            {
                cropHashes[index] = extracted.DerivativeChecksum.Digest;
                batch.Add(extracted.Bitmap);
            }
            finally
            {
                extracted.Bitmap.Dispose();
            }
        }
        var results = selected.Count == 0 ? [] : batch.Complete();
        double lineMeanSum = 0, confidenceSum = 0;
        int lineMeans = 0, glyphs = 0;
        for (int index = 0; index < results.Count; index++)
        {
            var result = results[index];
            var values = result.Graphemes.Where(g => !g.Confidence.IsNone)
                .Select(g => g.Confidence.Value).ToArray();
            if (values.Length > 0)
            {
                lineMeanSum += values.Average();
                confidenceSum += values.Sum();
                lineMeans++;
                glyphs += values.Length;
            }
            var line = selected[index];
            entries.Add(new GuardedOcrLine(line.Left, line.Top, line.Right, line.Bottom,
                result.Text, result.Graphemes, cropHashes[index]));
        }
        meanConfidence = lineMeans == 0 ? 0 : lineMeanSum / lineMeans;
        sumConfidence = confidenceSum;
        glyphCount = glyphs;
        return entries;
    }

    private static bool SameGeometry(LayoutResult first, LayoutResult second) =>
        first.Lines.Select(line => (line.Left, line.Top, line.Right, line.Bottom))
            .SequenceEqual(second.Lines.Select(line => (line.Left, line.Top, line.Right, line.Bottom)));

    /// <summary>Raw single-column layout with the established guarded writing-area isolation.</summary>
    public static LayoutResult DetectBaseline(SKBitmap page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var primary = ProjectionProfileLayout.Detect(page);
        if (BodyProfileLineRecovery.HorizontalWritingArea(page) is not { } area)
            return primary;
        using var isolated = new SKBitmap();
        if (!page.ExtractSubset(isolated, area))
            return primary;
        var candidate = ProjectionProfileLayout.Detect(isolated);
        if (candidate.Lines.Count == 0 ||
            primary.Lines.Count - candidate.Lines.Count >= 4 && candidate.Lines.Count < .85 * primary.Lines.Count)
            return primary;
        var shifted = candidate.Lines.Select(line => line with
        {
            Left = line.Left + area.Left,
            Right = line.Right + area.Left,
        }).ToArray();
        return candidate with
        {
            Lines = shifted,
            Method = $"{primary.Method}+{BodyProfileLineRecovery.WritingAreaIsolationMethod}",
        };
    }

    /// <summary>Geometric guarded choice used by segment OCR without model confidence comparison.</summary>
    public static LayoutResult DetectSegmentLayout(SKBitmap page, bool guardedRecovery = false)
    {
        var layout = DetectBaseline(page);
        if (!guardedRecovery)
            return layout;
        layout = GuardedLayoutChoice.FilterForegroundRows(page, layout);
        using var contrastPreview = LayoutContrast.HasSupportedPaperArea(page, out _)
            ? LayoutContrast.NormalizePreview(page) : null;
        var contrast = contrastPreview is null ? null
            : GuardedLayoutChoice.FilterForegroundRows(page, ProjectionProfileLayout.Detect(contrastPreview) with
            {
                Method = $"{nameof(ProjectionProfileLayout)}+{LayoutContrast.Method}"
            });
        var choice = GuardedLayoutChoice.Choose(page, layout, contrast,
            allowPaperGrid: true, allowContrast: contrast is not null);
        Console.Error.WriteLine($"layout recovery: {choice.Reason}");
        return choice.Layout;
    }

    /// <summary>Crop checksums for a candidate layout without invoking the model.</summary>
    private static string[] CropHashes(SKBitmap page, LayoutResult layout,
        LineSlopeCropper.Correction? slope, TargetLeafReadingOrder? layoutOptions)
    {
        var selected = layoutOptions?.Apply(layout.Lines, page.Width, page.Height,
            line => new(line.Left, line.Top, line.Bottom)) ?? layout.Lines;
        var hashes = new string[selected.Count];
        for (int index = 0; index < selected.Count; index++)
        {
            var line = selected[index];
            var points = new[]
            {
                new SKPoint(line.Left, line.Top), new SKPoint(line.Right, line.Top),
                new SKPoint(line.Right, line.Bottom), new SKPoint(line.Left, line.Bottom),
            };
            var tilted = slope is null ? null : LineSlopeCropper.TryExtract(page, points, slope);
            var extracted = tilted ?? LineCropper.Extract(page, points);
            try { hashes[index] = extracted.DerivativeChecksum.Digest; }
            finally { extracted.Bitmap.Dispose(); }
        }
        return hashes;
    }

    /// <summary>Build candidates, recognize each with the loaded model and select deterministically.</summary>
    /// <param name="compareAllLayouts">Opt-in: evaluate every eligible alternate even when the
    /// primary mean confidence is high. The primary-block restriction and gain thresholds are
    /// preserved either way.</param>
    /// <param name="tallBoxTrigger">Opt-in cheaper alternative to compare-all: evaluate alternates
    /// only when the primary layout shows suspicious geometry (an unusually tall row, an empty
    /// band, or a short row clipped at a page edge); otherwise skip with a logged reason.</param>
    /// <param name="rowRepair">Opt-in: when a non-primary candidate wins, replace only the
    /// primary rows whose geometry is suspicious (tall rows split by the candidate, empty bands
    /// the candidate fills, clipped end rows) with the candidate's ink-supported rows, then
    /// recognize the merged layout. All other primary rows are kept.</param>
    public static GuardedPageOcrResult Select(
        SKBitmap page,
        IOcrLineModel model,
        TargetLeafReadingOrder? layoutOptions = null,
        bool compareAllLayouts = false,
        bool tallBoxTrigger = false,
        bool rowRepair = false,
        bool splitMergedLines = true)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(model);
        var baseline = GuardedLayoutChoice.FilterForegroundRows(page, DetectBaseline(page));
        using var contrastPreview = LayoutContrast.HasSupportedPaperArea(page, out _)
            ? LayoutContrast.NormalizePreview(page) : null;
        var contrastLayout = contrastPreview is null ? null
            : GuardedLayoutChoice.FilterForegroundRows(page, ProjectionProfileLayout.Detect(contrastPreview) with
            {
                Method = $"{nameof(ProjectionProfileLayout)}+{LayoutContrast.Method}"
            });
        var primaryChoice = GuardedLayoutChoice.Choose(page, baseline, contrastLayout,
            allowPaperGrid: true, allowContrast: contrastLayout is not null,
            unavailableReason: contrastLayout is null ? "contrast-unavailable-low-paper-support" : null);
        var candidates = new List<Candidate>
        {
            new("guarded-primary", primaryChoice.Layout, null),
        };
        if (primaryChoice.Changed && !SameGeometry(primaryChoice.Layout, baseline))
            candidates.Add(new("original", baseline, null));
        var baselineRectangles = baseline.Lines
            .Select(line => new SKRectI(line.Left, line.Top, line.Right, line.Bottom)).ToArray();
        if (BodyProfileLineRecovery.ProposeSlopedRun(page, baselineRectangles) is { } sloped)
        {
            var slopedLayout = GuardedLayoutChoice.FilterForegroundRows(page,
                GuardedLayoutChoice.ApplySlopedRun(baseline, sloped));
            if (!candidates.Any(candidate => SameGeometry(candidate.Layout, slopedLayout)))
                candidates.Add(new("sloped-body", slopedLayout, sloped.Correction));
        }
        var repaired = BodyProfileLineRecovery.RepairRowGaps(page, primaryChoice.Layout);
        if (!ReferenceEquals(repaired, primaryChoice.Layout) &&
            !candidates.Any(candidate => SameGeometry(candidate.Layout, repaired)))
            candidates.Add(new("gap-repair", repaired, null));
        if (contrastLayout is not null)
        {
            if (!candidates.Any(candidate => SameGeometry(candidate.Layout, contrastLayout)))
                candidates.Add(new("contrast", contrastLayout, null));
            if (contrastPreview is not null)
            {
                var rectangles = contrastLayout.Lines
                    .Select(line => new SKRectI(line.Left, line.Top, line.Right, line.Bottom)).ToArray();
                var grid = BodyProfileLineRecovery.ProposePaperSupportedGrid(contrastPreview, rectangles, out string gridReason);
                if (grid is not null)
                    candidates.Add(new($"contrast-grid:{gridReason}", GuardedLayoutChoice.ApplyPaperGrid(contrastLayout, grid), grid.Correction));
            }
        }

        var primary = candidates[0];
        primary = primary with
        {
            Lines = Recognize(model, page, primary.Layout, primary.Slope, layoutOptions,
                out var primaryBatch, out int primarySelected, out double primaryMean,
                out double primarySum, out int primaryGlyphs),
            Batch = primaryBatch, SelectedCount = primarySelected,
            MeanConfidence = primaryMean, SumConfidence = primarySum, GlyphCount = primaryGlyphs
        };
        candidates[0] = primary;
        var chosen = primary;
        bool primaryBlocked = primaryChoice.Reason.Contains("primary-block", StringComparison.Ordinal);
        bool tallTriggered = tallBoxTrigger && HasSuspiciousGeometry(primary.Layout, page.Height);
        bool meanShortcut = !compareAllLayouts && !tallTriggered && primary.MeanConfidence >= PrimaryMeanConfidenceSkipThreshold;
        bool triggerClear = tallBoxTrigger && !compareAllLayouts && !tallTriggered;
        bool skipAlternates = primaryBlocked || meanShortcut || triggerClear;
        string skipReason = primaryBlocked ? "primary-block"
            : meanShortcut ? "primary-mean-confidence-skip"
            : triggerClear ? "tall-box-trigger-clear" : "";
        if (skipAlternates)
        {
            for (int i = 1; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                var hashes = CropHashes(page, candidate.Layout, candidate.Slope, layoutOptions);
                var rects = candidate.Layout.Lines;
                string geometry = rects.Count == 0 ? "empty"
                    : $"{rects.Min(l => l.Left)},{rects.Min(l => l.Top)},{rects.Max(l => l.Right)},{rects.Max(l => l.Bottom)}"
                      + $" first=({rects[0].Left},{rects[0].Top},{rects[0].Right},{rects[0].Bottom})"
                      + $" last=({rects[^1].Left},{rects[^1].Top},{rects[^1].Right},{rects[^1].Bottom})";
                string hashSummary = hashes.Length == 0 ? "none"
                    : hashes.Length == 1 ? hashes[0]
                    : $"{hashes[0]}..{hashes[^1]} ({hashes.Length} crops)";
                Console.Error.WriteLine(
                    $"layout recovery: skipped candidate {candidate.Name} ({skipReason}); lines={rects.Count}; geometry={geometry}; cropSha256={hashSummary}");
                candidates[i] = candidate with { SkipReason = skipReason };
            }
        }
        else if (compareAllLayouts)
        {
            Console.Error.WriteLine(
                $"layout recovery: compare-all-layouts enabled; evaluating {candidates.Count - 1} alternate(s)");
        }
        else if (tallTriggered)
        {
            Console.Error.WriteLine(
                $"layout recovery: tall-box trigger fired; evaluating {candidates.Count - 1} alternate(s)");
        }
        double gain = ConfidenceGainThreshold * primary.SumConfidence;
        double repairGain = RepairConfidenceGainThreshold * primary.SumConfidence;
        if (!skipAlternates)
        {
            for (int i = 1; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                candidate = candidate with
                {
                    Lines = Recognize(model, page, candidate.Layout, candidate.Slope, layoutOptions,
                        out var candidateBatch, out int candidateSelected, out double candidateMean,
                        out double candidateSum, out int candidateGlyphs),
                    Batch = candidateBatch, SelectedCount = candidateSelected,
                    MeanConfidence = candidateMean, SumConfidence = candidateSum, GlyphCount = candidateGlyphs
                };
                candidates[i] = candidate;
                double required = candidate.Name is "gap-repair" or "sloped-body" ? repairGain : gain;
                if (candidate.SumConfidence > chosen.SumConfidence + required)
                    chosen = candidate;
            }
        }
        string reason = chosen.Name == "guarded-primary"
            ? $"kept-primary:{primaryChoice.Reason}"
            : $"selected:{chosen.Name}";
        Console.Error.WriteLine($"layout recovery: {reason} (confidence sum {primary.SumConfidence:0.0}->{chosen.SumConfidence:0.0}, mean {primary.MeanConfidence:0.000}->{chosen.MeanConfidence:0.000})");
        var info = candidates.Select(candidate => new GuardedOcrCandidateInfo(
            candidate.Name,
            candidate.Lines is null ? candidate.Layout.Lines.Count : candidate.SelectedCount,
            candidate.MeanConfidence, candidate.SumConfidence, candidate.GlyphCount,
            candidate.Lines is not null, candidate.SkipReason)).ToArray();
        if (rowRepair && !ReferenceEquals(chosen, primary) && chosen.Lines is not null)
        {
            var primaryRects = primary.Layout.Lines
                .Select(line => new SKRectI(line.Left, line.Top, line.Right, line.Bottom)).ToArray();
            var (merged, fromCandidate) = RepairRowsWithProvenance(primary.Layout, chosen.Layout,
                rect => ForegroundRowSupport.SupportsExtension(page, primaryRects, rect));
            if (!SameGeometry(merged, primary.Layout))
            {
                Console.Error.WriteLine(
                    $"layout recovery: row-repair merged {merged.Lines.Count - primary.Layout.Lines.Count:+#;-#;0} row(s) into primary from {chosen.Name}");
                List<GuardedOcrLine> repairedLines;
                IOcrLineBatch repairedBatch;
                double repairedSum;
                if (chosen.Slope is not null && layoutOptions is null
                    && fromCandidate.Any(flag => flag) && fromCandidate.Any(flag => !flag))
                {
                    // Candidate rows were proven extractable under the candidate slope;
                    // primary rows may lie outside its source band, so recognize the
                    // two provenances separately and interleave in merged order.
                    var candidateRows = merged with
                    { Lines = merged.Lines.Where((_, index) => fromCandidate[index]).ToArray() };
                    var primaryRows = merged with
                    { Lines = merged.Lines.Where((_, index) => !fromCandidate[index]).ToArray() };
                    var candidateLines = Recognize(model, page, candidateRows, chosen.Slope, null,
                        out var candidateBatch, out _, out _, out repairedSum, out _);
                    var primaryLines = Recognize(model, page, primaryRows, null, null,
                        out var primaryRowsBatch, out _, out _, out double primaryRowsSum, out _);
                    repairedLines = new List<GuardedOcrLine>(merged.Lines.Count);
                    int candidateIndex = 0, primaryIndex = 0;
                    for (int index = 0; index < merged.Lines.Count; index++)
                        repairedLines.Add(fromCandidate[index]
                            ? candidateLines[candidateIndex++] : primaryLines[primaryIndex++]);
                    repairedSum += primaryRowsSum;
                    repairedBatch = candidateBatch;
                }
                else
                {
                    repairedLines = Recognize(model, page, merged,
                        layoutOptions is null ? chosen.Slope : null, layoutOptions,
                        out repairedBatch, out _, out _, out repairedSum, out _);
                }
                // Adopt the merged layout only when it beats the winning candidate
                // by the same gain threshold used for candidate selection; otherwise
                // keep the candidate, so repair can never regress the guarded choice.
                double repairRequired = chosen.Name is "gap-repair" or "sloped-body"
                    ? RepairConfidenceGainThreshold : ConfidenceGainThreshold;
                if (repairedSum > chosen.SumConfidence + repairRequired)
                    return Finish(repairedLines, merged, reason + ";row-repair", repairedBatch);
                Console.Error.WriteLine(
                    $"layout recovery: row-repair rejected (merged confidence sum {repairedSum:0.0} vs {chosen.Name} {chosen.SumConfidence:0.0} + required {repairRequired:0.0}); keeping {chosen.Name}");
            }
        }
        return Finish(chosen.Lines!, chosen.Layout, reason, chosen.Batch!);

        GuardedPageOcrResult Finish(List<GuardedOcrLine> lines, LayoutResult layout, string why, IOcrLineBatch batch)
        {
            var result = new GuardedPageOcrResult(lines, layout, chosen.Name, why,
                primaryChoice.Reason, ConfidenceGainThreshold, RepairConfidenceGainThreshold, info, batch);
            return splitMergedLines && layoutOptions is null && !primaryBlocked
                ? MergedLineRecognition.Apply(page, model, result)
                : result;
        }
    }

    private static double MedianHeight(LayoutResult layout)
    {
        var heights = layout.Lines.Select(line => line.Height).OrderBy(value => value).ToArray();
        int middle = heights.Length / 2;
        return heights.Length % 2 == 1 ? heights[middle] : .5 * (heights[middle - 1] + heights[middle]);
    }

    /// <summary>
    /// Whether the primary layout's geometry alone justifies evaluating alternates: an
    /// unusually tall row, an empty band between rows, or a short row clipped at a page
    /// edge. Pure geometry; no reference text, folio ID or expected row count enters.
    /// </summary>
    internal static bool HasSuspiciousGeometry(LayoutResult layout, int pageHeight)
    {
        if (layout.Lines.Count < 3) return false;
        double median = MedianHeight(layout);
        if (median <= 0) return false;
        if (layout.Lines.Any(line => line.Height > 1.6 * median)) return true;
        for (int i = 1; i < layout.Lines.Count; i++)
            if (layout.Lines[i].Top - layout.Lines[i - 1].Bottom > 1.8 * median) return true;
        var first = layout.Lines[0];
        if (first.Top <= 2 && first.Height < .8 * median) return true;
        var last = layout.Lines[^1];
        return last.Bottom >= pageHeight - 2 && last.Height < .8 * median;
    }

    private static int Overlap(int topA, int bottomA, int topB, int bottomB) =>
        Math.Max(0, Math.Min(bottomA, bottomB) - Math.Max(topA, topB));

    private static double UnionCoverage(IReadOnlyList<DetectedLine> parts, int top, int bottom)
    {
        var intervals = parts.Select(part => (Math.Max(top, part.Top), Math.Min(bottom, part.Bottom)))
            .Where(interval => interval.Item2 > interval.Item1)
            .OrderBy(interval => interval.Item1).ToList();
        int covered = 0, currentTop = 0, currentBottom = 0;
        bool open = false;
        foreach (var (start, end) in intervals)
        {
            if (!open || start > currentBottom)
            {
                if (open) covered += currentBottom - currentTop;
                currentTop = start; currentBottom = end; open = true;
            }
            else if (end > currentBottom) currentBottom = end;
        }
        if (open) covered += currentBottom - currentTop;
        return covered;
    }

    /// <summary>
    /// Merge a winning candidate's rows into the primary layout, replacing only affected
    /// rows: tall primary rows split into at least two candidate rows covering at least
    /// 80% of their height, empty bands the candidate fills with a single row, and short
    /// clipped end rows the candidate replaces with a normal-height row. Every adopted row
    /// must carry ink support (<paramref name="inkSupported"/>); ambiguous rows keep the
    /// primary reading. Returns the primary layout unchanged when nothing is adopted.
    /// </summary>
    internal static LayoutResult RepairRowsFromCandidate(
        LayoutResult primary, LayoutResult candidate, Func<SKRectI, bool> inkSupported) =>
        RepairRowsWithProvenance(primary, candidate, inkSupported).Merged;

    internal static (LayoutResult Merged, IReadOnlyList<bool> FromCandidate)
        RepairRowsWithProvenance(
            LayoutResult primary, LayoutResult candidate, Func<SKRectI, bool> inkSupported)
    {
        ArgumentNullException.ThrowIfNull(primary);
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(inkSupported);
        var noChange = (primary, new bool[primary.Lines.Count]);
        if (primary.Lines.Count < 3 || candidate.Lines.Count < 2) return noChange;
        double median = MedianHeight(primary);
        if (median <= 0) return noChange;
        var candidates = candidate.Lines.OrderBy(line => line.Top).ToArray();
        SKRectI Rect(DetectedLine line) => new(line.Left, line.Top, line.Right, line.Bottom);
        void Add(IList<DetectedLine> rows, IList<bool> flags, DetectedLine line, bool fromCandidate)
        {
            rows.Add(line);
            flags.Add(fromCandidate);
        }
        var merged = new List<DetectedLine>();
        var fromCandidate = new List<bool>();
        for (int i = 0; i < primary.Lines.Count; i++)
        {
            var row = primary.Lines[i];
            if (i > 0)
            {
                int previousBottom = primary.Lines[i - 1].Bottom;
                if (row.Top - previousBottom > 1.8 * median)
                {
                    foreach (var fill in candidates.Where(fill =>
                        fill.Top >= previousBottom && fill.Bottom <= row.Top
                        && fill.Height >= .6 * median && fill.Height <= 1.4 * median
                        && inkSupported(Rect(fill))))
                        Add(merged, fromCandidate, fill, true);
                }
            }
            if (row.Height > 1.6 * median)
            {
                var subs = candidates.Where(sub =>
                    Overlap(sub.Top, sub.Bottom, row.Top, row.Bottom) >= .5 * sub.Height
                    && (sub.Top + sub.Bottom) / 2.0 >= row.Top
                    && (sub.Top + sub.Bottom) / 2.0 <= row.Bottom
                    && sub.Height >= .45 * median && sub.Height <= 1.35 * median).ToArray();
                if (subs.Length >= 2 && UnionCoverage(subs, row.Top, row.Bottom) >= .8 * row.Height
                    && subs.All(sub => inkSupported(Rect(sub))))
                    foreach (var sub in subs.OrderBy(sub => sub.Top))
                        Add(merged, fromCandidate, sub, true);
                else
                    Add(merged, fromCandidate, row, false);
            }
            else if ((i == 0 || i == primary.Lines.Count - 1) && row.Height < .6 * median)
            {
                var replacement = candidates
                    .Where(alt => Overlap(alt.Top, alt.Bottom, row.Top, row.Bottom) >= .6 * row.Height
                        && alt.Height >= .8 * median && alt.Height <= 1.35 * median
                        && inkSupported(Rect(alt)))
                    .OrderByDescending(alt => alt.Height).FirstOrDefault();
                if (replacement is not null)
                    Add(merged, fromCandidate, replacement, true);
                else
                    Add(merged, fromCandidate, row, false);
            }
            else
            {
                Add(merged, fromCandidate, row, false);
            }
        }
        if (merged.Count == primary.Lines.Count
            && merged.Zip(primary.Lines).All(pair => Rect(pair.First) == Rect(pair.Second)))
            return noChange;
        var renumbered = merged.Select((line, index) => line with { OrderIndex = index }).ToArray();
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{primary.ParametersHash}:row-repair-v1:" +
            string.Join(",", renumbered.Select(line => $"{line.Left},{line.Top},{line.Right},{line.Bottom}")))));
        return (primary with { Lines = renumbered, Method = primary.Method + "+row-repair-v1", ParametersHash = hash },
            fromCandidate.ToArray());
    }
}
