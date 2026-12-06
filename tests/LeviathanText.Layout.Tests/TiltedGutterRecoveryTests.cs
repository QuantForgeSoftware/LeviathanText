using LeviathanText.Contracts;
using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class TiltedGutterRecoveryTests
{
    [Theory]
    [InlineData(false, 12)]
    [InlineData(true, 10)]
    public void Maps_the_frozen_split_in_column_reading_order(bool rightToLeft, int firstRegionRows)
    {
        using var page = DrawPage(tilted: true);
        var strict = Ordinary(16, page.Width);
        int maskedSides = 0;

        var result = TiltedGutterRecovery.Recover(page, strict, rightToLeft,
            bitmap => Ordinary(maskedSides++ == 0 ? 12 : 10, bitmap.Width));

        var split = Assert.IsType<TiltedColumnSplit>(result.TiltedSplit);
        Assert.Equal(2, maskedSides);
        Assert.True(split.TopX + 24 < split.BottomX);
        Assert.Equal(firstRegionRows, split.FirstRegionLineCount);
        Assert.Equal(22, result.Lines.Count);
        Assert.Equal(Enumerable.Range(0, 22), result.Lines.Select(row => row.OrderIndex));
        Assert.Equal(rightToLeft,
            result.Lines[0].Left > result.Lines[firstRegionRows].Left);
        Assert.Null(result.ColumnBoundary);
    }

    [Fact]
    public void Returns_the_original_instance_when_the_guard_rejects_imbalanced_sides()
    {
        using var page = DrawPage(tilted: true);
        var strict = Ordinary(16, page.Width);
        int maskedSides = 0;

        var result = TiltedGutterRecovery.Recover(page, strict, rightToLeft: false,
            bitmap => Ordinary(maskedSides++ == 0 ? 8 : 17, bitmap.Width));

        Assert.Equal(2, maskedSides);
        Assert.Same(strict, result);
    }

    [Fact]
    public void Does_not_mask_a_continuous_writing_column()
    {
        using var page = DrawPage(tilted: false);
        var strict = Ordinary(16, page.Width);

        var result = TiltedGutterRecovery.Recover(page, strict, rightToLeft: false,
            _ => throw new InvalidOperationException("A gutter should not be proposed for a continuous writing column."));

        Assert.Same(strict, result);
    }

    [Fact]
    public void Keeps_an_existing_strict_split_untouched()
    {
        using var page = DrawPage(tilted: true);
        var strict = Ordinary(16, page.Width) with { ColumnBoundary = page.Width / 2 };

        var result = TiltedGutterRecovery.Recover(page, strict, rightToLeft: false,
            _ => throw new InvalidOperationException("Existing strict splits do not need another detector pass."));

        Assert.Same(strict, result);
    }

    [Fact]
    public void Uses_local_contrast_when_the_paper_shade_obscures_the_gutter()
    {
        using var page = DrawPage(tilted: true, darkPaper: true);
        var strict = Ordinary(16, page.Width);
        int maskedSides = 0;

        var result = TiltedGutterRecovery.Recover(page, strict, rightToLeft: false,
            bitmap => Ordinary(maskedSides++ == 0 ? 12 : 10, bitmap.Width));

        Assert.Equal("patch:v2-contrast-gutter-columns", result.Method);
        Assert.Equal(2, maskedSides);
        Assert.Equal(22, result.Lines.Count);
        var split = Assert.IsType<TiltedColumnSplit>(result.TiltedSplit);
        Assert.Equal(12, split.FirstRegionLineCount);
        Assert.InRange(split.TopX, 270, 310);
        Assert.InRange(split.BottomX, 335, 375);
    }

    private static SKBitmap DrawPage(bool tilted, bool darkPaper = false)
    {
        var bitmap = new SKBitmap(640, 640);
        using var canvas = new SKCanvas(bitmap);
        using var ink = new SKPaint { Color = SKColors.Black };
        canvas.Clear(SKColors.White);
        if (darkPaper)
        {
            using var paper = new SKPaint { Color = new SKColor(175, 175, 175) };
            canvas.DrawRect(new SKRect(20, 20, 620, 620), paper);
        }
        for (int top = 35; top < 605; top += 22)
        {
            if (!tilted)
            {
                canvas.DrawRect(new SKRect(90, top, 550, top + 9), ink);
                continue;
            }
            float gutter = 320 + (top / 640f - .5f) * 64;
            canvas.DrawRect(new SKRect(90, top, gutter - 12, top + 9), ink);
            canvas.DrawRect(new SKRect(gutter + 12, top, 550, top + 9), ink);
        }
        canvas.Flush();
        return bitmap;
    }

    private static LayoutResult Ordinary(int count, int width) => new(
        Enumerable.Range(0, count).Select(index => new DetectedLine
        {
            Id = new EntityId(EntityKind.Region, $"band{index}"),
            Top = 30 + index * 22,
            Bottom = 39 + index * 22,
            Left = 10,
            Right = width - 10,
            OrderIndex = index,
        }).ToArray(), "patch:v2", "sample-layout-contract");
}
