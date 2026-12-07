using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Layout;

namespace LeviathanText.Application.Tests;

public sealed class ColumnLineInsertionTests
{
    [Fact]
    public void Keeps_primary_lines_and_frame_identity_in_the_declared_region_order()
    {
        var capture = new EntityId(EntityKind.Capture, "test-source");
        var right = Region("right", 0);
        var left = Region("left", 1);
        var first = Line("first", right, 70);
        var second = Line("second", right, 135);
        var third = Line("third", left, 90);
        ColumnLineRecovery.Row[][] additions =
        [
            [new(500, 105, 860, 123)],
            [new(55, 53, 387, 69)],
        ];

        var result = LayoutService.InsertColumnLines([first, second, third], [right, left], additions);

        Assert.Equal(5, result.Count);
        Assert.Same(first, result[0]);
        Assert.Same(second, result[2]);
        Assert.Same(third, result[4]);
        Assert.Equal(right.Id, result[1].RegionId);
        Assert.Equal(left.Id, result[3].RegionId);
        Assert.Equal(capture, result[1].FrameRef);
        Assert.Equal(capture, result[3].FrameRef);
        Assert.Equal(5, result.Select(line => line.Id).Distinct().Count());
        Assert.Equal([new PointD(500, 123), new PointD(860, 123)], result[1].Baseline);

        NativeRegion Region(string id, int order) => new()
        {
            Id = new EntityId(EntityKind.Region, id), FrameRef = capture,
            Polygon = [new PointD(0, 0), new PointD(1, 0), new PointD(1, 1), new PointD(0, 1)],
            ReadingOrderIndex = order,
        };

        NativeLine Line(string id, NativeRegion region, double top) => new()
        {
            Id = new EntityId(EntityKind.Line, id), RegionId = region.Id, FrameRef = capture,
            Polygon = [new PointD(1, top), new PointD(20, top), new PointD(20, top + 10), new PointD(1, top + 10)],
        };
    }
}
