using LeviathanText.TestSupport;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Layout;
using SkiaSharp;

namespace LeviathanText.Application.Tests;

public sealed class LearnedLayoutIntegrationTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"lt-learned-{Guid.NewGuid():N}");

    public LearnedLayoutIntegrationTests() => Directory.CreateDirectory(_dir);

    private string WritePage(string name, params (int Top, int Bottom)[] bands) =>
        WritePage(name, bands.Select(band => new SKRect(25, band.Top, 235, band.Bottom)));

    private string WritePage(string name, IEnumerable<SKRect> rectangles)
    {
        var path = Path.Combine(_dir, name + ".png");
        using var bitmap = new SKBitmap(260, 320);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            using var paint = new SKPaint { Color = SKColors.Black };
            foreach (var rectangle in rectangles)
                canvas.DrawRect(rectangle, paint);
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.OpenWrite(path);
        data.SaveTo(stream);
        return path;
    }

    private (NativeProject Project, EntityId SurfaceId) ImageOnlySurface(string imagePath)
    {
        var captureId = new EntityId(EntityKind.Capture, "cap1");
        var surface = new NativeSurface
        {
            Id = new EntityId(EntityKind.Surface, "surf1"),
            Kind = "codex-page",
            Captures = [new NativeCapture
            {
                Id = captureId,
                Frame = new CoordinateFrame { ImageRef = captureId, ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "pending" } },
                ImageLocation = imagePath,
            }],
            Regions = [],
            Lines = [],
        };
        var project = new NativeProject
        {
            Id = new EntityId(EntityKind.Collection, "col1"),
            Name = "learned-layout",
            Objects = [new NativeObject { Id = new EntityId(EntityKind.PhysicalObject, "obj"), Surfaces = [surface] }],
        };
        return (project, surface.Id);
    }

    [FittingFact]
    public void Learned_detector_can_retry_after_empty_opt_in_recovery()
    {
        var training = new List<LayoutTrainingPage>();
        for (int variant = 0; variant < 4; variant++)
        {
            var bands = new (int, int)[] { (20 + variant * 3, 50 + variant * 3), (140, 175), (250 + variant, 285 + variant) };
            training.Add(new LayoutTrainingPage($"p{variant}", WritePage($"p{variant}", bands), bands));
        }
        using var model = PatchLayoutModel.Train(training, new PatchLayoutOptions
        {
            Epochs = 40, BatchSize = 2, InputHeight = 160, MaxInputWidth = 200, Seed = 11,
        });

        var image = WritePage("target", (60, 95), (190, 225));
        var (project, surfaceId) = ImageOnlySurface(image);
        var store = new InMemoryStore();
        store.SaveProject(project);

        var service = new LayoutService(store);
        var before = store.LoadProject(project.Id)!;
        using var emptyDetector = model.WithThreshold(float.PositiveInfinity);
        var empty = service.Detect(before, surfaceId, model: emptyDetector,
            splitFusedLines: true, recoverEdgeLines: true, recoverPeriodicLines: true);
        Assert.Equal(0, empty.LineCount);
        Assert.Empty(empty.Surface.Regions);
        Assert.Empty(empty.Surface.Lines);
        var unchanged = store.LoadProject(project.Id)!;
        Assert.Equal(NativeJson.Save(before), NativeJson.Save(unchanged));

        var abstained = service.Detect(unchanged, surfaceId, model: emptyDetector,
            alternateModel: model, alternateOnFusedSlope: true);
        Assert.Equal(0, abstained.LineCount);
        Assert.Empty(abstained.Surface.Regions);
        Assert.Equal(new SingleColumnLayoutSelection.Decision(false, "no-fused-slope"), abstained.AlternateModelDecision);
        Assert.Equal(NativeJson.Save(before), NativeJson.Save(store.LoadProject(project.Id)!));

        var outcome = service.Detect(unchanged, surfaceId, model: model);
        Assert.True(outcome.LineCount > 0);
        Assert.StartsWith("patch:", outcome.Method);
        Assert.Equal(LayoutSource.Automatic, outcome.Surface.Regions[0].LayoutSource);
    }

    [FittingFact]
    public void Without_a_model_the_projection_detector_is_used()
    {
        var image = WritePage("projection", (40, 80), (160, 200));
        var (project, surfaceId) = ImageOnlySurface(image);
        var store = new InMemoryStore();
        store.SaveProject(project);

        var outcome = new LayoutService(store).Detect(project, surfaceId);

        Assert.StartsWith("ProjectionProfileLayout", outcome.Method);
    }

    [FittingFact]
    public void Learned_columns_keep_source_coordinates_and_column_order()
    {
        var training = new List<LayoutTrainingPage>();
        for (int variant = 0; variant < 4; variant++)
        {
            var bands = new (int, int)[] { (20 + variant * 3, 50 + variant * 3), (140, 175), (250 + variant, 285 + variant) };
            training.Add(new LayoutTrainingPage($"p{variant}", WritePage($"p{variant}", bands), bands));
        }
        using var model = PatchLayoutModel.Train(training, new PatchLayoutOptions
        {
            Epochs = 40, BatchSize = 2, InputHeight = 160, MaxInputWidth = 200, Seed = 11,
        });
        var image = WritePage("columns", new SKRect[]
        {
            new(25, 40, 105, 75), new(25, 160, 105, 195),
            new(155, 70, 235, 105), new(155, 190, 235, 225),
        });
        var leftFirst = Detect(image, detectColumns: true, requireSplit: true);
        var rightFirst = Detect(image, detectColumns: true, rtl: true);
        var supplied = Detect(image, detectColumns: true, gutterX: 128);
        var suppliedRightFirst = Detect(image, detectColumns: true, rtl: true, gutterX: 128);

        Assert.EndsWith("-columns", leftFirst.Method);
        Assert.Equal(4, leftFirst.LineCount);
        var leftToRight = leftFirst.Surface.Lines.Select(line => line.Polygon).ToArray();
        foreach (var column in leftToRight.Take(2))
            Assert.All(column, point => Assert.InRange(point.X, 0, 129));
        foreach (var column in leftToRight.Skip(2))
            Assert.All(column, point => Assert.InRange(point.X, 130, 260));
        Assert.True(leftToRight[0][0].Y < leftToRight[1][0].Y);
        Assert.True(leftToRight[2][0].Y < leftToRight[3][0].Y);
        Assert.Equal(leftToRight.Skip(2).Concat(leftToRight.Take(2)), rightFirst.Surface.Lines.Select(line => line.Polygon));
        Assert.EndsWith("-supplied-gutter-columns", supplied.Method);
        Assert.Equal(4, supplied.LineCount);
        Assert.Equal(128, supplied.Surface.Regions[0].Polygon.Max(point => point.X));
        Assert.Equal(128, supplied.Surface.Regions[1].Polygon.Min(point => point.X));
        Assert.Equal(supplied.Surface.Lines.Skip(2).Concat(supplied.Surface.Lines.Take(2)).Select(line => line.Polygon),
            suppliedRightFirst.Surface.Lines.Select(line => line.Polygon));
        foreach (var outcome in new[] { leftFirst, rightFirst })
        {
            Assert.Equal(new int?[] { 0, 1 }, outcome.Surface.Regions.Select(region => region.ReadingOrderIndex));
            Assert.Equal(outcome.Surface.Regions.Select(region => region.Id),
                outcome.Surface.Lines.Select(line => line.RegionId).Distinct());
        }

        var oneColumn = WritePage("one-column", (60, 95), (190, 225));
        var full = Detect(oneColumn, detectColumns: false);
        var fallback = Detect(oneColumn, detectColumns: true);
        Assert.Equal(full.Method, fallback.Method);
        Assert.Equal(full.Surface.Lines.Select(line => line.Polygon), fallback.Surface.Lines.Select(line => line.Polygon));
        var withFourColumnSearch = Detect(oneColumn, detectColumns: true, checkFourColumns: true);
        Assert.Equal(fallback.Method, withFourColumnSearch.Method);
        Assert.Equal(fallback.Surface.Lines.Select(line => line.Polygon), withFourColumnSearch.Surface.Lines.Select(line => line.Polygon));
        var suppliedAbstention = Detect(image, detectColumns: true, gutterX: 15);
        Assert.Equal(0, suppliedAbstention.LineCount);
        Assert.Empty(suppliedAbstention.Surface.Regions);
        Assert.Throws<ArgumentException>(() => Detect(image, detectColumns: false, gutterX: 128));
        Assert.Throws<ArgumentOutOfRangeException>(() => Detect(image, detectColumns: true, gutterX: 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Detect(image, detectColumns: true, gutterX: 260));

        var fourColumns = WritePage("four-columns", new SKRect[]
        {
            new(8, 40, 55, 75), new(8, 160, 55, 195),
            new(70, 70, 120, 105), new(70, 190, 120, 225),
            new(137, 55, 190, 90), new(137, 205, 190, 240),
            new(202, 85, 254, 120), new(202, 220, 254, 255),
        });
        int[] gutters = [61, 129, 197];
        foreach (int cap in new[] { 12_000_000, 39_700 })
        {
            var four = Detect(fourColumns, true, gutters: gutters, maxPixels: cap);
            var fourRtl = Detect(fourColumns, true, rtl: true, gutters: gutters, maxPixels: cap);
            Assert.EndsWith("-supplied-gutters-columns", four.Method);
            Assert.Equal(8, four.LineCount);
            Assert.Equal(new double[] { 0, 61, 129, 197 }, four.Surface.Regions.Select(region => region.Polygon[0].X));
            Assert.Equal(new double[] { 61, 129, 197, 260 }, four.Surface.Regions.Select(region => region.Polygon[1].X));
            foreach (var ordered in new[] { four, fourRtl })
            {
                Assert.Equal(new int?[] { 0, 1, 2, 3 }, ordered.Surface.Regions.Select(region => region.ReadingOrderIndex));
                Assert.Equal(ordered.Surface.Regions.Select(region => region.Id),
                    ordered.Surface.Lines.Select(line => line.RegionId).Distinct());
                foreach (var region in ordered.Surface.Regions)
                    Assert.All(ordered.Surface.Lines.Where(line => line.RegionId == region.Id), line =>
                        Assert.All(line.Polygon, point => Assert.InRange(point.X, region.Polygon[0].X, region.Polygon[1].X)));
            }
            Assert.Equal(four.Surface.Lines.Chunk(2).Reverse().SelectMany(column => column).Select(line => line.Polygon),
                fourRtl.Surface.Lines.Select(line => line.Polygon));
        }
        var threeColumns = WritePage("three-columns", new SKRect[]
        {
            new(8, 40, 77, 75), new(8, 160, 77, 195),
            new(95, 70, 163, 105), new(95, 190, 163, 225),
            new(181, 55, 251, 90), new(181, 205, 251, 240),
        });
        Assert.Equal(3, Detect(threeColumns, true, gutters: [87, 173]).Surface.Regions.Count);
        var emptyMiddle = WritePage("empty-middle-column", new SKRect[]
        {
            new(8, 40, 77, 75), new(8, 160, 77, 195),
            new(181, 55, 251, 90), new(181, 205, 251, 240),
        });
        Assert.Empty(Detect(emptyMiddle, true, gutters: [87, 173]).Surface.Regions);
        Assert.Throws<ArgumentOutOfRangeException>(() => Detect(fourColumns, true, gutters: [129, 61]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Detect(fourColumns, true, gutters: [61, 61]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Detect(fourColumns, true, gutters: [61, 65, 197]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Detect(fourColumns, true, gutterX: 129, gutters: gutters));
        Assert.Throws<ArgumentOutOfRangeException>(() => Detect(fourColumns, true, gutters: gutters, maxPixels: 4));
        Assert.Throws<ArgumentException>(() => Detect(fourColumns, true, gutters: gutters, checkFourColumns: true));

        LayoutService.Outcome Detect(string path, bool detectColumns, bool rtl = false, bool requireSplit = false,
            int? gutterX = null, int[]? gutters = null, int maxPixels = 12_000_000, bool checkFourColumns = false)
        {
            var (project, surfaceId) = ImageOnlySurface(path);
            var store = new InMemoryStore();
            store.SaveProject(project);
            var before = NativeJson.Save(store.LoadProject(project.Id)!);
            var outcome = new LayoutService(store).Detect(project, surfaceId, maxPixels, model,
                detectColumns: detectColumns, rtlColumns: rtl, requireColumnSplit: requireSplit,
                columnGutterX: gutterX, columnGutters: gutters, checkFourColumns: checkFourColumns);
            if (outcome.Surface.Regions.Count == 0)
                Assert.Equal(before, NativeJson.Save(store.LoadProject(project.Id)!));
            return outcome;
        }
    }

    [Theory]
    [InlineData(38, 32, true)]
    [InlineData(38, 33, false)]
    [InlineData(20, 17, false)]
    [InlineData(3, 0, true)]
    public void Isolation_keeps_the_full_width_after_a_substantial_row_loss(int fullRows, int isolatedRows, bool preserve)
    {
        Assert.Equal(preserve, LayoutService.KeepFullWidth(fullRows, isolatedRows));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }
}
