using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreForeignFrameCommandTests
{
    [Theory]
    [InlineData("line-foreign", false)]
    [InlineData("region-foreign", false)]
    [InlineData("line-foreign-same-surface-id", false)]
    [InlineData("region-foreign-same-surface-id", false)]
    [InlineData("local-same-surface-id", true)]
    [InlineData("unresolved-same-surface-id", true)]
    [InlineData("ambiguous-same-surface-id", true)]
    [InlineData("local-secondary", true)]
    [InlineData("local-derivative", true)]
    [InlineData("unresolved", true)]
    [InlineData("capture-id-only", true)]
    [InlineData("ambiguous-foreign", true)]
    [InlineData("unplaced", true)]
    public void Forced_restore_refuses_a_uniquely_claimed_foreign_frame(string scenario, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-restore-frame-");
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
        var primary = Capture("primary", new EntityId(EntityKind.Capture, "primary"));
        var secondary = Capture("secondary", new EntityId(EntityKind.Capture, "secondary"));
        var derivative = Capture("derivative-carrier", new EntityId(EntityKind.Derivative, "registered-local"));
        var foreign = Capture("foreign-carrier", new EntityId(EntityKind.Derivative, "foreign-frame"));
        var selected = scenario switch
        {
            "line-foreign" or "region-foreign" or "ambiguous-foreign" or "line-foreign-same-surface-id"
                or "region-foreign-same-surface-id" or "ambiguous-same-surface-id" => foreign.Frame.ImageRef,
            "local-secondary" => secondary.Frame.ImageRef,
            "local-derivative" or "local-same-surface-id" => derivative.Frame.ImageRef,
            "unresolved" or "unresolved-same-surface-id" => new EntityId(EntityKind.Capture, "outside-inventory"),
            "capture-id-only" => foreign.Id,
            "unplaced" => default,
            _ => primary.Frame.ImageRef,
        };
        var region = new NativeRegion
        {
            Id = new EntityId(EntityKind.Region, "region"),
            FrameRef = scenario is "line-foreign" or "line-foreign-same-surface-id" ? primary.Frame.ImageRef : selected,
            Polygon = [new PointD(1, 1), new PointD(6, 1), new PointD(6, 6)],
        };
        var surface = new NativeSurface
        {
            Id = new EntityId(EntityKind.Surface, "local"), Kind = "page",
            Captures = [primary, secondary, derivative], Regions = [region],
            Lines =
            [
                new NativeLine
                {
                    Id = new EntityId(EntityKind.Line, "line"), RegionId = region.Id,
                    FrameRef = scenario is "region-foreign" or "region-foreign-same-surface-id" ? primary.Frame.ImageRef : selected,
                    Baseline = [new PointD(1, 4), new PointD(6, 4)],
                },
            ],
        };
        var other = new NativeSurface
        {
            Id = scenario.EndsWith("-same-surface-id", StringComparison.Ordinal) ? surface.Id : new(EntityKind.Surface, "other"),
            Kind = "page",
            Captures = scenario is "ambiguous-foreign" or "ambiguous-same-surface-id"
                ? [foreign, Capture("second-carrier", foreign.Frame.ImageRef)] : [foreign],
            Regions = [], Lines = [],
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated",
            Objects = [new NativeObject { Id = new(EntityKind.PhysicalObject, "generated"), Surfaces = [surface, other] }],
        };
    }

    private static NativeCapture Capture(string id, EntityId frame) => new()
    {
        Id = new EntityId(EntityKind.Capture, id), ImageLocation = id + ".png",
        Frame = new CoordinateFrame
        {
            ImageRef = frame, ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "generated" },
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
