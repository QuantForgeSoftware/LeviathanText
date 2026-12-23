using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Layout;
using SkiaSharp;
using Xunit;

namespace LeviathanText.Application.Tests;

public sealed class GuardedPageOcrRowRepairTests
{
    private static DetectedLine Row(string id, int top, int bottom, int order) =>
        new() { Id = new(EntityKind.Region, id), Left = 100, Right = 500, Top = top, Bottom = bottom, OrderIndex = order };

    private static LayoutResult Layout(string method, params DetectedLine[] lines) =>
        new(lines, method, "hash");

    private static LayoutResult PrimaryWithTallRow() => Layout("primary",
        Row("0", 20, 60, 0), Row("1", 80, 120, 1), Row("2", 140, 220, 2),
        Row("3", 240, 280, 3), Row("4", 300, 340, 4));

    private static LayoutResult CandidateSplittingTallRow() => Layout("candidate",
        Row("0", 20, 60, 0), Row("1", 80, 120, 1), Row("2a", 140, 180, 2),
        Row("2b", 180, 220, 3), Row("3", 240, 280, 4), Row("4", 300, 340, 5));

    [Fact]
    public void HasSuspiciousGeometry_DetectsTallRow()
    {
        Assert.True(GuardedPageOcr.HasSuspiciousGeometry(PrimaryWithTallRow(), 400));
    }

    [Fact]
    public void HasSuspiciousGeometry_DetectsEmptyBand()
    {
        var layout = Layout("primary",
            Row("0", 20, 60, 0), Row("1", 80, 120, 1), Row("2", 220, 260, 2),
            Row("3", 280, 320, 3), Row("4", 340, 380, 4));
        Assert.True(GuardedPageOcr.HasSuspiciousGeometry(layout, 420));
    }

    [Fact]
    public void HasSuspiciousGeometry_UniformRowsAreClear()
    {
        var layout = Layout("primary",
            Row("0", 20, 60, 0), Row("1", 80, 120, 1), Row("2", 140, 180, 2),
            Row("3", 200, 240, 3), Row("4", 260, 300, 4));
        Assert.False(GuardedPageOcr.HasSuspiciousGeometry(layout, 340));
    }

    [Fact]
    public void RepairRows_SplitsTallPrimaryRowFromCandidate()
    {
        var merged = GuardedPageOcr.RepairRowsFromCandidate(
            PrimaryWithTallRow(), CandidateSplittingTallRow(), _ => true);
        Assert.Equal(new[] { 20, 80, 140, 180, 240, 300 }, merged.Lines.Select(line => line.Top).ToArray());
        Assert.Equal(Enumerable.Range(0, 6), merged.Lines.Select(line => line.OrderIndex).ToArray());
        Assert.Contains("+row-repair-v1", merged.Method);
    }

    [Fact]
    public void RepairRows_KeepsTallRowWhenSubRowLacksInk()
    {
        var merged = GuardedPageOcr.RepairRowsFromCandidate(
            PrimaryWithTallRow(), CandidateSplittingTallRow(),
            rect => rect.Top != 180);
        Assert.Equal(new[] { 20, 80, 140, 240, 300 }, merged.Lines.Select(line => line.Top).ToArray());
    }

    [Fact]
    public void RepairRows_KeepsTallRowWhenCandidateCoverageTooLow()
    {
        var candidate = Layout("candidate",
            Row("0", 20, 60, 0), Row("1", 80, 120, 1), Row("2a", 140, 170, 2),
            Row("3", 240, 280, 3), Row("4", 300, 340, 4));
        var merged = GuardedPageOcr.RepairRowsFromCandidate(
            PrimaryWithTallRow(), candidate, _ => true);
        Assert.Equal(new[] { 20, 80, 140, 240, 300 }, merged.Lines.Select(line => line.Top).ToArray());
    }

    [Fact]
    public void RepairRows_FillsEmptyBandFromCandidate()
    {
        var primary = Layout("primary",
            Row("0", 20, 60, 0), Row("1", 80, 120, 1), Row("2", 220, 260, 2),
            Row("3", 280, 320, 3), Row("4", 340, 380, 4));
        var candidate = Layout("candidate",
            Row("0", 20, 60, 0), Row("1", 80, 120, 1), Row("gap", 140, 180, 2),
            Row("2", 220, 260, 3), Row("3", 280, 320, 4), Row("4", 340, 380, 5));
        var merged = GuardedPageOcr.RepairRowsFromCandidate(primary, candidate, _ => true);
        Assert.Equal(new[] { 20, 80, 140, 220, 280, 340 }, merged.Lines.Select(line => line.Top).ToArray());
    }

    [Fact]
    public void RepairRows_ReturnsPrimaryUnchangedWhenNothingAdopted()
    {
        var primary = PrimaryWithTallRow();
        var merged = GuardedPageOcr.RepairRowsFromCandidate(primary, primary, _ => true);
        Assert.Same(primary, merged);
    }

    [Fact]
    public void RepairRows_RequiresInkForGapFill()
    {
        var primary = Layout("primary",
            Row("0", 20, 60, 0), Row("1", 80, 120, 1), Row("2", 220, 260, 2),
            Row("3", 280, 320, 3), Row("4", 340, 380, 4));
        var candidate = Layout("candidate",
            Row("0", 20, 60, 0), Row("1", 80, 120, 1), Row("gap", 140, 180, 2),
            Row("2", 220, 260, 3), Row("3", 280, 320, 4), Row("4", 340, 380, 5));
        var merged = GuardedPageOcr.RepairRowsFromCandidate(primary, candidate,
            rect => rect.Top != 140);
        Assert.Same(primary, merged);
    }

    [Fact]
    public void RepairRows_IgnoresCandidateRowsCentredOutsideTallRow()
    {
        // Candidate row 150..190 overlaps the tall row 140..220 by 40px (80% of its
        // height) but its centre (170) is inside; add a second row entirely below
        // the tall row that also overlaps it only marginally.
        var primary = PrimaryWithTallRow();
        var candidate = Layout("candidate",
            Row("0", 20, 60, 0), Row("1", 80, 120, 1), Row("2a", 140, 180, 2),
            Row("2b", 220, 260, 3), Row("3", 240, 280, 4), Row("4", 300, 340, 5));
        var merged = GuardedPageOcr.RepairRowsFromCandidate(primary, candidate, _ => true);
        // 2b is centred at 240, outside the tall row, so it cannot be adopted and
        // coverage of the tall row is only 40/80; the primary row is kept.
        Assert.Equal(new[] { 20, 80, 140, 240, 300 }, merged.Lines.Select(line => line.Top).ToArray());
    }

    [Fact]
    public void RepairRows_UsesSKRectISignature()
    {
        // Compile-time anchor: the ink predicate receives page-space rects.
        var primary = PrimaryWithTallRow();
        SKRectI? seen = null;
        GuardedPageOcr.RepairRowsFromCandidate(primary, CandidateSplittingTallRow(),
            rect => { seen ??= rect; return true; });
        Assert.NotNull(seen);
        Assert.Equal(100, seen.Value.Left);
        Assert.Equal(500, seen.Value.Right);
    }
}
