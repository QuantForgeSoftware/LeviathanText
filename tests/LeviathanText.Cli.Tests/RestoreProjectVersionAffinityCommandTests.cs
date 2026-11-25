using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreProjectVersionAffinityCommandTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lt-version-affinity-").FullName;
    private static readonly EntityId IncomingId = new(EntityKind.Collection, "generated");
    private static readonly EntityId ExistingId = new(EntityKind.Collection, "keep");

    private sealed record Fixture(string Backup, string Source, string Manifest, string SourceImage,
        string Destination, string DestinationImage, string UnrelatedImage);

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static NativeProject Project(EntityId id) => new() { Id = id, Name = id.ToString(), Objects = [] };

    private static void ClearPool(string path)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadWriteCreate,
        }.ToString());
        SqliteConnection.ClearPool(connection);
    }

    private Fixture Seed(string? declaredType, int schema)
    {
        var backup = Directory.CreateDirectory(Path.Combine(_root, "backup")).FullName;
        var source = Path.Combine(backup, "store.db");
        if (schema == LocalStore.SchemaVersion)
        {
            using (new LocalStore(source)) { }
            ClearPool(source);
        }

        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder
               { DataSource = source, Pooling = false }.ToString()))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            var versionColumn = declaredType is null ? "" : ", version " + declaredType;
            command.CommandText = $"""
                DROP TABLE IF EXISTS projects;
                CREATE TABLE projects (id TEXT PRIMARY KEY, name TEXT NOT NULL,
                    contract_version TEXT NOT NULL, json TEXT NOT NULL{versionColumn});
                PRAGMA user_version={schema};
                """;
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
            store.SaveProject(Project(ExistingId));
        ClearPool(destination);
        var images = Directory.CreateDirectory(Path.Combine(live, "images")).FullName;
        var destinationImage = Path.Combine(images, "same.cache");
        var unrelated = Path.Combine(images, "unrelated.cache");
        File.WriteAllBytes(destinationImage, [9, 8, 7]);
        File.WriteAllBytes(unrelated, [13, 14]);
        return new Fixture(backup, source, manifest, sourceImage, destination, destinationImage, unrelated);
    }

    private static (long First, long Next, string StorageType) FirstWrites(string destination)
    {
        long first, next;
        using (var store = new LocalStore(destination))
        {
            first = store.SaveProject(Project(IncomingId));
            var loaded = store.LoadProject(IncomingId)!;
            next = store.SaveProject(loaded with { Name = "second generated save" });
        }
        ClearPool(destination);
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = destination, Mode = SqliteOpenMode.ReadOnly, Pooling = false,
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT typeof(version) FROM projects";
        return (first, next, (string)command.ExecuteScalar()!);
    }

    [Theory]
    [InlineData("TEXT", 9)]
    [InlineData("REAL", 9)]
    [InlineData("FLOAT", 9)]
    [InlineData("VARCHAR(20)", 7)]
    [InlineData("DOUBLE", 7)]
    [InlineData("CLOB BLOB", 7)]
    public void Empty_noninteger_affinity_backup_cannot_replace_force_target(string declaredType, int schema)
    {
        var fixture = Seed(declaredType, schema);
        string[] files = [fixture.Source, fixture.Manifest, fixture.SourceImage, fixture.Destination,
            fixture.DestinationImage, fixture.UnrelatedImage];
        var before = files.ToDictionary(path => path, File.ReadAllBytes);
        var exit = Program.Main(["--store", fixture.Destination, "restore", fixture.Backup, "--force"]);
        var restoredDatabase = Hash(File.ReadAllBytes(fixture.Destination));
        var restoredCache = Hash(File.ReadAllBytes(fixture.DestinationImage));
        var writes = exit == 0 ? FirstWrites(fixture.Destination) : default;

        Assert.True(exit == 1, JsonSerializer.Serialize(new
        {
            exit, declaredType, schema,
            databaseBefore = Hash(before[fixture.Destination]), databaseAfter = restoredDatabase,
            cacheBefore = Hash(before[fixture.DestinationImage]), cacheAfter = restoredCache,
            firstSave = writes.First, secondSave = writes.Next, storedVersionType = writes.StorageType,
        }));
        foreach (var path in files)
            Assert.Equal(before[path], File.ReadAllBytes(path));
        Assert.Empty(Directory.EnumerateDirectories(Path.GetDirectoryName(fixture.Destination)!, ".lt-restore-*"));
        var error = Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(fixture.Source));
        Assert.Contains("affinity", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("INTEGER", 9)]
    [InlineData("NUMERIC", 7)]
    [InlineData("BLOB", 9)]
    [InlineData("", 9)]
    [InlineData("FLOATING POINT", 9)]
    [InlineData("BLOB REAL", 9)]
    [InlineData("INT TEXT", 9)]
    [InlineData(null, 7)]
    public void Integer_preserving_and_absent_legacy_columns_keep_restore_and_save_behavior(string? declaredType, int schema)
    {
        var fixture = Seed(declaredType, schema);
        var source = File.ReadAllBytes(fixture.Source);
        var manifest = File.ReadAllBytes(fixture.Manifest);
        var sourceImage = File.ReadAllBytes(fixture.SourceImage);
        var unrelated = File.ReadAllBytes(fixture.UnrelatedImage);

        Assert.Equal(0, Program.Main(["--store", fixture.Destination, "restore", fixture.Backup, "--force"]));
        Assert.Equal(source, File.ReadAllBytes(fixture.Destination));
        Assert.Equal(source, File.ReadAllBytes(fixture.Source));
        Assert.Equal(manifest, File.ReadAllBytes(fixture.Manifest));
        Assert.Equal(sourceImage, File.ReadAllBytes(fixture.SourceImage));
        Assert.Equal(sourceImage, File.ReadAllBytes(fixture.DestinationImage));
        Assert.Equal(unrelated, File.ReadAllBytes(fixture.UnrelatedImage));
        Assert.Equal((1L, 2L, "integer"), FirstWrites(fixture.Destination));
        Assert.Equal(source, File.ReadAllBytes(fixture.Source));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
