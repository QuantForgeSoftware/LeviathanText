using LeviathanText.Contracts;
using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class BodyProfileSlopedRunTests
{
    [Fact]
    public void Regular_sloped_body_produces_registered_lines_with_one_correction()
    {
        using var page = new SKBitmap(600, 800);
        using (var canvas = new SKCanvas(page))
        {
            canvas.Clear(SKColors.White);
            using var paint = new SKPaint { Color = SKColors.Black, StrokeWidth = 7, IsAntialias = false };
            for (int row = 0; row < 25; row++)
            {
                float y = 85 + 24 * row;
                canvas.DrawLine(50, y + 10, 550, y - 10, paint);
            }
        }
        var existing = FusedLayout();
        var originalPixels = LineCropper.ChecksumOfBitmap(page);

        var proposal = Assert.IsType<BodyProfileLineRecovery.SlopedRun>(
            BodyProfileLineRecovery.ProposeSlopedRun(page, existing));

        Assert.Equal(25, proposal.Lines.Count);
        Assert.Equal(299.5, proposal.Correction.AnchorX);
        Assert.InRange(proposal.Correction.VerticalPixelsPerColumn, -0.051, -0.029);
        Assert.Equal(50, proposal.Correction.SampleMinX);
        Assert.Equal(549, proposal.Correction.SampleMaxX);
        Assert.All(proposal.Lines, box =>
        {
            Assert.Equal(50, box.Left);
            Assert.Equal(550, box.Right);
            Assert.InRange(box.Height, 20, 31);
            LineSlopeCropper.Validate(page.Width, page.Height,
                [new(box.Left, box.Top), new(box.Right, box.Top), new(box.Right, box.Bottom), new(box.Left, box.Bottom)],
                proposal.Correction);
        });
        Assert.All(proposal.Lines.Zip(proposal.Lines.Skip(1)), pair =>
            Assert.Equal(pair.First.Bottom, pair.Second.Top));
        Assert.Equal(originalPixels, LineCropper.ChecksumOfBitmap(page));
        Assert.Equal(FusedLayout(), existing);
    }

    [Fact]
    public void Blank_or_unfused_geometry_abstains()
    {
        using var page = new SKBitmap(600, 800);
        page.Erase(SKColors.White);

        Assert.Null(BodyProfileLineRecovery.ProposeSlopedRun(page, FusedLayout()));
        Assert.Null(BodyProfileLineRecovery.ProposeSlopedRun(page, FusedLayout()[..12]));
    }

    [Theory]
    [InlineData(10, true, true)]
    [InlineData(-10, true, true)]
    [InlineData(2, true, false)]
    [InlineData(10, false, false)]
    public void Trying_a_second_detector_requires_coherent_tilt_and_an_oversized_crop(
        int rise, bool fused, bool expected)
    {
        using var page = new SKBitmap(600, 800);
        using var canvas = new SKCanvas(page);
        using var paint = new SKPaint { Color = SKColors.Black, StrokeWidth = 7 };
        canvas.Clear(SKColors.White);
        for (int row = 0; row < 25; row++)
        {
            float y = 85 + 24 * row;
            canvas.DrawLine(50, y + rise, 550, y - rise, paint);
        }
        canvas.Flush();

        var rectangles = fused ? FusedLayout() : FusedLayout()[..12];
        Assert.Equal(expected, BodyProfileLineRecovery.HasFusedSlopedLines(page, ToLines(rectangles), 600, 800));
    }

    [Fact]
    public void Switching_requires_a_shorter_tallest_crop_without_fewer_crops()
    {
        var primary = ToLines(FusedLayout());
        var shorter = primary.Select(line => line with { Bottom = Math.Min(line.Bottom, line.Top + 20) }).ToArray();

        Assert.True(BodyProfileLineRecovery.ShortensTallestCropWithoutLosingRows(primary, shorter, 600, 800));
        Assert.False(BodyProfileLineRecovery.ShortensTallestCropWithoutLosingRows(primary, shorter[1..], 600, 800));
        Assert.False(BodyProfileLineRecovery.ShortensTallestCropWithoutLosingRows(primary, primary, 600, 800));
        Assert.False(BodyProfileLineRecovery.ShortensTallestCropWithoutLosingRows(primary, [], 600, 800));
        shorter[0] = shorter[0] with { Right = shorter[0].Left };
        Assert.False(BodyProfileLineRecovery.ShortensTallestCropWithoutLosingRows(primary, shorter, 600, 800));
        shorter[0] = shorter[0] with { Right = 601 };
        Assert.False(BodyProfileLineRecovery.ShortensTallestCropWithoutLosingRows(primary, shorter, 600, 800));
    }

    private static DetectedLine[] ToLines(IEnumerable<SKRectI> rectangles) =>
        rectangles.Select((box, index) => new DetectedLine
        {
            Id = new EntityId(EntityKind.Line, $"row{index}"),
            Left = box.Left,
            Right = box.Right,
            Top = box.Top,
            Bottom = box.Bottom,
            OrderIndex = index,
        }).ToArray();

    private static SKRectI[] FusedLayout()
    {
        var rows = Enumerable.Range(0, 12)
            .Select(i => new SKRectI(50, 76 + 48 * i, 550, 94 + 48 * i)).ToArray();
        return [.. rows, new(50, 120, 550, 193), new(50, 252, 550, 328), new(50, 605, 550, 685)];
    }
}
