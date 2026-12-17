using SkiaSharp;

namespace LeviathanText.Layout;

/// <summary>Suppress gradual paper shading in a temporary layout preview.</summary>
public static class LayoutContrast
{
    public const string Method = "local-contrast";

    public const string ContrastGuardMethod = "source-paper-support-v1";

    public static SKBitmap NormalizePreview(SKBitmap input) =>
        Normalize(input, Math.Max(1f, input.Height * .0049f), paperLevel: 246, noiseFloor: 1.5, originalMix: .16);

    /// <summary>
    /// Whether a source frame has a substantial paper field rather than a mostly dark
    /// surround. Layout contrast normalization amplifies faint texture/noise and is
    /// withheld on frames whose paper area cannot be measured reliably.
    /// </summary>
    public static bool HasSupportedPaperArea(SKBitmap input, out double litFraction)
    {
        ArgumentNullException.ThrowIfNull(input);
        litFraction = 0;
        if (input.Width <= 0 || input.Height <= 0)
            return false;
        using var original = input.Copy(SKColorType.Bgra8888);
        if (original is null)
            return false;
        long total = (long)input.Width * input.Height;
        int stride = (int)Math.Max(1, total / 200_000);
        int samples = 0, lit = 0;
        var bytes = original.GetPixelSpan();
        for (long p = 0; p < total; p += stride)
        {
            int x = (int)(p % input.Width), y = (int)(p / input.Width);
            int offset = y * original.RowBytes + x * 4;
            int luminance = (1868 * bytes[offset + 2] + 9617 * bytes[offset + 1] + 4899 * bytes[offset] + 8192) >> 14;
            if (luminance > 89)
                lit++;
            samples++;
        }
        litFraction = samples == 0 ? 0 : lit / (double)samples;
        return litFraction >= 0.35;
    }

    public static SKBitmap? NormalizePreviewIfSupported(SKBitmap input) =>
        HasSupportedPaperArea(input, out _) ? NormalizePreview(input) : null;

    internal static SKBitmap Normalize(SKBitmap input, float blurSigma, int paperLevel, double noiseFloor, double originalMix)
    {
        using var original = input.Copy(SKColorType.Bgra8888)
            ?? throw new InvalidDataException("The layout preview must have readable color pixels.");
        var gray = new SKBitmap(input.Width, input.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        try
        {
            using (var sourcePixels = original.PeekPixels())
            using (var grayPixels = gray.PeekPixels())
            {
                var source = sourcePixels.GetPixelSpan<byte>();
                var target = grayPixels.GetPixelSpan<byte>();
                for (int y = 0; y < input.Height; y++)
                {
                    var destination = target.Slice(y * gray.RowBytes, input.Width * 4);
                    var row = source.Slice(y * original.RowBytes, input.Width * 4);
                    for (int x = 0; x < destination.Length; x += 4)
                    {
                        byte shade = (byte)((1868 * row[x] + 9617 * row[x + 1] + 4899 * row[x + 2] + 8192) >> 14);
                        destination[x] = destination[x + 1] = destination[x + 2] = shade;
                        destination[x + 3] = byte.MaxValue;
                    }
                }
            }

            using var background = new SKBitmap(gray.Info);
            using (var canvas = new SKCanvas(background))
            using (var blur = SKImageFilter.CreateBlur(blurSigma, blurSigma, SKShaderTileMode.Mirror))
            using (var paint = new SKPaint { ImageFilter = blur })
            {
                canvas.Clear(SKColors.White);
                canvas.DrawBitmap(gray, new SKPoint(0, 0), new SKSamplingOptions(SKFilterMode.Linear), paint);
                canvas.Flush();
            }

            using var foregroundPixels = gray.PeekPixels();
            using var backgroundPixels = background.PeekPixels();
            var foreground = foregroundPixels.GetPixelSpan<byte>();
            var smoothed = backgroundPixels.GetPixelSpan<byte>();
            double neutralPaper = paperLevel * (1 - originalMix);
            for (int y = 0; y < gray.Height; y++)
            {
                var ink = foreground.Slice(y * gray.RowBytes, gray.Width * 4);
                var paper = smoothed.Slice(y * background.RowBytes, gray.Width * 4);
                for (int x = 0; x < ink.Length; x += 4)
                {
                    double residual = 2.2 * Math.Max(0, paper[x] - ink[x] - noiseFloor);
                    byte shade = (byte)Math.Clamp((int)Math.Round(neutralPaper + originalMix * ink[x] - residual), 0, 255);
                    ink[x] = ink[x + 1] = ink[x + 2] = shade;
                }
            }
            return gray;
        }
        catch
        {
            gray.Dispose();
            throw;
        }
    }
}
