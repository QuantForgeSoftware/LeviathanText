using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreForeignParentCommandTests
{
    [Theory]
    [InlineData("foreign-scope", false)]
    [InlineData("foreign-layer", false)]
    [InlineData("foreign-both", false)]
    [InlineData("foreign-same-shape", true)]
    [InlineData("cross-surface-cycle", false)]
    [InlineData("cross-surface-cycle-duplicate-surface-id", false)]
    [InlineData("cross-surface-cycle-ambiguous-parent", true)]
    [InlineData("cross-surface-cycle-ambiguous-child", true)]
    [InlineData("foreign-ambiguous", true)]
    [InlineData("local-precedence", true)]
    [InlineData("unresolved", true)]
    public void Force_restore_checks_only_provable_foreign_parent_conflicts(string scenario, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-restore-parent-");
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
        var line = new EntityId(EntityKind.Line, "local");
        var foreignLine = new EntityId(EntityKind.Line, "foreign");
        var crossSurfaceCycle = scenario.StartsWith("cross-surface-cycle", StringComparison.Ordinal);
        var parent = new TextRevision
        {
            Id = new(EntityKind.TranscriptionRevision, "parent"),
            ScopeId = line,
            Layer = TextLayer.L1Diplomatic,
            Author = new AgentRef { Id = "generated", IsModel = false },
            CreatedAt = DateTimeOffset.UnixEpoch,
            Text = "older",
        };
        var child = parent with
        {
            Id = new(EntityKind.TranscriptionRevision, "child"),
            ParentRevisionId = parent.Id,
            CreatedAt = DateTimeOffset.UnixEpoch.AddSeconds(1),
            Text = "current",
        };
        var foreignParent = parent with
        {
            ScopeId = crossSurfaceCycle || scenario is "foreign-layer" or "foreign-same-shape" ? line : foreignLine,
            Layer = crossSurfaceCycle || scenario is "foreign-scope" or "foreign-same-shape"
                ? TextLayer.L1Diplomatic : TextLayer.L2Editorial,
            ParentRevisionId = crossSurfaceCycle ? child.Id : null,
        };
        var local = new NativeSurface
        {
            Id = new(EntityKind.Surface, "local"), Kind = "page", Captures = [], Regions = [],
            Lines = [new NativeLine { Id = line, RegionId = default, FrameRef = default, DiplomaticRevisionId = child.Id }],
            Revisions = scenario == "local-precedence" ? [parent, child] : [child],
        };
        var foreign = new NativeSurface
        {
            Id = scenario == "cross-surface-cycle-duplicate-surface-id" ? local.Id : new(EntityKind.Surface, "foreign"),
            Kind = "page", Captures = [], Regions = [],
            Lines = [new NativeLine { Id = foreignLine, RegionId = default, FrameRef = default }],
            Revisions = scenario switch
            {
                "unresolved" => [],
                "foreign-ambiguous" or "cross-surface-cycle-ambiguous-parent" => [foreignParent, foreignParent with { Text = "other claim" }],
                _ => [foreignParent],
            },
        };
        var localObject = new NativeObject { Id = new(EntityKind.PhysicalObject, "local"), Surfaces = [local] };
        var foreignObject = new NativeObject { Id = new(EntityKind.PhysicalObject, "foreign"), Surfaces = [foreign] };
        var ambiguous = new NativeObject
        {
            Id = new(EntityKind.PhysicalObject, "other-child"),
            Surfaces = [foreign with
            {
                Id = new(EntityKind.Surface, "other-child"), Lines = [], Revisions = [child with { ParentRevisionId = null }],
            }],
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated",
            Objects = scenario == "cross-surface-cycle-ambiguous-child"
                ? [localObject, foreignObject, ambiguous] : [localObject, foreignObject],
        };
    }

    private static string Cache(DirectoryInfo directory, byte[] bytes)
    {
        var path = Path.Combine(directory.CreateSubdirectory("images").FullName, "view.cache");
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
