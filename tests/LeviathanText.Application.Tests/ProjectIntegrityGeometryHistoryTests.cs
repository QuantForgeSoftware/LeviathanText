using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class ProjectIntegrityGeometryHistoryTests
{
    private static readonly EntityId SurfaceId = new(EntityKind.Surface, "selected");
    private static readonly EntityId RemovedLineId = new(EntityKind.Line, "historically-removed");
    private const string EditId = "generated-edit";
    private const string EmptyGeometry = """{"polygon":[],"baseline":[]}""";

    private static GeometryEdit Edit() => new()
    {
        Id = EditId,
        Kind = GeometryEditKind.LineGeometry,
        At = DateTimeOffset.UnixEpoch,
        Author = "fixture",
        LineId = RemovedLineId,
        Before = EmptyGeometry,
        After = EmptyGeometry,
    };

    private static NativeProject Project(IReadOnlyList<GeometryEdit> history, IReadOnlyList<GeometryEdit>? sibling = null)
    {
        var selected = new NativeSurface
        {
            Id = SurfaceId,
            Kind = "page",
            Captures = [],
            Regions = [],
            Lines = [],
            GeometryEdits = history,
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"),
            Name = "Generated geometry history audit",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = sibling is null ? [selected] :
                    [selected, selected with { Id = new(EntityKind.Surface, "sibling"), GeometryEdits = sibling }],
            }],
        };
    }

    private static IReadOnlyList<ProjectIntegrity.Issue> Audit(string json)
    {
        var project = NativeJson.Load(json);
        var before = NativeJson.Save(project);
        var issues = ProjectIntegrity.Audit(project);
        Assert.Equal(before, NativeJson.Save(project));
        return issues;
    }

    [Theory]
    [InlineData("{", true)]
    [InlineData("null", true)]
    [InlineData("{\"baseline\":[]}", true)]
    [InlineData("{\"polygon\":[],\"baseline\":null}", false)]
    [InlineData("{\"polygon\":[{\"x\":1e999,\"y\":2}],\"baseline\":[]}", false)]
    [InlineData("{\"polygon\":[null],\"baseline\":[]}", false)]
    public void Reports_each_malformed_present_snapshot_without_changing_native_bytes(string snapshot, bool before)
    {
        var edit = before ? Edit() with { Before = snapshot } : Edit() with { After = snapshot };
        var json = NativeJson.Save(Project([edit]));
        Assert.Equal(json, NativeJson.Save(NativeJson.Load(json)));
        var issue = Assert.Single(Audit(json));
        Assert.Equal("invalid-geometry-snapshot", issue.Code);
        Assert.Equal(SurfaceId.ToString(), issue.Scope);
        Assert.Contains(EditId, issue.Message);
        Assert.Contains(before ? "before" : "after", issue.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reports_null_history_without_hiding_other_findings(bool nullEntry)
    {
        var project = Project(nullEntry ? [null!, Edit() with { After = "{" }] : null!);
        var json = NativeJson.Save(project);
        Assert.Equal(json, NativeJson.Save(NativeJson.Load(json)));
        var issues = Audit(json);
        var invalid = Assert.Single(issues, issue => issue.Code == "invalid-geometry-history-container");
        Assert.Equal(SurfaceId.ToString(), invalid.Scope);
        Assert.Equal(nullEntry ? 2 : 1, issues.Count);
        if (nullEntry)
            Assert.Single(issues, issue => issue.Code == "invalid-geometry-snapshot");
    }

    [Fact]
    public void Duplicate_edit_id_is_scoped_to_the_surface()
    {
        var json = NativeJson.Save(Project([Edit(), Edit()], [Edit()]));
        Assert.Equal(json, NativeJson.Save(NativeJson.Load(json)));
        var issue = Assert.Single(Audit(json));
        Assert.Equal("duplicate-geometry-edit-id", issue.Code);
        Assert.Equal(SurfaceId.ToString(), issue.Scope);
        Assert.Contains(EditId, issue.Message);
    }

    [Fact]
    public void Historical_snapshots_optional_fields_and_cross_surface_ids_are_compatible()
    {
        var history = new GeometryEdit[]
        {
            Edit() with { Before = null, After = " " },
            Edit() with { Id = "sparse", Before = """{"POLYGON":[{"Y":-4}],"BASELINE":[{"X":1000000}]}""" },
            Edit() with { Id = "merge", Kind = GeometryEditKind.LineMerged, Before = EmptyGeometry + "|" + EmptyGeometry },
            Edit() with { Id = "", Before = null },
            Edit() with { Id = "", Before = null },
        };
        var json = NativeJson.Save(Project(history, [Edit()]));
        Assert.Equal(json, NativeJson.Save(NativeJson.Load(json)));
        Assert.Empty(Audit(json));
    }

    [Fact]
    public void Omitted_history_uses_the_native_default()
    {
        var json = JsonNode.Parse(NativeJson.Save(Project([])))!;
        var selected = json["project"]!["objects"]![0]!["surfaces"]![0]!.AsObject();
        Assert.True(selected.Remove("geometryEdits"));
        Assert.Empty(Audit(json.ToJsonString()));
    }
}
