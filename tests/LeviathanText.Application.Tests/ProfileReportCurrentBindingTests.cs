using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class ProfileReportCurrentBindingTests
{
    [Theory]
    [InlineData("valid")]
    [InlineData("wrong-scope")]
    [InlineData("wrong-layer")]
    [InlineData("missing")]
    [InlineData("ambiguous")]
    [InlineData("none")]
    [InlineData("unrelated-duplicate")]
    public void Profile_issues_and_dashboard_count_only_exact_current_l1(string scenario)
    {
        var project = SampleProjectBuilder.Build();
        var surface = project.Objects[0].Surfaces[0];
        var line = surface.Lines[0];
        var seed = surface.Revisions.First(revision => revision.Id == line.DiplomaticRevisionId);
        var other = seed with
        {
            Id = new(EntityKind.TranscriptionRevision, "sibling-profile"),
            ScopeId = new(EntityKind.Line, "sibling-profile"),
            Text = "βy",
        };
        var sibling = line with { Id = other.ScopeId, DiplomaticRevisionId = other.Id };
        var current = seed with
        {
            ScopeId = scenario == "wrong-scope" ? sibling.Id : line.Id,
            Layer = scenario == "wrong-layer" ? TextLayer.L2Editorial : TextLayer.L1Diplomatic,
            Text = "αx",
        };
        var historical = seed with
        {
            Id = new(EntityKind.TranscriptionRevision, "historical-profile"),
            Text = "DECOY",
            CreatedAt = seed.CreatedAt.AddMinutes(1),
        };
        TextRevision[] revisions = scenario switch
        {
            "missing" or "none" => [historical, other],
            "ambiguous" => [current, current with { Text = "z" }, historical, other],
            "unrelated-duplicate" => [current, historical, historical with { Text = "z" }, other],
            _ => [current, historical, other],
        };
        var native = NativeJson.Save(project with
        {
            Objects = [project.Objects[0] with
            {
                Surfaces = [surface with
                {
                    Lines = [line with { DiplomaticRevisionId = scenario == "none" ? null : current.Id }, sibling],
                    Revisions = revisions,
                }],
            }],
        });
        var loaded = NativeJson.Load(native);
        var report = ProfileReport.Build(loaded);
        var actualSurface = Assert.Single(report.Surfaces);
        var count = scenario is "valid" or "unrelated-duplicate" ? 2 : 1;
        var siblingIssue = new ProfileReport.Issue(sibling.Id.ToString(), 1, "LatinLetter", "y");
        ProfileReport.Issue[] expectedIssues = count == 2
            ? [new(line.Id.ToString(), 1, "LatinLetter", "x"), siblingIssue]
            : [siblingIssue];

        Assert.Equal(count, actualSurface.Lines);
        Assert.Equal(expectedIssues, actualSurface.Issues);
        Assert.Equal(count, report.FlaggedTotal);
        var stats = ProjectStats.Build(loaded);
        Assert.Equal(2, stats.Lines);
        Assert.Equal(count, stats.TranscribedLines);
        Assert.Equal(count, stats.FlaggedLines);
        Assert.Equal(scenario == "wrong-layer" ? 1 : 0, stats.L2Revisions);
        Assert.Equal(native, NativeJson.Save(loaded));
    }
}
