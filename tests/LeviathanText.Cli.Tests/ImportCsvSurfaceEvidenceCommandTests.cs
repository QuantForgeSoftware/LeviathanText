using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Cli.Tests;

public sealed class ImportCsvSurfaceEvidenceCommandTests
{
    private static readonly EntityId ProjectId = new(EntityKind.Collection, "surface-evidence");
    private static readonly AgentRef Author = new() { Id = "generated", IsModel = false };

    [Theory]
    [InlineData(true, "foreign", false)]
    [InlineData(true, "malformed", false)]
    [InlineData(true, "exact", true)]
    [InlineData(true, "blank", true)]
    [InlineData(true, "absent", true)]
    [InlineData(true, "legacy", true)]
    [InlineData(false, "foreign", false)]
    [InlineData(false, "malformed", false)]
    [InlineData(false, "exact", true)]
    [InlineData(false, "blank", true)]
    [InlineData(false, "absent", true)]
    [InlineData(false, "legacy", true)]
    public void Explicit_current_source_requires_a_consistent_supplied_surface(
        bool annotation, string scenario, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-csv-surface-evidence-");
        try
        {
            var database = Path.Combine(root.FullName, "store.db");
            var csv = Path.Combine(root.FullName, "roundtrip.csv");
            var a = Surface("a");
            var b = Surface("b");
            var project = new NativeProject
            {
                Id = ProjectId, Name = "Generated surface evidence",
                Objects = [new NativeObject
                {
                    Id = new(EntityKind.PhysicalObject, "surface-evidence"),
                    Surfaces = [a, b],
                }],
            };
            using (var store = new LocalStore(database))
            {
                store.SaveProject(project);
                if (annotation)
                    new TranscriptionService(store).AddAnnotation(store.LoadProject(ProjectId)!, a.Lines[0].Id,
                        new Annotation
                        {
                            Id = new(EntityKind.Annotation, "generated"),
                            Kind = AnnotationKind.Unclear,
                            AnchoredRevisionId = a.Revisions[0].Id,
                            Range = new ScalarRange(0, 1),
                        });
            }
            Assert.Equal(0, Program.Main(["--store", database, "export",
                annotation ? "annotations" : "lines", ProjectId.ToString(), csv]));
            var rows = LineTextImport.ParseCsv(File.ReadAllText(csv));
            var header = rows[0];
            var target = Assert.Single(rows.Skip(1), row => row[header.IndexOf("line_id")] == a.Lines[0].Id.ToString());
            var surfaceColumn = header.IndexOf("surface_id");
            var revisionColumn = header.IndexOf(annotation ? "anchored_revision" : "revision_id");
            Assert.Equal(a.Id.ToString(), target[surfaceColumn]);
            Assert.Equal(a.Revisions[0].Id.ToString(), target[revisionColumn]);
            if (!annotation) target[header.IndexOf("text")] = "spreadsheet reading";
            switch (scenario)
            {
                case "foreign":
                    target[surfaceColumn] = b.Id.ToString();
                    break;
                case "malformed":
                    target[surfaceColumn] = a.Lines[0].Id.ToString();
                    break;
                case "blank":
                    target[surfaceColumn] = " ";
                    break;
                case "absent":
                    header.RemoveAt(surfaceColumn);
                    target.RemoveAt(surfaceColumn);
                    break;
                case "legacy":
                    target[surfaceColumn] = b.Id.ToString();
                    header.RemoveAt(revisionColumn);
                    target.RemoveAt(revisionColumn);
                    break;
            }
            var edited = string.Join(',', header) + "\n" + string.Join(',', target) + "\n";
            File.WriteAllText(csv, edited);
            var before = Row(database);
            var bytes = File.ReadAllBytes(database);
            var (exit, output, error) = Import(database, csv, annotation);
            var after = Row(database);

            Assert.Equal(0, exit);
            var noun = annotation ? "annotation" : "revision";
            if (!accepted)
            {
                Assert.True(before == after, $"Expected no commit. Actual version delta {after.Version - before.Version}.");
                Assert.Equal(bytes, File.ReadAllBytes(database));
                Assert.Contains($"applied 0 {noun}(s), skipped 1 row(s)", output, StringComparison.Ordinal);
                Assert.Contains("surface_id", error, StringComparison.Ordinal);
            }
            else
            {
                Assert.Equal(before.Version + 1, after.Version);
                var expected = NativeJson.Load(before.Json);
                var actual = NativeJson.Load(after.Json);
                var obj = actual.Objects[0];
                var selected = obj.Surfaces[0];
                var previous = expected.Objects[0].Surfaces[0];
                if (annotation)
                {
                    var original = Assert.Single(previous.Annotations);
                    var appended = Assert.Single(selected.Annotations.Skip(1));
                    Assert.NotEqual(original.Id, appended.Id);
                    Assert.Equal(original, appended with { Id = original.Id });
                    selected = selected with { Annotations = [original] };
                }
                else
                {
                    var appended = Assert.Single(selected.Revisions.Skip(previous.Revisions.Count));
                    Assert.Equal(a.Lines[0].Id, appended.ScopeId);
                    Assert.Equal(TextLayer.L2Editorial, appended.Layer);
                    Assert.Equal("spreadsheet reading", appended.Text);
                    selected = selected with { Revisions = previous.Revisions };
                }
                var restored = actual with { Objects = [obj with { Surfaces = [selected, obj.Surfaces[1]] }] };
                Assert.Equal(NativeJson.Save(expected), NativeJson.Save(restored));
                Assert.Contains($"applied 1 {noun}(s), skipped 0 row(s)", output, StringComparison.Ordinal);
            }
            Assert.Equal(edited, File.ReadAllText(csv));
        }
        finally { root.Delete(recursive: true); }
    }

    private static NativeSurface Surface(string suffix)
    {
        var line = new EntityId(EntityKind.Line, "surface-" + suffix);
        var revision = new TextRevision
        {
            Id = new(EntityKind.TranscriptionRevision, "surface-" + suffix),
            ScopeId = line, Layer = TextLayer.L1Diplomatic, Text = "αβ",
            CreatedAt = DateTimeOffset.UnixEpoch, Author = Author,
        };
        return new NativeSurface
        {
            Id = new(EntityKind.Surface, "evidence-" + suffix), Kind = "page", Captures = [], Regions = [],
            Lines = [new NativeLine { Id = line, RegionId = default, FrameRef = default, DiplomaticRevisionId = revision.Id }],
            Revisions = [revision],
        };
    }

    private static (int Exit, string Output, string Error) Import(string database, string csv, bool annotation)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var previousOut = Console.Out;
        var previousError = Console.Error;
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            var exit = annotation
                ? Program.Main(["--store", database, "import", "annotations", ProjectId.ToString(), csv])
                : Program.Main(["--store", database, "import", "line-text", ProjectId.ToString(), csv,
                    "--layer", nameof(TextLayer.L2Editorial)]);
            return (exit, output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(previousOut);
            Console.SetError(previousError);
        }
    }

    private static (long Version, string Json) Row(string database)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = database, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT version, json FROM projects WHERE id = $id";
        command.Parameters.AddWithValue("$id", ProjectId.ToString());
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        return (reader.GetInt64(0), reader.GetString(1));
    }
}
