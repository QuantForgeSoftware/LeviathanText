using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Application.Tests;

public sealed class CsvUnclosedQuoteTests
{
    [Theory]
    [InlineData("line-text", "\"β\nγ")]
    [InlineData("annotation", "\"β\nγ")]
    [InlineData("review", "\"β\nγ")]
    [InlineData("review-preview", "\"β\nγ")]
    [InlineData("line-text", "β\"γ\"")]
    [InlineData("annotation", "β\"γ\"")]
    [InlineData("review", "β\"γ\"")]
    [InlineData("review-preview", "β\"γ\"")]
    [InlineData("line-text", "\"β\"γ")]
    [InlineData("annotation", "\"β\"γ")]
    [InlineData("review", "\"β\"γ")]
    [InlineData("review-preview", "\"β\"γ")]
    public void A_malformed_quoted_field_refuses_the_whole_import(string route, string badField)
    {
        var root = Directory.CreateTempSubdirectory("lt-generated-csv-quote-");
        try
        {
            var path = Path.Combine(root.FullName, "store.db");
            var seed = SampleProjectBuilder.Build();
            using (var initial = new LocalStore(path)) initial.SaveProject(seed);
            var originalBytes = File.ReadAllBytes(path);

            Exception? error;
            long beforeVersion, afterVersion;
            string before, after;
            using (var store = new LocalStore(path))
            {
                var project = store.LoadProject(seed.Id)!;
                beforeVersion = project.Version;
                before = NativeJson.Save(project);
                var line = project.Objects[0].Surfaces[0].Lines[0].Id;
                var transcription = new TranscriptionService(store);
                var reviews = new ReviewService(store);
                error = Record.Exception(() =>
                {
                    switch (route)
                    {
                        case "line-text":
                            LineTextImport.Import(project, $"line_id,text\n{line},α\n{line},{badField}",
                                TextLayer.L1Diplomatic, "generated", transcription, store);
                            break;
                        case "annotation":
                            AnnotationCsvImport.Import(project,
                                $"line_id,kind,start,end,description\n{line},unclear,0,1,one\n{line},unclear,2,3,{badField}",
                                transcription, store);
                            break;
                        case "review":
                            ReviewDecisionImport.Apply(project,
                                $"line_id,decision,corrected_text,notes\n{line},agree,,one\n{line},correct,{badField}",
                                "generated", reviews, store);
                            break;
                        default:
                            ReviewDecisionImport.Preview(project,
                                $"line_id,decision,corrected_text,notes\n{line},agree,,one\n{line},correct,{badField}");
                            break;
                    }
                });
                var loaded = store.LoadProject(seed.Id)!;
                afterVersion = loaded.Version;
                after = NativeJson.Save(loaded);
            }
            var exactDb = originalBytes.AsSpan().SequenceEqual(File.ReadAllBytes(path));

            Assert.True(error is LeviathanException { Error.Code: ErrorCode.StageContractViolation, Error.Scope: "csv" }
                && beforeVersion == afterVersion && exactDb && before == after,
                $"{route}: error {error?.GetType().Name ?? "none"}; project version {beforeVersion}→{afterVersion}; exact SQLite {exactDb}.");
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void A_complete_quoted_field_at_EOF_retains_commas_quotes_and_CRLF()
    {
        var rows = LineTextImport.ParseCsv("line_id,text\r\nln-generated,\"α,\"\"β\"\"\r\nγ\"");

        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { "ln-generated", "α,\"β\"\r\nγ" }, rows[1]);
    }

    [Fact]
    public void Closing_quotes_allow_each_record_delimiter_and_an_empty_final_field()
    {
        var rows = LineTextImport.ParseCsv("\"one\",\"two\"\r\n\"three\"\n\"\"");

        Assert.Equal(3, rows.Count);
        Assert.Equal(new[] { "one", "two" }, rows[0]);
        Assert.Equal(new[] { "three" }, rows[1]);
        Assert.Equal(new[] { "" }, rows[2]);
    }
}
