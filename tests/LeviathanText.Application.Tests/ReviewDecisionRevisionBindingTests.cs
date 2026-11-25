using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Application.Tests;

public sealed class ReviewDecisionRevisionBindingTests
{
    [Theory]
    [InlineData("foreign", false)]
    [InlineData("wrong-kind", false)]
    [InlineData("exact", true)]
    [InlineData("blank", true)]
    [InlineData("absent", true)]
    [InlineData("legacy", true)]
    public void Returned_review_row_checks_the_surface_with_an_explicit_source(string scenario, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-review-surface-csv-");
        try
        {
            var db = Path.Combine(root.FullName, "store.db");
            var seed = SampleProjectBuilder.Build();
            var obj = Assert.Single(seed.Objects);
            var a = Assert.Single(obj.Surfaces);
            var line = Assert.Single(a.Lines);
            var revision = Assert.Single(a.Revisions);
            var b = new NativeSurface
            {
                Id = new(EntityKind.Surface, "review-other"), Kind = a.Kind,
                Captures = [], Regions = [], Lines = [],
            };
            using var store = new LocalStore(db);
            store.SaveProject(seed with { Objects = [obj with { Surfaces = [a, b] }] });
            var before = store.LoadProject(seed.Id)!;
            var bytes = File.ReadAllBytes(db);
            var surface = scenario switch
            {
                "foreign" or "legacy" => b.Id.ToString(),
                "wrong-kind" => line.Id.ToString(),
                "blank" => " ",
                _ => a.Id.ToString(),
            };
            var csv = scenario switch
            {
                "absent" => $"line_id,decision,corrected_text,notes,revision_id\n{line.Id},correct,νεότερο,generated,{revision.Id}\n",
                "legacy" => $"line_id,surface_id,decision,corrected_text,notes\n{line.Id},{surface},correct,νεότερο,generated\n",
                _ => $"line_id,surface_id,decision,corrected_text,notes,revision_id\n{line.Id},{surface},correct,νεότερο,generated,{revision.Id}\n",
            };

            var preview = ReviewDecisionImport.Preview(before, csv);
            Assert.Equal(bytes, File.ReadAllBytes(db));
            var result = ReviewDecisionImport.Apply(before, csv, "generated", new ReviewService(store), store);
            var after = store.LoadProject(seed.Id)!;

            Assert.True((preview.Correct, preview.Invalid, result.Applied, result.Skipped, after.Version)
                == (accepted ? 1 : 0, accepted ? 0 : 1, accepted ? 1 : 0, accepted ? 0 : 1,
                    before.Version + (accepted ? 1 : 0)),
                $"{scenario}: preview correct {preview.Correct} invalid {preview.Invalid}; applied {result.Applied} skipped {result.Skipped}; version {before.Version}→{after.Version}.");
            Assert.Equal(Assert.Single(preview.Rows), Assert.Single(result.Rows));
            if (!accepted)
            {
                Assert.Contains("surface_id", result.Rows[0].Reason, StringComparison.Ordinal);
                Assert.Equal(NativeJson.Save(before), NativeJson.Save(after));
                Assert.Equal(bytes, File.ReadAllBytes(db));
                return;
            }

            var afterObject = Assert.Single(after.Objects);
            var selected = afterObject.Surfaces[0];
            var correction = Assert.Single(selected.Revisions.Skip(1));
            var decision = Assert.Single(selected.ReviewDecisions);
            Assert.Equal(revision.Id, correction.ParentRevisionId);
            Assert.Equal(revision.Id, decision.RevisionId);
            Assert.Equal(correction.Id, decision.CorrectedRevisionId);
            Assert.Equal(correction.Id, Assert.Single(selected.Lines).DiplomaticRevisionId);
            var restored = selected with { Lines = [line], Revisions = [revision], ReviewDecisions = [] };
            Assert.Equal(NativeJson.Save(before), NativeJson.Save(after with
                { Version = before.Version, Objects = [afterObject with { Surfaces = [restored, afterObject.Surfaces[1]] }] }));
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void Duplicate_revision_columns_do_not_supply_an_ambiguous_target()
    {
        var store = new InMemoryStore();
        var seed = SampleProjectBuilder.Build();
        store.SaveProject(seed);
        var project = store.LoadProject(seed.Id)!;
        var line = project.Objects[0].Surfaces[0].Lines[0];
        var csv = $"line_id,decision,revision_id,REVISION_ID\n{line.Id},agree,{line.DiplomaticRevisionId},rev-other\n";

        var preview = Assert.Throws<LeviathanException>(() => ReviewDecisionImport.Preview(project, csv));
        var apply = Assert.Throws<LeviathanException>(() => ReviewDecisionImport.Apply(project, csv, "generated", new ReviewService(store), store));

        Assert.Equal((ErrorCode.StageContractViolation, "review"), (preview.Error.Code, preview.Error.Scope));
        Assert.Equal(preview.Error, apply.Error);
        Assert.Equal(NativeJson.Save(project), NativeJson.Save(store.LoadProject(seed.Id)!));
    }

    [Theory]
    [InlineData("current")]
    [InlineData("stale")]
    [InlineData("blank")]
    [InlineData("wrong-kind")]
    [InlineData("missing")]
    public void Returned_review_row_with_explicit_revision_only_applies_to_the_displayed_current_reading(string scenario)
    {
        var root = Directory.CreateTempSubdirectory("lt-generated-review-csv-");
        try
        {
            var db = Path.Combine(root.FullName, "store.db");
            using var store = new LocalStore(db);
            var seed = SampleProjectBuilder.Build();
            store.SaveProject(seed);
            var loaded = store.LoadProject(seed.Id)!;
            var surface = Assert.Single(Assert.Single(loaded.Objects).Surfaces);
            var line = Assert.Single(surface.Lines);
            var oldId = line.DiplomaticRevisionId!.Value;
            var (before, _, current) = new TranscriptionService(store).AppendLineRevision(loaded,
                line.Id, TextLayer.L1Diplomatic, "νέον", SampleProjectBuilder.Agent, oldId);
            var expected = scenario switch
            {
                "current" => current.Id.ToString(),
                "stale" => oldId.ToString(),
                "wrong-kind" => line.Id.ToString(),
                "missing" => "rev-unavailable",
                _ => "",
            };
            var csv = $"line_id,surface_id,decision,corrected_text,notes,revision_id\n{line.Id},{surface.Id},correct,διορθωμένο,generated,{expected}\n";

            var preview = ReviewDecisionImport.Preview(before, csv);
            var result = ReviewDecisionImport.Apply(before, csv, "generated", new ReviewService(store), store);
            var after = store.LoadProject(seed.Id)!;
            var accepted = scenario == "current";
            Assert.True((preview.Invalid, result.Applied, result.Skipped, after.Version)
                == (accepted ? 0 : 1, accepted ? 1 : 0, accepted ? 0 : 1, before.Version + (accepted ? 1 : 0)),
                $"{scenario}: invalid {preview.Invalid}; applied {result.Applied}; skipped {result.Skipped}; version {before.Version}→{after.Version}.");
            if (!accepted)
            {
                Assert.Equal(NativeJson.Save(before), NativeJson.Save(after));
                return;
            }
            var finalSurface = Assert.Single(Assert.Single(after.Objects).Surfaces);
            var correction = finalSurface.Revisions[^1];
            var decision = Assert.Single(finalSurface.ReviewDecisions);
            Assert.Equal(current.Id, correction.ParentRevisionId);
            Assert.Equal(current.Id, decision.RevisionId);
            Assert.Equal(correction.Id, decision.CorrectedRevisionId);
            Assert.Equal(correction.Id, Assert.Single(finalSurface.Lines).DiplomaticRevisionId);
        }
        finally { root.Delete(recursive: true); }
    }
}
