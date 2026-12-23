using LeviathanText.Contracts;
using LeviathanText.Layout;
using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class MergedBodyLinesTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Splits_two_sustained_rows_but_does_not_extend_to_the_catchword(bool inclined)
    {
        using var page = CreatePage(out var layout, twoRows: true, inclined: inclined);
        var result = MergedBodyLines.Find(page, layout);
        var seam = Assert.Single(result);
        Assert.Equal(5, seam.Key);
        Assert.InRange(seam.Value.LeftY, 380, 412);
        Assert.True(seam.Value.RightY < 445);
        if (inclined)
            Assert.True(seam.Value.RightY > seam.Value.LeftY + 5);
    }

    [Fact]
    public void Rejects_one_body_row_and_a_short_catchword_in_the_same_box()
    {
        using var page = CreatePage(out var layout, twoRows: false, inclined: false);
        Assert.Empty(MergedBodyLines.Find(page, layout));
        Assert.Empty(MergedBodyLines.FindTriples(page, layout));
    }

    [Fact]
    public void Finds_two_seams_in_a_three_row_box()
    {
        using var page = CreatePage(out var layout, twoRows: true, inclined: false);
        using var canvas = new SKCanvas(page);
        using var paint = new SKPaint { Color = SKColors.Black };
        DrawRow(canvas, paint, 462, 48, 616, 0, 18);
        var triple = layout with { Lines = layout.Lines.Take(5).Append(Line(5, 337, 488)).ToArray() };
        var pair = Assert.Single(MergedBodyLines.FindTriples(page, triple));
        Assert.Equal(5, pair.Key);
        Assert.Collection(pair.Value,
            first => Assert.InRange(first.LeftY, 366, 406),
            second => Assert.InRange(second.LeftY, 426, 461));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Distinguishes_detached_right_catchword_from_a_full_footer_row(bool fullWidth, bool expected)
    {
        using var page = CreatePage(out var layout, twoRows: true, inclined: false);
        using var canvas = new SKCanvas(page);
        using var paint = new SKPaint { Color = SKColors.Black };
        DrawRow(canvas, paint, 470, fullWidth ? 48 : 540, fullWidth ? 610 : 622, 0, 9);
        var footer = Line(6, 467, 480);
        var withFooter = layout with { Lines = layout.Lines.Append(footer).ToArray() };
        Assert.Equal(expected, MergedBodyLines.IsRightCatchword(page, withFooter));
    }

    private static SKBitmap CreatePage(out LayoutResult layout, bool twoRows, bool inclined)
    {
        var page = new SKBitmap(680, 535);
        page.Erase(new SKColor(236, 225, 200));
        using var canvas = new SKCanvas(page);
        using var paint = new SKPaint { Color = SKColors.Black };
        var rows = new List<DetectedLine>();
        for (int i = 0; i < 5; i++)
        {
            int y = 66 + i * 56;
            DrawRow(canvas, paint, y, 48, 616, 0, 18);
            rows.Add(Line(i, y - 10, y + 26));
        }
        int drift = inclined ? 16 : 0;
        DrawRow(canvas, paint, 346, 48, 616, drift, inclined ? 37 : 19);
        DrawRow(canvas, paint, inclined ? 391 : 407, twoRows ? 48 : 540, 616, drift, 18);
        rows.Add(Line(5, 337, 454));
        layout = new LayoutResult(rows, "test", "test");
        return page;
    }

    private static void DrawRow(SKCanvas canvas, SKPaint paint, int y, int left, int right, int drift, int height)
    {
        for (int x = left; x < right - 5; x += 12)
            canvas.DrawRect(x, y + drift * (x - left) / (float)(right - left), 5, height, paint);
    }

    private static DetectedLine Line(int index, int top, int bottom) => new()
    {
        Id = new EntityId(EntityKind.Line, $"line{index}"),
        Left = 40, Right = 632, Top = top, Bottom = bottom, OrderIndex = index,
    };
}
