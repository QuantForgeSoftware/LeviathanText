using System.Buffers.Binary;
using LeviathanText.Imaging.Compatibility.AdditionalFormats;
using SkiaSharp;

public sealed class TgaAdmissionTests
{
    [Fact]
    public void Five_bit_samples_match_the_independent_nearest_normalized_golden_table()
    {
        byte[] expected = [0, 8, 16, 25, 33, 41, 49, 58, 66, 74, 82, 90, 99, 107, 115, 123, 132, 140, 148, 156, 165, 173, 181, 189, 197, 206, 214, 222, 230, 239, 247, 255];
        var data = new byte[64];
        for (int i = 0; i < 32; i++) BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(i * 2), (ushort)((i << 10) | (i << 5) | i));
        using var decoded = BoundedTgaDecoder.Decode(Tga(32, 1, 2, 16, 32, data));
        for (int x = 0; x < 32; x++) Assert.Equal(new SKColor(expected[x], expected[x], expected[x]), decoded.Bitmap.GetPixel(x, 0));
    }
    [Theory]
    [InlineData(0, 0, 255, 255)] [InlineData(16, 255, 255, 0)]
    [InlineData(32, 255, 0, 0)] [InlineData(48, 0, 0, 255)]
    public void All_four_origins_map_image_data_to_the_expected_corners(int descriptor, byte r, byte g, byte b)
    {
        // Stored pixels: red/green/blue then cyan/magenta/yellow.
        var bytes = Tga(3, 2, 2, 24, descriptor, [0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 0, 255, 0, 255, 0, 255, 255]);
        using var decoded = BoundedTgaDecoder.Decode(bytes);
        Assert.Equal(3, decoded.Bitmap.Width); Assert.Equal(2, decoded.Bitmap.Height);
        Assert.Equal(new SKColor(r, g, b), decoded.Bitmap.GetPixel(0, 0));
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)), decoded.EncodedSha256);
    }

    [Fact]
    public void Mixed_rle_and_raw_packets_keep_packet_counts_and_pixel_order()
    {
        var bytes = Tga(6, 1, 10, 24, 32, [0x82, 0, 0, 255, 0x02, 0, 255, 0, 255, 0, 0, 255, 255, 255]);
        using var decoded = BoundedTgaDecoder.Decode(bytes);
        for (int x = 0; x < 3; x++) Assert.Equal(SKColors.Red, decoded.Bitmap.GetPixel(x, 0));
        Assert.Equal(SKColors.Lime, decoded.Bitmap.GetPixel(3, 0)); Assert.Equal(SKColors.Blue, decoded.Bitmap.GetPixel(4, 0)); Assert.Equal(SKColors.White, decoded.Bitmap.GetPixel(5, 0));
    }

    [Fact]
    public void Color_map_first_entry_index_is_not_assumed_to_be_zero()
    {
        var bytes = Tga(2, 1, 1, 8, 32, [0, 0, 255, 255, 0, 0, 5, 6]);
        bytes[1] = 1; U16(bytes, 3, 5); U16(bytes, 5, 2); bytes[7] = 24;
        using var decoded = BoundedTgaDecoder.Decode(bytes);
        Assert.Equal(SKColors.Red, decoded.Bitmap.GetPixel(0, 0)); Assert.Equal(SKColors.Blue, decoded.Bitmap.GetPixel(1, 0));
        bytes[^1] = 7; Assert.Throws<InvalidDataException>(() => BoundedTgaDecoder.Decode(bytes));
    }

    [Fact]
    public void Thirty_two_bit_alpha_uses_the_premultiplied_destination_contract()
    {
        var bytes = Tga(1, 1, 2, 32, 40, [240, 10, 100, 128]);
        using var decoded = BoundedTgaDecoder.Decode(bytes);
        using var reference = new SKBitmap(1, 1, SKColorType.Bgra8888, SKAlphaType.Premul);
        reference.SetPixel(0, 0, new SKColor(100, 10, 240, 128));
        Assert.Equal(reference.GetPixel(0, 0), decoded.Bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void Gray_alpha_and_image_id_have_independent_bounded_layouts()
    {
        using var gray = BoundedTgaDecoder.Decode(Tga(2, 1, 3, 8, 32, [17, 33]));
        Assert.Equal(new SKColor(17, 17, 17), gray.Bitmap.GetPixel(0, 0));
        using var alpha = BoundedTgaDecoder.Decode(Tga(1, 1, 3, 16, 40, [200, 0]));
        Assert.Equal(new SKColor(0, 0, 0, 0), alpha.Bitmap.GetPixel(0, 0));
        var bytes = Tga(1, 1, 2, 24, 32, [99, 88, 77, 3, 9, 17]); bytes[0] = 3;
        using var id = BoundedTgaDecoder.Decode(bytes);
        Assert.Equal(new SKColor(17, 9, 3), id.Bitmap.GetPixel(0, 0));
    }

    [Theory]
    [InlineData(0)] [InlineData(12)] [InlineData(255)]
    public void Unsupported_image_types_refuse_before_decoding(int imageType)
        => Assert.Throws<InvalidDataException>(() => BoundedTgaDecoder.Decode(Tga(1, 1, imageType, 24, 32, [0, 0, 0])));

    [Theory]
    [InlineData(0, 1)] [InlineData(1, 0)] [InlineData(12001, 1)] [InlineData(12000, 12000)]
    public void Invalid_or_over_budget_dimensions_refuse(int width, int height)
        => Assert.Throws<InvalidDataException>(() => BoundedTgaDecoder.Decode(Tga(width, height, 2, 24, 32, [0, 0, 0])));

    [Fact]
    public void Interleaving_truncated_id_raster_and_rle_overrun_are_bounded_refusals()
    {
        Assert.Throws<InvalidDataException>(() => BoundedTgaDecoder.Decode(Tga(1, 1, 2, 24, 64, [0, 0, 0])));
        var id = Tga(1, 1, 2, 24, 32, []); id[0] = 255;
        Assert.Throws<InvalidDataException>(() => BoundedTgaDecoder.Decode(id));
        Assert.Throws<InvalidDataException>(() => BoundedTgaDecoder.Decode(Tga(3, 2, 2, 24, 32, [0, 0, 0])));
        Assert.Throws<InvalidDataException>(() => BoundedTgaDecoder.Decode(Tga(1, 1, 10, 24, 32, [0x81, 0, 0, 0])));
        Assert.Throws<InvalidDataException>(() => BoundedTgaDecoder.Decode(Tga(1, 1, 10, 24, 32, [0x80, 0])));
    }

    [Fact]
    public void Cancellation_precedes_parsing_and_result_disposal_releases_bitmap()
    {
        Assert.Throws<OperationCanceledException>(() => BoundedTgaDecoder.Decode([], new CancellationToken(true)));
        var decoded = BoundedTgaDecoder.Decode(Tga(1, 1, 2, 24, 32, [0, 0, 0])); decoded.Dispose();
        Assert.Equal(IntPtr.Zero, decoded.Bitmap.Handle);
    }

    private static byte[] Tga(int width, int height, int imageType, int depth, int descriptor, byte[] imageData)
    {
        var bytes = new byte[18 + imageData.Length]; bytes[2] = (byte)imageType; bytes[16] = (byte)depth; bytes[17] = (byte)descriptor;
        U16(bytes, 12, (ushort)width); U16(bytes, 14, (ushort)height); imageData.CopyTo(bytes, 18); return bytes;
    }
    private static void U16(byte[] bytes, int offset, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), value);
}
