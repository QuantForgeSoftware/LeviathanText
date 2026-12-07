using SkiaSharp;
using Row = LeviathanText.Layout.ColumnLineRecovery.Row;

namespace LeviathanText.Layout.Tests;

public sealed class ColumnLineRecoveryTests
{
    private static readonly Row[] Primary =
    [
        new(20, 88, 180, 112),
        new(20, 128, 180, 152),
        new(20, 168, 180, 192),
        new(20, 208, 180, 232),
    ];

    private static readonly Row Earlier = new(20, 47, 180, 73);

    [Fact]
    public void Adds_a_supported_missing_row_inside_the_interior_column_edges()
    {
        using var input = Ink();
        var result = ColumnLineRecovery.Select(Primary, [Earlier], [Earlier with { Top = 48 }],
            new ColumnLineInk(input, sourceLeft: 20), sourceRight: 180, column: 2, columnCount: 3);

        var added = Assert.Single(result);
        Assert.Equal(new Row(42, 47, 158, 73), added);
    }

    [Fact]
    public void Requires_both_preview_agreement_and_a_retained_pitch_anchor()
    {
        using var input = Ink();
        var footprint = new ColumnLineInk(input, sourceLeft: 20);

        Assert.Empty(ColumnLineRecovery.Select(Primary, [Earlier], [Earlier with { Top = 26, Bottom = 52 }],
            footprint, sourceRight: 180, column: 2, columnCount: 3));
        Assert.Empty(ColumnLineRecovery.Select(Primary[1..], [Earlier], [Earlier],
            footprint, sourceRight: 180, column: 2, columnCount: 3));
    }

    [Fact]
    public void Rejects_an_added_band_when_the_inset_removes_visible_ink()
    {
        using var input = Ink(edgeInk: true);
        var result = ColumnLineRecovery.Select(Primary, [Earlier], [Earlier],
            new ColumnLineInk(input, sourceLeft: 20), sourceRight: 180, column: 2, columnCount: 3);

        Assert.Empty(result);
    }

    private static SKBitmap Ink(bool edgeInk = false)
    {
        var bitmap = new SKBitmap(160, 400, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        using var black = new SKPaint { Color = SKColors.Black };
        canvas.Clear(SKColors.White);
        foreach (int x in new[] { 25, 39, 53, 68, 82, 96, 110, 124 })
            canvas.DrawRect(x, 54, 6, 12, black);
        if (edgeInk)
            canvas.DrawRect(3, 53, 10, 15, black);
        canvas.Flush();
        return bitmap;
    }
}
