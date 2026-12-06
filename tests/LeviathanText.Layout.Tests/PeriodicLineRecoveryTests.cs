using LeviathanText.Contracts;
using LeviathanText.Layout;
using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class PeriodicLineRecoveryTests
{
    [Fact]
    public void Supplies_a_long_periodic_run_without_replacing_a_healthy_crop()
    {
        using var page = Page();
        var healthy = Line(8);
        var original = new LayoutResult([healthy], "patch", "old");

        var result = PeriodicLineRecovery.Recover(page, original, out var review);

        Assert.Equal(28, result.Lines.Count);
        Assert.Empty(review);
        Assert.NotEqual(original.ParametersHash, result.ParametersHash);
        Assert.Single(result.Lines, row => row == healthy);
        Assert.Equal(Enumerable.Range(0, 28), result.Lines.Select(row => row.OrderIndex));
        for (int i = 0; i < 28; i++)
            Assert.InRange(Center(i), result.Lines[i].Top + 3, result.Lines[i].Bottom - 3);
    }

    [Fact]
    public void Replaces_a_large_fused_band_and_preserves_its_outer_margin_for_review()
    {
        using var page = Page();
        var existing = Enumerable.Range(0, 13).Select(Line).ToList();
        var fused = Line(13) with { Bottom = Center(27) + 48 };
        existing.Add(fused);
        var original = new LayoutResult(existing, "patch", "old");

        var result = PeriodicLineRecovery.Recover(page, original, out var review);

        Assert.Equal(29, result.Lines.Count);
        Assert.Equal(new[] { 28 }, review);
        Assert.Equal(fused.Bottom, result.Lines[^1].Bottom);
        Assert.Equal(existing.Take(13), result.Lines.Take(13));
        Assert.DoesNotContain(result.Lines, row => row.Id == fused.Id);
    }

    [Theory]
    [InlineData("ruled")]
    [InlineData("columns")]
    [InlineData("few-lines")]
    [InlineData("already-complete")]
    public void Abstains_on_ambiguous_or_already_complete_geometry(string scenario)
    {
        using var page = Page(scenario);
        var matches = scenario == "already-complete" ? Enumerable.Range(0, 28).Select(Line).ToArray() : [];
        var original = new LayoutResult(matches, "patch", "old");

        var result = PeriodicLineRecovery.Recover(page, original, out var review);

        Assert.Same(original, result);
        Assert.Empty(review);
    }

    private static int Center(int i) => 155 + 29 * i;

    private static DetectedLine Line(int i) => new()
    {
        Id = new EntityId(EntityKind.Region, $"test{i}"),
        Left = 55,
        Right = 545,
        Top = Center(i) - 13,
        Bottom = Center(i) + 13,
        OrderIndex = i,
    };

    private static SKBitmap Page(string scenario = "")
    {
        var page = new SKBitmap(600, 1_080);
        using var canvas = new SKCanvas(page);
        using var ink = new SKPaint { Color = SKColors.Black };
        canvas.Clear(SKColors.White);
        int count = scenario == "few-lines" ? 5 : 28;
        for (int i = 0; i < count; i++)
        {
            if (scenario == "ruled")
                canvas.DrawRect(SKRect.Create(55, Center(i) - 1, 490, 3), ink);
            else
            {
                for (int x = 60; x < 540; x += 14)
                {
                    if (scenario == "columns" && x is > 225 and < 380)
                        continue;
                    canvas.DrawRect(SKRect.Create(x, Center(i) - x % 3 - 4, 8, 10), ink);
                }
            }
        }
        return page;
    }
}
