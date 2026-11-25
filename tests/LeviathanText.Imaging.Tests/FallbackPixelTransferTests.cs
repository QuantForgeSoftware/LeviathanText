using System.Text;
using LeviathanText.Contracts;
using SkiaSharp;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Formats.Tiff;
using SixLabors.ImageSharp.Formats.Tiff.Constants;
using Xunit;

namespace LeviathanText.Imaging.Tests;

public sealed class FallbackPixelTransferTests
{
    [Theory]
    [InlineData(false, 0)] [InlineData(false, 16)] [InlineData(false, 32)] [InlineData(false, 48)]
    [InlineData(true, 0)] [InlineData(true, 16)] [InlineData(true, 32)] [InlineData(true, 48)]
    public void Every_alpha_value_survives_tga_origins_and_rle_with_exact_legacy_pixels(bool rle, int origin)
        => AssertPublicFallback(Tga(rle, origin), $"tga-{rle}-{origin}");

    [Theory]
    [InlineData("qoi-alpha")] [InlineData("tiff-alpha")] [InlineData("tiff-metadata")] [InlineData("pgm16-legacy")]
    [InlineData("ppm16-legacy")] [InlineData("ppm-first-whitespace-legacy")]
    public void Other_fallback_formats_keep_parser_pixels_and_public_metadata(string format)
        => AssertPublicFallback(format switch
        {
            "qoi-alpha" => Qoi(), "tiff-alpha" => Tiff(false), "tiff-metadata" => Tiff(false, true),
            "pgm16-legacy" => Pnm(false, true), "ppm16-legacy" => Pnm(true, true),
            _ => Pnm(true, false),
        }, format);

    [Fact]
    public void Multi_frame_tiff_still_uses_first_frame_and_exact_encoded_identity()
        => AssertPublicFallback(Tiff(true), "tiff-multi");

    [Theory]
    [InlineData("qoi")]
    [InlineData("tiff-multi")]
    [InlineData("ppm")]
    public void Dimensions_preserves_legacy_header_result_on_ordinary_fallback_images(string format)
    {
        var bytes = format switch
        {
            "qoi" => Qoi(),
            "tiff-multi" => Tiff(true),
            _ => Pnm(true, true),
        };
        using (var native = SKCodec.Create(new MemoryStream(bytes, writable: false))) Assert.Null(native);
        var path = Temporary(bytes);
        try
        {
            var legacy = Image.Identify(path);
            Assert.NotNull(legacy);
            Assert.Equal((legacy.Width, legacy.Height), ImageDecoder.Dimensions(path));
            Assert.Equal(bytes, File.ReadAllBytes(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Invalid_fallback_input_keeps_typed_refusal_and_source_bytes()
    {
        byte[] bytes = Encoding.ASCII.GetBytes("generated invalid fallback bytes");
        var original = bytes.ToArray(); var path = Temporary(bytes);
        try
        {
            var error = Assert.Throws<LeviathanException>(() => ImageDecoder.Decode(path));
            Assert.Equal(ErrorCode.RejectedArchive, error.Error.Code);
            Assert.Equal(original, File.ReadAllBytes(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Metadata_tiff_keeps_icc_exif_xmp_and_identical_pixels_across_public_fallback_routes()
    {
        var plain = Tiff(false, opaque: true);
        var metadata = Tiff(false, true);
        using (var parsed = Image.Load<Rgba32>(new SixLabors.ImageSharp.Formats.DecoderOptions { MaxFrames = 1 }, metadata))
        {
            var rootMetadata = parsed.Metadata;
            var frameMetadata = parsed.Frames[0].Metadata;
            Assert.True(
                (rootMetadata.IccProfile is not null || frameMetadata.IccProfile is not null)
                && (rootMetadata.ExifProfile is not null || frameMetadata.ExifProfile is not null)
                && (rootMetadata.XmpProfile is not null || frameMetadata.XmpProfile is not null),
                $"ICC={rootMetadata.IccProfile is not null || frameMetadata.IccProfile is not null} EXIF={rootMetadata.ExifProfile is not null || frameMetadata.ExifProfile is not null} XMP={rootMetadata.XmpProfile is not null || frameMetadata.XmpProfile is not null}");
        }
        using (var parsedPlain = Image.Load<Rgba32>(new SixLabors.ImageSharp.Formats.DecoderOptions { MaxFrames = 1 }, plain))
        using (var parsedMetadata = Image.Load<Rgba32>(new SixLabors.ImageSharp.Formats.DecoderOptions { MaxFrames = 1 }, metadata))
        {
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
                Assert.Equal(parsedPlain[x, y], parsedMetadata[x, y]);
        }
        Assert.NotEqual(plain, metadata);
        AssertPublicFallback(metadata, "tiff-metadata");
        var plainPath = Temporary(plain); var metadataPath = Temporary(metadata);
        try
        {
            using var plainFull = ImageDecoder.Decode(plainPath);
            using var metadataFull = ImageDecoder.Decode(metadataPath);
            Assert.Equal(PixelHash(plainFull.Bitmap), PixelHash(metadataFull.Bitmap));
            Assert.Equal(ImageDecoder.ChecksumOf(plain), plainFull.SourceChecksum);
            Assert.Equal(ImageDecoder.ChecksumOf(metadata), metadataFull.SourceChecksum);
        }
        finally { File.Delete(plainPath); File.Delete(metadataPath); }
    }

    private static void AssertPublicFallback(byte[] bytes, string caseName)
    {
        // This is an explicit platform admission control: these cases must
        // exercise the ImageSharp fallback, rather than a native codec.
        using (var native = SKCodec.Create(new MemoryStream(bytes, writable: false))) Assert.Null(native);
        using var parsed = Image.Load<Rgba32>(new SixLabors.ImageSharp.Formats.DecoderOptions { MaxFrames = 1 }, bytes);
        using var expected = new SKBitmap(parsed.Width, parsed.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        parsed.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (int x = 0; x < row.Length; x++)
                {
                    var p = row[x];
                    // Deliberate legacy transfer oracle. Parser quirks are
                    // retained; this test does not replace them with spec math.
                    expected.SetPixel(x, y, new SKColor(p.R, p.G, p.B, p.A));
                }
            }
        });
        var path = Temporary(bytes);
        try
        {
            var checksum = ImageDecoder.ChecksumOf(bytes);
            Assert.Equal((parsed.Width, parsed.Height), ImageDecoder.Dimensions(path));
            using var full = ImageDecoder.Decode(path);
            using var bounded = ImageDecoder.DecodeBounded(path, 1_000_000);
            using var band = ImageDecoder.DecodeBand(path, 1, Math.Max(1, parsed.Height - 2));
            Assert.Equal(checksum, full.SourceChecksum); Assert.Equal(bytes.Length, full.EncodedBytes);
            Assert.Equal(checksum, bounded.SourceChecksum);
            Assert.Equal(parsed.Width, bounded.OriginalWidth); Assert.Equal(parsed.Height, bounded.OriginalHeight);
            Assert.Equal(1, bounded.ScaleX); Assert.Equal(1, bounded.ScaleY); Assert.False(bounded.IsScaled);
            Assert.Equal(parsed.Width, full.Bitmap.Width); Assert.Equal(parsed.Height, full.Bitmap.Height);
            Assert.Equal(parsed.Width, bounded.Bitmap.Width); Assert.Equal(parsed.Height, bounded.Bitmap.Height);
            Assert.Equal(parsed.Width, band.Width); Assert.Equal(Math.Max(1, parsed.Height - 2), band.Height);
            for (int y = 0; y < parsed.Height; y++) for (int x = 0; x < parsed.Width; x++)
            {
                Assert.Equal(expected.GetPixel(x, y), full.Bitmap.GetPixel(x, y));
                Assert.Equal(expected.GetPixel(x, y), bounded.Bitmap.GetPixel(x, y));
                if (y >= 1 && y < parsed.Height - 1) Assert.Equal(expected.GetPixel(x, y), band.GetPixel(x, y - 1));
            }
            Assert.Equal(bytes, File.ReadAllBytes(path));
            string? output = Environment.GetEnvironmentVariable("LEVIATHANTEXT_PIXEL_PROOF_OUTPUT");
            if (output is not null)
            {
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, caseName + ".json"), System.Text.Json.JsonSerializer.Serialize(new
                {
                    caseName, sourceSha256 = checksum.Digest, encodedBytes = bytes.Length,
                    width = parsed.Width, height = parsed.Height,
                    fullRgbaSha256 = PixelHash(full.Bitmap), boundedRgbaSha256 = PixelHash(bounded.Bitmap), bandRgbaSha256 = PixelHash(band),
                    fullColor = full.Bitmap.ColorType.ToString(), fullAlpha = full.Bitmap.AlphaType.ToString(),
                    bounded.OriginalWidth, bounded.OriginalHeight, bounded.ScaleX, bounded.ScaleY,
                }));
            }
        }
        finally { File.Delete(path); }
    }

    private static string PixelHash(SKBitmap bitmap)
    {
        var raw = new byte[bitmap.Width * bitmap.Height * 4]; int p = 0;
        for (int y = 0; y < bitmap.Height; y++) for (int x = 0; x < bitmap.Width; x++)
        { var c = bitmap.GetPixel(x, y); raw[p++] = c.Red; raw[p++] = c.Green; raw[p++] = c.Blue; raw[p++] = c.Alpha; }
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(raw)).ToLowerInvariant();
    }
    private static string Temporary(byte[] bytes)
    {
        var path = Path.Combine(Path.GetTempPath(), $"lt-fallback-pixels-{Guid.NewGuid():N}.bin");
        File.WriteAllBytes(path, bytes); return path;
    }
    private static Rgba32 Pixel(int index) => new((byte)(index * 17 + 3), (byte)(index * 43 + 7), (byte)(index * 89 + 11), (byte)index);
    private static byte[] Tga(bool rle, int origin)
    {
        using var stream = new MemoryStream(); var header = new byte[18];
        header[2] = rle ? (byte)10 : (byte)2; header[12] = 16; header[14] = 16; header[16] = 32; header[17] = (byte)(origin | 8); stream.Write(header);
        for (int i = 0; i < 256; i++)
        {
            if (rle && i % 128 == 0) stream.WriteByte(127); // Two legal raw RLE packets.
            var p = Pixel(i); stream.Write([p.B, p.G, p.R, p.A]);
        }
        return stream.ToArray();
    }
    private static byte[] Qoi()
    {
        using var stream = new MemoryStream(); stream.Write("qoif"u8);
        stream.Write([0, 0, 0, 16, 0, 0, 0, 16, 4, 0]);
        for (int i = 0; i < 256; i++) { var p = Pixel(i); stream.Write([255, p.R, p.G, p.B, p.A]); }
        stream.Write([0, 0, 0, 0, 0, 0, 0, 1]); return stream.ToArray();
    }
    private static byte[] Pnm(bool rgb, bool sixteen)
    {
        using var stream = new MemoryStream(); stream.Write(Encoding.ASCII.GetBytes($"P{(rgb ? 6 : 5)}\n# generated parser-compatibility control\n16 16\n{(sixteen ? 65535 : 255)}\n"));
        for (int i = 0; i < 256 * (rgb ? 3 : 1); i++)
        {
            if (sixteen) { int value = (i * 997 + 7) & 65535; stream.WriteByte((byte)(value >> 8)); stream.WriteByte((byte)value); }
            else stream.WriteByte(i == 0 ? (byte)9 : (byte)(i * 19 + 17));
        }
        return stream.ToArray();
    }
    private static byte[] Tiff(bool multi, bool metadata = false, bool opaque = false)
    {
        if (metadata) return MetadataTiff();
        using var image = new Image<Rgba32>(16, 16);
        image.ProcessPixelRows(a => { for (int y = 0; y < 16; y++) { var row = a.GetRowSpan(y); for (int x = 0; x < 16; x++) { var p = Pixel(y * 16 + x); row[x] = opaque ? new Rgba32(p.R, p.G, p.B, 255) : p; } } });
        if (multi) { using var later = new Image<Rgba32>(16, 16, new Rgba32(255, 0, 255, 255)); image.Frames.AddFrame(later.Frames.RootFrame); }
        using var stream = new MemoryStream(); image.Save(stream, new TiffEncoder { BitsPerPixel = TiffBitsPerPixel.Bit32, Compression = TiffCompression.Deflate, PhotometricInterpretation = TiffPhotometricInterpretation.Rgb }); return stream.ToArray();
    }

    private static byte[] MetadataTiff()
    {
        byte[] icc = Convert.FromBase64String(
            "AAACTGxjbXMEQAAAbW50clJHQiBYWVogB+oACwAYAA4AHgAhYWNzcEFQUEwAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAPbWAAEAAAAA0y1sY21zAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAALZGVzYwAAAQgAAAA2Y3BydAAAAUAAAABMd3RwdAAAAYwAAAAUY2hhZAAAAaAAAAAsclhZWgAAAcwAAAAUYlhZWgAAAeAAAAAUZ1hZWgAAAfQAAAAUclRSQwAAAggAAAAgZ1RSQwAAAggAAAAgYlRSQwAAAggAAAAgY2hybQAAAigAAAAkbWx1YwAAAAAAAAABAAAADGVuVVMAAAAaAAAAHABzAFIARwBCACAAYgB1AGkAbAB0AC0AaQBuAABtbHVjAAAAAAAAAAEAAAAMZW5VUwAAADAAAAAcAE4AbwAgAGMAbwBwAHkAcgBpAGcAaAB0ACwAIAB1AHMAZQAgAGYAcgBlAGUAbAB5WFlaIAAAAAAAAPbWAAEAAAAA0y1zZjMyAAAAAAABDEIAAAXe///zJQAAB5MAAP2Q///7of///aIAAAPcAADAblhZWiAAAAAAAABvoAAAOPUAAAOQWFlaIAAAAAAAACSfAAAPhAAAtsNYWVogAAAAAAAAYpcAALeHAAAY2XBhcmEAAAAAAAMAAAACZmYAAPKnAAANWQAAE9AAAApbY2hybQAAAAAAAwAAAACj1wAAVHsAAEzNAACZmgAAJmYAAA9c");
        byte[] software = Encoding.ASCII.GetBytes("generated-metadata-control\0");
        byte[] bits = [8, 0, 8, 0, 8, 0, 8, 0];
        byte[] xmp = Encoding.UTF8.GetBytes(
            "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"><rdf:Description xmlns:dc=\"http://purl.org/dc/elements/1.1/\" dc:title=\"generated\"/></rdf:RDF></x:xmpmeta>");
        const int ifd = 8, entries = 14;
        int exifIfd = ifd + 2 + entries * 12 + 4;
        int softwareOffset = exifIfd + 2 + 12 + 4;
        int bitsOffset = softwareOffset + software.Length + (software.Length & 1);
        int iccOffset = bitsOffset + bits.Length;
        int xmpOffset = iccOffset + icc.Length + (icc.Length & 1);
        int pixelOffset = xmpOffset + xmp.Length + (xmp.Length & 1);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        writer.Write("II"u8); writer.Write((ushort)42); writer.Write(ifd);
        writer.Write((ushort)entries);
        Entry(writer, 256, 4, 1, 16); Entry(writer, 257, 4, 1, 16);
        Entry(writer, 258, 3, 4, (uint)bitsOffset); Entry(writer, 259, 3, 1, 1);
        Entry(writer, 262, 3, 1, 2); Entry(writer, 273, 4, 1, (uint)pixelOffset);
        Entry(writer, 277, 3, 1, 4); Entry(writer, 278, 4, 1, 16);
        Entry(writer, 279, 4, 1, 16 * 16 * 4); Entry(writer, 284, 3, 1, 1);
        Entry(writer, 338, 3, 1, 1); Entry(writer, 34665, 4, 1, (uint)exifIfd);
        Entry(writer, 34675, 1, (uint)icc.Length, (uint)iccOffset); Entry(writer, 700, 1, (uint)xmp.Length, (uint)xmpOffset);
        writer.Write((int)0);
        writer.Write((ushort)1); Entry(writer, 305, 2, (uint)software.Length, (uint)softwareOffset); writer.Write((int)0);
        writer.Write(software); if ((software.Length & 1) != 0) writer.Write((byte)0);
        writer.Write(bits);
        writer.Write(icc); if ((icc.Length & 1) != 0) writer.Write((byte)0);
        writer.Write(xmp); if ((xmp.Length & 1) != 0) writer.Write((byte)0);
        for (int i = 0; i < 256; i++) { var p = Pixel(i); writer.Write(p.R); writer.Write(p.G); writer.Write(p.B); writer.Write((byte)255); }
        return stream.ToArray();
    }

    static void Entry(BinaryWriter writer, ushort tag, ushort type, uint count, uint value)
    {
        writer.Write(tag); writer.Write(type); writer.Write(count); writer.Write(value);
    }
}
