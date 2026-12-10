using SkiaSharp;

namespace LeviathanText.Layout;

public static partial class BodyProfileLineRecovery
{
    public const string DenseMethod = "dense-body-adjacent-stripes-v1";
    public sealed record DenseLine(SKPointI[] Polygon, SKPointI[] Baseline);
    public sealed record DenseBody(string Reason, double Pitch, IReadOnlyList<DenseLine> Lines);

    /// <summary>
    /// Source-only fallback for severely incomplete dense single-column bodies. A consensus
    /// of narrow vertical strips seeds a regular run; neighboring strips trace its curvature.
    /// Existing complete layouts and sparse or ambiguous writing are left untouched.
    /// </summary>
    public static DenseBody ProposeDenseBody(SKBitmap page, int existingRows)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (existingRows < 0 || existingRows >= 12 || page.Width < 1 || page.Height < 1)
            return new("existing-layout-not-severely-incomplete", 0, []);
        const int width = 1280, count = 13;
        int height = Round(page.Height * width / (double)page.Width);
        if (height < 900 || height > 2800 || ResizeLuminance(page, width, height) is not { } pixels)
            return new("unsupported-image-frame", 0, []);
        var shade = DenseShade(pixels, width, height);
        var ink = new double[pixels.Length];
        for (int i = 0; i < ink.Length; i++)
            ink[i] = Math.Clamp((shade[i] - pixels[i] - 2.5) / 30, 0, 1) * Math.Clamp((shade[i] - 112) / 32, 0, 1);
        var energy = new double[width];
        int a = Round(height * .18), b = Round(height * .83);
        for (int x = 0; x < width; x++)
            for (int y = a; y < b; y++) energy[x] += ink[y * width + x] / (b - a);
        energy = Smooth(energy, 9);
        double strength = DenseMedian(energy[(width / 3)..(2 * width / 3)]);
        if (strength < .015) return new("weak-writing-body", 0, []);
        var active = Enumerable.Range(Round(.05 * width), Round(.93 * width))
            .Where(x => energy[x] >= .44 * strength).ToArray();
        var groups = new List<(int Left, int Right)>();
        foreach (int x in active)
        {
            if (groups.Count == 0 || x - groups[^1].Right > Math.Max(10, width / 100)) groups.Add((x, x));
            else groups[^1] = (groups[^1].Left, x);
        }
        if (groups.Count == 0) return new("no-writing-body", 0, []);
        var body = groups.MaxBy(g => g.Right - g.Left);
        if (body.Right - body.Left < .40 * width || body.Right - body.Left > .86 * width ||
            groups.Count(g => g.Right - g.Left >= .14 * width) != 1)
            return new("ambiguous-writing-body", 0, []);
        int left = Math.Max(Round(.013 * width), body.Left - Round(.013 * width));
        int right = Math.Min(width - Round(.013 * width), body.Right + Round(.013 * width));
        var xs = new double[count];
        var strips = new double[count][];
        for (int i = 0; i < count; i++)
        {
            double low = left + (right - left) * i / (double)count;
            double high = left + (right - left) * (i + 1) / (double)count;
            xs[i] = (low + high) / 2;
            int l = Round(low), r = Round(high);
            var profile = new double[height];
            for (int y = 0; y < height; y++)
                for (int x = l; x < r; x++) profile[y] += ink[y * width + x] / (r - l);
            profile = Smooth(profile, 1.3);
            var background = Smooth(profile, 14);
            for (int y = 0; y < height; y++) profile[y] -= background[y];
            var magnitude = profile.Select(Math.Abs).Order().ToArray();
            double scale = Math.Max(.023, SlopedQuantile(magnitude, .86));
            strips[i] = profile.Select(v => v / scale).ToArray();
        }
        int[] core = Enumerable.Range(3, 7).ToArray();
        var periods = core.Select(i => DensePeriod(strips[i], height)).Where(p => p > 0).Order().ToArray();
        if (periods.Length < 5) return new("insufficient-period-consensus", 0, []);
        double pitch = DenseMedian(periods.Select(p => (double)p));
        if (pitch > height * .022 || periods.Count(p => Math.Abs(p - pitch) <= .20 * pitch) < 5)
            return new("not-a-dense-regular-body", pitch, []);
        var runs = core.Select(i => (Strip: i, Rows: DenseRun(strips[i], height, pitch))).ToArray();
        int typicalCount = (int)DenseMedian(runs.Select(r => (double)r.Rows.Length));
        if (typicalCount < 40 || typicalCount > 90 || typicalCount < 4 * existingRows ||
            runs.Count(r => Math.Abs(r.Rows.Length - typicalCount) <= 2) < 5)
            return new("insufficient-dense-run-consensus", pitch, []);
        var selected = runs.Where(r => r.Rows.Length == typicalCount)
            .MinBy(r => DenseDispersion(r.Rows));
        var rows = selected.Rows;
        if (rows[^1] - rows[0] < .60 * height)
            return new("insufficient-body-extent", pitch, []);
        const int traceCount = 25;
        var traceXs = Enumerable.Range(0, traceCount).Select(i => xs[0] + (xs[^1] - xs[0]) * i / (traceCount - 1)).ToArray();
        var traces = new double[traceCount][];
        for (int i = 0; i < traceCount; i++)
        {
            int l = Round(traceXs[i] - (right - left) / 52.0), r = Round(traceXs[i] + (right - left) / 52.0);
            var profile = new double[height];
            for (int y = 0; y < height; y++)
                for (int x = l; x < r; x++) profile[y] += ink[y * width + x] / (r - l);
            profile = Smooth(profile, 1.3);
            var background = Smooth(profile, 14);
            for (int y = 0; y < height; y++) profile[y] -= background[y];
            var magnitude = profile.Select(Math.Abs).Order().ToArray();
            double scale = Math.Max(.023, SlopedQuantile(magnitude, .86));
            traces[i] = profile.Select(v => v / scale).ToArray();
        }
        int seed = selected.Strip * 2;
        var tracked = rows.Select(y => Enumerable.Repeat((double)y, traceCount).ToArray()).ToArray();
        foreach (int direction in new[] { -1, 1 })
        {
            for (int i = seed + direction; i >= 0 && i < traceCount; i += direction)
            {
                int[] peaks = DensePeaks(traces[i], 1, height - 1, Math.Max(2, Round(.36 * pitch)), 0, double.NegativeInfinity);
                var shifts = new double[rows.Length];
                for (int row = 0; row < rows.Length; row++)
                {
                    double prior = tracked[row][i - direction];
                    double velocity = Math.Abs(i - seed) < 2 ? 0 : DenseMedian(
                        Enumerable.Range(Math.Max(0, row - 2), Math.Min(rows.Length, row + 3) - Math.Max(0, row - 2))
                        .Select(r => tracked[r][i - direction] - tracked[r][i - 2 * direction]));
                    int radius = Round(.4 * pitch);
                    int start = Math.Max(radius, Round(prior - 3 * pitch));
                    int end = Math.Min(height - radius, Round(prior + 3 * pitch));
                    if (end - start < 3) return new("tracking-window-outside-source-frame", pitch, []);
                    double best = double.NegativeInfinity;
                    for (int shift = -radius; shift <= radius; shift++)
                    {
                        double correlation = Pearson(traces[i - direction].AsSpan(start, end - start),
                            traces[i].AsSpan(start + shift, end - start));
                        double score = correlation - .004 * Math.Pow(shift - velocity, 2);
                        if (score > best) { best = score; shifts[row] = shift; }
                    }
                }
                shifts = Smooth(shifts, 1.2);
                for (int row = 0; row < rows.Length; row++)
                {
                    double predicted = tracked[row][i - direction] + shifts[row];
                    var candidates = peaks.Where(p => Math.Abs(p - predicted) <= .18 * pitch).ToArray();
                    double peak = candidates.Length == 0 ? predicted : candidates.MaxBy(p =>
                        traces[i][p] - .7 * Math.Pow((p - predicted) / (.18 * pitch), 2));
                    tracked[row][i] = .25 * peak + .75 * predicted;
                }
            }
        }
        for (int row = 0; row < rows.Length; row++) tracked[row] = Smooth(tracked[row], .6);
        xs = traceXs;
        var result = new List<DenseLine>();
        for (int row = 0; row < rows.Length; row++)
        {
            var top = new double[traceCount]; var bottom = new double[traceCount];
            for (int i = 0; i < traceCount; i++)
            {
                double center = tracked[row][i];
                top[i] = Math.Max(center - .48 * pitch, row == 0 ? 0 : (center + tracked[row - 1][i]) / 2 + .3);
                bottom[i] = Math.Min(center + .48 * pitch, row == rows.Length - 1 ? height - 1 : (center + tracked[row + 1][i]) / 2 - .3);
                if (bottom[i] - top[i] < .25 * pitch) return new("crossing-or-collapsed-traces", pitch, []);
            }
            double[] polygonX = [left, .. xs, right];
            double[] polygonTop = [ExtendLeft(top), .. top, ExtendRight(top)];
            double[] polygonBottom = [ExtendLeft(bottom), .. bottom, ExtendRight(bottom)];
            if (polygonTop.Zip(polygonBottom).Any(p => p.Second - p.First < .25 * pitch))
                return new("collapsed-trace-endpoint", pitch, []);
            var polygon = polygonX.Zip(polygonTop, Point).Concat(polygonX.Reverse().Zip(polygonBottom.Reverse(), Point)).ToArray();
            var baselineY = xs.Select((x, i) => Math.Min(bottom[i] - .5, tracked[row][i] + .18 * pitch)).ToArray();
            var baseline = polygonX.Zip(new[] { ExtendLeft(baselineY) }.Concat(baselineY).Append(ExtendRight(baselineY)), Point).ToArray();
            if (polygon.Concat(baseline).Any(p => p.X < 0 || p.X > page.Width || p.Y < 0 || p.Y > page.Height))
                return new("trace-outside-source-frame", pitch, []);
            result.Add(new(polygon, baseline));
        }
        return new("supported-dense-body", pitch * page.Width / width, result);
        double ExtendLeft(double[] y) => y[0] + (y[0] - y[1]) * (xs[0] - left) / (xs[1] - xs[0]);
        double ExtendRight(double[] y) => y[^1] + (y[^1] - y[^2]) * (right - xs[^1]) / (xs[^1] - xs[^2]);
        SKPointI Point(double x, double y) => new(Round(x * page.Width / width), Round(y * page.Height / height));
    }

    private static double[] DenseShade(byte[] pixels, int width, int height)
    {
        var horizontal = new double[pixels.Length];
        for (int y = 0; y < height; y++)
        {
            var row = new double[width];
            for (int x = 0; x < width; x++) row[x] = pixels[y * width + x];
            Smooth(row, 7).CopyTo(horizontal, y * width);
        }
        var result = new double[pixels.Length];
        for (int x = 0; x < width; x++)
        {
            var column = new double[height];
            for (int y = 0; y < height; y++) column[y] = horizontal[y * width + x];
            column = Smooth(column, 7);
            for (int y = 0; y < height; y++) result[y * width + x] = column[y];
        }
        return result;
    }

    private static int DensePeriod(double[] profile, int height)
    {
        int start = Round(.13 * height), end = Round(.85 * height);
        int low = Round(.009 * height), high = Round(.037 * height);
        var correlation = new double[high + 1];
        for (int lag = 0; lag <= high; lag++)
            for (int y = start; y + lag < end; y++) correlation[lag] += profile[y] * profile[y + lag];
        if (correlation[0] <= 0) return 0;
        var peaks = LocalPeaks(correlation, low, high).ToArray();
        return peaks.Length == 0 ? 0 : peaks.MaxBy(p => correlation[p] / correlation[0] - .002 * (p - low));
    }

    private static int[] DenseRun(double[] profile, int height, double pitch)
    {
        var peaks = DensePeaks(profile, Round(.055 * height), Round(.925 * height), Round(.55 * pitch), .35, .15);
        return peaks.Length == 0 ? [] : LongestRun(peaks, profile, pitch);
    }

    private static int[] DensePeaks(double[] values, int top, int bottom, int distance, double prominence, double minimum)
    {
        var separated = new List<int>();
        foreach (int p in LocalPeaks(values, top, bottom).OrderByDescending(p => values[p]))
            if (separated.All(q => Math.Abs(p - q) >= distance)) separated.Add(p);
        return separated.Where(p => values[p] >= minimum && Prominence(values, top, bottom, p) >= prominence).Order().ToArray();
    }

    private static double DenseMedian(IEnumerable<double> values)
    {
        var ordered = values.Order().ToArray();
        return (ordered[(ordered.Length - 1) / 2] + ordered[ordered.Length / 2]) / 2;
    }

    private static double DenseDispersion(int[] rows)
    {
        var gaps = rows.Zip(rows.Skip(1), (a, b) => (double)(b - a)).ToArray();
        double mean = gaps.Average();
        return gaps.Sum(g => (g - mean) * (g - mean)) / gaps.Length;
    }
}
