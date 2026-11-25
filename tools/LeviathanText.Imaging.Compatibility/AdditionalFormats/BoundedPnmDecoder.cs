using System.Security.Cryptography;
using SkiaSharp;

namespace LeviathanText.Imaging.Compatibility.AdditionalFormats;

/// <summary>Independent Netpbm P1–P6 first-image prototype; numeric samples are not gamma transformed.</summary>
public static class BoundedPnmDecoder
{
    public static DecodedRaster Decode(byte[] encoded, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (encoded.Length > FormatLimits.MaxEncodedBytes) throw Refuse("encoded-size");
        encoded = encoded.ToArray();
        if (encoded.Length < 3 || encoded[0] != 'P' || encoded[1] is < (byte)'1' or > (byte)'6' || !White(encoded[2])) throw Refuse("magic");
        int kind = encoded[1] - '0'; var reader = new Reader(encoded, 2, cancellation);
        uint width = reader.Number(uint.MaxValue), height = reader.Number(uint.MaxValue);
        FormatLimits.Dimensions(width, height);
        uint max = kind is 1 or 4 ? 1 : reader.Number(65535);
        if (max == 0) throw Refuse("maximum-value");
        if (reader.Position > 1024 * 1024) throw Refuse("header-size");
        bool binary = kind >= 4; int channels = kind is 3 or 6 ? 3 : 1;
        if (binary)
        {
            reader.RasterSeparator();
            if (reader.Position > 1024 * 1024) throw Refuse("header-size");
            long size = kind == 4 ? ((width + 7L) / 8) * height : (long)width * height * channels * (max > 255 ? 2 : 1);
            if (size > encoded.Length - reader.Position) throw Refuse("truncated-raster");
        }
        var bitmap = new SKBitmap((int)width, (int)height, SKColorType.Bgra8888, SKAlphaType.Premul);
        try
        {
            using var pixels = bitmap.PeekPixels() ?? throw Refuse("destination");
            var destination = pixels.GetPixelSpan<byte>();
            int packedRowBytes = ((int)width + 7) / 8, packedStart = reader.Position;
            for (int y = 0; y < height; y++)
            {
                cancellation.ThrowIfCancellationRequested();
                for (int x = 0; x < width; x++)
                {
                    byte r, g, b;
                    if (kind == 1) r = g = b = reader.Bit() == 1 ? (byte)0 : (byte)255;
                    else if (kind == 4) r = g = b = (encoded[packedStart + y * packedRowBytes + x / 8] & (1 << (7 - x % 8))) != 0 ? (byte)0 : (byte)255;
                    else
                    {
                        r = Scale(binary ? reader.BinarySample(max) : reader.Number(max), max);
                        if (channels == 3) { g = Scale(binary ? reader.BinarySample(max) : reader.Number(max), max); b = Scale(binary ? reader.BinarySample(max) : reader.Number(max), max); }
                        else g = b = r;
                    }
                    int p = y * pixels.RowBytes + x * 4;
                    destination[p] = b; destination[p + 1] = g; destination[p + 2] = r; destination[p + 3] = 255;
                }
            }
            int rasterEnd = kind == 4 ? packedStart + packedRowBytes * (int)height : reader.Position;
            // Netpbm permits sequences in raw formats. Only the first image is consumed;
            // the encoded checksum still covers the entire caller-supplied byte sequence.
            return new(bitmap, Convert.ToHexStringLower(SHA256.HashData(encoded)), "P" + kind, rasterEnd);
        }
        catch { bitmap.Dispose(); throw; }
    }

    private static byte Scale(uint value, uint max) => (byte)(((ulong)value * 255 + max / 2) / max);
    private static bool White(byte b) => b is 9 or 10 or 11 or 12 or 13 or 32;
    private static InvalidDataException Refuse(string reason) => new("Experimental PNM admission refused: " + reason);

    private ref struct Reader
    {
        private readonly ReadOnlySpan<byte> bytes;
        private readonly CancellationToken cancellation;
        public int Position;
        public Reader(ReadOnlySpan<byte> bytes, int position, CancellationToken cancellation)
        { this.bytes = bytes; this.cancellation = cancellation; Position = position; }
        public uint Number(uint max)
        {
            Skip(); int start = Position; uint value = 0;
            while (Position < bytes.Length && bytes[Position] is >= (byte)'0' and <= (byte)'9')
            {
                uint digit = (uint)(bytes[Position++] - '0');
                if (digit > max || value > (max - digit) / 10) throw Refuse("numeric-range");
                value = value * 10 + digit;
                if ((Position & 4095) == 0) cancellation.ThrowIfCancellationRequested();
            }
            if (Position == start || (Position < bytes.Length && !White(bytes[Position]) && bytes[Position] != '#')) throw Refuse("numeric-token");
            return value;
        }
        public byte Bit()
        {
            Skip(); if (Position >= bytes.Length || bytes[Position] is not (byte)'0' and not (byte)'1') throw Refuse("bilevel-sample");
            return (byte)(bytes[Position++] - '0');
        }
        public uint BinarySample(uint max)
        {
            uint value = bytes[Position++];
            if (max > 255) value = (value << 8) | bytes[Position++];
            if (value > max) throw Refuse("sample-range"); return value;
        }
        public void RasterSeparator()
        {
            // Exactly one separator byte. The next raster byte may itself be whitespace/#.
            if (Position < bytes.Length && bytes[Position] == '#')
                while (Position < bytes.Length && bytes[Position] is not 10 and not 13) { Position++; if ((Position & 4095) == 0) cancellation.ThrowIfCancellationRequested(); }
            if (Position >= bytes.Length || !White(bytes[Position])) throw Refuse("raster-separator");
            Position++;
        }
        private void Skip()
        {
            while (Position < bytes.Length)
            {
                if (White(bytes[Position])) { Position++; if ((Position & 4095) == 0) cancellation.ThrowIfCancellationRequested(); }
                else if (bytes[Position] == '#')
                {
                    while (Position < bytes.Length && bytes[Position] is not 10 and not 13) { Position++; if ((Position & 4095) == 0) cancellation.ThrowIfCancellationRequested(); }
                }
                else break;
            }
        }
    }
}
