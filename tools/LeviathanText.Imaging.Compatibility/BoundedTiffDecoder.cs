using BitMiracle.LibTiff.Classic;
using SkiaSharp;
using System.Security.Cryptography;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Compatibility.Tests")]

namespace LeviathanText.Imaging.Compatibility;

/// <summary>Isolated qualification adapter; not referenced by production ImageDecoder.</summary>
public static class BoundedTiffDecoder
{
    public sealed record Result(SKBitmap Bitmap, TiffPreflight.Info Source, string EncodedSha256) : IDisposable
    {
        public void Dispose() => Bitmap.Dispose();
    }

    /// <summary>Full first-frame decode followed by resize; not codec-level scaling.</summary>
    public static Result DecodeBounded(byte[] encoded, long maxPixels, CancellationToken cancellation = default)
    {
        if (maxPixels <= 0) throw new ArgumentOutOfRangeException(nameof(maxPixels));
        var full = Decode(encoded, cancellation);
        if ((long)full.Bitmap.Width * full.Bitmap.Height <= maxPixels) return full;
        using (full)
        {
            cancellation.ThrowIfCancellationRequested();
            float factor = (float)Math.Sqrt((double)maxPixels / ((long)full.Bitmap.Width * full.Bitmap.Height));
            int width = Math.Max(1, (int)Math.Round(full.Bitmap.Width * factor));
            int height = Math.Max(1, (int)Math.Round(full.Bitmap.Height * factor));
            if ((long)width * height > maxPixels)
            {
                double scale = Math.Min(1, Math.Sqrt((double)maxPixels / ((long)full.Bitmap.Width * full.Bitmap.Height)));
                width = Math.Clamp((int)Math.Floor(full.Bitmap.Width * scale), 1, full.Bitmap.Width);
                height = Math.Clamp((int)Math.Floor(full.Bitmap.Height * scale), 1, full.Bitmap.Height);
                if ((long)width * height > maxPixels)
                {
                    if (width >= height) width = (int)Math.Max(1, Math.Min(width, maxPixels / height));
                    else height = (int)Math.Max(1, Math.Min(height, maxPixels / width));
                }
            }
            var resized = full.Bitmap.Resize(new SKImageInfo(width, height), new SKSamplingOptions(SKFilterMode.Linear))
                ?? throw new InvalidDataException("TIFF bounded output could not be resampled.");
            try { return new(resized, full.Source, full.EncodedSha256); }
            catch { resized.Dispose(); throw; }
        }
    }

    /// <summary>Full first-frame decode followed by subset; not true region decoding.</summary>
    public static Result DecodeBand(byte[] encoded, int top, int height, CancellationToken cancellation = default)
    {
        using var full = Decode(encoded, cancellation);
        top = Math.Clamp(top, 0, Math.Max(0, full.Source.Height - 1));
        height = Math.Clamp(height, 1, full.Source.Height - top);
        cancellation.ThrowIfCancellationRequested();
        var subset = new SKBitmap();
        try
        {
            if (!full.Bitmap.ExtractSubset(subset, new SKRectI(0, top, full.Source.Width, top + height)))
                throw new InvalidDataException("TIFF band subset unavailable.");
            return new(subset, full.Source, full.EncodedSha256);
        }
        catch { subset.Dispose(); throw; }
    }

    public static Result Decode(byte[] encoded, CancellationToken cancellation = default)
        => DecodeCore(encoded, cancellation, null);

    internal static Result DecodeCore(byte[] encoded, CancellationToken cancellation, Action? sourceAdmitted)
    {
        cancellation.ThrowIfCancellationRequested();
        if (encoded.Length > TiffPreflight.MaxEncodedBytes)
            throw new InvalidDataException("Experimental TIFF admission refused: encoded-size");
        // Admission, codec reads and the returned hash must all use one owned byte sequence.
        // Copy only after the encoded ceiling, before either preflight or third-party parsing.
        encoded = encoded.ToArray();
        var source = TiffPreflight.Inspect(encoded);
        sourceAdmitted?.Invoke();
        using var stream = new MemoryStream(encoded, writable: false);
        using var tiff = Tiff.ClientOpen("bounded-qualification", "r", stream, new TiffStream())
            ?? throw new InvalidDataException("TIFF codec refused the admitted first directory.");
        cancellation.ThrowIfCancellationRequested();
        int width = tiff.GetField(TiffTag.IMAGEWIDTH)[0].ToInt();
        int height = tiff.GetField(TiffTag.IMAGELENGTH)[0].ToInt();
        if (width != source.Width || height != source.Height)
            throw new InvalidDataException("TIFF codec dimensions differ from preflight.");
        // Preserve stored source geometry/pixel order. Change only the in-memory directory.
        // The encoded bytes/checksum, orientation tag and first-directory choice stay intact.
        if (!tiff.SetField(TiffTag.ORIENTATION, Orientation.TOPLEFT)) throw new InvalidDataException("Orientation admission failed.");
        var raster = new int[checked(width * height)];
        if (!tiff.ReadRGBAImageOriented(width, height, raster, Orientation.TOPLEFT, true))
            throw new InvalidDataException("TIFF raster decode failed.");
        cancellation.ThrowIfCancellationRequested();
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        try
        {
            using var pixels = bitmap.PeekPixels() ?? throw new InvalidDataException("TIFF destination unavailable.");
            var destination = pixels.GetPixelSpan<byte>();
            for (int y = 0; y < height; y++)
            {
                cancellation.ThrowIfCancellationRequested();
                for (int x = 0, offset = y * pixels.RowBytes; x < width; x++, offset += 4)
                {
                    // LibTiff's RGBA interface returns associated alpha already. Do not premultiply twice.
                    int rgba = raster[y * width + x];
                    destination[offset] = (byte)Tiff.GetB(rgba);
                    destination[offset + 1] = (byte)Tiff.GetG(rgba);
                    destination[offset + 2] = (byte)Tiff.GetR(rgba);
                    destination[offset + 3] = (byte)Tiff.GetA(rgba);
                }
            }
            return new(bitmap, source, Convert.ToHexStringLower(SHA256.HashData(encoded)));
        }
        catch { bitmap.Dispose(); throw; }
    }
}
