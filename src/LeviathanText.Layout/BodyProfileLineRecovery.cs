using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using SkiaSharp;

namespace LeviathanText.Layout;

/// <summary>
/// Opt-in recovery of severely incomplete single-column layouts from independently
/// aligned ink profiles. The returned body replaces the existing layout only when the
/// page contains one broad writing block and the supported sequence adds eight lines.
/// </summary>
public static partial class BodyProfileLineRecovery
{
    public const string Method = "body-profile-line-recovery-v1";
    private const int BoundaryWidth = 420;
    private const int BoundaryHeight = 600;
    private const int ProfileWidth = 600;
    private const int ProfileHeight = 800;
    private const int StripeCount = 5;

    public static LayoutResult Recover(SKBitmap page, LayoutResult source)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(source);
        var analysis = Analyze(page, source.Lines.Count);
        if (analysis.Lines.Length == 0)
            return source;

        return new LayoutResult(
            analysis.Lines.Select((line, order) => new DetectedLine
            {
                Id = new EntityId(EntityKind.Region, $"body{line.Top:x}-{line.Bottom:x}"),
                Left = line.Left,
                Top = line.Top,
                Right = line.Right,
                Bottom = line.Bottom,
                OrderIndex = order,
            }).ToArray(),
            $"{source.Method}+{Method}",
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{source.ParametersHash}:{Method}"))));
    }

    internal sealed record Analysis(string Reason, (int Left, int Right)? Boundary, int[] Periods, int SequenceLength, SKRectI[] Lines);

    private readonly record struct Profile(int Left, int Right, int Top, int Bottom, bool[] Ink, double[][] Stripes);

    internal static Analysis Analyze(SKBitmap page, int originalRows) => Analyze(page, originalRows, out _);

    private static Analysis Analyze(SKBitmap page, int originalRows, out Profile? evidence)
    {
        evidence = null;
        var boundaryInput = ResizeLuminance(page, BoundaryWidth, BoundaryHeight);
        if (boundaryInput is null || WritingBlock(boundaryInput) is not { } block)
            return new("no-supported-horizontal-body-boundary", null, [], 0, []);

        var profileInput = ResizeLuminance(page, ProfileWidth, ProfileHeight);
        if (profileInput is null)
            return new("no-uniform-text-block", block, [], 0, []);
        double leftFraction = block.Left / (double)BoundaryWidth;
        double rightFraction = block.Right / (double)BoundaryWidth;
        int left = Round(leftFraction * ProfileWidth);
        int width = Round(rightFraction * ProfileWidth) - left;
        var ink = ContrastInk(profileInput, ProfileWidth, ProfileHeight, left, width, 4.8, 1.5, 0.070);
        var stripes = StripeProfiles(ink, width);
        var interval = BodyInterval(stripes);
        if (interval is not { } body)
            return new("no-uniform-text-block", block, [], 0, []);

        int[] periods = stripes.Select(stripe => StrongPeriod(stripe.AsSpan(body.Top, body.Bottom - body.Top)))
            .Where(period => period > 0).Order().ToArray();
        if (periods.Length < 4 || periods[^1] - periods[0] > 2)
            return new("four-agreeing-stripes-required", block, periods, 0, []);
        double pitch = (periods[(periods.Length - 1) / 2] + periods[periods.Length / 2]) / 2.0;
        var core = AlignStripes(stripes, body.Top, body.Bottom, Round(0.45 * pitch));
        var peaks = FindBodyPeaks(core, body.Top, body.Bottom, Math.Max(4, Round(0.56 * pitch)));
        if (peaks.Length == 0)
            return new("no-peaks", block, periods, 0, []);
        var sequence = LongestRun(peaks, core, pitch);
        if (sequence.Length < 17 || sequence.Length < originalRows + 8)
            return new("insufficient-added-regular-lines", block, periods, sequence.Length, []);

        var edges = SplitAtValleys(sequence, core, pitch, body.Top, body.Bottom);
        if (edges is null)
            return new("weak-interior-valley", block, periods, sequence.Length, []);
        int sourceLeft = Round(page.Width * leftFraction);
        int sourceRight = Round(page.Width * rightFraction);
        var lines = new SKRectI[sequence.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            int sourceTop = Round((double)edges[i] * page.Height / ProfileHeight);
            int sourceBottom = Round((double)edges[i + 1] * page.Height / ProfileHeight);
            if (sourceRight <= sourceLeft || sourceBottom <= sourceTop)
                return new("degenerate-source-crops", block, periods, sequence.Length, []);
            lines[i] = new(sourceLeft, sourceTop, sourceRight, sourceBottom);
        }
        evidence = new(left, left + width, body.Top, body.Bottom, ink, stripes);
        return new("supported-long-run", block, periods, sequence.Length, lines);
    }

    private static (int Left, int Right)? WritingBlock(byte[] input)
    {
        var ink = ContrastInk(input, BoundaryWidth, BoundaryHeight, 0, BoundaryWidth, 3.2, 1.2, 0.065);
        var medianColumns = new double[BoundaryWidth];
        for (int x = 0; x < BoundaryWidth; x++)
        {
            double upper = ColumnOccupancy(ink, x, 90, 242);
            double middle = ColumnOccupancy(ink, x, 225, 380);
            double lower = ColumnOccupancy(ink, x, 365, 518);
            medianColumns[x] = Math.Max(Math.Min(upper, middle), Math.Min(Math.Max(upper, middle), lower));
        }
        var occupancy = Smooth(medianColumns, 3.5);
        var central = occupancy[30..390];
        Array.Sort(central);
        double quantileIndex = (central.Length - 1) * 0.75;
        int below = (int)quantileIndex;
        double strength = central[below] + (central[below + 1] - central[below]) * (quantileIndex - below);
        if (strength < 0.025)
            return null;
        double threshold = Math.Max(0.013, 0.45 * strength);
        const int closingRadius = 6;
        var dilated = new bool[BoundaryWidth];
        for (int x = 0; x < BoundaryWidth; x++)
        {
            for (int k = Math.Max(0, x - closingRadius); k <= Math.Min(BoundaryWidth - 1, x + closingRadius); k++)
                dilated[x] |= occupancy[k] >= threshold;
        }
        var closed = new bool[BoundaryWidth];
        for (int x = closingRadius; x < BoundaryWidth - closingRadius; x++)
        {
            closed[x] = true;
            for (int k = x - closingRadius; k <= x + closingRadius; k++)
                closed[x] &= dilated[k];
        }
        int qualifyingLeft = -1, qualifyingRight = -1;
        for (int x = 0; x < BoundaryWidth; x++)
        {
            if (!closed[x])
                continue;
            int start = x;
            while (x < BoundaryWidth && closed[x])
                x++;
            if (x - start < 0.14 * BoundaryWidth)
                continue;
            if (qualifyingLeft != -1)
                return null;
            qualifyingLeft = start;
            qualifyingRight = x;
        }
        int width = qualifyingRight - qualifyingLeft;
        if (width < 0.40 * BoundaryWidth || width > 0.82 * BoundaryWidth)
            return null;
        int margin = Round(0.026 * BoundaryWidth);
        return (Math.Max(0, qualifyingLeft - margin), Math.Min(BoundaryWidth, qualifyingRight + margin));
    }

    private static double ColumnOccupancy(bool[] ink, int x, int top, int bottom)
    {
        int count = 0;
        for (int y = top; y < bottom; y++)
            count += ink[y * BoundaryWidth + x] ? 1 : 0;
        return count / (double)(bottom - top);
    }

    private static bool[] ContrastInk(byte[] pixels, int stride, int height, int left, int width,
        double verticalSigma, double horizontalSigma, double threshold)
    {
        var vertical = GaussianKernel(verticalSigma);
        var horizontal = GaussianKernel(horizontalSigma);
        int verticalRadius = vertical.Length / 2, horizontalRadius = horizontal.Length / 2;
        // Gaussian axes run vertically then horizontally against a half-sample reflection.
        // The single-row buffer holds the vertical pass for only the row being classified.
        var blurredRow = new double[width];
        var foreground = new bool[checked(width * height)];
        for (int y = 0; y < height; y++)
        {
            Array.Clear(blurredRow);
            for (int k = 0; k < vertical.Length; k++)
            {
                var source = pixels.AsSpan(Reflect(y + k - verticalRadius, height) * stride + left, width);
                double factor = vertical[k] / 255;
                for (int x = 0; x < width; x++)
                    blurredRow[x] += factor * source[x];
            }
            for (int x = 0; x < width; x++)
            {
                double value = 0;
                for (int k = 0; k < horizontal.Length; k++)
                    value += horizontal[k] * blurredRow[Reflect(x + k - horizontalRadius, width)];
                foreground[y * width + x] = value - pixels[y * stride + left + x] / 255.0 >= threshold;
            }
        }
        return foreground;
    }

    private static double[][] StripeProfiles(bool[] ink, int width)
    {
        var stripes = new double[StripeCount][];
        int left = 0;
        for (int i = 0; i < stripes.Length; i++)
        {
            int stripWidth = width / StripeCount + (i < width % StripeCount ? 1 : 0);
            var stripe = new double[ProfileHeight];
            for (int y = 0; y < stripe.Length; y++)
            {
                int row = y * width + left;
                int count = 0;
                for (int x = 0; x < stripWidth; x++)
                    count += ink[row + x] ? 1 : 0;
                stripe[y] = count / (double)stripWidth;
            }
            stripes[i] = stripe;
            left += stripWidth;
        }
        return stripes;
    }

    private static (int Top, int Bottom)? BodyInterval(double[][] stripes)
    {
        var central = new double[ProfileHeight];
        foreach (var stripe in stripes)
            for (int y = 0; y < central.Length; y++)
                central[y] += stripe[y];
        for (int y = 0; y < central.Length; y++)
            central[y] /= stripes.Length;
        central = Smooth(central, 1);

        int top = -1, bottom = -1;
        for (int y = 0; y < central.Length; y++)
        {
            int occupied = 0;
            for (int k = Math.Max(0, y - 9); k <= Math.Min(central.Length - 1, y + 9); k++)
                occupied += central[k] > 0.09 ? 1 : 0;
            if (occupied < 3) // Three of nineteen samples exceed 0.15 occupancy.
                continue;
            if (top < 0)
                top = y;
            bottom = y + 1;
        }
        top = Math.Max(top, 15);
        bottom = Math.Min(bottom, 785);
        return bottom > top ? (top, bottom) : null;
    }

    private static int StrongPeriod(ReadOnlySpan<double> stripe)
    {
        var backdrop = Smooth(stripe, 8);
        var flat = new double[stripe.Length];
        for (int y = 0; y < stripe.Length; y++)
            flat[y] = stripe[y] - backdrop[y];
        double mean = flat.Average();
        for (int y = 0; y < flat.Length; y++)
            flat[y] -= mean;
        var correlation = new double[flat.Length / 10 + 1];
        for (int lag = 0; lag < correlation.Length; lag++)
            for (int y = 0; y < flat.Length - lag; y++)
                correlation[lag] += flat[y] * flat[y + lag];
        if (correlation[0] <= 0)
            return 0;
        int selected = 0;
        double best = double.NegativeInfinity;
        int minimumLag = (int)Math.Ceiling(flat.Length / 85.0);
        foreach (int lag in LocalPeaks(correlation, 0, correlation.Length))
        {
            if (lag < minimumLag)
                continue;
            double rank = correlation[lag] / correlation[0] - 0.008 * lag;
            if (rank <= best)
                continue;
            best = rank;
            selected = lag;
        }
        return selected > 0 && Math.Round(correlation[selected] / correlation[0], 3) >= 0.62 ? selected : 0;
    }

    private static double[] AlignStripes(double[][] stripes, int top, int bottom, int radius)
    {
        var smoothed = stripes.Select(stripe => Smooth(stripe, 0.9)).ToArray();
        int start = top + radius;
        int count = bottom - radius - start;
        var core = new double[ProfileHeight];
        foreach (var stripe in smoothed)
        {
            int selected = -radius;
            double highest = double.NaN;
            if (count > 1)
            {
                var center = smoothed[2].AsSpan(start, count);
                for (int shift = -radius; shift <= radius; shift++)
                {
                    double match = Pearson(center, stripe.AsSpan(start + shift, count));
                    if (shift == -radius || match > highest || match == highest && Math.Abs(shift) < Math.Abs(selected))
                        (highest, selected) = (match, shift);
                }
            }
            for (int y = 0; y < core.Length; y++)
                core[y] += stripe[Math.Clamp(y + selected, 0, stripe.Length - 1)];
        }
        for (int y = 0; y < core.Length; y++)
            core[y] /= stripes.Length;
        return core;
    }

    private static double Pearson(ReadOnlySpan<double> first, ReadOnlySpan<double> second)
    {
        double firstMean = 0, secondMean = 0;
        for (int i = 0; i < first.Length; i++)
        {
            firstMean += first[i];
            secondMean += second[i];
        }
        firstMean /= first.Length;
        secondMean /= second.Length;
        double cross = 0, firstEnergy = 0, secondEnergy = 0;
        for (int i = 0; i < first.Length; i++)
        {
            double a = first[i] - firstMean, b = second[i] - secondMean;
            cross += a * b;
            firstEnergy += a * a;
            secondEnergy += b * b;
        }
        return Math.Clamp(cross / Math.Sqrt(firstEnergy * secondEnergy), -1, 1);
    }

    private static int[] FindBodyPeaks(double[] values, int top, int bottom, int distance)
    {
        var selected = new List<int>();
        foreach (int peak in LocalPeaks(values, top, bottom).OrderByDescending(i => values[i]).ThenByDescending(i => i))
            if (selected.All(i => Math.Abs(i - peak) >= distance))
                selected.Add(peak);
        return selected.Where(i => Prominence(values, top, bottom, i) >= 0.050).Order().ToArray();
    }

    private static IEnumerable<int> LocalPeaks(double[] values, int start, int end)
    {
        for (int i = start + 1; i < end - 1; i++)
        {
            if (values[i - 1] >= values[i])
                continue;
            int last = i;
            while (last + 1 < end && values[last + 1] == values[i])
                last++;
            if (last + 1 < end && values[last + 1] < values[i])
                yield return (i + last) / 2;
            i = last;
        }
    }

    private static double Prominence(double[] values, int start, int end, int peak)
    {
        double left = values[peak], right = left;
        for (int i = peak - 1; i >= start && values[i] <= values[peak]; i--)
            left = Math.Min(left, values[i]);
        for (int i = peak + 1; i < end && values[i] <= values[peak]; i++)
            right = Math.Min(right, values[i]);
        return values[peak] - Math.Max(left, right);
    }

    private static int[] LongestRun(int[] peaks, double[] core, double pitch)
    {
        var predecessor = new int[peaks.Length];
        Array.Fill(predecessor, -1);
        var length = new int[peaks.Length];
        var strength = new double[peaks.Length];
        int best = 0;
        for (int i = 0; i < peaks.Length; i++)
        {
            for (int j = i - 1; j >= 0; j--)
            {
                double gap = (peaks[i] - peaks[j]) / pitch;
                if (gap > 1.45)
                    break;
                if (gap >= 0.62 && (predecessor[i] < 0 || Better(j, predecessor[i])))
                    predecessor[i] = j;
            }
            int prior = predecessor[i];
            length[i] = prior < 0 ? 1 : length[prior] + 1;
            strength[i] = (prior < 0 ? 0 : strength[prior]) + core[peaks[i]];
            if (Better(i, best))
                best = i;
        }
        var run = new int[length[best]];
        for (int i = run.Length - 1; i >= 0; i--)
        {
            run[i] = peaks[best];
            best = predecessor[best];
        }
        return run;

        bool Better(int next, int current) =>
            length[next] > length[current] || length[next] == length[current] && strength[next] > strength[current];
    }

    private static int[]? SplitAtValleys(int[] sequence, double[] core, double pitch, int top, int bottom)
    {
        var edges = new int[sequence.Length + 1];
        edges[0] = Math.Max(top, Round(sequence[0] - 0.5 * pitch));
        for (int i = 1; i < sequence.Length; i++)
        {
            int margin = Math.Max(1, Round(0.30 * (sequence[i] - sequence[i - 1])));
            int start = sequence[i - 1] + margin, end = sequence[i] - margin;
            int valley = start;
            for (int y = start + 1; y <= end; y++)
                if (core[y] < core[valley])
                    valley = y;
            if (core[valley] > 0.78 * Math.Min(core[sequence[i - 1]], core[sequence[i]]))
                return null;
            edges[i] = valley;
        }
        edges[^1] = Math.Min(bottom, Round(sequence[^1] + 0.6 * pitch));
        return edges;
    }

    private static double[] GaussianKernel(double sigma)
    {
        int radius = (int)(4 * sigma + 0.5);
        var kernel = new double[2 * radius + 1];
        double total = 0;
        for (int k = -radius; k <= radius; k++)
            total += kernel[radius + k] = Math.Exp(-0.5 * k * k / (sigma * sigma));
        for (int i = 0; i < kernel.Length; i++)
            kernel[i] /= total;
        return kernel;
    }

    private static double[] Smooth(ReadOnlySpan<double> values, double sigma)
    {
        var kernel = GaussianKernel(sigma);
        int radius = kernel.Length / 2;
        var output = new double[values.Length];
        for (int x = 0; x < output.Length; x++)
            for (int k = 0; k < kernel.Length; k++)
                output[x] += kernel[k] * values[Reflect(x + k - radius, values.Length)];
        return output;
    }

    private static int Reflect(int index, int length)
    {
        if ((uint)index < (uint)length)
            return index;
        int period = 2 * length;
        index %= period;
        if (index < 0)
            index += period;
        return index < length ? index : period - index - 1;
    }

    private static int Round(double value) => (int)Math.Round(value);

    private const int ResampleBits = 22;
    private const int ResampleUnit = 1 << ResampleBits;
    private const int ResampleHalf = ResampleUnit / 2;

    // Separable tent filtering with scale-dependent support and an 8-bit rounded
    // intermediate. Keep a bounded cache of horizontal rows shared by overlapping vertical windows.
    internal static byte[]? ResizeLuminance(SKBitmap page, int width, int height)
    {
        if (page.Width == 0 || page.Height == 0)
            return null;
        using var pixmap = page.PeekPixels();
        if (pixmap is null)
            return null;
        bool gray = page.ColorType == SKColorType.Gray8;
        bool rgba = page.ColorType is SKColorType.Rgba8888 or SKColorType.Rgb888x;
        bool bgra = page.ColorType == SKColorType.Bgra8888;
        if (!gray && !rgba && !bgra)
            return null;

        var raw = pixmap.GetPixelSpan<byte>();
        var xFilters = ResizeFilters(page.Width, width);
        var yFilters = ResizeFilters(page.Height, height);
        var output = new byte[width * height];
        var sourceGray = new byte[page.Width];
        const int MaximumCachedRows = 16;
        int cacheSize = yFilters.Length == 0 ? 1 : Math.Min(MaximumCachedRows, yFilters.Max(f => f.Weights.Length));
        var cachedRows = new byte[width * cacheSize];
        var sourceRows = new int[cacheSize];
        Array.Fill(sourceRows, -1);
        var accumulation = new int[width];
        for (int y = 0; y < height; y++)
        {
            Array.Fill(accumulation, ResampleHalf);
            var filter = yFilters[y];
            for (int j = 0; j < filter.Weights.Length; j++)
            {
                int sourceY = filter.Start + j;
                int slot = sourceY % cacheSize;
                var resizedRow = cachedRows.AsSpan(slot * width, width);
                if (sourceY != sourceRows[slot])
                {
                    var source = raw.Slice(sourceY * pixmap.RowBytes, page.Width * pixmap.Info.BytesPerPixel);
                    if (gray)
                        source.CopyTo(sourceGray);
                    else
                        LuminanceRow(source, sourceGray, rgba);
                    ResampleRow(sourceGray, resizedRow, xFilters);
                    sourceRows[slot] = sourceY;
                }
                int weight = filter.Weights[j];
                for (int x = 0; x < width; x++)
                    accumulation[x] += resizedRow[x] * weight;
            }
            for (int x = 0; x < width; x++)
                output[y * width + x] = (byte)(accumulation[x] >> ResampleBits);
        }
        return output;
    }

    private static void LuminanceRow(ReadOnlySpan<byte> source, Span<byte> destination, bool rgba)
    {
        int redOffset = rgba ? 0 : 2, blueOffset = 2 - redOffset;
        for (int x = 0; x < destination.Length; x++)
        {
            int i = x * 4;
            destination[x] = (byte)((19595 * source[i + redOffset] + 38470 * source[i + 1] +
                7471 * source[i + blueOffset] + 32768) >> 16);
        }
    }

    private static void ResampleRow(ReadOnlySpan<byte> input, Span<byte> output, ResizeFilter[] filters)
    {
        for (int x = 0; x < output.Length; x++)
        {
            var filter = filters[x];
            int sum = ResampleHalf;
            for (int k = 0; k < filter.Weights.Length; k++)
                sum += input[filter.Start + k] * filter.Weights[k];
            output[x] = (byte)(sum >> ResampleBits);
        }
    }

    private sealed record ResizeFilter(int Start, int[] Weights);

    private static ResizeFilter[] ResizeFilters(int input, int output)
    {
        double scale = (double)input / output;
        double support = Math.Max(scale, 1);
        double frequency = 1 / support;
        var filters = new ResizeFilter[output];
        for (int i = 0; i < output; i++)
        {
            double center = (i + 0.5) * scale;
            int start = Math.Max(0, (int)(center - support + 0.5));
            int end = Math.Min(input, (int)(center + support + 0.5));
            var weights = new double[end - start];
            double sum = 0;
            for (int k = 0; k < weights.Length; k++)
                sum += weights[k] = Math.Max(0, 1 - Math.Abs((k + start - center + 0.5) * frequency));
            filters[i] = new(start, weights.Select(w => (int)(0.5 + (w / sum) * ResampleUnit)).ToArray());
        }
        return filters;
    }
}
