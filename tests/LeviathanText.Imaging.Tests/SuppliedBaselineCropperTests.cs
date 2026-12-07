using SkiaSharp;

namespace LeviathanText.Imaging.Tests;

public sealed class SuppliedBaselineCropperTests
{
    [Fact]
    public void Linear_plan_preserves_the_horizontal_extent_and_resamples_only_the_vertical_axis()
    {
        using var source = new SKBitmap(new SKImageInfo(100, 80, SKColorType.Rgba8888, SKAlphaType.Opaque));
        for (int y = 0; y < source.Height; y++)
        for (int x = 0; x < source.Width; x++)
            source.SetPixel(x, y, new SKColor((byte)x, (byte)(2 * y), 255));
        var before = LineCropper.ChecksumOfBitmap(source);
        SKPoint[] polygon = [new(10, 23), new(90, 31), new(90, 43), new(10, 35)];
        SKPoint[] baseline = [new(10, 30), new(90, 38)];
        var standard = LineCropper.PlanCrop(source.Width, source.Height, polygon);

        var plan = Assert.IsType<SuppliedBaselineCropper.Rectification>(
            SuppliedBaselineCropper.TryPlan(source.Width, source.Height, polygon, baseline));
        using var crop = SuppliedBaselineCropper.Extract(source, plan);

        Assert.Equal(SuppliedBaselineCropper.Method.Linear, plan.Kind);
        Assert.Equal((standard.Left, standard.Width), (plan.SourceLeft, crop.Width));
        Assert.True(crop.Height < standard.Height);
        Assert.Equal(50, plan.AnchorX);
        Assert.Equal(.1, plan.Slope, 10);
        var sample = crop.GetPixel(25 - plan.SourceLeft, 36 - plan.RectifiedTop);
        Assert.Equal(new SKColor(25, 67, 255), sample);
        Assert.Equal(before, LineCropper.ChecksumOfBitmap(source));
    }

    [Fact]
    public void Reviewed_curve_contains_the_warped_polygon_at_interior_knots()
    {
        SKPoint[] polygon = [new(10, 20), new(90, 20), new(90, 40), new(10, 40)];
        SKPoint[] baseline = [new(10, 29), new(25, 34), new(40, 37), new(55, 37), new(70, 34), new(90, 29)];

        var plan = Assert.IsType<SuppliedBaselineCropper.Rectification>(
            SuppliedBaselineCropper.TryPlan(100, 80, polygon, baseline));

        Assert.Equal(SuppliedBaselineCropper.Method.Piecewise, plan.Kind);
        Assert.Equal(6, plan.Knots.Count);
        Assert.True(plan.RectifiedTop <= 20 - (37 - plan.AnchorY));
        Assert.True(plan.RectifiedTop + plan.Height >= 40 - (29 - plan.AnchorY));
        using var otherFrame = new SKBitmap(new SKImageInfo(101, 80, SKColorType.Rgba8888, SKAlphaType.Opaque));
        Assert.Throws<ArgumentException>(() => SuppliedBaselineCropper.Extract(otherFrame, plan));
    }

    [Fact]
    public void Flat_short_and_out_of_frame_source_traces_do_not_produce_a_derivative()
    {
        SKPoint[] polygon = [new(10, 22), new(90, 22), new(90, 40), new(10, 40)];
        Assert.Null(SuppliedBaselineCropper.TryPlan(100, 80, polygon, [new(10, 35), new(90, 35)]));
        Assert.Null(SuppliedBaselineCropper.TryPlan(100, 80, polygon, [new(40, 35), new(55, 37)]));
        Assert.Throws<ArgumentException>(() =>
            SuppliedBaselineCropper.TryPlan(100, 80, polygon, [new(10, 35), new(101, 42)]));
    }

    [Fact]
    public void Guarded_retry_recovers_a_curved_trace_with_short_steep_segments()
    {
        var (polygon, smooth) = ReviewedBend();
        var trace = smooth.Take(6).Append(new SKPoint(1108, smooth[5].Y + 24)).Concat(smooth.Skip(6)).ToArray();
        var ordinary = Assert.IsType<SuppliedBaselineCropper.Rectification>(
            SuppliedBaselineCropper.TryPlan(2700, 400, polygon, trace));
        var retried = Assert.IsType<SuppliedBaselineCropper.Rectification>(
            SuppliedBaselineCropper.TryPlan(2700, 400, polygon, trace, true, out var reason));

        Assert.Equal(SuppliedBaselineCropper.Method.Linear, ordinary.Kind);
        Assert.Equal(SuppliedBaselineCropper.Method.Piecewise, retried.Kind);
        Assert.Equal(SuppliedBaselineCropper.RetryReason.SteepSegments, reason);
        Assert.Equal((ordinary.SourceLeft, ordinary.Width), (retried.SourceLeft, retried.Width));
        Assert.True(retried.Height < ordinary.Height);
        Assert.Equal(smooth[0].X, retried.Knots[0].X);
        Assert.Equal(smooth[^1].X, retried.Knots[^1].X);
        Assert.All(retried.Knots.Zip(retried.Knots.Skip(1)), pair =>
            Assert.InRange(Math.Abs((pair.Second.Y - pair.First.Y) / (pair.Second.X - pair.First.X)), 0, .45));
    }

    [Fact]
    public void Endpoint_retry_is_bounded_and_keeps_already_valid_piecewise_geometry()
    {
        var (polygon, smooth) = ReviewedBend();
        var current = Assert.IsType<SuppliedBaselineCropper.Rectification>(
            SuppliedBaselineCropper.TryPlan(2700, 400, polygon, smooth, true, out var unchanged));
        Assert.Equal(SuppliedBaselineCropper.Method.Piecewise, current.Kind);
        Assert.Null(unchanged);
        Assert.Equal(smooth.Length, current.Knots.Count);

        SKPoint[] slightlyOutside = [new(78, smooth[0].Y), .. smooth, new(2527, smooth[^1].Y)];
        Assert.Null(SuppliedBaselineCropper.TryPlan(2700, 400, polygon, slightlyOutside));
        var retried = Assert.IsType<SuppliedBaselineCropper.Rectification>(
            SuppliedBaselineCropper.TryPlan(2700, 400, polygon, slightlyOutside, true, out var reason));
        Assert.Equal(SuppliedBaselineCropper.RetryReason.OutsideContourEndpoints, reason);
        Assert.Equal(smooth[0].X, retried.Knots[0].X);
        Assert.Equal(smooth[^1].X, retried.Knots[^1].X);

        slightlyOutside[0] = new SKPoint(60, smooth[0].Y);
        Assert.Null(SuppliedBaselineCropper.TryPlan(2700, 400, polygon, slightlyOutside, true, out reason));
        Assert.Null(reason);
    }

    private static (SKPoint[] Polygon, SKPoint[] Baseline) ReviewedBend()
    {
        int[] heights = [226, 211, 197, 186, 178, 172, 170, 170, 173, 178, 186, 198, 212];
        var trace = heights.Select((y, i) => new SKPoint(100 + 200 * i, y - 5 * i)).ToArray();
        SKPoint[] polygon = [.. trace.Select(p => new SKPoint(p.X, p.Y - 23)),
            .. trace.Reverse().Select(p => new SKPoint(p.X, p.Y + 9))];
        return (polygon, trace);
    }
}
