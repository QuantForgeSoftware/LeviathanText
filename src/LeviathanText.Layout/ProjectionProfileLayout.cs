using LeviathanText.Contracts;
using SkiaSharp;

namespace LeviathanText.Layout;

/// <summary>
/// A detected layout element in one coordinate frame (project-plan §4: regions, baselines,
/// reading order). Reading order is a validated linear order for this module; the graph
/// model with alternatives arrives with the trainable order module.
/// </summary>
public sealed record DetectedLine
{
    public required EntityId Id { get; init; }
    public required int Top { get; init; }
    public required int Bottom { get; init; }
    public required int Left { get; init; }
    public required int Right { get; init; }
    public int OrderIndex { get; init; }

    /// <summary>Mean ink density inside the band (0..1) — a bounded, defined heuristic signal, not scholarly certainty.</summary>
    public double InkDensity { get; init; }

    public int Height => Bottom - Top;

    public override string ToString() => $"line[{Top}..{Bottom}] x[{Left}..{Right}] density={InkDensity:0.###}";
}

/// <summary>Separator at the upper and lower edges of the detector frame, with its first region's line count in reading order.</summary>
public readonly record struct TiltedColumnSplit(double TopX, double BottomX, int FirstRegionLineCount);

/// <summary>One vertical slice in detector pixels, with its number of consecutive lines in reading order.</summary>
public readonly record struct DetectedColumn(int Left, int Right, int LineCount);

public sealed record LayoutResult(IReadOnlyList<DetectedLine> Lines, string Method, string ParametersHash)
{
    /// <summary>Accepted gutter separator in detector image pixels.</summary>
    public int? ColumnBoundary { get; init; }

    /// <summary>Accepted tilted gutter in detector image pixels.</summary>
    public TiltedColumnSplit? TiltedSplit { get; init; }

    /// <summary>Accepted vertical slices, listed in reading order.</summary>
    public IReadOnlyList<DetectedColumn> VerticalColumns { get; init; } = [];
}

/// <summary>
/// Automatic layout detection, first module: horizontal projection-profile line
/// segmentation on a binarized page (todo Phase 1: baseline/layout inference — the
/// smallest honest baseline for single-column documentary pages).
///
/// Contract notes:
/// - Confidence is <see cref="Confidence.None"/> for now: the projection heuristic has
///   no probability semantics; fabricating one is forbidden (domain-and-pipeline §4).
/// - Multi-column, curved and marginal layouts are NOT handled and are recorded as
///   unsupported conditions, not silently mis-segmented.
/// </summary>
public static class ProjectionProfileLayout
{
    public sealed record Options
    {
        /// <summary>Binarization threshold (luminance); ink is darker.</summary>
        public float InkThreshold { get; init; } = 0.55f;

        /// <summary>A band is a line candidate only when its peak row density exceeds this.</summary>
        public float MinRowDensity { get; init; } = 0.02f;

        /// <summary>Minimum band height in pixels (rejects specks).</summary>
        public int MinLineHeight { get; init; } = 6;

        /// <summary>Rows below this density split bands (valley threshold as fraction of peak).</summary>
        public float ValleyFraction { get; init; } = 0.15f;

        /// <summary>
        /// Drop implausibly faint bands: density below half the page's median band density.
        /// Dev-selected on M02a dev pages (later reported on held-out pages: precision
        /// 0.335→0.381, recall unchanged). Disable to reproduce the unfiltered baseline.
        /// </summary>
        public bool FilterImplausibleLines { get; init; } = true;

        /// <summary>
        /// Opt-in two-column split on a clear vertical gutter. The page is banded per column
        /// and ordered left-to-right; without a credible gutter (or with fewer than two lines
        /// on either side) the result is the unchanged single-column baseline. This is a
        /// geometric helper, not a learned region model or a rotated-layout claim.
        /// </summary>
        public bool DetectColumns { get; init; }

        /// <summary>When columns are detected, order the right column before the left (RTL).</summary>
        public bool RightToLeftColumns { get; init; }
    }

    public static LayoutResult Detect(SKBitmap page, Options? options = null)
    {
        options ??= new Options();
        var raster = new LayoutRaster(page);
        int height = raster.Height;
        int pixelSize = raster.BytesPerPixel, rowBytes = raster.RowBytes;
        var (area, inkThreshold) = MeasureWritingArea(raster);
        int areaLeft = area.Left, areaRight = area.Right, areaTop = area.Top, areaBottom = area.Bottom;

        // Banding is a function of an x-range so the same measured
        // procedure runs over the whole page or over each side of an opt-in column gutter.
        int nextLineId = 0;
        List<DetectedLine> ExtractBands(int xLeft, int xRight)
        {
            var rowDensity = new double[height];
            for (int row = areaTop; row < areaBottom; row++)
            {
                int ink = 0;
                int offset = row * rowBytes + xLeft * pixelSize;
                for (int col = xLeft; col < xRight; col++, offset += pixelSize)
                    if (raster.Luminance(offset) < inkThreshold) ink++;
                rowDensity[row] = (double)ink / Math.Max(1, xRight - xLeft);
            }

            // Smooth (moving average) to bridge intraline gaps and suppress speck noise.
            int smoothWindow = Math.Max(1, height / 150);
            var smoothed = MovingAverage(rowDensity, smoothWindow);

            // Bands split at rows below an adaptive threshold between the LOCAL BACKGROUND
            // and the local peak. (Peak-only fractions fail on real scans: the parchment
            // texture floor is ~1/3 of the letter peaks, so peak*0.15 < floor and every
            // row looks like text.)
            int localWindow = Math.Max(20, height / 12);
            var bands = new List<DetectedLine>();
            int start = -1;
            for (int row = areaTop; row <= areaBottom; row++)
            {
                double localPeak = LocalPeak(smoothed, row, localWindow, areaTop, areaBottom);
                double localFloor = LocalFloor(smoothed, row, localWindow, areaTop, areaBottom);
                double splitAt = Math.Max(options.MinRowDensity,
                    localFloor + (localPeak - localFloor) * options.ValleyFraction);
                bool inBand = row < areaBottom && smoothed[row] >= splitAt;
                if (inBand && start < 0) start = row;
                if (!inBand && start >= 0)
                {
                    int end = row; // exclusive
                    if (end - start >= options.MinLineHeight && localPeak > 0)
                    {
                        var (left, right, density) = BandExtent(raster, start, end, inkThreshold, xLeft, xRight);
                        if (right > left)
                            bands.Add(new DetectedLine
                            {
                                Id = new EntityId(EntityKind.Region, $"lay{nextLineId++:x4}"),
                                Top = start,
                                Bottom = end,
                                Left = left,
                                Right = right,
                                OrderIndex = bands.Count,
                                InkDensity = density,
                            });
                    }
                    start = -1;
                }
            }
            return bands;
        }

        void FilterWeakBands(List<DetectedLine> bands)
        {
            if (!options.FilterImplausibleLines || bands.Count <= 2)
                return;
            // Drop bands far below this page's own median ink density.
            var medianDensity = Median(bands.Select(line => line.InkDensity));
            if (medianDensity > 0)
                bands.RemoveAll(line => line.InkDensity < 0.5 * medianDensity);
        }

        List<DetectedLine>? lines = null;
        int? columnBoundary = options.DetectColumns
            ? FindColumnBoundary(raster, areaLeft, areaRight, areaTop, areaBottom, inkThreshold)
            : null;
        if (columnBoundary is { } boundary)
        {
            var left = ExtractBands(areaLeft, boundary);
            var right = ExtractBands(boundary, areaRight);
            if (left.Count >= 2 && right.Count >= 2)
            {
                List<DetectedLine> split = options.RightToLeftColumns ? [.. right, .. left] : [.. left, .. right];
                FilterWeakBands(split);
                int leftCount = split.Count(line => line.Right <= boundary);
                if (leftCount >= 2 && split.Count - leftCount >= 2)
                    lines = split;
            }
        }
        if (lines is null)
        {
            columnBoundary = null;
            nextLineId = 0;
            lines = ExtractBands(areaLeft, areaRight);
            FilterWeakBands(lines);
        }
        for (int index = 0; index < lines.Count; index++)
            if (lines[index].OrderIndex != index)
                lines[index] = lines[index] with { OrderIndex = index };

        var parametersHash = HashOf(options, inkThreshold);
        var method = columnBoundary is null ? nameof(ProjectionProfileLayout) : $"{nameof(ProjectionProfileLayout)}-columns";
        return new LayoutResult(lines, method, parametersHash) { ColumnBoundary = columnBoundary };
    }

    internal static int? FindColumnBoundary(SKBitmap page)
    {
        var raster = new LayoutRaster(page);
        var (area, inkThreshold) = MeasureWritingArea(raster);
        return FindColumnBoundary(raster, area.Left, area.Right, area.Top, area.Bottom, inkThreshold);
    }

    private static (SKRectI Area, float InkThreshold) MeasureWritingArea(LayoutRaster raster)
    {
        int width = raster.Width, height = raster.Height, pixelSize = raster.BytesPerPixel;
        int rowPadding = raster.RowBytes - width * pixelSize;
        int sampleStride = Math.Max(1, (width * height) / 200_000);
        var histogram = new int[256];
        int sampled = 0;
        for (int p = 0; p < width * height; p += sampleStride)
        {
            int offset = p * pixelSize;
            if (rowPadding != 0)
                offset += (p / width) * rowPadding;
            float luminance = raster.Luminance(offset);
            histogram[(int)(luminance * 255f)]++;
            sampled++;
        }

        // Calibrate to the paper tone, which is more stable than Otsu in scans with dark surrounds.
        float paper = RowFeatureExtractor.Percentile(histogram, sampled, 0.95);
        float inkThreshold = Math.Clamp(paper - 0.12f, 0.05f, 0.90f);
        var (left, top, right, bottom) = RowFeatureExtractor.ContentBounds(raster);
        int trimX = (int)((right - left) * 0.02);
        int trimY = (int)((bottom - top) * 0.02);
        return (new SKRectI(left + trimX, top + trimY, right - trimX, bottom - trimY), inkThreshold);
    }

    /// <summary>
    /// Find a credible two-column gutter by confirming a clear vertical valley across several
    /// horizontal strips, with sustained ink on both sides in each strip. An optional source-ink
    /// preview can reject gutters that exist only in amplified bleed-through or shading.
    /// </summary>
    private static int? FindColumnBoundary(LayoutRaster raster,
        int areaLeft, int areaRight, int areaTop, int areaBottom, float inkThreshold)
    {
        int width = areaRight - areaLeft;
        if (width < 80 || areaBottom - areaTop < 30) return null;
        if (FindConfirmedGutter(raster, areaLeft, width, areaTop, areaBottom, inkThreshold) is not { } gutter)
            return null;
        int selected = areaLeft + (int)Math.Round(gutter * width);
        // Where the established whole-height gutter probe already selects a center
        // that agrees with the multi-strip confirmation, retain it for continuity.
        if (FindLegacyColumnBoundary(raster, areaLeft, areaRight, areaTop, areaBottom, inkThreshold) is { } legacy &&
            Math.Abs(legacy - selected) <= Math.Max(6, width * .04))
            selected = legacy;
        return selected;
    }

    private static int? FindLegacyColumnBoundary(LayoutRaster raster,
        int areaLeft, int areaRight, int areaTop, int areaBottom, float inkThreshold)
    {
        int width = areaRight - areaLeft;
        if (width < 80) return null;
        var density = new double[width];
        int rowBytes = raster.RowBytes, pixelSize = raster.BytesPerPixel;
        for (int x = 0; x < width; x++)
        {
            int ink = 0;
            int offset = areaTop * rowBytes + (areaLeft + x) * pixelSize;
            for (int row = areaTop; row < areaBottom; row++, offset += rowBytes)
                if (raster.Luminance(offset) < inkThreshold) ink++;
            density[x] = (double)ink / Math.Max(1, areaBottom - areaTop);
        }
        var positive = density.Where(v => v > 0).OrderBy(v => v).ToList();
        if (positive.Count == 0) return null;
        double reference = positive[positive.Count * 3 / 4];
        double gutterThreshold = Math.Max(0.002, reference * 0.25);
        int minRun = Math.Max(4, (int)(width * 0.025));
        int leftInk = 0, rightInk = 0, totalInk = 0;
        foreach (var value in density) if (value > gutterThreshold) totalInk++;
        int bestStart = -1, bestLength = 0;
        int runStart = -1;
        for (int x = 0; x <= width; x++)
        {
            bool clear = x < width && density[x] <= gutterThreshold;
            if (clear && runStart < 0) runStart = x;
            if ((!clear || x == width) && runStart >= 0)
            {
                int length = x - runStart;
                double center = (runStart + x) / 2.0 / width;
                if (length >= minRun && length > bestLength && center >= 0.30 && center <= 0.70)
                {
                    bestLength = length;
                    bestStart = runStart;
                }
                runStart = -1;
            }
        }
        if (bestStart < 0) return null;
        for (int x = 0; x < bestStart; x++) if (density[x] > gutterThreshold) leftInk++;
        for (int x = bestStart + bestLength; x < width; x++) if (density[x] > gutterThreshold) rightInk++;
        if (totalInk == 0 || leftInk < totalInk * 0.15 || rightInk < totalInk * 0.15) return null;
        return areaLeft + bestStart + bestLength / 2;
    }

    private static double? FindConfirmedGutter(LayoutRaster raster, int areaLeft, int width,
        int areaTop, int areaBottom, float inkThreshold)
    {
        // Trim the outer ends of the detected content frame so top/bottom borders and
        // blank margins cannot dominate every strip.
        areaBottom = Math.Min(raster.Height, areaBottom);
        int top = Math.Min(areaBottom - 1, areaTop + (int)Math.Round((areaBottom - areaTop) * .04));
        areaBottom -= (int)Math.Round((areaBottom - areaTop) * .04);
        int usableHeight = areaBottom - top;
        if (usableHeight < 30) return null;
        const int stripCount = 5;
        int rowBytes = raster.RowBytes, pixelSize = raster.BytesPerPixel;
        var centers = new List<double>();
        int informative = 0;
        for (int strip = 0; strip < stripCount; strip++)
        {
            int stripTop = top + usableHeight * strip / stripCount;
            int stripBottom = top + usableHeight * (strip + 1) / stripCount;
            int rows = stripBottom - stripTop;
            if (rows <= 0) continue;
            var density = new double[width];
            for (int y = stripTop; y < stripBottom; y++)
            {
                int offset = y * rowBytes + areaLeft * pixelSize;
                for (int x = 0; x < width; x++, offset += pixelSize)
                    if (raster.Luminance(offset) < inkThreshold) density[x]++;
            }
            for (int x = 0; x < width; x++) density[x] /= rows;
            int smoothRadius = Math.Max(1, width / 220);
            var smooth = new double[width];
            for (int x = 0; x < width; x++)
            {
                double sum = 0;
                int count = 0;
                for (int k = Math.Max(0, x - smoothRadius); k <= Math.Min(width - 1, x + smoothRadius); k++)
                {
                    sum += density[k];
                    count++;
                }
                smooth[x] = sum / count;
            }
            double total = smooth.Average();
            if (total < .0025) continue;
            informative++;
            var positive = smooth.Where(v => v > 0).OrderBy(v => v).ToArray();
            double peak = positive.Length == 0 ? 0 : positive[(int)((positive.Length - 1) * .75)];
            double threshold = Math.Max(.0015, peak * .30);
            double bestScore = double.NegativeInfinity, bestCenter = double.NaN;
            int minRun = Math.Max(2, (int)Math.Round(width * .018));
            int runStart = -1;
            for (int x = 0; x <= width; x++)
            {
                bool clear = x < width && smooth[x] <= threshold;
                if (clear && runStart < 0) runStart = x;
                if ((!clear || x == width) && runStart >= 0)
                {
                    int runEnd = clear ? x : x - 1;
                    int length = runEnd - runStart + 1;
                    double center = (runStart + runEnd) / 2.0 / width;
                    if (length >= minRun && center >= .25 && center <= .75)
                    {
                        double leftMean = MeanRange(smooth, 0, runStart);
                        double rightMean = MeanRange(smooth, runEnd + 1, width);
                        double valley = MeanRange(smooth, runStart, runEnd + 1);
                        if (leftMean >= .010 && rightMean >= .010 &&
                            valley <= .35 * Math.Min(leftMean, rightMean))
                        {
                            double balance = Math.Min(leftMean, rightMean) / Math.Max(leftMean, rightMean);
                            double score = balance + length / (double)width - 2.0 * valley / Math.Max(.001, peak);
                            if (score > bestScore)
                            {
                                bestScore = score;
                                bestCenter = center;
                            }
                        }
                    }
                    runStart = -1;
                }
            }
            if (!double.IsNaN(bestCenter))
                centers.Add(bestCenter);
        }
        int minimumAgreement = informative <= 3 ? 2 : Math.Max(3, (int)Math.Ceiling(.6 * informative));
        if (informative < 2 || centers.Count < minimumAgreement) return null;
        double tolerance = .035;
        double? selected = null;
        int bestAgreement = 0;
        foreach (double candidate in centers)
        {
            int agreement = centers.Count(value => Math.Abs(value - candidate) <= tolerance);
            if (agreement > bestAgreement)
            {
                bestAgreement = agreement;
                selected = centers.Where(value => Math.Abs(value - candidate) <= tolerance)
                    .OrderBy(value => value).ElementAt((centers.Count(value => Math.Abs(value - candidate) <= tolerance) - 1) / 2);
            }
        }
        if (selected is null || bestAgreement < minimumAgreement)
            return null;
        return selected;
    }

    private static double MeanRange(double[] values, int start, int end)
    {
        if (end <= start) return 0;
        double sum = 0;
        for (int i = start; i < end; i++) sum += values[i];
        return sum / (end - start);
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        if (sorted.Count == 0) return 0;
        return sorted.Count % 2 == 1
            ? sorted[sorted.Count / 2]
            : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
    }

    internal static int Otsu(int[] histogram, int total)
    {
        double sum = 0;
        for (int i = 0; i < 256; i++) sum += (double)i * histogram[i];

        double sumB = 0, wB = 0, maxVariance = -1;
        int best = 127;
        // Search interior thresholds only: t=0/t=255 are degenerate for perfectly
        // bimodal histograms (they make one class the pure black/white peak and
        // maximize variance at threshold 0, which binarizes nothing as ink).
        for (int t = 1; t < 255; t++)
        {
            wB += histogram[t];
            if (wB == 0) continue;
            double wF = total - wB;
            if (wF == 0) break;
            sumB += (double)t * histogram[t];
            double meanB = sumB / wB;
            double meanF = (sum - sumB) / wF;
            double variance = wB * wF * (meanB - meanF) * (meanB - meanF);
            if (variance > maxVariance) { maxVariance = variance; best = t; }
        }
        return best;
    }

    private static double[] MovingAverage(double[] values, int window)
    {
        var result = new double[values.Length];
        double sum = 0;
        int count = 0;
        for (int i = 0; i < values.Length; i++)
        {
            sum += values[i]; count++;
            if (i >= window) { sum -= values[i - window]; count--; }
            result[i] = sum / Math.Max(1, count);
        }
        return result;
    }

    private static double LocalPeak(double[] values, int center, int window, int low, int high)
    {
        double peak = 0;
        int from = Math.Max(low, center - window / 2);
        int to = Math.Min(high, center + window / 2);
        for (int i = from; i < to; i++) peak = Math.Max(peak, values[i]);
        return peak;
    }

    private static double LocalFloor(double[] values, int center, int window, int low, int high)
    {
        double floor = double.MaxValue;
        int from = Math.Max(low, center - window / 2);
        int to = Math.Min(high, center + window / 2);
        for (int i = from; i < to; i++) floor = Math.Min(floor, values[i]);
        return floor == double.MaxValue ? 0 : floor;
    }

    private static (int Left, int Right, double Density) BandExtent(
        LayoutRaster raster, int top, int bottom, float inkThreshold, int minX, int maxX)
    {
        int rowBytes = raster.RowBytes, pixelSize = raster.BytesPerPixel;
        int left = maxX, right = minX;
        long inkPixels = 0;

        for (int row = top; row < bottom; row++)
        {
            int offset = row * rowBytes + minX * pixelSize;
            for (int col = minX; col < maxX; col++, offset += pixelSize)
            {
                if (raster.Luminance(offset) < inkThreshold)
                {
                    if (col < left) left = col;
                    if (col > right) right = col;
                    inkPixels++;
                }
            }
        }

        double density = (double)inkPixels / Math.Max(1, (bottom - top) * Math.Max(1, maxX - minX));
        if (right < left) return (0, 0, density);
        return (left, right, density);
    }

    internal static string HashOf(Options options, float resolvedInkThreshold) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(
                $"{options.InkThreshold:R}|{options.MinRowDensity:R}|{options.MinLineHeight}|{options.ValleyFraction:R}|filter:{options.FilterImplausibleLines}|columns:{options.DetectColumns}|rtl:{options.RightToLeftColumns}|otsu:{resolvedInkThreshold:R}"))).ToLowerInvariant();
}
