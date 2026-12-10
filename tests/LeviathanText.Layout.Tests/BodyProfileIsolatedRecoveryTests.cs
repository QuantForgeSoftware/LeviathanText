using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class BodyProfileIsolatedRecoveryTests
{
    [Theory]
    [InlineData(21, 46)]
    [InlineData(27, 36)]
    public void Recovers_variable_counts_inside_source_writing_area(int rows, int pitch)
    {
        using var page = Body(rows, pitch);
        var result = BodyProfileLineRecovery.ProposeIsolatedBody(page, WideRows());
        Assert.Equal("supported-isolated-strong-ink-body", result.Reason);
        Assert.Equal(rows, result.Lines.Count);
        Assert.All(result.Lines, line =>
        {
            Assert.True(line.Polygon.Min(p => p.X) > 300);
            Assert.True(line.Polygon.Max(p => p.X) < 1200);
            Assert.True(line.Baseline.Zip(line.Baseline.Skip(1)).All(p => p.First.X < p.Second.X));
        });
    }

    [Theory]
    [InlineData(21, 46, -.06, false)]
    [InlineData(27, 36, .07, true)]
    public void Splits_overlapping_merged_rows_and_tracks_source_slope(int rows, int pitch, double slope, bool tail)
    {
        using var page = Body(rows, pitch, slope: slope, tail: tail);
        var existing = Enumerable.Range(0, 8).Select(i => new SKRectI(420, 200 + i * pitch, 1120, 240 + i * pitch))
            .Append(new SKRectI(420, 280, 1120, 1100)).ToArray();
        var result = BodyProfileLineRecovery.ProposeIsolatedBody(page, existing);
        Assert.Equal("supported-isolated-strong-ink-body", result.Reason);
        Assert.Equal(rows + (tail ? 1 : 0), result.Lines.Count);
        Assert.All(result.Lines.Take(rows), line =>
        {
            double measuredSlope = (line.Baseline[^1].Y - line.Baseline[0].Y) /
                (double)(line.Baseline[^1].X - line.Baseline[0].X);
            Assert.InRange(measuredSlope, slope - .025, slope + .025);
        });
        if (tail) Assert.True(result.Lines[^1].Polygon.Max(p => p.X) - result.Lines[^1].Polygon.Min(p => p.X) < 250);
    }

    [Fact]
    public void Does_not_replace_complete_layout_with_one_overlapping_outlier()
    {
        using var page = Body(21, 46);
        var existing = Enumerable.Range(0, 21).Select(i => new SKRectI(420, 210 + i * 46, 1120, 250 + i * 46))
            .Append(new SKRectI(420, 280, 1120, 1100)).ToArray();
        Assert.Empty(BodyProfileLineRecovery.ProposeIsolatedBody(page, existing).Lines);
    }

    [Fact]
    public void Keeps_existing_geometry_already_inside_body()
    {
        using var page = Body(21, 46);
        var existing = WideRows().Select(r => new SKRectI(430, r.Top, 1100, r.Bottom)).ToArray();
        Assert.Empty(BodyProfileLineRecovery.ProposeIsolatedBody(page, existing).Lines);
    }

    [Theory]
    [InlineData(7, 46, 20)]
    [InlineData(21, 46, 160)]
    public void Rejects_sparse_or_low_contrast_ink(int rows, int pitch, byte ink)
    {
        using var page = Body(rows, pitch, ink);
        Assert.Empty(BodyProfileLineRecovery.ProposeIsolatedBody(page, WideRows()).Lines);
    }

    private static SKRectI[] WideRows() => Enumerable.Range(0, 20).Select(i => new SKRectI(10, 180 + 46 * i, 1240, 220 + 46 * i)).ToArray();

    private static SKBitmap Body(int rows, int pitch, byte ink = 20, double slope = 0, bool tail = false)
    {
        var page = new SKBitmap(1280, 1510);
        using var canvas = new SKCanvas(page); canvas.Clear(new SKColor(240, 240, 240));
        using var paint = new SKPaint { Color = new SKColor(ink, ink, ink), IsAntialias = true };
        for (int row = 0; row < rows; row++)
            for (int x = 440; x < 1100; x += 16)
            {
                float center = (float)(230 + row * pitch + slope * (x - 770) + 5 * Math.Sin(x / 210.0));
                canvas.DrawRect(x, center - 9, 10, 18, paint);
            }
        if (tail)
            for (int x = 960; x < 1090; x += 16)
                canvas.DrawRect(x, (float)(230 + rows * pitch + slope * (x - 770)) - 9, 10, 18, paint);
        return page;
    }
}
