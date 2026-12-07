using System.Buffers;
using LeviathanText.Imaging;
using SkiaSharp;
using Row = LeviathanText.Layout.ColumnLineRecovery.Row;

namespace LeviathanText.Layout;

/// <summary>Find missing writing immediately above an established column sequence.</summary>
internal static class LeadingColumnRows
{
    public static IEnumerable<Row> Propose(SKBitmap source, IReadOnlyList<Row> existing,
        int left, int right, int columnNumber, int columnCount)
    {
        const int anchors = 7;
        if (existing.Count < anchors)
            yield break;
        var head = existing.OrderBy(row => row.Center).Take(anchors).ToArray();
        var centers = head.Select(row => row.Center).ToArray();
        var steps = centers.Zip(centers.Skip(1), (first, second) => second - first).ToArray();
        double nominal = Median(steps);
        double[] valid = steps.Where(step => step >= .78 * nominal && step <= 1.22 * nominal).ToArray();
        if (valid.Length < 4 || nominal < 20 || nominal > .08 * source.Height)
            yield break;
        double pitch = Median(valid);
        int minX = (int)Math.Ceiling(left + 8 + (columnNumber > 1 ? .45 * pitch : 0));
        int maxX = (int)Math.Floor(right - 8 - (columnNumber < columnCount ? .45 * pitch : 0));
        int x1 = Math.Max(minX, (int)Math.Round(Median(head.Select(row => row.Left))));
        int x2 = Math.Min(maxX, (int)Math.Round(Median(head.Select(row => row.Right))));
        int width = x2 - x1;
        if (width < 5 * pitch)
            yield break;

        int y1 = Math.Max(0, (int)Math.Floor(centers[0] - 3.6 * pitch));
        int y2 = Math.Min(source.Height, (int)Math.Ceiling(centers[0] + 3.5 * pitch));
        byte[] ink = ExtractInk(source, new SKRectI(x1, y1, x2, y2), pitch);
        int height = y2 - y1;
        var profiles = new double[5][];
        var sampleX = new double[5];
        var minimum = new double[5];
        for (int strip = 0; strip < profiles.Length; strip++)
        {
            int a = (int)Math.Round(width * (.06 + strip * .176));
            int b = (int)Math.Round(width * (.06 + (strip + 1) * .176));
            sampleX[strip] = (a + b) / 2.0;
            var profile = new double[height];
            for (int y = 0; y < height; y++)
            {
                int dark = 0;
                for (int x = a; x < b; x++)
                    dark += ink[y * width + x];
                profile[y] = (double)dark / (b - a);
            }
            profiles[strip] = Smooth(profile, .055 * pitch);
            var known = new List<double>(3);
            foreach (double anchor in centers.Take(3))
            {
                int first = Math.Max(0, (int)Math.Round(anchor - y1 - .30 * pitch));
                int last = Math.Min(height, (int)Math.Round(anchor - y1 + .30 * pitch));
                if (first < last)
                    known.Add(profiles[strip][Peak(profiles[strip], first, last)]);
            }
            if (known.Count < 2)
                yield break;
            minimum[strip] = Math.Max(.040, .35 * Median(known));
        }

        int cutoff = Crop(source, head[0]).Top;
        int expansion = (int)Math.Round(.95 * pitch);
        var occupied = existing.Select(row => Crop(source, row)).ToList();
        for (int distance = 1; distance <= 3; distance++)
        {
            double estimate = centers[0] - distance * pitch - y1;
            int first = Math.Max(0, (int)Math.Round(estimate - .32 * pitch));
            int last = Math.Min(Math.Min(height, cutoff - y1), (int)Math.Round(estimate + .32 * pitch));
            if (first >= last)
                yield break;

            var votes = new List<SKPoint>(5);
            for (int strip = 0; strip < profiles.Length; strip++)
            {
                int peak = Peak(profiles[strip], first, last);
                if (profiles[strip][peak] >= minimum[strip])
                    votes.Add(new SKPoint((float)sampleX[strip], peak));
            }
            if (FitSlope(votes, pitch, width) is not { } fit)
                yield break;
            double opposite = fit.Origin + fit.Slope * width;
            int top = (int)Math.Round(Math.Min(fit.Origin, opposite) + y1 - .29 * pitch);
            int bottom = (int)Math.Round(Math.Max(fit.Origin, opposite) + y1 + .28 * pitch);
            if (top < y1 || bottom > y2 || bottom <= top || CrossesPaperEdge(ink, width, top - y1, bottom - y1))
                yield break;

            // The inset keeps the gutter out of detection. Use the whole column for the crop.
            var band = new Row(Math.Max(left + 8, x1 - expansion), top,
                Math.Min(right - 8, x2 + expansion), bottom);
            var padded = Crop(source, band);
            if (padded.Bottom > cutoff || occupied.Any(other =>
                Math.Max(padded.Left, other.Left) < Math.Min(padded.Right, other.Right)
                && Math.Max(padded.Top, other.Top) < Math.Min(padded.Bottom, other.Bottom)))
                yield break;
            occupied.Add(padded);
            cutoff = padded.Top;
            yield return band;
        }
    }

    private static SKRectI Crop(SKBitmap source, Row row)
    {
        var planned = LineCropper.PlanCrop(source.Width, source.Height,
            [new((float)row.Left, (float)row.Top), new((float)row.Right, (float)row.Bottom)]);
        return new SKRectI(planned.Left, planned.Top, planned.Left + planned.Width, planned.Top + planned.Height);
    }

    private static byte[] ExtractInk(SKBitmap source, SKRectI box, double pitch)
    {
        using var subset = new SKBitmap();
        if (!source.ExtractSubset(subset, box))
            throw new InvalidDataException("Could not read the registered column's upper writing area.");
        using var raw = subset.Copy(SKColorType.Bgra8888)
            ?? throw new InvalidDataException("Could not decode upper writing colors.");
        using var background = new SKBitmap(raw.Info);
        using var filter = SKImageFilter.CreateBlur((float)(.19 * pitch), (float)(.19 * pitch), SKShaderTileMode.Mirror);
        using (var paint = new SKPaint { ImageFilter = filter })
        using (var canvas = new SKCanvas(background))
        {
            canvas.DrawBitmap(raw, new SKPoint(0, 0), new SKSamplingOptions(SKFilterMode.Linear), paint);
            canvas.Flush();
        }

        var screen = new byte[checked(box.Width * box.Height)];
        var pixels = raw.GetPixelSpan();
        var local = background.GetPixelSpan();
        for (int y = 0; y < box.Height; y++)
        for (int x = 0; x < box.Width; x++)
        {
            int rawShade = Gray(pixels, y * raw.RowBytes + 4 * x);
            int backgroundShade = Gray(local, y * background.RowBytes + 4 * x);
            screen[y * box.Width + x] = backgroundShade - rawShade >= 13 ? (byte)1 : (byte)0;
        }
        GC.KeepAlive(raw);
        GC.KeepAlive(background);
        return screen;
    }

    private static int Gray(ReadOnlySpan<byte> pixels, int offset)
        => (19595 * pixels[offset + 2] + 38470 * pixels[offset + 1] + 7471 * pixels[offset] + 32768) >> 16;

    private static int Peak(double[] profile, int first, int last)
    {
        int best = first;
        for (int y = first + 1; y < last; y++)
            if (profile[y] > profile[best])
                best = y;
        return best;
    }

    private static double[] Smooth(double[] profile, double sigma)
    {
        int radius = (int)Math.Round(4 * sigma);
        var kernel = Enumerable.Range(-radius, 2 * radius + 1)
            .Select(x => Math.Exp(-.5 * x * x / (sigma * sigma))).ToArray();
        double scale = 1 / kernel.Sum();
        var smooth = new double[profile.Length];
        for (int y = 0; y < profile.Length; y++)
        for (int i = -radius; i <= radius; i++)
        {
            int index = y + i;
            if (index < 0) index = -index - 1;
            else if (index >= profile.Length) index = 2 * profile.Length - index - 1;
            smooth[y] += profile[index] * kernel[i + radius] * scale;
        }
        return smooth;
    }

    private readonly record struct Axis(double Slope, double Origin, int Support, double Error);

    private static Axis? FitSlope(IReadOnlyList<SKPoint> votes, double pitch, int width)
    {
        Axis? result = null;
        for (int a = 0; a < votes.Count; a++)
        for (int b = a + 1; b < votes.Count; b++)
        {
            double slope = (votes[b].Y - votes[a].Y) / (double)(votes[b].X - votes[a].X);
            if (Math.Abs(slope) * width > .52 * pitch)
                continue;
            double origin = votes[a].Y - slope * votes[a].X;
            int supported = 0;
            double error = 0;
            foreach (var vote in votes)
            {
                double deviation = Math.Abs(vote.Y - slope * vote.X - origin);
                if (deviation <= .12 * pitch)
                {
                    supported++;
                    error += deviation;
                }
            }
            if (supported >= 4 && (result is null || supported > result.Value.Support
                || supported == result.Value.Support && error < result.Value.Error))
                result = new Axis(slope, origin, supported, error);
        }
        return result;
    }

    private static bool CrossesPaperEdge(byte[] ink, int width, int top, int bottom)
    {
        int height = bottom - top, count = checked(width * height);
        byte[] read = ArrayPool<byte>.Shared.Rent(count);
        int[] queue = ArrayPool<int>.Shared.Rent(count);
        try
        {
            ink.AsSpan(top * width, count).CopyTo(read);
            for (int start = 0; start < count; start++)
            {
                if (read[start] == 0)
                    continue;
                int head = 0, tail = 1, left = width, right = 0;
                read[start] = 0;
                queue[0] = start;
                while (head < tail)
                {
                    int pixel = queue[head++];
                    int x = pixel % width, y = pixel / width;
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    if (right - left + 1 >= .21 * width)
                        return true;
                    for (int r = Math.Max(0, y - 1); r <= Math.Min(height - 1, y + 1); r++)
                    for (int c = Math.Max(0, x - 1); c <= Math.Min(width - 1, x + 1); c++)
                    {
                        int next = r * width + c;
                        if (read[next] != 0)
                        {
                            read[next] = 0;
                            queue[tail++] = next;
                        }
                    }
                }
            }
            return false;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(read);
            ArrayPool<int>.Shared.Return(queue);
        }
    }

    private static double Median(IEnumerable<double> rows)
    {
        double[] values = rows.Order().ToArray();
        return .5 * (values[(values.Length - 1) / 2] + values[values.Length / 2]);
    }
}
