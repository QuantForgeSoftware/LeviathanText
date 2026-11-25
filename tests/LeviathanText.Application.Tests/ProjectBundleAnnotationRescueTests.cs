using System.IO.Compression;
using System.Text;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using SkiaSharp;

namespace LeviathanText.Application.Tests;

public sealed class ProjectBundleAnnotationRescueTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lt-annotation-rescue-").FullName;

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void Malformed_annotations_preserve_native_bundle_and_omit_derived_exports(
        bool nullEntry, bool duplicateSurface, bool includeImages)
    {
        var imagePath = Path.Combine(_root, "generated.png");
        using var bitmap = new SKBitmap(16, 16);
        bitmap.Erase(SKColors.White);
        using var image = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var imageBytes = image.ToArray();
        File.WriteAllBytes(imagePath, imageBytes);

        var surfaceId = new EntityId(EntityKind.Surface, "generated");
        var captureId = new EntityId(EntityKind.Capture, "generated");
        var surface = new NativeSurface
        {
            Id = surfaceId,
            Kind = "page",
            Regions = [],
            Lines = [],
            Annotations = nullEntry ? [null!] : null!,
            Captures = [new NativeCapture
            {
                Id = captureId,
                Frame = new CoordinateFrame
                {
                    ImageRef = captureId,
                    ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "pending" },
                },
                ImageLocation = imagePath,
                WidthPx = 16,
                HeightPx = 16,
            }],
        };
        var project = new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"),
            Name = "Generated annotation rescue",
            Version = 7,
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = duplicateSurface ? [surface, surface with { Annotations = [], Captures = [] }] : [surface],
            }],
        };
        var expectedNative = Encoding.UTF8.GetBytes(NativeJson.Save(project));
        var loaded = NativeJson.Load(Encoding.UTF8.GetString(expectedNative));
        var target = Path.Combine(_root, "bundle.zip");
        byte[] previous = [1, 3, 5, 7];
        File.WriteAllBytes(target, previous);

        var error = Record.Exception(() => ProjectBundle.Export(loaded, target, includeImages));
        Assert.Equal(imageBytes, File.ReadAllBytes(imagePath));
        Assert.Equal(expectedNative, Encoding.UTF8.GetBytes(NativeJson.Save(loaded)));
        Assert.Empty(Directory.EnumerateFiles(_root, ".lt-bundle-*.tmp"));
        if (error is not null) Assert.Equal(previous, File.ReadAllBytes(target));
        Assert.Null(error);

        using var archive = ZipFile.OpenRead(target);
        Assert.Equal(new[] { "exports-omitted.json", "integrity.json", "manifest.json", "project.json" },
            archive.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal));
        Assert.Equal(expectedNative, Read(archive, "project.json"));
        using var integrity = JsonDocument.Parse(Read(archive, "integrity.json"));
        Assert.Single(integrity.RootElement.EnumerateArray(),
            issue => issue.GetProperty("code").GetString() == "invalid-annotation-container");
        using var manifest = JsonDocument.Parse(Read(archive, "manifest.json"));
        Assert.Equal("native-rescue", manifest.RootElement.GetProperty("exportMode").GetString());
        Assert.Equal(includeImages, manifest.RootElement.GetProperty("imageFilesRequested").GetBoolean());
        Assert.Equal(0, manifest.RootElement.GetProperty("imageFilesIncluded").GetInt32());
        var reasons = manifest.RootElement.GetProperty("exportReasons").EnumerateArray().ToArray();
        Assert.Equal(duplicateSurface ? 2 : 1, reasons.Length);
        var reason = Assert.Single(reasons, r => r.GetProperty("kind").GetString() == "invalid-annotation-container");
        Assert.Equal(surfaceId.ToString(), reason.GetProperty("id").GetString());
        Assert.Equal(1, reason.GetProperty("count").GetInt32());
        var annotations = manifest.RootElement.GetProperty("surfaces")[0].GetProperty("annotations");
        if (nullEntry) Assert.Equal(1, annotations.GetInt32());
        else Assert.Equal(JsonValueKind.Null, annotations.ValueKind);
    }

    private static byte[] Read(ZipArchive archive, string name)
    {
        using var entry = archive.GetEntry(name)!.Open();
        using var buffer = new MemoryStream();
        entry.CopyTo(buffer);
        return buffer.ToArray();
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
