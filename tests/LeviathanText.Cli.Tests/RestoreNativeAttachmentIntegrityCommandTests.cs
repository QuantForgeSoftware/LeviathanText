using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Cli.Tests;

/// <summary>Exact retained-source checksums through actual restore; generated stores only.</summary>
public sealed class RestoreNativeAttachmentIntegrityCommandTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("lt-restore-attachment-").FullName;
    static string Digest(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
    static NativeProject Project(string suffix, string content, string checksum) => new()
    {
        Id = new(EntityKind.Collection, suffix), Name = "Generated " + suffix,
        Objects = [new NativeObject
        {
            Id = new(EntityKind.PhysicalObject, "generated"), Surfaces = [],
            Attachments = [new NativeAttachment { Id = "source", Name = "source.xml", MediaType = "application/xml",
                Content = content, Sha256 = checksum, Role = "original-tei-markup" }],
        }],
    };
    string Backup(string content, string checksum, bool legacy)
    {
        var backup = Directory.CreateDirectory(Path.Combine(root, "backup")).FullName;
        var file = Path.Combine(backup, "store.db"); var project = Project("incoming", content, checksum);
        if (!legacy) { using var store = new LocalStore(file); store.SaveProject(project); }
        else
        {
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString());
            connection.Open(); using var command = connection.CreateCommand();
            command.CommandText = $"CREATE TABLE projects(id TEXT PRIMARY KEY,name TEXT NOT NULL,contract_version TEXT NOT NULL,json TEXT NOT NULL); PRAGMA user_version=7; INSERT INTO projects VALUES('col-incoming','Generated incoming','{ContractVersion.Current}',$json)";
            command.Parameters.AddWithValue("$json", NativeJson.Save(project)); command.ExecuteNonQuery();
        }
        var images = Directory.CreateDirectory(Path.Combine(backup, "images")).FullName;
        var image = Path.Combine(images, "same.cache"); File.WriteAllBytes(image, [1, 2, 0, 255]);
        File.WriteAllText(Path.Combine(backup, "backup-manifest.json"), JsonSerializer.Serialize(new
        {
            storeChecksum = Hash(file), images = new[] { new { name = "same.cache", sha256 = Hash(image), size = new FileInfo(image).Length } },
        }));
        return backup;
    }
    static (string Content, string Digest) Mismatch(string kind) => kind switch
    {
        "content" => ("<ab>ἄλφα corrupted</ab>", Digest("<ab>ἄλφα</ab>")),
        "digest" => ("<ab>ἄλφα</ab>", new string('0', 64)),
        "bom" => ("\uFEFF<ab>ἄλφα</ab>", Digest("<ab>ἄλφα</ab>")),
        "newline" => ("<ab>ἄλφα\r\nβῆτα</ab>", Digest("<ab>ἄλφα\nβῆτα</ab>")),
        _ => ("<ab>α\u0313\u0301</ab>", Digest("<ab>ἄ</ab>").ToUpperInvariant()),
    };
    [Theory]
    [InlineData("content", false)] [InlineData("digest", false)] [InlineData("bom", false)] [InlineData("newline", false)] [InlineData("normalization", false)]
    [InlineData("content", true)] [InlineData("digest", true)] [InlineData("bom", true)] [InlineData("newline", true)] [InlineData("normalization", true)]
    public void Claimed_complete_checksum_mismatch_cannot_replace_force_target_or_cache(string kind, bool legacy)
    {
        var mismatch = Mismatch(kind); var payload = NativeJson.Save(Project("incoming", mismatch.Content, mismatch.Digest));
        Assert.Equal(mismatch.Content, NativeJson.Load(payload).Objects[0].Attachments[0].Content); // Forensic loading unchanged.
        var backup = Backup(mismatch.Content, mismatch.Digest, legacy); var source = Path.Combine(backup, "store.db");
        var live = Directory.CreateDirectory(Path.Combine(root, "live")).FullName; var target = Path.Combine(live, "store.db");
        using (var store = new LocalStore(target)) store.SaveProject(Project("keep", "KEEP", Digest("KEEP")));
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName;
        var image = Path.Combine(cache, "same.cache"); File.WriteAllBytes(image, [9, 8, 0, 128]);
        var unrelated = Path.Combine(cache, "unrelated.cache"); File.WriteAllText(unrelated, "keep");
        var manifest = Path.Combine(backup, "backup-manifest.json");
        var sourceBefore = File.ReadAllBytes(source); var manifestBefore = File.ReadAllBytes(manifest);
        var targetBefore = File.ReadAllBytes(target); var imageBefore = File.ReadAllBytes(image);
        int exit = Program.Main(["--store", target, "restore", backup, "--force"]);
        Assert.True(exit == 1, JsonSerializer.Serialize(new { exit, kind, legacy,
            targetBeforeSha = Convert.ToHexStringLower(SHA256.HashData(targetBefore)), targetAfterSha = Hash(target),
            imageBeforeSha = Convert.ToHexStringLower(SHA256.HashData(imageBefore)), imageAfterSha = Hash(image) }));
        Assert.Equal(sourceBefore, File.ReadAllBytes(source)); Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
        Assert.Equal(targetBefore, File.ReadAllBytes(target)); Assert.Equal(imageBefore, File.ReadAllBytes(image));
        Assert.Equal("keep", File.ReadAllText(unrelated)); Assert.Equal(2, Directory.GetFiles(cache).Length);
        Assert.DoesNotContain(Directory.GetDirectories(live), p => Path.GetFileName(p).StartsWith(".lt-restore-", StringComparison.Ordinal));
    }
    static (string Content, string Digest) Valid(string kind)
    {
        string text = kind switch
        {
            "short1023" => new string('a', 1023), "short1024" => new string('a', 1024),
            "long1025" => new string('a', 1025), "large" => new string('α', 524288),
            "empty" => "", "polytonic-upperhex" => "<ab>ἄλφα καὶ βῆτα</ab>",
            "bom-newline" => "\uFEFF <ab>ἄλφα\r\nβῆτα</ab>\n ", "nfd" => "<ab>α\u0313\u0301</ab>",
            "astral-boundary" => new string('α', 1023) + "𐅃" + new string('β', 1024),
            _ => "GENERATED legacy source",
        };
        string checksum = kind switch
        {
            "legacy-empty" => "", "legacy-label" => "unavailable", "legacy-nonhex64" => new string('z', 64),
            "polytonic-upperhex" => Digest(text).ToUpperInvariant(), _ => Digest(text),
        };
        return (text, checksum);
    }
    [Theory]
    [InlineData("empty", false)] [InlineData("polytonic-upperhex", false)] [InlineData("bom-newline", false)] [InlineData("nfd", false)]
    [InlineData("astral-boundary", false)] [InlineData("legacy-empty", false)] [InlineData("legacy-label", false)] [InlineData("legacy-nonhex64", false)]
    [InlineData("empty", true)] [InlineData("polytonic-upperhex", true)] [InlineData("bom-newline", true)] [InlineData("nfd", true)]
    [InlineData("astral-boundary", true)] [InlineData("legacy-empty", true)] [InlineData("legacy-label", true)] [InlineData("legacy-nonhex64", true)]
    [InlineData("short1023", false)] [InlineData("short1024", false)] [InlineData("long1025", false)] [InlineData("large", false)]
    [InlineData("short1023", true)] [InlineData("short1024", true)] [InlineData("long1025", true)] [InlineData("large", true)]
    public void Exact_known_and_unavailable_legacy_attachments_restore_without_rewriting(string kind, bool legacy)
    {
        var valid = Valid(kind); var backup = Backup(valid.Content, valid.Digest, legacy);
        var source = Path.Combine(backup, "store.db"); var bytes = File.ReadAllBytes(source);
        var target = Path.Combine(root, "restored", "store.db");
        Assert.Equal(0, Program.Main(["--store", target, "restore", backup]));
        Assert.Equal(bytes, File.ReadAllBytes(source)); Assert.Equal(bytes, File.ReadAllBytes(target));
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "SELECT json FROM projects";
        var project = NativeJson.Load((string)command.ExecuteScalar()!); var attachment = project.Objects[0].Attachments[0];
        Assert.Equal(valid.Content, attachment.Content); Assert.Equal(valid.Digest, attachment.Sha256);
        command.CommandText = "PRAGMA user_version"; Assert.Equal(legacy ? 7L : LocalStore.SchemaVersion, (long)command.ExecuteScalar()!);
    }
    [Fact]
    public void Required_null_content_precedes_hashing_and_cannot_replace_target_or_cache()
    {
        var backup = Backup("valid", Digest("valid"), legacy: false);
        string source = Path.Combine(backup, "store.db");
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = source, Pooling = false }.ToString()))
        {
            connection.Open(); using var command = connection.CreateCommand();
            command.CommandText = "SELECT json FROM projects";
            var document = JsonNode.Parse((string)command.ExecuteScalar()!)!;
            document["project"]!["objects"]![0]!["attachments"]![0]!["content"] = null;
            string payload = document.ToJsonString();
            Assert.Null(NativeJson.Load(payload).Objects[0].Attachments[0].Content);
            command.CommandText = "UPDATE projects SET json=$json"; command.Parameters.AddWithValue("$json", payload);
            Assert.Equal(1, command.ExecuteNonQuery());
        }
        string manifest = Path.Combine(backup, "backup-manifest.json");
        var manifestDocument = JsonNode.Parse(File.ReadAllText(manifest))!; manifestDocument["storeChecksum"] = Hash(source);
        File.WriteAllText(manifest, manifestDocument.ToJsonString());
        byte[] sourceBefore = File.ReadAllBytes(source), manifestBefore = File.ReadAllBytes(manifest);
        var error = Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(source));
        Assert.Equal("Backup native project contains a null required value.", error.Message);
        var live = Directory.CreateDirectory(Path.Combine(root, "live")).FullName; string target = Path.Combine(live, "store.db");
        using (var store = new LocalStore(target)) store.SaveProject(Project("keep", "KEEP", Digest("KEEP")));
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName;
        string image = Path.Combine(cache, "same.cache"); File.WriteAllBytes(image, [9, 8, 0, 128]);
        byte[] targetBefore = File.ReadAllBytes(target), imageBefore = File.ReadAllBytes(image);
        Assert.Equal(1, Program.Main(["--store", target, "restore", backup, "--force"]));
        Assert.Equal(sourceBefore, File.ReadAllBytes(source)); Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
        Assert.Equal(targetBefore, File.ReadAllBytes(target)); Assert.Equal(imageBefore, File.ReadAllBytes(image));
        Assert.Single(Directory.GetFiles(cache));
        Assert.DoesNotContain(Directory.GetDirectories(live), path => Path.GetFileName(path).StartsWith(".lt-restore-", StringComparison.Ordinal));
    }
    public void Dispose() => Directory.Delete(root, recursive: true);
}
