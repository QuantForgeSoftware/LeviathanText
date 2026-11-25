using System.Buffers.Binary;
using LeviathanText.Imaging.Compatibility;
using SkiaSharp;

public sealed class TiffAdmissionTests
{
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    [InlineData(5)] [InlineData(6)] [InlineData(7)] [InlineData(8)]
    public void Decoder_preserves_stored_frame_pixels_orientation_bytes_and_checksum(int orientation)
    {
        var bytes = Fixture(orientation: orientation); var before = bytes.ToArray();
        using var result = BoundedTiffDecoder.Decode(bytes);
        Assert.Equal(3, result.Bitmap.Width); Assert.Equal(2, result.Bitmap.Height);
        Assert.Equal(new SKColor(255, 0, 0), result.Bitmap.GetPixel(0, 0));
        Assert.Equal(new SKColor(0, 255, 0), result.Bitmap.GetPixel(1, 0));
        Assert.Equal(new SKColor(0, 0, 255), result.Bitmap.GetPixel(2, 0));
        Assert.Equal(new SKColor(70, 80, 90), result.Bitmap.GetPixel(2, 1));
        Assert.Equal(before, bytes); Assert.Equal(orientation, result.Source.Orientation);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(before)), result.EncodedSha256);
    }

    [Fact]
    public void Disposing_result_releases_native_bitmap()
    {
        var result = BoundedTiffDecoder.Decode(Fixture()); result.Dispose();
        Assert.Equal(IntPtr.Zero, result.Bitmap.Handle);
    }

    [Fact]
    public void Precancelled_call_never_admits_or_decodes_even_invalid_input()
        => Assert.Throws<OperationCanceledException>(() => BoundedTiffDecoder.Decode([], new CancellationToken(true)));

    [Fact]
    public void Caller_pixel_reuse_after_admission_cannot_change_decoded_pixels_or_returned_hash()
    {
        var encoded = Fixture(); var before = encoded.ToArray();
        using var decoded = BoundedTiffDecoder.DecodeCore(encoded, default, () => encoded[^18] = 17);
        Assert.Equal(new SKColor(255, 0, 0), decoded.Bitmap.GetPixel(0, 0));
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(before)), decoded.EncodedSha256);
        Assert.NotEqual(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(encoded)), decoded.EncodedSha256);
    }

    [Fact]
    public void Caller_header_reuse_after_admission_cannot_bypass_the_admitted_frame()
    {
        var encoded = Fixture();
        using var decoded = BoundedTiffDecoder.DecodeCore(encoded, default, () => U32(encoded, Entry(0) + 8, 4));
        Assert.Equal(3, decoded.Source.Width); Assert.Equal(3, decoded.Bitmap.Width);
        Assert.Equal(new SKColor(70, 80, 90), decoded.Bitmap.GetPixel(2, 1));
    }

    [Fact]
    public void Oversized_encoded_input_refuses_before_copying_the_caller_buffer()
    {
        var encoded = new byte[TiffPreflight.MaxEncodedBytes + 1];
        long before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<InvalidDataException>(() => BoundedTiffDecoder.Decode(encoded));
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated < encoded.Length, "Rejected input must not allocate another whole encoded buffer.");
    }

    [Fact]
    public void BigTiff_inline_short_array_and_64bit_offsets_decode_without_source_changes()
    {
        var bytes = BigFixture(); var before = bytes.ToArray();
        using var decoded = BoundedTiffDecoder.Decode(bytes);
        Assert.True(decoded.Source.BigTiff); Assert.Equal(3, decoded.Bitmap.Width);
        Assert.Equal(new SKColor(255, 0, 0), decoded.Bitmap.GetPixel(0, 0));
        Assert.Equal(new SKColor(70, 80, 90), decoded.Bitmap.GetPixel(2, 1));
        Assert.Equal(before, bytes);
    }

    [Fact]
    public void BigTiff_huge_directory_offset_refuses_without_narrowing_or_seeking()
    {
        var bytes = BigFixture(); BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(8), ulong.MaxValue);
        Assert.Throws<InvalidDataException>(() => TiffPreflight.Inspect(bytes));
    }

    [Theory]
    [InlineData(0)] [InlineData(-1)]
    public void Invalid_preview_budget_is_refused_before_any_decode(long budget)
        => Assert.Throws<ArgumentOutOfRangeException>(() => BoundedTiffDecoder.DecodeBounded([], budget));

    [Fact]
    public void Bounded_and_band_outputs_keep_source_frame_hash_and_exact_pixel_location()
    {
        var bytes = Fixture(); using var full = BoundedTiffDecoder.Decode(bytes);
        using var bounded = BoundedTiffDecoder.DecodeBounded(bytes, 2);
        using var band = BoundedTiffDecoder.DecodeBand(bytes, 1, 99);
        Assert.InRange((long)bounded.Bitmap.Width * bounded.Bitmap.Height, 1, 2);
        Assert.Equal(3, bounded.Source.Width); Assert.Equal(2, bounded.Source.Height);
        Assert.Equal(full.EncodedSha256, bounded.EncodedSha256);
        Assert.Equal(3, band.Bitmap.Width); Assert.Equal(1, band.Bitmap.Height);
        for (int x = 0; x < 3; x++) Assert.Equal(full.Bitmap.GetPixel(x, 1), band.Bitmap.GetPixel(x, 0));
        Assert.Equal(full.EncodedSha256, band.EncodedSha256);
    }

    [Fact]
    public void Mutated_directories_are_bounded_refusals_or_bounded_admissions_not_parser_exceptions()
    {
        var random = new Random(1729); var original = Fixture();
        for (int n = 0; n < 5000; n++)
        {
            var bytes = original.ToArray();
            for (int i = 0; i < 1 + n % 4; i++) bytes[random.Next(bytes.Length)] = (byte)random.Next(256);
            try
            {
                var info = TiffPreflight.Inspect(bytes);
                Assert.InRange(info.Width, 1, TiffPreflight.MaxDimension);
                Assert.InRange(info.Height, 1, TiffPreflight.MaxDimension);
                Assert.InRange((long)info.Width * info.Height, 1, TiffPreflight.MaxPixels);
                Assert.InRange(info.FieldCount, 1, TiffPreflight.MaxFields);
                Assert.InRange(info.SegmentCount, 1, TiffPreflight.MaxSegments);
            }
            catch (InvalidDataException) { /* An explicit bounded refusal is expected. No codec is invoked. */ }
        }
    }

    [Theory]
    [InlineData(0, 0)] [InlineData(0, 12_001)] [InlineData(0, uint.MaxValue)]
    [InlineData(1, 0)] [InlineData(1, 12_001)] [InlineData(1, uint.MaxValue)]
    public void Hostile_dimension_values_are_refused_before_codec_allocation(int field, uint value)
    {
        var bytes = Fixture(); U32(bytes, Entry(field) + 8, value);
        Assert.Contains("dimensions", Assert.Throws<InvalidDataException>(() => TiffPreflight.Inspect(bytes)).Message);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(7)]
    public void Truncated_header_is_refused(int length)
        => Assert.Throws<InvalidDataException>(() => TiffPreflight.Inspect(new byte[length]));

    [Fact]
    public void Encoded_ceiling_is_checked_before_any_header_or_codec_parsing()
    {
        var bytes = new byte[TiffPreflight.MaxEncodedBytes + 1];
        Assert.Contains("encoded-size", Assert.Throws<InvalidDataException>(() => TiffPreflight.Inspect(bytes)).Message);
    }

    [Theory]
    [InlineData(0)] [InlineData(513)] [InlineData(65535)]
    public void Directory_count_is_bounded_before_entry_access(int count)
    {
        var bytes = Fixture(); U16(bytes, 8, (ushort)count);
        Assert.Contains("field-count", Assert.Throws<InvalidDataException>(() => TiffPreflight.Inspect(bytes)).Message);
    }

    [Fact]
    public void Duplicate_tags_refuse_instead_of_choosing_a_different_width()
    {
        var bytes = Fixture(); U16(bytes, Entry(1), 256);
        Assert.Contains("duplicate-field", Assert.Throws<InvalidDataException>(() => TiffPreflight.Inspect(bytes)).Message);
    }

    [Fact]
    public void Huge_field_count_is_refused_without_allocating_its_data()
    {
        var bytes = Fixture(); U32(bytes, Entry(2) + 4, uint.MaxValue);
        Assert.Contains("field-type-or-size", Assert.Throws<InvalidDataException>(() => TiffPreflight.Inspect(bytes)).Message);
    }

    [Fact]
    public void Out_of_file_tag_offset_is_refused_before_codec()
    {
        var bytes = Fixture(); U32(bytes, Entry(2) + 8, uint.MaxValue);
        Assert.Contains("truncated-range", Assert.Throws<InvalidDataException>(() => TiffPreflight.Inspect(bytes)).Message);
    }

    [Fact]
    public void Out_of_file_strip_range_is_refused_before_codec()
    {
        var bytes = Fixture(); U32(bytes, Entry(8) + 8, uint.MaxValue);
        Assert.Contains("storage-range", Assert.Throws<InvalidDataException>(() => TiffPreflight.Inspect(bytes)).Message);
    }

    [Fact]
    public void Missing_or_inconsistent_strip_arrays_refuse_instead_of_guessing()
    {
        var bytes = Fixture(); U32(bytes, Entry(6) + 4, 2);
        Assert.Contains("storage-count", Assert.Throws<InvalidDataException>(() => TiffPreflight.Inspect(bytes)).Message);
    }

    [Fact]
    public void Self_referencing_next_directory_is_refused_without_following_it()
    {
        var bytes = Fixture(); U32(bytes, 10 + 10 * 12, 8);
        Assert.Contains("next-directory-offset", Assert.Throws<InvalidDataException>(() => TiffPreflight.Inspect(bytes)).Message);
    }

    [Theory]
    [InlineData(0)] [InlineData(9)]
    public void Invalid_orientation_refuses_before_in_memory_override(int orientation)
    {
        var bytes = Fixture(orientation: orientation);
        Assert.Contains("orientation", Assert.Throws<InvalidDataException>(() => TiffPreflight.Inspect(bytes)).Message);
    }

    [Fact]
    public void Decoder_does_not_change_process_global_error_handler()
    {
        var sentinel = new BitMiracle.LibTiff.Classic.TiffErrorHandler();
        var previous = BitMiracle.LibTiff.Classic.Tiff.SetErrorHandler(sentinel);
        try
        {
            using var decoded = BoundedTiffDecoder.Decode(Fixture());
            var observed = BitMiracle.LibTiff.Classic.Tiff.SetErrorHandler(sentinel);
            Assert.Same(sentinel, observed);
        }
        finally { BitMiracle.LibTiff.Classic.Tiff.SetErrorHandler(previous); }
    }

    internal static byte[] Fixture(int orientation = 1)
    {
        // Tiny independent uncompressed classic TIFF: one 3x2 RGB strip; stored-order colors.
        int values = 8 + 2 + 10 * 12 + 4, raster = values + 6;
        var b = new byte[raster + 18]; b[0] = b[1] = (byte)'I'; U16(b, 2, 42); U32(b, 4, 8); U16(b, 8, 10);
        Field(b, 0, 256, 4, 1, 3); Field(b, 1, 257, 4, 1, 2);
        Field(b, 2, 258, 3, 3, (uint)values); Field(b, 3, 259, 3, 1, 1);
        Field(b, 4, 262, 3, 1, 2); Field(b, 5, 274, 3, 1, (uint)orientation);
        Field(b, 6, 273, 4, 1, (uint)raster); Field(b, 7, 277, 3, 1, 3);
        Field(b, 8, 279, 4, 1, 18); Field(b, 9, 278, 4, 1, 2);
        U16(b, values, 8); U16(b, values + 2, 8); U16(b, values + 4, 8);
        new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 255, 10, 20, 30, 40, 50, 60, 70, 80, 90 }.CopyTo(b, raster);
        return b;
    }

    private static byte[] BigFixture()
    {
        // Independent BigTIFF encoding with a six-byte inline BitsPerSample value.
        var original = Fixture(); const int raster = 16 + 8 + 10 * 20 + 8;
        var b = new byte[raster + 18]; b[0] = b[1] = (byte)'I'; U16(b, 2, 43); U16(b, 4, 8);
        BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(8), 16);
        BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(16), 10);
        for (int i = 0; i < 10; i++)
        {
            int source = Entry(i), target = 24 + i * 20;
            ushort tag = BinaryPrimitives.ReadUInt16LittleEndian(original.AsSpan(source));
            ushort type = BinaryPrimitives.ReadUInt16LittleEndian(original.AsSpan(source + 2));
            U16(b, target, tag); U16(b, target + 2, type);
            BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(target + 4), i == 2 ? 3UL : 1UL);
            if (i == 2) { U16(b, target + 12, 8); U16(b, target + 14, 8); U16(b, target + 16, 8); }
            else U32(b, target + 12, i == 6 ? raster : BinaryPrimitives.ReadUInt32LittleEndian(original.AsSpan(source + 8)));
        }
        original.AsSpan(original.Length - 18).CopyTo(b.AsSpan(raster)); return b;
    }
    private static int Entry(int i) => 10 + i * 12;
    private static void Field(byte[] b, int index, ushort tag, ushort type, uint count, uint value)
    { int p = Entry(index); U16(b, p, tag); U16(b, p + 2, type); U32(b, p + 4, count); U32(b, p + 8, value); }
    private static void U16(byte[] b, int p, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(p), value);
    private static void U32(byte[] b, int p, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(p), value);
}
