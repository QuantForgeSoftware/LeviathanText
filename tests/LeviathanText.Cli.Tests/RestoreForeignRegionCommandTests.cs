using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreForeignRegionCommandTests
{
    [Theory]
    [InlineData("unique-foreign", false)]
    [InlineData("foreign-other-object", false)]
    [InlineData("foreign-same-surface-id", false)]
    [InlineData("local-same-surface-id", true)]
    [InlineData("unresolved-same-surface-id", true)]
    [InlineData("ambiguous-same-surface-id", true)]
    [InlineData("ambiguous-foreign", true)]
    [InlineData("also-local", true)]
    [InlineData("unresolved", true)]
    [InlineData("none", true)]
    [InlineData("local-mixed-frame", true)]
    public void Forced_restore_refuses_a_uniquely_resolved_foreign_region(string scenario, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-restore-region-");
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
            Assert.Equal(accepted ? sourceBefore : targetBefore, Hash(target));
            Assert.Equal(accepted ? sourceImageBefore : targetImageBefore, Hash(targetImage));
            Assert.Equal(accepted ? 0 : 1, exit);
            Assert.Single(live.GetDirectories());
        }
        finally { root.Delete(recursive: true); }
    }

    private static NativeProject Generated(string scenario)
    {
        var primary = Capture("primary");
        var secondary = Capture("secondary");
        var own = Region("own", primary.Id);
        var elsewhere = Region("elsewhere", secondary.Id);
        var selected = scenario switch
        {
            "unique-foreign" or "foreign-other-object" or "ambiguous-foreign" or "also-local"
                or "foreign-same-surface-id" or "ambiguous-same-surface-id" => elsewhere.Id,
            "unresolved" or "unresolved-same-surface-id" => new EntityId(EntityKind.Region, "outside-inventory"),
            "none" => default,
            _ => own.Id,
        };
        var local = new NativeSurface
        {
            Id = new(EntityKind.Surface, "local"), Kind = "page",
            Captures = [primary, secondary], Regions = scenario == "also-local" ? [own, elsewhere with { FrameRef = primary.Id }] : [own],
            Lines =
            [
                new NativeLine
                {
                    Id = new(EntityKind.Line, "line"), RegionId = selected,
                    FrameRef = scenario == "local-mixed-frame" ? secondary.Id : primary.Id,
                    Baseline = [new PointD(1, 4), new PointD(6, 4)],
                },
            ],
        };
        var other = new NativeSurface
        {
            Id = scenario.EndsWith("-same-surface-id", StringComparison.Ordinal) ? local.Id : new(EntityKind.Surface, "other"),
            Kind = "page", Captures = [],
            Regions = scenario is "ambiguous-foreign" or "ambiguous-same-surface-id" ? [elsewhere, elsewhere] : [elsewhere],
            Lines = [],
        };
        // The foreign region's pixel frame is intentionally unresolved on its own surface:
        // it is separate from the positively foreign RegionId edge under test.
        var foreign = other with { Regions = other.Regions.Select(region => region with { FrameRef = default }).ToArray() };
        var owner = new NativeObject { Id = new(EntityKind.PhysicalObject, "generated"), Surfaces = [local, foreign] };
        IReadOnlyList<NativeObject> objects = scenario is "foreign-other-object" or "foreign-same-surface-id"
            ? [owner with { Surfaces = [local] }, new NativeObject { Id = new(EntityKind.PhysicalObject, "other"), Surfaces = [foreign] }]
            : [owner];
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated", Objects = objects,
        };
    }

    private static NativeRegion Region(string id, EntityId frame) => new()
    {
        Id = new(EntityKind.Region, id), FrameRef = frame,
        Polygon = [new PointD(1, 1), new PointD(6, 1), new PointD(6, 6)],
    };

    private static NativeCapture Capture(string id) => new()
    {
        Id = new(EntityKind.Capture, id), ImageLocation = id + ".png",
        Frame = new CoordinateFrame
        {
            ImageRef = new(EntityKind.Capture, id),
            ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "generated" },
        },
    };

    private static string Cache(DirectoryInfo directory, byte[] bytes)
    {
        var path = Path.Combine(directory.CreateSubdirectory("images").FullName, "view.cache");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
}
