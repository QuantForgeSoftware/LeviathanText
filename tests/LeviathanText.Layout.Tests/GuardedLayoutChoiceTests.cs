using LeviathanText.Contracts;
using LeviathanText.Layout;
using SkiaSharp;

namespace LeviathanText.Layout.Tests;

public sealed class GuardedLayoutChoiceTests
{
    [Fact]
    public void Paper_grid_keeps_the_first_block_of_parallel_four_column_writing()
    {
        using var page = ParallelPaper(fourColumns: true);
        var existing = MissingRows();
        string checksum = LeviathanText.Imaging.LineCropper.ChecksumOfBitmap(page).Digest;

        var proposal = BodyProfileLineRecovery.ProposePaperSupportedGrid(page, existing, out string reason);

        var lines = Assert.IsType<BodyProfileLineRecovery.SlopedRun>(proposal).Lines;
        Assert.Contains("primary-block", reason);
        Assert.NotEmpty(lines);
        Assert.All(lines, line =>
        {
            Assert.InRange(line.Left, 50, 260);
            Assert.InRange(line.Right, 60, 270);
        });
        Assert.Equal(checksum, LeviathanText.Imaging.LineCropper.ChecksumOfBitmap(page).Digest);
        Assert.Equal(MissingRows(), existing);
    }

    [Fact]
    public void Paper_grid_abstains_when_two_parallel_writing_blocks_are_detected()
    {
        using var page = ParallelPaper(fourColumns: false);

        var proposal = BodyProfileLineRecovery.ProposePaperSupportedGrid(page, MissingRows(), out string reason);

        Assert.Null(proposal);
        Assert.Equal("parallel-writing-detected", reason);
    }

    [Fact]
    public void Narrow_marginal_stain_fragment_does_not_count_as_second_writing_column()
    {
        using var page = ParallelPaper(fourColumns: true, narrowFragment: true);

        var proposal = BodyProfileLineRecovery.ProposePaperSupportedGrid(page, MissingRows(), out string reason);

        Assert.IsType<BodyProfileLineRecovery.SlopedRun>(proposal);
        Assert.Contains("supported-paper-grid", reason);
        Assert.DoesNotContain("parallel-writing-detected", reason);
    }

    [Fact]
    public void Contrast_preview_is_withheld_on_a_mostly_dark_frame()
    {
        using var dark = new SKBitmap(200, 200, SKColorType.Bgra8888, SKAlphaType.Opaque);
        dark.Erase(new SKColor(12, 12, 12));
        using (var canvas = new SKCanvas(dark))
        using (var paper = new SKPaint { Color = new SKColor(225, 225, 225) })
            canvas.DrawRect(new SKRect(130, 10, 190, 190), paper);
        using var bright = new SKBitmap(200, 200, SKColorType.Bgra8888, SKAlphaType.Opaque);
        bright.Erase(new SKColor(225, 225, 225));

        Assert.False(LayoutContrast.HasSupportedPaperArea(dark, out double darkFraction));
        Assert.True(LayoutContrast.HasSupportedPaperArea(bright, out double brightFraction));
        Assert.True(darkFraction < .35 && brightFraction > .95);
        Assert.Null(LayoutContrast.NormalizePreviewIfSupported(dark));
    }

    [Fact]
    public void Guarded_choice_keeps_the_original_layout_and_logs_low_paper_contrast_rejection()
    {
        using var page = new SKBitmap(240, 280, SKColorType.Bgra8888, SKAlphaType.Opaque);
        page.Erase(new SKColor(10, 10, 10));
        using (var canvas = new SKCanvas(page))
        using (var paper = new SKPaint { Color = new SKColor(230, 230, 230) })
            canvas.DrawRect(new SKRect(150, 10, 235, 270), paper);
        var primary = Layout(5, 240, 280, index => (20 + 35 * index, 40 + 35 * index));
        var contrast = Layout(28, 240, 280, index => (10 + 9 * index, 18 + 9 * index));

        var decision = GuardedLayoutChoice.Choose(page, primary, contrast);

        Assert.False(decision.Changed);
        Assert.Same(primary, decision.Layout);
        Assert.Contains("low-paper-area", decision.Reason);
    }

    [Fact]
    public void Guarded_choice_accepts_supported_contrast_gain_and_records_its_method()
    {
        using var page = new SKBitmap(240, 520, SKColorType.Bgra8888, SKAlphaType.Opaque);
        page.Erase(new SKColor(230, 230, 230));
        var primary = Layout(8, 240, 520, index => (15 + 50 * index, 45 + 50 * index));
        var contrast = Layout(24, 240, 520, index => (10 + 20 * index, 26 + 20 * index));

        var decision = GuardedLayoutChoice.Choose(page, primary, contrast);

        Assert.True(decision.Changed);
        Assert.Equal(24, decision.Layout.Lines.Count);
        Assert.Contains(GuardedLayoutChoice.ContrastFallbackMethod, decision.Layout.Method);
        Assert.Equal("used-contrast-fallback-v1", decision.Reason);
    }

    [Fact]
    public void Foreground_guard_rejects_weak_run_and_tiny_border_but_keeps_title_and_strong_rows()
    {
        using var page = new SKBitmap(240, 420, SKColorType.Bgra8888, SKAlphaType.Opaque);
        page.Erase(new SKColor(220, 218, 205));
        using var canvas = new SKCanvas(page);
        using var ink = new SKPaint { Color = new SKColor(10, 10, 10) };
        using var bleed = new SKPaint { Color = new SKColor(207, 205, 193) };
        canvas.DrawRect(new SKRect(30, 38, 210, 40), ink);
        canvas.DrawRect(new SKRect(30, 93, 210, 95), ink);
        canvas.DrawRect(new SKRect(30, 148, 210, 150), ink);
        // Two consecutive faint bleed-through bands in a blank field.
        canvas.DrawRect(new SKRect(30, 213, 210, 215), bleed);
        canvas.DrawRect(new SKRect(30, 258, 210, 260), bleed);
        // Isolated short title stays; a very thin bottom border row is rejected.
        canvas.DrawRect(new SKRect(85, 318, 155, 320), ink);
        canvas.DrawRect(new SKRect(30, 401, 210, 402), ink);
        canvas.Flush();
        DetectedLine Row(string id, int top, int bottom) => new()
        {
            Id = new EntityId(EntityKind.Region, id), Left = 30, Right = 210,
            Top = top, Bottom = bottom, OrderIndex = int.Parse(id),
        };
        var lines = new[]
        {
            Row("0", 30, 52), Row("1", 85, 107), Row("2", 140, 162), Row("3", 205, 227),
            Row("4", 250, 272), Row("5", 310, 332), Row("6", 400, 404),
        };
        var layout = new LayoutResult(lines, "test-layout", "test-hash");

        var filtered = GuardedLayoutChoice.FilterForegroundRows(page, layout);

        Assert.True(filtered.Lines.Count == 4,
            $"kept {filtered.Lines.Count}: " + string.Join(",", filtered.Lines.Select(line => $"{line.Id.Suffix}@{line.Top}-{line.Bottom}")));
        Assert.Equal(["0", "1", "2", "5"], filtered.Lines.Select(line => line.Id.Suffix).ToArray());
        Assert.Contains("foreground-row-guard-v1", filtered.Method);
    }

    [Fact]
    public void Foreground_guard_leaves_low_paper_dark_frames_unchanged()
    {
        using var page = new SKBitmap(240, 240, SKColorType.Bgra8888, SKAlphaType.Opaque);
        page.Erase(new SKColor(12, 12, 12));
        using (var canvas = new SKCanvas(page))
        using (var ink = new SKPaint { Color = new SKColor(230, 230, 230) })
        {
            canvas.DrawRect(new SKRect(130, 20, 190, 50), ink);
            canvas.DrawRect(new SKRect(130, 80, 190, 110), ink);
        }
        var lines = new[]
        {
            new DetectedLine { Id = new(EntityKind.Region, "0"), Left = 130, Right = 190, Top = 20, Bottom = 50, OrderIndex = 0 },
            new DetectedLine { Id = new(EntityKind.Region, "1"), Left = 130, Right = 190, Top = 80, Bottom = 110, OrderIndex = 1 },
        };
        var layout = new LayoutResult(lines, "test-layout", "test-hash");

        var filtered = GuardedLayoutChoice.FilterForegroundRows(page, layout);

        Assert.Same(layout, filtered);
    }

    [Fact]
    public void Row_gap_repair_adds_only_foreground_supported_rows_in_large_gaps()
    {
        using var page = new SKBitmap(240, 500, SKColorType.Bgra8888, SKAlphaType.Opaque);
        page.Erase(new SKColor(220, 218, 205));
        using (var canvas = new SKCanvas(page))
        using (var ink = new SKPaint { Color = new SKColor(10, 10, 10) })
        {
            foreach (int center in new[] { 40, 80, 120, 160, 200, 240, 280, 320, 360 })
                canvas.DrawRect(new SKRect(30, center - 1, 210, center + 1), ink);
            canvas.Flush();
        }
        var lines = new[] { 40, 80, 120, 160, 360 }.Select((center, index) => new DetectedLine
        {
            Id = new EntityId(EntityKind.Region, $"row{index}"), Left = 30, Right = 210,
            Top = center - 10, Bottom = center + 10, OrderIndex = index,
        }).ToArray();
        var layout = new LayoutResult(lines, "test-layout", "test-hash");

        var repaired = BodyProfileLineRecovery.RepairRowGaps(page, layout);

        Assert.Equal(9, repaired.Lines.Count);
        Assert.Equal([40, 80, 120, 160, 200, 240, 280, 320, 360],
            repaired.Lines.Select(line => (line.Top + line.Bottom) / 2).ToArray());
        Assert.Contains(BodyProfileLineRecovery.RowGapRepairMethod, repaired.Method);

        using var blank = new SKBitmap(240, 500, SKColorType.Bgra8888, SKAlphaType.Opaque);
        blank.Erase(new SKColor(220, 218, 205));
        using (var canvas = new SKCanvas(blank))
        using (var ink = new SKPaint { Color = new SKColor(10, 10, 10) })
        {
            foreach (int center in new[] { 40, 80, 120, 160, 360 })
                canvas.DrawRect(new SKRect(30, center - 1, 210, center + 1), ink);
            canvas.Flush();
        }
        Assert.Same(layout, BodyProfileLineRecovery.RepairRowGaps(blank, layout));
    }

    private static LayoutResult Layout(int count, int width, int height, Func<int, (int Top, int Bottom)> rows)
    {
        var lines = Enumerable.Range(0, count).Select(index =>
        {
            var (top, bottom) = rows(index);
            return new DetectedLine
            {
                Id = new EntityId(EntityKind.Region, $"r{index}"),
                Left = 10, Right = width - 10, Top = top, Bottom = bottom, OrderIndex = index,
            };
        }).ToArray();
        return new LayoutResult(lines, "test-layout", "test-hash");
    }

    private static SKRectI[] MissingRows() => Enumerable.Range(0, 28)
        .Where(index => index is not (5 or 6 or 13 or 22))
        .Select(index => new SKRectI(45, 86 + 22 * index, 552, 106 + 22 * index)).ToArray();

    private static SKBitmap ParallelPaper(bool fourColumns, bool narrowFragment = false)
    {
        var page = new SKBitmap(600, 800);
        using var canvas = new SKCanvas(page);
        using var paper = new SKPaint { Color = SKColors.AntiqueWhite };
        using var ink = new SKPaint { Color = SKColors.Black, StrokeWidth = 6 };
        canvas.Clear(SKColors.DarkSlateGray);
        canvas.DrawRect(new SKRect(55, 45, 548, 747), paper);
        (int Left, int Right)[] columns = narrowFragment
            ? [(140, 155), (205, 475)]
            : fourColumns
                ? [(85, 125), (165, 225), (295, 345), (405, 475)]
                : [(100, 240), (350, 490)];
        for (int row = 0; row < 28; row++)
        {
            float y = 96 + 22 * row;
            foreach (var (left, right) in columns)
                for (int x = left; x < right; x += 16)
                    canvas.DrawLine(x, y, x + 11, y - .02f * 11, ink);
        }
        canvas.Flush();
        return page;
    }
}
