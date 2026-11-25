using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class ProjectIntegrityAnnotationContainerTests
{
    private static readonly EntityId SurfaceId = new(EntityKind.Surface, "selected");
    private static readonly EntityId LineId = new(EntityKind.Line, "generated");
    private static readonly EntityId RevisionId = new(EntityKind.TranscriptionRevision, "generated");
    private static readonly EntityId AnnotationId = new(EntityKind.Annotation, "generated");

    private static NativeProject Project(IReadOnlyList<Annotation> annotations, bool hasRevision, bool hasRetraction)
    {
        var surface = new NativeSurface
        {
            Id = SurfaceId,
            Kind = "page",
            Captures = [],
            Regions = [],
            Lines = [new NativeLine { Id = LineId, RegionId = default, FrameRef = default }],
            Revisions = hasRevision ? [new TextRevision
            {
                Id = RevisionId,
                ScopeId = LineId,
                Layer = TextLayer.L1Diplomatic,
                Text = "α",
                Author = new AgentRef { Id = "fixture", IsModel = false },
                CreatedAt = DateTimeOffset.UnixEpoch,
            }] : [],
            Annotations = annotations,
            AnnotationRetractions = hasRetraction ? [new AnnotationRetraction
            {
                Id = "generated-retraction",
                AnnotationId = AnnotationId,
                Reviewer = "fixture",
                At = DateTimeOffset.UnixEpoch,
            }] : [],
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"),
            Name = "Generated annotation audit",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = [surface],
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
    [InlineData(false)]
    [InlineData(true)]
    public void Null_annotation_collection_reports_unavailable_without_assuming_a_dangling_retraction(bool hasRevision)
    {
        var json = NativeJson.Save(Project(null!, hasRevision, hasRetraction: true));
        Assert.Equal(json, NativeJson.Save(NativeJson.Load(json)));
        var issue = Assert.Single(Audit(json));
        Assert.Equal("invalid-annotation-container", issue.Code);
        Assert.Equal(SurfaceId.ToString(), issue.Scope);
    }

    [Theory]
    [InlineData(false, "dangling-annotation-anchor")]
    [InlineData(true, "annotation-out-of-range")]
    public void Null_annotation_entry_does_not_hide_sibling_diagnostics(bool hasRevision, string expected)
    {
        var annotation = new Annotation
        {
            Id = AnnotationId,
            Kind = AnnotationKind.Abbreviation,
            AnchoredRevisionId = RevisionId,
            Range = new ScalarRange(0, 2),
        };
        var json = NativeJson.Save(Project([null!, annotation], hasRevision, hasRetraction: true));
        Assert.Equal(json, NativeJson.Save(NativeJson.Load(json)));
        var issues = Audit(json);
        Assert.Equal(3, issues.Count);
        var invalid = Assert.Single(issues, issue => issue.Code == "invalid-annotation-container");
        Assert.Equal(SurfaceId.ToString(), invalid.Scope);
        Assert.Single(issues, issue => issue.Code == expected);
        Assert.Single(issues, issue => issue.Code == "incomplete-expansion-link");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Empty_or_omitted_annotation_collection_keeps_known_missing_retraction_finding(bool omit)
    {
        var json = NativeJson.Save(Project([], hasRevision: true, hasRetraction: true));
        if (omit)
        {
            var document = JsonNode.Parse(json)!;
            var surface = document["project"]!["objects"]![0]!["surfaces"]![0]!.AsObject();
            Assert.True(surface.Remove("annotations"));
            json = document.ToJsonString();
        }

        Assert.Equal("dangling-retraction", Assert.Single(Audit(json)).Code);
    }
}
