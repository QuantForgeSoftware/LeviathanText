using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Application.Tests;

public sealed class ReviewPacketFrameTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lt-review-frames-").FullName;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Review_packet_crops_only_exact_local_frames_in_line_order(bool derivative)
    {
        var primary = Capture("generated-primary", SKColors.Red);
        var secondary = Capture("generated-secondary", SKColors.Lime,
            derivative ? new EntityId(EntityKind.Derivative, "generated-secondary-pixels") : null);
        var remoteId = new EntityId(EntityKind.Capture, "generated-remote");
        var remote = secondary with { Id = remoteId, Frame = secondary.Frame with { ImageRef = remoteId },
            ImageLocation = "https://generated.invalid/no-review-download.png" };
        var primaryLine = Line("generated-primary-line", primary.Frame.ImageRef);
        var secondaryLine = Line("generated-secondary-line", secondary.Frame.ImageRef);
        var anotherPrimary = Line("generated-another-primary", primary.Frame.ImageRef);
        var unknown = Line("generated-unregistered", new EntityId(EntityKind.Derivative, "generated-unavailable"));
        var noPlacement = Line("generated-unplaced", default);
        var remoteLine = Line("generated-remote-line", remote.Frame.ImageRef);
        var project = Project([primary, secondary, remote], [primaryLine, secondaryLine, unknown, remoteLine, anotherPrimary, noPlacement]);
        var native = NativeJson.Save(project);
        var beforePrimary = File.ReadAllBytes(primary.ImageLocation);
        var beforeSecondary = File.ReadAllBytes(secondary.ImageLocation);

        var output = Path.Combine(_root, "packet");
        var result = ReviewPacketBuilder.Build(project, output);
        Assert.Equal(native, NativeJson.Save(project));
        Assert.Equal(beforePrimary, File.ReadAllBytes(primary.ImageLocation));
        Assert.Equal(beforeSecondary, File.ReadAllBytes(secondary.ImageLocation));
        var html = File.ReadAllText(result.IndexPath);
        var firstRow = html.IndexOf($"data-line=\"{primaryLine.Id}\"", StringComparison.Ordinal);
        var secondRow = html.IndexOf($"data-line=\"{secondaryLine.Id}\"", StringComparison.Ordinal);
        var thirdRow = html.IndexOf($"data-line=\"{anotherPrimary.Id}\"", StringComparison.Ordinal);
        Assert.True(0 <= firstRow && firstRow < secondRow && secondRow < thirdRow);
        Assert.Equal(SKColors.Red, Pixel(output, primaryLine));
        Assert.Equal(SKColors.Lime, Pixel(output, secondaryLine));
        Assert.Equal(SKColors.Red, Pixel(output, anotherPrimary));
        Assert.Equal(3, result.LineCount);
        Assert.Equal(3, result.Skipped);
        Assert.Equal(3, Directory.GetFiles(Path.Combine(output, "crops"), "*.png").Length);
        foreach (var omitted in new[] { unknown, remoteLine, noPlacement })
        {
            Assert.DoesNotContain($"data-line=\"{omitted.Id}\"", html);
            Assert.False(File.Exists(Path.Combine(output, "crops", omitted.Id + ".png")));
        }
    }

    [Fact]
    public void Review_packet_refuses_a_matching_local_frame_with_wrong_recorded_checksum()
    {
        var capture = Capture("generated-mismatch", SKColors.Lime);
        var before = File.ReadAllBytes(capture.ImageLocation);
        capture = capture with { Frame = capture.Frame with { ImageChecksum = new Checksum { Algorithm = "sha256", Digest = new string('0', 64) } } };
        var project = Project([capture], [Line("generated-line", capture.Frame.ImageRef)]);
        var output = Path.Combine(_root, "refused");
        var error = Assert.Throws<LeviathanException>(() => ReviewPacketBuilder.Build(project, output));
        Assert.Equal(ErrorCode.ChecksumMismatch, error.Error.Code);
        Assert.Equal(before, File.ReadAllBytes(capture.ImageLocation));
        Assert.Empty(Directory.GetFiles(Path.Combine(output, "crops"), "*.png"));
    }

    private NativeCapture Capture(string value, SKColor color, EntityId? frame = null)
    {
        var id = new EntityId(EntityKind.Capture, value);
        var path = Path.Combine(_root, value + ".png");
        using var bitmap = new SKBitmap(40, 24);
        using (var canvas = new SKCanvas(bitmap)) canvas.Clear(color);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var bytes = encoded.ToArray();
        File.WriteAllBytes(path, bytes);
        return new NativeCapture { Id = id, ImageLocation = path, WidthPx = 40, HeightPx = 24,
            Frame = new CoordinateFrame { ImageRef = frame ?? id, ImageChecksum = ImageDecoder.ChecksumOf(bytes) } };
    }

    private static NativeLine Line(string value, EntityId frame) => new()
    {
        Id = new EntityId(EntityKind.Line, value), RegionId = default, FrameRef = frame,
        Polygon = [new(10, 5), new(30, 5), new(30, 16), new(10, 16)],
    };

    private static NativeProject Project(IReadOnlyList<NativeCapture> captures, IReadOnlyList<NativeLine> lines) => new()
    {
        Id = new EntityId(EntityKind.Collection, "generated-review"), Name = "Generated review crop frames",
        Objects = [new NativeObject { Id = new EntityId(EntityKind.PhysicalObject, "generated-review"),
            Surfaces = [new NativeSurface { Id = new EntityId(EntityKind.Surface, "generated-review"), Kind = "page",
                Captures = captures, Regions = [], Lines = lines }] }],
    };

    private static SKColor Pixel(string output, NativeLine line)
    {
        using var crop = SKBitmap.Decode(Path.Combine(output, "crops", line.Id + ".png"));
        Assert.NotNull(crop);
        return crop.GetPixel(crop.Width / 2, crop.Height / 2);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
