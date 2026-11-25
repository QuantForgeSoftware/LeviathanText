using SkiaSharp;

namespace LeviathanText.Imaging.Compatibility.AdditionalFormats;

/// <summary>Experimental standalone output; never published by production ImageDecoder.</summary>
public sealed record DecodedRaster(SKBitmap Bitmap, string EncodedSha256, string Format, int FirstRasterEnd) : IDisposable
{
    public void Dispose() => Bitmap.Dispose();
}

internal static class FormatLimits
{
    public const int MaxEncodedBytes = 64 * 1024 * 1024;
    public const int MaxDimension = 12_000;
    public const long MaxPixels = 32_000_000;
    public static void Dimensions(uint width, uint height)
    {
        if (width == 0 || height == 0 || width > MaxDimension || height > MaxDimension || (ulong)width * height > MaxPixels)
            throw new InvalidDataException("Experimental format admission refused: dimensions");
    }
}
