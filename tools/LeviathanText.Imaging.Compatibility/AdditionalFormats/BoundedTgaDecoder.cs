using System.Buffers.Binary;
using System.Security.Cryptography;
using SkiaSharp;

namespace LeviathanText.Imaging.Compatibility.AdditionalFormats;

/// <summary>
/// Independent bounded TGA image-data prototype. Extension/developer-area semantics
/// are not interpreted; this is not a complete TGA2 metadata/alpha compatibility claim.
/// </summary>
public static class BoundedTgaDecoder
{
    public static DecodedRaster Decode(byte[] encoded, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (encoded.Length > FormatLimits.MaxEncodedBytes) throw Refuse("encoded-size");
        encoded = encoded.ToArray();
        if (encoded.Length < 18) throw Refuse("header");
        int mapType = encoded[1], imageType = encoded[2], kind = imageType & 7;
        if (mapType is not 0 and not 1 || imageType is not 1 and not 2 and not 3 and not 9 and not 10 and not 11) throw Refuse("image-type");
        int mapFirst = U16(encoded, 3), mapCount = U16(encoded, 5), mapBits = encoded[7];
        int width = U16(encoded, 12), height = U16(encoded, 14), bits = encoded[16], descriptor = encoded[17], attributes = descriptor & 15;
        FormatLimits.Dimensions((uint)width, (uint)height);
        if ((descriptor & 0xc0) != 0) throw Refuse("interleaving");
        if (kind == 1 && (mapType != 1 || bits is not 8 and not 16) || kind == 2 && bits is not 15 and not 16 and not 24 and not 32 || kind == 3 && bits is not 8 and not 16)
            throw Refuse("pixel-layout");
        if (attributes is not 0 and not 1 and not 8 || kind == 2 && attributes == 1 && bits != 16 || kind == 2 && attributes == 8 && bits != 32 || kind == 3 && attributes != 0 && (attributes != 8 || bits != 16))
            throw Refuse("attribute-layout");
        var reader = new Reader(encoded, 18);
        reader.Skip(encoded[0]);
        SKColor[] map = [];
        if (mapType == 1)
        {
            if (mapCount == 0 || mapFirst + mapCount > 65536 || mapBits is not 15 and not 16 and not 24 and not 32) throw Refuse("color-map");
            reader.Need(checked(mapCount * ((mapBits + 7) / 8)));
            map = new SKColor[mapCount];
            for (int i = 0; i < map.Length; i++) { if ((i & 1023) == 0) cancellation.ThrowIfCancellationRequested(); map[i] = reader.Color(mapBits, attributes); }
        }
        bool rle = imageType >= 9; int count = checked(width * height);
        if (!rle) reader.Need(checked(count * ((bits + 7) / 8)));
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        try
        {
            using var pixels = bitmap.PeekPixels() ?? throw Refuse("destination");
            var destination = pixels.GetPixelSpan<byte>();
            int remaining = 0; bool repeat = false; SKColor repeated = default;
            for (int i = 0; i < count; i++)
            {
                if (i % width == 0) cancellation.ThrowIfCancellationRequested();
                if (rle && remaining == 0)
                {
                    int packet = reader.Byte(); remaining = (packet & 127) + 1; repeat = (packet & 128) != 0;
                    if (remaining > count - i) throw Refuse("packet-overflow");
                    if (repeat) repeated = Pixel(ref reader, kind, bits, attributes, mapFirst, map);
                }
                SKColor color = rle && repeat ? repeated : Pixel(ref reader, kind, bits, attributes, mapFirst, map);
                if (rle) remaining--;
                int sourceX = i % width, sourceY = i / width;
                int x = (descriptor & 16) != 0 ? width - 1 - sourceX : sourceX;
                int y = (descriptor & 32) != 0 ? sourceY : height - 1 - sourceY;
                int offset = y * pixels.RowBytes + x * 4; var p = SKPMColor.PreMultiply(color);
                destination[offset] = p.Blue; destination[offset + 1] = p.Green; destination[offset + 2] = p.Red; destination[offset + 3] = p.Alpha;
            }
            return new(bitmap, Convert.ToHexStringLower(SHA256.HashData(encoded)), "TGA-" + imageType, reader.Position);
        }
        catch { bitmap.Dispose(); throw; }
    }

    private static SKColor Pixel(ref Reader reader, int kind, int bits, int attributes, int mapFirst, SKColor[] map)
    {
        if (kind == 1)
        {
            int index = bits == 8 ? reader.Byte() : reader.Short();
            if (index < mapFirst || index - mapFirst >= map.Length) throw Refuse("palette-index");
            return map[index - mapFirst];
        }
        if (kind == 3)
        {
            byte gray = reader.Byte(), alpha = bits == 16 ? reader.Byte() : (byte)255;
            return new(gray, gray, gray, attributes == 8 ? alpha : (byte)255);
        }
        return reader.Color(bits, attributes);
    }

    private struct Reader(byte[] bytes, int position)
    {
        public int Position = position;
        public void Need(int count) { if (count < 0 || Position > bytes.Length - count) throw Refuse("truncated-range"); }
        public void Skip(int count) { Need(count); Position += count; }
        public byte Byte() { Need(1); return bytes[Position++]; }
        public ushort Short() { Need(2); ushort value = U16(bytes, Position); Position += 2; return value; }
        public SKColor Color(int bits, int attributes)
        {
            if (bits is 15 or 16)
            {
                ushort packed = Short(); byte b = Expand5(packed & 31), g = Expand5((packed >> 5) & 31), r = Expand5((packed >> 10) & 31);
                return new(r, g, b, bits == 16 && attributes == 1 ? (packed & 0x8000) != 0 ? (byte)255 : (byte)0 : (byte)255);
            }
            byte blue = Byte(), green = Byte(), red = Byte(), alpha = bits == 32 ? Byte() : (byte)255;
            return new(red, green, blue, bits == 32 && attributes == 8 ? alpha : (byte)255);
        }
        // Preserve the existing decoder's nearest normalized conversion, including midrange values.
        private static byte Expand5(int value) => (byte)((value * 255 + 15) / 31);
    }
    private static ushort U16(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset, 2));
    private static InvalidDataException Refuse(string reason) => new("Experimental TGA admission refused: " + reason);
}
