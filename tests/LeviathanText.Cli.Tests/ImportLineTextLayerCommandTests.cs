using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Cli.Tests;

public sealed class ImportLineTextLayerCommandTests
{
    [Theory]
    [InlineData("absent", "l1Diplomatic")]
    [InlineData("named", "l2Editorial")]
    [InlineData("numeric", "l2Editorial")]
    [InlineData("trailing", null)]
    [InlineData("before-author", null)]
    [InlineData("unknown", null)]
    [InlineData("undefined", null)]
    [InlineData("duplicate", null)]
    [InlineData("compound", null)]
    [InlineData("inline", null)]
    public void Import_writes_only_a_valid_explicit_or_default_layer(string scenario, string? expectedLayer)
    {
        var root = Directory.CreateTempSubdirectory("lt-csv-layer-");
        try
        {
            var path = Path.Combine(root.FullName, "store.db");
            var csv = Path.Combine(root.FullName, "lines.csv");
            File.WriteAllText(csv, "line_id,text\nln-generated,generated reading\n");
            using (var store = new LocalStore(path)) store.SaveProject(Fixture());
            var before = File.ReadAllBytes(path);
            var (version, _) = Row(path);
            string[] options = scenario switch
            {
                "named" => ["--layer", "l2editorial"],
                "numeric" => ["--layer", "2"],
                "trailing" => ["--layer"],
                "before-author" => ["--layer", "--author", "editor"],
                "unknown" => ["--layer", "not-a-layer"],
                "undefined" => ["--layer", "99"],
                "duplicate" => ["--layer", "L2Editorial", "--layer", "L1Diplomatic"],
                "compound" => ["--layer", "L0RawRecognition,L2Editorial"],
                "inline" => ["--layer=L2Editorial"],
                _ => [],
            };
            var exit = Program.Main(["--store", path, "import", "line-text", "col-generated", csv, .. options]);
            var (actualVersion, json) = Row(path);
            using var native = JsonDocument.Parse(json);
            var surface = native.RootElement.GetProperty("project").GetProperty("objects")[0].GetProperty("surfaces")[0];
            var revisions = surface.GetProperty("revisions");
            var observed = revisions.GetArrayLength() == 0 ? "(none)" : revisions[0].GetProperty("layer").ToString();
            if (expectedLayer is null)
            {
                Assert.True(exit == 1 && version == actualVersion,
                    $"Expected refusal with unchanged version. Actual exit {exit}, version delta {actualVersion - version}, persisted layer {observed}.");
                Assert.Empty(revisions.EnumerateArray());
                Assert.Equal(before, File.ReadAllBytes(path));
            }
            else
            {
                Assert.Equal(0, exit);
                Assert.Equal(version + 1, actualVersion);
                Assert.Equal(expectedLayer, observed);
                var revision = Assert.Single(revisions.EnumerateArray());
                Assert.Equal("generated reading", revision.GetProperty("text").GetString());
                Assert.Equal("csv-import", revision.GetProperty("author").GetProperty("id").GetString());
                var line = surface.GetProperty("lines")[0];
                if (expectedLayer == "l1Diplomatic")
                    Assert.Equal(revision.GetProperty("id").GetString(), line.GetProperty("diplomaticRevisionId").GetString());
                else
                    Assert.False(line.TryGetProperty("diplomaticRevisionId", out var current) && current.ValueKind != JsonValueKind.Null);
            }
            Assert.Equal("line_id,text\nln-generated,generated reading\n", File.ReadAllText(csv));
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void Invalid_layer_does_not_create_a_store()
    {
        var root = Directory.CreateTempSubdirectory("lt-csv-invalid-layer-");
        try
        {
            var path = Path.Combine(root.FullName, "absent.db");
            var csv = Path.Combine(root.FullName, "lines.csv");
            var exit = Program.Main(["--store", path, "import", "line-text", "col-generated", csv, "--layer"]);
            var created = File.Exists(path);
            Assert.True(exit == 1 && !created, $"Expected refusal before opening the store. Actual exit {exit}, store created {created}.");
            Assert.Empty(root.EnumerateFileSystemInfos());
        }
        finally { root.Delete(recursive: true); }
    }

    private static (long Version, string Json) Row(string path)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT version, json FROM projects WHERE id = 'col-generated'";
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        return (reader.GetInt64(0), reader.GetString(1));
    }

    private static NativeProject Fixture() => new()
    {
        Id = new(EntityKind.Collection, "generated"), Name = "Generated",
        Objects = [new NativeObject
        {
            Id = new(EntityKind.PhysicalObject, "generated"),
            Surfaces = [new NativeSurface
            {
                Id = new(EntityKind.Surface, "generated"), Kind = "page",
                Captures = [], Regions = [],
                Lines = [new NativeLine { Id = new(EntityKind.Line, "generated"), FrameRef = default, RegionId = default }],
            }],
        }],
    };
}
