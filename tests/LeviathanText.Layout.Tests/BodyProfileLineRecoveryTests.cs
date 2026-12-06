using LeviathanText.Contracts;
using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class BodyProfileLineRecoveryTests
{
    [Fact]
    public void Replaces_a_severely_incomplete_body_with_ordered_non_overlapping_crops()
    {
        using var page = Manuscript();
        var prior = Prior(8);
        var recovered = BodyProfileLineRecovery.Recover(page, prior);

        Assert.Equal($"selected+{BodyProfileLineRecovery.Method}", recovered.Method);
        Assert.NotEqual(prior.ParametersHash, recovered.ParametersHash);
        Assert.Equal(30, recovered.Lines.Count);
        Assert.Equal(Enumerable.Range(0, 30), recovered.Lines.Select(line => line.OrderIndex));
        Assert.Equal(30, recovered.Lines.Select(line => line.Id).Distinct().Count());
        for (int i = 0; i < recovered.Lines.Count; i++)
        {
            var line = recovered.Lines[i];
            Assert.InRange(RowCenter(i), line.Top + 2, line.Bottom - 2);
            Assert.InRange(line.Left, 60, 84);
            Assert.InRange(line.Right, 514, 540);
            if (i > 0)
                Assert.Equal(recovered.Lines[i - 1].Bottom, line.Top);
        }
    }

    [Theory]
    [InlineData(23, false)]
    [InlineData(0, true)]
    public void Preserves_the_original_for_small_deficits_or_two_writing_blocks(int oldRows, bool twoColumns)
    {
        using var page = Manuscript(twoColumns);
        var prior = Prior(oldRows);

        Assert.Same(prior, BodyProfileLineRecovery.Recover(page, prior));
    }

    [Fact]
    public void Trims_a_wide_crop_and_preserves_its_line_identity_and_vertical_bounds()
    {
        using var page = Manuscript();
        var prior = Prior(2);
        var wide = prior.Lines[0] with { Left = 1, Right = 600 };
        var narrow = prior.Lines[1] with { Left = 180, Right = 420 };

        var result = BodyProfileLineRecovery.TrimHorizontalMargins(page, prior with { Lines = [wide, narrow] });

        Assert.Equal($"selected+{BodyProfileLineRecovery.HorizontalTrimMethod}", result.Method);
        var trimmed = result.Lines[0];
        Assert.Equal(wide with { Left = trimmed.Left, Right = trimmed.Right }, trimmed);
        Assert.InRange(trimmed.Left, 60, 84);
        Assert.InRange(trimmed.Right, 514, 540);
        Assert.Same(narrow, result.Lines[1]);
    }

    private static LayoutResult Prior(int count) => new(Enumerable.Range(0, count).Select(i => new DetectedLine
    {
        Id = new EntityId(EntityKind.Region, $"old{i}"),
        Left = 84, Right = 515, Top = RowCenter(i) - 7, Bottom = RowCenter(i) + 7, OrderIndex = i,
    }).ToArray(), "selected", "frozen");

    private static int RowCenter(int i) => 95 + 20 * i;

    private static SKBitmap Manuscript(bool twoColumns = false)
    {
        var page = new SKBitmap(600, 800, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(page);
        using var stroke = new SKPaint { Color = SKColors.Black };
        canvas.Clear(SKColors.White);
        for (int i = 0; i < 30; i++)
        {
            for (int x = 84; x < 515; x += 12)
            {
                if (twoColumns && x is >= 240 and <= 360)
                    continue;
                canvas.DrawRect(x, RowCenter(i) - 4 + x % 5, 8, 8, stroke);
            }
        }
        return page;
    }
}
