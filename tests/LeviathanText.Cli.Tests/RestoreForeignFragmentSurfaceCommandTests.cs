using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreForeignFragmentSurfaceCommandTests
{
    [Theory]
    [InlineData("foreign", false)]
    [InlineData("duplicate-object-id", false)]
    [InlineData("unresolved", true)]
    [InlineData("ambiguous-foreign", true)]
    [InlineData("normal-local", true)]
    [InlineData("local-precedence", true)]
    [InlineData("empty-legacy", true)]
    public void Force_restore_checks_uniquely_foreign_fragment_surface_ownership(string scenario, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("lt-restore-fragment-owner-");
        try
        {
            var backup = root.CreateSubdirectory("backup");
            var live = root.CreateSubdirectory("live");
            var source = Path.Combine(backup.FullName, "store.db");
            var target = Path.Combine(live.FullName, "store.db");
            var incoming = Generated(scenario);
            using (var store = new LocalStore(source))
            {
                store.SaveProject(incoming);
                if (scenario == "normal-local")
                {
                    var obj = incoming.Objects[0];
                    var fragment = new ProjectService(store).AddFragment(store.LoadProject(incoming.Id)!, obj.Id,
                        surfaceIds: [obj.Surfaces[0].Id]).Fragment;
                    Assert.Equal(obj.Surfaces[0].Id, Assert.Single(fragment.SurfaceIds));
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

    private static NativeProject Generated(string scenario)
    {
        var local = Surface("local");
        var foreign = Surface("foreign");
        var fragment = new NativeFragment
        {
            Id = new(EntityKind.Fragment, "generated"),
            SurfaceIds = scenario switch
            {
                "empty-legacy" => [],
                "unresolved" => [new(EntityKind.Surface, "outside-inventory")],
                _ => [foreign.Id],
            },
        };
        var owner = new NativeObject
        {
            Id = new(EntityKind.PhysicalObject, "local"),
            Surfaces = scenario == "local-precedence" ? [local, foreign] : [local],
            Fragments = scenario == "normal-local" ? [] : [fragment],
        };
        var sibling = new NativeObject
        {
            Id = scenario == "duplicate-object-id" ? owner.Id : new(EntityKind.PhysicalObject, "foreign"),
            Surfaces = scenario == "ambiguous-foreign" ? [foreign, foreign with { Kind = "duplicate" }] : [foreign],
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated", Objects = [owner, sibling],
        };
    }

    private static NativeSurface Surface(string suffix) => new()
    {
        Id = new(EntityKind.Surface, suffix), Kind = "page", Captures = [], Regions = [], Lines = [],
    };

    private static string Cache(DirectoryInfo directory, byte[] bytes)
    {
        var path = Path.Combine(directory.CreateSubdirectory("images").FullName, "view.cache");
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
