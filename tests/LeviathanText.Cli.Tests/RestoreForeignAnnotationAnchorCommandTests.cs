using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreForeignAnnotationAnchorCommandTests
{
    [Theory]
    [InlineData("known-foreign", false)]
    [InlineData("duplicate-surface-id", false)]
    [InlineData("unresolved", true)]
    [InlineData("ambiguous-revision", true)]
    [InlineData("missing-line", true)]
    [InlineData("ambiguous-line", true)]
    [InlineData("line-on-different-surface-from-revision", true)]
    [InlineData("surface-scope", true)]
    [InlineData("local-historical-l2", true)]
    [InlineData("local-precedence", true)]
    public void Force_restore_refuses_only_an_anchor_with_a_proven_foreign_line_owner(string scenario, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-restore-annotation-anchor-");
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

    private static NativeProject Generated(string scenario)
    {
        var localLine = new EntityId(EntityKind.Line, "local");
        var foreignLine = new EntityId(EntityKind.Line, "foreign");
        var localSurfaceId = new EntityId(EntityKind.Surface, "local");
        var foreignSurfaceId = scenario == "duplicate-surface-id" ? localSurfaceId : new(EntityKind.Surface, "foreign");
        var anchor = new TextRevision
        {
            Id = new(EntityKind.TranscriptionRevision, "anchor"),
            ScopeId = scenario == "surface-scope" ? foreignSurfaceId : foreignLine,
            Layer = TextLayer.L1Diplomatic, Text = "αβ", CreatedAt = DateTimeOffset.UnixEpoch,
            Author = new AgentRef { Id = "generated", IsModel = false },
        };
        var annotation = new Annotation
        {
            Id = new(EntityKind.Annotation, "generated"), AnchoredRevisionId = anchor.Id,
            Kind = AnnotationKind.Unclear, Range = new ScalarRange(0, 1),
        };
        var line = new NativeLine { Id = foreignLine, FrameRef = default, RegionId = default };
        var local = new NativeSurface
        {
            Id = localSurfaceId, Kind = "page", Captures = [], Regions = [],
            Lines = scenario is "ambiguous-line" or "line-on-different-surface-from-revision"
                ? [line, line with { Id = localLine }] : [line with { Id = localLine }],
            Revisions = scenario is "local-historical-l2" or "local-precedence"
                ? [anchor with { ScopeId = localLine, Layer = TextLayer.L2Editorial }] : [],
            Annotations = [annotation],
        };
        var foreign = new NativeSurface
        {
            Id = foreignSurfaceId, Kind = "page", Captures = [], Regions = [],
            Lines = scenario is "missing-line" or "line-on-different-surface-from-revision" ? [] : [line],
            Revisions = scenario switch
            {
                "unresolved" or "local-historical-l2" => [],
                "ambiguous-revision" => [anchor, anchor with { Text = "other claim" }],
                _ => [anchor],
            },
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated",
            Objects =
            [
                new NativeObject { Id = new(EntityKind.PhysicalObject, "local"), Surfaces = [local] },
                new NativeObject { Id = new(EntityKind.PhysicalObject, "foreign"), Surfaces = [foreign] },
            ],
        };
    }

    private static string Cache(DirectoryInfo directory, byte[] bytes)
    {
        var path = Path.Combine(directory.CreateSubdirectory("images").FullName, "view.cache");
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
