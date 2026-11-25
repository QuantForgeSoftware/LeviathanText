using System.IO.Compression;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class NativeTraversalRescueTests
{
    [Theory]
    [InlineData("objects", false)]
    [InlineData("objects", true)]
    [InlineData("surfaces", false)]
    [InlineData("surfaces", true)]
    [InlineData("captures", false)]
    [InlineData("captures", true)]
    [InlineData("regions", false)]
    [InlineData("regions", true)]
    [InlineData("lines", false)]
    [InlineData("lines", true)]
    public void Malformed_traversal_remains_auditable_and_exports_canonical_native(string field, bool entry)
    {
        var project = Fixture();
        var json = JsonNode.Parse(NativeJson.Save(project))!;
        var root = json["project"]!;
        JsonNode target = field == "objects" ? root
            : field == "surfaces" ? root["objects"]![0]!
            : root["objects"]![0]!["surfaces"]![0]!;
        target[field] = entry ? new JsonArray((JsonNode?)null) : null;
        project = NativeJson.Load(json.ToJsonString());
        var canonical = NativeJson.Save(project);
        var directory = Directory.CreateTempSubdirectory("lt-native-traversal-");
        try
        {
            var targetZip = Path.Combine(directory.FullName, "rescue.zip");
            File.WriteAllText(targetZip, "generated previous destination");
            var issues = ProjectIntegrity.Audit(project);
            Assert.Contains(issues, issue => issue.Code == $"invalid-{field switch { "objects" => "object", "surfaces" => "surface", "captures" => "capture", "regions" => "region", _ => "line" }}-container");
            if (field == "captures") Assert.DoesNotContain(issues, issue => issue.Code == "dangling-frame");
            if (field == "regions") Assert.DoesNotContain(issues, issue => issue.Code == "dangling-region");
            if (field == "lines") Assert.DoesNotContain(issues, issue => issue.Code == "dangling-revision-scope");
            ProjectBundle.Export(project, targetZip, includeImages: true);
            using var archive = ZipFile.OpenRead(targetZip);
            Assert.Equal(4, archive.Entries.Count);
            using (var manifestReader = new StreamReader(archive.GetEntry("manifest.json")!.Open()))
            {
                var manifest = JsonNode.Parse(manifestReader.ReadToEnd())!;
                Assert.False(manifest["traversalComplete"]!.GetValue<bool>());
                Assert.Equal(field == "captures", manifest["fieldContainersComplete"]!.GetValue<bool>());
                if (field is "captures" or "regions" or "lines")
                    Assert.Null(manifest["surfaces"]![0]![field]);
            }
            using var reader = new StreamReader(archive.GetEntry("project.json")!.Open());
            Assert.Equal(canonical, reader.ReadToEnd());
            Assert.Equal(canonical, NativeJson.Save(project));
            Assert.Empty(Directory.GetFiles(directory.FullName, ".lt-bundle-*"));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Valid_siblings_still_report_duplicates_and_protect_known_source_alias()
    {
        var directory = Directory.CreateTempSubdirectory("lt-traversal-alias-");
        try
        {
            var path = Path.Combine(directory.FullName, "known-source.png");
            var bytes = new byte[] { 1, 2, 3, 4 };
            File.WriteAllBytes(path, bytes);
            var project = Fixture();
            var obj = project.Objects[0];
            var surface = obj.Surfaces[0];
            var id = new EntityId(EntityKind.Capture, "generated-source");
            var capture = new NativeCapture
            {
                Id = id, ImageLocation = path,
                Frame = new CoordinateFrame { ImageRef = id, ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "generated" } },
            };
            surface = surface with { Captures = [capture, null!, capture] };
            project = project with { Objects = [null!, obj with { Surfaces = [null!, surface] }] };
            var canonical = NativeJson.Save(project);
            var issues = ProjectIntegrity.Audit(project);
            Assert.Contains(issues, issue => issue.Code == "invalid-object-container");
            Assert.Contains(issues, issue => issue.Code == "invalid-surface-container");
            Assert.Contains(issues, issue => issue.Code == "invalid-capture-container");
            Assert.Contains(issues, issue => issue.Code == "duplicate-id");
            Assert.Throws<IOException>(() => ProjectBundle.Export(project, path, includeImages: true));
            Assert.Equal(bytes, File.ReadAllBytes(path));
            Assert.Equal(canonical, NativeJson.Save(project));
            Assert.Empty(Directory.GetFiles(directory.FullName, ".lt-bundle-*"));
        }
        finally { directory.Delete(recursive: true); }
    }

    private static NativeProject Fixture()
    {
        var line = new EntityId(EntityKind.Line, "generated");
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated traversal", Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"), Surfaces = [new NativeSurface
                {
                    Id = new(EntityKind.Surface, "generated"), Kind = "generated", Captures = [], Regions = [],
                    Lines = [new NativeLine { Id = line, RegionId = new(EntityKind.Region, "unknown"), FrameRef = new(EntityKind.Capture, "unknown") }],
                    Revisions = [new TextRevision
                    {
                        Id = new(EntityKind.TranscriptionRevision, "generated"), ScopeId = line,
                        Layer = TextLayer.L1Diplomatic, Text = "generated", Author = new AgentRef { Id = "generated", IsModel = false },
                        CreatedAt = DateTimeOffset.UnixEpoch,
                    }],
                }],
            }],
        };
    }
}
