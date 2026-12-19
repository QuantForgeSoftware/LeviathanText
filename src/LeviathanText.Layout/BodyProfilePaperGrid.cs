using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Layout;

public static partial class BodyProfileLineRecovery
{
    public const string PaperGridMethod = "paper-supported-body-grid-v1";

    /// <summary>Suggests a replacement body only when writing on the paper supports recovering missed rows.</summary>
    public static SlopedRun? ProposePaperSupportedGrid(SKBitmap page, IReadOnlyList<SKRectI> existing) =>
        ProposePaperSupportedGrid(page, existing, out _);

    public static SlopedRun? ProposePaperSupportedGrid(SKBitmap page, IReadOnlyList<SKRectI> existing, out string reason)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(existing);
        reason = "unsupported-frame";
        if (page.Width <= 0 || page.Height <= 0 || existing.Count < 12 ||
            existing.Any(box => box.Left < 0 || box.Top < 0 || box.Right > page.Width ||
                box.Bottom > page.Height || box.Width <= 0 || box.Height <= 0))
            return null;

        double scale = ProfileWidth / (double)page.Width;
        double scaledHeight = page.Height * scale;
        if (scaledHeight < 350 || scaledHeight > 2300)
            return null;
        int height = Round(scaledHeight);
        if (ResizeLuminance(page, ProfileWidth, height) is not { } luminance)
            return null;

        int top = Math.Max(Round(.11 * height), Round(existing.Min(b => b.Top) * scale - .145 * height));
        int fullBottom = Round(.91 * height);
        int boundedBottom = Math.Min(fullBottom, Round(existing.Max(b => b.Bottom) * scale + .115 * height));
        var (positions, stripes, columnInk) = PaperGridStripes(luminance, height, top, fullBottom);
        var parallel = PaperGridParallelWriting(columnInk);
        if (parallel.Found && parallel.Span is null)
        {
            reason = "parallel-writing-detected";
            return null;
        }
        var span = parallel.Span;
        reason = "no-supported-paper-grid";
        // A longer search must not refit an already supported body against a facing
        // leaf, or discard it when unrelated ink makes the longer fit fail.
        if (FitPaperGrid(page, existing, scale, height, top, boundedBottom, positions, stripes, span) is { } bounded)
        {
            reason = span is null ? "supported-paper-grid" : "supported-paper-grid-primary-block";
            return ExtendPaperGrid(page, bounded, scale, fullBottom, existing.Count);
        }
        if (boundedBottom == fullBottom)
            return null;
        var fallback = FitPaperGrid(page, existing, scale, height, top, fullBottom, positions, stripes, span)?.Run;
        if (fallback is not null)
            reason = span is null ? "supported-paper-grid" : "supported-paper-grid-primary-block";
        return fallback;
    }

    internal sealed record PaperGridFit(SlopedRun Run, int[] Centers, double[] Profile,
        int[] Core, double[][] Aligned, int Pitch, double Contrast, double Slope,
        double Anchor, (int Left, int Right) Edges);

    private static PaperGridFit? FitPaperGrid(SKBitmap page, IReadOnlyList<SKRectI> existing,
        double scale, int height, int top, int bottom, int[] positions, double[][] stripes,
        (int Left, int Right)? activeSpan = null, bool sourceGeometry = false, bool isolatedRecount = false)
    {
        if (bottom - top < .45 * height)
            return null;

        double anchor = activeSpan is { } span ? (span.Left + span.Right - 1) / 2.0 : (ProfileWidth - 1) / 2.0;
        int[] core;
        if (activeSpan is { } active)
        {
            var candidates = positions.Select((x, i) => (x, i))
                .Where(item => item.x >= active.Left && item.x <= active.Right).ToArray();
            if (candidates.Length == 0)
                return null;
            var energy = candidates.Select(item => stripes[item.i].AsSpan(top, bottom - top).ToArray().Sum()).ToArray();
            double strongest = energy.Max();
            core = candidates.Where((_, index) => energy[index] >= .28 * strongest)
                .Select(item => item.i).ToArray();
            if (core.Length < 2)
                return null;
        }
        else
        {
            core = positions.Select((x, i) => (x, i))
                .Where(item => item.x >= .30 * ProfileWidth && item.x <= .70 * ProfileWidth)
                .Select(item => item.i).ToArray();
            if (core.Length < 3)
                return null;
        }
        var common = new double[height];
        double slope = 0, bestEnergy = -1;
        // Search a bounded range in both directions, preferring the smaller shift on a tie.
        for (int step = -30; step <= 30; step++)
        {
            double candidate = step * .003;
            FillPaperGridCore(stripes, positions, core, anchor, candidate, common);
            var smooth = Smooth(common, 4);
            double energy = 0;
            for (int y = top; y < bottom; y++)
            {
                double residual = common[y] - smooth[y];
                energy += residual * residual;
            }
            if (energy > bestEnergy || energy == bestEnergy && Math.Abs(candidate) < Math.Abs(slope))
                (slope, bestEnergy) = (candidate, energy);
        }
        if (Math.Abs(slope) >= .089)
            return null;

        FillPaperGridCore(stripes, positions, core, anchor, slope, common);
        double preferredPitch = 1.35 * SlopedMedian(existing.Select(b => b.Height)) * scale;
        if (PaperGridPitch(common, top, bottom, preferredPitch) is not { } pitch ||
            Math.Abs(slope) * ProfileWidth > 2.7 * pitch || !PaperGridHasGap(existing, pitch / scale))
            return null;

        var central = common[top..bottom];
        Array.Sort(central);
        double contrast = SlopedQuantile(central, .93) - SlopedQuantile(central, .18);
        if (contrast < .012)
            return null;

        var aligned = new double[stripes.Length][];
        for (int i = 0; i < stripes.Length; i++)
        {
            var stripe = aligned[i] = new double[height];
            double offset = slope * (positions[i] - anchor);
            for (int y = 0; y < height; y++)
                stripe[y] = PaperGridInterpolate(stripes[i], y + offset);
        }
        var centers = PaperGridRows(common, core, aligned, top, bottom, pitch, contrast);
        // Several sub-half-pitch strips can inflate a broken detector's raw count.
        // Only the source-polygon repair may discount this fragmented geometry;
        // the legacy rectangular recovery keeps its original count contract.
        int fragments = sourceGeometry ? existing.Count(r => r.Height * scale < .50 * pitch) : 0;
        int supportedExisting = fragments >= 3 ? existing.Count - fragments : existing.Count;
        bool recount = isolatedRecount && centers.Length < supportedExisting + 2;
        if (centers.Length < (recount ? .80 * existing.Count : supportedExisting + 2) || centers.Length > 1.85 * existing.Count ||
            centers[^1] - centers[0] < .45 * height)
            return null;

        var edges = activeSpan is { } restricted
            ? RestrictedPaperGridBounds(restricted, pitch)
            : PaperGridHorizontalBounds(positions, aligned, centers, anchor, pitch, contrast);
        if (edges.Right - edges.Left < (activeSpan is null ? .46 * ProfileWidth : .20 * ProfileWidth) ||
            recount && Math.Abs(slope) * (edges.Right - edges.Left) < .75 * pitch)
            return null;
        var run = BuildPaperGrid(page, scale, centers, common, pitch, slope, anchor, edges, sourceGeometry);
        return run is null ? null : new(run, centers, common, core, aligned, pitch, contrast, slope, anchor, edges);
    }

    internal static SlopedRun ExtendPaperGrid(SKBitmap page, PaperGridFit fitted, double scale,
        int bottom, int existingCount)
    {
        int pitch = fitted.Pitch;
        int top = fitted.Centers[^2] - Round(.49 * pitch);
        var candidates = PaperGridSupportedRows(fitted.Profile, fitted.Core, fitted.Aligned,
            top, bottom, pitch, fitted.Contrast);
        var centers = fitted.Centers.ToList();
        foreach (int candidate in candidates)
        {
            int gap = candidate - centers[^1];
            if (gap < .60 * pitch)
                continue;
            if (gap > 1.42 * pitch)
                break;
            centers.Add(candidate);
        }
        if (centers.Count == fitted.Centers.Length || centers.Count > 1.85 * existingCount)
            return fitted.Run;

        var extended = BuildPaperGrid(page, scale, centers.ToArray(), fitted.Profile, pitch,
            fitted.Slope, fitted.Anchor, fitted.Edges);
        if (extended is null)
            return fitted.Run;

        var rows = fitted.Run.Lines.ToList();
        foreach (var candidate in extended.Lines.Skip(fitted.Centers.Length))
        {
            // Keep the old terminal rectangle too: rebuilding its lower cut would
            // change its padded pixels even when every center remained unchanged.
            var row = candidate with { Top = Math.Max(candidate.Top, rows[^1].Bottom) };
            if (row.Height * scale < .5 * pitch)
                return fitted.Run;
            var probe = new SKRectI(Math.Max(0, row.Left), Math.Max(0, candidate.Top),
                Math.Min(page.Width, row.Right), Math.Min(page.Height, candidate.Bottom));
            if (!ForegroundRowSupport.SupportsExtension(page, fitted.Run.Lines, probe))
                break;
            rows.Add(row);
        }
        var band = fitted.Run.Correction.SourceBand;
        var correction = fitted.Run.Correction with
        {
            SourceBand = band with { Bottom = Math.Max(band.Bottom, extended.Correction.SourceBand.Bottom) },
        };
        foreach (var row in rows)
        {
            try
            {
                LineSlopeCropper.Validate(page.Width, page.Height,
                    [new(row.Left, row.Top), new(row.Right, row.Top), new(row.Right, row.Bottom), new(row.Left, row.Bottom)],
                    correction);
            }
            catch (ArgumentException) { return fitted.Run; }
        }
        return new(rows.ToArray(), correction);
    }

    private static (int[] Positions, double[][] Profiles, double[] ColumnInk) PaperGridStripes(
        byte[] luminance, int height, int top, int bottom)
    {
        var smooth = BlurPaperGrid(luminance, height, 3, 1.35);
        var paper = BlurPaperGrid(luminance, height, 12, 7);
        int left = Round(.11 * ProfileWidth), right = Round(.89 * ProfileWidth);
        int radius = Math.Max(4, Round(.022 * ProfileWidth));
        var positions = new List<int>();
        var stripes = new List<double[]>();
        for (int x = left + radius; x <= right - radius; x += 2 * radius)
        {
            var values = new double[height];
            for (int y = 0; y < height; y++)
            {
                int offset = y * ProfileWidth;
                for (int col = x - radius; col < x + radius; col++)
                {
                    int index = offset + col;
                    if (paper[index] >= .45)
                        values[y] += Math.Clamp(smooth[index] - luminance[index] / 255.0 - .035, 0, .30);
                }
                values[y] /= 2 * radius;
            }
            positions.Add(x);
            stripes.Add(Smooth(values, 1.25));
        }
        var columnInk = PaperGridColumnInk(luminance, height, top, bottom, smooth, paper);
        return (positions.ToArray(), stripes.ToArray(), columnInk);
    }

    private static double[] PaperGridColumnInk(byte[] luminance, int height, int top, int bottom,
        double[] smooth, double[] paper)
    {
        int left = Round(.07 * ProfileWidth), right = Round(.93 * ProfileWidth);
        var columnInk = new double[ProfileWidth];
        int first = Math.Max(0, top), last = Math.Min(height, bottom);
        for (int y = first; y < last; y++)
        {
            int offset = y * ProfileWidth;
            for (int x = left; x < right; x++)
            {
                int index = offset + x;
                if (paper[index] >= .45)
                    columnInk[x] += Math.Clamp(smooth[index] - luminance[index] / 255.0 - .035, 0, .30);
            }
        }
        for (int x = 0; x < columnInk.Length; x++)
            columnInk[x] /= Math.Max(1, last - first);
        return columnInk;
    }

    private sealed record ParallelWritingDecision(bool Found, (int Left, int Right)? Span, int ColumnCount);

    private static ParallelWritingDecision PaperGridParallelWriting(double[] columnInk)
    {
        var smooth = Smooth(columnInk, 3.0);
        int left = Round(.07 * ProfileWidth), right = Round(.93 * ProfileWidth);
        double peak = 0;
        for (int x = left; x < right; x++)
            peak = Math.Max(peak, smooth[x]);
        if (peak <= 0)
            return new(false, null, 0);
        double threshold = .20 * peak;
        var runs = new List<(int Left, int Right, double Mean)>();
        int start = -1;
        for (int x = left; x <= right; x++)
        {
            bool ink = x < right && smooth[x] >= threshold;
            if (ink && start < 0)
                start = x;
            if (!ink && start >= 0)
            {
                int end = x - 1;
                double sum = 0;
                for (int i = start; i <= end; i++)
                    sum += smooth[i];
                runs.Add((start, end, sum / (end - start + 1)));
                start = -1;
            }
        }
        int minimumGap = Round(.022 * ProfileWidth);
        int minimumWidth = Round(.030 * ProfileWidth);
        var merged = new List<(int Left, int Right, double Mean)>();
        foreach (var run in runs)
        {
            if (merged.Count > 0 && run.Left - merged[^1].Right - 1 < minimumGap)
            {
                var prior = merged[^1];
                double total = prior.Mean * (prior.Right - prior.Left + 1) + run.Mean * (run.Right - run.Left + 1);
                int width = run.Right - prior.Left + 1;
                merged[^1] = (prior.Left, run.Right, total / width);
            }
            else
            {
                merged.Add(run);
            }
        }
        merged = merged.Where(run => run.Right - run.Left + 1 >= minimumWidth).ToList();
        if (merged.Count > 0)
        {
            int widest = merged.Max(run => run.Right - run.Left + 1);
            merged = merged.Where(run => run.Right - run.Left + 1 >= .20 * widest).ToList();
        }
        // A single writing block is ordinary single-column material (narrow stains or
        // marginal flecks do not count as parallel writing). Three or more separated
        // columns are parallel writing (for example Greek beside Latin, or two-column
        // layouts); never extend one rectangular box set across all of them. Four-or-more
        // columns arranged in paired subcolumns: keep the first block's columns, because
        // the surrounding parallel script is out of scope here.
        if (merged.Count < 2)
            return new(false, null, merged.Count);
        if (merged.Count < 4 || merged.Count % 2 != 0)
            return new(true, null, merged.Count);
        int columns = merged.Count / 2;
        return new(true, (merged[0].Left, merged[columns - 1].Right), merged.Count);
    }

    private static (int Left, int Right) RestrictedPaperGridBounds((int Left, int Right) span, int pitch)
    {
        int padding = Math.Max(6, Round(.045 * ProfileWidth));
        return (Math.Max(Round(.05 * ProfileWidth), span.Left - padding),
            Math.Min(Round(.95 * ProfileWidth), span.Right + padding));
    }

    private static double[] BlurPaperGrid(byte[] source, int height, double verticalSigma, double horizontalSigma)
    {
        var vertical = GaussianKernel(verticalSigma);
        var horizontal = GaussianKernel(horizontalSigma);
        int yRadius = vertical.Length / 2, xRadius = horizontal.Length / 2;
        var output = new double[source.Length];
        var row = new double[ProfileWidth];
        var xIndices = Enumerable.Range(0, ProfileWidth).Select(x => Enumerable.Range(0, horizontal.Length)
            .Select(k => Reflect(x + k - xRadius, ProfileWidth)).ToArray()).ToArray();
        for (int y = 0; y < height; y++)
        {
            Array.Clear(row);
            for (int k = 0; k < vertical.Length; k++)
            {
                var input = source.AsSpan(Reflect(y + k - yRadius, height) * ProfileWidth, ProfileWidth);
                double weight = vertical[k] / 255;
                for (int x = 0; x < row.Length; x++)
                    row[x] += input[x] * weight;
            }
            for (int x = 0; x < row.Length; x++)
            {
                double blurred = 0;
                var indices = xIndices[x];
                for (int k = 0; k < horizontal.Length; k++)
                    blurred += row[indices[k]] * horizontal[k];
                output[y * ProfileWidth + x] = blurred;
            }
        }
        return output;
    }

    private static void FillPaperGridCore(double[][] stripes, int[] positions, int[] core, double anchor,
        double slope, double[] output)
    {
        Span<double> samples = stackalloc double[core.Length];
        for (int y = 0; y < output.Length; y++)
        {
            for (int j = 0; j < core.Length; j++)
            {
                int index = core[j];
                samples[j] = PaperGridInterpolate(stripes[index], y + slope * (positions[index] - anchor));
            }
            samples.Sort();
            double rank = (samples.Length - 1) * .55;
            int first = (int)rank;
            output[y] = samples[first] + (samples[(int)Math.Ceiling(rank)] - samples[first]) * (rank - first);
        }
    }

    private static double PaperGridInterpolate(double[] stripe, double position)
    {
        if (position < 0 || position > stripe.Length - 1)
            return 0;
        int first = (int)position;
        return first == stripe.Length - 1 ? stripe[first] :
            stripe[first] + (stripe[first + 1] - stripe[first]) * (position - first);
    }

    private static int? PaperGridPitch(double[] common, int top, int bottom, double preferred)
    {
        int low = Math.Max(8, Round(common.Length * .012)), high = Round(common.Length * .042);
        var smooth = Smooth(common, 5);
        var residual = new double[bottom - top];
        for (int i = 0; i < residual.Length; i++)
            residual[i] = common[i + top] - smooth[i + top];
        var scores = new double[high - low + 1];
        for (int lag = low; lag <= high; lag++)
            scores[lag - low] = Pearson(residual.AsSpan(0, residual.Length - lag), residual.AsSpan(lag));
        var ranked = LocalPeaks(scores, 0, scores.Length).Where(i => scores[i] >= .25)
            .OrderByDescending(i => scores[i]).ThenBy(i => Math.Abs(i + low - preferred)).ToArray();
        if (ranked.Length == 0)
            return null;
        int best = ranked[0], pitch = best + low;
        // Prefer the shorter period when it explains a strong near-double correlation peak.
        foreach (int alternative in ranked)
            if (alternative + low > .40 * pitch && alternative + low < .57 * pitch &&
                scores[alternative] >= Math.Max(.25, .70 * scores[best]))
                return alternative + low;
        return pitch;
    }

    private static bool PaperGridHasGap(IReadOnlyList<SKRectI> existing, double pitch)
    {
        var centers = existing.Select(box => (box.Top + (double)box.Bottom) / 2).Order().ToArray();
        return centers.Zip(centers.Skip(1)).Any(pair => pair.Second - pair.First >= 1.58 * pitch);
    }

    private static int[] PaperGridRows(double[] common, int[] core, double[][] aligned, int top, int bottom,
        int pitch, double contrast)
    {
        var rows = PaperGridSupportedRows(common, core, aligned, top, bottom, pitch, contrast);
        if (rows.Length < 2)
            return [];
        var supported = new bool[rows.Length - 1];
        int accepted = 0;
        for (int i = 0; i < supported.Length; i++)
        {
            int gap = rows[i + 1] - rows[i];
            if (gap < .60 * pitch || gap > 1.42 * pitch)
                continue;
            supported[i] = true;
            accepted++;
        }
        if (accepted < .73 * supported.Length)
            return [];
        return rows.Where((_, i) => i > 0 && supported[i - 1] || i < supported.Length && supported[i]).ToArray();
    }

    private static int[] PaperGridSupportedRows(double[] common, int[] core, double[][] aligned,
        int top, int bottom, int pitch, double contrast)
    {
        var separated = new List<int>();
        int distance = Round(pitch * .48);
        foreach (int peak in LocalPeaks(common, top, bottom).OrderByDescending(i => common[i]).ThenByDescending(i => i))
            if (separated.All(i => Math.Abs(peak - i) >= distance))
                separated.Add(peak);
        int near = Math.Max(2, Round(.21 * pitch));
        int far = Round(.49 * pitch);
        double threshold = Math.Max(.014, contrast * .31);
        int required = core.Length >= 6 ? 4 : Math.Min(4, Math.Max(2, core.Length - 1));
        return separated.Where(y => Prominence(common, top, bottom, y) >= contrast * .23 &&
            core.Count(s => RangeExtreme(aligned[s], y - near, y + near, maximum: true) -
                RangeExtreme(aligned[s], y - far, y + far, maximum: false) > threshold) >= required).Order().ToArray();
    }

    private static double RangeExtreme(double[] values, int start, int end, bool maximum)
    {
        double value = values[start];
        for (int i = start + 1; i <= end; i++)
            value = maximum ? Math.Max(value, values[i]) : Math.Min(value, values[i]);
        return value;
    }

    private static (int Left, int Right) PaperGridHorizontalBounds(int[] positions, double[][] stripes, int[] centers,
        double anchor, int pitch, double contrast)
    {
        int margin = Math.Max(2, Round(.21 * pitch));
        int probe = Round(.45 * pitch);
        double threshold = Math.Max(.010, contrast * .15);
        var support = new bool[stripes.Length];
        for (int i = 0; i < stripes.Length; i++)
        {
            var stripe = stripes[i];
            var samples = centers.Select(y => RangeExtreme(stripe, y - margin, y + margin, maximum: true) -
                stripe[y - probe]).ToArray();
            Array.Sort(samples);
            support[i] = SlopedQuantile(samples, .5) > threshold;
        }
        int focal = Enumerable.Range(0, positions.Length).MinBy(i => Math.Abs(positions[i] - anchor));
        int left = focal, right = focal;
        for (int i = focal - 1, run = 0; i >= 0 && run <= 2; i--)
        {
            run = support[i] ? 0 : run + 1;
            if (support[i]) left = i;
        }
        for (int i = focal + 1, run = 0; i < support.Length && run <= 2; i++)
        {
            run = support[i] ? 0 : run + 1;
            if (support[i]) right = i;
        }
        int padding = Math.Max(4, Round(.022 * ProfileWidth)) + Round(.10 * ProfileWidth);
        return (Math.Max(Round(.07 * ProfileWidth), positions[left] - padding),
            Math.Min(Round(.95 * ProfileWidth), positions[right] + padding));
    }

    private static SlopedRun? BuildPaperGrid(SKBitmap page, double scale, int[] centers, double[] profile,
        int pitch, double slope, double anchor, (int Left, int Right) edges, bool sourceGeometry = false)
    {
        int[] cuts = new int[centers.Length + 1];
        cuts[0] = centers[0] - Round(.56 * pitch);
        cuts[^1] = centers[^1] + Round(.61 * pitch);
        for (int i = 1; i < centers.Length; i++)
        {
            int a = centers[i - 1], b = centers[i], midpoint = (a + b) / 2, margin = Math.Max(1, Round(.23 * pitch));
            int start = Math.Max(a + margin, midpoint - Round(.17 * pitch));
            int end = Math.Min(b - margin, midpoint + Round(.18 * pitch));
            int cut = midpoint;
            if (b - a <= Round(1.55 * pitch) && end >= start)
            {
                cut = start;
                for (int y = start + 1; y <= end; y++)
                    if (profile[y] < profile[cut]) cut = y;
            }
            cuts[i] = cut;
        }

        int left = Round(edges.Left / scale), right = Round(edges.Right / scale);
        var rows = new SKRectI[centers.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            int top = Math.Max(cuts[i], centers[i] - Round(.76 * pitch));
            int bottom = Math.Min(cuts[i + 1], centers[i] + Round(.76 * pitch));
            if (bottom - top < .5 * pitch)
                return null;
            rows[i] = new SKRectI(left, Round(top / scale), right, Round(bottom / scale));
        }
        double sourceAnchor = anchor / scale;
        int padding = (int)Math.Ceiling(Math.Abs(slope) * Math.Max(Math.Abs(left - sourceAnchor), Math.Abs(right - sourceAnchor))) + 6;
        int bandTop = rows[0].Top - padding, bandBottom = rows[^1].Bottom + padding;
        if (bandTop < 0 || bandBottom > page.Height)
            return null;

        var slopeCorrection = new LineSlopeCropper.Correction(new(left, bandTop, right, bandBottom),
            left, right - 1, sourceAnchor, slope);
        foreach (var row in sourceGeometry ? [] : rows)
        {
            try
            {
                LineSlopeCropper.Validate(page.Width, page.Height,
                    [new(row.Left, row.Top), new(row.Right, row.Top), new(row.Right, row.Bottom), new(row.Left, row.Bottom)],
                    slopeCorrection);
            }
            catch (ArgumentException) { return null; }
        }
        return new(rows, slopeCorrection);
    }
}
