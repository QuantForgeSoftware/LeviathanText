using LeviathanText.Layout;
using SkiaSharp;
using Row = LeviathanText.Layout.ColumnLineRecovery.Row;

namespace LeviathanText.Layout.Tests;

public sealed class LeadingColumnRowsTests
{
    [Fact]
    public void Detects_one_written_line_above_a_stable_column_and_leaves_room_for_its_first_letter()
    {
        using var page = Draw(writing: true, paperEdge: false);
        var added = Assert.Single(LeadingColumnRows.Propose(page, Anchors(), 20, 715, 1, 3));

        Assert.InRange(added.Center, 199, 221);
        Assert.True(added.Left < Anchors()[0].Left);
        Assert.True(added.Bottom + 6 < Anchors()[0].Top - 6);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Declines_a_blank_margin_and_a_continuous_edge(bool paperEdge)
    {
        using var page = Draw(writing: false, paperEdge);

        Assert.Empty(LeadingColumnRows.Propose(page, Anchors(), 20, 715, 1, 3));
    }

    private static Row[] Anchors() => [.. Enumerable.Range(0, 8).Select(i =>
        new Row(110, 250 + 52 * i, 639, 274 + 52 * i))];

    private static SKBitmap Draw(bool writing, bool paperEdge)
    {
        var source = new SKBitmap(760, 1_020);
        using var canvas = new SKCanvas(source);
        using var ink = new SKPaint { Color = new SKColor(104, 81, 61) };
        canvas.Clear(new SKColor(233, 221, 197));
        foreach (var row in Anchors())
            WriteMarks((int)row.Center);
        if (writing)
            WriteMarks(210);
        if (paperEdge)
            canvas.DrawRect(100, 203, 570, 13, ink);
        return source;

        void WriteMarks(int center)
        {
            for (int x = 116; x < 638; x += 20)
            {
                int top = center - 6 + (x % 4);
                canvas.DrawRect(x, top, 9, 13, ink);
            }
        }
    }
}
