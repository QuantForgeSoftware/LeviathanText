using System.Buffers.Binary;

namespace LeviathanText.Imaging.Compatibility;

/// <summary>
/// Experimental first-directory TIFF admission. This deliberately narrower contract is
/// not a production decoder replacement or a complete TIFF validator/security boundary.
/// No codec is called until the encoded directory and storage ranges pass admission.
/// </summary>
public static class TiffPreflight
{
    public const int MaxEncodedBytes = 64 * 1024 * 1024;
    public const int MaxDimension = 12_000;
    public const long MaxPixels = 32_000_000;
    public const int MaxFields = 512;
    public const int MaxMetadataBytes = 8 * 1024 * 1024;
    public const int MaxSegments = 65_536;
    public const long MaxDecodedSegmentBytes = 64 * 1024 * 1024;

    public sealed record Info(int Width, int Height, bool BigTiff, bool Tiled,
        int FieldCount, long ReferencedFieldBytes, int SegmentCount, int BitsPerPixel,
        int SamplesPerPixel, int Orientation, ulong FirstDirectoryOffset, ulong NextDirectoryOffset);

    private readonly record struct Field(ushort Type, ulong Count, int DataOffset, ulong Bytes);

    public static Info Inspect(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > MaxEncodedBytes) throw Refuse("encoded-size");
        if (bytes.Length < 8) throw Refuse("truncated-header");
        bool little = bytes[0] == (byte)'I' && bytes[1] == (byte)'I';
        if (!little && !(bytes[0] == (byte)'M' && bytes[1] == (byte)'M')) throw Refuse("byte-order");
        ushort version = U16(bytes, 2, little);
        bool big = version == 43;
        if (!big && version != 42) throw Refuse("version");
        if (big && (bytes.Length < 16 || U16(bytes, 4, little) != 8 || U16(bytes, 6, little) != 0))
            throw Refuse("bigtiff-header");
        int header = big ? 16 : 8, countSize = big ? 8 : 2, entrySize = big ? 20 : 12, inline = big ? 8 : 4;
        ulong ifd = big ? U64(bytes, 8, little) : U32(bytes, 4, little);
        if (ifd < (ulong)header) throw Refuse("directory-offset");
        int directory = Range(bytes, ifd, (ulong)countSize);
        ulong fieldCount = big ? U64(bytes, directory, little) : U16(bytes, directory, little);
        if (fieldCount == 0 || fieldCount > MaxFields) throw Refuse("field-count");
        ulong directoryBytes = checked((ulong)countSize + fieldCount * (ulong)entrySize + (ulong)(big ? 8 : 4));
        Range(bytes, ifd, directoryBytes);
        var fields = new Dictionary<ushort, Field>();
        ulong referencedBytes = 0;
        for (int i = 0; i < (int)fieldCount; i++)
        {
            int entry = directory + countSize + i * entrySize;
            ushort tag = U16(bytes, entry, little), type = U16(bytes, entry + 2, little);
            ulong count = big ? U64(bytes, entry + 4, little) : U32(bytes, entry + 4, little);
            int unit = type switch { 1 or 2 or 6 or 7 => 1, 3 or 8 => 2, 4 or 9 or 11 or 13 => 4, 5 or 10 or 12 or 16 or 17 or 18 => 8, _ => 0 };
            if (unit == 0 || count > (ulong)MaxMetadataBytes / (ulong)unit) throw Refuse("field-type-or-size");
            ulong size = count * (ulong)unit;
            int value = entry + (big ? 12 : 8);
            ulong offset = size <= (ulong)inline ? (ulong)value : big ? U64(bytes, value, little) : U32(bytes, value, little);
            int data = Range(bytes, offset, size);
            if (size > (ulong)inline)
            {
                referencedBytes += size;
                if (referencedBytes > MaxMetadataBytes) throw Refuse("aggregate-field-size");
            }
            if (!fields.TryAdd(tag, new Field(type, count, data, size))) throw Refuse("duplicate-field");
        }
        int nextPosition = directory + countSize + (int)fieldCount * entrySize;
        ulong next = big ? U64(bytes, nextPosition, little) : U32(bytes, nextPosition, little);
        // We never follow another IFD. Still reject an obviously invalid/self-referencing next pointer.
        if (next != 0 && (next == ifd || next < (ulong)header || next > (ulong)bytes.Length - (ulong)countSize))
            throw Refuse("next-directory-offset");
        ulong width = Scalar(bytes, fields, 256, little), height = Scalar(bytes, fields, 257, little);
        if (width == 0 || height == 0 || width > MaxDimension || height > MaxDimension || width * height > MaxPixels)
            throw Refuse("dimensions");
        ulong samples = Scalar(bytes, fields, 277, little, 1);
        if (samples == 0 || samples > 4) throw Refuse("samples-per-pixel");
        ulong orientation = Scalar(bytes, fields, 274, little, 1);
        if (orientation is < 1 or > 8) throw Refuse("orientation");
        ulong planar = Scalar(bytes, fields, 284, little, 1);
        if (planar is not 1 and not 2) throw Refuse("planar-configuration");
        ulong[] bits = fields.TryGetValue(258, out var bps) ? Values(bytes, bps, little, 4) : [1];
        if (bits.Length != 1 && bits.Length != (int)samples || bits.Any(x => x is not 1 and not 2 and not 4 and not 8 and not 16))
            throw Refuse("bits-per-sample");
        ulong bitsPerPixel = bits.Length == 1 ? bits[0] * samples : bits.Aggregate(0UL, (a, b) => a + b);
        bool tiled = fields.ContainsKey(324) || fields.ContainsKey(325);
        if (tiled && (fields.ContainsKey(273) || fields.ContainsKey(279))) throw Refuse("mixed-storage");
        ulong blockWidth = tiled ? Scalar(bytes, fields, 322, little) : width;
        ulong blockHeight = tiled ? Scalar(bytes, fields, 323, little) : Scalar(bytes, fields, 278, little, height);
        if (blockWidth == 0 || blockHeight == 0 || blockWidth > MaxDimension || (tiled && blockHeight > MaxDimension))
            throw Refuse("storage-dimensions");
        // A strip may legally declare RowsPerStrip=UINT_MAX; only existing rows are decoded.
        ulong effectiveHeight = tiled ? blockHeight : Math.Min(blockHeight, height);
        ulong storedBits = planar == 1 ? bitsPerPixel : bits.Max();
        ulong rowBytes = checked((blockWidth * storedBits + 7) / 8);
        if (checked(rowBytes * effectiveHeight) > MaxDecodedSegmentBytes) throw Refuse("decoded-storage-size");
        ulong expected = tiled ? checked(((width + blockWidth - 1) / blockWidth) * ((height + blockHeight - 1) / blockHeight))
            : (height + blockHeight - 1) / blockHeight;
        if (planar == 2) expected *= samples;
        if (expected == 0 || expected > MaxSegments) throw Refuse("storage-count");
        ushort offsetsTag = tiled ? (ushort)324 : (ushort)273, countsTag = tiled ? (ushort)325 : (ushort)279;
        if (!fields.TryGetValue(offsetsTag, out var offsets) || !fields.TryGetValue(countsTag, out var lengths)) throw Refuse("storage-fields");
        if (offsets.Count != expected || lengths.Count != expected) throw Refuse("storage-count");
        var starts = Values(bytes, offsets, little, MaxSegments);
        var sizes = Values(bytes, lengths, little, MaxSegments);
        for (int i = 0; i < starts.Length; i++)
        {
            if (starts[i] < (ulong)header || sizes[i] == 0 || sizes[i] > MaxEncodedBytes) throw Refuse("storage-range");
            Range(bytes, starts[i], sizes[i]);
        }
        return new((int)width, (int)height, big, tiled, (int)fieldCount, (long)referencedBytes,
            starts.Length, (int)bitsPerPixel, (int)samples, (int)orientation, ifd, next);
    }

    private static ulong Scalar(ReadOnlySpan<byte> bytes, Dictionary<ushort, Field> fields, ushort tag, bool little, ulong? fallback = null)
    {
        if (!fields.TryGetValue(tag, out var field)) return fallback ?? throw Refuse("required-field");
        if (field.Count != 1) throw Refuse("scalar-count");
        return Values(bytes, field, little, 1)[0];
    }

    private static ulong[] Values(ReadOnlySpan<byte> bytes, Field field, bool little, int max)
    {
        if (field.Count == 0 || field.Count > (ulong)max || field.Type is not 3 and not 4 and not 16 and not 13 and not 18)
            throw Refuse("integer-field");
        int size = field.Type == 3 ? 2 : field.Type is 4 or 13 ? 4 : 8;
        var values = new ulong[(int)field.Count];
        for (int i = 0; i < values.Length; i++) values[i] = size == 2 ? U16(bytes, field.DataOffset + i * size, little)
            : size == 4 ? U32(bytes, field.DataOffset + i * size, little) : U64(bytes, field.DataOffset + i * size, little);
        return values;
    }

    private static int Range(ReadOnlySpan<byte> bytes, ulong offset, ulong count)
    {
        if (offset > (ulong)bytes.Length || count > (ulong)bytes.Length - offset) throw Refuse("truncated-range");
        return (int)offset;
    }
    private static ushort U16(ReadOnlySpan<byte> b, int p, bool le) => le ? BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(p, 2)) : BinaryPrimitives.ReadUInt16BigEndian(b.Slice(p, 2));
    private static uint U32(ReadOnlySpan<byte> b, int p, bool le) => le ? BinaryPrimitives.ReadUInt32LittleEndian(b.Slice(p, 4)) : BinaryPrimitives.ReadUInt32BigEndian(b.Slice(p, 4));
    private static ulong U64(ReadOnlySpan<byte> b, int p, bool le) => le ? BinaryPrimitives.ReadUInt64LittleEndian(b.Slice(p, 8)) : BinaryPrimitives.ReadUInt64BigEndian(b.Slice(p, 8));
    private static InvalidDataException Refuse(string reason) => new("Experimental TIFF admission refused: " + reason);
}
