using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class ProjectIntegrityLocalFrameTests
{
    [Theory]
    [InlineData("local-derivative", false)]
    [InlineData("legacy-capture-id", false)]
    [InlineData("foreign-derivative", true)]
    [InlineData("missing-derivative", true)]
    public void Audit_resolves_unique_local_derivative_frames_without_rewriting_native_evidence(
        string scenario, bool dangling)
    {
        var sample = SampleProjectBuilder.Build();
        var obj = sample.Objects[0];
        var original = obj.Surfaces[0];
        var capture = original.Captures[0];
        var derivative = new EntityId(EntityKind.Derivative, "generated");
        var requested = scenario == "legacy-capture-id" ? capture.Id : derivative;
        var local = capture with
        {
            Frame = capture.Frame with
            {
                ImageRef = scenario is "local-derivative" or "legacy-capture-id" ? derivative : capture.Id,
            },
        };
        var region = original.Regions[0] with { FrameRef = requested };
        var line = original.Lines[0] with
        {
            FrameRef = requested,
            RegionId = new EntityId(EntityKind.Region, "unrelated-missing"),
        };
        var surface = original with { Captures = [local], Regions = [region], Lines = [line] };
        var other = original with
        {
            Id = new EntityId(EntityKind.Surface, "generated-other"), Regions = [], Lines = [], Revisions = [], Annotations = [],
            Captures = [capture with { Id = new(EntityKind.Capture, "foreign"), Frame = capture.Frame with { ImageRef = derivative } }],
        };
        var generated = sample with
        {
            Objects = [obj with { Surfaces = scenario == "foreign-derivative" ? [surface, other] : [surface] }],
        };
        var native = NativeJson.Save(generated);
        var parsed = NativeJson.Load(native);

        var findings = ProjectIntegrity.Audit(parsed);

        Assert.Equal(dangling ? new[] { region.Id.ToString(), line.Id.ToString() } : [],
            findings.Where(issue => issue.Code == "dangling-frame").Select(issue => issue.Scope));
        Assert.Contains(findings, issue => issue.Code == "dangling-region" && issue.Scope == line.Id.ToString());
        Assert.Equal(native, NativeJson.Save(parsed));
    }
}
