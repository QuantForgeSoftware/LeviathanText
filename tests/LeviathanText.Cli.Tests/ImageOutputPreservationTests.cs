using System.Runtime.InteropServices;
using System.Text.Json;
using SkiaSharp;

namespace LeviathanText.Cli.Tests;

public sealed class ImageOutputPreservationTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lt-image-output-").FullName;
    private const UnixFileMode ExistingMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead;
    private const UnixFileMode PrivateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    [Theory]
    [InlineData("binarize", "output-link")]
    [InlineData("binarize", "parent-link")]
    [InlineData("binarize", "input-link")]
    [InlineData("dewarp", "output-link")]
    [InlineData("dewarp", "parent-link")]
    [InlineData("dewarp", "input-link")]
    [InlineData("segment", "output-link")]
    [InlineData("segment", "parent-link")]
    [InlineData("segment", "input-link")]
    public void Symbolic_aliases_cannot_overwrite_source_pixels(string command, string alias)
    {
        if (OperatingSystem.IsWindows()) return; // Generated Unix symbolic-link cases.
        var original = WriteSource(command);
        var before = File.ReadAllBytes(original);
        var input = original;
        string output;
        if (alias == "output-link")
        {
            output = Path.Combine(_root, "output-alias");
            File.CreateSymbolicLink(output, original);
        }
        else if (alias == "parent-link")
        {
            var parent = Path.Combine(_root, "parent-alias");
            Directory.CreateSymbolicLink(parent, Path.GetDirectoryName(original)!);
            output = Path.Combine(parent, Path.GetFileName(original));
        }
        else
        {
            input = Path.Combine(_root, "input-alias.png");
            File.CreateSymbolicLink(input, original);
            output = original;
        }

        var exit = Run(command, input, output);
        Assert.Equal(before, File.ReadAllBytes(original));
        Assert.Equal(1, exit);
        AssertNoStage();
    }

    [Theory]
    [InlineData("binarize")]
    [InlineData("dewarp")]
    [InlineData("segment")]
    public void Hardlinked_destination_is_replaced_without_writing_the_source_inode(string command)
    {
        if (!OperatingSystem.IsMacOS() && !OperatingSystem.IsLinux()) return;
        var source = WriteSource(command);
        var output = Path.Combine(_root, "hardlink-output");
        File.SetUnixFileMode(source, ExistingMode);
        Assert.Equal(0, Link(source, output)); // One filesystem call on the generated files. No external process.
        var before = File.ReadAllBytes(source);
        Assert.Equal(before, File.ReadAllBytes(output));

        var exit = Run(command, source, output);
        Assert.Equal(before, File.ReadAllBytes(source));
        Assert.Equal(ExistingMode, File.GetUnixFileMode(source));
        Assert.Equal(0, exit);
        Assert.False(before.SequenceEqual(File.ReadAllBytes(output)));
        Assert.Equal(PrivateMode, File.GetUnixFileMode(output));
        AssertResult(command, output);
        AssertNoStage();
    }

    [Theory]
    [InlineData("binarize")]
    [InlineData("dewarp")]
    [InlineData("segment")]
    public void Ordinary_existing_destination_keeps_overwrite_with_private_replacement_permissions(string command)
    {
        var source = WriteSource(command);
        var output = Path.Combine(_root, "ordinary-output");
        File.WriteAllText(output, "old independent output");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(output, ExistingMode);
        var before = File.ReadAllBytes(source);

        Assert.Equal(0, Run(command, source, output));
        Assert.Equal(before, File.ReadAllBytes(source));
        if (!OperatingSystem.IsWindows()) Assert.Equal(PrivateMode, File.GetUnixFileMode(output));
        AssertResult(command, output);
        AssertNoStage();
    }

    [Theory]
    [InlineData("binarize", true)]
    [InlineData("dewarp", true)]
    [InlineData("segment", false)]
    public void Existing_parent_creation_policy_is_preserved(string command, bool createsParent)
    {
        var source = WriteSource(command);
        var parent = Path.Combine(_root, "not-created");
        var output = Path.Combine(parent, "result");
        var before = File.ReadAllBytes(source);

        Assert.Equal(createsParent ? 0 : 1, Run(command, source, output));
        Assert.Equal(createsParent, Directory.Exists(parent));
        Assert.Equal(before, File.ReadAllBytes(source));
        if (createsParent)
        {
            AssertResult(command, output);
            if (!OperatingSystem.IsWindows()) Assert.Equal(PrivateMode, File.GetUnixFileMode(output));
        }
        AssertNoStage();
    }

    [Fact]
    public void Distinct_input_symlink_remains_supported_and_destination_links_refuse()
    {
        if (OperatingSystem.IsWindows()) return;
        var source = WriteSource("segment");
        var alias = Path.Combine(_root, "input-link.png");
        var output = Path.Combine(_root, "regular.json");
        File.CreateSymbolicLink(alias, source);
        var before = File.ReadAllBytes(source);
        Assert.Equal(0, Run("segment", alias, output));
        AssertResult("segment", output);
        var exactOutput = File.ReadAllBytes(output);
        var rejected = Path.Combine(_root, "output-link.json");
        File.CreateSymbolicLink(rejected, output);
        Assert.Equal(1, Run("segment", source, rejected));
        Assert.Equal(exactOutput, File.ReadAllBytes(output));
        Assert.Equal(before, File.ReadAllBytes(source));
        AssertNoStage();
    }

    private static void AssertResult(string command, string output)
    {
        if (command == "segment")
        {
            using var json = JsonDocument.Parse(File.ReadAllBytes(output));
            Assert.Equal("bbox", json.RootElement.GetProperty("type").GetString());
            Assert.True(json.RootElement.GetProperty("lines").GetArrayLength() > 0);
            return;
        }
        using var image = SKBitmap.Decode(output);
        Assert.NotNull(image);
        if (command == "dewarp") Assert.Equal(48, image.Height);
        else Assert.True(image.GetPixel(0, 0) == SKColors.White || image.GetPixel(0, 0) == SKColors.Black);
    }

    private string WriteSource(string command)
    {
        var dir = Directory.CreateDirectory(Path.Combine(_root, "source")).FullName;
        var path = Path.Combine(dir, "input.png");
        using var bitmap = new SKBitmap(180, 100);
        bitmap.Erase(SKColors.White);
        if (command == "dewarp")
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                int center = 20 + x * 20 / (bitmap.Width - 1);
                for (int y = center - 2; y <= center + 2; y++) bitmap.SetPixel(x, y, SKColors.Black);
            }
        }
        else
        {
            using var canvas = new SKCanvas(bitmap);
            using var paint = new SKPaint { Color = command == "binarize" ? new SKColor(86, 86, 86) : SKColors.Black };
            for (int i = 0; i < 3; i++) canvas.DrawRect(new SKRect(15, 15 + i * 25, 165, 23 + i * 25), paint);
        }
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private int Run(string command, string input, string output)
    {
        string[] flags = command switch { "segment" => ["--format", "json"], "dewarp" => ["--height", "48"], _ => [] };
        return LeviathanText.Cli.Program.Main(["--store", Path.Combine(_root, "generated.db"), "image", command, input, output, .. flags]);
    }

    private void AssertNoStage() => Assert.Empty(Directory.GetFiles(_root, ".lt-image-*.tmp", SearchOption.AllDirectories));

    [DllImport("libc", EntryPoint = "link", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int Link(string original, string destination);

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
