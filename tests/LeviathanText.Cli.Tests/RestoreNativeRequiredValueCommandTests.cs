using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Cli.Tests;

/// <summary>Checksum-valid generated force-restore preservation; no image/model/fitting access.</summary>
public sealed class RestoreNativeRequiredValueCommandTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("lt-restore-required-").FullName;
    static NativeProject Project(string suffix) => new()
    {
        Id = new(EntityKind.Collection, suffix), Name = "Generated " + suffix,
        Objects = [new NativeObject { Id = new(EntityKind.PhysicalObject, "generated"),
            Fragments = [new NativeFragment { Id = new(EntityKind.Fragment, "generated"), SurfaceIds = [new(EntityKind.Surface, "generated")] }],
            Surfaces = [new NativeSurface { Id = new(EntityKind.Surface, "generated"), Kind = "page",
                Captures = [new NativeCapture { Id = new(EntityKind.Capture, "generated"), ImageLocation = "", Frame = new CoordinateFrame
                { ImageRef = new(EntityKind.Capture, "generated"), ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "generated" } } }],
                Regions = [], Lines = [new NativeLine { Id = new(EntityKind.Line, "generated"), FrameRef = default, RegionId = default }],
                Revisions = [new TextRevision { Id = new(EntityKind.TranscriptionRevision, "generated"), ScopeId = new(EntityKind.Line, "generated"),
                    Layer = TextLayer.L1Diplomatic, Text = "GENERATED", CreatedAt = DateTimeOffset.UnixEpoch, Author = new AgentRef { Id = "generated", IsModel = false } }],
            }] }],
    };
    static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
    static string CapturePayload(string width, string height)
    {
        var document = JsonNode.Parse(NativeJson.Save(Project("incoming")))!;
        var capture = document["project"]!["objects"]![0]!["surfaces"]![0]!["captures"]![0]!.AsObject();
        if (width == "omitted") capture.Remove("widthPx"); else capture["widthPx"] = width == "null" ? null : int.Parse(width);
        if (height == "omitted") capture.Remove("heightPx"); else capture["heightPx"] = height == "null" ? null : int.Parse(height);
        return document.ToJsonString();
    }
    static string ReadingOrderPayload(string encoding)
    {
        var document = JsonNode.Parse(NativeJson.Save(Project("incoming")))!;
        var surface = document["project"]!["objects"]![0]!["surfaces"]![0]!;
        var region = new JsonObject { ["id"] = "reg-generated", ["frameRef"] = null, ["polygon"] = new JsonArray() };
        if (encoding != "omitted") region["readingOrderIndex"] = encoding == "null" ? null : int.Parse(encoding);
        surface["regions"] = new JsonArray(region);
        return document.ToJsonString();
    }
    static string TrackPayload(string encoding)
    {
        var document = JsonNode.Parse(NativeJson.Save(Project("incoming")))!;
        var obj = document["project"]!["objects"]![0]!.AsObject();
        if (encoding == "omitted") obj.Remove("track");
        else obj["track"] = encoding == "null" ? null : encoding;
        return document.ToJsonString();
    }
    static string AnnotationVocabularyPayload(string field, string encoding)
    {
        var document = JsonNode.Parse(NativeJson.Save(Project("incoming")))!;
        var surface = document["project"]!["objects"]![0]!["surfaces"]![0]!;
        var annotation = new JsonObject
        {
            ["id"] = "ann-generated", ["kind"] = "unclear", ["anchoredRevisionId"] = "rev-generated",
            ["range"] = new JsonObject { ["start"] = 0, ["end"] = 0 },
        };
        var property = field == "gap" ? "gapExtent" : "orderBasis";
        if (encoding != "omitted") annotation[property] = encoding == "null" ? null : encoding;
        surface["annotations"] = new JsonArray(annotation);
        return document.ToJsonString();
    }
    string Backup(string payload, bool legacy = false)
    {
        var backup = Directory.CreateDirectory(Path.Combine(root, "backup")).FullName; var source = Path.Combine(backup, "store.db");
        if (!legacy) { using var store = new LocalStore(source); store.SaveProject(Project("incoming")); }
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = source, Pooling = false }.ToString()))
        {
            connection.Open(); using var command = connection.CreateCommand();
            command.CommandText = legacy ? $"CREATE TABLE projects(id TEXT PRIMARY KEY,name TEXT NOT NULL,contract_version TEXT NOT NULL,json TEXT NOT NULL); PRAGMA user_version=7; INSERT INTO projects VALUES('col-incoming','Generated incoming','{ContractVersion.Current}',$json)" : "UPDATE projects SET json=$json";
            command.Parameters.AddWithValue("$json", payload); command.ExecuteNonQuery();
        }
        var images = Directory.CreateDirectory(Path.Combine(backup, "images")).FullName; var image = Path.Combine(images, "same.cache"); File.WriteAllBytes(image, [0, 255, 1, 128]);
        File.WriteAllText(Path.Combine(backup, "backup-manifest.json"), JsonSerializer.Serialize(new { storeChecksum = Hash(source),
            images = new[] { new { name = "same.cache", sha256 = Hash(image), size = new FileInfo(image).Length } } }));
        return backup;
    }
    [Theory]
    [InlineData("null-name")]
    [InlineData("null-frame")]
    [InlineData("null-checksum-digest")]
    [InlineData("null-text")]
    [InlineData("null-author")]
    [InlineData("wrong-line-kind")]
    [InlineData("wrong-fragment-reference-kind")]
    [InlineData("wrong-revision-scope-kind")]
    public void Semantically_invalid_required_values_cannot_replace_force_target_or_cache(string change)
    {
        var backup = Path.Combine(root, "backup"); Directory.CreateDirectory(backup); var source = Path.Combine(backup, "store.db");
        using (var store = new LocalStore(source)) store.SaveProject(Project("incoming"));
        var document = JsonNode.Parse(NativeJson.Save(Project("incoming")))!; var project = document["project"]!;
        var surface = project["objects"]![0]!["surfaces"]![0]!;
        switch (change)
        {
            case "null-name": project["name"] = null; break;
            case "null-frame": surface["captures"]![0]!["frame"] = null; break;
            case "null-checksum-digest": surface["captures"]![0]!["frame"]!["imageChecksum"]!["digest"] = null; break;
            case "null-text": surface["revisions"]![0]!["text"] = null; break;
            case "null-author": surface["revisions"]![0]!["author"] = null; break;
            case "wrong-line-kind": surface["lines"]![0]!["id"] = "surf-wrong"; break;
            case "wrong-fragment-reference-kind": project["objects"]![0]!["fragments"]![0]!["surfaceIds"]![0] = "ln-wrong"; break;
            case "wrong-revision-scope-kind": surface["revisions"]![0]!["scopeId"] = "cap-wrong"; break;
        }
        Assert.NotNull(NativeJson.Load(document.ToJsonString()));
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = source, Pooling = false }.ToString()))
        { connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "UPDATE projects SET json=$json";
          command.Parameters.AddWithValue("$json", document.ToJsonString()); command.ExecuteNonQuery(); }
        var backupImages = Directory.CreateDirectory(Path.Combine(backup, "images")).FullName;
        var backupImage = Path.Combine(backupImages, "same.cache"); File.WriteAllBytes(backupImage, [0, 255, 1, 128]);
        var manifest = Path.Combine(backup, "backup-manifest.json");
        File.WriteAllText(manifest, JsonSerializer.Serialize(new { storeChecksum = Hash(source),
            images = new[] { new { name = "same.cache", sha256 = Hash(backupImage), size = new FileInfo(backupImage).Length } } }));
        var live = Directory.CreateDirectory(Path.Combine(root, "live")).FullName; var destination = Path.Combine(live, "store.db");
        using (var store = new LocalStore(destination)) store.SaveProject(Project("keep"));
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName;
        var cacheImage = Path.Combine(cache, "same.cache"); File.WriteAllBytes(cacheImage, [7, 8, 0, 255]);
        var unrelated = Path.Combine(cache, "unrelated.cache"); File.WriteAllText(unrelated, "unrelated");
        var sourceBefore = File.ReadAllBytes(source); var targetBefore = File.ReadAllBytes(destination);
        var imageBefore = File.ReadAllBytes(cacheImage); var manifestBefore = File.ReadAllBytes(manifest);
        var exit = Program.Main(["--store", destination, "restore", backup, "--force"]);
        Assert.True(exit == 1, JsonSerializer.Serialize(new { exit, source = Hash(source),
            beforeTarget = Convert.ToHexStringLower(SHA256.HashData(targetBefore)), afterTarget = Hash(destination),
            beforeImage = Convert.ToHexStringLower(SHA256.HashData(imageBefore)), afterImage = Hash(cacheImage) }));
        Assert.Equal(sourceBefore, File.ReadAllBytes(source)); Assert.Equal(targetBefore, File.ReadAllBytes(destination));
        Assert.Equal(imageBefore, File.ReadAllBytes(cacheImage)); Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
        Assert.Equal("unrelated", File.ReadAllText(unrelated)); Assert.Equal(2, Directory.GetFiles(cache).Length);
        Assert.DoesNotContain(Directory.GetDirectories(live), path => Path.GetFileName(path).StartsWith(".lt-restore-", StringComparison.Ordinal));
    }
    [Theory]
    [InlineData("estimated-missing", false)]
    [InlineData("estimated-zero", true)]
    [InlineData("estimated-two", true)]
    [InlineData("known-missing", true)]
    [InlineData("unknown-missing", true)]
    [InlineData("omitted-missing", true)]
    [InlineData("other-kind-estimated-missing", true)]
    public void Force_restore_preserves_conditional_estimated_gap_requirements(string scenario, bool accepted)
    {
        var caseRoot = Directory.CreateDirectory(Path.Combine(root, scenario)).FullName;
        var backup = Directory.CreateDirectory(Path.Combine(caseRoot, "backup")).FullName;
        var live = Directory.CreateDirectory(Path.Combine(caseRoot, "live")).FullName;
        var source = Path.Combine(backup, "store.db");
        var destination = Path.Combine(live, "store.db");
        var incoming = Project("incoming");
        var obj = incoming.Objects[0];
        var surface = obj.Surfaces[0];
        var annotation = new Annotation
        {
            Id = new(EntityKind.Annotation, "generated"), AnchoredRevisionId = surface.Revisions[0].Id,
            Kind = scenario == "other-kind-estimated-missing" ? AnnotationKind.Unclear : AnnotationKind.Lost,
            Range = new ScalarRange(0, 0),
            GapExtent = scenario switch
            {
                "estimated-missing" or "estimated-zero" or "estimated-two" or "other-kind-estimated-missing" => GapExtent.Estimated,
                "known-missing" => GapExtent.Known,
                "unknown-missing" => GapExtent.Unknown,
                _ => null,
            },
            EstimatedScalarCount = scenario == "estimated-zero" ? 0 : scenario == "estimated-two" ? 2 : null,
        };
        incoming = incoming with { Objects = [obj with { Surfaces = [surface with { Annotations = [annotation] }] }] };
        using (var store = new LocalStore(source)) store.SaveProject(incoming);
        using (var store = new LocalStore(destination)) store.SaveProject(Project("keep"));
        var backupImages = Directory.CreateDirectory(Path.Combine(backup, "images")).FullName;
        var backupImage = Path.Combine(backupImages, "same.cache"); File.WriteAllBytes(backupImage, [0, 255, 1, 128]);
        var manifest = Path.Combine(backup, "backup-manifest.json");
        File.WriteAllText(manifest, JsonSerializer.Serialize(new { storeChecksum = Hash(source),
            images = new[] { new { name = "same.cache", sha256 = Hash(backupImage), size = new FileInfo(backupImage).Length } } }));
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName;
        var cacheImage = Path.Combine(cache, "same.cache"); File.WriteAllBytes(cacheImage, [7, 8, 0, 255]);
        var sourceBefore = File.ReadAllBytes(source); var targetBefore = File.ReadAllBytes(destination);
        var backupImageBefore = File.ReadAllBytes(backupImage); var cacheImageBefore = File.ReadAllBytes(cacheImage);
        var manifestBefore = File.ReadAllBytes(manifest);

        var exit = Program.Main(["--store", destination, "restore", backup, "--force"]);

        Assert.Equal(sourceBefore, File.ReadAllBytes(source)); Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
        Assert.Equal(backupImageBefore, File.ReadAllBytes(backupImage));
        Assert.Equal(accepted ? sourceBefore : targetBefore, File.ReadAllBytes(destination));
        Assert.Equal(accepted ? backupImageBefore : cacheImageBefore, File.ReadAllBytes(cacheImage));
        Assert.Equal(accepted ? 0 : 1, exit);
        Assert.Single(Directory.GetDirectories(live));
    }

    [Theory]
    [InlineData("alternative-null", false)]
    [InlineData("alternative-empty", true)]
    [InlineData("alternative-whitespace", true)]
    [InlineData("alternative-text", true)]
    [InlineData("other-null", true)]
    [InlineData("sequence-negative", false)]
    [InlineData("sequence-zero-group", true)]
    [InlineData("sequence-max-group", true)]
    [InlineData("sequence-index-null-group", false)]
    [InlineData("sequence-group-no-index", true)]
    [InlineData("sequence-no-order-basis", true)]
    [InlineData("sequence-inferred", true)]
    public void Force_restore_preserves_conditional_alternative_and_sequence_values(string scenario, bool accepted)
    {
        var caseRoot = Directory.CreateDirectory(Path.Combine(root, scenario)).FullName;
        var backup = Directory.CreateDirectory(Path.Combine(caseRoot, "backup")).FullName;
        var live = Directory.CreateDirectory(Path.Combine(caseRoot, "live")).FullName;
        var source = Path.Combine(backup, "store.db");
        var destination = Path.Combine(live, "store.db");
        var incoming = Project("incoming");
        var obj = incoming.Objects[0];
        var surface = obj.Surfaces[0];
        var annotation = new Annotation
        {
            Id = new(EntityKind.Annotation, "generated"), AnchoredRevisionId = surface.Revisions[0].Id,
            Kind = scenario.StartsWith("alternative-", StringComparison.Ordinal) ? AnnotationKind.AlternativeReading
                : scenario.StartsWith("sequence-", StringComparison.Ordinal) ? AnnotationKind.CorrectionSequence : AnnotationKind.Unclear,
            Range = new ScalarRange(0, 0),
            AlternativeText = scenario switch
            {
                "alternative-null" or "other-null" => null,
                "alternative-empty" => "",
                "alternative-whitespace" => " ",
                "alternative-text" => "generated alternative",
                _ => null,
            },
            SequenceId = scenario is "sequence-zero-group" or "sequence-max-group" or "sequence-no-order-basis" or "sequence-inferred"
                ? "generated-sequence" : scenario == "sequence-group-no-index" ? "group-without-index" : null,
            SequenceIndex = scenario switch
            {
                "sequence-negative" => -1,
                "sequence-zero-group" or "sequence-index-null-group" or "sequence-no-order-basis" or "sequence-inferred" => 0,
                "sequence-max-group" => int.MaxValue,
                _ => null,
            },
            OrderBasis = scenario == "sequence-inferred" ? AnnotationOrderBasis.Inferred : null,
        };
        incoming = incoming with { Objects = [obj with { Surfaces = [surface with { Annotations = [annotation] }] }] };
        using (var store = new LocalStore(source)) store.SaveProject(incoming);
        using (var store = new LocalStore(destination)) store.SaveProject(Project("keep"));
        var backupImages = Directory.CreateDirectory(Path.Combine(backup, "images")).FullName;
        var backupImage = Path.Combine(backupImages, "same.cache"); File.WriteAllBytes(backupImage, [0, 255, 1, 128]);
        var manifest = Path.Combine(backup, "backup-manifest.json");
        File.WriteAllText(manifest, JsonSerializer.Serialize(new { storeChecksum = Hash(source),
            images = new[] { new { name = "same.cache", sha256 = Hash(backupImage), size = new FileInfo(backupImage).Length } } }));
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName;
        var cacheImage = Path.Combine(cache, "same.cache"); File.WriteAllBytes(cacheImage, [7, 8, 0, 255]);
        var sourceBefore = File.ReadAllBytes(source); var targetBefore = File.ReadAllBytes(destination);
        var backupImageBefore = File.ReadAllBytes(backupImage); var cacheImageBefore = File.ReadAllBytes(cacheImage);
        var manifestBefore = File.ReadAllBytes(manifest);

        var exit = Program.Main(["--store", destination, "restore", backup, "--force"]);

        Assert.Equal(sourceBefore, File.ReadAllBytes(source)); Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
        Assert.Equal(backupImageBefore, File.ReadAllBytes(backupImage));
        Assert.Equal(accepted ? sourceBefore : targetBefore, File.ReadAllBytes(destination));
        Assert.Equal(accepted ? backupImageBefore : cacheImageBefore, File.ReadAllBytes(cacheImage));
        Assert.Equal(accepted ? 0 : 1, exit);
        Assert.Single(Directory.GetDirectories(live));
    }

    [Theory]
    [InlineData("accept-null", true)]
    [InlineData("dispute-null", true)]
    [InlineData("dispute-present", true)]
    [InlineData("correct-null", false)]
    [InlineData("correct-omitted", false)]
    [InlineData("correct-unresolved", true)]
    [InlineData("correct-present", true)]
    public void Force_restore_requires_a_correction_token_without_resolving_legacy_targets(string scenario, bool accepted)
    {
        var caseRoot = Directory.CreateDirectory(Path.Combine(root, scenario)).FullName;
        var backup = Directory.CreateDirectory(Path.Combine(caseRoot, "backup")).FullName;
        var live = Directory.CreateDirectory(Path.Combine(caseRoot, "live")).FullName;
        var source = Path.Combine(backup, "store.db");
        var destination = Path.Combine(live, "store.db");
        var incoming = Project("incoming");
        var obj = incoming.Objects[0];
        var surface = obj.Surfaces[0];
        var reviewed = surface.Revisions[0].Id;
        var decision = new ReviewDecision
        {
            Id = "generated-review", LineId = surface.Lines[0].Id, RevisionId = reviewed,
            Reviewer = "generated", At = DateTimeOffset.UnixEpoch,
            Outcome = scenario.StartsWith("correct-", StringComparison.Ordinal) ? ReviewOutcome.Correct
                : scenario.StartsWith("dispute-", StringComparison.Ordinal) ? ReviewOutcome.Dispute : ReviewOutcome.Accept,
            CorrectedRevisionId = scenario.EndsWith("-null", StringComparison.Ordinal) || scenario == "correct-omitted" ? null
                : scenario == "correct-unresolved" ? new EntityId(EntityKind.TranscriptionRevision, "missing") : reviewed,
        };
        incoming = incoming with { Objects = [obj with { Surfaces = [surface with { ReviewDecisions = [decision] }] }] };
        using (var store = new LocalStore(source)) store.SaveProject(incoming);
        if (scenario == "correct-omitted")
        {
            var document = JsonNode.Parse(NativeJson.Save(incoming))!;
            var row = document["project"]!["objects"]![0]!["surfaces"]![0]!["reviewDecisions"]![0]!.AsObject();
            Assert.True(row.Remove("correctedRevisionId"));
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = source, Pooling = false }.ToString());
            connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "UPDATE projects SET json=$json";
            command.Parameters.AddWithValue("$json", document.ToJsonString()); Assert.Equal(1, command.ExecuteNonQuery());
        }
        using (var store = new LocalStore(destination)) store.SaveProject(Project("keep"));
        var backupImages = Directory.CreateDirectory(Path.Combine(backup, "images")).FullName;
        var backupImage = Path.Combine(backupImages, "same.cache"); File.WriteAllBytes(backupImage, [0, 255, 1, 128]);
        var manifest = Path.Combine(backup, "backup-manifest.json");
        File.WriteAllText(manifest, JsonSerializer.Serialize(new { storeChecksum = Hash(source),
            images = new[] { new { name = "same.cache", sha256 = Hash(backupImage), size = new FileInfo(backupImage).Length } } }));
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName;
        var cacheImage = Path.Combine(cache, "same.cache"); File.WriteAllBytes(cacheImage, [7, 8, 0, 255]);
        var unrelated = Path.Combine(cache, "unrelated.cache"); File.WriteAllText(unrelated, "unrelated");
        var sourceBefore = File.ReadAllBytes(source); var targetBefore = File.ReadAllBytes(destination);
        var backupImageBefore = File.ReadAllBytes(backupImage); var cacheImageBefore = File.ReadAllBytes(cacheImage);
        var manifestBefore = File.ReadAllBytes(manifest);

        var exit = Program.Main(["--store", destination, "restore", backup, "--force"]);

        Assert.Equal(sourceBefore, File.ReadAllBytes(source)); Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
        Assert.Equal(backupImageBefore, File.ReadAllBytes(backupImage));
        Assert.Equal(accepted ? sourceBefore : targetBefore, File.ReadAllBytes(destination));
        Assert.Equal(accepted ? backupImageBefore : cacheImageBefore, File.ReadAllBytes(cacheImage));
        Assert.Equal("unrelated", File.ReadAllText(unrelated));
        Assert.Equal(accepted ? 0 : 1, exit);
        Assert.Single(Directory.GetDirectories(live));
    }

    [Theory]
    [InlineData("-1", "300", false)] [InlineData("-1", "300", true)]
    [InlineData("400", "-1", false)] [InlineData("400", "-1", true)]
    [InlineData("-1", "-1", false)] [InlineData("-1", "-1", true)]
    public void Negative_capture_dimensions_cannot_replace_checksum_valid_force_target(string width, string height, bool legacy)
    {
        var payload = CapturePayload(width, height);
        var capture = NativeJson.Load(payload).Objects[0].Surfaces[0].Captures[0];
        Assert.True(capture.WidthPx < 0 || capture.HeightPx < 0);
        var backup = Backup(payload, legacy); var source = Path.Combine(backup, "store.db"); var sourceBefore = File.ReadAllBytes(source);
        var live = Directory.CreateDirectory(Path.Combine(root, "live")).FullName; var target = Path.Combine(live, "store.db");
        using (var store = new LocalStore(target)) store.SaveProject(Project("keep"));
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName; var image = Path.Combine(cache, "same.cache"); File.WriteAllBytes(image, [7, 8, 0, 255]);
        var unrelated = Path.Combine(cache, "unrelated.cache"); File.WriteAllText(unrelated, "unrelated");
        var targetBefore = File.ReadAllBytes(target); var imageBefore = File.ReadAllBytes(image);
        var manifest = Path.Combine(backup, "backup-manifest.json"); var manifestBefore = File.ReadAllBytes(manifest);
        var backupImage = Path.Combine(backup, "images", "same.cache"); var backupImageBefore = File.ReadAllBytes(backupImage);
        var exit = Program.Main(["--store", target, "restore", backup, "--force"]);
        Assert.Equal(1, exit);
        Assert.Equal(sourceBefore, File.ReadAllBytes(source)); Assert.Equal(targetBefore, File.ReadAllBytes(target));
        Assert.Equal(imageBefore, File.ReadAllBytes(image)); Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
        Assert.Equal(backupImageBefore, File.ReadAllBytes(backupImage)); Assert.Equal("unrelated", File.ReadAllText(unrelated));
        Assert.Equal(2, Directory.GetFiles(cache).Length);
        Assert.DoesNotContain(Directory.GetDirectories(live), path => Path.GetFileName(path).StartsWith(".lt-restore-", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("omitted", "omitted", false)]
    [InlineData("null", "null", false)]
    [InlineData("0", "0", false)] [InlineData("0", "0", true)]
    [InlineData("400", "300", false)] [InlineData("400", "300", true)]
    [InlineData("400", "omitted", false)] [InlineData("omitted", "300", false)]
    [InlineData("2147483647", "2147483647", false)]
    [InlineData("400", "999", false)]
    public void Accepted_capture_dimensions_restore_byte_exactly(string width, string height, bool legacy)
    {
        var payload = CapturePayload(width, height);
        var backup = Backup(payload, legacy); var source = Path.Combine(backup, "store.db"); var bytes = File.ReadAllBytes(source);
        var target = Path.Combine(root, "restored", "store.db");
        Assert.Equal(0, Program.Main(["--store", target, "restore", backup]));
        Assert.Equal(bytes, File.ReadAllBytes(source)); Assert.Equal(bytes, File.ReadAllBytes(target));
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "SELECT json FROM projects"; Assert.Equal(payload, (string)command.ExecuteScalar()!);
        command.CommandText = "PRAGMA user_version"; Assert.Equal(legacy ? 7L : LocalStore.SchemaVersion, (long)command.ExecuteScalar()!);
    }

    [Theory]
    [InlineData("-1", false)] [InlineData("-1", true)]
    [InlineData("-2147483648", false)] [InlineData("-2147483648", true)]
    public void Negative_region_reading_order_cannot_replace_checksum_valid_force_target(string encoding, bool legacy)
    {
        var payload = ReadingOrderPayload(encoding);
        var index = NativeJson.Load(payload).Objects[0].Surfaces[0].Regions[0].ReadingOrderIndex;
        Assert.True(index < 0);
        var backup = Backup(payload, legacy); var source = Path.Combine(backup, "store.db"); var sourceBefore = File.ReadAllBytes(source);
        var live = Directory.CreateDirectory(Path.Combine(root, "live")).FullName; var target = Path.Combine(live, "store.db");
        using (var store = new LocalStore(target)) store.SaveProject(Project("keep"));
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName; var image = Path.Combine(cache, "same.cache"); File.WriteAllBytes(image, [7, 8, 0, 255]);
        var unrelated = Path.Combine(cache, "unrelated.cache"); File.WriteAllText(unrelated, "unrelated");
        var targetBefore = File.ReadAllBytes(target); var imageBefore = File.ReadAllBytes(image);
        var manifest = Path.Combine(backup, "backup-manifest.json"); var manifestBefore = File.ReadAllBytes(manifest);
        var backupImage = Path.Combine(backup, "images", "same.cache"); var backupImageBefore = File.ReadAllBytes(backupImage);
        var exit = Program.Main(["--store", target, "restore", backup, "--force"]);
        Assert.Equal(1, exit);
        Assert.Equal(sourceBefore, File.ReadAllBytes(source)); Assert.Equal(targetBefore, File.ReadAllBytes(target));
        Assert.Equal(imageBefore, File.ReadAllBytes(image)); Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
        Assert.Equal(backupImageBefore, File.ReadAllBytes(backupImage)); Assert.Equal("unrelated", File.ReadAllText(unrelated));
        Assert.Equal(2, Directory.GetFiles(cache).Length);
        Assert.DoesNotContain(Directory.GetDirectories(live), path => Path.GetFileName(path).StartsWith(".lt-restore-", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("omitted", false)] [InlineData("null", false)]
    [InlineData("0", false)] [InlineData("0", true)]
    [InlineData("2", false)] [InlineData("9", false)]
    [InlineData("2147483647", false)] [InlineData("2147483647", true)]
    public void Accepted_region_reading_order_restores_byte_exactly(string encoding, bool legacy)
    {
        var payload = ReadingOrderPayload(encoding);
        var backup = Backup(payload, legacy); var source = Path.Combine(backup, "store.db"); var bytes = File.ReadAllBytes(source);
        var target = Path.Combine(root, "restored", "store.db");
        Assert.Equal(0, Program.Main(["--store", target, "restore", backup]));
        Assert.Equal(bytes, File.ReadAllBytes(source)); Assert.Equal(bytes, File.ReadAllBytes(target));
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "SELECT json FROM projects"; Assert.Equal(payload, (string)command.ExecuteScalar()!);
        command.CommandText = "PRAGMA user_version"; Assert.Equal(legacy ? 7L : LocalStore.SchemaVersion, (long)command.ExecuteScalar()!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Backup_does_not_publish_a_snapshot_that_restore_will_refuse(bool exhaustedVersion)
    {
        var live = Directory.CreateDirectory(Path.Combine(root, "generated-source")).FullName;
        var source = Path.Combine(live, "store.db");
        var sourceProject = Project("generated-backup-source");
        using (var store = new LocalStore(source)) store.SaveProject(sourceProject);
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = source, Pooling = false }.ToString()))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            if (exhaustedVersion)
            {
                command.CommandText = "UPDATE projects SET version = $version";
                command.Parameters.AddWithValue("$version", long.MaxValue);
            }
            else
            {
                var document = JsonNode.Parse(NativeJson.Save(sourceProject))!;
                document["project"]!["objects"]![0]!["surfaces"]![0]!["revisions"]![0]!["text"] = null;
                command.CommandText = "UPDATE projects SET json = $json";
                command.Parameters.AddWithValue("$json", document.ToJsonString());
            }
            Assert.Equal(1, command.ExecuteNonQuery());
        }
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName;
        var sourceImage = Path.Combine(cache, "generated.cache");
        File.WriteAllBytes(sourceImage, [0, 255, 1, 128]);
        var sourceBefore = File.ReadAllBytes(source);
        var imageBefore = File.ReadAllBytes(sourceImage);
        var backup = Path.Combine(root, "unrestorable-backup");
        var target = Path.Combine(root, "restore", "store.db");

        var backupExit = Program.Main(["--store", source, "backup", backup]);
        int? restoreExit = Directory.Exists(backup) ? Program.Main(["--store", target, "restore", backup]) : null;
        Assert.Equal((1, false, (int?)null), (backupExit, Directory.Exists(backup), restoreExit));
        Assert.Equal(sourceBefore, File.ReadAllBytes(source));
        Assert.Equal(imageBefore, File.ReadAllBytes(sourceImage));
        Assert.False(File.Exists(target));
        Assert.DoesNotContain(Directory.GetDirectories(root), path => Path.GetFileName(path).StartsWith(".lt-backup-", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Undefined_object_material_track_cannot_replace_checksum_valid_force_target(bool legacy)
    {
        var payload = TrackPayload("papyrus, mixed");
        var track = NativeJson.Load(payload).Objects[0].Track;
        Assert.False(Enum.IsDefined(track!.Value));
        var backup = Backup(payload, legacy); var source = Path.Combine(backup, "store.db"); var sourceBefore = File.ReadAllBytes(source);
        var live = Directory.CreateDirectory(Path.Combine(root, "live")).FullName; var target = Path.Combine(live, "store.db");
        using (var store = new LocalStore(target)) store.SaveProject(Project("keep"));
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName; var image = Path.Combine(cache, "same.cache"); File.WriteAllBytes(image, [9, 8, 0, 128]);
        var unrelated = Path.Combine(cache, "unlisted.cache"); File.WriteAllText(unrelated, "keep");
        var targetBefore = File.ReadAllBytes(target); var imageBefore = File.ReadAllBytes(image);
        var manifest = Path.Combine(backup, "backup-manifest.json"); var manifestBefore = File.ReadAllBytes(manifest);
        var backupImage = Path.Combine(backup, "images", "same.cache"); var backupImageBefore = File.ReadAllBytes(backupImage);
        var exit = Program.Main(["--store", target, "restore", backup, "--force"]);
        if (exit == 0)
        {
            Assert.NotEqual(targetBefore, File.ReadAllBytes(target));
            Assert.NotEqual(imageBefore, File.ReadAllBytes(image));
        }
        Assert.Equal(1, exit);
        Assert.Equal(sourceBefore, File.ReadAllBytes(source)); Assert.Equal(targetBefore, File.ReadAllBytes(target));
        Assert.Equal(imageBefore, File.ReadAllBytes(image)); Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
        Assert.Equal(backupImageBefore, File.ReadAllBytes(backupImage)); Assert.Equal("keep", File.ReadAllText(unrelated));
        Assert.Equal(2, Directory.GetFiles(cache).Length);
        Assert.DoesNotContain(Directory.GetDirectories(live), path => Path.GetFileName(path).StartsWith(".lt-restore-", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("null", false)] [InlineData("omitted", false)]
    [InlineData("manuscript", false)] [InlineData("papyrus", false)]
    [InlineData("inscription", false)] [InlineData("auxiliary", false)] [InlineData("mixed", false)]
    [InlineData("manuscript, papyrus", false)] [InlineData("manuscript, papyrus", true)]
    public void Defined_or_absent_object_material_track_restores_byte_exactly(string encoding, bool legacy)
    {
        var payload = TrackPayload(encoding);
        var backup = Backup(payload, legacy); var source = Path.Combine(backup, "store.db"); var bytes = File.ReadAllBytes(source);
        var target = Path.Combine(root, "restored", "store.db");
        Assert.Equal(0, Program.Main(["--store", target, "restore", backup]));
        Assert.Equal(bytes, File.ReadAllBytes(source)); Assert.Equal(bytes, File.ReadAllBytes(target));
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "SELECT json FROM projects"; Assert.Equal(payload, (string)command.ExecuteScalar()!);
        command.CommandText = "PRAGMA user_version"; Assert.Equal(legacy ? 7L : LocalStore.SchemaVersion, (long)command.ExecuteScalar()!);
    }

    [Theory]
    [InlineData("gap", false)] [InlineData("gap", true)]
    [InlineData("order", false)] [InlineData("order", true)]
    public void Undefined_optional_annotation_vocabulary_cannot_replace_checksum_valid_force_target(string field, bool legacy)
    {
        var payload = AnnotationVocabularyPayload(field, field == "gap" ? "estimated, unknown" : "explicit, inferred");
        var annotation = NativeJson.Load(payload).Objects[0].Surfaces[0].Annotations[0];
        Enum observed = field == "gap" ? annotation.GapExtent!.Value : annotation.OrderBasis!.Value;
        Assert.False(Enum.IsDefined(observed.GetType(), observed));
        var backup = Backup(payload, legacy); var source = Path.Combine(backup, "store.db"); var sourceBefore = File.ReadAllBytes(source);
        var live = Directory.CreateDirectory(Path.Combine(root, "live")).FullName; var target = Path.Combine(live, "store.db");
        using (var store = new LocalStore(target)) store.SaveProject(Project("keep"));
        var cache = Directory.CreateDirectory(Path.Combine(live, "images")).FullName; var image = Path.Combine(cache, "same.cache"); File.WriteAllBytes(image, [9, 8, 0, 128]);
        var unrelated = Path.Combine(cache, "unlisted.cache"); File.WriteAllText(unrelated, "keep");
        var targetBefore = File.ReadAllBytes(target); var imageBefore = File.ReadAllBytes(image);
        var manifest = Path.Combine(backup, "backup-manifest.json"); var manifestBefore = File.ReadAllBytes(manifest);
        var backupImage = Path.Combine(backup, "images", "same.cache"); var backupImageBefore = File.ReadAllBytes(backupImage);
        var exit = Program.Main(["--store", target, "restore", backup, "--force"]);
        if (exit == 0)
        {
            Assert.NotEqual(targetBefore, File.ReadAllBytes(target));
            Assert.NotEqual(imageBefore, File.ReadAllBytes(image));
        }
        Assert.Equal(1, exit);
        Assert.Equal(sourceBefore, File.ReadAllBytes(source)); Assert.Equal(targetBefore, File.ReadAllBytes(target));
        Assert.Equal(imageBefore, File.ReadAllBytes(image)); Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
        Assert.Equal(backupImageBefore, File.ReadAllBytes(backupImage)); Assert.Equal("keep", File.ReadAllText(unrelated));
        Assert.Equal(2, Directory.GetFiles(cache).Length);
        Assert.DoesNotContain(Directory.GetDirectories(live), path => Path.GetFileName(path).StartsWith(".lt-restore-", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("gap", "null", false)] [InlineData("gap", "null", true)]
    [InlineData("gap", "omitted", false)] [InlineData("gap", "omitted", true)]
    [InlineData("gap", "known", false)] [InlineData("gap", "known", true)]
    [InlineData("gap", "known, estimated", false)] [InlineData("gap", "known, estimated", true)]
    [InlineData("order", "null", false)] [InlineData("order", "null", true)]
    [InlineData("order", "omitted", false)] [InlineData("order", "omitted", true)]
    [InlineData("order", "explicit", false)] [InlineData("order", "explicit", true)]
    [InlineData("order", "unknown, explicit", false)] [InlineData("order", "unknown, explicit", true)]
    public void Defined_or_absent_optional_annotation_vocabulary_restores_byte_exactly(string field, string encoding, bool legacy)
    {
        var payload = AnnotationVocabularyPayload(field, encoding);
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
