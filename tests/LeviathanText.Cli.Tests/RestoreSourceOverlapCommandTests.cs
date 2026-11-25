using System.Security.Cryptography;

namespace LeviathanText.Cli.Tests;

public sealed class RestoreSourceOverlapCommandTests
{
    [Theory]
    [InlineData("manifest")]
    [InlineData("alias")]
    [InlineData("derived-images")]
    [InlineData("sibling")]
    public void Restore_writes_only_outside_its_selected_backup(string scenario)
    {
        if (scenario == "alias" && OperatingSystem.IsWindows()) return;
        var root = Directory.CreateTempSubdirectory("lt-restore-overlap-").FullName;
        try
        {
            var seed = Directory.CreateDirectory(Path.Combine(root, "seed")).FullName;
            var seedDb = Path.Combine(seed, "store.db");
            Assert.Equal(0, Program.Main(["--store", seedDb, "project", "new", "Generated restore source"]));
            var seedImages = Directory.CreateDirectory(Path.Combine(seed, "images")).FullName;
            File.WriteAllBytes(Path.Combine(seedImages, "capture.cache"), [1, 3, 5]);

            var live = Directory.CreateDirectory(Path.Combine(root, "live")).FullName;
            var backup = Path.Combine(live, scenario == "derived-images" ? "images" : "backup");
            Assert.Equal(0, Program.Main(["--store", seedDb, "backup", backup]));
            var before = Snapshot(backup);
            string target;
            if (scenario == "alias")
            {
                var alias = Path.Combine(live, "alias");
                Directory.CreateSymbolicLink(alias, "backup");
                target = Path.Combine(alias, "backup-manifest.json");
            }
            else if (scenario == "manifest")
            {
                target = Path.Combine(backup, "backup-manifest.json");
            }
            else if (scenario == "sibling")
            {
                target = Path.Combine(live, "backup-sibling", "store.db");
            }
            else
            {
                target = Path.Combine(live, "store.db");
            }

            var result = Program.Main(["--store", seedDb, "restore", backup, "--into", target, "--force"]);

            Assert.Equal(before, Snapshot(backup));
            if (scenario == "sibling")
            {
                Assert.Equal(0, result);
                Assert.Equal(File.ReadAllBytes(Path.Combine(backup, "store.db")), File.ReadAllBytes(target));
                Assert.Equal(new byte[] { 1, 3, 5 }, File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(target)!, "images", "capture.cache")));
            }
            else
            {
                Assert.Equal(1, result);
                if (scenario == "derived-images") Assert.False(File.Exists(target));
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static (string Path, string Digest)[] Snapshot(string root) =>
        Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Select(path => (Path.GetRelativePath(root, path), Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))))
            .OrderBy(item => item.Item1, StringComparer.Ordinal)
            .ToArray();
}
