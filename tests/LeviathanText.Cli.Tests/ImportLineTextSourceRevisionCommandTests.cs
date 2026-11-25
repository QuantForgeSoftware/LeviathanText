using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Cli.Tests;

public sealed class ImportLineTextSourceRevisionCommandTests
{
    private static readonly EntityId ProjectId = new(EntityKind.Collection, "generated");
    private static readonly EntityId LineId = new(EntityKind.Line, "generated");
    private static readonly EntityId L1Id = new(EntityKind.TranscriptionRevision, "generated-l1");
    private static readonly EntityId L2Id = new(EntityKind.TranscriptionRevision, "generated-l2");
    private static readonly AgentRef Author = new() { Id = "generated", IsModel = false };

    [Theory]
    [InlineData("stale", TextLayer.L1Diplomatic, false)]
    [InlineData("stale", TextLayer.L2Editorial, false)]
    [InlineData("blank-stale", TextLayer.L1Diplomatic, false)]
    [InlineData("blank-stale", TextLayer.L2Editorial, false)]
    [InlineData("blank-history", TextLayer.L2Editorial, false)]
    [InlineData("blank-broken-pointer", TextLayer.L2Editorial, false)]
    [InlineData("current", TextLayer.L1Diplomatic, true)]
    [InlineData("current", TextLayer.L2Editorial, true)]
    [InlineData("blank-new", TextLayer.L1Diplomatic, true)]
    [InlineData("blank-new", TextLayer.L2Editorial, true)]
    [InlineData("legacy", TextLayer.L1Diplomatic, true)]
    [InlineData("legacy", TextLayer.L2Editorial, true)]
    public void Exported_source_revision_protects_both_destination_layers(string scenario, TextLayer layer, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-line-csv-source-");
        try
        {
            var database = Path.Combine(root.FullName, "store.db");
            var csv = Path.Combine(root.FullName, "lines.csv");
            using (var store = new LocalStore(database)) store.SaveProject(Fixture(scenario));
            Assert.Equal(0, Program.Main(["--store", database, "export", "lines", ProjectId.ToString(), csv]));
            var exported = File.ReadAllText(csv);
            var rows = LineTextImport.ParseCsv(exported);
            int anchorColumn = rows[0].IndexOf("revision_id");
            Assert.Equal(scenario.StartsWith("blank", StringComparison.Ordinal) ? "" : L1Id.ToString(), rows[1][anchorColumn]);
            rows[1][rows[0].IndexOf("text")] = "spreadsheet reading";
            var edited = scenario == "legacy"
                ? $"line_id,text\n{LineId},spreadsheet reading\n"
                : string.Join('\n', rows.Select(row => string.Join(',', row))) + "\n";
            File.WriteAllText(csv, edited);
            if (scenario is "stale" or "blank-stale" or "legacy")
            {
                using var store = new LocalStore(database);
                new TranscriptionService(store).AppendLineRevision(store.LoadProject(ProjectId)!, LineId,
                    TextLayer.L1Diplomatic, "later diplomatic text", Author);
            }
            var before = Row(database);
            var bytes = File.ReadAllBytes(database);
            var beforeSurface = Surface(before.Json);
            var (exit, output, error) = Import(database, csv, layer);
            var after = Row(database);
            var surface = Surface(after.Json);

            Assert.Equal(0, exit);
            if (!accepted)
            {
                Assert.True(before == after,
                    $"Expected no commit. Actual version delta {after.Version - before.Version}, appended "
                    + string.Join(", ", surface.Revisions.Skip(beforeSurface.Revisions.Count)
                        .Select(revision => $"{revision.Layer}/{revision.Text}")));
                Assert.Contains("applied 0 revision(s), skipped 1 row(s)", output, StringComparison.Ordinal);
                Assert.Contains(scenario == "blank-broken-pointer" ? "named diplomatic revision is missing" : "CSV source revision",
                    error, StringComparison.Ordinal);
                Assert.Equal(bytes, File.ReadAllBytes(database));
            }
            else
            {
                Assert.Equal(before.Version + 1, after.Version);
                var appended = Assert.Single(surface.Revisions.Skip(beforeSurface.Revisions.Count));
                Assert.Equal("spreadsheet reading", appended.Text);
                Assert.Equal(layer, appended.Layer);
                var priorL1 = beforeSurface.Lines[0].DiplomaticRevisionId;
                Assert.Equal(layer == TextLayer.L1Diplomatic ? priorL1 : L2Id, appended.ParentRevisionId);
                Assert.Equal(layer == TextLayer.L1Diplomatic ? appended.Id : priorL1, surface.Lines[0].DiplomaticRevisionId);
                Assert.Contains("applied 1 revision(s), skipped 0 row(s)", output, StringComparison.Ordinal);
            }
            Assert.Equal(edited, File.ReadAllText(csv));
        }
        finally { root.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("missing")]
    [InlineData("malformed")]
    [InlineData("wrong-kind")]
    public void Invalid_revision_column_evidence_does_not_write(string scenario)
    {
        var root = Directory.CreateTempSubdirectory("lt-line-csv-malformed-source-");
        try
        {
            var database = Path.Combine(root.FullName, "store.db");
            var csv = Path.Combine(root.FullName, "lines.csv");
            var text = scenario switch
            {
                "duplicate" => $"line_id,text,revision_id, REVISION_ID \n{LineId},changed,{L1Id},{L1Id}\n",
                "missing" => $"line_id,text,revision_id\n{LineId},changed\n",
                "wrong-kind" => $"line_id,text,revision_id\n{LineId},changed,{LineId}\n",
                _ => $"line_id,text,revision_id\n{LineId},changed,invalid\n",
            };
            File.WriteAllText(csv, text);
            using (var store = new LocalStore(database)) store.SaveProject(Fixture("current"));
            var before = Row(database);
            var bytes = File.ReadAllBytes(database);
            var (exit, output, error) = Import(database, csv, TextLayer.L2Editorial);
            var after = Row(database);
            var rejected = scenario == "duplicate" ? 2 : 0;
            Assert.True(exit == rejected && before == after,
                $"Expected no commit with exit {rejected}. Actual exit {exit}, version delta {after.Version - before.Version}.");
            Assert.Contains("revision_id", error, StringComparison.Ordinal);
            if (scenario != "duplicate") Assert.Contains("applied 0 revision(s), skipped 1 row(s)", output, StringComparison.Ordinal);
            Assert.Equal(bytes, File.ReadAllBytes(database));
            Assert.Equal(text, File.ReadAllText(csv));
        }
        finally { root.Delete(recursive: true); }
    }

    private static (int Exit, string Output, string Error) Import(string database, string csv, TextLayer layer)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var previousOut = Console.Out;
        var previousError = Console.Error;
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            var exit = Program.Main(["--store", database, "import", "line-text", ProjectId.ToString(), csv, "--layer", layer.ToString()]);
            return (exit, output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(previousOut);
            Console.SetError(previousError);
        }
    }

    private static NativeSurface Surface(string json) => NativeJson.Load(json).Objects[0].Surfaces[0];

    private static (long Version, string Json) Row(string database)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = database, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT version, json FROM projects WHERE id = 'col-generated'";
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        return (reader.GetInt64(0), reader.GetString(1));
    }

    private static NativeProject Fixture(string scenario)
    {
        var first = new TextRevision
        {
            Id = L1Id, ScopeId = LineId, Layer = TextLayer.L1Diplomatic, Text = "first diplomatic text",
            Author = Author, CreatedAt = DateTimeOffset.UnixEpoch,
        };
        var editorial = first with { Id = L2Id, Layer = TextLayer.L2Editorial, Text = "prior editorial text" };
        var pointer = scenario switch
        {
            "blank-broken-pointer" => new EntityId(EntityKind.TranscriptionRevision, "missing"),
            "blank-new" or "blank-stale" or "blank-history" => (EntityId?)null,
            _ => L1Id,
        };
        return new NativeProject
        {
            Id = ProjectId, Name = "Generated", Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = [new NativeSurface
                {
                    Id = new(EntityKind.Surface, "generated"), Kind = "page", Captures = [], Regions = [],
                    Lines = [new NativeLine { Id = LineId, FrameRef = default, RegionId = default, DiplomaticRevisionId = pointer }],
                    Revisions = scenario is "blank-new" or "blank-stale" ? [editorial] : [first, editorial],
                }],
            }],
        };
    }
}
