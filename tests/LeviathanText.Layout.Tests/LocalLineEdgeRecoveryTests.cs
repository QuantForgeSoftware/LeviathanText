using LeviathanText.Contracts;
using LeviathanText.Layout;
using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class LocalLineEdgeRecoveryTests
{
    [Fact]
    public void Adds_an_ink_supported_first_line_and_expands_a_clipped_last_line()
    {
        using var page = Page(drawEdgeLines: true);
        var original = new LayoutResult(
            [.. Enumerable.Range(1, 10).Select(Line), Line(11) with { Top = Center(11) - 6, Bottom = Center(11) + 7 }],
            "patch", "old");

        var result = LocalLineEdgeRecovery.Recover(page, original);

        Assert.Equal(12, result.Lines.Count);
        Assert.Equal(12, result.Lines.Select(l => l.Id).Distinct().Count());
        Assert.Contains(LocalLineEdgeRecovery.Method, result.Method);
        Assert.NotEqual(original.ParametersHash, result.ParametersHash);
        Assert.InRange(Center(0), result.Lines[0].Top + 5, result.Lines[0].Bottom - 5);
        Assert.Equal(original.Lines[^1].Id, result.Lines[^1].Id);
        Assert.True(result.Lines[^1].Height > original.Lines[^1].Height);
        for (int i = 1; i <= 10; i++)
            Assert.Equal(original.Lines[i - 1] with { OrderIndex = i }, result.Lines[i]);
        Assert.Equal(Enumerable.Range(0, 12), result.Lines.Select(l => l.OrderIndex));
    }

    [Fact]
    public void First_line_recovery_adds_a_new_first_line_without_expanding_existing_crops()
    {
        using var page = Page(drawEdgeLines: true);
        var original = new LayoutResult(
            [.. Enumerable.Range(1, 10).Select(Line), Line(11) with { Top = Center(11) - 6, Bottom = Center(11) + 7 }],
            "patch", "old");

        var result = LocalLineEdgeRecovery.RecoverFirstLine(page, original);

        Assert.Equal(12, result.Lines.Count);
        Assert.InRange(Center(0), result.Lines[0].Top + 5, result.Lines[0].Bottom - 5);
        Assert.DoesNotContain(original.Lines, line => line.Id == result.Lines[0].Id);
        Assert.Equal(0, result.Lines[0].OrderIndex);
        Assert.Equal(original.Lines.Select((line, i) => line with { OrderIndex = i + 1 }), result.Lines.Skip(1));
        Assert.Equal($"patch+{LocalLineEdgeRecovery.FirstLineMethod}", result.Method);
        Assert.NotEqual(original.ParametersHash, result.ParametersHash);
        Assert.NotEqual(LocalLineEdgeRecovery.Recover(page, original).ParametersHash, result.ParametersHash);
        Assert.Same(result, LocalLineEdgeRecovery.RecoverFirstLine(page, result));
    }

    [Fact]
    public void First_line_recovery_preserves_the_original_when_only_existing_crops_can_expand()
    {
        using var page = Page(drawEdgeLines: true);
        var original = new LayoutResult(
            [Line(0) with { Top = Center(0) - 6, Bottom = Center(0) + 7 }, .. Enumerable.Range(1, 11).Select(Line)],
            "patch", "old");

        Assert.NotSame(original, LocalLineEdgeRecovery.Recover(page, original));
        Assert.Same(original, LocalLineEdgeRecovery.RecoverFirstLine(page, original));
    }

    [Fact]
    public void Disregards_margin_ink_and_leaves_an_already_healthy_edge_in_place()
    {
        using var page = Page(drawEdgeLines: false);
        using var canvas = new SKCanvas(page);
        using var ink = new SKPaint { Color = SKColors.Black };
        canvas.DrawRect(SKRect.Create(60, Center(0) - 8, 36, 17), ink);
        canvas.DrawRect(SKRect.Create(43, Center(11) - 5, 270, 11), ink);
        var original = new LayoutResult(Enumerable.Range(1, 11).Select(Line).ToArray(), "patch", "old");

        var result = LocalLineEdgeRecovery.Recover(page, original);

        Assert.Same(original, result);
    }

    [Fact]
    public void Disregards_a_noncoherent_reading_sequence()
    {
        using var page = Page(drawEdgeLines: true);
        var original = new LayoutResult(Enumerable.Range(1, 10).Reverse().Select(Line).ToArray(), "patch", "old");

        var result = LocalLineEdgeRecovery.Recover(page, original);

        Assert.Same(original, result);
    }

    private static int Center(int i) => 50 + 38 * i;

    private static DetectedLine Line(int i) => new()
    {
        Id = new EntityId(EntityKind.Region, $"test{i}"),
        Left = 15,
        Right = 345,
        Top = Center(i) - 19,
        Bottom = Center(i) + 19,
        OrderIndex = i,
    };

    private static SKBitmap Page(bool drawEdgeLines)
    {
        var page = new SKBitmap(360, 525);
        using var canvas = new SKCanvas(page);
        using var ink = new SKPaint { Color = SKColors.Black };
        canvas.Clear(SKColors.White);
        for (int i = drawEdgeLines ? 0 : 1; i <= (drawEdgeLines ? 11 : 10); i++)
            canvas.DrawRect(SKRect.Create(43, Center(i) - 5, 270, 11), ink);
        return page;
    }
}
