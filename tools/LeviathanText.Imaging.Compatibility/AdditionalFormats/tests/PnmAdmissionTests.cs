using System.Text;
using LeviathanText.Imaging.Compatibility.AdditionalFormats;
using SkiaSharp;

public sealed class PnmAdmissionTests
{
    [Fact]
    public void Plain_bilevel_accepts_compact_bits_whitespace_comments_and_preserves_rows()
    {
        using var decoded = BoundedPnmDecoder.Decode("P1\n# header\n3 2\n010\n1 # sample\n01\n"u8.ToArray());
        Assert.Equal(3, decoded.Bitmap.Width); Assert.Equal(2, decoded.Bitmap.Height);
        Assert.Equal(SKColors.White, decoded.Bitmap.GetPixel(0, 0)); Assert.Equal(SKColors.Black, decoded.Bitmap.GetPixel(1, 0));
        Assert.Equal(SKColors.Black, decoded.Bitmap.GetPixel(0, 1)); Assert.Equal(SKColors.White, decoded.Bitmap.GetPixel(1, 1));
    }

    [Theory]
    [InlineData("P2\n3 1\n15\n0 7 15", 0, 119, 255)]
    [InlineData("P2\n3 1\n100\n10 30 90", 26, 77, 230)]
    public void Plain_grayscale_uses_declared_nearest_normalized_samples(string text, byte a, byte b, byte c)
    {
        using var decoded = BoundedPnmDecoder.Decode(Encoding.ASCII.GetBytes(text));
        Assert.Equal(a, decoded.Bitmap.GetPixel(0, 0).Red); Assert.Equal(b, decoded.Bitmap.GetPixel(1, 0).Red); Assert.Equal(c, decoded.Bitmap.GetPixel(2, 0).Red);
    }

    [Fact]
    public void Plain_rgb_keeps_channel_and_source_order()
    {
        var bytes = "P3\n2 1\n255\n10 20 30 70 80 90\n"u8.ToArray(); var before = bytes.ToArray();
        using var decoded = BoundedPnmDecoder.Decode(bytes);
        Assert.Equal(new SKColor(10, 20, 30), decoded.Bitmap.GetPixel(0, 0)); Assert.Equal(new SKColor(70, 80, 90), decoded.Bitmap.GetPixel(1, 0));
        Assert.Equal(before, bytes); Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)), decoded.EncodedSha256);
    }

    [Fact]
    public void Binary_bilevel_row_padding_does_not_become_next_row_pixels()
    {
        var bytes = "P4\n9 2\n"u8.ToArray().Concat(new byte[] { 0xaa, 0x80, 0x55, 0x00 }).ToArray();
        using var decoded = BoundedPnmDecoder.Decode(bytes);
        Assert.Equal(SKColors.Black, decoded.Bitmap.GetPixel(0, 0)); Assert.Equal(SKColors.Black, decoded.Bitmap.GetPixel(8, 0));
        Assert.Equal(SKColors.White, decoded.Bitmap.GetPixel(0, 1)); Assert.Equal(SKColors.White, decoded.Bitmap.GetPixel(8, 1));
    }

    [Fact]
    public void First_binary_sample_may_be_whitespace_or_hash_without_becoming_header()
    {
        var bytes = "P5\n2 1\n255\n"u8.ToArray().Concat(new byte[] { 35, 10 }).ToArray();
        using var decoded = BoundedPnmDecoder.Decode(bytes);
        Assert.Equal((byte)35, decoded.Bitmap.GetPixel(0, 0).Red); Assert.Equal((byte)10, decoded.Bitmap.GetPixel(1, 0).Red);
    }

    [Fact]
    public void Sixteen_bit_binary_samples_use_big_endian_and_nearest_normalization()
    {
        var bytes = "P6\n1 1\n65535\n"u8.ToArray().Concat(new byte[] { 0, 0, 0x80, 0, 0xff, 0xff }).ToArray();
        using var decoded = BoundedPnmDecoder.Decode(bytes);
        Assert.Equal(new SKColor(0, 128, 255), decoded.Bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void Raw_sequence_consumes_only_first_image_but_hashes_all_source_bytes()
    {
        var bytes = "P5\n1 1\n255\n"u8.ToArray().Concat(new byte[] { 71 }).Concat("P5\n1 1\n255\n"u8.ToArray()).Concat(new byte[] { 17 }).ToArray();
        using var decoded = BoundedPnmDecoder.Decode(bytes);
        Assert.Equal((byte)71, decoded.Bitmap.GetPixel(0, 0).Red); Assert.True(decoded.FirstRasterEnd < bytes.Length);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)), decoded.EncodedSha256);
    }

    [Theory]
    [InlineData("P2\n0 1\n255\n0")]
    [InlineData("P2\n12001 1\n255\n0")]
    [InlineData("P2\n12000 12000\n255\n0")]
    [InlineData("P2\n9999999999999999999999 1\n255\n0")]
    [InlineData("P2\n1 1\n0\n0")]
    [InlineData("P2\n1 1\n65536\n0")]
    [InlineData("P2\n1 1\n15\n16")]
    [InlineData("P2\n1 1\n15\n-1")]
    [InlineData("P1\n1 1\n2")]
    [InlineData("P3\n1 1\n255\n1 2")]
    public void Invalid_headers_samples_and_incomplete_rasters_refuse(string text)
        => Assert.Throws<InvalidDataException>(() => BoundedPnmDecoder.Decode(Encoding.ASCII.GetBytes(text)));

    [Theory]
    [InlineData("P4\n9 1\n")]
    [InlineData("P5\n2 1\n65535\n")]
    [InlineData("P6\n1 1\n255\n")]
    public void Truncated_binary_raster_refuses_before_destination_allocation(string text)
        => Assert.Throws<InvalidDataException>(() => BoundedPnmDecoder.Decode(Encoding.ASCII.GetBytes(text)));

    [Fact]
    public void Cancellation_precedes_parsing_and_result_disposal_releases_bitmap()
    {
        Assert.Throws<OperationCanceledException>(() => BoundedPnmDecoder.Decode([], new CancellationToken(true)));
        var decoded = BoundedPnmDecoder.Decode("P1\n1 1\n1"u8.ToArray()); decoded.Dispose();
        Assert.Equal(IntPtr.Zero, decoded.Bitmap.Handle);
    }
}
