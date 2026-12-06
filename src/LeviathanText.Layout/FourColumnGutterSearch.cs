using SkiaSharp;

namespace LeviathanText.Layout;

/// <summary>Find three vertical guides in a regular four-column writing layout.</summary>
internal static class FourColumnGutterSearch
{
    private const int AnalysisWidth = 480;
    private const int GaussianRadius = 16;
    private const double StripHalfHeight = .049;
    private static readonly double[] StripCenters = [.20, .32, .44, .56, .68, .80];
    private static readonly double[] GaussianWeights = Enumerable.Range(-GaussianRadius, GaussianRadius * 2 + 1)
        .Select(x => Math.Exp(-.5 * x * x / 16)).ToArray();
    private static readonly double GaussianScale = 1.0 / GaussianWeights.Sum();

    internal sealed record Prediction(int[] Gutters, double Score);

    public static Prediction? Propose(SKBitmap source)
    {
        // A landscape spread can have two writing columns on each facing page.
        if ((long)source.Width * 3 > (long)source.Height * 4)
            return null;
        int height = (int)Math.Round((double)source.Height * AnalysisWidth / source.Width);
        if (source.Width < AnalysisWidth || height is < 32 or > 2048)
            return null;
        using var preview = new SKBitmap(AnalysisWidth, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(preview))
            canvas.DrawBitmap(source, new SKRect(0, 0, AnalysisWidth, height),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

        byte[] gray = new byte[height * AnalysisWidth];
        int[] histogram = new int[256];
        var raster = preview.GetPixelSpan();
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < AnalysisWidth; x++)
            {
                int index = y * preview.RowBytes + x * 4;
                if (raster[index + 3] != 255)
                    return null;
                byte grayValue = (byte)((19595 * raster[index + 2] + 38470 * raster[index + 1] + 7471 * raster[index] + 32768) >> 16);
                histogram[grayValue]++;
                gray[y * AnalysisWidth + x] = grayValue;
            }
        }
        GC.KeepAlive(preview);
        double rank = (gray.Length - 1) * .60;
        double fraction = rank - Math.Floor(rank);
        double paper = OrderStatistic(histogram, (int)Math.Floor(rank)) * (1 - fraction)
            + OrderStatistic(histogram, (int)Math.Ceiling(rank)) * fraction;
        double threshold = paper - 34;
        int firstRow = (int)Math.Round((StripCenters[0] - StripHalfHeight) * height);
        int lastRow = (int)Math.Round((StripCenters[^1] + StripHalfHeight) * height);
        var horizontal = HorizontalBackground(gray, height, firstRow, lastRow);
        Span<double> background = stackalloc double[AnalysisWidth];
        var localTotals = new double[StripCenters.Length][];
        var absoluteTotals = new double[StripCenters.Length][];
        for (int band = 0; band < StripCenters.Length; band++)
        {
            int top = (int)Math.Round((StripCenters[band] - StripHalfHeight) * height);
            int bottom = (int)Math.Round((StripCenters[band] + StripHalfHeight) * height);
            var localCounts = new int[AnalysisWidth];
            var absoluteCounts = new int[AnalysisWidth];
            for (int y = top; y < bottom; y++)
            {
                background.Clear();
                for (int dy = -GaussianRadius; dy <= GaussianRadius; dy++)
                {
                    double weight = GaussianWeights[dy + GaussianRadius];
                    var neighbor = horizontal.AsSpan(Math.Clamp(y + dy, 0, height - 1) * AnalysisWidth, AnalysisWidth);
                    for (int x = 0; x < AnalysisWidth; x++)
                        background[x] += weight * neighbor[x];
                }
                var row = gray.AsSpan(y * AnalysisWidth, AnalysisWidth);
                for (int x = 0; x < AnalysisWidth; x++)
                {
                    float blurred = (float)(background[x] * GaussianScale);
                    if (row[x] >= 13 && blurred - row[x] >= 8) localCounts[x]++;
                    if (row[x] < threshold) absoluteCounts[x]++;
                }
            }
            localTotals[band] = RunningDensities(localCounts, bottom - top);
            absoluteTotals[band] = RunningDensities(absoluteCounts, bottom - top);
        }

        Prediction? best = null;
        int begin = (int)Math.Round(.12 * AnalysisWidth), finish = (int)Math.Round(.88 * AnalysisWidth);
        double[][][] densityMasks = [localTotals, absoluteTotals];
        for (int pitch = 70; pitch <= 130; pitch += 2)
        {
            int radius = (int)Math.Round(pitch * .09);
            foreach (var bands in densityMasks)
            {
                double[] scores = GutterScores(bands, pitch, begin, finish);
                var peaks = new int[AnalysisWidth];
                for (int x = begin; x < finish; x++)
                {
                    double peak = double.NegativeInfinity;
                    for (int candidate = x - radius; candidate <= x + radius; candidate++)
                    {
                        double score = scores[candidate] - .002 * Math.Abs(candidate - x);
                        if (score <= peak) continue;
                        peak = score;
                        peaks[x] = candidate;
                    }
                }
                for (int first = begin; first + 2 * pitch < finish; first++)
                {
                    int second = first + pitch, third = second + pitch;
                    int a = peaks[first], b = peaks[second], c = peaks[third];
                    if (a - pitch / 2.0 < .035 * AnalysisWidth || c + pitch / 2.0 > .965 * AnalysisWidth)
                        continue;
                    double weakest = Math.Min(scores[a], Math.Min(scores[b], scores[c]));
                    if (weakest < .16) continue;
                    double penalty = .002 * (Math.Abs(a - first) + Math.Abs(b - second) + Math.Abs(c - third));
                    double score = .7 * (scores[a] + scores[b] + scores[c]) / 3 + .3 * weakest - penalty;
                    if (score > (best?.Score ?? .27))
                        best = new Prediction([ToPreview(a), ToPreview(b), ToPreview(c)], score);
                }
            }
        }
        return best is not null && HasWideBrightArea(gray, height, paper) ? null : best;

        int ToPreview(int x) => (int)Math.Round(x * source.Width / (double)AnalysisWidth);
    }

    private static int OrderStatistic(int[] histogram, int rank)
    {
        for (int i = 0; i < histogram.Length; i++)
        {
            rank -= histogram[i];
            if (rank < 0) return i;
        }
        return 255;
    }

    private static bool HasWideBrightArea(byte[] gray, int height, double paper)
    {
        // Dark camera borders can make two facing pages look portrait-shaped.
        const int leftSample = 58, rightSample = AnalysisWidth - leftSample;
        int topSample = (int)Math.Round(.20 * height), bottomSample = (int)Math.Round(.80 * height);
        double threshold = .55 * paper;
        int top = height, bottom = 0;
        Span<int> brightColumns = stackalloc int[AnalysisWidth];
        brightColumns.Clear();
        for (int y = 0; y < height; y++)
        {
            int brightInRow = 0;
            bool sampleColumns = y >= topSample && y < bottomSample;
            var row = gray.AsSpan(y * AnalysisWidth, AnalysisWidth);
            for (int x = 0; x < AnalysisWidth; x++)
            {
                if (row[x] < threshold) continue;
                if (x >= leftSample && x < rightSample) brightInRow++;
                if (sampleColumns) brightColumns[x]++;
            }
            if (brightInRow < .70 * (rightSample - leftSample)) continue;
            top = Math.Min(top, y);
            bottom = y + 1;
        }

        int left = AnalysisWidth, right = 0;
        for (int x = 0; x < AnalysisWidth; x++)
        {
            if (brightColumns[x] < .72 * (bottomSample - topSample)) continue;
            left = Math.Min(left, x);
            right = x + 1;
        }
        int brightHeight = bottom - top, brightWidth = right - left;
        return brightHeight >= height / 5 && brightWidth >= AnalysisWidth / 5 && brightWidth * 3 > brightHeight * 4;
    }

    private static double[] GutterScores(double[][] totals, int pitch, int begin, int finish)
    {
        int gapRadius = Math.Max(1, (int)Math.Round(pitch * .04));
        int neighborRadius = (int)Math.Round(pitch * .13);
        int offset = (int)Math.Round(pitch * .28);
        var gutter = new double[AnalysisWidth];
        Span<double> ratios = stackalloc double[StripCenters.Length];
        for (int x = begin; x < finish; x++)
        {
            int supported = 0;
            for (int band = 0; band < ratios.Length; band++)
            {
                var density = totals[band];
                double ink = Math.Min(WindowMean(density, x - offset, neighborRadius),
                    WindowMean(density, x + offset, neighborRadius));
                double relative = (ink - WindowMean(density, x, gapRadius)) / Math.Max(ink, .028);
                if (ink >= .035 && relative >= .28) supported++;
                ratios[band] = Math.Max(relative, -.60);
            }
            if (supported < 4) continue;
            ratios.Sort();
            gutter[x] = ratios[2] * .85 + ratios[3] * .15;
        }
        return gutter;
    }

    private static double[] RunningDensities(int[] counts, int rows)
    {
        var totals = new double[counts.Length + 1];
        for (int i = 0; i < counts.Length; i++)
            totals[i + 1] = totals[i] + (double)counts[i] / rows;
        return totals;
    }

    // The search starts and ends far enough inboard for the largest neighbor window.
    private static double WindowMean(double[] totals, int x, int radius)
        => (totals[x + radius + 1] - totals[x - radius]) / (radius * 2 + 1);

    private static float[] HorizontalBackground(byte[] gray, int height, int firstRow, int lastRow)
    {
        var horizontal = new float[gray.Length];
        // The vertical pass samples only the writing strips and their neighboring rows.
        for (int y = Math.Max(0, firstRow - GaussianRadius); y < Math.Min(height, lastRow + GaussianRadius); y++)
        {
            var row = gray.AsSpan(y * AnalysisWidth, AnalysisWidth);
            for (int x = 0; x < AnalysisWidth; x++)
            {
                double weighted = 0;
                if (x >= GaussianRadius && x < AnalysisWidth - GaussianRadius)
                {
                    var window = row.Slice(x - GaussianRadius, GaussianWeights.Length);
                    for (int i = 0; i < window.Length; i++)
                        weighted += GaussianWeights[i] * window[i];
                }
                else
                {
                    for (int dx = -GaussianRadius; dx <= GaussianRadius; dx++)
                        weighted += GaussianWeights[dx + GaussianRadius] * row[Math.Clamp(x + dx, 0, AnalysisWidth - 1)];
                }
                horizontal[y * AnalysisWidth + x] = (float)(weighted * GaussianScale);
            }
        }
        return horizontal;
    }
}
