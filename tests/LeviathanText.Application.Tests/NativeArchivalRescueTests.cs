using System.IO.Compression;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class NativeArchivalRescueTests
{
    [Theory]
    [InlineData("fragments-null", "invalid-fragment-container")]
    [InlineData("fragments-entry", "invalid-fragment-container")]
    [InlineData("attachments-null", "invalid-attachment-container")]
    [InlineData("attachments-entry", "invalid-attachment-container")]
    [InlineData("surface-ids", "invalid-fragment-surface-container")]
    [InlineData("metadata", "invalid-fragment-fields")]
    [InlineData("external-refs", "invalid-fragment-fields")]
    public void Malformed_archival_inventory_is_reported_and_rescued(string shape, string code)
    {
        var project = Fixture();
        var node = JsonNode.Parse(NativeJson.Save(project))!;
        var obj = node["project"]!["objects"]![0]!;
        switch (shape)
        {
            case "fragments-null": obj["fragments"] = null; break;
            case "fragments-entry": obj["fragments"] = new JsonArray((JsonNode?)null); break;
            case "attachments-null": obj["attachments"] = null; break;
            case "attachments-entry": obj["attachments"] = new JsonArray((JsonNode?)null); break;
            case "surface-ids": obj["fragments"]![0]!["surfaceIds"] = null; break;
            case "metadata": obj["fragments"]![0]!["metadata"] = null; break;
            case "external-refs": obj["fragments"]![0]!["externalRefs"] = null; break;
        }
        project = NativeJson.Load(node.ToJsonString());
        var canonical = NativeJson.Save(project);
        var directory = Directory.CreateTempSubdirectory("lt-native-archival-");
        try
        {
            var issues = ProjectIntegrity.Audit(project);
            Assert.Contains(issues, issue => issue.Code == code);
            Assert.DoesNotContain(issues, issue => issue.Code is "empty-fragment" or "dangling-fragment-surface");
            var path = Path.Combine(directory.FullName, "rescue.zip");
            File.WriteAllText(path, "generated previous destination");
            ProjectBundle.Export(project, path, includeImages: true);
            using var archive = ZipFile.OpenRead(path);
            Assert.Equal(4, archive.Entries.Count);
            string Read(string name)
            {
                using var reader = new StreamReader(archive.GetEntry(name)!.Open());
                return reader.ReadToEnd();
            }
            Assert.Equal(canonical, Read("project.json"));
            var manifest = JsonNode.Parse(Read("manifest.json"))!;
            Assert.False(manifest["archivalInventoryComplete"]!.GetValue<bool>());
            var inventory = manifest["objectInventories"]![0]!;
            if (shape.StartsWith("fragments-", StringComparison.Ordinal)) Assert.Null(inventory["fragments"]);
            if (shape.StartsWith("attachments-", StringComparison.Ordinal)) Assert.Null(inventory["attachments"]);
            if (shape == "surface-ids") Assert.Null(inventory["fragmentSurfaceReferences"]![0]!["count"]);
            Assert.Equal(canonical, NativeJson.Save(project));
            Assert.Empty(Directory.GetFiles(directory.FullName, ".lt-bundle-*"));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Valid_fragment_siblings_keep_identity_and_reference_findings()
    {
        var project = Fixture();
        var obj = project.Objects[0];
        var fragment = obj.Fragments[0];
        project = project with { Objects = [obj with
        {
            Fragments = [null!, fragment, fragment with { SurfaceIds = [new EntityId(EntityKind.Surface, "missing")] }],
            Attachments = [null!],
        }] };
        var issues = ProjectIntegrity.Audit(project);
        Assert.Contains(issues, issue => issue.Code == "invalid-fragment-container");
        Assert.Contains(issues, issue => issue.Code == "invalid-attachment-container");
        Assert.Contains(issues, issue => issue.Code == "duplicate-id");
        Assert.Contains(issues, issue => issue.Code == "dangling-fragment-surface");
    }

    private static NativeProject Fixture()
    {
        var surface = new EntityId(EntityKind.Surface, "generated");
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated archival fixture",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Fragments = [new NativeFragment { Id = new(EntityKind.Fragment, "generated"), SurfaceIds = [surface] }],
                Attachments = [],
                Surfaces = [new NativeSurface { Id = surface, Kind = "generated", Captures = [], Regions = [], Lines = [] }],
            }],
        };
    }
}
