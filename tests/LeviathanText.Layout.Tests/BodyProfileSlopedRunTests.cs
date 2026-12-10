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
    [InlineData(false)]
    [InlineData(true)]
    public void Paper_grid_recovers_supported_gaps_and_leaves_a_complete_body_alone(bool missingTail)
    {
        using var page = new SKBitmap(600, 800);
        using var canvas = new SKCanvas(page);
        using var paper = new SKPaint { Color = SKColors.AntiqueWhite };
        using var ink = new SKPaint { Color = SKColors.Black, StrokeWidth = 6 };
        canvas.Clear(SKColors.DarkSlateGray);
        canvas.DrawRect(new SKRect(55, 45, 548, 747), paper);
        for (int row = 0; row < 28; row++)
        {
            float y = 96 + 22 * row;
            for (int x = 75; x < 515; x += 22)
                canvas.DrawLine(x, y - .026f * (x - 300), x + 17, y - .026f * (x + 17 - 300), ink);
        }
        canvas.Flush();
        var complete = Enumerable.Range(0, 28).Select(i => new SKRectI(45, 86 + 22 * i, 552, 106 + 22 * i)).ToArray();
        var missing = complete.Where((_, i) => i is not (5 or 6 or 13 or 22) && (!missingTail || i < 22)).ToArray();
        var original = LineCropper.ChecksumOfBitmap(page);

        var recovered = Assert.IsType<BodyProfileLineRecovery.SlopedRun>(
            BodyProfileLineRecovery.ProposePaperSupportedGrid(page, missing));

        Assert.Equal(28, recovered.Lines.Count);
        Assert.InRange(recovered.Correction.VerticalPixelsPerColumn, -.04, -.014);
        Assert.All(recovered.Lines.Zip(recovered.Lines.Skip(1)), pair =>
            Assert.True(pair.First.Bottom <= pair.Second.Top));
        Assert.Null(BodyProfileLineRecovery.ProposePaperSupportedGrid(page, complete));
        Assert.Equal(original, LineCropper.ChecksumOfBitmap(page));
    }

    [Fact]
    public void Extending_a_supported_grid_preserves_prefix_pixels_and_ignores_facing_page_ink()
    {
        using var page = PaperTailPage();
        var fitted = PaperTailFit(Enumerable.Range(0, 20).Select(i => 100 + 24 * i));
        var sourceChecksum = LineCropper.ChecksumOfBitmap(page);

        var extended = BodyProfileLineRecovery.ExtendPaperGrid(page, fitted, 1, 700, 12);

        Assert.Equal(20, extended.Lines.Count);
        Assert.Equal(fitted.Run.Lines, extended.Lines.Take(fitted.Run.Lines.Count));
        Assert.All(extended.Lines, line => Assert.Equal((50, 450), (line.Left, line.Right)));
        Assert.Equal(fitted.Run.Correction with { SourceBand = extended.Correction.SourceBand }, extended.Correction);
        Assert.Equal(fitted.Run.Correction.SourceBand.Top, extended.Correction.SourceBand.Top);
        Assert.True(extended.Correction.SourceBand.Bottom > fitted.Run.Correction.SourceBand.Bottom);
        foreach (var row in fitted.Run.Lines)
        {
            SKPoint[] polygon = [new(row.Left, row.Top), new(row.Right, row.Top),
                new(row.Right, row.Bottom), new(row.Left, row.Bottom)];
            var before = Assert.IsType<LineCropper.ExtractedLine>(LineSlopeCropper.TryExtract(page, polygon, fitted.Run.Correction));
            var after = Assert.IsType<LineCropper.ExtractedLine>(LineSlopeCropper.TryExtract(page, polygon, extended.Correction));
            using (before.Bitmap)
            using (after.Bitmap)
                Assert.Equal(before.DerivativeChecksum, after.DerivativeChecksum);
        }
        Assert.All(extended.Lines.Zip(extended.Lines.Skip(1)), pair => Assert.True(pair.First.Bottom <= pair.Second.Top));
        Assert.Equal(sourceChecksum, LineCropper.ChecksumOfBitmap(page));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Unsupported_or_disconnected_tail_keeps_the_accepted_grid(bool disconnected)
    {
        using var page = PaperTailPage();
        var centers = Enumerable.Range(0, 16).Select(i => 100 + 24 * i);
        if (disconnected)
            centers = centers.Concat([508, 532, 556]); // The next expected row at 484 is absent.
        var fitted = PaperTailFit(centers);

        Assert.Same(fitted.Run, BodyProfileLineRecovery.ExtendPaperGrid(page, fitted, 1, 700, 12));
    }

    private static SKBitmap PaperTailPage()
    {
        var page = new SKBitmap(600, 800);
        using var canvas = new SKCanvas(page);
        canvas.Clear(SKColors.AntiqueWhite);
        using var ink = new SKPaint { Color = SKColors.Black, StrokeWidth = 5 };
        for (int i = 0; i < 20; i++)
            canvas.DrawLine(65, 100 + 24 * i - .03f * (65 - 299.5f),
                435, 100 + 24 * i - .03f * (435 - 299.5f), ink);
        for (int y = 80; y < 700; y += 12)
            canvas.DrawLine(495, y, 595, y, ink);
        canvas.Flush();
        return page;
    }

    private static BodyProfileLineRecovery.PaperGridFit PaperTailFit(IEnumerable<int> supportedCenters)
    {
        var profile = new double[800];
        foreach (int center in supportedCenters)
            for (int y = center - 3; y <= center + 3; y++)
                profile[y] = .2 - .04 * Math.Abs(y - center);
        var aligned = Enumerable.Range(0, 6).Select(_ => (double[])profile.Clone()).ToArray();
        // Strong unrelated stripes outside the accepted body's core cannot widen it.
        for (int y = 80; y < 700; y += 12)
            aligned[^1][y] = .8;
        var centers = Enumerable.Range(0, 16).Select(i => 100 + 24 * i).ToArray();
        var rows = centers.Select(y => new SKRectI(50, y - 10, 450, y + 10)).ToArray();
        var correction = new LineSlopeCropper.Correction(new(50, 76, 450, 484), 50, 449, 299.5, -.03);
        return new(new(rows, correction), centers, profile, [0, 1, 2, 3, 4], aligned,
            24, .2, -.03, 299.5, (50, 450));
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
