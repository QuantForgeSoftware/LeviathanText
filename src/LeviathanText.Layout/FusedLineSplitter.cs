using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using SkiaSharp;

namespace LeviathanText.Layout;

/// <summary>Proposes cuts within unusually tall single-column learned crops using local ink valleys.</summary>
public static class FusedLineSplitter
{
    public const string Method = "fused-line-split-v1";
    public const string ExtendedMethod = "fused-line-split-v2";

    /// <summary>
    /// Preserve the learned result when the crop evidence is inconclusive.
    /// Return zero-based indices of unresolved rows. In review mode, flag all tall crops.
    /// </summary>
    public static LayoutResult Split(SKBitmap page, LayoutResult learned, out IReadOnlyList<int> reviewLineIndices,
        bool applyCuts = true)
    {
        reviewLineIndices = [];
        var lines = learned.Lines;
        if (lines.Count < 5 || lines.Any(l => l.Left < 0 || l.Right <= l.Left || l.Right > page.Width ||
            l.Top < 0 || l.Bottom <= l.Top || l.Bottom > page.Height))
            return learned;

        double height = Median(lines.Select(l => (double)l.Height));
        var ordered = lines.OrderBy(Center).ToArray();
        var steps = ordered.Zip(ordered.Skip(1))
            .Where(pair => pair.First.Height <= 1.45 * height && pair.Second.Height <= 1.45 * height)
            .Select(pair => Center(pair.Second) - Center(pair.First))
            .Where(step => step >= 0.6 * height && step <= 1.55 * height).ToArray();
        double pitch = steps.Length >= 4 ? Median(steps) : height;
        double tallCutoff = 1.7 * Math.Max(height, pitch);
        var tall = lines.Where(l => l.Height >= tallCutoff).ToHashSet();
        if (tall.Count == 0)
            return learned;

        // The method only applies to a single vertical reading sequence.
        reviewLineIndices = ReviewIndices(lines, tall);
        if (!applyCuts || steps.Length < 4 || pitch < 8 ||
            lines.Zip(lines.Skip(1)).Any(pair => Center(pair.First) > Center(pair.Second)))
            return learned;

        var groups = new List<List<DetectedLine>>();
        foreach (var line in tall.OrderBy(l => l.Top))
        {
            if (groups.Count > 0 && line.Top < groups[^1].Max(l => l.Bottom))
                groups[^1].Add(line);
            else
                groups.Add([line]);
        }

        var healthy = lines.Where(l => !tall.Contains(l)).ToArray();
        var raster = new LayoutRaster(page);
        var replacements = new List<DetectedLine>();
        bool usedExtendedLeadingGap = false;
        foreach (var group in groups)
        {
            var children = SplitGroup(raster, group, healthy, height, pitch, out bool extendedLeadingGap);
            if (children.Count <= group.Count)
                continue;
            replacements.AddRange(children);
            tall.ExceptWith(group);
            usedExtendedLeadingGap |= extendedLeadingGap;
        }

        if (replacements.Count == 0)
            return learned;

        var retained = groups.SelectMany(g => g).ToHashSet();
        retained.ExceptWith(tall);
        var result = lines.Where(l => !retained.Contains(l)).Concat(replacements).OrderBy(Center).ToArray();
        reviewLineIndices = ReviewIndices(result, tall);
        string method = usedExtendedLeadingGap ? ExtendedMethod : Method;
        return new LayoutResult(
            result.Select((line, i) => line.OrderIndex == i ? line : line with { OrderIndex = i }).ToArray(),
            $"{learned.Method}+{method}",
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{learned.ParametersHash}:{method}"))));
    }

    private static IReadOnlyList<int> ReviewIndices(IReadOnlyList<DetectedLine> result, HashSet<DetectedLine> tall) =>
        Enumerable.Range(0, result.Count).Where(i => tall.Contains(result[i])).ToArray();

    private static IReadOnlyList<DetectedLine> SplitGroup(LayoutRaster raster, IReadOnlyList<DetectedLine> group,
        IReadOnlyList<DetectedLine> healthy, double height, double pitch, out bool extendedLeadingGap)
    {
        extendedLeadingGap = false;
        int top = group.Min(l => l.Top), bottom = group.Max(l => l.Bottom);
        int left = group.Min(l => l.Left), right = group.Max(l => l.Right);
        int width = right - left, rows = bottom - top;
        if (group.Any(l => l.Right - l.Left < 0.6 * width))
            return [];

        // Suppress dark borders while measuring valleys. Retain the original horizontal extent.
        int trim = (int)Math.Round(0.16 * width);
        int xFirst = left + trim, xLast = right - trim;
        int samples = (xLast - xFirst + 2) / 3;
        if (samples < 12)
            return [];

        var histogram = new int[256];
        int histogramSamples = 0;
        for (int y = top; y < bottom; y += 3)
        {
            for (int x = xFirst; x < xLast; x += 3)
            {
                int offset = y * raster.RowBytes + x * raster.BytesPerPixel;
                int value = Math.Clamp((int)(255 * raster.Luminance(offset)), 0, 255);
                histogram[value]++;
                histogramSamples++;
            }
        }
        float threshold = 0.76f * RowFeatureExtractor.Percentile(histogram, histogramSamples, 0.65);
        int smoothing = Math.Max(1, (int)Math.Round(0.14 * pitch));
        var strips = new double[3][];
        for (int i = 0, start = 0; i < strips.Length; i++)
        {
            int count = samples / strips.Length + (i < samples % strips.Length ? 1 : 0);
            strips[i] = Profile(raster, top, bottom, xFirst + 3 * start, count, threshold, smoothing);
            start += count;
        }

        var support = AlignStrips(strips, (int)Math.Round(0.4 * pitch));
        if (support.Count < 2)
            return [];

        var combined = new double[rows];
        for (int y = 0; y < rows; y++)
            combined[y] = support.Average(profile => profile[y]);
        var peaks = FindPeaks(combined, (int)Math.Ceiling(0.58 * pitch));
        peaks = peaks.Where(p => p >= smoothing && p < rows - smoothing).ToArray();
        if (peaks.Length < 2)
            return [];

        double peakFloor = 0.55 * Median(peaks.Select(p => combined[p]));
        peaks = peaks.Where(p => combined[p] >= peakFloor &&
            support.Count(profile => profile[p] >= 0.055) >= 0.65 * support.Count).ToArray();
        if (peaks.Length < 2 || rows - peaks[^1] > 1.25 * pitch)
            return [];

        // Long groups with repeated cross-strip ink peaks can begin slightly more than one pitch above the first peak.
        extendedLeadingGap = peaks[0] > pitch;
        if (extendedLeadingGap && (peaks[0] > 1.10 * pitch || peaks.Length < 8 || rows < 8 * pitch))
            return [];

        var edges = new int[peaks.Length + 1];
        edges[0] = Math.Max(0, (int)Math.Round(peaks[0] - 0.5 * pitch));
        edges[^1] = Math.Min(rows, (int)Math.Round(peaks[^1] + 0.6 * pitch));
        for (int i = 1; i < peaks.Length; i++)
        {
            int gap = peaks[i] - peaks[i - 1];
            if (gap < 0.56 * pitch || gap > 1.46 * pitch)
                return [];
            int start = peaks[i - 1] + (int)Math.Round(0.3 * gap);
            int end = peaks[i - 1] + (int)Math.Round(0.7 * gap);
            int valley = start;
            for (int y = start + 1; y < end; y++)
            {
                if (combined[y] < combined[valley])
                    valley = y;
            }
            if (combined[valley] > 0.75 * Math.Min(combined[peaks[i - 1]], combined[peaks[i]]))
                return [];
            edges[i] = valley;
        }

        var children = new List<DetectedLine>();
        for (int i = 0; i < peaks.Length; i++)
        {
            int peak = top + peaks[i];
            if (healthy.Any(l => Math.Abs(Center(l) - peak) < 0.5 * pitch &&
                Math.Min(right, l.Right) - Math.Max(left, l.Left) > 0.5 * width))
                continue;
            int childHeight = edges[i + 1] - edges[i];
            if (childHeight < 0.6 * height || childHeight > 1.4 * height)
                return [];
            children.Add(new DetectedLine
            {
                Id = new EntityId(EntityKind.Region, $"split{group[0].OrderIndex:x4}-{i:x4}"),
                Top = top + edges[i],
                Bottom = top + edges[i + 1],
                Left = left,
                Right = right,
                InkDensity = SampleDensity(raster, top + edges[i], top + edges[i + 1], left, right, threshold),
            });
        }
        return children;
    }

    private static double SampleDensity(LayoutRaster raster, int top, int bottom, int left, int right, float threshold)
    {
        long ink = 0, samples = 0;
        for (int y = top; y < bottom; y += 3)
        {
            for (int x = left; x < right; x += 3)
            {
                if (raster.Luminance(y * raster.RowBytes + x * raster.BytesPerPixel) < threshold)
                    ink++;
                samples++;
            }
        }
        return (double)ink / samples;
    }

    private static double[] Profile(LayoutRaster raster, int top, int bottom, int firstColumn, int columnCount,
        float threshold, int smoothing)
    {
        var integral = new int[bottom - top + 1];
        for (int row = top; row < bottom; row++)
        {
            int offset = row * raster.RowBytes + firstColumn * raster.BytesPerPixel;
            int count = 0;
            for (int i = 0; i < columnCount; i++, offset += 3 * raster.BytesPerPixel)
            {
                if (raster.Luminance(offset) < threshold)
                    count++;
            }
            integral[row - top + 1] = integral[row - top] + count;
        }
        var values = new double[bottom - top];
        for (int row = 0; row < values.Length; row++)
        {
            int first = row - smoothing / 2;
            int from = Math.Max(0, first);
            int to = Math.Min(values.Length, first + smoothing);
            values[row] = (integral[to] - integral[from]) / ((double)smoothing * columnCount);
        }
        return values;
    }

    private static IReadOnlyList<double[]> AlignStrips(double[][] profiles, int radius)
    {
        var center = profiles[1];
        var aligned = new List<double[]> { center };
        foreach (var profile in new[] { profiles[0], profiles[2] })
        {
            double best = double.NegativeInfinity;
            int bestShift = 0;
            for (int shift = -radius; shift <= radius; shift++)
            {
                double score = Correlation(center, profile, radius, shift);
                if (score > best || (score == best && Math.Abs(shift) < Math.Abs(bestShift)))
                {
                    best = score;
                    bestShift = shift;
                }
            }
            if (best < 0.55)
                continue;
            var shifted = new double[profile.Length];
            for (int y = 0; y < shifted.Length; y++)
            {
                // Shift with an empty edge instead of wrapping ink from the other end.
                int source = y - bestShift;
                if ((uint)source < (uint)profile.Length)
                    shifted[y] = profile[source];
            }
            aligned.Add(shifted);
        }
        return aligned;
    }

    private static double Correlation(double[] center, double[] side, int radius, int shift)
    {
        int count = center.Length - 2 * radius;
        double a = 0, b = 0, aa = 0, bb = 0, ab = 0;
        for (int i = radius; i < center.Length - radius; i++)
        {
            double x = center[i], y = side[i - shift];
            a += x; b += y; aa += x * x; bb += y * y; ab += x * y;
        }
        double denominator = Math.Sqrt(Math.Max(0, (aa - a * a / count) * (bb - b * b / count)));
        return denominator > 0 ? (ab - a * b / count) / denominator : -1;
    }

    private static int[] FindPeaks(double[] values, int minDistance)
    {
        var local = new List<int>();
        for (int y = 1; y < values.Length - 1; y++)
        {
            if (values[y] <= values[y - 1])
                continue;
            int end = y;
            while (end < values.Length - 1 && values[end + 1] == values[y])
                end++;
            if (end < values.Length - 1 && values[end + 1] < values[y])
                local.Add((y + end) / 2);
            y = end;
        }
        var selected = new List<int>();
        foreach (int peak in local.OrderByDescending(p => values[p]).ThenByDescending(p => p))
        {
            if (!selected.Any(p => Math.Abs(p - peak) < minDistance))
                selected.Add(peak);
        }
        return selected.Where(peak =>
        {
            double lowLeft = values[peak], lowRight = values[peak];
            for (int y = peak - 1; y >= 0 && values[y] <= values[peak]; y--)
                lowLeft = Math.Min(lowLeft, values[y]);
            for (int y = peak + 1; y < values.Length && values[y] <= values[peak]; y++)
                lowRight = Math.Min(lowRight, values[y]);
            return values[peak] - Math.Max(lowLeft, lowRight) >= 0.018;
        }).Order().ToArray();
    }

    private static double Center(DetectedLine line) => (line.Top + (double)line.Bottom) / 2;

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return (sorted[sorted.Length / 2] + sorted[(sorted.Length - 1) / 2]) / 2;
    }
}
