using System.IO.Compression;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class NativeFieldContainerRescueTests
{
    [Theory]
    [InlineData("regions", "polygon", "invalid-region-geometry-container")]
    [InlineData("regions", "languages", "invalid-region-language-container")]
    [InlineData("regions", "tags", "invalid-region-tag-container")]
    [InlineData("regions", "tag-value", "invalid-region-tag-container")]
    [InlineData("lines", "polygon", "invalid-line-geometry-container")]
    [InlineData("lines", "baseline", "invalid-line-geometry-container")]
    [InlineData("lines", "languages", "invalid-line-language-container")]
    [InlineData("lines", "tags", "invalid-line-tag-container")]
    [InlineData("lines", "tag-value", "invalid-line-tag-container")]
    public void Null_required_field_container_is_reported_and_rescued(string kind, string field, string code)
    {
        var json = JsonNode.Parse(NativeJson.Save(Fixture()))!;
        var entity = json["project"]!["objects"]![0]!["surfaces"]![0]![kind]![0]!;
        if (field == "tag-value") entity["tags"] = new JsonObject { ["source-id"] = null };
        else entity[field] = null;
        var project = NativeJson.Load(json.ToJsonString());
        var canonical = NativeJson.Save(project);
        var issues = ProjectIntegrity.Audit(project);
        Assert.Contains(issues, issue => issue.Code == code);
        var directory = Directory.CreateTempSubdirectory("lt-native-field-rescue-");
        try
        {
            var path = Path.Combine(directory.FullName, "rescue.zip");
            File.WriteAllText(path, "previous generated destination");
            ProjectBundle.Export(project, path, includeImages: true);
            using var archive = ZipFile.OpenRead(path);
            Assert.Equal(4, archive.Entries.Count);
            string Read(string name)
            {
                using var reader = new StreamReader(archive.GetEntry(name)!.Open());
                return reader.ReadToEnd();
            }
            Assert.Equal(canonical, Read("project.json"));
            Assert.False(JsonNode.Parse(Read("manifest.json"))!["fieldContainersComplete"]!.GetValue<bool>());
            Assert.Equal(canonical, NativeJson.Save(project));
            Assert.Empty(Directory.GetFiles(directory.FullName, ".lt-bundle-*"));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Empty_collections_stay_healthy_and_export_full_bundle()
    {
        var project = Fixture();
        Assert.Empty(ProjectIntegrity.Audit(project));
        var directory = Directory.CreateTempSubdirectory("lt-native-empty-fields-");
        try
        {
            var path = Path.Combine(directory.FullName, "full.zip");
            ProjectBundle.Export(project, path);
            using var archive = ZipFile.OpenRead(path);
            Assert.Contains(archive.Entries, entry => entry.FullName == "training-export.json");
            Assert.DoesNotContain(archive.Entries, entry => entry.FullName == "exports-omitted.json");
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Known_source_ids_still_compare_when_another_line_has_missing_tags()
    {
        var project = Fixture();
        var obj = project.Objects[0];
        var surface = obj.Surfaces[0];
        var line = surface.Lines[0];
        var tags = new Dictionary<string, IReadOnlyList<string>> { ["source-id"] = ["generated-original"] };
        project = project with { Objects = [obj with { Surfaces = [surface with { Lines =
            [line with { Tags = null! }, line with { Id = new(EntityKind.Line, "second"), Tags = tags },
                line with { Id = new(EntityKind.Line, "third"), Tags = tags }] }] }] };
        var issues = ProjectIntegrity.Audit(project);
        Assert.Contains(issues, issue => issue.Code == "invalid-line-tag-container");
        Assert.Contains(issues, issue => issue.Code == "duplicate-source-id");
    }

    private static NativeProject Fixture()
    {
        var region = new EntityId(EntityKind.Region, "generated");
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated field fixture",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = [new NativeSurface
                {
                    Id = new(EntityKind.Surface, "generated"), Kind = "generated", Captures = [],
                    Regions = [new NativeRegion { Id = region, FrameRef = default,
                        Tags = new Dictionary<string, IReadOnlyList<string>> { ["source-id"] = [] } }],
                    Lines = [new NativeLine { Id = new(EntityKind.Line, "generated"), RegionId = region, FrameRef = default,
                        Tags = new Dictionary<string, IReadOnlyList<string>> { ["source-id"] = [] } }],
                }],
            }],
        };
    }
}
