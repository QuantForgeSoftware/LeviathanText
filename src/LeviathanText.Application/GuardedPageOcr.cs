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
    string Name, int Lines, double MeanConfidence, double SumConfidence, int Glyphs, bool Evaluated);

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
        int GlyphCount = 0);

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

    /// <summary>Build candidates, recognize each with the loaded model and select deterministically.</summary>
    public static GuardedPageOcrResult Select(
        SKBitmap page,
        IOcrLineModel model,
        TargetLeafReadingOrder? layoutOptions = null)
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
        bool skipAlternates = primaryChoice.Reason.Contains("primary-block", StringComparison.Ordinal) ||
                              primary.MeanConfidence >= PrimaryMeanConfidenceSkipThreshold;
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
            candidate.Lines is not null)).ToArray();
        return new GuardedPageOcrResult(chosen.Lines!, chosen.Layout, chosen.Name, reason,
            primaryChoice.Reason, ConfidenceGainThreshold, RepairConfidenceGainThreshold, info, chosen.Batch!);
    }
}
