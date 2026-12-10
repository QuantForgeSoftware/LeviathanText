using SkiaSharp;

namespace LeviathanText.Layout;

public static partial class BodyProfileLineRecovery
{
    public const string IsolatedMethod = "isolated-strong-ink-body-v2";

    /// <summary>
    /// Repairs a regular, high-contrast body when most existing strips extend far outside
    /// an independently measured writing area, or overlapping tall crops merge regular rows.
    /// Marginal notes and dark scan borders are
    /// not allowed to determine the full-width row profile.
    /// </summary>
    public static DenseBody ProposeIsolatedBody(SKBitmap page, IReadOnlyList<SKRectI> existing)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(existing);
        if (existing.Count < 8 || HorizontalWritingArea(page) is not { } area)
            return new("no-supported-isolated-body", 0, []);
        bool contaminatedMargins = existing.Count(r => r.Width >= 1.5 * area.Width &&
                Math.Min(r.Right, area.Right) - Math.Max(r.Left, area.Left) >= .90 * area.Width) >= .80 * existing.Count;

        // A narrow layout is only reconsidered when an overlapping outlier crop is
        // already evidence of a merge; adequate layouts avoid the shear search.
        double typicalHeight = DenseMedian(existing.Select(r => (double)r.Height));
        if (!contaminatedMargins && !existing.Any(r => r.Height >= 2.5 * typicalHeight &&
                existing.Any(other => other != r && Math.Min(r.Bottom, other.Bottom) > Math.Max(r.Top, other.Top))))
            return new("existing-layout-within-writing-area", 0, []);

        const int width = 1280, stripes = 9;
        int height = Round(page.Height * width / (double)page.Width);
        if (height < 900 || height > 2800 || ResizeLuminance(page, width, height) is not { } pixels)
            return new("unsupported-isolated-frame", 0, []);
        int left = Round(area.Left * width / (double)page.Width);
        int right = Round(area.Right * width / (double)page.Width);
        var histogram = new int[256];
        for (int y = Round(.1 * height); y < Round(.9 * height); y++)
            for (int x = left; x < right; x++) histogram[pixels[y * width + x]]++;
        int total = histogram.Sum(), threshold = ProjectionProfileLayout.Otsu(histogram, total);
        int darkCount = histogram.Take(threshold + 1).Sum(), lightCount = total - darkCount;
        if (darkCount == 0 || lightCount == 0)
            return new("no-strong-ink-separation", 0, []);
        double dark = Enumerable.Range(0, threshold + 1).Sum(i => (double)i * histogram[i]) / darkCount;
        double light = Enumerable.Range(threshold + 1, 255 - threshold).Sum(i => (double)i * histogram[i]) / lightCount;
        if (light < 180 || light - dark < 115 || darkCount < .05 * total || darkCount > .50 * total)
            return new("not-high-contrast-body", 0, []);
        int inset = Round(.08 * (right - left));
        double shear = 0, selectedShear = 0;
        if (!contaminatedMargins)
        {
            double best = double.NegativeInfinity;
            for (int step = -15; step <= 15; step++)
            {
                shear = step / 100.0;
                var trial = InkProfile(left + inset, right - inset, 3);
                var core = trial[Round(.15 * height)..Round(.83 * height)];
                double mean = core.Average();
                double contrast = core.Average(v => (v - mean) * (v - mean));
                if (contrast > best) { best = contrast; selectedShear = shear; }
            }
            shear = selectedShear;
        }
        var profile = InkProfile(left + inset, right - inset, 3);
        int pitch = DensePeriod(profile, height);
        if (pitch <= 0) return new("no-regular-body-period", 0, []);
        var peaks = DensePeaks(profile, Round(.055 * height), Round(.925 * height),
            Round(.60 * pitch), .04, .15);
        if (peaks.Length == 0) return new("no-supported-ink-rows", pitch, []);
        var rows = LongestRun(peaks, profile, pitch);
        if (rows.Length < 14 || rows.Length > 48 || rows[^1] - rows[0] < .50 * height)
            return new("insufficient-regular-body-extent", pitch, []);

        double nativePitch = pitch * page.Width / (double)width;
        bool mergedRows = rows.Length >= existing.Count + 4 &&
            existing.Any(r => r.Height >= 3 * nativePitch &&
                Math.Min(r.Right, area.Right) - Math.Max(r.Left, area.Left) >= .70 * area.Width &&
                existing.Any(other => other != r && Math.Min(r.Bottom, other.Bottom) - Math.Max(r.Top, other.Top) >= .50 * nativePitch));
        if (!contaminatedMargins && !mergedRows)
            return new("existing-layout-within-writing-area", nativePitch, []);

        var xs = Enumerable.Range(0, stripes).Select(i => left + (right - left) * i / (double)(stripes - 1)).ToArray();
        var profiles = xs.Select(x => InkProfile(Math.Max(left, Round(x - .13 * (right - left))),
            Math.Min(right, Round(x + .13 * (right - left))), 2)).ToArray();
        if (rows.Any(y => profiles.Count(p => p[y] >= .08) < 6))
            return new("insufficient-cross-body-ink-support", pitch, []);
        var cuts = new double[rows.Length + 1][];
        for (int boundary = 0; boundary <= rows.Length; boundary++)
        {
            double nominal = boundary == 0 ? rows[0] - .60 * pitch :
                boundary == rows.Length ? rows[^1] + .60 * pitch : (rows[boundary - 1] + rows[boundary]) / 2.0;
            var trace = new double[stripes];
            for (int i = 0; i < stripes; i++)
            {
                int start = Math.Max(1, Round(nominal - .20 * pitch)), end = Math.Min(height - 2, Round(nominal + .20 * pitch));
                if (end <= start) return new("isolated-trace-outside-frame", pitch, []);
                trace[i] = Enumerable.Range(start, end - start + 1).MinBy(y =>
                    profiles[i][y] + .015 * Math.Pow((y - nominal) / (.20 * pitch), 2));
            }
            cuts[boundary] = Smooth(trace, .6);
        }
        var result = new List<DenseLine>();
        for (int row = 0; row < rows.Length; row++)
        {
            if (Enumerable.Range(0, stripes).Any(i => cuts[row + 1][i] - cuts[row][i] < .45 * pitch))
                return new("collapsed-isolated-row", pitch, []);
            var polygon = xs.Select((x, i) => Point(x, cuts[row][i]))
                .Concat(Enumerable.Range(0, stripes).Reverse().Select(i => Point(xs[i], cuts[row + 1][i]))).ToArray();
            var baseline = xs.Select((x, i) => Point(x, cuts[row + 1][i] - .20 * pitch)).ToArray();
            result.Add(new(polygon, baseline));
        }
        if (mergedRows)
        {
            // A terminal continuation can be much shorter than the regular body.
            // Require a distinct edge-stripe peak and a compact, strong ink component;
            // do not invent a full-width row from the regular pitch alone.
            var tails = new List<(int Y, double Strength)>();
            foreach (var edge in new[] { InkProfile(left, left + Round(.24 * (right - left)), 2),
                         InkProfile(right - Round(.24 * (right - left)), right, 2) })
                foreach (int y in DensePeaks(edge, rows[^1] + Round(.65 * pitch),
                             Math.Min(height - 1, rows[^1] + Round(1.50 * pitch)), Round(.50 * pitch), .08, .18))
                    if (profile[y] < .15) tails.Add((y, edge[y]));
            if (tails.Count > 0)
            {
                int y = tails.MaxBy(t => t.Strength).Y;
                var columnInk = new double[right - left];
                int low = y - Round(.22 * pitch), high = y + Round(.22 * pitch);
                for (int x = left; x < right; x++)
                    for (int yy = low; yy <= high; yy++)
                        columnInk[x - left] += pixels[Math.Clamp(Round(yy + shear * (x - (left + right) / 2.0)), 0, height - 1) * width + x] <= threshold ? 1.0 / (high - low + 1) : 0;
                columnInk = Smooth(columnInk, 3);
                var active = Enumerable.Range(0, columnInk.Length).Where(x => columnInk[x] >= .20).ToArray();
                if (active.Length > 0)
                {
                    int a = active[0], b = active[^1];
                    bool compact = b - a >= .09 * (right - left) && b - a <= .40 * (right - left) &&
                        (a <= .15 * (right - left) || b >= .85 * (right - left)) &&
                        active.Zip(active.Skip(1)).All(p => p.Second - p.First <= .05 * (right - left));
                    if (compact)
                    {
                        double l = Math.Max(left, left + a - .015 * (right - left));
                        double r = Math.Min(right, left + b + .015 * (right - left));
                        double top = y - .43 * pitch, bottom = y + .43 * pitch;
                        result.Add(new([Point(l, top), Point(r, top), Point(r, bottom), Point(l, bottom)],
                            [Point(l, y + .23 * pitch), Point(r, y + .23 * pitch)]));
                    }
                }
            }
        }
        return new("supported-isolated-strong-ink-body", pitch * page.Width / (double)width, result);

        double[] InkProfile(int l, int r, double sigma)
        {
            var p = new double[height];
            for (int y = 0; y < height; y++)
                for (int x = l; x < r; x++) p[y] += pixels[Math.Clamp(Round(y + shear * (x - (left + right) / 2.0)), 0, height - 1) * width + x] <= threshold ? 1.0 / (r - l) : 0;
            return Smooth(p, sigma);
        }
        SKPointI Point(double x, double y) => new(Round(x * page.Width / width), Round((y + shear * (x - (left + right) / 2.0)) * page.Height / height));
    }
}
