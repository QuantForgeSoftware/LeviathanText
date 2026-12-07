using System.Numerics;
using SkiaSharp;

namespace LeviathanText.Layout;

/// <summary>Find paired vertical gaps where the three writing bands need not start at the same height.</summary>
internal static class StaggeredThreeColumnGutterSearch
{
    private const int Width = 480;
    private const int StripCount = 9;
    private static readonly double[] BackgroundKernel = Gaussian(4.8);
    private static readonly double[] StripKernel = Gaussian(2.2);
    private static readonly double[] RowKernel = Gaussian(.8);
    private static readonly double[] RowBackgroundKernel = Gaussian(6);

    public static int[]? Propose(SKBitmap source)
    {
        if (source.Width < Width || (long)source.Width * 3 > (long)source.Height * 4)
            return null;
        int height = (int)Math.Round((double)source.Height * Width / source.Width);
        if (height is < 32 or > 2048)
            return null;

        using var preview = new SKBitmap(Width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(preview))
            canvas.DrawBitmap(source, new SKRect(0, 0, Width, height),
                new SKSamplingOptions(SKCubicResampler.Mitchell));

        if (WritingIntegral(preview) is not { } ink)
            return null;
        var densities = new double[StripCount][];
        for (int strip = 0; strip < StripCount; strip++)
        {
            double center = .18 + strip * ((.79 - .18) / (StripCount - 1));
            int top = (int)Math.Round((center - .045) * height), bottom = (int)Math.Round((center + .045) * height);
            var density = new double[Width];
            for (int x = 0; x < density.Length; x++)
                density[x] = Area(ink, x, top, x + 1, bottom) / (double)(bottom - top);
            densities[strip] = Prefix(Smooth(density, StripKernel));
        }

        var pairs = FindPairs(densities);
        const int maximumPairs = 384;
        var scored = new List<GapPair>(Math.Min(pairs.Count, maximumPairs));
        foreach (var ((left, right), gapScore) in pairs.OrderByDescending(pair => pair.Value).Take(maximumPairs))
        {
            double step = right - left;
            double weakColumn = Math.Min(
                WritingQuality(ink, height, left - .84 * step, left - .12 * step),
                Math.Min(WritingQuality(ink, height, left + .14 * step, right - .14 * step),
                         WritingQuality(ink, height, right + .12 * step, right + .84 * step)));
            if (weakColumn >= .15)
                scored.Add(new(left, right, .65 * gapScore + .35 * weakColumn));
        }
        if (scored.Count == 0)
            return null;
        scored.Sort((a, b) => b.Score.CompareTo(a.Score));
        GapPair best = scored[0];
        double tolerance = (best.Right - best.Left) * .24;
        if (best.Score < .34 || scored.Skip(1).Any(pair => pair.Score > best.Score - .03
                && (Math.Abs(pair.Left - best.Left) > tolerance || Math.Abs(pair.Right - best.Right) > tolerance)))
            return null;
        return [(int)Math.Round(best.Left * source.Width / (double)Width),
                (int)Math.Round(best.Right * source.Width / (double)Width)];
    }

    private readonly record struct GapPair(int Left, int Right, double Score);

    private static Dictionary<(int Left, int Right), double> FindPairs(double[][] densities)
    {
        var pairs = new Dictionary<(int Left, int Right), double>();
        var strength = new double[Width];
        var support = new uint[Width];
        Span<double> scores = stackalloc double[StripCount];
        for (int pitch = 76; pitch < 144; pitch += 2)
        {
            int offset = (int)Math.Round(.31 * pitch);
            int neighborhood = Math.Max(13, (int)Math.Round(.32 * pitch));
            int gapSize = Math.Max(3, (int)Math.Round(.07 * pitch));
            int tolerance = (int)Math.Round(.125 * pitch);
            int first = (int)Math.Round(.14 * Width), last = (int)Math.Round(.86 * Width);
            for (int x = first; x < last; x++)
            {
                uint mask = 0;
                for (int strip = 0; strip < StripCount; strip++)
                {
                    var prefix = densities[strip];
                    double flank = Math.Min(Window(prefix, x - offset, neighborhood), Window(prefix, x + offset, neighborhood));
                    double relative = (flank - Window(prefix, x, gapSize)) / Math.Max(.024, flank);
                    if (flank >= .027 && relative >= .28)
                        mask |= 1U << strip;
                    scores[strip] = Math.Max(0, relative) * Math.Min(1, flank / .031);
                }
                scores.Sort();
                strength[x] = (scores[^1] + scores[^2] + scores[^3] + scores[^4]) / 4;
                support[x] = mask;
            }
            for (int left = first; left + pitch < last; left++)
            {
                int leftSupport = BitOperations.PopCount(support[left]);
                if (leftSupport < 3 || left < .055 * Width + .42 * pitch)
                    continue;
                for (int right = left + pitch - tolerance;
                     right <= left + pitch + tolerance && right < last; right++)
                {
                    int rightSupport = BitOperations.PopCount(support[right]);
                    int joint = BitOperations.PopCount(support[left] & support[right]);
                    if (rightSupport < 3 || joint < 2 || right + .42 * pitch > .945 * Width)
                        continue;
                    double weaker = Math.Min(strength[left], strength[right]);
                    if (weaker < .28)
                        continue;
                    double score = .45 * weaker + .275 * (strength[left] + strength[right])
                        + .014 * joint + .004 * Math.Min(leftSupport, rightSupport)
                        - .003 * Math.Abs(right - left - pitch);
                    if (!pairs.TryGetValue((left, right), out double existing) || score > existing)
                        pairs[(left, right)] = score;
                }
            }
        }
        return pairs;
    }

    private static double WritingQuality(int[,] ink, int height, double x1, double x2)
    {
        int left = Math.Max(0, (int)Math.Round(x1)), right = Math.Min(Width, (int)Math.Round(x2));
        if (right - left < 36)
            return 0;
        var intensity = new double[height];
        for (int y = 0; y < height; y++)
            intensity[y] = Area(ink, left, y, right, y + 1) / (double)(right - left);
        var profile = Smooth(intensity, RowKernel);
        var trend = Smooth(profile, RowBackgroundKernel);
        var oscillation = profile.Zip(trend, (inkAtRow, mean) => inkAtRow - mean).ToArray();

        double best = 0;
        for (int strip = 0; strip < 4; strip++)
        {
            double start = .16 + strip * .13;
            int top = (int)Math.Round(start * height), bottom = (int)Math.Round((start + .26) * height);
            double energy = 0, mass = 0, min = 1, max = 0;
            for (int y = top; y < bottom; y++)
            {
                double value = profile[y];
                energy += oscillation[y] * oscillation[y];
                mass += value;
                min = Math.Min(min, value);
                max = Math.Max(max, value);
            }
            if (energy <= 1e-9 || max - min < .035)
                continue;
            double periodic = 0;
            for (int lag = 6; lag < 19; lag++)
            {
                double correlation = 0;
                for (int y = top + lag; y < bottom; y++)
                    correlation += oscillation[y] * oscillation[y - lag];
                periodic = Math.Max(periodic, correlation / energy);
            }
            double quality = periodic * Math.Min(1, mass / ((bottom - top) * .037)) * Math.Min(1, (max - min) / .14);
            best = Math.Max(best, quality);
        }
        return best;
    }

    private static int[,]? WritingIntegral(SKBitmap preview)
    {
        int height = preview.Height;
        var gray = new double[height][];
        var histogram = new int[256];
        var pixels = preview.GetPixelSpan();
        for (int y = 0; y < height; y++)
        {
            gray[y] = new double[Width];
            for (int x = 0; x < Width; x++)
            {
                int offset = y * preview.RowBytes + x * 4;
                if (pixels[offset + 3] != 255)
                    return null;
                int light = (19595 * pixels[offset + 2] + 38470 * pixels[offset + 1] + 7471 * pixels[offset] + 32768) >> 16;
                histogram[light]++;
                gray[y][x] = light;
            }
        }
        GC.KeepAlive(preview);
        int rank = (int)Math.Round((height * Width - 1) * .60);
        int background = 0;
        while (rank >= histogram[background])
            rank -= histogram[background++];
        double tint = background * .64;
        var bright = new int[height + 1, Width + 1];
        for (int y = 0; y < height; y++)
        {
            int count = 0;
            for (int x = 0; x < Width; x++)
            {
                if (gray[y][x] > tint)
                    count++;
                bright[y + 1, x + 1] = bright[y, x + 1] + count;
            }
        }
        var horizontal = gray.Select(row => Smooth(row, BackgroundKernel)).ToArray();
        var ink = new int[height + 1, Width + 1];
        int radius = BackgroundKernel.Length / 2;
        var neighboringRows = new double[BackgroundKernel.Length][];
        for (int y = 0; y < height; y++)
        {
            for (int dy = -radius; dy <= radius; dy++)
                neighboringRows[dy + radius] = horizontal[Reflect(y + dy, height)];
            int top = Math.Max(0, y - 7), bottom = Math.Min(height, y + 8);
            int count = 0;
            for (int x = 0; x < Width; x++)
            {
                double light = gray[y][x];
                int left = Math.Max(0, x - 7), right = Math.Min(Width, x + 8);
                if (light > 32 && 2 * Area(bright, left, top, right, bottom) >= (bottom - top) * (right - left))
                {
                    double local = 0;
                    for (int index = 0; index < neighboringRows.Length; index++)
                        local += BackgroundKernel[index] * neighboringRows[index][x];
                    if (local - light >= 10)
                        count++;
                }
                ink[y + 1, x + 1] = ink[y, x + 1] + count;
            }
        }
        return ink;
    }

    private static int Area(int[,] integral, int left, int top, int right, int bottom)
        => integral[bottom, right] - integral[bottom, left] - integral[top, right] + integral[top, left];

    private static double[] Gaussian(double sigma)
    {
        int radius = (int)Math.Round(4 * sigma);
        double[] weights = Enumerable.Range(-radius, 2 * radius + 1)
            .Select(x => Math.Exp(-.5 * x * x / (sigma * sigma))).ToArray();
        double total = weights.Sum();
        for (int i = 0; i < weights.Length; i++)
            weights[i] /= total;
        return weights;
    }

    private static double[] Smooth(double[] values, double[] kernel)
    {
        var softened = new double[values.Length];
        int radius = kernel.Length / 2;
        for (int i = 0; i < values.Length; i++)
        {
            double sum = 0;
            for (int j = -radius; j <= radius; j++)
            {
                int sample = Reflect(i + j, values.Length);
                sum += values[sample] * kernel[j + radius];
            }
            softened[i] = sum;
        }
        return softened;
    }

    private static int Reflect(int index, int length)
        => index < 0 ? -index - 1 : index >= length ? 2 * length - index - 1 : index;

    private static double[] Prefix(double[] values)
    {
        var sums = new double[values.Length + 1];
        for (int i = 0; i < values.Length; i++)
            sums[i + 1] = sums[i] + values[i];
        return sums;
    }

    private static double Window(double[] sums, int center, int size)
    {
        int left = center - size / 2, right = left + size, width = sums.Length - 1;
        double padding = Math.Max(0, -left) * sums[1]
            + Math.Max(0, right - width) * (sums[^1] - sums[^2]);
        return (sums[Math.Min(right, width)] - sums[Math.Max(0, left)] + padding) / size;
    }
}
