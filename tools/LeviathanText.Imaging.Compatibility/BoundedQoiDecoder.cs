using System.Buffers.Binary;
using System.Security.Cryptography;
using SkiaSharp;

namespace LeviathanText.Imaging.Compatibility;

/// <summary>
/// Independent experimental QOI v1.0 implementation from qoiformat.org's specification.
/// Not referenced by production. Strict framing is an explicit compatibility distinction.
/// </summary>
public static class BoundedQoiDecoder
{
    public sealed record Result(SKBitmap Bitmap, string EncodedSha256) : IDisposable
    {
        public void Dispose() => Bitmap.Dispose();
    }

    public static Result Decode(byte[] encoded, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (encoded.Length > TiffPreflight.MaxEncodedBytes) throw Refuse("encoded-size");
        // Decode/hash the same owned snapshot even if the caller later reuses its buffer.
        encoded = encoded.ToArray();
        if (encoded.Length < 23 || !encoded.AsSpan(0, 4).SequenceEqual("qoif"u8)) throw Refuse("header");
        uint width = BinaryPrimitives.ReadUInt32BigEndian(encoded.AsSpan(4));
        uint height = BinaryPrimitives.ReadUInt32BigEndian(encoded.AsSpan(8));
        if (width == 0 || height == 0 || width > TiffPreflight.MaxDimension || height > TiffPreflight.MaxDimension || (ulong)width * height > TiffPreflight.MaxPixels)
            throw Refuse("dimensions");
        if (encoded[12] is not 3 and not 4 || encoded[13] > 1) throw Refuse("header-fields");
        int end = encoded.Length - 8;
        if (!encoded.AsSpan(end).SequenceEqual(new byte[] { 0, 0, 0, 0, 0, 0, 0, 1 })) throw Refuse("end-marker");
        int count = checked((int)(width * height));
        var bitmap = new SKBitmap((int)width, (int)height, SKColorType.Bgra8888, SKAlphaType.Premul);
        try
        {
            using var pixels = bitmap.PeekPixels() ?? throw Refuse("destination");
            var destination = pixels.GetPixelSpan<byte>();
            var index = new SKColor[64];
            SKColor previous = new(0, 0, 0, 255);
            int cursor = 14, run = 0;
            for (int i = 0; i < count; i++)
            {
                if (i % width == 0) cancellation.ThrowIfCancellationRequested();
                if (run > 0) run--;
                else
                {
                    if (cursor >= end) throw Refuse("truncated-chunk");
                    byte op = encoded[cursor++];
                    if (op == 0xfe)
                    {
                        Need(cursor, 3, end); previous = new(encoded[cursor], encoded[cursor + 1], encoded[cursor + 2], previous.Alpha); cursor += 3;
                    }
                    else if (op == 0xff)
                    {
                        Need(cursor, 4, end); previous = new(encoded[cursor], encoded[cursor + 1], encoded[cursor + 2], encoded[cursor + 3]); cursor += 4;
                    }
                    else switch (op >> 6)
                    {
                        case 0: previous = index[op & 63]; break;
                        case 1:
                            previous = new(unchecked((byte)(previous.Red + ((op >> 4) & 3) - 2)), unchecked((byte)(previous.Green + ((op >> 2) & 3) - 2)), unchecked((byte)(previous.Blue + (op & 3) - 2)), previous.Alpha); break;
                        case 2:
                            Need(cursor, 1, end); byte differences = encoded[cursor++]; int green = (op & 63) - 32;
                            previous = new(unchecked((byte)(previous.Red + green + (differences >> 4) - 8)), unchecked((byte)(previous.Green + green)), unchecked((byte)(previous.Blue + green + (differences & 15) - 8)), previous.Alpha); break;
                        case 3:
                            run = op & 63;
                            if (run >= count - i) throw Refuse("run-overflow");
                            break;
                    }
                }
                index[(previous.Red * 3 + previous.Green * 5 + previous.Blue * 7 + previous.Alpha * 11) & 63] = previous;
                var premultiplied = SKPMColor.PreMultiply(previous);
                int offset = (i / (int)width) * pixels.RowBytes + (i % (int)width) * 4;
                destination[offset] = premultiplied.Blue; destination[offset + 1] = premultiplied.Green;
                destination[offset + 2] = premultiplied.Red; destination[offset + 3] = premultiplied.Alpha;
            }
            if (cursor != end) throw Refuse("trailing-chunks");
            return new(bitmap, Convert.ToHexStringLower(SHA256.HashData(encoded)));
        }
        catch { bitmap.Dispose(); throw; }
    }

    private static void Need(int position, int count, int end)
    { if (position > end - count) throw Refuse("truncated-chunk"); }
    private static InvalidDataException Refuse(string reason) => new("Experimental QOI admission refused: " + reason);
}
