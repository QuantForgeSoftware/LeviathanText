using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Cli.Tests;

/// <summary>Restore-only closed enum semantics on generated stores; no model/fitting/provider.</summary>
public sealed class RestoreNativeRequiredEnumCommandTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("lt-restore-enums-").FullName;
    static NativeProject Fixture(string suffix) => new()
    {
        Id = new(EntityKind.Collection, suffix), Name = "Generated " + suffix,
        Objects = [new NativeObject { Id = new(EntityKind.PhysicalObject, "generated"), Surfaces = [new NativeSurface
        {
            Id = new(EntityKind.Surface, "generated"), Kind = "page", Captures = [], Regions = [],
            Lines = [new NativeLine { Id = new(EntityKind.Line, "generated"), FrameRef = default, RegionId = default }],
            Revisions = [new TextRevision { Id = new(EntityKind.TranscriptionRevision, "generated"), ScopeId = new(EntityKind.Line, "generated"),
                Layer = TextLayer.L1Diplomatic, Text = "GENERATED", Author = new AgentRef { Id = "generated", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch }],
            Annotations = [new Annotation { Id = new(EntityKind.Annotation, "generated"), Kind = AnnotationKind.Unclear, AnchoredRevisionId = new(EntityKind.TranscriptionRevision, "generated"), Range = new(0, 0) }],
            GeometryEdits = [new GeometryEdit { Id = "generated", Kind = GeometryEditKind.LineGeometry, Author = "generated", At = DateTimeOffset.UnixEpoch }],
            ReviewDecisions = [new ReviewDecision { Id = "generated", LineId = new(EntityKind.Line, "generated"), RevisionId = new(EntityKind.TranscriptionRevision, "generated"),
                Reviewer = "generated", Outcome = ReviewOutcome.Accept, At = DateTimeOffset.UnixEpoch }],
        }] }],
    };
    static string Hash(string p) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(p)));
    static string Composite(string field, bool defined) => (field, defined) switch
    {
        ("layer", false) => "l1Diplomatic, l2Editorial", ("annotation", false) => "morphologicalAnnotation, added",
        ("geometry", false) => "lineSplit, regionOrientation", ("review", false) => "correct, dispute",
        ("layer", true) => "l0RawRecognition, l1Diplomatic", ("annotation", true) => "notYetTranscribed, unclear",
        ("geometry", true) => "lineGeometry, lineAdded", _ => "accept, correct",
    };
    static string Payload(string field, bool defined)
    {
        var doc = JsonNode.Parse(NativeJson.Save(Fixture("incoming")))!;
        var surface = doc["project"]!["objects"]![0]!["surfaces"]![0]!;
        var collection = field switch { "layer" => "revisions", "annotation" => "annotations", "geometry" => "geometryEdits", _ => "reviewDecisions" };
        surface[collection]![0]![field == "layer" ? "layer" : field == "review" ? "outcome" : "kind"] = Composite(field, defined);
        if (field == "review" && defined)
            surface["reviewDecisions"]![0]!["correctedRevisionId"] = "rev-generated";
        doc["project"]!.AsObject().Remove("version");
        return doc.ToJsonString();
    }
    static string ConfidencePayload(string location, string scale)
    {
        var doc = JsonNode.Parse(NativeJson.Save(Fixture("incoming")))!;
        var revision = doc["project"]!["objects"]![0]!["surfaces"]![0]!["revisions"]![0]!;
        revision["text"] = "α😀";
        var confidence = new JsonObject { ["value"] = location == "revision" ? 0.5 : 0.75, ["scale"] = scale };
        if (location == "revision") revision["confidence"] = confidence;
        else
        {
            revision["confidence"] = "none";
            revision["graphemeConfidences"] = new JsonArray(new JsonObject
            {
                ["range"] = new JsonObject { ["start"] = 0, ["end"] = 2 }, ["confidence"] = confidence,
            });
        }
        doc["project"]!.AsObject().Remove("version");
        return doc.ToJsonString();
    }
    static string LayoutPayload(string encoding)
    {
        var doc = JsonNode.Parse(NativeJson.Save(Fixture("incoming")))!;
        var surface = doc["project"]!["objects"]![0]!["surfaces"]![0]!;
        var region = new JsonObject { ["id"] = "reg-generated", ["frameRef"] = null, ["polygon"] = new JsonArray() };
        if (encoding != "omitted") region["layoutSource"] = encoding == "null" ? null : encoding;
        surface["regions"] = new JsonArray(region);
        doc["project"]!.AsObject().Remove("version");
        return doc.ToJsonString();
    }
    static Enum Value(NativeProject p, string field)
    {
        var s = p.Objects[0].Surfaces[0]; return field switch { "layer" => s.Revisions[0].Layer,
            "annotation" => s.Annotations[0].Kind, "geometry" => s.GeometryEdits[0].Kind, _ => s.ReviewDecisions[0].Outcome };
    }
    string Backup(string payload, bool legacy = false)
    {
        var backup = Directory.CreateDirectory(Path.Combine(root, "backup")).FullName; var source = Path.Combine(backup, "store.db");
        if (!legacy) { using var store = new LocalStore(source); store.SaveProject(Fixture("incoming")); }
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = source, Pooling = false }.ToString()))
        {
            connection.Open(); using var cmd = connection.CreateCommand();
            cmd.CommandText = legacy ? $"CREATE TABLE projects(id TEXT PRIMARY KEY,name TEXT NOT NULL,contract_version TEXT NOT NULL,json TEXT NOT NULL); PRAGMA user_version=7; INSERT INTO projects VALUES('col-incoming','Generated incoming','{ContractVersion.Current}',$json)" : "UPDATE projects SET json=$json";
            cmd.Parameters.AddWithValue("$json", payload); cmd.ExecuteNonQuery();
        }
        var images = Directory.CreateDirectory(Path.Combine(backup, "images")).FullName; var image = Path.Combine(images, "same.cache"); File.WriteAllBytes(image, [1, 2, 0, 255]);
        File.WriteAllText(Path.Combine(backup, "backup-manifest.json"), JsonSerializer.Serialize(new { storeChecksum = Hash(source), images = new[] { new { name = "same.cache", sha256 = Hash(image), size = new FileInfo(image).Length } } }));
        return backup;
    }
    [Theory]
    [InlineData("layer")] [InlineData("annotation")] [InlineData("geometry")] [InlineData("review")]
    public void Undefined_required_enum_cannot_replace_checksum_valid_force_target(string field)
    {
        var payload = Payload(field, false); var read = NativeJson.Load(payload); var value = Value(read, field);
        Assert.False(Enum.IsDefined(value.GetType(), value)); // Keep forensic loading compatible.
        var backup = Backup(payload); var source = Path.Combine(backup, "store.db"); var sourceBefore = File.ReadAllBytes(source);
        var live = Directory.CreateDirectory(Path.Combine(root, "live")).FullName; var target = Path.Combine(live, "store.db");
        using (var store = new LocalStore(target)) store.SaveProject(Fixture("keep"));
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName; var image = Path.Combine(cache, "same.cache"); File.WriteAllBytes(image, [9, 8, 0, 128]);
        var unrelated = Path.Combine(cache, "unlisted.cache"); File.WriteAllText(unrelated, "keep");
        var targetBefore = File.ReadAllBytes(target); var imageBefore = File.ReadAllBytes(image); var manifest = Path.Combine(backup, "backup-manifest.json"); var manifestBefore = File.ReadAllBytes(manifest);
        int exit = Program.Main(["--store", target, "restore", backup, "--force"]);
        Assert.True(exit == 1, JsonSerializer.Serialize(new { exit, field, undefinedValue = Convert.ToInt32(value),
            targetBeforeSha = Convert.ToHexStringLower(SHA256.HashData(targetBefore)), targetAfterSha = Hash(target),
            imageBeforeSha = Convert.ToHexStringLower(SHA256.HashData(imageBefore)), imageAfterSha = Hash(image) }));
        Assert.Equal(sourceBefore, File.ReadAllBytes(source)); Assert.Equal(targetBefore, File.ReadAllBytes(target)); Assert.Equal(imageBefore, File.ReadAllBytes(image));
        Assert.Equal(manifestBefore, File.ReadAllBytes(manifest)); Assert.Equal("keep", File.ReadAllText(unrelated)); Assert.Equal(2, Directory.GetFiles(cache).Length);
        Assert.DoesNotContain(Directory.GetDirectories(live), p => Path.GetFileName(p).StartsWith(".lt-restore-", StringComparison.Ordinal));
    }
    [Theory]
    [InlineData("layer", false)] [InlineData("annotation", false)] [InlineData("geometry", false)] [InlineData("review", false)]
    [InlineData("layer", true)] [InlineData("annotation", true)] [InlineData("geometry", true)] [InlineData("review", true)]
    public void Defined_composite_and_genuine_v7_payloads_restore_byte_exactly(string field, bool legacy)
    {
        var payload = Payload(field, true); var value = Value(NativeJson.Load(payload), field); Assert.True(Enum.IsDefined(value.GetType(), value));
        var backup = Backup(payload, legacy); var source = Path.Combine(backup, "store.db"); var bytes = File.ReadAllBytes(source); var target = Path.Combine(root, "restored", "store.db");
        Assert.Equal(0, Program.Main(["--store", target, "restore", backup]));
        Assert.Equal(bytes, File.ReadAllBytes(source)); Assert.Equal(bytes, File.ReadAllBytes(target));
        // Verification/publication do not migrate v7 or reserialize the comma-name payload.
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open(); using var cmd = connection.CreateCommand(); cmd.CommandText = "SELECT json FROM projects"; Assert.Equal(payload, (string)cmd.ExecuteScalar()!);
        cmd.CommandText = "PRAGMA user_version"; Assert.Equal(legacy ? 7L : LocalStore.SchemaVersion, (long)cmd.ExecuteScalar()!);
    }
    [Theory]
    [InlineData("revision")] [InlineData("span")]
    public void Undefined_confidence_scale_cannot_replace_checksum_valid_force_target(string location)
    {
        var payload = ConfidencePayload(location, "calibrated, annotatorUncertainty");
        var revision = NativeJson.Load(payload).Objects[0].Surfaces[0].Revisions[0];
        var confidence = location == "revision" ? revision.Confidence : revision.GraphemeConfidences[0].Confidence;
        Assert.False(Enum.IsDefined(confidence.Scale));
        var backup = Backup(payload); var source = Path.Combine(backup, "store.db"); var sourceBefore = File.ReadAllBytes(source);
        var live = Directory.CreateDirectory(Path.Combine(root, "live")).FullName; var target = Path.Combine(live, "store.db");
        using (var store = new LocalStore(target)) store.SaveProject(Fixture("keep"));
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName; var image = Path.Combine(cache, "same.cache"); File.WriteAllBytes(image, [9, 8, 0, 128]);
        var unrelated = Path.Combine(cache, "unlisted.cache"); File.WriteAllText(unrelated, "keep");
        var targetBefore = File.ReadAllBytes(target); var imageBefore = File.ReadAllBytes(image);
        var manifest = Path.Combine(backup, "backup-manifest.json"); var manifestBefore = File.ReadAllBytes(manifest);
        var backupImage = Path.Combine(backup, "images", "same.cache"); var backupImageBefore = File.ReadAllBytes(backupImage);
        var exit = Program.Main(["--store", target, "restore", backup, "--force"]);
        Assert.Equal(1, exit);
        Assert.Equal(sourceBefore, File.ReadAllBytes(source)); Assert.Equal(targetBefore, File.ReadAllBytes(target));
        Assert.Equal(imageBefore, File.ReadAllBytes(image)); Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
        Assert.Equal(backupImageBefore, File.ReadAllBytes(backupImage)); Assert.Equal("keep", File.ReadAllText(unrelated));
        Assert.Equal(2, Directory.GetFiles(cache).Length);
        Assert.DoesNotContain(Directory.GetDirectories(live), path => Path.GetFileName(path).StartsWith(".lt-restore-", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("revision", false)] [InlineData("revision", true)]
    [InlineData("span", false)] [InlineData("span", true)]
    public void Defined_confidence_composites_restore_byte_exactly(string location, bool legacy)
    {
        var payload = ConfidencePayload(location, "rawModelProbability, calibrated");
        var revision = NativeJson.Load(payload).Objects[0].Surfaces[0].Revisions[0];
        var confidence = location == "revision" ? revision.Confidence : revision.GraphemeConfidences[0].Confidence;
        Assert.Equal(ConfidenceScale.Calibrated, confidence.Scale);
        var backup = Backup(payload, legacy); var source = Path.Combine(backup, "store.db"); var bytes = File.ReadAllBytes(source);
        var target = Path.Combine(root, "restored", "store.db");
        Assert.Equal(0, Program.Main(["--store", target, "restore", backup]));
        Assert.Equal(bytes, File.ReadAllBytes(source)); Assert.Equal(bytes, File.ReadAllBytes(target));
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "SELECT json FROM projects"; Assert.Equal(payload, (string)command.ExecuteScalar()!);
        command.CommandText = "PRAGMA user_version"; Assert.Equal(legacy ? 7L : LocalStore.SchemaVersion, (long)command.ExecuteScalar()!);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Undefined_region_layout_source_cannot_replace_checksum_valid_force_target(bool legacy)
    {
        var payload = LayoutPayload("manual, imported");
        var source = NativeJson.Load(payload).Objects[0].Surfaces[0].Regions[0].LayoutSource;
        Assert.False(Enum.IsDefined(source!.Value));
        var backup = Backup(payload, legacy); var sourcePath = Path.Combine(backup, "store.db"); var sourceBefore = File.ReadAllBytes(sourcePath);
        var live = Directory.CreateDirectory(Path.Combine(root, "live")).FullName; var target = Path.Combine(live, "store.db");
        using (var store = new LocalStore(target)) store.SaveProject(Fixture("keep"));
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName; var image = Path.Combine(cache, "same.cache"); File.WriteAllBytes(image, [9, 8, 0, 128]);
        var unrelated = Path.Combine(cache, "unlisted.cache"); File.WriteAllText(unrelated, "keep");
        var targetBefore = File.ReadAllBytes(target); var imageBefore = File.ReadAllBytes(image);
        var manifest = Path.Combine(backup, "backup-manifest.json"); var manifestBefore = File.ReadAllBytes(manifest);
        var backupImage = Path.Combine(backup, "images", "same.cache"); var backupImageBefore = File.ReadAllBytes(backupImage);
        var exit = Program.Main(["--store", target, "restore", backup, "--force"]);
        Assert.Equal(1, exit);
        Assert.Equal(sourceBefore, File.ReadAllBytes(sourcePath)); Assert.Equal(targetBefore, File.ReadAllBytes(target));
        Assert.Equal(imageBefore, File.ReadAllBytes(image)); Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
        Assert.Equal(backupImageBefore, File.ReadAllBytes(backupImage)); Assert.Equal("keep", File.ReadAllText(unrelated));
        Assert.Equal(2, Directory.GetFiles(cache).Length);
        Assert.DoesNotContain(Directory.GetDirectories(live), path => Path.GetFileName(path).StartsWith(".lt-restore-", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("null", false)] [InlineData("omitted", false)]
    [InlineData("automatic", false)] [InlineData("manual", false)] [InlineData("imported", false)]
    [InlineData("automatic, imported", false)] [InlineData("automatic, imported", true)]
    public void Defined_or_absent_region_layout_source_restores_byte_exactly(string encoding, bool legacy)
    {
        var payload = LayoutPayload(encoding);
        var backup = Backup(payload, legacy); var source = Path.Combine(backup, "store.db"); var bytes = File.ReadAllBytes(source);
        var target = Path.Combine(root, "restored", "store.db");
        Assert.Equal(0, Program.Main(["--store", target, "restore", backup]));
        Assert.Equal(bytes, File.ReadAllBytes(source)); Assert.Equal(bytes, File.ReadAllBytes(target));
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "SELECT json FROM projects"; Assert.Equal(payload, (string)command.ExecuteScalar()!);
        command.CommandText = "PRAGMA user_version"; Assert.Equal(legacy ? 7L : LocalStore.SchemaVersion, (long)command.ExecuteScalar()!);
    }

    public void Dispose() => Directory.Delete(root, recursive: true);
}
