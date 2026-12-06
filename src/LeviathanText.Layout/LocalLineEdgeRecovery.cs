using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using SkiaSharp;

namespace LeviathanText.Layout;

/// <summary>Looks one pitch beyond a coherent single-column run for an absent or clipped line.</summary>
public static class LocalLineEdgeRecovery
{
    public const string Method = "line-run-edge-recovery-v1";
    public const string FirstLineMethod = "line-run-first-line-recovery-v1";

    /// <summary>Prepend a newly detected first line and preserve the geometry, IDs and relative order of existing lines.</summary>
    public static LayoutResult RecoverFirstLine(SKBitmap page, LayoutResult source)
    {
        var candidate = Recover(page, source);
        if (ReferenceEquals(candidate, source))
            return source;

        var first = candidate.Lines[0];
        if (first.Top >= source.Lines[0].Top || source.Lines.Any(line => line.Id == first.Id))
            return source;

        return CreateResult(source, source.Lines.Prepend(first), FirstLineMethod);
    }

    /// <summary>Make only locally supported repairs in the same pixel frame as the input.</summary>
    public static LayoutResult Recover(SKBitmap page, LayoutResult source)
    {
        var lines = source.Lines;
        if (lines.Count < 8 || lines.Any(l => l.Left < 0 || l.Right <= l.Left || l.Right > page.Width ||
            l.Top < 0 || l.Bottom <= l.Top || l.Bottom > page.Height) ||
            lines.Zip(lines.Skip(1)).Any(pair => Center(pair.First) > Center(pair.Second)))
            return source;

        double height = Median(lines.Select(line => (double)line.Height));
        var core = lines.Where(line => line.Height >= 0.72 * height && line.Height <= 1.44 * height).ToArray();
        var coreSteps = Steps(core).Where(step => step >= 0.62 * height && step <= 1.52 * height).ToArray();
        if (coreSteps.Length < 5)
            return source;
        double pitch = Median(coreSteps);
        var runs = new List<List<DetectedLine>>();
        foreach (var line in core)
        {
            double step = runs.Count > 0 ? Center(line) - Center(runs[^1][^1]) : 0;
            if (step >= 0.62 * pitch && step <= 1.45 * pitch)
                runs[^1].Add(line);
            else
                runs.Add([line]);
        }
        var run = runs.MaxBy(group => group.Count)!;
        if (run.Count < 8 || run.Count < 0.6 * core.Length)
            return source;

        var output = lines.ToList();
        var raster = new LayoutRaster(page);
        bool changed = TryRecover(raster, output, run.Take(6).ToArray(), height, atStart: true);
        changed |= TryRecover(raster, output, run.TakeLast(6).ToArray(), height, atStart: false);
        if (!changed)
            return source;

        return CreateResult(source, output.OrderBy(Center), Method);
    }

    private static LayoutResult CreateResult(LayoutResult source, IEnumerable<DetectedLine> lines, string method) => new(
        lines.Select((line, i) => line.OrderIndex == i ? line : line with { OrderIndex = i }).ToArray(),
        $"{source.Method}+{method}",
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{source.ParametersHash}:{method}"))));

    private static bool TryRecover(LayoutRaster raster, List<DetectedLine> output, IReadOnlyList<DetectedLine> neighbors,
        double height, bool atStart)
    {
        double pitch = Median(Steps(neighbors));
        var anchor = atStart ? neighbors[0] : neighbors[^1];
        double anchorCenter = Center(anchor);
        double expected = anchorCenter + (atStart ? -pitch : pitch);
        int left = Round(Median(neighbors.Select(l => (double)l.Left)));
        int right = Round(Median(neighbors.Select(l => (double)l.Right)));
        int width = right - left;
        var near = output.Where(l => Center(l) != anchorCenter && Math.Abs(Center(l) - expected) < 0.56 * pitch &&
            Math.Min(right, l.Right) - Math.Max(left, l.Left) > 0.5 * width).ToArray();
        if (near.Length > 1 || (near.Length == 1 && near[0].Height >= 0.72 * height))
            return false;

        int trim = Round(0.16 * width);
        int from = Math.Max(0, Round(Math.Min(Center(neighbors[0]) - 0.7 * pitch, expected - pitch)));
        int to = Math.Min(raster.Height, Round(Math.Max(Center(neighbors[^1]) + 0.7 * pitch, expected + pitch)));
        var support = AlignedProfiles(raster, left + trim, right - trim, from, to, pitch);
        if (support.Count < 2)
            return false;

        var profile = new double[to - from];
        for (int row = 0; row < profile.Length; row++)
            profile[row] = support.Average(strip => strip[row]);
        int Peak(double a, double b) => Extremum(profile, from, a, b, seekMaximum: true);
        int Valley(double a, double b) => Extremum(profile, from, a, b, seekMaximum: false);

        int peak = Peak(expected - 0.31 * pitch, expected + 0.31 * pitch);
        if (peak <= 3 || peak >= profile.Length - 3)
            return false;
        int peakY = peak + from;
        int before = Valley(peakY - 0.65 * pitch, peakY - 0.24 * pitch);
        int after = Valley(peakY + 0.24 * pitch, peakY + 0.65 * pitch);
        var interior = neighbors.Select(l => Peak(Center(l) - 0.36 * pitch, Center(l) + 0.36 * pitch))
            .Where(p => p >= 0).Select(p => profile[p]).ToArray();
        if (before < 0 || after < 0 || interior.Length == 0)
            return false;
        double interiorLevel = Median(interior);
        if (profile[peak] < 0.43 * interiorLevel ||
            Math.Max(profile[before], profile[after]) > 0.67 * profile[peak] ||
            support.Count(strip => strip[peak] >= 0.32 * interiorLevel) < 2 ||
            Math.Abs(peakY - expected) > 0.28 * pitch)
            return false;

        // A small envelope preserves slant while limiting overlap with the anchor row.
        int top = Round(Math.Max(from, Math.Min(before + from, peakY - 0.5 * pitch)));
        int bottom = Round(Math.Min(to, Math.Max(after + from, peakY + 0.55 * pitch)));
        if (atStart)
            bottom = Math.Min(bottom, Round(anchorCenter - 0.36 * pitch));
        else
            top = Math.Max(top, Round(anchorCenter + 0.36 * pitch));
        if (bottom - top < 0.7 * height || bottom - top > 1.5 * height)
            return false;

        var partial = near.SingleOrDefault();
        if (partial is not null && Math.Min(bottom, partial.Bottom) - Math.Max(top, partial.Top) < 0.7 * partial.Height)
            return false;
        double ink = 0;
        foreach (double density in profile.AsSpan(top - from, bottom - top))
            ink += density;
        var recovered = new DetectedLine
        {
            Id = partial?.Id ?? NewEdgeId(output, top, bottom),
            Top = top,
            Bottom = bottom,
            Left = left,
            Right = right,
            InkDensity = ink / (bottom - top),
        };
        if (partial is null)
            output.Add(recovered);
        else
            output[output.IndexOf(partial)] = recovered;
        return true;
    }

    private static IReadOnlyList<double[]> AlignedProfiles(LayoutRaster raster, int first, int last, int top, int bottom,
        double pitch)
    {
        int rows = bottom - top;
        int columns = (last - first + 2) / 3;
        int alignmentRadius = Round(0.4 * pitch);
        if (columns < 12 || alignmentRadius < 1 || rows < 8 * alignmentRadius)
            return [];

        var pixels = new float[checked(rows * columns)];
        for (int y = 0; y < rows; y++)
        {
            int offset = (top + y) * raster.RowBytes + first * raster.BytesPerPixel;
            for (int x = 0; x < columns; x++, offset += 3 * raster.BytesPerPixel)
                pixels[y * columns + x] = raster.Luminance(offset);
        }

        var counts = new[] { new double[rows], new double[rows], new double[rows] };
        var kernel = Gaussian(Math.Max(2, 0.19 * pitch));
        var sizes = Enumerable.Range(0, 3).Select(i => columns / 3 + (i < columns % 3 ? 1 : 0)).ToArray();
        var background = new float[columns];
        int kernelRadius = kernel.Length / 2;
        for (int y = 0; y < rows; y++)
        {
            Array.Clear(background);
            for (int k = 0; k < kernel.Length; k++)
            {
                int start = Reflect(y + k - kernelRadius, rows) * columns;
                AddWeightedRow(pixels, start, background, (float)kernel[k]);
            }
            for (int i = 0, x = 0; i < counts.Length; i++)
            {
                int ink = 0;
                for (int end = x + sizes[i]; x < end; x++)
                {
                    if (background[x] - pixels[y * columns + x] >= 13f / 255f)
                        ink++;
                }
                counts[i][y] = (double)ink / sizes[i];
            }
        }

        var smoothing = Gaussian(Math.Max(1, 0.055 * pitch));
        var strips = counts.Select(strip => Smooth(strip, smoothing)).ToArray();
        var aligned = new List<double[]> { strips[1] };
        foreach (var side in new[] { strips[0], strips[2] })
        {
            double best = -1;
            int bestShift = 0;
            for (int shift = -alignmentRadius; shift <= alignmentRadius; shift++)
            {
                double score = Correlation(strips[1], side, alignmentRadius, shift);
                if (score > best || (score == best && Math.Abs(shift) < Math.Abs(bestShift)))
                {
                    best = score;
                    bestShift = shift;
                }
            }
            if (best < 0.5)
                continue;
            var shifted = new double[rows];
            Array.Copy(side, Math.Max(0, -bestShift), shifted, Math.Max(0, bestShift), rows - Math.Abs(bestShift));
            aligned.Add(shifted);
        }
        return aligned;
    }

    private static void AddWeightedRow(float[] pixels, int offset, float[] background, float weight)
    {
        int x = 0;
        if (Vector.IsHardwareAccelerated)
        {
            var scale = new Vector<float>(weight);
            for (; x <= background.Length - Vector<float>.Count; x += Vector<float>.Count)
            {
                var blended = new Vector<float>(background, x) + new Vector<float>(pixels, offset + x) * scale;
                blended.CopyTo(background, x);
            }
        }
        for (; x < background.Length; x++)
            background[x] += pixels[offset + x] * weight;
    }

    private static double[] Gaussian(double sigma)
    {
        int radius = (int)(4 * sigma + 0.5);
        var kernel = new double[2 * radius + 1];
        for (int i = -radius; i <= radius; i++)
            kernel[i + radius] = Math.Exp(-0.5 * i * i / (sigma * sigma));
        double sum = kernel.Sum();
        return kernel.Select(weight => weight / sum).ToArray();
    }

    private static double[] Smooth(double[] signal, double[] kernel)
    {
        var result = new double[signal.Length];
        int radius = kernel.Length / 2;
        for (int y = 0; y < result.Length; y++)
        {
            for (int k = 0; k < kernel.Length; k++)
                result[y] += signal[Reflect(y + k - radius, signal.Length)] * kernel[k];
        }
        return result;
    }

    private static int Reflect(int i, int length) => i < 0 ? -i - 1 : (i >= length ? 2 * length - i - 1 : i);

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

    private static int Extremum(double[] profile, int from, double a, double b, bool seekMaximum)
    {
        int start = Math.Max(0, Round(a) - from), end = Math.Min(profile.Length, Round(b) - from);
        if (end <= start)
            return -1;
        int best = start;
        for (int i = start + 1; i < end; i++)
        {
            if (seekMaximum ? profile[i] > profile[best] : profile[i] < profile[best])
                best = i;
        }
        return best;
    }

    private static EntityId NewEdgeId(IReadOnlyList<DetectedLine> lines, int top, int bottom)
    {
        for (int occurrence = 0; ; occurrence++)
        {
            var target = new EntityId(EntityKind.Region, $"edge{top:x}-{bottom:x}-{occurrence:x}");
            if (!lines.Any(line => line.Id == target))
                return target;
        }
    }

    private static IEnumerable<double> Steps(IReadOnlyList<DetectedLine> rows) =>
        rows.Zip(rows.Skip(1), (first, second) => Center(second) - Center(first));

    private static double Center(DetectedLine line) => (line.Top + (double)line.Bottom) / 2;
    private static int Round(double value) => (int)Math.Round(value);

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return (sorted[sorted.Length / 2] + sorted[(sorted.Length - 1) / 2]) / 2;
    }
}
