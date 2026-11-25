using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Application.Tests;

public sealed class ReviewPacketOutputTests : IDisposable
{
    private const string Header = "line_id,surface_id,decision,corrected_text,notes,revision_id\n";
    private readonly string _root = Directory.CreateTempSubdirectory("lt-review-output-").FullName;
    private static readonly EntityId LineId = new(EntityKind.Line, "generated-output");
    private static readonly EntityId SurfaceId = new(EntityKind.Surface, "generated-output");

    [Fact]
    public void Existing_packet_keeps_returned_reviewer_decisions_and_crop_bytes()
    {
        var project = Project(Path.Combine(_root, "source.png"));
        var output = Path.Combine(_root, "packet");
        var packet = ReviewPacketBuilder.Build(project, output);
        var returned = Header + $"{LineId},{SurfaceId},correct,ἀβγ,generated review note,\n";
        File.WriteAllText(packet.DecisionsPath, returned);
        var before = Snapshot(output);

        var error = Record.Exception(() => ReviewPacketBuilder.Build(project, output));
        Assert.Equal(returned, File.ReadAllText(packet.DecisionsPath));
        Assert.Equal(before, Snapshot(output));
        AssertOccupied(error);
    }

    [Fact]
    public void Source_at_the_exact_crop_output_is_never_truncated()
    {
        var output = Path.Combine(_root, "packet");
        var path = Path.Combine(output, "crops", LineId + ".png");
        var project = Project(path);
        var before = File.ReadAllBytes(path);
        var native = NativeJson.Save(project);

        var error = Record.Exception(() => ReviewPacketBuilder.Build(project, output));
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Equal(native, NativeJson.Save(project));
        Assert.False(File.Exists(Path.Combine(output, "index.html")));
        Assert.False(File.Exists(Path.Combine(output, "decisions.csv")));
        AssertOccupied(error);
    }

    [Theory]
    [InlineData("crop")]
    [InlineData("index")]
    [InlineData("dangling-decisions")]
    [InlineData("crop-directory")]
    public void Symbolic_output_aliases_leave_exact_targets_untouched(string alias)
    {
        if (OperatingSystem.IsWindows()) return; // Generated Unix symlinks; exclusive file creation is platform-neutral.
        var output = Directory.CreateDirectory(Path.Combine(_root, "packet")).FullName;
        var outside = Directory.CreateDirectory(Path.Combine(_root, "outside")).FullName;
        var source = Path.Combine(outside, LineId + ".png");
        var missing = Path.Combine(outside, "not-created.csv");
        var project = Project(source);
        var original = File.ReadAllBytes(source);
        var crops = Path.Combine(output, "crops");
        var link = alias switch
        {
            "crop" => Path.Combine(Directory.CreateDirectory(crops).FullName, LineId + ".png"),
            "index" => Path.Combine(output, "index.html"),
            "dangling-decisions" => Path.Combine(output, "decisions.csv"),
            _ => crops,
        };
        if (alias == "crop-directory") Directory.CreateSymbolicLink(link, outside);
        else File.CreateSymbolicLink(link, alias == "dangling-decisions" ? missing : source);
        var before = Directory.GetFileSystemEntries(output).Order().ToArray();

        var error = Record.Exception(() => ReviewPacketBuilder.Build(project, output));
        Assert.Equal(original, File.ReadAllBytes(source));
        Assert.False(File.Exists(missing));
        Assert.Equal(before, Directory.GetFileSystemEntries(output).Order().ToArray());
        AssertOccupied(error);
    }

    [Theory]
    [InlineData("index-directory")]
    [InlineData("decisions-directory")]
    [InlineData("crops-file")]
    [InlineData("occupied-crops")]
    public void Reserved_output_names_refuse_before_creating_other_files(string occupancy)
    {
        var output = Directory.CreateDirectory(Path.Combine(_root, "packet")).FullName;
        var project = Project(Path.Combine(_root, "source.png"));
        if (occupancy == "index-directory") Directory.CreateDirectory(Path.Combine(output, "index.html"));
        else if (occupancy == "decisions-directory") Directory.CreateDirectory(Path.Combine(output, "decisions.csv"));
        else if (occupancy == "crops-file") File.WriteAllText(Path.Combine(output, "crops"), "generated occupied file");
        else File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(output, "crops")).FullName, "unrelated.png"),
            "generated occupied crop namespace");
        var before = Snapshot(output);

        var error = Record.Exception(() => ReviewPacketBuilder.Build(project, output));
        Assert.Equal(before, Snapshot(output));
        AssertOccupied(error);
    }

    [Theory]
    [InlineData("empty-root")]
    [InlineData("empty-crops")]
    [InlineData("unrelated-root-file")]
    public void Existing_unoccupied_output_directories_still_build(string setup)
    {
        var output = Directory.CreateDirectory(Path.Combine(_root, "packet")).FullName;
        var unrelated = Path.Combine(output, "retain.txt");
        if (setup == "empty-crops") Directory.CreateDirectory(Path.Combine(output, "crops"));
        if (setup == "unrelated-root-file") File.WriteAllText(unrelated, "preserve exact unrelated text");
        var project = Project(Path.Combine(_root, "source.png"));

        var result = ReviewPacketBuilder.Build(project, output);
        Assert.Equal(1, result.LineCount);
        Assert.Equal(Header, File.ReadAllText(result.DecisionsPath));
        Assert.True(File.Exists(result.IndexPath));
        Assert.Single(Directory.GetFiles(Path.Combine(output, "crops")));
        if (setup == "unrelated-root-file") Assert.Equal("preserve exact unrelated text", File.ReadAllText(unrelated));
    }

    private static void AssertOccupied(Exception? error)
    {
        var refused = Assert.IsType<LeviathanException>(error);
        Assert.Equal(ErrorCode.RejectedPath, refused.Error.Code);
        Assert.Equal("review-packet-output", refused.Error.Scope);
    }

    private static string[] Snapshot(string directory) => Directory.GetFileSystemEntries(directory, "*", SearchOption.AllDirectories)
        .Order().Select(entry => Directory.Exists(entry) ? entry + "/" : entry + ":" + Convert.ToHexString(File.ReadAllBytes(entry))).ToArray();

    private static NativeProject Project(string image)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(image)!);
        using var bitmap = new SKBitmap(40, 24);
        using (var canvas = new SKCanvas(bitmap)) canvas.Clear(SKColors.Red);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var bytes = encoded.ToArray();
        File.WriteAllBytes(image, bytes);
        var id = new EntityId(EntityKind.Capture, "generated-output");
        var capture = new NativeCapture { Id = id, ImageLocation = image, WidthPx = 40, HeightPx = 24,
            Frame = new CoordinateFrame { ImageRef = id, ImageChecksum = ImageDecoder.ChecksumOf(bytes) } };
        var line = new NativeLine { Id = LineId, RegionId = default, FrameRef = id,
            Polygon = [new(10, 5), new(30, 5), new(30, 16), new(10, 16)] };
        return new NativeProject { Id = new EntityId(EntityKind.Collection, "generated-output"), Name = "Generated output collision",
            Objects = [new NativeObject { Id = new EntityId(EntityKind.PhysicalObject, "generated-output"),
                Surfaces = [new NativeSurface { Id = SurfaceId, Kind = "page", Captures = [capture], Regions = [], Lines = [line] }] }] };
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
