using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class BodyProfileFacingLeafTrimTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Continuous_gutter_trims_only_the_facing_side_of_the_sloped_body(bool mirrored)
    {
        using var page = DrawLeaves(mirrored: mirrored);
        var proposal = CreateProposal();
        var originalPixels = LineCropper.ChecksumOfBitmap(page);

        var trimmed = BodyProfileLineRecovery.TrimFacingLeaf(page, proposal);

        Assert.NotSame(proposal, trimmed);
        Assert.Same(proposal.Correction, trimmed.Correction);
        Assert.Equal(proposal.Lines.Count, trimmed.Lines.Count);
        foreach (var (original, line) in proposal.Lines.Zip(trimmed.Lines))
        {
            Assert.Equal(original.Top, line.Top);
            Assert.Equal(original.Bottom, line.Bottom);
            if (mirrored)
            {
                Assert.Equal(original.Left, line.Left);
                Assert.InRange(line.Right, 435, 466);
            }
            else
            {
                Assert.InRange(line.Left, 94, 125);
                Assert.Equal(original.Right, line.Right);
            }
            LineSlopeCropper.Validate(page.Width, page.Height,
                [new(line.Left, line.Top), new(line.Right, line.Top), new(line.Right, line.Bottom), new(line.Left, line.Bottom)],
                trimmed.Correction);
        }
        Assert.Equal(originalPixels, LineCropper.ChecksumOfBitmap(page));
    }

    [Fact]
    public void Interrupted_fold_or_unwritten_neighbor_abstains()
    {
        using var interrupted = DrawLeaves(continuousGutter: false);
        using var emptyNeighbor = DrawLeaves(facingInk: false);
        var proposal = CreateProposal();

        Assert.Same(proposal, BodyProfileLineRecovery.TrimFacingLeaf(interrupted, proposal));
        Assert.Same(proposal, BodyProfileLineRecovery.TrimFacingLeaf(emptyNeighbor, proposal));
    }

    [Fact]
    public void Two_supported_gutters_or_nonuniform_crop_widths_abstain()
    {
        using var twoFolds = DrawLeaves(secondGutter: true);
        using var oneFold = DrawLeaves();
        var proposal = CreateProposal();
        var lines = proposal.Lines.ToArray();
        var first = lines[0];
        lines[0] = new(first.Left + 20, first.Top, first.Right, first.Bottom);
        var nonuniform = proposal with { Lines = lines };

        Assert.Same(proposal, BodyProfileLineRecovery.TrimFacingLeaf(twoFolds, proposal));
        Assert.Same(nonuniform, BodyProfileLineRecovery.TrimFacingLeaf(oneFold, nonuniform));
    }

    private static BodyProfileLineRecovery.SlopedRun CreateProposal()
    {
        var rows = Enumerable.Range(0, 22)
            .Select(i => new SKRectI(8, 143 + i * 21, 552, 162 + i * 21)).ToArray();
        var correction = new LineSlopeCropper.Correction(new(8, 118, 552, 625), 8, 551, 279.5, 0.023);
        return new(rows, correction);
    }

    private static SKBitmap DrawLeaves(bool mirrored = false, bool continuousGutter = true,
        bool facingInk = true, bool secondGutter = false)
    {
        var page = new SKBitmap(560, 740);
        using var canvas = new SKCanvas(page);
        canvas.Clear(new SKColor(242, 242, 242));
        if (mirrored)
        {
            canvas.Translate(page.Width, 0);
            canvas.Scale(-1, 1);
        }

        using var fold = new SKPaint { Color = new SKColor(29, 29, 29) };
        canvas.DrawRect(106, 105, 8, continuousGutter ? 550 : 145, fold);
        if (secondGutter)
            canvas.DrawRect(446, 105, 8, 550, fold);

        using var pen = new SKPaint { Color = SKColors.Black };
        for (int row = 0; row < 22; row++)
        {
            int top = 148 + 21 * row;
            if (facingInk)
                DrawWriting(21, 84, top);
            DrawWriting(137, 421, top);
            if (secondGutter)
                DrawWriting(475, 539, top);
        }
        return page;

        void DrawWriting(int left, int right, int top)
        {
            for (int x = left; x < right; x += 8)
                canvas.DrawRect(x, top + (x / 8 % 3), 5, 6, pen);
        }
    }
}
