using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreForeignRetractionCommandTests
{
    [Theory]
    [InlineData("foreign-same-object", false)]
    [InlineData("foreign-other-object", false)]
    [InlineData("foreign-duplicate-surface-id", false)]
    [InlineData("foreign-ambiguous", true)]
    [InlineData("unresolved", true)]
    [InlineData("also-local", true)]
    [InlineData("ordinary-retraction", true)]
    public void Force_restore_refuses_only_unique_foreign_retraction_targets(string scenario, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-restore-retraction-");
        try
        {
            var backup = root.CreateSubdirectory("backup");
            var live = root.CreateSubdirectory("live");
            var source = Path.Combine(backup.FullName, "store.db");
            var target = Path.Combine(live.FullName, "store.db");
            var (project, annotationId, lineId) = Generated(scenario);
            using (var store = new LocalStore(source))
            {
                store.SaveProject(project);
                var stored = store.LoadProject(project.Id)!;
                var service = new TranscriptionService(store);
                if (scenario == "ordinary-retraction")
                    stored = service.RetractAnnotation(stored, annotationId, "ordinary reviewer").Project;
                if (!accepted || scenario == "ordinary-retraction")
                {
                    if (scenario != "foreign-duplicate-surface-id")
                        Assert.Equal(!accepted, service.AnnotationsFor(stored, lineId).Any(a => a.Id == annotationId));
                    var csvRow = Assert.Single(AnnotationCsv.Export(stored).Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1));
                    Assert.Equal(accepted ? "true" : "false", csvRow.Split(',')[11]);
                }
            }
            using (var store = new LocalStore(target))
                store.SaveProject(new NativeProject { Id = new(EntityKind.Collection, "retained"), Name = "Retained", Objects = [] });
            var sourceImage = Cache(backup, [1, 2, 3]);
            var targetImage = Cache(live, [4, 5, 6]);
            var manifest = Path.Combine(backup.FullName, "backup-manifest.json");
            var sourceBefore = File.ReadAllBytes(source);
            var targetBefore = File.ReadAllBytes(target);
            var sourceImageBefore = File.ReadAllBytes(sourceImage);
            var targetImageBefore = File.ReadAllBytes(targetImage);
            File.WriteAllText(manifest, JsonSerializer.Serialize(new
            {
                storeChecksum = Convert.ToHexString(SHA256.HashData(sourceBefore)),
                images = new[] { new { name = "view.cache", sha256 = Convert.ToHexString(SHA256.HashData(sourceImageBefore)), size = 3 } },
            }));
            var manifestBefore = File.ReadAllBytes(manifest);

            var exit = Program.Main(["--store", target, "restore", backup.FullName, "--force"]);

            Assert.Equal(sourceBefore, File.ReadAllBytes(source));
            Assert.Equal(manifestBefore, File.ReadAllBytes(manifest));
            Assert.Equal(sourceImageBefore, File.ReadAllBytes(sourceImage));
            var published = File.ReadAllBytes(target).AsSpan().SequenceEqual(sourceBefore)
                && File.ReadAllBytes(targetImage).AsSpan().SequenceEqual(sourceImageBefore);
            Assert.True(exit == (accepted ? 0 : 1) && published == accepted,
                $"Scenario {scenario}: expected acceptance {accepted}, actual exit {exit}, exact DB and image published {published}.");
            Assert.Equal(accepted ? sourceBefore : targetBefore, File.ReadAllBytes(target));
            Assert.Equal(accepted ? sourceImageBefore : targetImageBefore, File.ReadAllBytes(targetImage));
            Assert.Single(live.GetDirectories());
        }
        finally { root.Delete(recursive: true); }
    }

    private static (NativeProject Project, EntityId AnnotationId, EntityId LineId) Generated(string scenario)
    {
        var line = new EntityId(EntityKind.Line, "annotated");
        var revision = new TextRevision
        {
            Id = new(EntityKind.TranscriptionRevision, "generated"),
            ScopeId = line, Layer = TextLayer.L1Diplomatic,
            Author = new AgentRef { Id = "generated", IsModel = false },
            CreatedAt = DateTimeOffset.UnixEpoch, Text = "αβ",
        };
        var annotation = new Annotation
        {
            Id = new(EntityKind.Annotation, "generated"), AnchoredRevisionId = revision.Id,
            Kind = AnnotationKind.Unclear, Range = new ScalarRange(0, 1),
        };
        var annotationSurface = new NativeSurface
        {
            Id = new(EntityKind.Surface, "annotated"), Kind = "page", Captures = [], Regions = [],
            Lines = [new NativeLine { Id = line, RegionId = default, FrameRef = default, DiplomaticRevisionId = revision.Id }],
            Revisions = [revision],
            Annotations = scenario == "foreign-ambiguous" ? [annotation, annotation with { Description = "other claim" }] : [annotation],
        };
        // Retraction locality depends on the shared annotation ID. Its local claim
        // has its own valid anchor so it does not also test foreign revision ownership.
        var ledgerLine = new EntityId(EntityKind.Line, "ledger-line");
        var ledgerRevision = revision with { Id = new(EntityKind.TranscriptionRevision, "ledger-revision"), ScopeId = ledgerLine };
        var ledger = new NativeSurface
        {
            Id = scenario == "foreign-duplicate-surface-id" ? annotationSurface.Id : new(EntityKind.Surface, "ledger"),
            Kind = "page", Captures = [], Regions = [],
            Lines = scenario == "also-local" ? [new NativeLine
            {
                Id = ledgerLine, RegionId = default, FrameRef = default, DiplomaticRevisionId = ledgerRevision.Id,
            }] : [],
            Revisions = scenario == "also-local" ? [ledgerRevision] : [],
            Annotations = scenario == "also-local" ? [annotation with { AnchoredRevisionId = ledgerRevision.Id }] : [],
            AnnotationRetractions = scenario == "ordinary-retraction" ? [] :
            [
                new AnnotationRetraction
                {
                    Id = "generated-retraction", Reviewer = "generated", At = DateTimeOffset.UnixEpoch,
                    AnnotationId = scenario == "unresolved" ? new(EntityKind.Annotation, "outside-inventory") : annotation.Id,
                },
            ],
        };
        var owner = new NativeObject
        {
            Id = new(EntityKind.PhysicalObject, "generated"),
            Surfaces = scenario is "foreign-other-object" or "foreign-duplicate-surface-id" ? [ledger] : [ledger, annotationSurface],
        };
        var project = new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated",
            Objects = scenario is "foreign-other-object" or "foreign-duplicate-surface-id"
                ? [owner, new NativeObject { Id = new(EntityKind.PhysicalObject, "other"), Surfaces = [annotationSurface] }]
                : [owner],
        };
        return (project, annotation.Id, line);
    }

    private static string Cache(DirectoryInfo directory, byte[] bytes)
    {
        var path = Path.Combine(directory.CreateSubdirectory("images").FullName, "view.cache");
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
