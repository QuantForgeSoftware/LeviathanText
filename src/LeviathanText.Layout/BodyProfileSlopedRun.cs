using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Layout;

public static partial class BodyProfileLineRecovery
{
    private const int MaxSlopedProfileHeight = 2400;

    /// <summary>Horizontal reference lines and their common native-frame slope correction.</summary>
    public sealed record SlopedRun(IReadOnlyList<SKRectI> Lines, LineSlopeCropper.Correction Correction);

    /// <summary>
    /// Proposes a regular sloped writing body when the existing geometry contains distributed
    /// fusions. Use the returned reference lines with their shared correction.
    /// </summary>
    public static SlopedRun? ProposeSlopedRun(SKBitmap page, IReadOnlyList<SKRectI> existing)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(existing);
        if (existing.Count < 12 || existing.Any(box => box.Left < 0 || box.Top < 0 ||
            box.Right > page.Width || box.Bottom > page.Height || box.Width <= 0 || box.Height <= 0))
            return null;

        double typical = SlopedMedian(existing.Select(box => box.Height));
        if (existing.Count(box => box.Height > 2.0 * typical) < 3)
            return null;
        var reliable = existing.Where(box => box.Height >= 0.47 * typical).ToArray();
        int left = Round(SlopedMedian(reliable.Select(box => box.Left)));
        int right = Round(SlopedMedian(reliable.Select(box => box.Right)));
        int width = right - left;
        double scale = ProfileWidth / (double)page.Width;
        double scaledHeight = page.Height * scale;
        if (width < 2 || scaledHeight < 1 || scaledHeight > MaxSlopedProfileHeight)
            return null;
        int height = Round(scaledHeight);
        int top = Round(reliable.Min(box => box.Top) * scale);
        int bottom = Round(reliable.Max(box => box.Bottom) * scale);
        int sampleLeft = Round((left + width * (1 - 0.86) / 2) * scale);
        int sampleRight = Round((right - width * (1 - 0.86) / 2) * scale);
        if (FitSlopedProfile(page, height, sampleLeft, sampleRight, top, bottom) is not { } profile)
            return null;
        var (stripes, centers, pitch, slope) = profile;
        double drift = Math.Abs(slope) * width * scale;
        if (drift > 1.75 * pitch)
            return null;

        double anchor = (left + (double)right - 1) / 2;
        var (core, aligned) = AlignSlopedProfiles(stripes, centers, anchor * scale, slope);
        var peaks = SlopedPeaks(core, top, bottom, Math.Max(1, Round(0.55 * pitch)), 0.13);
        var individual = aligned.Select(stripe => SlopedPeaks(stripe, top, bottom,
            Math.Max(1, Round(0.50 * pitch)), 0.11)).ToArray();
        var rows = peaks.Where(center => individual.Count(stripe =>
            stripe.Any(y => Math.Abs(y - center) <= 0.22 * pitch)) >= 4).ToArray();
        if (rows.Length < existing.Count + 4 || rows[^1] - rows[0] < 0.74 * (bottom - top))
            return null;
        int regular = rows.Zip(rows.Skip(1)).Count(pair =>
            pair.Second - pair.First >= 0.62 * pitch && pair.Second - pair.First <= 1.38 * pitch);
        if (regular / (double)(rows.Length - 1) < 0.87)
            return null;

        var edges = SlopedEdges(rows, core, pitch, scale);
        if (edges[0] < 0 || edges[^1] > page.Height)
            return null;
        int padding = (int)Math.Ceiling(drift / 2 / scale) + 8;
        var band = new SKRectI(left, Math.Max(0, edges[0] - padding), right, Math.Min(page.Height, edges[^1] + padding));
        var correction = new LineSlopeCropper.Correction(band, left, right - 1, anchor, slope);
        var lines = new SKRectI[rows.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            int a = edges[i], b = edges[i + 1];
            if (b <= a)
                return null;
            lines[i] = new(left, a, right, b);
            try
            {
                LineSlopeCropper.Validate(page.Width, page.Height,
                    [new(left, a), new(right, a), new(right, b), new(left, b)], correction);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
        return new(lines, correction);
    }

    /// <summary>Checks whether bounded writing slope and an oversized crop support trying a second detector.</summary>
    public static bool HasFusedSlopedLines(SKBitmap preview, IReadOnlyList<DetectedLine> lines,
        int sourceWidth, int sourceHeight)
    {
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count < 12 || sourceWidth <= 0 || sourceHeight <= 0 || preview.Width <= 0 || preview.Height <= 0 ||
            lines.Any(line => !SingleColumnLayoutSelection.WithinFrame(line, preview.Width, preview.Height)))
            return false;

        double typical = SlopedMedian(lines.Select(line => line.Height));
        if (!lines.Any(line => line.Height > 2.0 * typical))
            return false;

        var reliable = lines.Where(line => line.Height >= 0.47 * typical).ToArray();
        double scaleX = ProfileWidth / (double)preview.Width;
        double scaledHeight = ProfileWidth * (sourceHeight / (double)sourceWidth);
        if (scaledHeight < 1 || scaledHeight > MaxSlopedProfileHeight)
            return false;
        double scaleY = scaledHeight / preview.Height;
        double left = SlopedMedian(reliable.Select(line => line.Left));
        double right = SlopedMedian(reliable.Select(line => line.Right));
        double width = right - left;
        int sampleLeft = Round((left + 0.07 * width) * scaleX);
        int sampleRight = Round((right - 0.07 * width) * scaleX);
        int top = Round(reliable.Min(line => line.Top) * scaleY);
        int bottom = Round(reliable.Max(line => line.Bottom) * scaleY);
        if (FitSlopedProfile(preview, Round(scaledHeight), sampleLeft, sampleRight, top, bottom) is not { } profile)
            return false;

        double gradient = Math.Abs(profile.Slope);
        return gradient >= Math.Tan(Math.PI / 180) && gradient * width * scaleX <= 1.75 * profile.Pitch;
    }

    /// <summary>Checks that a candidate reduces the longest crop without reducing the number of crops.</summary>
    public static bool ShortensTallestCropWithoutLosingRows(IReadOnlyList<DetectedLine> primary,
        IReadOnlyList<DetectedLine> alternate, int imageWidth, int imageHeight) =>
        primary.Count > 0 && alternate.Count >= primary.Count &&
        alternate.All(line => SingleColumnLayoutSelection.WithinFrame(line, imageWidth, imageHeight)) &&
        alternate.Max(line => line.Height) < primary.Max(line => line.Height);

    private static (double[][] Stripes, double[] Centers, double Pitch, double Slope)? FitSlopedProfile(
        SKBitmap page, int height, int left, int right, int top, int bottom)
    {
        if (right - left < StripeCount || ResizeLuminance(page, ProfileWidth, height) is not { } luminance)
            return null;
        var ink = ContrastInk(luminance, ProfileWidth, height, 0, ProfileWidth, 5, 1.5, 0.065);
        var (stripes, centers) = SlopedStripeProfiles(ink, height, left, right);
        if (SlopedPitch(stripes, height, top, bottom) is not { } pitch ||
            SlopedGradient(stripes, centers, top, bottom, pitch) is not { } slope)
            return null;
        return (stripes, centers, pitch, slope);
    }

    private static double SlopedMedian(IEnumerable<int> values)
    {
        var ordered = values.Order().ToArray();
        return (ordered[(ordered.Length - 1) / 2] + (double)ordered[ordered.Length / 2]) / 2;
    }

    private static (double[][] Stripes, double[] Centers) SlopedStripeProfiles(bool[] ink, int height, int left, int right)
    {
        var stripes = new double[StripeCount][];
        var centers = new double[StripeCount];
        int width = right - left, column = left;
        for (int i = 0; i < stripes.Length; i++)
        {
            int size = width / StripeCount + (i < width % StripeCount ? 1 : 0);
            centers[i] = column + (size - 1) / 2.0;
            var density = new double[height];
            for (int y = 0; y < height; y++)
            {
                int offset = y * ProfileWidth + column, count = 0;
                for (int x = 0; x < size; x++)
                    count += ink[offset + x] ? 1 : 0;
                density[y] = count / (double)size;
            }
            stripes[i] = Smooth(density, 0.95);
            column += size;
        }
        return (stripes, centers);
    }

    private static double? SlopedPitch(double[][] stripes, int height, int top, int bottom)
    {
        int low = (int)Math.Ceiling(height * 0.016), high = (int)Math.Floor(height * 0.055);
        int length = bottom - high - top;
        if (high - low < 2 || length < 2)
            return null;

        var votes = new List<int>(StripeCount);
        foreach (var stripe in stripes)
        {
            var original = stripe.AsSpan(top, length);
            var correlations = new double[high - low + 1];
            for (int lag = low; lag <= high; lag++)
                correlations[lag - low] = Pearson(original, stripe.AsSpan(top + lag, length));
            foreach (int peak in LocalPeaks(correlations, 0, correlations.Length))
            {
                if (correlations[peak] < 0.38 || !double.IsFinite(correlations[peak]))
                    continue;
                votes.Add(low + peak);
                break;
            }
        }
        if (votes.Count < 4)
            return null;
        double pitch = SlopedMedian(votes);
        return votes.Any(period => Math.Abs(period - pitch) > 0.12 * pitch) ? null : pitch;
    }

    private static double? SlopedGradient(double[][] stripes, double[] centers, int top, int bottom, double pitch)
    {
        int radius = Round(0.44 * pitch);
        int start = top + radius, length = bottom - radius - start;
        if (length < 2)
            return null;
        var offsets = new int[StripeCount];
        for (int i = 1; i < stripes.Length; i++)
        {
            var first = stripes[i - 1].AsSpan(start, length);
            var correlations = new double[2 * radius + 1];
            double best = double.NegativeInfinity;
            int offset = 0;
            for (int shift = -radius; shift <= radius; shift++)
            {
                double score = Pearson(first, stripes[i].AsSpan(start + shift, length));
                correlations[shift + radius] = score;
                if (score > best || score == best && Math.Abs(shift) < Math.Abs(offset))
                    (best, offset) = (score, shift);
            }
            double runnerUp = -1;
            for (int shift = -radius; shift <= radius; shift++)
            {
                if (Math.Abs(shift - offset) >= 0.15 * pitch && correlations[shift + radius] > runnerUp)
                    runnerUp = correlations[shift + radius];
            }
            if (best < 0.58 || best - runnerUp < 0.025)
                return null;
            offsets[i] = offsets[i - 1] + offset;
        }

        double centerX = centers.Average(), centerShift = offsets.Average();
        double cross = 0, horizontalEnergy = 0;
        for (int i = 0; i < centers.Length; i++)
        {
            double dx = centers[i] - centerX;
            cross += dx * (offsets[i] - centerShift);
            horizontalEnergy += dx * dx;
        }
        double gradient = cross / horizontalEnergy;
        for (int i = 0; i < centers.Length; i++)
            if (Math.Abs(offsets[i] - (centerShift + gradient * (centers[i] - centerX))) > 0.16 * pitch)
                return null;
        return gradient;
    }

    private static (double[] Core, double[][] Aligned) AlignSlopedProfiles(double[][] stripes, double[] centers,
        double anchor, double slope)
    {
        int height = stripes[0].Length;
        var aligned = new double[StripeCount][];
        for (int i = 0; i < StripeCount; i++)
        {
            var stripe = stripes[i];
            var shifted = new double[height];
            double offset = slope * (centers[i] - anchor);
            for (int y = 0; y < shifted.Length; y++)
            {
                double at = y + offset;
                if (at < 0 || at > height - 1)
                    continue;
                int first = (int)at;
                shifted[y] = first == height - 1 ? stripe[first] :
                    stripe[first] + (stripe[first + 1] - stripe[first]) * (at - first);
            }
            aligned[i] = shifted;
        }
        var core = new double[height];
        Span<double> sample = stackalloc double[StripeCount];
        for (int y = 0; y < height; y++)
        {
            for (int i = 0; i < sample.Length; i++)
                sample[i] = aligned[i][y];
            sample.Sort();
            core[y] = sample[sample.Length / 2];
        }
        return (core, aligned);
    }

    private static int[] SlopedPeaks(double[] profile, int top, int bottom, int distance, double prominenceFraction)
    {
        var range = profile[top..bottom];
        Array.Sort(range);
        double prominence = prominenceFraction * (SlopedQuantile(range, 0.95) - SlopedQuantile(range, 0.15));
        var selected = new List<int>();
        foreach (int peak in LocalPeaks(profile, top, bottom).OrderByDescending(i => profile[i]).ThenByDescending(i => i))
            if (selected.All(i => Math.Abs(i - peak) >= distance))
                selected.Add(peak);
        return selected.Where(i => Prominence(profile, top, bottom, i) >= prominence).Order().ToArray();
    }

    private static double SlopedQuantile(double[] sorted, double fraction)
    {
        double index = (sorted.Length - 1) * fraction;
        int below = (int)index;
        return sorted[below] + (sorted[(int)Math.Ceiling(index)] - sorted[below]) * (index - below);
    }

    private static int[] SlopedEdges(int[] rows, double[] core, double pitch, double scale)
    {
        var edges = new int[rows.Length + 1];
        edges[0] = Round((rows[0] - Round(0.56 * pitch)) / scale);
        int margin = Math.Max(2, Round(0.19 * pitch));
        for (int i = 1; i < rows.Length; i++)
        {
            int first = rows[i - 1], second = rows[i], middle = (first + second) / 2;
            int start = Math.Min(first + margin, middle);
            int end = Math.Max(second - margin, middle + 1);
            int valley = start;
            for (int y = start + 1; y < end; y++)
                if (core[y] < core[valley])
                    valley = y;
            edges[i] = Round(valley / scale);
        }
        edges[^1] = Round((rows[^1] + Round(0.60 * pitch)) / scale);
        return edges;
    }
}
