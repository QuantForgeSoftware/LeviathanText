using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Layout;
using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class FusedLineSplitterTests
{
    [Fact]
    public void Local_ink_valleys_split_an_unusually_tall_crop_and_preserve_neighbors()
    {
        using var page = Page();
        var source = Baseline();

        var result = FusedLineSplitter.Split(page, source, out var review);

        Assert.Equal(10, result.Lines.Count);
        Assert.Empty(review);
        Assert.Contains(FusedLineSplitter.Method, result.Method);
        Assert.NotEqual(source.ParametersHash, result.ParametersHash);
        Assert.Equal(source.Lines.Take(6), result.Lines.Take(6));
        Assert.Equal(source.Lines[^1].Id, result.Lines[^1].Id);
        Assert.Equal(Enumerable.Range(0, 10), result.Lines.Select(l => l.OrderIndex));
        Assert.Equal(10, result.Lines.Select(l => l.Id).Distinct().Count());
        for (int i = 6; i <= 8; i++)
        {
            var line = result.Lines[i];
            Assert.InRange(35 + 38 * i, line.Top + 4, line.Bottom - 4);
            Assert.InRange(line.Height, 23, 53);
        }
    }

    [Fact]
    public void Flags_an_ambiguous_solid_band_and_preserves_source_rows()
    {
        using var page = Page(solidBand: true);
        var source = Baseline();

        var result = FusedLineSplitter.Split(page, source, out var review);

        Assert.Same(source, result);
        Assert.Equal(new[] { 6 }, review);
    }

    [Fact]
    public void Review_only_flags_an_eligible_band_without_applying_its_cuts()
    {
        using var page = Page();
        var source = Baseline();

        var result = FusedLineSplitter.Split(page, source, out var review, applyCuts: false);

        Assert.Same(source, result);
        Assert.Equal(new[] { 6 }, review);
    }

    [Fact]
    public void Healthy_tightly_spaced_lines_keep_their_geometric_identity()
    {
        using var page = Page();
        var source = new LayoutResult(Enumerable.Range(0, 10)
            .Select(i => Line(i, 35 + 38 * i - 20, 35 + 38 * i + 20)).ToArray(), "patch", "test");

        var result = FusedLineSplitter.Split(page, source, out var review);

        Assert.Same(source, result);
        Assert.Empty(review);
    }

    [Theory]
    [InlineData(36, 10, FusedLineSplitter.Method)]
    [InlineData(40, 10, FusedLineSplitter.ExtendedMethod)]
    [InlineData(44, 10, null)]
    [InlineData(40, 7, null)]
    public void Allows_only_a_slightly_longer_leading_gap_in_long_groups(int leadingGap, int lineCount,
        string? expectedMethod)
    {
        const int pitch = 38;
        const int firstPeak = 301;
        var neighbors = Enumerable.Range(0, 6).Select(i => Line(i, 16 + pitch * i, 54 + pitch * i)).ToList();
        int nextPeak = firstPeak + lineCount * pitch;
        var fused = Line(6, firstPeak - leadingGap, nextPeak - 19);
        var last = Line(7, nextPeak - 19, nextPeak + 19);
        var source = new LayoutResult([.. neighbors, fused, last], "patch", "test");
        using var page = new SKBitmap(360, nextPeak + 38);
        using var canvas = new SKCanvas(page);
        using var ink = new SKPaint { Color = SKColors.Black };
        canvas.Clear(SKColors.White);
        foreach (int center in Enumerable.Range(0, 6).Select(i => 35 + pitch * i)
                     .Concat(Enumerable.Range(0, lineCount + 1).Select(i => firstPeak + pitch * i)))
            canvas.DrawRect(SKRect.Create(42, center - 5, 276, 11), ink);

        var result = FusedLineSplitter.Split(page, source, out var review);

        if (expectedMethod is null)
        {
            Assert.Same(source, result);
            Assert.Equal(new[] { 6 }, review);
            return;
        }
        Assert.Equal(7 + lineCount, result.Lines.Count);
        Assert.Empty(review);
        Assert.Equal($"patch+{expectedMethod}", result.Method);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"test:{expectedMethod}"))),
            result.ParametersHash);
        Assert.Equal(neighbors, result.Lines.Take(6));
        Assert.Equal(last.Id, result.Lines[^1].Id);
    }

    private static LayoutResult Baseline()
    {
        var lines = Enumerable.Range(0, 6).Select(i => Line(i, 35 + 38 * i - 19, 35 + 38 * i + 19)).ToList();
        lines.Add(Line(6, 246, 354));
        lines.Add(Line(7, 358, 396));
        return new(lines, "patch", "test");
    }

    private static DetectedLine Line(int i, int top, int bottom) => new()
    {
        Id = new EntityId(EntityKind.Region, $"test{i}"),
        Left = 10,
        Right = 350,
        Top = top,
        Bottom = bottom,
        OrderIndex = i,
    };

    private static SKBitmap Page(bool solidBand = false)
    {
        var page = new SKBitmap(360, 420);
        using var canvas = new SKCanvas(page);
        using var ink = new SKPaint { Color = SKColors.Black };
        canvas.Clear(SKColors.White);
        for (int i = 0; i < 10; i++)
        {
            int center = 35 + 38 * i;
            canvas.DrawRect(SKRect.Create(42, center - 5, 276, 11), ink);
        }
        if (solidBand)
            canvas.DrawRect(new SKRect(10, 246, 350, 354), ink);
        return page;
    }
}
