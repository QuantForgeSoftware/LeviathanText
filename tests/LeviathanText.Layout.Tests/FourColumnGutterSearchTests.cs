using LeviathanText.Layout;
using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class FourColumnGutterSearchTests
{
    [Fact]
    public void Finds_three_gaps_inside_four_regular_writing_columns()
    {
        using var page = DrawColumns(4);
        var result = FourColumnGutterSearch.Propose(page);
        Assert.NotNull(result);
        Assert.Equal(3, result.Gutters.Length);
        for (int index = 0; index < result.Gutters.Length; index++)
            Assert.InRange(result.Gutters[index], 244 + 200 * index, 280 + 200 * index);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Does_not_nominate_three_gutters_from_fewer_writing_columns(int count)
    {
        using var page = DrawColumns(count);
        Assert.Null(FourColumnGutterSearch.Propose(page));
    }

    [Fact]
    public void Declines_landscape_spreads_with_four_visible_columns()
    {
        using var page = DrawColumns(4, height: 650);
        Assert.Null(FourColumnGutterSearch.Propose(page));
    }

    [Fact]
    public void Declines_landscape_content_inside_a_taller_dark_camera_frame()
    {
        using var spread = DrawColumns(4, height: 650);
        using var photo = new SKBitmap(spread.Width, 850);
        using var canvas = new SKCanvas(photo);
        canvas.Clear(SKColors.Black);
        canvas.DrawBitmap(spread, 0, 100);

        Assert.Null(FourColumnGutterSearch.Propose(photo));
    }

    private static SKBitmap DrawColumns(int count, int height = 960)
    {
        var page = new SKBitmap(960, height);
        using var canvas = new SKCanvas(page);
        using var paint = new SKPaint { Color = SKColors.Black };
        canvas.Clear(SKColors.White);
        for (int column = 0; column < count; column++)
        {
            int left = 80 + column * 200;
            for (int y = 132 + column * 3; y < height - 130; y += 27)
                canvas.DrawRect(left, y, 164, 8, paint);
        }
        return page;
    }
}
