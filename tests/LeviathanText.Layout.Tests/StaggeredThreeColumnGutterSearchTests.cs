using LeviathanText.Layout;
using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class StaggeredThreeColumnGutterSearchTests
{
    [Fact]
    public void Finds_gaps_when_the_last_writing_column_starts_lower()
    {
        using var source = DrawWriting(3);
        var gaps = StaggeredThreeColumnGutterSearch.Propose(source);

        Assert.NotNull(gaps);
        Assert.Collection(gaps,
            gap => Assert.InRange(gap, 252, 312),
            gap => Assert.InRange(gap, 452, 512));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Declines_a_blank_outer_section_without_periodic_writing(int columns)
    {
        using var source = DrawWriting(columns);

        Assert.Null(StaggeredThreeColumnGutterSearch.Propose(source));
    }

    [Fact]
    public void Declines_landscape_images()
    {
        using var source = new SKBitmap(960, 600);

        Assert.Null(StaggeredThreeColumnGutterSearch.Propose(source));
    }

    private static SKBitmap DrawWriting(int count)
    {
        var source = new SKBitmap(960, 1_120);
        using var canvas = new SKCanvas(source);
        using var ink = new SKPaint { Color = new SKColor(86, 74, 60) };
        canvas.Clear(new SKColor(236, 230, 215));
        for (int column = 0; column < count; column++)
        {
            int left = 102 + column * 201;
            int start = column == 2 ? 408 : 140 + column * 7;
            int pitch = 22 + column;
            for (int y = start; y < 932; y += pitch)
            {
                for (int character = 0; character < 15; character++)
                {
                    int width = 6 + (y + character * 7) % 5;
                    canvas.DrawRect(left + character * 11, y + character % 2, width, 8, ink);
                }
            }
        }
        return source;
    }
}
