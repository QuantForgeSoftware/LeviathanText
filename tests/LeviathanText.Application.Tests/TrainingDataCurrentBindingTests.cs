using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class TrainingDataCurrentBindingTests
{
    [Theory]
    [InlineData("wrong-scope")]
    [InlineData("wrong-layer")]
    [InlineData("missing")]
    [InlineData("ambiguous")]
    [InlineData("none")]
    [InlineData("valid")]
    public void Exports_only_a_uniquely_resolved_current_l1_for_each_line(string scenario)
    {
        const string candidateText = "GENERATED-LABEL";
        const string siblingText = "SIBLING-LABEL";
        var project = SampleProjectBuilder.Build();
        var obj = project.Objects[0];
        var original = obj.Surfaces[0];
        var originalLine = original.Lines[0];
        var candidateId = new EntityId(EntityKind.TranscriptionRevision, "candidate");
        var siblingId = new EntityId(EntityKind.Line, "generated-sibling");
        var siblingRevisionId = new EntityId(EntityKind.TranscriptionRevision, "sibling");
        var originalRevision = original.Revisions[0] with
        {
            ParentRevisionId = null, Layer = TextLayer.L1Diplomatic,
            Text = candidateText,
        };
        var candidate = originalRevision with
        {
            Id = candidateId,
            ScopeId = scenario == "wrong-scope" ? siblingId : originalLine.Id,
            Layer = scenario == "wrong-layer" ? TextLayer.L2Editorial : TextLayer.L1Diplomatic,
        };
        var sibling = originalRevision with { Id = siblingRevisionId, ScopeId = siblingId, Text = siblingText };
        var revisions = scenario switch
        {
            "missing" or "none" => new[] { sibling },
            "ambiguous" => new[] { candidate, candidate with { Text = "GENERATED-DECOY" }, sibling },
            _ => new[] { candidate, sibling },
        };
        var surface = original with
        {
            Lines =
            [
                originalLine with { DiplomaticRevisionId = scenario == "none" ? null : candidateId },
                originalLine with { Id = siblingId, DiplomaticRevisionId = siblingRevisionId },
            ],
            Revisions = revisions,
            Annotations = [],
        };
        var native = NativeJson.Save(project with { Objects = [obj with { Surfaces = [surface] }] });
        var loaded = NativeJson.Load(native);

        var export = TrainingDataExport.Export(loaded);

        Assert.Equal(2, export.Lines.Count);
        var first = export.Lines[0];
        Assert.Equal(originalLine.Id, first.LineId);
        var valid = scenario == "valid";
        Assert.Equal((valid ? "clean" : "excluded", valid ? candidateText : "", valid ? candidateId : (EntityId?)null),
            (first.Status, first.Text, first.RevisionId));
        Assert.Equal(valid ? null : scenario == "none" ? "not-yet-transcribed" : "invalid-current-l1-binding", first.ExclusionReason);
        Assert.Equal(valid ? new[] { new ScalarRange(0, candidateText.Length) } : Array.Empty<ScalarRange>(), first.ExactSpans);
        Assert.Empty(first.UncertainSpans);
        Assert.Empty(first.AnnotationKinds);
        var siblingRow = export.Lines[1];
        Assert.Equal((siblingId, siblingRevisionId, siblingText, "clean"),
            (siblingRow.LineId, siblingRow.RevisionId!.Value, siblingRow.Text, siblingRow.Status));
        Assert.Equal((valid ? 2 : 1, 0, valid ? 0 : 1), (export.CleanLines, export.UncertainLines, export.ExcludedLines));
        var exportedJson = TrainingDataExport.ToJson(export);
        if (!valid) Assert.DoesNotContain(candidateText, exportedJson, StringComparison.Ordinal);
        Assert.DoesNotContain("GENERATED-DECOY", exportedJson, StringComparison.Ordinal);
        Assert.Equal(native, NativeJson.Save(loaded));
    }
}
