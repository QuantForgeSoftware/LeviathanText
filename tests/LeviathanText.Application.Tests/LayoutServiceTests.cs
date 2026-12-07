using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using SkiaSharp;

namespace LeviathanText.Application.Tests;

public sealed class LayoutServiceTests : IDisposable
{
    private readonly string _image = Path.Combine(Path.GetTempPath(), $"lt-layout-{Guid.NewGuid():N}.png");

    public LayoutServiceTests()
    {
        // A page larger than the preview budget: detection runs scaled, coordinates map back.
        using var surface = SKSurface.Create(new SKImageInfo(1200, 800));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);
        using var paint = new SKPaint { Color = SKColors.Black };
        canvas.DrawRect(new SKRect(100, 100, 1100, 140), paint);
        canvas.DrawRect(new SKRect(100, 400, 1100, 440), paint);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 90);
        using var stream = File.OpenWrite(_image);
        data.SaveTo(stream);
    }

    private (NativeProject Project, EntityId SurfaceId) Seed(InMemoryStore store, EntityId? frame = null)
    {
        var captureId = new EntityId(EntityKind.Capture, "cap1");
        var surface = new NativeSurface
        {
            Id = new EntityId(EntityKind.Surface, "surf1"),
            Kind = "page",
            Captures = [new NativeCapture
            {
                Id = captureId,
                Frame = new CoordinateFrame { ImageRef = frame ?? captureId, ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "pending" } },
                ImageLocation = _image,
                WidthPx = 1200,
                HeightPx = 800,
            }],
            Regions = [],
            Lines = [],
        };
        var project = new NativeProject
        {
            Id = new EntityId(EntityKind.Collection, "col1"),
            Name = "layout-scale",
            Objects = [new NativeObject { Id = new EntityId(EntityKind.PhysicalObject, "obj1"), Surfaces = [surface] }],
        };
        store.SaveProject(project);
        return (project, surface.Id);
    }

    [Fact]
    public void Preview_returns_source_polygons_without_changing_the_project()
    {
        var store = new InMemoryStore();
        var (project, surfaceId) = Seed(store);
        var stored = store.LoadProject(project.Id)!;
        var layout = new LayoutService(store);

        var preview = layout.Detect(stored, surfaceId, maxPixels: 300_000, previewOnly: true,
            beforePersist: () => throw new InvalidOperationException("Preview attempted to persist."));

        Assert.Equal(stored.Version, preview.Project.Version);
        Assert.Equal(stored.Version, store.LoadProject(project.Id)!.Version);
        Assert.Empty(store.LoadProject(project.Id)!.Objects.Single().Surfaces.Single().Lines);
        Assert.NotEmpty(preview.Surface.Lines);

        var saved = layout.Detect(stored, surfaceId, maxPixels: 300_000);
        Assert.Equal(preview.LineCount, saved.LineCount);
        Assert.Equal(preview.Surface.Lines.SelectMany(line => line.Polygon),
            saved.Surface.Lines.SelectMany(line => line.Polygon));
    }

    [Fact]
    public void Scaled_detection_maps_geometry_back_to_the_original_frame()
    {
        var store = new InMemoryStore();
        var (project, surfaceId) = Seed(store);

        var outcome = new LayoutService(store).Detect(project, surfaceId, maxPixels: 300_000);

        Assert.True(outcome.LineCount >= 2);
        Assert.All(outcome.Surface.Lines, line =>
        {
            Assert.All(line.Polygon, p =>
            {
                Assert.InRange(p.X, 0, 1200);
                Assert.InRange(p.Y, 0, 800);
            });
        });

        var tops = outcome.Surface.Lines.Select(l => l.Polygon.Min(p => p.Y)).OrderBy(y => y).ToList();
        Assert.Contains(tops, y => Math.Abs(y - 100) <= 25);
        Assert.Contains(tops, y => Math.Abs(y - 400) <= 25);
    }

    [Fact]
    public void Automatic_layout_persists_geometry_in_the_declared_source_frame()
    {
        var image = File.ReadAllBytes(_image);
        var controlStore = new InMemoryStore();
        var (control, controlSurfaceId) = Seed(controlStore);
        var reference = new LayoutService(controlStore).Detect(control, controlSurfaceId, maxPixels: 300_000);

        var derivative = new EntityId(EntityKind.Derivative, "generated-frame");
        var store = new InMemoryStore();
        var (project, surfaceId) = Seed(store, derivative);
        var beforeCapture = Assert.Single(project.Objects[0].Surfaces[0].Captures);
        Assert.NotEqual(derivative, beforeCapture.Id);
        var outcome = new LayoutService(store).Detect(project, surfaceId, maxPixels: 300_000);
        var persisted = store.LoadProject(project.Id)!;
        var surface = Assert.Single(Assert.Single(persisted.Objects).Surfaces);
        var region = Assert.Single(surface.Regions);

        Assert.True(outcome.LineCount >= 2);
        Assert.Equal(reference.LineCount, outcome.LineCount);
        Assert.Equal(reference.Method, outcome.Method);
        Assert.Equal(reference.Surface.Regions[0].Polygon.ToArray(), region.Polygon.ToArray());
        Assert.Equal(derivative, region.FrameRef);
        Assert.Equal(reference.Surface.Captures[0].Id, Assert.Single(surface.Captures).Id);
        Assert.Equal(beforeCapture, Assert.Single(surface.Captures));
        foreach (var (ordinary, placed) in reference.Surface.Lines.Zip(surface.Lines))
        {
            Assert.Equal(ordinary.Polygon.ToArray(), placed.Polygon.ToArray());
            Assert.Equal(ordinary.Baseline.ToArray(), placed.Baseline.ToArray());
            Assert.Equal(region.Id, placed.RegionId);
            Assert.Equal(derivative, placed.FrameRef);
        }
        Assert.Equal(2L, persisted.Version);
        Assert.Equal(NativeJson.Save(outcome.Project), NativeJson.Save(persisted));
        Assert.Equal(image, File.ReadAllBytes(_image));
    }

    [Theory]
    [InlineData("wrong-own-width", false)]
    [InlineData("wrong-alias-height", false)]
    [InlineData("matching", true)]
    [InlineData("unknown", true)]
    [InlineData("iiif-unknown", true)]
    public void Scaled_layout_validates_observed_raw_dimensions_before_publication(string scenario, bool accepted)
    {
        var (seed, surfaceId) = Seed(new InMemoryStore(), new EntityId(EntityKind.Derivative, "generated-raw-frame"));
        var obj = seed.Objects[0];
        var surface = obj.Surfaces[0];
        var capture = surface.Captures[0] with
        {
            WidthPx = scenario is "unknown" or "iiif-unknown" ? null : scenario == "wrong-own-width" ? 1199 : 1200,
            HeightPx = scenario is "unknown" or "iiif-unknown" ? null : 800,
        };
        var captures = scenario == "wrong-alias-height" ? new[]
        {
            capture,
            capture with
            {
                Id = new EntityId(EntityKind.Capture, "generated-alias"),
                ImageLocation = _image + ".unread",
                WidthPx = null,
                HeightPx = 799,
            },
        } : new[] { capture };
        if (scenario == "iiif-unknown")
            surface = surface with { ExternalRefs = new Dictionary<string, string>
                { [$"{InterchangeService.IiifImageRefPrefix}{capture.Id}"] = "https://example.invalid/photo.png" } };
        var generated = seed with { Objects = [obj with { Surfaces = [surface with { Captures = captures }] }] };
        var png = File.ReadAllBytes(_image);
        var directory = Directory.CreateTempSubdirectory("lt-layout-dimensions-");
        try
        {
            var database = Path.Combine(directory.FullName, "store.db");
            using var store = new LocalStore(database);
            Assert.Equal(1L, store.SaveProject(generated));
            var project = store.LoadProject(generated.Id)!;
            var before = NativeJson.Save(project);
            var bytes = File.ReadAllBytes(database);
            var cache = directory.CreateSubdirectory("cache");
            var unrelatedCache = Path.Combine(cache.FullName, "unrelated.cache");
            byte[] cacheBytes = [1, 3, 5];
            File.WriteAllBytes(unrelatedCache, cacheBytes);
            var service = new LayoutService(store, new ImageResolver(store, cache.FullName));
            var error = Record.Exception(() => service.Detect(project, surfaceId, maxPixels: 300_000));
            var persisted = store.LoadProject(project.Id)!;
            var result = persisted.Objects[0].Surfaces[0];

            Assert.Equal(png, File.ReadAllBytes(_image));
            Assert.Equal(cacheBytes, File.ReadAllBytes(unrelatedCache));
            Assert.Single(cache.GetFileSystemInfos());
            if (accepted)
            {
                Assert.Null(error);
                Assert.Equal(2L, persisted.Version);
                Assert.Equal(new PointD(1200, 800), Assert.Single(result.Regions).Polygon[2]);
                Assert.True(result.Lines.Count >= 2);
                Assert.All(result.Lines, line => Assert.Equal(capture.Frame.ImageRef, line.FrameRef));
                var expectedCapture = scenario == "iiif-unknown"
                    ? capture with { WidthPx = 1200, HeightPx = 800 } : capture;
                Assert.Equal(expectedCapture, Assert.Single(result.Captures));
            }
            else
            {
                Assert.Equal((1L, 0, 0), (persisted.Version, result.Regions.Count, result.Lines.Count));
                Assert.Equal(ErrorCode.FrameUnregistered, Assert.IsType<LeviathanException>(error).Error.Code);
                Assert.Equal(before, NativeJson.Save(persisted));
                Assert.Equal(bytes, File.ReadAllBytes(database));
            }
        }
        finally { directory.Delete(recursive: true); }
    }

    public void Dispose()
    {
        if (File.Exists(_image)) File.Delete(_image);
    }
}
