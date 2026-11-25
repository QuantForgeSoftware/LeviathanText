using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Infrastructure.Tests;

/// <summary>Restore admission only; generated data, no images/models/providers/fitting.</summary>
public sealed class BackupNativeRequiredValueTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("lt-backup-required-").FullName;
    static EntityId Id(EntityKind kind) => new(kind, "required");
    static NativeProject Fixture() => new()
    {
        Id = Id(EntityKind.Collection), Name = "Generated required values",
        Objects = [new NativeObject
        {
            Id = Id(EntityKind.PhysicalObject),
            Attachments = [new NativeAttachment { Id = "source", Name = "", MediaType = "text/plain", Sha256 = "generated", Content = "" }],
            Fragments = [new NativeFragment { Id = Id(EntityKind.Fragment), SurfaceIds = [Id(EntityKind.Surface)] }],
            Surfaces = [new NativeSurface
            {
                Id = Id(EntityKind.Surface), Kind = "",
                Captures = [new NativeCapture { Id = Id(EntityKind.Capture), ImageLocation = "", Frame = new CoordinateFrame
                { ImageRef = Id(EntityKind.Capture), ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "generated" } } }],
                Regions = [new NativeRegion { Id = Id(EntityKind.Region), FrameRef = default }],
                Lines = [new NativeLine { Id = Id(EntityKind.Line), RegionId = default, FrameRef = default, DiplomaticRevisionId = Id(EntityKind.TranscriptionRevision) }],
                Revisions = [new TextRevision { Id = Id(EntityKind.TranscriptionRevision), ScopeId = Id(EntityKind.Line), Layer = TextLayer.L1Diplomatic,
                    Text = "GENERATED", Author = new AgentRef { Id = "", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch }],
                Annotations = [new Annotation { Id = Id(EntityKind.Annotation), Kind = AnnotationKind.Unclear, AnchoredRevisionId = Id(EntityKind.TranscriptionRevision), Range = new ScalarRange(0, 0) }],
                GeometryEdits = [new GeometryEdit { Id = "edit", Author = "", At = DateTimeOffset.UnixEpoch, Kind = GeometryEditKind.LineGeometry }],
                ReviewDecisions = [new ReviewDecision { Id = "review", Reviewer = "", At = DateTimeOffset.UnixEpoch, Outcome = ReviewOutcome.Accept,
                    LineId = Id(EntityKind.Line), RevisionId = Id(EntityKind.TranscriptionRevision) }],
                AnnotationRetractions = [new AnnotationRetraction { Id = "retraction", Reviewer = "", At = DateTimeOffset.UnixEpoch, AnnotationId = Id(EntityKind.Annotation) }],
            }],
        }],
    };
    const string S = "objects/0/surfaces/0/";
    public static TheoryData<string> NullValues => new()
    {
        "name", "objects/0/attachments/0/id", "objects/0/attachments/0/name", "objects/0/attachments/0/mediaType",
        "objects/0/attachments/0/sha256", "objects/0/attachments/0/content", S + "kind", S + "captures/0/imageLocation",
        S + "captures/0/frame", S + "captures/0/frame/imageChecksum", S + "captures/0/frame/imageChecksum/algorithm",
        S + "captures/0/frame/imageChecksum/digest", S + "revisions/0/text", S + "revisions/0/author", S + "revisions/0/author/id",
        S + "geometryEdits/0/id", S + "geometryEdits/0/author", S + "reviewDecisions/0/id", S + "reviewDecisions/0/reviewer",
        S + "annotationRetractions/0/id", S + "annotationRetractions/0/reviewer",
    };
    public static TheoryData<string> WrongKinds => new()
    {
        "objects/0/id", "objects/0/fragments/0/id", "objects/0/fragments/0/surfaceIds/0", S + "id", S + "captures/0/id",
        S + "captures/0/frame/imageRef", S + "regions/0/id", S + "regions/0/frameRef", S + "lines/0/id",
        S + "lines/0/regionId", S + "lines/0/frameRef", S + "lines/0/diplomaticRevisionId", S + "revisions/0/id",
        S + "revisions/0/scopeId", S + "revisions/0/parentRevisionId", S + "annotations/0/id", S + "annotations/0/anchoredRevisionId",
        S + "annotations/0/expansionRevisionId", S + "geometryEdits/0/lineId", S + "geometryEdits/0/regionId",
        S + "reviewDecisions/0/lineId", S + "reviewDecisions/0/revisionId", S + "reviewDecisions/0/correctedRevisionId",
        S + "annotationRetractions/0/annotationId",
    };
    static void Set(JsonNode document, string path, JsonNode? value)
    {
        JsonNode parent = document["project"]!; var parts = path.Split('/');
        foreach (var part in parts[..^1]) parent = parent is JsonArray a ? a[int.Parse(part)]! : parent[part]!;
        if (parent is JsonArray array) array[int.Parse(parts[^1])] = value; else parent[parts[^1]] = value;
    }
    static void Replace(string file, string json)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString());
        connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "UPDATE projects SET json=$json";
        command.Parameters.AddWithValue("$json", json); Assert.Equal(1, command.ExecuteNonQuery());
    }
    static string Read(string file)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString());
        connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "SELECT json FROM projects";
        return (string)command.ExecuteScalar()!;
    }
    void Refusal(string path, JsonNode? value)
    {
        var file = Path.Combine(root, "source.db"); using (var store = new LocalStore(file)) store.SaveProject(Fixture());
        var document = JsonNode.Parse(NativeJson.Save(Fixture()))!; Set(document, path, value); var payload = document.ToJsonString();
        Assert.NotNull(NativeJson.Load(payload)); // Global forensic deserialization is deliberately unchanged.
        Replace(file, payload); byte[] before = File.ReadAllBytes(file);
        Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(file));
        Assert.Equal(before, File.ReadAllBytes(file));
    }
    [Theory, MemberData(nameof(NullValues))]
    public void Required_null_value_is_refused_read_only(string path) => Refusal(path, null);
    [Theory, MemberData(nameof(WrongKinds))]
    public void Required_identity_or_present_reference_has_its_declared_kind(string path) => Refusal(path, JsonValue.Create("col-wrong"));

    [Theory]
    [InlineData("estimated-missing", false)]
    [InlineData("estimated-zero", true)]
    [InlineData("estimated-two", true)]
    [InlineData("known-missing", true)]
    [InlineData("unknown-missing", true)]
    [InlineData("omitted-missing", true)]
    [InlineData("other-kind-estimated-missing", true)]
    public void Estimated_lost_annotation_requires_its_count_without_reinterpreting_legacy_values(string scenario, bool accepted)
    {
        var fixture = Fixture();
        var obj = fixture.Objects[0];
        var surface = obj.Surfaces[0];
        var annotation = surface.Annotations[0] with
        {
            Kind = scenario == "other-kind-estimated-missing" ? AnnotationKind.Unclear : AnnotationKind.Lost,
            GapExtent = scenario switch
            {
                "estimated-missing" or "estimated-zero" or "estimated-two" or "other-kind-estimated-missing" => GapExtent.Estimated,
                "known-missing" => GapExtent.Known,
                "unknown-missing" => GapExtent.Unknown,
                _ => null,
            },
            EstimatedScalarCount = scenario == "estimated-zero" ? 0 : scenario == "estimated-two" ? 2 : null,
        };
        fixture = fixture with { Objects = [obj with { Surfaces = [surface with { Annotations = [annotation] }] }] };
        var file = Path.Combine(root, scenario + ".db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        byte[] before = File.ReadAllBytes(file);
        if (accepted)
        {
            LocalStore.VerifyBackupDatabase(file);
            Assert.Equal(before, File.ReadAllBytes(file));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(file));
            Assert.Equal(before, File.ReadAllBytes(file));
        }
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
    public void Conditional_alternative_and_correction_sequence_values_are_admitted_without_legacy_tightening(string scenario, bool accepted)
    {
        var fixture = Fixture();
        var obj = fixture.Objects[0];
        var surface = obj.Surfaces[0];
        var annotation = surface.Annotations[0] with
        {
            Kind = scenario.StartsWith("alternative-", StringComparison.Ordinal) ? AnnotationKind.AlternativeReading
                : scenario.StartsWith("sequence-", StringComparison.Ordinal) ? AnnotationKind.CorrectionSequence : AnnotationKind.Unclear,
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
        fixture = fixture with { Objects = [obj with { Surfaces = [surface with { Annotations = [annotation] }] }] };
        var file = Path.Combine(root, scenario + ".db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        byte[] before = File.ReadAllBytes(file);
        if (accepted)
        {
            LocalStore.VerifyBackupDatabase(file);
            Assert.Equal(before, File.ReadAllBytes(file));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(file));
            Assert.Equal(before, File.ReadAllBytes(file));
        }
    }

    [Theory]
    [InlineData("gap", "omitted", true)]
    [InlineData("gap", "null", true)]
    [InlineData("gap", "first", true)]
    [InlineData("gap", "second", true)]
    [InlineData("gap", "third", true)]
    [InlineData("gap", "zero-first", true)]
    [InlineData("gap", "zero-third", true)]
    [InlineData("gap", "nonzero-pair", false)]
    [InlineData("gap", "all", false)]
    [InlineData("order", "omitted", true)]
    [InlineData("order", "null", true)]
    [InlineData("order", "first", true)]
    [InlineData("order", "second", true)]
    [InlineData("order", "third", true)]
    [InlineData("order", "zero-first", true)]
    [InlineData("order", "zero-third", true)]
    [InlineData("order", "nonzero-pair", false)]
    [InlineData("order", "all", false)]
    public void Present_optional_annotation_vocabularies_are_closed_without_requiring_legacy_values(string field, string scenario, bool accepted)
    {
        var fixture = Fixture();
        var file = Path.Combine(root, $"annotation-{field}-{scenario}.db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        var document = JsonNode.Parse(NativeJson.Save(fixture))!;
        var annotation = document["project"]!["objects"]![0]!["surfaces"]![0]!["annotations"]![0]!.AsObject();
        var property = field == "gap" ? "gapExtent" : "orderBasis";
        if (scenario == "omitted") Assert.True(annotation.Remove(property));
        else annotation[property] = scenario switch
        {
            "null" => null,
            "first" => field == "gap" ? "known" : "unknown",
            "second" => field == "gap" ? "estimated" : "explicit",
            "third" => field == "gap" ? "unknown" : "inferred",
            "zero-first" => field == "gap" ? "known, estimated" : "unknown, explicit",
            "zero-third" => field == "gap" ? "known, unknown" : "unknown, inferred",
            "nonzero-pair" => field == "gap" ? "estimated, unknown" : "explicit, inferred",
            _ => field == "gap" ? "known, estimated, unknown" : "unknown, explicit, inferred",
        };
        var payload = document.ToJsonString();
        var loaded = NativeJson.Load(payload).Objects[0].Surfaces[0].Annotations[0];
        if (scenario is "omitted" or "null")
            Assert.Null(field == "gap" ? (object?)loaded.GapExtent : loaded.OrderBasis);
        else
        {
            Enum observed = field == "gap" ? loaded.GapExtent!.Value : loaded.OrderBasis!.Value;
            if (!accepted) Assert.False(Enum.IsDefined(observed.GetType(), observed));
        }
        Replace(file, payload); byte[] before = File.ReadAllBytes(file);
        if (accepted)
        {
            LocalStore.VerifyBackupDatabase(file);
            Assert.Equal(before, File.ReadAllBytes(file));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(file));
            Assert.Equal(before, File.ReadAllBytes(file));
        }
    }

    [Theory]
    [InlineData("gap", "omitted", 0)] [InlineData("gap", "omitted", 7)]
    [InlineData("gap", "null", 0)] [InlineData("gap", "null", 7)]
    [InlineData("gap", "singular", 0)] [InlineData("gap", "singular", 7)]
    [InlineData("gap", "composite", 0)] [InlineData("gap", "composite", 7)]
    [InlineData("order", "omitted", 0)] [InlineData("order", "omitted", 7)]
    [InlineData("order", "null", 0)] [InlineData("order", "null", 7)]
    [InlineData("order", "singular", 0)] [InlineData("order", "singular", 7)]
    [InlineData("order", "composite", 0)] [InlineData("order", "composite", 7)]
    public void Accepted_optional_annotation_vocabularies_remain_byte_exact_in_historical_stores(string field, string scenario, int schema)
    {
        var fixture = Fixture();
        var file = Path.Combine(root, $"annotation-{field}-{scenario}-{schema}.db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        var document = JsonNode.Parse(NativeJson.Save(fixture))!;
        var annotation = document["project"]!["objects"]![0]!["surfaces"]![0]!["annotations"]![0]!.AsObject();
        var property = field == "gap" ? "gapExtent" : "orderBasis";
        if (scenario == "omitted") annotation.Remove(property);
        else annotation[property] = scenario switch
        {
            "null" => null,
            "singular" => field == "gap" ? "known" : "explicit",
            _ => field == "gap" ? "known, estimated" : "unknown, explicit",
        };
        var payload = document.ToJsonString(); Replace(file, payload);
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString()))
        {
            connection.Open(); using var command = connection.CreateCommand(); command.CommandText = $"PRAGMA user_version={schema}"; command.ExecuteNonQuery();
        }
        byte[] before = File.ReadAllBytes(file); LocalStore.VerifyBackupDatabase(file); Assert.Equal(before, File.ReadAllBytes(file));
    }

    [Theory]
    [InlineData("accept-null", ReviewOutcome.Accept, null, true)]
    [InlineData("dispute-null", ReviewOutcome.Dispute, null, true)]
    [InlineData("dispute-present", ReviewOutcome.Dispute, "required", true)]
    [InlineData("correct-null", ReviewOutcome.Correct, null, false)]
    [InlineData("correct-omitted", ReviewOutcome.Correct, null, false)]
    [InlineData("correct-unresolved", ReviewOutcome.Correct, "missing", true)]
    [InlineData("correct-present", ReviewOutcome.Correct, "required", true)]
    [InlineData("correct-wrong-kind", ReviewOutcome.Correct, "line-wrong", false)]
    public void Correction_review_requires_a_present_token_without_resolving_legacy_targets(
        string scenario, ReviewOutcome outcome, string? corrected, bool accepted)
    {
        var fixture = Fixture();
        var obj = fixture.Objects[0];
        var surface = obj.Surfaces[0];
        var decision = surface.ReviewDecisions[0] with
        {
            Outcome = outcome,
            CorrectedRevisionId = corrected is null ? null
                : corrected == "line-wrong" ? new EntityId(EntityKind.Line, corrected)
                : new EntityId(EntityKind.TranscriptionRevision, corrected),
        };
        fixture = fixture with { Objects = [obj with { Surfaces = [surface with { ReviewDecisions = [decision] }] }] };
        var file = Path.Combine(root, scenario + ".db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        if (scenario == "correct-omitted")
        {
            var document = JsonNode.Parse(NativeJson.Save(fixture))!;
            var row = document["project"]!["objects"]![0]!["surfaces"]![0]!["reviewDecisions"]![0]!.AsObject();
            Assert.True(row.Remove("correctedRevisionId"));
            Replace(file, document.ToJsonString());
        }
        Assert.NotNull(NativeJson.Load(Read(file)));
        byte[] before = File.ReadAllBytes(file);
        if (accepted)
        {
            LocalStore.VerifyBackupDatabase(file);
            Assert.Equal(before, File.ReadAllBytes(file));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(file));
            Assert.Equal(before, File.ReadAllBytes(file));
        }
    }

    [Theory]
    [InlineData("revision-undefined", "revision", "calibrated, annotatorUncertainty", false)]
    [InlineData("span-undefined", "span", "calibrated, annotatorUncertainty", false)]
    [InlineData("revision-none", "revision", null, true)]
    [InlineData("span-none", "span", null, true)]
    [InlineData("revision-raw", "revision", "rawModelProbability", true)]
    [InlineData("revision-calibrated", "revision", "calibrated", true)]
    [InlineData("revision-annotator", "revision", "annotatorUncertainty", true)]
    [InlineData("revision-composite-calibrated", "revision", "rawModelProbability, calibrated", true)]
    [InlineData("revision-composite-annotator", "revision", "rawModelProbability, annotatorUncertainty", true)]
    [InlineData("span-composite-calibrated", "span", "rawModelProbability, calibrated", true)]
    public void Native_confidence_scales_are_closed_without_reinterpreting_none_or_defined_composites(
        string scenario, string location, string? scale, bool accepted)
    {
        var fixture = Fixture();
        var file = Path.Combine(root, scenario + ".db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        var document = JsonNode.Parse(NativeJson.Save(fixture))!;
        var revision = document["project"]!["objects"]![0]!["surfaces"]![0]!["revisions"]![0]!;
        revision["text"] = "α😀";
        JsonNode confidence = scale is null ? JsonValue.Create("none")!
            : new JsonObject { ["value"] = location == "revision" ? 0.5 : 0.75, ["scale"] = scale };
        if (location == "revision") revision["confidence"] = confidence;
        else
        {
            revision["confidence"] = "none";
            revision["graphemeConfidences"] = new JsonArray(new JsonObject
            {
                ["range"] = new JsonObject { ["start"] = 0, ["end"] = 2 }, ["confidence"] = confidence,
            });
        }
        var payload = document.ToJsonString();
        var loaded = NativeJson.Load(payload).Objects[0].Surfaces[0].Revisions[0];
        var observed = location == "revision" ? loaded.Confidence
            : loaded.GraphemeConfidences[0].Confidence;
        if (!accepted) Assert.False(Enum.IsDefined(observed.Scale));
        Assert.NotNull(loaded);
        Replace(file, payload); byte[] before = File.ReadAllBytes(file);
        if (accepted)
        {
            LocalStore.VerifyBackupDatabase(file);
            Assert.Equal(before, File.ReadAllBytes(file));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(file));
            Assert.Equal(before, File.ReadAllBytes(file));
        }
    }

    [Theory]
    [InlineData("revision", false)] [InlineData("revision", true)]
    [InlineData("span", false)] [InlineData("span", true)]
    public void Defined_confidence_composites_remain_byte_exact_in_current_and_genuine_v7_stores(string location, bool legacy)
    {
        var fixture = Fixture();
        var file = Path.Combine(root, $"confidence-{location}-{legacy}.db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        var document = JsonNode.Parse(NativeJson.Save(fixture))!;
        var revision = document["project"]!["objects"]![0]!["surfaces"]![0]!["revisions"]![0]!;
        var confidence = new JsonObject { ["value"] = 0.5, ["scale"] = "rawModelProbability, calibrated" };
        if (location == "revision") revision["confidence"] = confidence;
        else
        {
            revision["confidence"] = "none";
            revision["graphemeConfidences"] = new JsonArray(new JsonObject
            {
                ["range"] = new JsonObject { ["start"] = 0, ["end"] = 2 }, ["confidence"] = confidence,
            });
        }
        var payload = document.ToJsonString(); Replace(file, payload);
        if (legacy)
        {
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString());
            connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "PRAGMA user_version=7"; command.ExecuteNonQuery();
        }
        byte[] before = File.ReadAllBytes(file); LocalStore.VerifyBackupDatabase(file); Assert.Equal(before, File.ReadAllBytes(file));
    }

    [Theory]
    [InlineData("omitted", true)]
    [InlineData("null", true)]
    [InlineData("automatic", true)]
    [InlineData("manual", true)]
    [InlineData("imported", true)]
    [InlineData("automatic-manual", true)]
    [InlineData("automatic-imported", true)]
    [InlineData("manual-automatic", true)]
    [InlineData("manual-imported", false)]
    [InlineData("automatic-manual-imported", false)]
    public void Present_region_layout_source_is_closed_without_requiring_legacy_provenance(string scenario, bool accepted)
    {
        var fixture = Fixture();
        var file = Path.Combine(root, "layout-" + scenario + ".db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        var document = JsonNode.Parse(NativeJson.Save(fixture))!;
        var region = document["project"]!["objects"]![0]!["surfaces"]![0]!["regions"]![0]!.AsObject();
        if (scenario == "omitted") Assert.True(region.Remove("layoutSource"));
        else region["layoutSource"] = scenario switch
        {
            "null" => null,
            "automatic" => "automatic", "manual" => "manual", "imported" => "imported",
            "automatic-manual" => "automatic, manual", "automatic-imported" => "automatic, imported",
            "manual-automatic" => "manual, automatic", "manual-imported" => "manual, imported",
            _ => "automatic, manual, imported",
        };
        var payload = document.ToJsonString();
        var observed = NativeJson.Load(payload).Objects[0].Surfaces[0].Regions[0].LayoutSource;
        if (!accepted) Assert.False(Enum.IsDefined(observed!.Value));
        Replace(file, payload); byte[] before = File.ReadAllBytes(file);
        if (accepted)
        {
            LocalStore.VerifyBackupDatabase(file);
            Assert.Equal(before, File.ReadAllBytes(file));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(file));
            Assert.Equal(before, File.ReadAllBytes(file));
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Defined_region_layout_composites_remain_byte_exact_in_current_and_genuine_v7_stores(bool legacy)
    {
        var fixture = Fixture();
        var file = Path.Combine(root, "layout-composite-" + legacy + ".db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        var document = JsonNode.Parse(NativeJson.Save(fixture))!;
        document["project"]!["objects"]![0]!["surfaces"]![0]!["regions"]![0]!["layoutSource"] = "automatic, imported";
        var payload = document.ToJsonString(); Replace(file, payload);
        Assert.Equal(LayoutSource.Imported, NativeJson.Load(payload).Objects[0].Surfaces[0].Regions[0].LayoutSource);
        if (legacy)
        {
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString());
            connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "PRAGMA user_version=7"; command.ExecuteNonQuery();
        }
        byte[] before = File.ReadAllBytes(file); LocalStore.VerifyBackupDatabase(file); Assert.Equal(before, File.ReadAllBytes(file));
    }

    [Theory]
    [InlineData("omitted", true)]
    [InlineData("null", true)]
    [InlineData("manuscript", true)]
    [InlineData("papyrus", true)]
    [InlineData("inscription", true)]
    [InlineData("auxiliary", true)]
    [InlineData("mixed", true)]
    [InlineData("manuscript-papyrus", true)]
    [InlineData("papyrus-mixed", false)]
    [InlineData("inscription-mixed", false)]
    [InlineData("auxiliary-mixed", false)]
    [InlineData("all", false)]
    public void Present_object_material_track_is_closed_without_requiring_legacy_provenance(string scenario, bool accepted)
    {
        var fixture = Fixture();
        var file = Path.Combine(root, "material-track-" + scenario + ".db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        var document = JsonNode.Parse(NativeJson.Save(fixture))!;
        var obj = document["project"]!["objects"]![0]!.AsObject();
        if (scenario == "omitted") Assert.True(obj.Remove("track"));
        else obj["track"] = scenario switch
        {
            "null" => null,
            "manuscript" => "manuscript", "papyrus" => "papyrus", "inscription" => "inscription",
            "auxiliary" => "auxiliary", "mixed" => "mixed",
            "manuscript-papyrus" => "manuscript, papyrus",
            "papyrus-mixed" => "papyrus, mixed",
            "inscription-mixed" => "inscription, mixed",
            "auxiliary-mixed" => "auxiliary, mixed",
            _ => "manuscript, papyrus, inscription, auxiliary, mixed",
        };
        var payload = document.ToJsonString();
        var observed = NativeJson.Load(payload).Objects[0].Track;
        if (!accepted) Assert.False(Enum.IsDefined(observed!.Value));
        Replace(file, payload); byte[] before = File.ReadAllBytes(file);
        if (accepted)
        {
            LocalStore.VerifyBackupDatabase(file);
            Assert.Equal(before, File.ReadAllBytes(file));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(file));
            Assert.Equal(before, File.ReadAllBytes(file));
        }
    }

    [Theory]
    [InlineData("omitted", 0)] [InlineData("omitted", 7)]
    [InlineData("null", 0)] [InlineData("null", 7)]
    [InlineData("papyrus", 0)] [InlineData("papyrus", 7)]
    [InlineData("composite", 0)] [InlineData("composite", 7)]
    public void Accepted_material_tracks_remain_byte_exact_in_historical_stores(string scenario, int schema)
    {
        var fixture = Fixture();
        var file = Path.Combine(root, $"material-track-{scenario}-{schema}.db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        var document = JsonNode.Parse(NativeJson.Save(fixture))!;
        var obj = document["project"]!["objects"]![0]!.AsObject();
        if (scenario == "omitted") obj.Remove("track");
        else obj["track"] = scenario == "null" ? null : scenario == "papyrus" ? "papyrus" : "manuscript, papyrus";
        var payload = document.ToJsonString(); Replace(file, payload);
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString()))
        {
            connection.Open(); using var command = connection.CreateCommand(); command.CommandText = $"PRAGMA user_version={schema}"; command.ExecuteNonQuery();
        }
        byte[] before = File.ReadAllBytes(file); LocalStore.VerifyBackupDatabase(file); Assert.Equal(before, File.ReadAllBytes(file));
    }

    [Theory]
    [InlineData("omitted", true)]
    [InlineData("null", true)]
    [InlineData("zero", true)]
    [InlineData("positive", true)]
    [InlineData("width-only", true)]
    [InlineData("height-only", true)]
    [InlineData("maximum", true)]
    [InlineData("mismatched", true)]
    [InlineData("negative-width", false)]
    [InlineData("negative-height", false)]
    [InlineData("both-negative", false)]
    [InlineData("minimum-integer", false)]
    public void Present_capture_pixel_dimensions_are_nonnegative_without_requiring_known_sizes(string scenario, bool accepted)
    {
        var fixture = Fixture();
        var file = Path.Combine(root, "capture-dimension-" + scenario + ".db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        var document = JsonNode.Parse(NativeJson.Save(fixture))!;
        var capture = document["project"]!["objects"]![0]!["surfaces"]![0]!["captures"]![0]!.AsObject();
        var dimensions = scenario switch
        {
            "null" => ((int?)null, (int?)null), "zero" => (0, (int?)0), "positive" => (400, (int?)300),
            "width-only" => (400, (int?)null), "height-only" => (null, (int?)300),
            "maximum" => (int.MaxValue, (int?)int.MaxValue), "mismatched" => (400, (int?)999),
            "negative-width" => (-1, (int?)300), "negative-height" => (400, (int?)-1),
            "both-negative" => (-1, (int?)-1), "minimum-integer" => (int.MinValue, (int?)300),
            _ => ((int?)null, (int?)null),
        };
        var (width, height) = dimensions;
        if (scenario == "omitted")
        {
            Assert.True(capture.Remove("widthPx")); Assert.True(capture.Remove("heightPx"));
        }
        else { capture["widthPx"] = width; capture["heightPx"] = height; }
        var payload = document.ToJsonString();
        var observed = NativeJson.Load(payload).Objects[0].Surfaces[0].Captures[0];
        if (!accepted) Assert.True(observed.WidthPx < 0 || observed.HeightPx < 0);
        Replace(file, payload); byte[] before = File.ReadAllBytes(file);
        if (accepted)
        {
            LocalStore.VerifyBackupDatabase(file);
            Assert.Equal(before, File.ReadAllBytes(file));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(file));
            Assert.Equal(before, File.ReadAllBytes(file));
        }
    }

    [Theory]
    [InlineData("omitted", 0)] [InlineData("omitted", 7)]
    [InlineData("zero", 0)] [InlineData("zero", 7)]
    [InlineData("positive", 0)] [InlineData("positive", 7)]
    public void Accepted_capture_dimensions_remain_byte_exact_in_historical_stores(string scenario, int schema)
    {
        var fixture = Fixture();
        var file = Path.Combine(root, $"capture-dimension-{scenario}-{schema}.db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        var document = JsonNode.Parse(NativeJson.Save(fixture))!;
        var capture = document["project"]!["objects"]![0]!["surfaces"]![0]!["captures"]![0]!.AsObject();
        if (scenario == "omitted")
        {
            capture.Remove("widthPx"); capture.Remove("heightPx");
        }
        else { capture["widthPx"] = 0; capture["heightPx"] = 0; }
        if (scenario == "positive") { capture["widthPx"] = 400; capture["heightPx"] = 300; }
        var payload = document.ToJsonString(); Replace(file, payload);
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString()))
        {
            connection.Open(); using var command = connection.CreateCommand(); command.CommandText = $"PRAGMA user_version={schema}"; command.ExecuteNonQuery();
        }
        byte[] before = File.ReadAllBytes(file); LocalStore.VerifyBackupDatabase(file); Assert.Equal(before, File.ReadAllBytes(file));
    }

    [Theory]
    [InlineData("omitted", true)]
    [InlineData("null", true)]
    [InlineData("zero", true)]
    [InlineData("positive", true)]
    [InlineData("sparse", true)]
    [InlineData("maximum", true)]
    [InlineData("negative", false)]
    [InlineData("minimum-integer", false)]
    public void Present_region_reading_order_index_is_nonnegative_without_requiring_contiguity(string scenario, bool accepted)
    {
        var fixture = Fixture();
        var file = Path.Combine(root, "reading-order-" + scenario + ".db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        var document = JsonNode.Parse(NativeJson.Save(fixture))!;
        var region = document["project"]!["objects"]![0]!["surfaces"]![0]!["regions"]![0]!.AsObject();
        if (scenario == "omitted") Assert.True(region.Remove("readingOrderIndex"));
        else region["readingOrderIndex"] = scenario switch
        {
            "null" => null, "zero" => 0, "positive" => 1, "sparse" => 9,
            "maximum" => int.MaxValue, "negative" => -1, _ => int.MinValue,
        };
        var payload = document.ToJsonString();
        var observed = NativeJson.Load(payload).Objects[0].Surfaces[0].Regions[0].ReadingOrderIndex;
        if (!accepted) Assert.True(observed < 0);
        Replace(file, payload); byte[] before = File.ReadAllBytes(file);
        if (accepted)
        {
            LocalStore.VerifyBackupDatabase(file);
            Assert.Equal(before, File.ReadAllBytes(file));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(file));
            Assert.Equal(before, File.ReadAllBytes(file));
        }
    }

    [Theory]
    [InlineData("omitted", 0)] [InlineData("omitted", 7)]
    [InlineData("zero", 0)] [InlineData("zero", 7)]
    [InlineData("sparse", 0)] [InlineData("sparse", 7)]
    public void Accepted_reading_order_indices_remain_byte_exact_in_historical_stores(string scenario, int schema)
    {
        var fixture = Fixture();
        var file = Path.Combine(root, $"reading-order-{scenario}-{schema}.db");
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        var document = JsonNode.Parse(NativeJson.Save(fixture))!;
        var region = document["project"]!["objects"]![0]!["surfaces"]![0]!["regions"]![0]!.AsObject();
        if (scenario == "omitted") region.Remove("readingOrderIndex");
        else region["readingOrderIndex"] = scenario == "zero" ? 0 : 9;
        var payload = document.ToJsonString(); Replace(file, payload);
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString()))
        {
            connection.Open(); using var command = connection.CreateCommand(); command.CommandText = $"PRAGMA user_version={schema}"; command.ExecuteNonQuery();
        }
        byte[] before = File.ReadAllBytes(file); LocalStore.VerifyBackupDatabase(file); Assert.Equal(before, File.ReadAllBytes(file));
    }

    [Theory]
    [InlineData(0)] [InlineData(7)] [InlineData(LocalStore.SchemaVersion)]
    public void Valid_empty_unknown_legacy_and_duplicate_evidence_is_preserved(int schema)
    {
        var file = Path.Combine(root, "legacy.db"); var fixture = Fixture(); var obj = fixture.Objects[0]; var surface = obj.Surfaces[0];
        fixture = fixture with { Objects = [obj with { Metadata = new Dictionary<string, string> { ["legacy"] = null! }, Surfaces = [surface, surface] }] };
        using (var store = new LocalStore(file)) store.SaveProject(fixture);
        if (schema != LocalStore.SchemaVersion)
        {
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString());
            connection.Open(); using var command = connection.CreateCommand(); command.CommandText = $"PRAGMA user_version={schema}"; command.ExecuteNonQuery();
        }
        byte[] before = File.ReadAllBytes(file); LocalStore.VerifyBackupDatabase(file); Assert.Equal(before, File.ReadAllBytes(file));
    }
    public void Dispose() => Directory.Delete(root, recursive: true);
}
