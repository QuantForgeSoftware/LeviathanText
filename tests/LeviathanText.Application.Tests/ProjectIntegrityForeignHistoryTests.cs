using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class ProjectIntegrityForeignHistoryTests
{
    [Theory]
    [InlineData("known")]
    [InlineData("duplicate-surface-id")]
    [InlineData("same-shape-parent")]
    [InlineData("missing")]
    [InlineData("ambiguous")]
    [InlineData("local")]
    [InlineData("null-revisions")]
    [InlineData("null-annotation-entry")]
    [InlineData("null-surface-entry")]
    [InlineData("null-object-entry")]
    public void Audit_explains_proven_foreign_history_in_existing_issue_rows(string scenario)
    {
        var source = NativeJson.Save(Fixture(scenario));
        var project = NativeJson.Load(source);
        Assert.Equal(source, NativeJson.Save(project));
        var issues = ProjectIntegrity.Audit(project);
        var edgeIssues = issues.Where(issue => issue.Code is "dangling-parent" or "dangling-retraction").ToArray();
        if (scenario == "local")
            Assert.Empty(edgeIssues);
        else
        {
            Assert.Equal(new[] { ("dangling-parent", "rev-child"), ("dangling-retraction", "retraction") },
                edgeIssues.Select(issue => (issue.Code, issue.Scope)));
            bool knownParent = scenario is "known" or "duplicate-surface-id" or "null-annotation-entry";
            bool knownRetraction = scenario is "known" or "duplicate-surface-id" or "same-shape-parent" or "null-revisions";
            Assert.Equal(knownParent
                ? "Parent revision is on another surface and has a different scope or layer."
                : "Parent revision is missing.", edgeIssues[0].Message);
            Assert.Equal(knownRetraction
                ? "Retracted annotation is on another surface."
                : "Retracted annotation is missing.", edgeIssues[1].Message);
            if (scenario == "known") Assert.Equal(edgeIssues, issues);
            if (scenario == "duplicate-surface-id")
                Assert.Equal(new[] { "dangling-parent", "dangling-retraction", "duplicate-id" }, issues.Select(issue => issue.Code));
        }
        Assert.Equal(source, NativeJson.Save(project));
    }

    private static NativeProject Fixture(string scenario)
    {
        var localId = new EntityId(EntityKind.Surface, "local");
        var foreignId = scenario == "duplicate-surface-id" ? localId : new EntityId(EntityKind.Surface, "foreign");
        var parent = new TextRevision
        {
            Id = new(EntityKind.TranscriptionRevision, "parent"),
            ScopeId = foreignId,
            Layer = TextLayer.L2Editorial,
            Author = new AgentRef { Id = "generated", IsModel = false },
            CreatedAt = DateTimeOffset.UnixEpoch,
            Text = "parent",
        };
        var child = parent with
        {
            Id = new(EntityKind.TranscriptionRevision, "child"),
            ScopeId = localId,
            Layer = TextLayer.L1Diplomatic,
            ParentRevisionId = parent.Id,
        };
        var annotation = new Annotation
        {
            Id = new(EntityKind.Annotation, "generated"),
            AnchoredRevisionId = parent.Id,
            Kind = AnnotationKind.Unclear,
            Range = new ScalarRange(0, 1),
        };
        var local = new NativeSurface
        {
            Id = localId, Kind = "page", Captures = [], Regions = [], Lines = [],
            Revisions = scenario == "local" ? [child, parent with { ScopeId = localId, Layer = child.Layer }] : [child],
            Annotations = scenario == "local" ? [annotation] : [],
            AnnotationRetractions = [new AnnotationRetraction
            {
                Id = "retraction", AnnotationId = annotation.Id, Reviewer = "generated", At = DateTimeOffset.UnixEpoch,
            }],
        };
        var foreign = new NativeSurface
        {
            Id = foreignId, Kind = "page", Captures = [], Regions = [], Lines = [],
            Revisions = scenario switch
            {
                "missing" => [],
                "ambiguous" => [parent, parent with { Text = "other claim" }],
                "null-revisions" => null!,
                "same-shape-parent" => [parent with { ScopeId = localId, Layer = child.Layer }],
                _ => [parent],
            },
            Annotations = scenario switch
            {
                "missing" => [],
                "ambiguous" => [annotation, annotation],
                "null-annotation-entry" => [annotation, null!],
                _ => [annotation],
            },
        };
        var localObject = new NativeObject { Id = new(EntityKind.PhysicalObject, "local"), Surfaces = [local] };
        var foreignObject = new NativeObject
        {
            Id = new(EntityKind.PhysicalObject, "foreign"),
            Surfaces = scenario == "null-surface-entry" ? [foreign, null!] : [foreign],
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated",
            Objects = scenario == "null-object-entry" ? [localObject, foreignObject, null!] : [localObject, foreignObject],
        };
    }
}
