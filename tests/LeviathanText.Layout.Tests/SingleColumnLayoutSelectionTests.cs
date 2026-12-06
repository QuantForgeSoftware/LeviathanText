using LeviathanText.Contracts;
using LeviathanText.Layout;

namespace LeviathanText.Layout.Tests;

public sealed class SingleColumnLayoutSelectionTests
{
    [Fact]
    public void Selects_a_regular_replacement_that_fills_interior_deficits()
    {
        var alternate = RegularRows();
        var primary = alternate.Where((_, index) => index is not (2 or 8 or 12)).ToArray();

        var decision = SingleColumnLayoutSelection.Select(primary, alternate, 400, 850);

        Assert.True(decision.UseAlternate);
        Assert.Equal("supported-deficit", decision.Reason);
    }

    [Fact]
    public void Keeps_the_primary_when_a_new_row_is_a_narrow_border_crop()
    {
        var alternate = RegularRows();
        var primary = alternate.Where((_, index) => index is not (2 or 8 or 12)).ToArray();
        alternate[2] = alternate[2] with { Left = 15, Right = 32 };

        var decision = SingleColumnLayoutSelection.Select(primary, alternate, 400, 850);

        Assert.False(decision.UseAlternate);
        Assert.Equal("added-strip-outlier", decision.Reason);
    }

    [Fact]
    public void Keeps_an_established_run_when_the_alternate_only_adds_rows_below_it()
    {
        var alternate = RegularRows();
        var primary = alternate[..15];

        var decision = SingleColumnLayoutSelection.Select(primary, alternate, 400, 850);

        Assert.False(decision.UseAlternate);
        Assert.Equal("no-established-interior-deficit", decision.Reason);
    }

    private static DetectedLine[] RegularRows() => Enumerable.Range(0, 18).Select(index => new DetectedLine
    {
        Id = new EntityId(EntityKind.Line, $"row-{index}"),
        Left = 80,
        Right = 320,
        Top = 110 + 33 * index,
        Bottom = 132 + 33 * index,
        OrderIndex = index,
    }).ToArray();
}
