using SkiaSharp;

namespace LeviathanText.Imaging;

/// <summary>Creates a separate optical crop from a reviewed source-frame polygon and baseline.</summary>
public static class SuppliedBaselineCropper
{
    public enum Method { Linear, Piecewise }
    public enum RetryReason { SteepSegments, OutsideContourEndpoints }

    private const double MaximumPiecewiseSlope = .45;
    private const int RetryKnotSpacing = 192;
    private const int MaximumEndpointOverrun = 32;

    /// <summary>Source Y = rectified Y + the vertical offset at the same source X.</summary>
    public sealed class Rectification
    {
        internal Rectification(Method method, int left, int top, int width, int height,
            int sourceWidth, int sourceHeight, double anchorX, double anchorY, double slope,
            IReadOnlyList<BaselineKnot> knots)
        {
            Kind = method;
            SourceLeft = left;
            RectifiedTop = top;
            Width = width;
            Height = height;
            SourceWidth = sourceWidth;
            SourceHeight = sourceHeight;
            AnchorX = anchorX;
            AnchorY = anchorY;
            Slope = slope;
            Knots = knots;
        }

        public Method Kind { get; }
        public int SourceLeft { get; }
        public int RectifiedTop { get; }
        public int Width { get; }
        public int Height { get; }
        public int SourceWidth { get; }
        public int SourceHeight { get; }
        public double AnchorX { get; }
        public double AnchorY { get; }
        public double Slope { get; }
        public IReadOnlyList<BaselineKnot> Knots { get; }

        internal double At(double sourceX) =>
            Kind == Method.Linear ? (sourceX - AnchorX) * Slope : Interpolate(Knots, sourceX) - AnchorY;
    }

    public readonly record struct BaselineKnot(double X, double Y);

    /// <summary>Validates the source coordinates. Returns null for a healthy or unsuitable baseline.</summary>
    public static Rectification? TryPlan(int width, int height, IReadOnlyList<SKPoint> polygon,
        IReadOnlyList<SKPoint> baseline)
        => TryPlan(width, height, polygon, baseline, guardedRetry: false, out _);

    /// <summary>Retries rejected curves using only the already reviewed source geometry.</summary>
    public static Rectification? TryPlan(int width, int height, IReadOnlyList<SKPoint> polygon,
        IReadOnlyList<SKPoint> baseline, bool guardedRetry, out RetryReason? retryReason)
    {
        retryReason = null;
        ArgumentNullException.ThrowIfNull(polygon);
        ArgumentNullException.ThrowIfNull(baseline);
        if (width <= 0 || height <= 0 || polygon.Count < 3 || baseline.Count < 2 ||
            polygon.Any(p => !InFrame(p, width, height)) || baseline.Any(p => !InFrame(p, width, height)))
            throw new ArgumentException("Baseline rectification requires a source-frame polygon and baseline.");

        double left = polygon.Min(p => p.X), right = polygon.Max(p => p.X);
        double bandHeight = polygon.Max(p => p.Y) - polygon.Min(p => p.Y);
        if (right <= left || bandHeight <= 0)
            throw new ArgumentException("The reviewed polygon must have positive width and height.");

        var trace = baseline.OrderBy(p => p.X).GroupBy(p => p.X)
            .Select(g => new BaselineKnot(g.Key, g.Average(p => (double)p.Y))).ToArray();
        if (trace.Length < 2)
            throw new ArgumentException("The reviewed baseline must have at least two distinct horizontal positions.");

        var original = PlanForTrace(width, height, polygon, trace, left, right, bandHeight);
        if (!guardedRetry || original?.Kind == Method.Piecewise || trace.Length < 6)
            return original;

        double first = trace[0].X, last = trace[^1].X;
        var defaults = new LineCropper.CropParameters();
        bool overrun = first < left - defaults.HorizontalMarginPx || last > right + defaults.HorizontalMarginPx;
        if (overrun)
        {
            if (first < left - MaximumEndpointOverrun || last > right + MaximumEndpointOverrun)
                return original;
            first = Math.Max(first, left);
            last = Math.Min(last, right);
        }
        else if (HasBoundedSlope(trace) || Fit(trace).Residual < CurveThreshold(bandHeight))
        {
            return original;
        }

        int intervals = (int)Math.Ceiling((last - first) / RetryKnotSpacing);
        if (intervals < 5) return original;
        var resampled = new BaselineKnot[intervals + 1];
        for (int i = 0; i <= intervals; i++)
        {
            double x = i == 0 ? first : i == intervals ? last
                : Math.Round(first + (last - first) * i / intervals);
            resampled[i] = new BaselineKnot(x, Interpolate(trace, x));
        }
        var candidate = PlanForTrace(width, height, polygon, resampled, left, right, bandHeight, isRetry: true);
        if (candidate?.Kind != Method.Piecewise || !ContainsContour(candidate, polygon))
            return original;

        retryReason = overrun ? RetryReason.OutsideContourEndpoints : RetryReason.SteepSegments;
        return candidate;
    }

    private static Rectification? PlanForTrace(int width, int height, IReadOnlyList<SKPoint> polygon,
        BaselineKnot[] trace, double left, double right, double bandHeight, bool isRetry = false)
    {
        var defaults = new LineCropper.CropParameters();
        double span = trace[^1].X - trace[0].X;
        if (span < .65 * (right - left) || trace[0].X < left - defaults.HorizontalMarginPx ||
            trace[^1].X > right + defaults.HorizontalMarginPx || bandHeight < 5 ||
            trace.Max(p => p.Y) - trace.Min(p => p.Y) > 1.10 * bandHeight)
            return null;

        var (anchorX, anchorY, slope, residual) = Fit(trace);
        bool piecewise = trace.Length >= 6 && residual >= CurveThreshold(bandHeight) && HasBoundedSlope(trace);
        if (!piecewise && (Math.Abs(Math.Atan(slope) * 180 / Math.PI) > 7 || Math.Abs(slope) * (right - left) < 2))
            return null;

        var knots = piecewise ? trace : [];
        double Shift(double x) => piecewise ? Interpolate(knots, x) - anchorY : (x - anchorX) * slope;
        float minimum = float.PositiveInfinity, maximum = float.NegativeInfinity;
        for (int i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            Include(a.Y - (float)Shift(a.X));
            // Extrema can also fall where the rectification trace changes slope inside an edge.
            foreach (var knot in knots)
            {
                if (knot.X <= Math.Min(a.X, b.X) || knot.X >= Math.Max(a.X, b.X))
                    continue;
                double y = a.Y + (knot.X - a.X) * (b.Y - a.Y) / (b.X - a.X);
                Include((float)(y - Shift(knot.X)));
            }
        }

        double padding = Math.Min(defaults.MaxVerticalPaddingPx / 2.0,
            Math.Max(maximum - minimum, 1) * defaults.VerticalPaddingFraction);
        int top = checked((int)Math.Floor(minimum - padding));
        int bottom = checked((int)Math.Ceiling(maximum + padding));
        int rectifiedHeight = checked(bottom - top);
        if (rectifiedHeight < 1 || rectifiedHeight > height * 2L)
        {
            if (isRetry) return null;
            throw new ArgumentException("The rectification extent exceeds the source frame.");
        }
        if (isRetry && rectifiedHeight > ImageDecoder.MaxDimension) return null;
        var ordinary = LineCropper.PlanCrop(width, height, polygon);
        ImageDecoder.RequireSourceDimensions(ordinary.Width, rectifiedHeight, "baseline-rectification");
        return new Rectification(piecewise ? Method.Piecewise : Method.Linear, ordinary.Left, top,
            ordinary.Width, rectifiedHeight, width, height, anchorX, anchorY, slope, Array.AsReadOnly(knots));

        void Include(float y)
        {
            minimum = Math.Min(minimum, y);
            maximum = Math.Max(maximum, y);
        }
    }

    private static double CurveThreshold(double bandHeight) => Math.Max(3, .08 * bandHeight);

    private static bool HasBoundedSlope(BaselineKnot[] trace) => trace.Zip(trace.Skip(1)).All(pair =>
        Math.Abs((pair.Second.Y - pair.First.Y) / (pair.Second.X - pair.First.X)) <= MaximumPiecewiseSlope);

    private static (double AnchorX, double AnchorY, double Slope, double Residual) Fit(BaselineKnot[] trace)
    {
        double anchorX = trace.Average(p => p.X), anchorY = trace.Average(p => p.Y);
        double slope = trace.Sum(p => (p.X - anchorX) * (p.Y - anchorY)) /
            trace.Sum(p => (p.X - anchorX) * (p.X - anchorX));
        double residual = trace.Max(p => Math.Abs((p.X - anchorX) * slope + anchorY - p.Y));
        return (anchorX, anchorY, slope, residual);
    }

    private static bool ContainsContour(Rectification crop, IReadOnlyList<SKPoint> polygon)
    {
        bool Fits(double x, double y)
        {
            double row = y - crop.At(x) - crop.RectifiedTop;
            return x >= crop.SourceLeft && x <= crop.SourceLeft + crop.Width - 1 &&
                row >= 0 && row <= crop.Height - 1;
        }

        for (int i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            if (!Fits(a.X, a.Y)) return false;
            foreach (var knot in crop.Knots)
            {
                if (knot.X <= Math.Min(a.X, b.X) || knot.X >= Math.Max(a.X, b.X)) continue;
                double y = a.Y + (b.Y - a.Y) * (knot.X - a.X) / (b.X - a.X);
                if (!Fits(knot.X, y)) return false;
            }
        }
        return true;
    }

    /// <summary>Resamples vertically from an RGBA snapshot, with white beyond the original frame.</summary>
    public static SKBitmap Extract(SKBitmap source, Rectification plan)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(plan);
        if (source.ColorType != SKColorType.Rgba8888 || source.Width != plan.SourceWidth || source.Height != plan.SourceHeight)
            throw new ArgumentException("Rectification requires the matching RGBA source snapshot.", nameof(source));

        var result = new SKBitmap(new SKImageInfo(plan.Width, plan.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        try
        {
            using var input = source.PeekPixels() ?? throw new InvalidOperationException("Source pixels are unavailable.");
            using var output = result.PeekPixels() ?? throw new InvalidOperationException("Crop pixels are unavailable.");
            var pixels = input.GetPixelSpan<byte>();
            var crop = output.GetPixelSpan<byte>();
            var offsets = Enumerable.Range(plan.SourceLeft, plan.Width).Select(sourceX => plan.At(sourceX)).ToArray();
            for (int y = 0; y < plan.Height; y++)
            {
                var row = crop.Slice(y * output.RowBytes, plan.Width * 4);
                for (int x = 0; x < plan.Width; x++)
                {
                    double at = plan.RectifiedTop + y + offsets[x];
                    var target = row.Slice(x * 4, 4);
                    if (at < 0 || at > source.Height - 1)
                    {
                        target.Fill(255);
                        continue;
                    }
                    int low = (int)at, high = Math.Min(low + 1, source.Height - 1);
                    int column = (plan.SourceLeft + x) * 4;
                    int l = low * input.RowBytes + column, h = high * input.RowBytes + column;
                    double fraction = at - low;
                    for (int channel = 0; channel < 3; channel++)
                        target[channel] = (byte)Math.Round(pixels[l + channel] + (pixels[h + channel] - pixels[l + channel]) * fraction);
                    target[3] = 255;
                }
            }
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    private static bool InFrame(SKPoint point, int width, int height) =>
        point.X >= 0 && point.X <= width && point.Y >= 0 && point.Y <= height;

    private static double Interpolate(IReadOnlyList<BaselineKnot> knots, double x)
    {
        if (x <= knots[0].X)
            return knots[0].Y;
        if (x >= knots[^1].X)
            return knots[^1].Y;
        int low = 0, high = knots.Count - 1;
        while (high - low > 1)
        {
            int middle = low + (high - low) / 2;
            if (knots[middle].X <= x)
                low = middle;
            else
                high = middle;
        }
        var a = knots[low];
        var b = knots[high];
        return a.Y + (x - a.X) * (b.Y - a.Y) / (b.X - a.X);
    }
}
