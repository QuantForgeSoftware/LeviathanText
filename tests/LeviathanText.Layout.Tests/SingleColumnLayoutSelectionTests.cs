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

    [Fact]
    public void Preserves_taller_matched_crops_while_leaving_a_fused_crop_and_a_new_row_to_the_alternate()
    {
        var alternate = RegularRows();
        var primary = alternate.ToArray();
        primary[1] = primary[1] with { Top = primary[1].Top - 4, Bottom = primary[1].Bottom + 4 };
        primary[4] = primary[4] with { Top = primary[4].Top - 30, Bottom = primary[4].Bottom + 30 };
        primary[7] = primary[7] with { Top = primary[7].Top - 4, Bottom = primary[7].Bottom + 4 };
        primary[11] = primary[11] with { Top = primary[11].Top - 4, Bottom = primary[11].Bottom + 4, Left = 162 };
        primary = primary.Where((_, index) => index != 5).ToArray();

        var matches = SingleColumnLayoutSelection.MatchRetainablePrimaryRows(primary, alternate);

        Assert.Equal<SingleColumnLayoutSelection.PrimaryRowMatch>([new(1, 1), new(6, 7)], matches);
    }

    [Fact]
    public void Leaves_the_alternate_intact_when_preservation_would_create_excessive_overlap()
    {
        var alternate = RegularRows();
        var primary = alternate.ToArray();
        primary[8] = primary[8] with { Top = primary[8].Top - 16, Bottom = primary[8].Bottom + 16 };
        primary[9] = primary[9] with { Top = primary[9].Top - 16, Bottom = primary[9].Bottom + 16 };

        Assert.Empty(SingleColumnLayoutSelection.MatchRetainablePrimaryRows(primary, alternate));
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
