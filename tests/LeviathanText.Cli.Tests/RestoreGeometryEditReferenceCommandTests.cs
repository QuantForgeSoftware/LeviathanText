using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreGeometryEditReferenceCommandTests
{
    [Theory]
    [InlineData("foreign-line", false)]
    [InlineData("foreign-region", false)]
    [InlineData("local-line", true)]
    [InlineData("local-region", true)]
    [InlineData("local-precedence", true)]
    [InlineData("unresolved", true)]
    [InlineData("ambiguous-foreign", true)]
    [InlineData("deleted-legacy", true)]
    [InlineData("no-target", true)]
    public void Forced_restore_refuses_foreign_geometry_history_before_publication(string scenario, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-restore-geometry-edit-");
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

    static NativeProject Generated(string scenario)
    {
        var lineId = new EntityId(EntityKind.Line, "edited-line");
        var regionId = new EntityId(EntityKind.Region, "edited-region");
        var local = new NativeSurface
        {
            Id = new(EntityKind.Surface, "local"), Kind = "page", Captures = [], Regions = [], Lines = [],
            GeometryEdits =
            [
                new GeometryEdit
                {
                    Id = "generated-edit", Kind = GeometryEditKind.LineGeometry, At = DateTimeOffset.UnixEpoch,
                    Author = "generated", LineId = Target(scenario, lineId), RegionId = RegionTarget(scenario, regionId),
                },
            ],
        };
        var foreign = new NativeSurface
        {
            Id = new(EntityKind.Surface, "foreign"), Kind = "page", Captures = [],
            Regions = [new NativeRegion { Id = regionId, FrameRef = default }],
            Lines = [new NativeLine { Id = lineId, RegionId = default, FrameRef = default }],
        };
        if (scenario is "local-line" or "local-region" or "local-precedence")
        {
            local = local with
            {
                Regions = scenario == "local-line" ? [] : [new NativeRegion { Id = regionId, FrameRef = default }],
                Lines = scenario == "local-region" ? [] : [new NativeLine { Id = lineId, RegionId = default, FrameRef = default }],
            };
        }
        if (scenario == "ambiguous-foreign")
            foreign = foreign with { Lines = [foreign.Lines[0], foreign.Lines[0] with { Direction = TextDirection.Rtl }] };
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

    static EntityId? Target(string scenario, EntityId id) => scenario switch
    {
        "no-target" or "foreign-region" or "local-region" => null,
        "deleted-legacy" => new EntityId(EntityKind.Line, "deleted-before-current-inventory"),
        "unresolved" => new EntityId(EntityKind.Line, "outside-inventory"),
        _ => id,
    };

    static EntityId? RegionTarget(string scenario, EntityId id) =>
        scenario is "foreign-region" or "local-region" ? id : null;

    static string Cache(DirectoryInfo directory, byte[] bytes)
    {
        var path = Path.Combine(directory.CreateSubdirectory("images").FullName, "view.cache");
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
