using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreCurrentL1ReferenceCommandTests
{
    [Theory]
    [InlineData("other-line", false)]
    [InlineData("wrong-layer", false)]
    [InlineData("missing-local", false)]
    [InlineData("valid", true)]
    [InlineData("unassigned", true)]
    [InlineData("ambiguous-legacy", true)]
    [InlineData("parent-other-line", false)]
    [InlineData("parent-wrong-layer", false)]
    [InlineData("parent-valid", true)]
    [InlineData("parent-unresolved", true)]
    [InlineData("parent-ambiguous", true)]
    [InlineData("self-cycle", false)]
    [InlineData("two-node-cycle", false)]
    [InlineData("cycle-with-ambiguous-node", true)]
    [InlineData("branched-history", true)]
    [InlineData("annotation-utf16-end", false)]
    [InlineData("annotation-exact-end", true)]
    [InlineData("annotation-end-boundary", true)]
    [InlineData("annotation-unresolved", true)]
    [InlineData("annotation-ambiguous", true)]
    [InlineData("annotation-historical-l2", true)]
    [InlineData("confidence-utf16-end", false)]
    [InlineData("confidence-exact-end", true)]
    [InlineData("confidence-empty-end", true)]
    public void Forced_restore_checks_native_revision_bindings_and_scalar_ranges(string scenario, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-restore-l1-").FullName;
        try
        {
            var backup = Directory.CreateDirectory(Path.Combine(root, "backup")).FullName;
            var live = Directory.CreateDirectory(Path.Combine(root, "live")).FullName;
            var source = Path.Combine(backup, "store.db");
            var target = Path.Combine(live, "store.db");
            var incoming = Project(scenario);
            if (scenario is "other-line" or "wrong-layer")
            {
                var exportedLine = LineCsv.Export(incoming).Split('\n')[1];
                Assert.Equal("ln-current,surf-generated,col-,L1Diplomatic,,0,0,", exportedLine.TrimEnd('\r'));
                Assert.Contains("UNRELATED-READING", NativeJson.Save(incoming), StringComparison.Ordinal);
            }
            using (var store = new LocalStore(source)) store.SaveProject(incoming);
            using (var store = new LocalStore(target))
                store.SaveProject(new NativeProject { Id = new(EntityKind.Collection, "retained"), Name = "Retained", Objects = [] });
            var sourceImage = Cache(backup, [1, 2, 3]);
            var targetImage = Cache(live, [4, 5, 6]);
            var manifest = Path.Combine(backup, "backup-manifest.json");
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

            var exit = Program.Main(["--store", target, "restore", backup, "--force"]);

            Assert.Equal(sourceBefore, Hash(source));
            Assert.Equal(manifestBefore, Hash(manifest));
            Assert.Equal(sourceImageBefore, Hash(sourceImage));
            Assert.Equal(accepted ? sourceBefore : targetBefore, Hash(target));
            Assert.Equal(accepted ? sourceImageBefore : targetImageBefore, Hash(targetImage));
            Assert.Equal(accepted ? 0 : 1, exit);
            Assert.Single(Directory.GetDirectories(live));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static NativeProject Project(string scenario)
    {
        var current = new EntityId(EntityKind.Line, "current");
        var other = new EntityId(EntityKind.Line, "other");
        var revision = new TextRevision
        {
            Id = new(EntityKind.TranscriptionRevision, "target"),
            ScopeId = scenario == "other-line" ? other : current,
            Layer = scenario == "wrong-layer" ? TextLayer.L0RawRecognition : TextLayer.L1Diplomatic,
            Text = "UNRELATED-READING",
            CreatedAt = DateTimeOffset.UnixEpoch,
            Author = new AgentRef { Id = "generated", IsModel = false },
        };
        var parent = revision with
        {
            Id = new(EntityKind.TranscriptionRevision, "parent"),
            ScopeId = scenario == "parent-other-line" ? other : current,
            Layer = scenario == "parent-wrong-layer" ? TextLayer.L0RawRecognition : TextLayer.L1Diplomatic,
            Text = "EARLIER-READING",
        };
        if (scenario.StartsWith("parent-", StringComparison.Ordinal))
            revision = revision with { ParentRevisionId = parent.Id };
        if (scenario == "self-cycle")
            revision = revision with { ParentRevisionId = revision.Id };
        if (scenario is "two-node-cycle" or "cycle-with-ambiguous-node")
        {
            revision = revision with { ParentRevisionId = parent.Id };
            parent = parent with { ParentRevisionId = revision.Id };
        }
        var sibling = revision with
        {
            Id = new(EntityKind.TranscriptionRevision, "sibling"),
            ParentRevisionId = parent.Id,
        };
        if (scenario == "branched-history")
            revision = revision with { ParentRevisionId = parent.Id };
        var annotationScenario = scenario.StartsWith("annotation-", StringComparison.Ordinal);
        if (annotationScenario)
            revision = revision with { Text = "α😀" };
        var editorial = revision with
        {
            Id = new(EntityKind.TranscriptionRevision, "editorial"),
            Layer = TextLayer.L2Editorial,
        };
        var recognition = revision with
        {
            Id = new(EntityKind.TranscriptionRevision, "recognition"),
            Layer = TextLayer.L0RawRecognition,
            Text = scenario == "confidence-empty-end" ? "" : "α😀",
            GraphemeConfidences =
            [
                new GraphemeConfidenceSpan
                {
                    Range = new ScalarRange(0, scenario switch
                    {
                        "confidence-utf16-end" => 3,
                        "confidence-empty-end" => 0,
                        _ => 2,
                    }),
                    Confidence = Confidence.None,
                },
            ],
        };
        var annotation = new Annotation
        {
            Id = new(EntityKind.Annotation, "generated"),
            AnchoredRevisionId = scenario switch
            {
                "annotation-unresolved" => new EntityId(EntityKind.TranscriptionRevision, "outside-inventory"),
                "annotation-historical-l2" => editorial.Id,
                _ => revision.Id,
            },
            Range = scenario switch
            {
                "annotation-utf16-end" or "annotation-unresolved" or "annotation-ambiguous" => new ScalarRange(0, 3),
                "annotation-end-boundary" => new ScalarRange(2, 2),
                _ => new ScalarRange(0, 2),
            },
            Kind = scenario == "annotation-end-boundary" ? AnnotationKind.WordBoundary : AnnotationKind.Unclear,
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"),
            Name = "Generated",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = [new NativeSurface
                {
                    Id = new(EntityKind.Surface, "generated"),
                    Kind = "page",
                    Captures = [], Regions = [],
                    Lines =
                    [
                        new NativeLine
                        {
                            Id = current, FrameRef = default, RegionId = default,
                            DiplomaticRevisionId = scenario == "unassigned" ? null : revision.Id,
                        },
                        new NativeLine { Id = other, FrameRef = default, RegionId = default },
                    ],
                    Revisions = scenario switch
                    {
                        "missing-local" => [],
                        "ambiguous-legacy" => [revision, revision with { ScopeId = other }],
                        "parent-other-line" or "parent-wrong-layer" or "parent-valid" => [parent, revision],
                        "parent-ambiguous" => [parent, parent with { ScopeId = other }, revision],
                        "two-node-cycle" => [parent, revision],
                        "cycle-with-ambiguous-node" => [parent, parent with { ParentRevisionId = null }, revision],
                        "branched-history" => [parent, sibling, revision],
                        "annotation-ambiguous" => [revision, revision with { Text = "LONG" }],
                        "annotation-historical-l2" => [revision, editorial],
                        "confidence-utf16-end" or "confidence-exact-end" or "confidence-empty-end" => [revision, recognition],
                        _ => [revision],
                    },
                    Annotations = annotationScenario ? [annotation] : [],
                }],
            }],
        };
    }

    private static string Cache(string directory, byte[] bytes)
    {
        var images = Directory.CreateDirectory(Path.Combine(directory, "images")).FullName;
        var image = Path.Combine(images, "view.cache");
        File.WriteAllBytes(image, bytes);
        return image;
    }

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
}
