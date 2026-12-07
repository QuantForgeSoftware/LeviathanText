using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class LayoutContrastTests
{
    [Fact]
    public void Preview_reduces_background_shading_and_retains_a_dark_stroke_in_place()
    {
        using var original = new SKBitmap(120, 100, SKColorType.Bgra8888, SKAlphaType.Opaque);
        for (int y = 0; y < original.Height; y++)
        for (int x = 0; x < original.Width; x++)
        {
            byte shade = (byte)(90 + x);
            original.SetPixel(x, y, new SKColor(shade, shade, shade));
        }
        var ink = new SKColor(34, 34, 34);
        for (int y = 10; y < 90; y++)
            original.SetPixel(50, y, ink);
        var before = original.GetPixelSpan().ToArray();

        using var preview = LayoutContrast.NormalizePreview(original);

        Assert.Equal((original.Width, original.Height), (preview.Width, preview.Height));
        Assert.Equal(before, original.GetPixelSpan().ToArray());
        Assert.InRange(preview.GetPixel(100, 50).Red - preview.GetPixel(20, 50).Red, 4, 20);
        Assert.True(preview.GetPixel(50, 50).Red < preview.GetPixel(45, 50).Red - 70);
    }
}
