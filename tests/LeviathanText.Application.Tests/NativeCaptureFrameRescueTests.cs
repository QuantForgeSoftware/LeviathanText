using System.IO.Compression;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using SkiaSharp;

namespace LeviathanText.Application.Tests;

public sealed class NativeCaptureFrameRescueTests
{
    [Theory]
    [InlineData("frame", 0, false)]
    [InlineData("frame", 0, true)]
    [InlineData("frame", 1, false)]
    [InlineData("frame", 1, true)]
    [InlineData("checksum", 0, false)]
    [InlineData("checksum", 0, true)]
    [InlineData("checksum", 1, false)]
    [InlineData("checksum", 1, true)]
    public void Null_capture_value_preserves_native_rescue(string field, int index, bool includeImages)
    {
        var root = Directory.CreateTempSubdirectory("lt-capture-value-rescue-");
        try
        {
            var (project, image, imageBytes) = Fixture(root.FullName);
            var json = JsonNode.Parse(NativeJson.Save(project))!;
            var capture = json["project"]!["objects"]![0]!["surfaces"]![0]!["captures"]![index]!;
            if (field == "frame") capture["frame"] = null;
            else capture["frame"]!["imageChecksum"] = null;
            project = NativeJson.Load(json.ToJsonString());
            var canonical = NativeJson.Save(project);
            var issues = ProjectIntegrity.Audit(project);
            var path = Path.Combine(root.FullName, "rescue.zip");
            File.WriteAllText(path, "generated existing destination");
            var exportError = Record.Exception(() => ProjectBundle.Export(project, path, includeImages));
            Assert.True(exportError is null, $"Bundle export failed with {exportError?.GetType().Name}.");
            var issue = Assert.Single(issues);
            Assert.Equal($"invalid-capture-{field}", issue.Code);
            Assert.Equal($"cap-generated-{index}", issue.Scope);
            using var archive = ZipFile.OpenRead(path);
            Assert.Equal(4, archive.Entries.Count);
            Assert.Equal(canonical, Read(archive, "project.json"));
            var manifest = JsonNode.Parse(Read(archive, "manifest.json"))!;
            Assert.Equal("native-rescue", manifest["exportMode"]!.GetValue<string>());
            Assert.Equal(2, manifest["surfaces"]![0]!["captures"]!.GetValue<int>());
            Assert.Equal(0, manifest["imageFilesIncluded"]!.GetValue<int>());
            Assert.Equal(imageBytes, File.ReadAllBytes(image));
            Assert.Empty(Directory.GetFiles(root.FullName, ".lt-bundle-*"));
        }
        finally { root.Delete(recursive: true); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Unknown_checksum_and_null_location_keep_full_export(bool includeImages)
    {
        var root = Directory.CreateTempSubdirectory("lt-capture-value-legacy-");
        try
        {
            var (project, image, imageBytes) = Fixture(root.FullName, nullLocation: true);
            Assert.Empty(ProjectIntegrity.Audit(project));
            var path = Path.Combine(root.FullName, "full.zip");
            ProjectBundle.Export(project, path, includeImages);
            using var archive = ZipFile.OpenRead(path);
            Assert.Null(archive.GetEntry("exports-omitted.json"));
            Assert.NotNull(archive.GetEntry("training-export.json"));
            Assert.Equal(NativeJson.Save(project), Read(archive, "project.json"));
            Assert.Equal(imageBytes, File.ReadAllBytes(image));
        }
        finally { root.Delete(recursive: true); }
    }

    private static string Read(ZipArchive archive, string name)
    {
        using var reader = new StreamReader(archive.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }

    private static (NativeProject Project, string Image, byte[] Bytes) Fixture(string root, bool nullLocation = false)
    {
        var path = Path.Combine(root, "known.png");
        using var bitmap = new SKBitmap(16, 16);
        bitmap.Erase(SKColors.White);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var bytes = encoded.ToArray();
        File.WriteAllBytes(path, bytes);
        var captures = Enumerable.Range(0, 2).Select(index =>
        {
            var id = new EntityId(EntityKind.Capture, $"generated-{index}");
            return new NativeCapture
            {
                Id = id, ImageLocation = index == 0 && nullLocation ? null! : path,
                WidthPx = 16, HeightPx = 16,
                Frame = new CoordinateFrame
                {
                    ImageRef = id, ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "generated" },
                },
            };
        }).ToArray();
        var project = new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated capture values",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = [new NativeSurface { Id = new(EntityKind.Surface, "generated"), Kind = "generated",
                    Captures = captures, Regions = [], Lines = [] }],
            }],
        };
        return (project, path, bytes);
    }
}
