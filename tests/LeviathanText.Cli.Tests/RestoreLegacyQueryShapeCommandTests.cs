using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreLegacyQueryShapeCommandTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("lt-restore-legacy-").FullName;
    static string Hash(string file) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)));
    [Theory]
    [InlineData("jobs")] [InlineData("users")] [InlineData("auth_audit")] [InlineData("project_members")]
    [InlineData("runs")] [InlineData("presence")] [InlineData("invites")] [InlineData("edit_sessions")]
    public void Invalid_existing_legacy_table_preserves_force_destination_and_cache(string table)
    {
        var backup = Directory.CreateDirectory(Path.Combine(root, "backup")).FullName;
        var source = Path.Combine(backup, "store.db");
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = source, Pooling = false }.ToString()))
        {
            connection.Open(); using var command = connection.CreateCommand();
            command.CommandText = $"CREATE TABLE projects(id TEXT PRIMARY KEY,name TEXT NOT NULL,contract_version TEXT NOT NULL,json TEXT NOT NULL); CREATE TABLE {table}(broken TEXT); PRAGMA user_version=7";
            command.ExecuteNonQuery();
        }
        var sourceCache = Directory.CreateDirectory(Path.Combine(backup, "images")).FullName;
        var sourceImage = Path.Combine(sourceCache, "generated.cache"); File.WriteAllBytes(sourceImage, [0, 128, 255]);
        var manifest = Path.Combine(backup, "backup-manifest.json");
        File.WriteAllText(manifest, JsonSerializer.Serialize(new { storeChecksum = Hash(source), images = new[] {
            new { name = "generated.cache", sha256 = Hash(sourceImage), size = new FileInfo(sourceImage).Length } } }));
        var live = Directory.CreateDirectory(Path.Combine(root, "live")).FullName; var destination = Path.Combine(live, "store.db");
        using (var store = new LocalStore(destination)) store.SaveProject(new NativeProject { Id = new(EntityKind.Collection, "keep"), Name = "Keep generated", Objects = [] });
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName;
        var destinationImage = Path.Combine(cache, "generated.cache"); File.WriteAllBytes(destinationImage, [7, 0, 8]);
        var unrelated = Path.Combine(cache, "unrelated.cache"); File.WriteAllText(unrelated, "generated unrelated");
        var files = new[] { source, manifest, sourceImage, destination, destinationImage, unrelated };
        var before = files.ToDictionary(file => file, File.ReadAllBytes);
        Assert.Equal(1, Program.Main(["--store", destination, "restore", backup, "--force"]));
        foreach (var file in files) Assert.Equal(before[file], File.ReadAllBytes(file));
        Assert.Equal(2, Directory.GetFiles(cache).Length);
        Assert.DoesNotContain(Directory.GetDirectories(live), directory => Path.GetFileName(directory).StartsWith(".lt-restore-", StringComparison.Ordinal));
        using var preserved = LocalStore.OpenExisting(destination, readOnly: true);
        Assert.Equal("Keep generated", Assert.Single(preserved.ListProjects()).Name);
    }
    public void Dispose() => Directory.Delete(root, recursive: true);
}
