using SkiaSharp;

namespace LeviathanText.Imaging.Tests;

public sealed class LineSlopeCropperTests
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.002)]
    public void Ordinary_line_keeps_the_normal_extraction(double slope)
    {
        using var page = new SKBitmap(80, 90);
        page.Erase(SKColors.White);
        SKPoint[] line = [new(14, 26), new(66, 26), new(66, 53), new(14, 53)];
        var correction = new LineSlopeCropper.Correction(new(10, 12, 70, 70), 18, 61, 40, slope);
        using var original = LineCropper.Extract(page, line).Bitmap;

        Assert.Null(LineSlopeCropper.TryExtract(page, line, correction));
        using var repeated = LineCropper.Extract(page, line).Bitmap;
        Assert.Equal(LineCropper.ChecksumOfBitmap(original), LineCropper.ChecksumOfBitmap(repeated));
    }

    [Theory]
    [InlineData(.2)]
    [InlineData(-.2)]
    public void Integer_slopes_copy_exact_pixels_and_clip_at_parent_band(double slope)
    {
        using var page = new SKBitmap(80, 90);
        for (int y = 0; y < page.Height; y++)
        for (int x = 0; x < page.Width; x++)
            page.SetPixel(x, y, new SKColor((byte)x, (byte)y, (byte)(x + y)));
        var before = LineCropper.ChecksumOfBitmap(page);
        SKPoint[] line = [new(14, 26), new(66, 26), new(66, 53), new(14, 53)];
        var sourceBand = new SKRectI(10, 25, 70, 54);
        var correction = new LineSlopeCropper.Correction(sourceBand, 18, 61, 40, slope);
        var standard = LineCropper.PlanCrop(page.Width, page.Height, line);

        var extraction = Assert.IsType<LineCropper.ExtractedLine>(LineSlopeCropper.TryExtract(page, line, correction));
        using var bitmap = extraction.Bitmap;

        Assert.Equal((standard.Left, standard.Top, standard.Width, standard.Height),
            (extraction.AppliedCrop.Left, extraction.AppliedCrop.Top, bitmap.Width, bitmap.Height));
        for (int y = 0; y < bitmap.Height; y++)
        for (int x = 0; x < bitmap.Width; x++)
        {
            int sourceX = x + standard.Left;
            int sample = Math.Clamp(sourceX, correction.SampleMinX, correction.SampleMaxX);
            int sourceY = y + standard.Top + (int)Math.Round((sample - correction.AnchorX) * slope);
            var expected = sourceY < sourceBand.Top || sourceY >= sourceBand.Bottom
                ? SKColors.White : page.GetPixel(sourceX, sourceY);
            Assert.Equal(expected, bitmap.GetPixel(x, y));
        }
        Assert.Equal(before, LineCropper.ChecksumOfBitmap(page));
        Assert.Equal(LineCropper.ChecksumOfBitmap(bitmap), extraction.DerivativeChecksum);
    }

    [Fact]
    public void Correction_cannot_address_pixels_outside_the_source_or_shift_past_the_crop()
    {
        using var page = new SKBitmap(40, 50);
        SKPoint[] line = [new(4, 20), new(36, 20), new(36, 31), new(4, 31)];
        var badFrame = new LineSlopeCropper.Correction(new(0, 0, 41, 50), 4, 36, 20, .2);
        var badShift = badFrame with { SourceBand = new(0, 0, 40, 50), VerticalPixelsPerColumn = 2 };

        Assert.Throws<ArgumentOutOfRangeException>(() => LineSlopeCropper.TryExtract(page, line, badFrame));
        Assert.Throws<ArgumentOutOfRangeException>(() => LineSlopeCropper.TryExtract(page, line, badShift));
    }

    [Fact]
    public void Slope_correction_requires_an_area_rather_than_a_baseline()
    {
        using var page = new SKBitmap(40, 50);
        SKPoint[] baseline = [new(4, 20), new(15, 20), new(36, 20)];
        var correction = new LineSlopeCropper.Correction(new(0, 0, 40, 50), 4, 36, 20, .2);

        Assert.Throws<ArgumentException>(() => LineSlopeCropper.TryExtract(page, baseline, correction));
    }
}
