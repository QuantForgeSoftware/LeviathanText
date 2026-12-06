using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using SkiaSharp;

namespace LeviathanText.Layout;

/// <summary>A conservative learned-column fallback on a single bounded capture preview.</summary>
internal static class TiltedGutterRecovery
{
    private const int AnalysisWidth = 384;
    private const int MinimumSupportedStrips = 5;
    private static readonly double[] StripCenters = [.20, .32, .44, .56, .68, .80];

    internal static LayoutResult Recover(SKBitmap page, LayoutResult strict, bool rightToLeft,
        Func<SKBitmap, LayoutResult> detect)
    {
        if (strict.ColumnBoundary is not null || strict.TiltedSplit is not null || page.Width < AnalysisWidth)
            return strict;

        using var converted = page.ColorType == SKColorType.Bgra8888 ? null : page.Copy(SKColorType.Bgra8888);
        if (converted is null && page.ColorType != SKColorType.Bgra8888)
            return strict;
        var raster = converted ?? page;
        int height = (int)Math.Round((double)raster.Height * AnalysisWidth / raster.Width);
        if (height < 32 || height > 2048 || AnalysisGray(raster, height) is not { } gray)
            return strict;
        var absolute = FindGutter(raster, AbsoluteInkMask(gray), height);
        bool usedLocalContrast = absolute is null;
        if ((absolute ?? FindGutter(raster, LocalContrastMask(gray, height), height)) is not { } gutter)
            return strict;

        var paper = PaperColor(raster);
        int leftLimit = (int)Math.Round(Math.Max(gutter.At(0), gutter.At(page.Height - 1))) + 1;
        int rightOrigin = (int)Math.Round(Math.Min(gutter.At(0), gutter.At(page.Height - 1))) - 1;
        leftLimit = Math.Min(page.Width, leftLimit);
        rightOrigin = Math.Max(0, rightOrigin);
        var leftRows = DetectSide(0, leftLimit, left: true);
        var rightRows = DetectSide(rightOrigin, page.Width, left: false);
        if (!IsSupported(strict.Lines.Count, leftRows, rightRows) ||
            !ValidRows(leftRows, left: true) || !ValidRows(rightRows, left: false))
            return strict;

        int firstRegionCount = rightToLeft ? rightRows.Length : leftRows.Length;
        var ordered = rightToLeft ? rightRows.Concat(leftRows) : leftRows.Concat(rightRows);
        var lines = ordered.Select((line, index) => line with
        {
            Id = new EntityId(EntityKind.Region, $"patch{index:x4}"),
            OrderIndex = index,
        }).ToArray();
        var split = new TiltedColumnSplit(gutter.At(0), gutter.At(page.Height), firstRegionCount);
        string method = usedLocalContrast ? "contrast-gutter" : "tilted-gutter";
        string recipe = FormattableString.Invariant($"{strict.ParametersHash}:{method}-v1:{split.TopX:R}:{split.BottomX:R}:{rightToLeft}");
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(recipe)));
        return new LayoutResult(lines, $"{strict.Method}-{method}-columns", hash) { TiltedSplit = split };

        DetectedLine[] DetectSide(int start, int stop, bool left)
        {
            using var masked = new SKBitmap(new SKImageInfo(stop - start, raster.Height, SKColorType.Bgra8888, SKAlphaType.Opaque));
            masked.Erase(paper);
            var input = raster.GetPixelSpan();
            var output = masked.GetPixelSpan();
            for (int y = 0; y < raster.Height; y++)
            {
                int cut = Math.Clamp((int)Math.Ceiling(gutter.At(y)), start, stop);
                int from = left ? start : cut;
                int to = left ? cut : stop;
                input.Slice(y * raster.RowBytes + from * 4, (to - from) * 4)
                    .CopyTo(output.Slice(y * masked.RowBytes + (from - start) * 4));
            }
            masked.NotifyPixelsChanged();
            return detect(masked).Lines.Select(line => line with
            {
                Left = line.Left + start,
                Right = line.Right + start,
            }).ToArray();
        }

        bool ValidRows(IReadOnlyList<DetectedLine> rows, bool left)
        {
            int previousTop = -1;
            foreach (var row in rows)
            {
                if (row.Left < 0 || row.Left >= row.Right || row.Right > page.Width || row.Top < previousTop ||
                    row.Top < 0 || row.Top >= row.Bottom || row.Bottom > page.Height)
                    return false;
                bool centerOnLeft = (row.Left + row.Right) / 2.0 < gutter.At((row.Top + row.Bottom) / 2.0);
                if (centerOnLeft != left)
                    return false;
                previousTop = row.Top;
            }
            return true;
        }
    }

    private static bool IsSupported(int ordinaryCount, DetectedLine[] left, DetectedLine[] right)
    {
        int smaller = Math.Min(left.Length, right.Length);
        int larger = Math.Max(left.Length, right.Length);
        return smaller >= 8 && 2 * smaller >= larger && 10 * (left.Length + right.Length) >= 13 * ordinaryCount;
    }

    private static bool[] AbsoluteInkMask(byte[] gray)
    {
        var histogram = new int[256];
        foreach (byte intensity in gray)
            histogram[intensity]++;
        double threshold = Math.Clamp(Quantile(histogram, gray.Length, .90) - 34, 45, 232);
        return Array.ConvertAll(gray, value => value < threshold);
    }

    private static Gutter? FindGutter(SKBitmap raster, bool[] ink, int height)
    {
        var strips = StripCenters.Select(center => (
            Top: (int)Math.Round((center - .05) * height),
            Bottom: (int)Math.Round((center + .05) * height))).ToArray();
        Evidence? best = null;
        for (int percent = -12; percent <= 12; percent++)
        {
            int drift = (int)Math.Round(percent * AnalysisWidth / 100.0);
            var evidence = ScoreDrift(ink, height, strips, drift, Math.Abs(percent) * .0022);
            if (best is null || evidence.BetterThan(best.Value))
                best = evidence;
        }
        if (best is not { Strips: >= MinimumSupportedStrips } chosen)
            return null;

        double scale = (double)raster.Width / AnalysisWidth;
        var gutter = new Gutter(chosen.X * scale, chosen.Drift * scale, raster.Height);
        double atTop = gutter.At(0), atBottom = gutter.At(raster.Height);
        return Math.Min(atTop, atBottom) > 0 && Math.Max(atTop, atBottom) < raster.Width ? gutter : null;
    }

    private static bool[] LocalContrastMask(byte[] gray, int height)
    {
        const int sigma = 4;
        const int radius = 4 * sigma;
        const int contrast = 8;
        var weights = new double[2 * radius + 1];
        for (int offset = -radius; offset <= radius; offset++)
            weights[radius + offset] = Math.Exp(-.5 * offset * offset / (sigma * sigma));
        double mass = weights.Sum();
        for (int i = 0; i < weights.Length; i++)
            weights[i] /= mass;

        // Estimate the local paper shade before testing for writing. Only the gutter search
        // uses this mask. The detector and recognizer still receive the unmodified pixels.
        var vertical = new float[gray.Length];
        var ink = new bool[gray.Length];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < AnalysisWidth; x++)
            {
                double sum = 0;
                for (int offset = -radius; offset <= radius; offset++)
                    sum += weights[offset + radius] * gray[Reflect(y + offset, height) * AnalysisWidth + x];
                vertical[y * AnalysisWidth + x] = (float)sum;
            }
        for (int y = 0; y < height; y++)
            for (int x = 0; x < AnalysisWidth; x++)
            {
                int row = y * AnalysisWidth;
                double sum = 0;
                for (int offset = -radius; offset <= radius; offset++)
                    sum += weights[offset + radius] * vertical[row + Reflect(x + offset, AnalysisWidth)];
                ink[row + x] = gray[row + x] < (float)sum - contrast;
            }
        return ink;

        static int Reflect(int index, int extent) => index < 0 ? -index - 1 : index >= extent ? 2 * extent - index - 1 : index;
    }

    private static Evidence ScoreDrift(bool[] ink, int height, (int Top, int Bottom)[] strips, int drift, double tiltPenalty)
    {
        int begin = (int)Math.Round(.24 * AnalysisWidth), end = (int)Math.Round(.79 * AnalysisWidth);
        int narrow = Math.Max(2, (int)Math.Round(.008 * AnalysisWidth));
        int near = (int)Math.Round(.025 * AnalysisWidth), far = (int)Math.Round(.090 * AnalysisWidth);
        var supports = new int[AnalysisWidth];
        var ratios = new double[AnalysisWidth];
        var counts = new int[AnalysisWidth];
        var prefix = new int[AnalysisWidth + 1];
        foreach (var (top, bottom) in strips)
        {
            Array.Clear(counts);
            for (int y = top; y < bottom; y++)
            {
                int offset = (int)Math.Round((y / (double)(height - 1) - .5) * drift);
                int row = y * AnalysisWidth;
                for (int x = 0; x < AnalysisWidth; x++)
                    if (ink[row + Math.Clamp(x + offset, 0, AnalysisWidth - 1)])
                        counts[x]++;
            }
            for (int x = 0; x < AnalysisWidth; x++)
                prefix[x + 1] = prefix[x] + counts[x];

            for (int x = begin; x < end; x++)
            {
                double gap = Density(x - narrow, x + narrow + 1);
                double side = Math.Min(Density(x - far, x - near), Density(x + near, x + far));
                double ratio = gap / Math.Max(side, .001);
                if (side >= .035 && gap <= .038 && ratio <= .43)
                    supports[x]++;
                ratios[x] += Math.Min(ratio, 2.5);
            }

            double Density(int from, int to) => (prefix[to] - prefix[from]) / (double)((to - from) * (bottom - top));
        }

        var best = new Evidence(-1, double.PositiveInfinity, begin, drift);
        for (int x = begin; x < end; x++)
        {
            var candidate = new Evidence(supports[x], ratios[x] / strips.Length + tiltPenalty, x, drift);
            if (candidate.BetterThan(best))
                best = candidate;
        }
        return best;
    }

    private static byte[]? AnalysisGray(SKBitmap raster, int height)
    {
        var gray = new byte[AnalysisWidth * height];
        var rows = raster.GetPixelSpan();
        // Box-average pixels for a stable ink-density measure on photographs from different sources.
        for (int y = 0; y < height; y++)
        {
            int top = PixelEdge(y, raster.Height, height), bottom = PixelEdge(y + 1, raster.Height, height);
            for (int x = 0; x < AnalysisWidth; x++)
            {
                int left = PixelEdge(x, raster.Width, AnalysisWidth), right = PixelEdge(x + 1, raster.Width, AnalysisWidth);
                int sum = 0;
                for (int row = top; row < bottom; row++)
                    for (int column = left; column < right; column++)
                    {
                        int offset = row * raster.RowBytes + column * 4;
                        if (rows[offset + 3] != 255)
                            return null;
                        int blue = rows[offset], green = rows[offset + 1], red = rows[offset + 2];
                        sum += (19595 * red + 38470 * green + 7471 * blue + 32768) >> 16;
                    }
                int count = (bottom - top) * (right - left);
                gray[y * AnalysisWidth + x] = (byte)((sum + count / 2) / count);
            }
        }
        return gray;
    }

    private static int PixelEdge(int coordinate, int sourceExtent, int targetExtent) =>
        (int)(((long)coordinate * sourceExtent * 2 + targetExtent) / (2 * targetExtent));

    private static SKColor PaperColor(SKBitmap raster)
    {
        var red = new int[256];
        var green = new int[256];
        var blue = new int[256];
        int samples = 0;
        var pixels = raster.GetPixelSpan();
        int top = (int)Math.Round(raster.Height * .08), bottom = (int)Math.Round(raster.Height * .92);
        int left = (int)Math.Round(raster.Width * .09), right = (int)Math.Round(raster.Width * .91);
        for (int y = top; y < bottom; y += 4)
            for (int x = left; x < right; x += 4)
            {
                int offset = y * raster.RowBytes + x * 4;
                blue[pixels[offset]]++;
                green[pixels[offset + 1]]++;
                red[pixels[offset + 2]]++;
                samples++;
            }
        return new SKColor(Channel(red), Channel(green), Channel(blue));

        byte Channel(int[] histogram) => (byte)Math.Round(Quantile(histogram, samples, .86));
    }

    private static double Quantile(int[] histogram, int count, double fraction)
    {
        double position = (count - 1) * fraction;
        int lower = (int)position;
        int floor = ValueAt(lower), ceiling = ValueAt((int)Math.Ceiling(position));
        return floor + (ceiling - floor) * (position - lower);

        int ValueAt(int rank)
        {
            for (int value = 0; value < histogram.Length; value++)
            {
                rank -= histogram[value];
                if (rank < 0) return value;
            }
            throw new InvalidDataException("The gutter histogram does not contain every sampled pixel.");
        }
    }

    private readonly record struct Gutter(double CenterX, double Drift, int Height)
    {
        public double At(double y) => CenterX + (y / (Height - 1) - .5) * Drift;
    }

    private readonly record struct Evidence(int Strips, double Ratio, int X, int Drift)
    {
        public bool BetterThan(Evidence other) =>
            (-Strips, Ratio, Math.Abs(X - AnalysisWidth / 2), Math.Abs(Drift)).CompareTo(
                (-other.Strips, other.Ratio, Math.Abs(other.X - AnalysisWidth / 2), Math.Abs(other.Drift))) < 0;
    }
}
