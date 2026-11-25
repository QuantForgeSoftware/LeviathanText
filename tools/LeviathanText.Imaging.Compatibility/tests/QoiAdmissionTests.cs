using System.Buffers.Binary;
using LeviathanText.Imaging.Compatibility;
using SkiaSharp;

public sealed class QoiAdmissionTests
{
    [Fact]
    public void All_six_chunk_forms_preserve_unassociated_alpha_and_stored_pixel_order()
    {
        // RGBA, RGB, DIFF, LUMA, INDEX, RUN (two pixels). Index26 hashes the first pixel.
        var bytes = File(7, 1, [0xff, 100, 110, 120, 128, 0xfe, 1, 2, 3, 0x76, 0xa5, 0xa5, 0x1a, 0xc1]);
        var before = bytes.ToArray(); using var decoded = BoundedQoiDecoder.Decode(bytes);
        SKColor[] expected = [new(100, 110, 120, 128), new(1, 2, 3, 128), new(2, 1, 3, 128), new(9, 6, 5, 128), new(100, 110, 120, 128), new(100, 110, 120, 128), new(100, 110, 120, 128)];
        // Independent public Skia SetPixel establishes the same premultiplication contract.
        using var reference = new SKBitmap(7, 1, SKColorType.Bgra8888, SKAlphaType.Premul);
        for (int x = 0; x < expected.Length; x++) { reference.SetPixel(x, 0, expected[x]); Assert.Equal(reference.GetPixel(x, 0), decoded.Bitmap.GetPixel(x, 0)); }
        Assert.Equal(before, bytes);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)), decoded.EncodedSha256);
    }

    [Fact]
    public void Diff_and_luma_deltas_wrap_at_channel_boundaries()
    {
        using var decoded = BoundedQoiDecoder.Decode(File(2, 1, [0x40, 0x80, 0x00]));
        Assert.Equal(new SKColor(254, 254, 254), decoded.Bitmap.GetPixel(0, 0));
        Assert.Equal(new SKColor(214, 222, 214), decoded.Bitmap.GetPixel(1, 0));
    }

    [Fact]
    public void Initial_index_is_transparent_black_while_initial_run_is_opaque_black()
    {
        using var index = BoundedQoiDecoder.Decode(File(1, 1, [0]));
        using var run = BoundedQoiDecoder.Decode(File(1, 1, [0xc0]));
        Assert.Equal(new SKColor(0, 0, 0, 0), index.Bitmap.GetPixel(0, 0));
        Assert.Equal(SKColors.Black, run.Bitmap.GetPixel(0, 0));
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void Colorspace_and_channel_metadata_do_not_transform_pixels(byte colorspace)
    {
        var bytes = File(1, 1, [0xff, 13, 23, 33, 255]); bytes[12] = 3; bytes[13] = colorspace;
        using var decoded = BoundedQoiDecoder.Decode(bytes);
        Assert.Equal(new SKColor(13, 23, 33), decoded.Bitmap.GetPixel(0, 0));
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    public void Truncated_pixel_chunks_refuse_instead_of_reading_marker_as_pixel_data(int length)
        => Assert.Throws<InvalidDataException>(() => BoundedQoiDecoder.Decode(File(1, 1, new byte[] { 0xff, 10, 20, 30 }.Take(length + 1).ToArray())));

    [Fact]
    public void Run_cannot_write_past_the_declared_pixel_count()
        => Assert.Throws<InvalidDataException>(() => BoundedQoiDecoder.Decode(File(1, 1, [0xc1])));

    [Fact]
    public void Trailing_chunks_and_missing_end_marker_are_explicit_refusals()
    {
        Assert.Throws<InvalidDataException>(() => BoundedQoiDecoder.Decode(File(1, 1, [0xc0, 0xc0])));
        var bytes = File(1, 1, [0xc0]); bytes[^1] = 0;
        Assert.Throws<InvalidDataException>(() => BoundedQoiDecoder.Decode(bytes));
    }

    [Theory]
    [InlineData(0, 1)] [InlineData(1, 0)] [InlineData(12001, 1)] [InlineData(12000, 12000)]
    public void Invalid_or_over_budget_dimensions_refuse_before_destination_allocation(uint width, uint height)
        => Assert.Throws<InvalidDataException>(() => BoundedQoiDecoder.Decode(File(width, height, [0xc0])));

    [Fact]
    public void Cancellation_precedes_parsing_and_result_disposal_releases_bitmap()
    {
        Assert.Throws<OperationCanceledException>(() => BoundedQoiDecoder.Decode([], new CancellationToken(true)));
        var decoded = BoundedQoiDecoder.Decode(File(1, 1, [0xc0])); decoded.Dispose();
        Assert.Equal(IntPtr.Zero, decoded.Bitmap.Handle);
    }

    internal static byte[] File(uint width, uint height, byte[] chunks)
    {
        var bytes = new byte[14 + chunks.Length + 8]; "qoif"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4), width); BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(8), height);
        bytes[12] = 4; chunks.CopyTo(bytes, 14); bytes[^1] = 1; return bytes;
    }
}
