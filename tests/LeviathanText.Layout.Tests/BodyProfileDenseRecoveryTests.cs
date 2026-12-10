using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class BodyProfileDenseRecoveryTests
{
    [Theory]
    [InlineData(48, 29)]
    [InlineData(63, 23)]
    public void Recovers_variable_counts_and_curvature_from_ink(int rows, int pitch)
    {
        using var page = DensePage(rows, pitch);
        var result = BodyProfileLineRecovery.ProposeDenseBody(page, 5);
        Assert.Equal("supported-dense-body", result.Reason);
        Assert.Equal(rows, result.Lines.Count);
        double prior = -1;
        for (int i = 0; i < result.Lines.Count; i++)
        {
            var line = result.Lines[i];
            Assert.All(line.Polygon, p => { Assert.InRange(p.X, 0, page.Width); Assert.InRange(p.Y, 0, page.Height); });
            Assert.True(line.Baseline.Zip(line.Baseline.Skip(1)).All(p => p.First.X < p.Second.X));
            double center = line.Baseline[line.Baseline.Length / 2].Y;
            Assert.True(center > prior);
            prior = center;
            Assert.True(line.Baseline.Max(p => p.Y) - line.Baseline.Min(p => p.Y) > 8);
        }
    }

    [Theory]
    [InlineData(12)]
    [InlineData(48)]
    public void Does_not_replace_existing_substantial_layouts(int existing)
    {
        using var page = DensePage(48, 29);
        Assert.Empty(BodyProfileLineRecovery.ProposeDenseBody(page, existing).Lines);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rejects_sparse_or_split_bodies(bool split)
    {
        using var page = DensePage(split ? 48 : 24, split ? 29 : 55, split);
        Assert.Empty(BodyProfileLineRecovery.ProposeDenseBody(page, 5).Lines);
    }

    [Fact]
    public void Rejects_blank_paper()
    {
        using var page = new SKBitmap(1280, 1930);
        page.Erase(SKColors.White);
        Assert.Empty(BodyProfileLineRecovery.ProposeDenseBody(page, 0).Lines);
    }

    private static SKBitmap DensePage(int rows, int pitch, bool split = false)
    {
        var page = new SKBitmap(1280, 1930, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(page);
        canvas.Clear(new SKColor(235, 225, 205));
        using var paint = new SKPaint { Color = new SKColor(70, 50, 30), IsAntialias = true };
        for (int row = 0; row < rows; row++)
            for (int x = 210; x < 1170; x += 11)
            {
                if (split && x >= 570 && x <= 760) continue;
                double curve = 19 * Math.Sin((x - 210) / 960.0 * Math.PI) + .025 * (x - 690);
                double center = 190 + row * pitch + curve + 1.3 * Math.Sin(row * .7);
                canvas.DrawRect(x, (float)center - 3, 8, 6, paint);
            }
        return page;
    }
}
