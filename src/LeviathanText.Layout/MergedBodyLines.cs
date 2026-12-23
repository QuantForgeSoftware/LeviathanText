using SkiaSharp;

namespace LeviathanText.Layout;

/// <summary>Finds a seam between two sustained rows inside an existing body crop.</summary>
public static class MergedBodyLines
{
    public readonly record struct Seam(int LeftY, int RightY, int SupportingStrips)
    {
        public int RowAt(int column, int span) =>
            (LeftY * (span - column) + RightY * column + span / 2) / span;
    }

    private const int StripCount = 9;

    /// <summary>Checks whether a shallow, detached footer has only right-edge ink.</summary>
    public static bool IsRightCatchword(SKBitmap page, LayoutResult layout)
    {
        var lines = layout.Lines;
        if (lines.Count < 5 || layout.ColumnBoundary is not null || layout.VerticalColumns.Count > 1
            || layout.TiltedSplit is not null)
            return false;
        var footer = lines[^1];
        var body = lines.Take(lines.Count - 1).ToArray();
        double height = Median(body.Select(line => (double)line.Height));
        int left = (int)Median(body.Select(line => (double)line.Left));
        int right = (int)Median(body.Select(line => (double)line.Right));
        int width = right - left;
        if (width < 60 || footer.Top < page.Height * .82 || footer.Height < 5
            || footer.Bottom > page.Height || footer.Height > .43 * height
            || footer.Top - body[^1].Bottom < .30 * height)
            return false;

        double central = 0, edge = 0;
        int start = Math.Max(0, Math.Max(left, footer.Left));
        int end = Math.Min(page.Width, Math.Min(right, footer.Right));
        int step = Math.Max(1, width / 250);
        int split = right - (int)(.24 * width);
        for (int x = start; x < end; x += step)
        {
            int brightest = 0, darkest = 255;
            for (int y = footer.Top; y < footer.Bottom; y++)
            {
                int gray = Luminance(page.GetPixel(x, y));
                brightest = Math.Max(brightest, gray);
                darkest = Math.Min(darkest, gray);
            }
            // A uniformly dark page border is not ink on parchment.
            if (brightest < 120)
                continue;
            int contrast = Math.Max(0, brightest - darkest - 36);
            if (x < split) central += contrast;
            else edge += contrast;
        }
        return edge >= 320 && edge > 1.9 * central;
    }

    public static IReadOnlyDictionary<int, Seam> Find(SKBitmap page, LayoutResult layout)
        => FindSplits(page, layout, threeRows: false).ToDictionary(pair => pair.Key, pair => pair.Value[0]);

    public static IReadOnlyDictionary<int, Seam[]> FindTriples(SKBitmap page, LayoutResult layout)
        => FindSplits(page, layout, threeRows: true);

    private static Dictionary<int, Seam[]> FindSplits(SKBitmap page, LayoutResult layout, bool threeRows)
    {
        var lines = layout.Lines;
        if (lines.Count < 5 || layout.ColumnBoundary is not null || layout.VerticalColumns.Count > 1
            || layout.TiltedSplit is not null)
            return [];

        double height = Median(lines.Select(line => (double)line.Height));
        double width = Median(lines.Select(line => (double)(line.Right - line.Left)));
        double pitch = Median(lines.Zip(lines.Skip(1), (a, b) => (b.Top + b.Bottom - a.Top - a.Bottom) / 2.0)
            .Where(value => value > 0));
        var seams = new Dictionary<int, Seam[]>();
        if (height < 8 || pitch < 12 || width < 60)
            return seams;

        for (int i = 0; i < lines.Count; i++)
        {
            var box = lines[i];
            if (box.Height < (threeRows ? 2.65 : 1.55) * height
                || box.Height > (threeRows ? 3.6 : 2.85) * pitch
                || (threeRows && box.Height < 1.90 * pitch)
                || box.Right - box.Left < .72 * width || box.Left < 0 || box.Top < 0
                || box.Right > page.Width || box.Bottom > page.Height)
                continue;

            // The halves must stay in the original crop and outside adjacent rows.
            if (i > 0 && box.Top < lines[i - 1].Bottom
                || i + 1 < lines.Count && box.Bottom > lines[i + 1].Top)
                continue;
            if (!threeRows)
            {
                if (Estimate(page, box, pitch) is { } seam)
                    seams.Add(i, [seam]);
            }
            else if (Estimate(page, box, pitch, .17, .46) is { } first
                     && Estimate(page, box, pitch, .54, .84) is { } second
                     && Math.Min(second.LeftY - first.LeftY, second.RightY - first.RightY) >= .43 * pitch)
                seams.Add(i, [first, second]);
        }
        return seams;
    }

    private static Seam? Estimate(SKBitmap page, DetectedLine box, double pitch,
        double windowStart = .29, double windowEnd = .71)
    {
        var samples = new List<(double X, int Y)>();
        int width = box.Right - box.Left;
        int height = box.Height;
        for (int strip = 0; strip < StripCount; strip++)
        {
            int left = box.Left + (int)(width * (.04 + .92 * strip / StripCount));
            int right = box.Left + (int)(width * (.04 + .92 * (strip + 1) / StripCount));
            double[] ink = Profile(page, left, right, box.Top, height);
            var y = FindValley(ink, pitch, windowStart, windowEnd);
            if (y is not null)
                samples.Add(((left + right - 1) * .5 - box.Left, y.Value));
        }

        // Short marginal or catchword runs cannot supply supporting evidence across
        // most of the body width, even when they appear in the same vertical band.
        if (samples.Count < 5 || samples[^1].X - samples[0].X < width * .48)
            return null;

        int span = width - 1;
        var slopes = new List<double>();
        for (int i = 0; i < samples.Count; i++)
            for (int j = i + 1; j < samples.Count; j++)
                if (samples[j].X - samples[i].X >= width * .25)
                    slopes.Add((samples[j].Y - samples[i].Y) / (samples[j].X - samples[i].X));
        double slope = Median(slopes);
        double intercept = Median(samples.Select(point => point.Y - slope * point.X));
        var inliers = samples.Where(point =>
            Math.Abs(point.Y - intercept - slope * point.X) <= Math.Max(3, pitch * .14)).ToArray();
        if (inliers.Length < 5 || inliers[^1].X - inliers[0].X < width * .48)
            return null;
        int first = (int)Math.Round(intercept);
        int last = (int)Math.Round(intercept + slope * span);
        int minimum = Math.Max(4, (int)Math.Ceiling(.31 * pitch));
        if (Math.Min(first, last) < minimum || Math.Max(first, last) > height - minimum)
            return null;
        var seam = new Seam(box.Top + first, box.Top + last, inliers.Length);
        return IsClearSeam(page, box, seam) ? seam : null;
    }

    private static bool IsClearSeam(SKBitmap page, DetectedLine box, Seam seam)
    {
        int width = box.Right - box.Left;
        int step = Math.Max(1, width / 180);
        var profile = new double[box.Height];
        var column = new int[box.Height];
        var sorted = new int[box.Height];
        double seamInk = 0;
        for (int x = 0; x < width; x += step)
        {
            for (int y = 0; y < column.Length; y++)
                column[y] = Luminance(page.GetPixel(box.Left + x, box.Top + y));
            column.CopyTo(sorted, 0);
            Array.Sort(sorted);
            int paper = sorted[sorted.Length * 86 / 100];
            if (paper < 126)
                continue;
            for (int y = 0; y < column.Length; y++)
                profile[y] += Math.Max(0, paper - column[y] - 26);
            int cut = seam.RowAt(x, width - 1) - box.Top;
            seamInk += Math.Max(0, paper - column[cut] - 26);
        }
        Array.Sort(profile);
        // Agreement between local valleys is insufficient when the fitted seam
        // itself cuts through a strong row, as it can in a three-row crop.
        double foreground = profile[profile.Length * 85 / 100];
        return foreground > 0 && seamInk <= .42 * foreground;
    }

    private static int Luminance(SKColor color) =>
        (54 * color.Red + 183 * color.Green + 19 * color.Blue) >> 8;

    private static double[] Profile(SKBitmap page, int left, int right, int top, int height)
    {
        int step = Math.Max(1, (right - left) / 54);
        int columns = (right - left + step - 1) / step;
        var luminance = new int[height * columns];
        var histogram = new int[256];
        for (int y = 0; y < height; y++)
            for (int x = left, column = 0; x < right; x += step, column++)
            {
                int gray = Luminance(page.GetPixel(x, top + y));
                luminance[y * columns + column] = gray;
                histogram[gray]++;
            }

        int target = luminance.Length * 84 / 100, cumulative = 0, paper = 0;
        while (paper < 255 && (cumulative += histogram[paper]) <= target)
            paper++;
        int threshold = Math.Max(18, (int)(paper * .11));
        var raw = new double[height];
        for (int y = 0; y < height; y++)
            for (int column = 0; column < columns; column++)
                raw[y] += Math.Max(0, paper - threshold - luminance[y * columns + column]) / (double)columns;

        int radius = Math.Max(1, height / 42);
        var profile = new double[height];
        for (int y = 0; y < height; y++)
        {
            int start = Math.Max(0, y - radius), end = Math.Min(height - 1, y + radius);
            for (int k = start; k <= end; k++)
                profile[y] += raw[k] / (end - start + 1);
        }
        return profile;
    }

    private static int? FindValley(double[] ink, double pitch, double windowStart, double windowEnd)
    {
        int height = ink.Length;
        int? best = null;
        double cost = double.PositiveInfinity;
        int reach = Math.Max(4, (int)(.78 * pitch));
        for (int y = (int)Math.Ceiling(windowStart * height); y <= windowEnd * height; y++)
        {
            int clearance = Math.Max(2, height / 48);
            int upper = Peak(ink, Math.Max(0, y - reach), y - clearance);
            int lower = Peak(ink, y + clearance, Math.Min(height - 1, y + reach));
            double floor = Math.Min(ink[upper], ink[lower]);
            if (floor < 2.3 || floor < .31 * Math.Max(ink[upper], ink[lower])
                || lower - upper < .52 * pitch || lower - upper > 1.50 * pitch
                || ink[y] > .52 * floor)
                continue;
            double local = ink[y] / floor + .48 * Math.Abs(y / (double)height - (windowStart + windowEnd) / 2);
            if (local < cost)
            {
                cost = local;
                best = y;
            }
        }
        return best;
    }

    private static int Peak(double[] values, int first, int last)
    {
        int peak = first;
        for (int i = first + 1; i <= last; i++)
            if (values[i] > values[peak])
                peak = i;
        return peak;
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return sorted.Length == 0 ? 0 : (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2;
    }
}
