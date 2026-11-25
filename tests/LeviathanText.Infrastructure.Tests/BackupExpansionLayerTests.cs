using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Infrastructure.Tests;

/// <summary>Generated restore-admission controls; no images, models, providers or fitting.</summary>
public sealed class BackupExpansionLayerTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("lt-backup-expansion-layer-").FullName;

    [Theory]
    [InlineData("valid-l2", true)]
    [InlineData("exact-nfd", true)]
    [InlineData("text-mismatch", false)]
    [InlineData("null-text", false)]
    [InlineData("empty-text-nonempty", false)]
    [InlineData("wrong-l0", false)]
    [InlineData("wrong-l1", false)]
    [InlineData("wrong-l0-empty", true)]
    [InlineData("wrong-l1-incomplete", true)]
    [InlineData("unresolved", true)]
    [InlineData("ambiguous", true)]
    [InlineData("foreign-wrong-layer", true)]
    [InlineData("other-kind", true)]
    public void Nonempty_unique_local_expansion_must_be_editorial(string scenario, bool accepted)
    {
        var file = Path.Combine(root, scenario + ".db");
        using (var store = new LocalStore(file)) store.SaveProject(Generated(scenario));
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

    static NativeProject Generated(string scenario)
    {
        var lineId = new EntityId(EntityKind.Line, "generated-line");
        var otherLineId = new EntityId(EntityKind.Line, "foreign-line");
        var anchor = new TextRevision
        {
            Id = new(EntityKind.TranscriptionRevision, "anchor"), ScopeId = lineId, Layer = TextLayer.L1Diplomatic,
            Text = "α", CreatedAt = DateTimeOffset.UnixEpoch, Author = new AgentRef { Id = "generated", IsModel = false },
        };
        var expansion = anchor with
        {
            Id = new(EntityKind.TranscriptionRevision, "expansion"), Text = scenario == "exact-nfd" ? "α\u0313\u0301😀" : "α😀",
            Layer = scenario == "wrong-l0" || scenario == "wrong-l0-empty" ? TextLayer.L0RawRecognition
                : scenario == "wrong-l1" || scenario == "wrong-l1-incomplete" || scenario == "foreign-wrong-layer"
                    ? TextLayer.L1Diplomatic : TextLayer.L2Editorial,
        };
        var annotation = new Annotation
        {
            Id = new(EntityKind.Annotation, "generated"), Kind = scenario == "other-kind" ? AnnotationKind.Unclear : AnnotationKind.Abbreviation,
            AnchoredRevisionId = anchor.Id, Range = new ScalarRange(0, 1), ExpansionText = scenario switch
            {
                "exact-nfd" => "\u0313\u0301😀",
                "text-mismatch" => "X",
                "null-text" => null,
                "empty-text-nonempty" => "",
                _ => "😀",
            },
            ExpansionRevisionId = scenario == "unresolved" ? new(EntityKind.TranscriptionRevision, "absent") : expansion.Id,
            ExpansionRange = scenario == "wrong-l1-incomplete" ? null
                : scenario == "wrong-l0-empty" ? new ScalarRange(1, 1)
                : scenario == "exact-nfd" ? new ScalarRange(1, 4) : new ScalarRange(1, 2),
        };
        var surface = new NativeSurface
        {
            Id = new(EntityKind.Surface, "local"), Kind = "page", Captures = [], Regions = [], Lines = [Line(lineId)],
            Revisions = scenario == "ambiguous" ? [anchor, expansion, expansion with { Text = "other" }]
                : scenario is "unresolved" or "foreign-wrong-layer" ? [anchor] : [anchor, expansion],
            Annotations = [annotation],
        };
        var foreign = new NativeSurface
        {
            Id = new(EntityKind.Surface, "foreign"), Kind = "page", Captures = [], Regions = [],
            Lines = scenario == "foreign-wrong-layer" ? [Line(otherLineId)] : [],
            Revisions = scenario == "foreign-wrong-layer" ? [expansion with { ScopeId = otherLineId }] : [],
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated",
            Objects =
            [
                new NativeObject { Id = new(EntityKind.PhysicalObject, "local"), Surfaces = [surface] },
                new NativeObject { Id = new(EntityKind.PhysicalObject, "foreign"), Surfaces = [foreign] },
            ],
        };
    }

    static NativeLine Line(EntityId id) => new() { Id = id, RegionId = default, FrameRef = default };

    public void Dispose() => Directory.Delete(root, recursive: true);
}
