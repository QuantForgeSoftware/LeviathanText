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
}
