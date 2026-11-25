using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreExpansionScalarRangeCommandTests
{
    [Theory]
    [InlineData("utf16-offset", false)]
    [InlineData("exact-nfd", true)]
    [InlineData("text-mismatch", false)]
    [InlineData("null-text", false)]
    [InlineData("empty-text-nonempty", false)]
    [InlineData("different-expansion-scope", false)]
    [InlineData("local-wrong-layer-l0", false)]
    [InlineData("local-wrong-layer-l1", false)]
    [InlineData("foreign-scope", false)]
    [InlineData("foreign-duplicate-surface-id", false)]
    [InlineData("foreign-empty", true)]
    [InlineData("foreign-sparse", true)]
    [InlineData("foreign-source-sparse", true)]
    [InlineData("foreign-ambiguous-revision", true)]
    [InlineData("foreign-ambiguous-line", true)]
    [InlineData("foreign-same-scope", true)]
    [InlineData("foreign-wrong-layer", true)]
    [InlineData("local-wrong-layer-empty", true)]
    [InlineData("local-wrong-layer-incomplete", true)]
    [InlineData("empty-range", true)]
    [InlineData("valid-final-scalar", true)]
    [InlineData("unresolved-expansion", true)]
    [InlineData("ambiguous-expansion", true)]
    [InlineData("ambiguous-anchor", true)]
    [InlineData("missing-anchor", true)]
    [InlineData("incomplete-legacy", true)]
    [InlineData("unrelated-kind", true)]
    public void Forced_restore_checks_a_uniquely_bound_expansion_range_in_scalars(string scenario, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-restore-expansion-");
        try
        {
            var backup = root.CreateSubdirectory("backup");
            var live = root.CreateSubdirectory("live");
            var source = Path.Combine(backup.FullName, "store.db");
            var target = Path.Combine(live.FullName, "store.db");
            using (var store = new LocalStore(source)) store.SaveProject(Generated(scenario));
            using (var store = new LocalStore(target))
                store.SaveProject(new NativeProject { Id = new(EntityKind.Collection, "retained"), Name = "Retained", Objects = [] });
            var sourceImage = Cache(backup, [1, 2, 3]);
            var targetImage = Cache(live, [4, 5, 6]);
            var manifest = Path.Combine(backup.FullName, "backup-manifest.json");
            File.WriteAllText(manifest, JsonSerializer.Serialize(new
            {
                storeChecksum = Hash(source),
                images = new[] { new { name = "view.cache", sha256 = Hash(sourceImage), size = 3 } },
            }));
            var sourceBefore = Hash(source);
            var targetBefore = Hash(target);
            var sourceImageBefore = Hash(sourceImage);
            var targetImageBefore = Hash(targetImage);
            var manifestBefore = Hash(manifest);

            var exit = Program.Main(["--store", target, "restore", backup.FullName, "--force"]);

            Assert.Equal(sourceBefore, Hash(source));
            Assert.Equal(manifestBefore, Hash(manifest));
            Assert.Equal(sourceImageBefore, Hash(sourceImage));
            var published = Hash(target) == sourceBefore && Hash(targetImage) == sourceImageBefore;
            Assert.True(exit == (accepted ? 0 : 1) && published == accepted,
                $"Expected acceptance {accepted}. Actual exit {exit}, exact DB and image published {published}.");
            Assert.Equal(
                (accepted ? 0 : 1, accepted ? sourceBefore : targetBefore, accepted ? sourceImageBefore : targetImageBefore),
                (exit, Hash(target), Hash(targetImage)));
            Assert.Single(live.GetDirectories());
        }
        finally { root.Delete(recursive: true); }
    }

    private static NativeProject Generated(string scenario)
    {
        var lineId = new EntityId(EntityKind.Line, "generated-line");
        var otherLineId = new EntityId(EntityKind.Line, "other-line");
        var foreign = scenario.StartsWith("foreign-", StringComparison.Ordinal);
        var anchor = new TextRevision
        {
            Id = new(EntityKind.TranscriptionRevision, "anchor"), ScopeId = lineId,
            Layer = TextLayer.L1Diplomatic, Text = "α", CreatedAt = DateTimeOffset.UnixEpoch,
            Author = new AgentRef { Id = "generated", IsModel = false },
        };
        var expansion = anchor with
        {
            Id = new(EntityKind.TranscriptionRevision, "expansion"), Layer = scenario switch
            {
                "local-wrong-layer-l0" => TextLayer.L0RawRecognition,
                "local-wrong-layer-l1" or "local-wrong-layer-empty" or "local-wrong-layer-incomplete" or "foreign-wrong-layer"
                    => TextLayer.L1Diplomatic,
                _ => TextLayer.L2Editorial,
            },
            Text = scenario == "exact-nfd" ? "α\u0313\u0301😀" : "α😀",
            ScopeId = scenario == "different-expansion-scope" || foreign && scenario != "foreign-same-scope"
                ? otherLineId : lineId,
        };
        var annotation = new Annotation
        {
            Id = new(EntityKind.Annotation, "generated"),
            AnchoredRevisionId = scenario == "missing-anchor"
                ? new EntityId(EntityKind.TranscriptionRevision, "absent-anchor") : anchor.Id,
            Kind = scenario == "unrelated-kind" ? AnnotationKind.Unclear : AnnotationKind.Abbreviation,
            Range = new ScalarRange(0, 1),
            ExpansionText = scenario switch
            {
                "exact-nfd" => "\u0313\u0301😀",
                "text-mismatch" => "X",
                "null-text" => null,
                "empty-text-nonempty" => "",
                "empty-range" or "local-wrong-layer-empty" or "foreign-empty" => "",
                _ => "😀",
            },
            ExpansionRevisionId = scenario == "unresolved-expansion"
                ? new EntityId(EntityKind.TranscriptionRevision, "outside-inventory") : expansion.Id,
            ExpansionRange = scenario switch
            {
                "empty-range" or "local-wrong-layer-empty" or "foreign-empty" => new ScalarRange(1, 1),
                "incomplete-legacy" or "local-wrong-layer-incomplete" => null,
                "valid-final-scalar" or "different-expansion-scope" or "local-wrong-layer-l0" or "local-wrong-layer-l1"
                  or "text-mismatch" or "null-text" or "empty-text-nonempty" => new ScalarRange(1, 2),
                "exact-nfd" => new ScalarRange(1, 4),
                _ when foreign => new ScalarRange(1, 2),
                _ => new ScalarRange(1, 3),
            },
        };
        var revisions = scenario switch
        {
            "ambiguous-expansion" => new[] { anchor, expansion, expansion with { Text = "α😀β" } },
            "ambiguous-anchor" => new[] { anchor, anchor with { Text = "αβ" }, expansion },
            _ when foreign => new[] { anchor },
            _ => new[] { anchor, expansion },
        };
        var surface = new NativeSurface
        {
            Id = new(EntityKind.Surface, "generated"), Kind = "page", Captures = [], Regions = [],
            Lines = scenario switch
            {
                "foreign-source-sparse" => [],
                _ when foreign => [Line(lineId)],
                _ => [Line(lineId), Line(otherLineId)],
            },
            Annotations = [annotation], Revisions = revisions,
        };
        var local = new NativeObject { Id = new(EntityKind.PhysicalObject, "generated"), Surfaces = [surface] };
        var foreignSurface = new NativeSurface
        {
            Id = scenario == "foreign-duplicate-surface-id" ? surface.Id : new(EntityKind.Surface, "foreign"),
            Kind = "page", Captures = [], Regions = [],
            Lines = scenario switch
            {
                "foreign-sparse" => [],
                "foreign-same-scope" => [Line(lineId)],
                "foreign-ambiguous-line" => [Line(otherLineId), Line(otherLineId)],
                _ => [Line(otherLineId)],
            },
            Revisions = scenario == "foreign-ambiguous-revision" ? [expansion, expansion with { Text = "α😀β" }] : [expansion],
        };
        var foreignObject = new NativeObject
        {
            Id = new(EntityKind.PhysicalObject, "foreign"), Surfaces = [foreignSurface],
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated",
            Objects = foreign ? [local, foreignObject] : [local],
        };

        static NativeLine Line(EntityId id) => new()
        {
            Id = id, RegionId = default, FrameRef = default,
        };
    }

    private static string Cache(DirectoryInfo directory, byte[] bytes)
    {
        var path = Path.Combine(directory.CreateSubdirectory("images").FullName, "view.cache");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
}
