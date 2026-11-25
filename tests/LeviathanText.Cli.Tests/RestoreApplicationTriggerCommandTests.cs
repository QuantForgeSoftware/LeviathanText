using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreApplicationTriggerCommandTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lt-restore-app-trigger-").FullName;
    private static readonly EntityId IncomingId = new(EntityKind.Collection, "incoming");
    private static readonly EntityId OriginalId = new(EntityKind.Collection, "keep");

    private sealed record Fixture(string Backup, string Source, string Manifest, string SourceImage,
        string Destination, string DestinationImage, string UnrelatedImage);

    private static NativeProject Project(EntityId id, string name) => new() { Id = id, Name = name, Objects = [] };
    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Pooling = false,
        }.ToString());
        connection.Open();
        return connection;
    }

    private Fixture Seed(string table, bool legacy = false)
    {
        var backup = Directory.CreateDirectory(Path.Combine(_root, "backup")).FullName;
        var source = Path.Combine(backup, "store.db");
        var incoming = Project(IncomingId, "incoming generated");
        if (!legacy)
        {
            using var store = new LocalStore(source);
            store.SaveProject(incoming);
        }

        using (var connection = Open(source))
        using (var command = connection.CreateCommand())
        {
            if (legacy)
            {
                command.CommandText = """
                    CREATE TABLE PrOjEcTs (id TEXT PRIMARY KEY, name TEXT NOT NULL,
                        contract_version TEXT NOT NULL, json TEXT NOT NULL);
                    INSERT INTO PrOjEcTs VALUES ($id, $name, $contract, $json);
                    PRAGMA user_version=7;
                    """;
                command.Parameters.AddWithValue("$id", IncomingId.ToString());
                command.Parameters.AddWithValue("$name", incoming.Name);
                command.Parameters.AddWithValue("$contract", ContractVersion.Current);
                command.Parameters.AddWithValue("$json", NativeJson.Save(incoming));
                command.ExecuteNonQuery();
                command.Parameters.Clear();
            }

            command.CommandText = table switch
            {
                "extension" => """
                    CREATE TABLE extension_note (id INTEGER PRIMARY KEY, note TEXT);
                    INSERT INTO extension_note VALUES (1, 'original generated extension');
                    CREATE TRIGGER extension_note_update AFTER UPDATE OF note ON extension_note
                    BEGIN SELECT 1; END;
                    """,
                "projects" or "PrOjEcTs" => $"""
                    CREATE TRIGGER generated_project_name AFTER UPDATE OF json ON {table}
                    BEGIN
                        UPDATE {table} SET name = 'generated trigger marker' WHERE id = NEW.id;
                    END;
                    """,
                _ => $"CREATE TRIGGER generated_application_trigger AFTER INSERT ON {table} BEGIN SELECT 1; END;",
            };
            command.ExecuteNonQuery();
        }

        var sourceImage = Path.Combine(Directory.CreateDirectory(Path.Combine(backup, "images")).FullName, "same.cache");
        File.WriteAllBytes(sourceImage, [1, 2, 3]);
        var manifest = Path.Combine(backup, "backup-manifest.json");
        File.WriteAllText(manifest, JsonSerializer.Serialize(new
        {
            storeChecksum = Hash(File.ReadAllBytes(source)),
            images = new[] { new { name = "same.cache", sha256 = Hash(File.ReadAllBytes(sourceImage)), size = 3 } },
        }));

        var live = Directory.CreateDirectory(Path.Combine(_root, "live")).FullName;
        var destination = Path.Combine(live, "store.db");
        using (var store = new LocalStore(destination))
            store.SaveProject(Project(OriginalId, "keep generated"));
        // The seed process is closed before restore, as it would be for a live
        // operator. Avoid reusing a pooled connection to the replaced inode.
        using (var pool = new SqliteConnection(new SqliteConnectionStringBuilder
               { DataSource = destination, Mode = SqliteOpenMode.ReadWriteCreate }.ToString()))
            SqliteConnection.ClearPool(pool);
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName;
        var destinationImage = Path.Combine(cache, "same.cache");
        var unrelated = Path.Combine(cache, "unrelated.cache");
        File.WriteAllBytes(destinationImage, [7, 8, 9]);
        File.WriteAllBytes(unrelated, [13, 14]);
        return new Fixture(backup, source, manifest, sourceImage, destination, destinationImage, unrelated);
    }

    [Theory]
    [InlineData("projects", false)]
    [InlineData("PrOjEcTs", true)]
    [InlineData("jobs", false)]
    [InlineData("users", false)]
    [InlineData("auth_audit", false)]
    [InlineData("project_members", false)]
    [InlineData("runs", false)]
    [InlineData("presence", false)]
    [InlineData("invites", false)]
    [InlineData("edit_sessions", false)]
    public void Trigger_attached_to_application_table_cannot_publish_backup(string table, bool legacy)
    {
        var fixture = Seed(table, legacy);
        string[] files = [fixture.Source, fixture.Manifest, fixture.SourceImage, fixture.Destination,
            fixture.DestinationImage, fixture.UnrelatedImage];
        var before = files.ToDictionary(path => path, File.ReadAllBytes);
        var exit = Program.Main(["--store", fixture.Destination, "restore", fixture.Backup, "--force"]);
        var databaseAfterRestore = Hash(File.ReadAllBytes(fixture.Destination));
        var imageAfterRestore = Hash(File.ReadAllBytes(fixture.DestinationImage));
        object? subsequentSave = null;
        if (exit == 0 && (table is "projects" or "PrOjEcTs"))
        {
            using var restored = new LocalStore(fixture.Destination);
            var loaded = restored.LoadProject(IncomingId)!;
            var savedVersion = restored.SaveProject(loaded with { Name = "normal save" });
            subsequentSave = new
            {
                savedVersion,
                listedName = Assert.Single(restored.ListProjects()).Name,
                nativeName = restored.LoadProject(IncomingId)!.Name,
            };
        }

        Assert.True(exit == 1, JsonSerializer.Serialize(new
        {
            exit, table, legacy,
            destinationBefore = Hash(before[fixture.Destination]), destinationAfter = databaseAfterRestore,
            cacheBefore = Hash(before[fixture.DestinationImage]), cacheAfter = imageAfterRestore,
            subsequentSave,
        }));
        foreach (var path in files)
            Assert.Equal(before[path], File.ReadAllBytes(path));
        Assert.Equal(2, Directory.GetFiles(Path.GetDirectoryName(fixture.DestinationImage)!).Length);
        Assert.Empty(Directory.EnumerateDirectories(Path.GetDirectoryName(fixture.Destination)!, ".lt-restore-*"));
        var refusal = Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(fixture.Source));
        Assert.Contains("trigger", refusal.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(table, refusal.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Self_contained_extension_trigger_remains_eligible_and_byte_preserved()
    {
        var fixture = Seed("extension");
        var source = File.ReadAllBytes(fixture.Source);
        var manifest = File.ReadAllBytes(fixture.Manifest);
        var sourceImage = File.ReadAllBytes(fixture.SourceImage);
        var unrelated = File.ReadAllBytes(fixture.UnrelatedImage);

        Assert.Equal(0, Program.Main(["--store", fixture.Destination, "restore", fixture.Backup, "--force"]));
        Assert.Equal(source, File.ReadAllBytes(fixture.Source));
        Assert.Equal(source, File.ReadAllBytes(fixture.Destination));
        Assert.Equal(manifest, File.ReadAllBytes(fixture.Manifest));
        Assert.Equal(sourceImage, File.ReadAllBytes(fixture.DestinationImage));
        Assert.Equal(unrelated, File.ReadAllBytes(fixture.UnrelatedImage));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
