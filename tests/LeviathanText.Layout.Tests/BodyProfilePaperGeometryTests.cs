using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class BodyProfilePaperGeometryTests
{
    [Theory]
    [InlineData(28, 22, -.078)]
    [InlineData(25, 24, .075)]
    [InlineData(32, 18, -.065)]
    public void Recovers_variable_source_rows_with_sloping_polygons(int count, int pitch, double slope)
    {
        using var page = Paper(count, pitch, slope);
        var existing = Merged(count, pitch);
        string checksum = LineCropper.ChecksumOfBitmap(page).Digest;
        var result = BodyProfileLineRecovery.ProposePaperSourceGeometry(page, existing);
        Assert.Equal("supported-paper-source-geometry", result.Reason);
        Assert.Equal(count, result.Lines.Count);
        Assert.All(result.Lines, line =>
        {
            Assert.All(line.Polygon, p => { Assert.InRange(p.X, 0, 600); Assert.InRange(p.Y, 0, 800); });
            double measured = (line.Baseline[^1].Y - line.Baseline[0].Y) /
                (double)(line.Baseline[^1].X - line.Baseline[0].X);
            Assert.InRange(measured, slope - .009, slope + .009);
        });
        Assert.All(result.Lines.Zip(result.Lines.Skip(1)), pair =>
            Assert.True(pair.First.Baseline[0].Y < pair.Second.Baseline[0].Y));
        Assert.Equal(checksum, LineCropper.ChecksumOfBitmap(page).Digest);
    }

    [Theory]
    [InlineData(25, 24, .075)]
    [InlineData(28, 22, -.078)]
    public void Fragment_strips_do_not_hide_recovered_rows_but_legacy_count_contract_is_unchanged(int count, int pitch, double slope)
    {
        using var page = Paper(count, pitch, slope);
        var existing = Merged(count, pitch).ToList();
        for (int i = existing.Count; i < count; i++)
            existing.Add(new SKRectI(45, 120 + i * 9, 552, 124 + i * 9));
        var result = BodyProfileLineRecovery.ProposePaperSourceGeometry(page, existing);
        Assert.Equal(count, existing.Count);
        Assert.Equal(count, result.Lines.Count);
        Assert.Equal("supported-paper-source-geometry", result.Reason);
        Assert.Null(BodyProfileLineRecovery.ProposePaperSupportedGrid(page, existing));
    }

    [Fact]
    public void Discounting_fragments_never_allows_dropping_an_independent_short_row()
    {
        using var page = Paper(28, 22, -.078);
        var existing = Merged(28, 22).ToList();
        for (int i = existing.Count; i < 27; i++)
            existing.Add(new SKRectI(45, 120 + i * 9, 552, 124 + i * 9));
        existing.Add(new SKRectI(75, 55, 515, 63));
        var result = BodyProfileLineRecovery.ProposePaperSourceGeometry(page, existing);
        Assert.Equal("would-drop-prior-paper-row-coverage", result.Reason);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void Keeps_complete_or_blank_body_unchanged()
    {
        using var page = Paper(28, 22, -.078);
        var complete = Enumerable.Range(0, 28).Select(i => new SKRectI(45, 86 + 22 * i, 552, 106 + 22 * i)).ToArray();
        Assert.Empty(BodyProfileLineRecovery.ProposePaperSourceGeometry(page, complete).Lines);
        page.Erase(SKColors.White);
        Assert.Empty(BodyProfileLineRecovery.ProposePaperSourceGeometry(page, Merged(28, 22)).Lines);
    }

    [Theory]
    [InlineData(false, -.07)]
    [InlineData(true, .07)]
    public void Preserves_padded_prior_prefix_and_tail(bool tail, double slope)
    {
        var prior = tail ? new SKRectI(60, 300, 540, 336) : new SKRectI(60, 65, 540, 101);
        var proposed = Enumerable.Range(0, 8).Select(i => SourceLine(110 + i * 22, slope)).ToArray();
        Assert.False(BodyProfileLineRecovery.PreservesPriorPaperRows([prior], proposed, 22));
    }

    [Fact]
    public void Only_same_origin_merged_fragments_are_exempt_from_prior_coverage()
    {
        var fragment = new SKRectI(60, 75, 540, 95);
        var proposed = Enumerable.Range(0, 8).Select(i => SourceLine(110 + i * 22, -.05)).ToArray();
        Assert.True(BodyProfileLineRecovery.PreservesPriorPaperRows(
            [fragment, new SKRectI(60, 72, 540, 280)], proposed, 22));
        Assert.False(BodyProfileLineRecovery.PreservesPriorPaperRows(
            [fragment, new SKRectI(60, 20, 540, 280)], proposed, 22));
    }

    [Theory]
    [InlineData(-.07)]
    [InlineData(.07)]
    public void Retains_supported_prior_rows_under_both_slope_signs(double slope)
    {
        var prior = Enumerable.Range(0, 8).Select(i => new SKRectI(60, 110 + i * 22, 540, 132 + i * 22)).ToArray();
        var proposed = Enumerable.Range(0, 8).Select(i => SourceLine(110 + i * 22, slope)).ToArray();
        Assert.True(BodyProfileLineRecovery.PreservesPriorPaperRows(prior, proposed, 22));
    }

    [Fact]
    public void Does_not_discard_an_unsupported_internal_band()
    {
        using var page = Paper(28, 22, -.078, skip: 13);
        var result = BodyProfileLineRecovery.ProposePaperSourceGeometry(page, Merged(28, 22));
        Assert.Equal("unsupported-internal-paper-row-gap", result.Reason);
        Assert.Empty(result.Lines);
    }

    [Theory]
    [InlineData(-.07)]
    [InlineData(.07)]
    public void Recounts_sloping_body_when_blank_margins_and_fragments_inflate_count(double slope)
    {
        using var page = NarrowPaper(slope);
        var existing = WideFragmentedRows();
        var result = BodyProfileLineRecovery.ProposePaperSourceGeometry(page, existing);
        Assert.Equal("supported-paper-source-geometry", result.Reason);
        Assert.Equal(28, result.Lines.Count);
        Assert.Null(BodyProfileLineRecovery.ProposePaperSupportedGrid(page, existing));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Margin_recount_does_not_drop_an_independent_prior_prefix_or_tail(bool tail)
    {
        using var page = NarrowPaper(-.07);
        var existing = WideFragmentedRows().Append(new SKRectI(140, tail ? 735 : 45, 430, tail ? 745 : 55)).ToArray();
        Assert.Empty(BodyProfileLineRecovery.ProposePaperSourceGeometry(page, existing).Lines);
    }

    [Fact]
    public void Margin_recount_requires_significant_source_slope()
    {
        using var page = NarrowPaper(0);
        Assert.Empty(BodyProfileLineRecovery.ProposePaperSourceGeometry(page, WideFragmentedRows()).Lines);
    }

    private static SKRectI[] WideFragmentedRows() => Enumerable.Range(0, 28)
        .Where(i => i != 12).Select(i => new SKRectI(10, 87 + 22 * i, 590, 105 + 22 * i))
        .Concat(new[] { new SKRectI(10, 210, 590, 222), new SKRectI(10, 215, 590, 229),
            new SKRectI(10, 420, 590, 433) }).ToArray();

    private static SKBitmap NarrowPaper(double slope)
    {
        var page = new SKBitmap(600, 800);
        using var canvas = new SKCanvas(page); canvas.Clear(SKColors.AntiqueWhite);
        using var ink = new SKPaint { Color = new SKColor(90, 80, 70), StrokeWidth = 6 };
        for (int row = 0; row < 28; row++)
            for (int x = 125; x < 445; x += 18)
                canvas.DrawLine(x, (float)(96 + 22 * row + slope * (x - 285)),
                    x + 13, (float)(96 + 22 * row + slope * (x + 13 - 285)), ink);
        return page;
    }

    private static BodyProfileLineRecovery.DenseLine SourceLine(int y, double slope)
    {
        SKPointI P(int x, double yy) => new(x, (int)Math.Round(yy + slope * (x - 300)));
        return new([P(45, y), P(552, y), P(552, y + 22), P(45, y + 22)], [P(45, y + 17), P(552, y + 17)]);
    }

    private static SKRectI[] Merged(int count, int pitch) => Enumerable.Range(0, count)
        .Where(i => i % 2 == 0 || i == 3).Select(i => new SKRectI(45, 86 + pitch * i, 552, 106 + pitch * i))
        .Append(new SKRectI(45, 150, 552, 260)).ToArray();

    private static SKBitmap Paper(int count, int pitch, double slope, int skip = -1)
    {
        var page = new SKBitmap(600, 800);
        using var canvas = new SKCanvas(page);
        using var paper = new SKPaint { Color = SKColors.AntiqueWhite };
        using var ink = new SKPaint { Color = SKColors.Black, StrokeWidth = 6 };
        canvas.Clear(SKColors.DarkSlateGray);
        canvas.DrawRect(new SKRect(55, 45, 548, 747), paper);
        for (int row = 0; row < count; row++)
            if (row != skip)
            for (int x = 75; x < 515; x += 22)
                canvas.DrawLine(x, (float)(96 + pitch * row + slope * (x - 300)),
                    x + 17, (float)(96 + pitch * row + slope * (x + 17 - 300)), ink);
        return page;
    }
}
