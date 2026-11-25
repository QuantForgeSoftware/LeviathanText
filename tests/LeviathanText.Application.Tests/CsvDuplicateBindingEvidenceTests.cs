using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Application.Tests;

public sealed class CsvDuplicateBindingEvidenceTests
{
    [Theory]
    [InlineData("annotation-retracted", "retracted")]
    [InlineData("annotation-anchor", "anchored_revision")]
    [InlineData("annotation-surface", "surface_id")]
    [InlineData("line-revision", "revision_id")]
    [InlineData("line-surface", "surface_id")]
    [InlineData("review-revision", "revision_id")]
    [InlineData("review-surface", "surface_id")]
    public void Conflicting_duplicate_binding_columns_refuse_before_any_write(string route, string column)
    {
        WithStore((store, project, a, b, db) =>
        {
            var line = a.Lines[0].Id;
            var current = a.Revisions[0].Id;
            var cases = new Dictionary<string, string>
            {
                ["annotation-retracted"] = $"line_id,kind,start,end,retracted, RETRACTED \n{line},Unclear,0,1,false,true\n",
                ["annotation-anchor"] = $"line_id,kind,start,end,anchored_revision, ANCHORED_REVISION \n{line},Unclear,0,1,{current},rev-stale\n",
                ["annotation-surface"] = $"line_id,kind,start,end,anchored_revision,surface_id, SURFACE_ID \n{line},Unclear,0,1,{current},{a.Id},{b.Id}\n",
                ["line-revision"] = $"line_id,text,revision_id, REVISION_ID \n{line},new reading,{current},rev-stale\n",
                ["line-surface"] = $"line_id,text,revision_id,surface_id, SURFACE_ID \n{line},new reading,{current},{a.Id},{b.Id}\n",
                ["review-revision"] = $"line_id,decision,revision_id, REVISION_ID \n{line},agree,{current},rev-stale\n",
                ["review-surface"] = $"line_id,decision,revision_id,surface_id, SURFACE_ID \n{line},agree,{current},{a.Id},{b.Id}\n",
            };
            var csv = cases[route];
            var exactDb = File.ReadAllBytes(db);
            var native = NativeJson.Save(project);
            var review = route.StartsWith("review-", StringComparison.Ordinal);
            var preview = review ? Record.Exception(() => ReviewDecisionImport.Preview(project, csv)) : null;
            var apply = Record.Exception(() => Apply(store, project, route, csv));
            var after = store.LoadProject(project.Id)!;
            Assert.True(apply is LeviathanException && (!review || preview is LeviathanException),
                $"Expected typed header refusal. Preview {preview?.GetType().Name ?? "accepted"}, "
                + $"apply {apply?.GetType().Name ?? "accepted"}, version {project.Version}→{after.Version}.");
            var error = Assert.IsType<LeviathanException>(apply).Error;
            Assert.Equal(ErrorCode.StageContractViolation, error.Code);
            Assert.Equal(review ? "review" : "csv", error.Scope);
            Assert.Contains(column, error.Message, StringComparison.Ordinal);
            if (review) Assert.Equal(error, Assert.IsType<LeviathanException>(preview).Error);
            Assert.Equal(native, NativeJson.Save(after));
            Assert.Equal(exactDb, File.ReadAllBytes(db));
        });
    }

    [Theory]
    [InlineData("annotation-surface")]
    [InlineData("line-surface")]
    [InlineData("review-surface")]
    [InlineData("annotation-description")]
    [InlineData("line-unrelated")]
    [InlineData("review-notes")]
    public void Legacy_surface_and_unrelated_duplicate_fields_keep_prior_behavior(string route)
    {
        WithStore((store, project, a, b, _) =>
        {
            var line = a.Lines[0].Id;
            var current = a.Revisions[0].Id;
            var csv = route switch
            {
                "annotation-surface" => $"line_id,kind,start,end,surface_id,SURFACE_ID\n{line},Unclear,0,1,{a.Id},{b.Id}\n",
                "line-surface" => $"line_id,text,surface_id,SURFACE_ID\n{line},new reading,{a.Id},{b.Id}\n",
                "review-surface" => $"line_id,decision,surface_id,SURFACE_ID\n{line},agree,{a.Id},{b.Id}\n",
                "annotation-description" => $"line_id,kind,start,end,anchored_revision,description,DESCRIPTION\n{line},Unclear,0,1,{current},first,second\n",
                "line-unrelated" => $"line_id,text,revision_id,ignored,IGNORED\n{line},new reading,{current},first,second\n",
                _ => $"line_id,decision,revision_id,notes,NOTES\n{line},agree,{current},first,second\n",
            };
            if (route.StartsWith("review-", StringComparison.Ordinal))
                Assert.Equal(1, ReviewDecisionImport.Preview(project, csv).Agree);
            Assert.Equal(1, Apply(store, project, route, csv));
            var after = store.LoadProject(project.Id)!;
            Assert.Equal(project.Version + 1, after.Version);
            var selected = after.Objects[0].Surfaces[0];
            if (route == "annotation-description") Assert.Equal("first", Assert.Single(selected.Annotations).Description);
            if (route == "review-notes") Assert.Equal("first", Assert.Single(selected.ReviewDecisions).Note);
        });
    }

    private static int Apply(LocalStore store, NativeProject project, string route, string csv)
    {
        if (route.StartsWith("annotation-", StringComparison.Ordinal))
            return AnnotationCsvImport.Import(project, csv, new TranscriptionService(store), store).Applied;
        if (route.StartsWith("line-", StringComparison.Ordinal))
            return LineTextImport.Import(project, csv, TextLayer.L2Editorial, "generated",
                new TranscriptionService(store), store).Applied;
        return ReviewDecisionImport.Apply(project, csv, "generated", new ReviewService(store), store).Applied;
    }

    private static void WithStore(Action<LocalStore, NativeProject, NativeSurface, NativeSurface, string> action)
    {
        var root = Directory.CreateTempSubdirectory("lt-csv-duplicate-evidence-");
        try
        {
            var db = Path.Combine(root.FullName, "store.db");
            var seed = SampleProjectBuilder.Build();
            var obj = Assert.Single(seed.Objects);
            var a = Assert.Single(obj.Surfaces);
            var b = new NativeSurface { Id = new(EntityKind.Surface, "other"), Kind = a.Kind, Captures = [], Regions = [], Lines = [] };
            using var store = new LocalStore(db);
            store.SaveProject(seed with { Objects = [obj with { Surfaces = [a, b] }] });
            action(store, store.LoadProject(seed.Id)!, a, b, db);
        }
        finally { root.Delete(recursive: true); }
    }
}
