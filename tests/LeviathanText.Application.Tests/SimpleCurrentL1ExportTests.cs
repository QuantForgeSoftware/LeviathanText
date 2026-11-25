using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class SimpleCurrentL1ExportTests
{
    [Theory]
    [InlineData("earlier-current")]
    [InlineData("wrong-layer")]
    [InlineData("wrong-scope")]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("foreign-only")]
    [InlineData("duplicate-across-surface")]
    [InlineData("no-pointer")]
    public void Plain_and_csv_publish_only_an_exact_current_l1(string scenario)
    {
        var seed = SampleProjectBuilder.Build();
        var owner = seed.Objects[0];
        var original = owner.Surfaces[0];
        var lineId = new EntityId(EntityKind.Line, "generated-primary");
        var siblingId = new EntityId(EntityKind.Line, "generated-sibling");
        var revision = new TextRevision
        {
            Id = new(EntityKind.TranscriptionRevision, "exact-current"), ScopeId = lineId,
            Layer = TextLayer.L1Diplomatic, Text = "EXACT",
            Author = new AgentRef { Id = "generated", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch,
        };
        var historical = revision with
        {
            Id = new(EntityKind.TranscriptionRevision, "later-history"), Text = "HISTORY",
            CreatedAt = DateTimeOffset.UnixEpoch.AddDays(1),
        };
        var sibling = revision with
        {
            Id = new(EntityKind.TranscriptionRevision, "other-valid"), ScopeId = siblingId, Text = "SIBLING",
        };
        var candidate = scenario switch
        {
            "wrong-layer" => revision with { Layer = TextLayer.L2Editorial, Text = "FOREIGN" },
            "wrong-scope" => revision with { ScopeId = siblingId, Text = "FOREIGN" },
            _ => revision,
        };
        EntityId? pointer = scenario switch
        {
            "missing" => new EntityId(EntityKind.TranscriptionRevision, "unresolved"),
            "no-pointer" => null,
            _ => candidate.Id,
        };
        var revisions = scenario switch
        {
            "duplicate" => new[] { candidate, historical, sibling, candidate with { Text = "FOREIGN" } },
            "foreign-only" => new[] { historical, sibling },
            _ => new[] { candidate, historical, sibling },
        };
        var main = original.Lines[0] with { Id = lineId, DiplomaticRevisionId = pointer };
        var other = main with { Id = siblingId, DiplomaticRevisionId = sibling.Id };
        var surface = original with { Lines = [main, other], Revisions = revisions, Annotations = [] };
        var foreign = original with
        {
            Id = new(EntityKind.Surface, "other-surface"), Lines = [],
            Revisions = [candidate with { Text = "FOREIGN" }], Annotations = [],
        };
        var project = seed with
        {
            Objects = [owner with { Surfaces = scenario is "foreign-only" or "duplicate-across-surface"
                ? [surface, foreign] : [surface] }],
        };
        var originalNative = NativeJson.Save(project);

        var (plain, report) = DiplomaticExport.Export(surface, surface.Revisions);
        var csv = LineCsv.Export(project);
        var valid = scenario is "earlier-current" or "duplicate-across-surface";
        var invalid = !valid && pointer is not null;
        var expectedText = valid ? "EXACT" : "";
        var expectedPlain = valid ? expectedText
            : $"[{lineId}: {(invalid ? "invalid-current-l1-binding" : "not-yet-transcribed")}]";
        var primaryCsv = csv.Split('\n').Single(row => row.StartsWith(lineId + ",", StringComparison.Ordinal)).TrimEnd('\r').Split(',');
        Assert.Equal((expectedPlain + "\nSIBLING", invalid ? 1 : 0, valid ? candidate.Id.ToString() : "", expectedText),
            (plain, report.Entries.Where(e => e.Category == "invalid-current-l1-binding").Sum(e => e.Count), primaryCsv[4], primaryCsv[7]));
        Assert.Contains(",SIBLING", csv, StringComparison.Ordinal);
        Assert.DoesNotContain("HISTORY", plain + csv, StringComparison.Ordinal);
        Assert.DoesNotContain("FOREIGN", plain + csv, StringComparison.Ordinal);
        Assert.Equal(originalNative, NativeJson.Save(project));
    }
}
