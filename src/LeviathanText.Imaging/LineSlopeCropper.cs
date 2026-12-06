using LeviathanText.Contracts;
using SkiaSharp;

namespace LeviathanText.Imaging;

/// <summary>Extracts a native-pixel line from an explicitly estimated sloped source band.</summary>
public static class LineSlopeCropper
{
    public sealed record Correction(
        SKRectI SourceBand, int SampleMinX, int SampleMaxX, double AnchorX, double VerticalPixelsPerColumn);

    /// <summary>
    /// Applies integer column shifts to the ordinary padded line rectangle. Returns null when no
    /// column would move. Source pixels beyond the parent band's vertical extent become white.
    /// </summary>
    public static LineCropper.ExtractedLine? TryExtract(
        SKBitmap page, IReadOnlyList<SKPoint> points, Correction correction)
    {
        ArgumentNullException.ThrowIfNull(page);
        var plan = Validate(page.Width, page.Height, points, correction);
        var band = correction.SourceBand;
        var shifts = new int[plan.Width];
        for (int x = 0; x < shifts.Length; x++)
            shifts[x] = (int)ColumnShift(plan.Left + x, correction);
        if (shifts.All(shift => shift == 0))
            return null;

        var result = new SKBitmap(page.Info.WithSize(plan.Width, plan.Height));
        try
        {
            result.Erase(SKColors.White);
            using var sourcePixels = page.PeekPixels() ?? throw new InvalidOperationException("Source pixels are unavailable.");
            using var targetPixels = result.PeekPixels() ?? throw new InvalidOperationException("Crop pixels are unavailable.");
            var source = sourcePixels.GetPixelSpan<byte>();
            var target = targetPixels.GetPixelSpan<byte>();
            int bytesPerPixel = page.Info.BytesPerPixel;
            for (int left = 0; left < plan.Width;)
            {
                int shift = shifts[left];
                int right = left + 1;
                while (right < shifts.Length && shifts[right] == shift)
                    right++;
                int size = checked((right - left) * bytesPerPixel);
                for (int y = 0; y < plan.Height; y++)
                {
                    long sourceY = (long)plan.Top + y + shift;
                    if (sourceY < band.Top || sourceY >= band.Bottom)
                        continue;
                    int from = checked((int)sourceY * sourcePixels.RowBytes + (plan.Left + left) * bytesPerPixel);
                    int to = checked(y * targetPixels.RowBytes + left * bytesPerPixel);
                    source.Slice(from, size).CopyTo(target.Slice(to, size));
                }
                left = right;
            }
            var bounds = new ImageTransform.Crop(plan.Left, plan.Top, plan.Width, plan.Height);
            return new LineCropper.ExtractedLine(result, bounds, LineCropper.ChecksumOfBitmap(result), plan.Losses);
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    /// <summary>Validates the correction against the source geometry without reading pixels.</summary>
    public static LineCropper.CropPlan Validate(int width, int height, IReadOnlyList<SKPoint> points,
        Correction correction)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(correction);
        var band = correction.SourceBand;
        if (width <= 0 || height <= 0 || band.Left < 0 || band.Top < 0 ||
            band.Right > width || band.Bottom > height || band.Width <= 0 || band.Height <= 0 ||
            correction.SampleMinX < band.Left || correction.SampleMaxX >= band.Right ||
            correction.SampleMinX >= correction.SampleMaxX || !double.IsFinite(correction.AnchorX) ||
            correction.AnchorX < correction.SampleMinX || correction.AnchorX > correction.SampleMaxX ||
            !double.IsFinite(correction.VerticalPixelsPerColumn))
            throw new ArgumentOutOfRangeException(nameof(correction), "Slope correction requires valid source-frame bounds.");
        if (points.Count < 3 || points.Any(p => !float.IsFinite(p.X) || !float.IsFinite(p.Y) ||
            p.X < band.Left || p.X > band.Right || p.Y < band.Top || p.Y > band.Bottom))
            throw new ArgumentException("The line polygon must lie within the correction's source band.", nameof(points));
        if (points.Min(p => p.X) >= points.Max(p => p.X) || points.Min(p => p.Y) >= points.Max(p => p.Y))
            throw new ArgumentException("Slope correction requires positive line bounds.", nameof(points));
        var plan = LineCropper.PlanCrop(width, height, points);
        if (Math.Abs(ColumnShift(plan.Left, correction)) >= plan.Height ||
            Math.Abs(ColumnShift(plan.Left + plan.Width - 1, correction)) >= plan.Height)
            throw new ArgumentOutOfRangeException(nameof(correction), "A column shift exceeds the padded crop height.");
        return plan;
    }

    private static double ColumnShift(int x, Correction correction)
    {
        int clampedX = Math.Clamp(x, correction.SampleMinX, correction.SampleMaxX);
        return Math.Round((clampedX - correction.AnchorX) * correction.VerticalPixelsPerColumn);
    }
}
