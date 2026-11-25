using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class GeometryServiceTests
{
    private static (EntityId LineId, EntityId SurfaceId, GeometryService Service, InMemoryStore Store) Setup()
    {
        var store = new InMemoryStore();
        store.SaveProject(SampleProjectBuilder.Build());
        var project = SampleProjectBuilder.Build();
        var surface = project.Objects[0].Surfaces[0];
        return (surface.Lines[0].Id, surface.Id, new GeometryService(store), store);
    }

    private static NativeProject Load(InMemoryStore store, EntityId id) =>
        store.LoadProject(id) ?? throw new InvalidOperationException("project missing");

    [Fact]
    public void Concurrent_geometry_writes_are_rejected_instead_of_lost()
    {
        var (lineId, _, service, store) = Setup();
        var first = Load(store, SampleProjectBuilder.Build().Id);
        var second = Load(store, SampleProjectBuilder.Build().Id);
        IReadOnlyList<PointD> polygon = [new(5, 5), new(120, 5), new(120, 40), new(5, 40)];
        IReadOnlyList<PointD> baseline = [new(6, 38), new(118, 36)];

        service.SetLineGeometry(first, lineId, polygon, baseline);
        var stale = Assert.Throws<LeviathanException>(() =>
            service.SetLineGeometry(second, lineId, polygon, baseline));

        Assert.Equal(ErrorCode.RevisionConflict, stale.Error.Code);
        Assert.Equal(polygon, Load(store, first.Id).Objects[0].Surfaces[0]
            .Lines.Single(l => l.Id == lineId).Polygon);
    }

    [Fact]
    public void A_line_geometry_edit_can_be_restored_from_the_append_only_audit()
    {
        var (lineId, surfaceId, service, store) = Setup();
        var project = Load(store, SampleProjectBuilder.Build().Id);
        IReadOnlyList<PointD> first = [new(5, 5), new(120, 5), new(120, 40), new(5, 40)];
        IReadOnlyList<PointD> baseline = [new(6, 38), new(118, 36)];
        var (afterFirst, _, _) = service.SetLineGeometry(project, lineId, first, baseline);

        IReadOnlyList<PointD> second = [new(10, 10), new(130, 10), new(130, 50), new(10, 50)];
        var (afterSecond, secondSurface, _) = service.SetLineGeometry(afterFirst, lineId, second, baseline);
        var editId = secondSurface.GeometryEdits[^1].Id; // its before-state is the first polygon

        var (restored, restoredSurface, restoreEdit) =
            service.RestoreLineGeometry(afterSecond, surfaceId, editId, "restorer");

        Assert.Equal(first, restoredSurface.Lines.Single(l => l.Id == lineId).Polygon);
        Assert.Equal("restored " + editId, restoreEdit.Note);
        Assert.Equal(GeometryEditKind.LineGeometry, restoreEdit.Kind);
        Assert.Contains(restoredSurface.GeometryEdits, e => e.Id == editId);
        Assert.Equal(first, Load(store, restored.Id).Objects[0].Surfaces[0]
            .Lines.Single(l => l.Id == lineId).Polygon);
    }

    [Fact]
    public void SetLineGeometry_updates_and_persists()
    {
        var (lineId, _, service, store) = Setup();
        var project = Load(store, SampleProjectBuilder.Build().Id);
        IReadOnlyList<PointD> polygon = [new(5, 5), new(120, 5), new(120, 40), new(5, 40)];
        IReadOnlyList<PointD> baseline = [new(6, 38), new(118, 36)];

        var (updated, _, line) = service.SetLineGeometry(project, lineId, polygon, baseline);

        Assert.Equal(polygon, line.Polygon);
        Assert.Equal(baseline, line.Baseline);

        var edit = Assert.Single(updated.Objects[0].Surfaces[0].GeometryEdits);
        Assert.Equal(GeometryEditKind.LineGeometry, edit.Kind);
        Assert.Equal("manual-editor", edit.Author);
        Assert.NotNull(edit.Before);
        Assert.NotNull(edit.After);

        var reloadedSurface = Load(store, updated.Id).Objects[0].Surfaces[0];
        var reloaded = reloadedSurface.Lines[0];
        Assert.Equal(4, reloaded.Polygon.Count);
        Assert.Equal(2, reloaded.Baseline.Count);
        Assert.Single(reloadedSurface.GeometryEdits); // audit survives persistence
    }

    [Fact]
    public void Polygon_with_fewer_than_three_points_is_rejected()
    {
        var (lineId, _, service, store) = Setup();
        var project = Load(store, SampleProjectBuilder.Build().Id);
        var ex = Assert.Throws<LeviathanException>(() =>
            service.SetLineGeometry(project, lineId, [new(0, 0), new(1, 1)], []));
        Assert.Equal(ErrorCode.StageContractViolation, ex.Error.Code);
    }

    [Fact]
    public void Infinite_coordinates_are_rejected()
    {
        var (lineId, _, service, store) = Setup();
        var project = Load(store, SampleProjectBuilder.Build().Id);
        var ex = Assert.Throws<LeviathanException>(() =>
            service.SetLineGeometry(project, lineId,
                [new(0, 0), new(double.PositiveInfinity, 1), new(1, 1)], []));
        Assert.Equal(ErrorCode.StageContractViolation, ex.Error.Code);
        Assert.Contains("finite", ex.Error.Message);
    }

    [Fact]
    public void Baseline_with_one_point_is_rejected()
    {
        var (lineId, _, service, store) = Setup();
        var project = Load(store, SampleProjectBuilder.Build().Id);
        var ex = Assert.Throws<LeviathanException>(() =>
            service.SetLineGeometry(project, lineId,
                [new(0, 0), new(10, 0), new(10, 10)], [new(1, 1)]));
        Assert.Contains("two points", ex.Error.Message);
    }

    [Fact]
    public void SetReadingOrder_reorders_regions_and_persists()
    {
        var (_, surfaceId, service, store) = Setup();
        var project = Load(store, SampleProjectBuilder.Build().Id);
        // Fixture has one region; add a second region to the surface for a real reorder.
        var original = project.Objects[0].Surfaces[0];
        var second = new NativeRegion
        {
            Id = new EntityId(EntityKind.Region, "reg2"),
            FrameRef = original.Regions[0].FrameRef,
            Polygon = [new(1, 1), new(50, 1), new(50, 20), new(1, 20)],
            ReadingOrderIndex = 1,
        };
        var withTwo = project with
        {
            Objects =
            [
                project.Objects[0] with
                {
                    Surfaces = [original with { Regions = [.. original.Regions, second] }],
                },
            ],
        };
        withTwo = withTwo with { Version = store.SaveProject(withTwo) };

        var (updated, surface) = service.SetReadingOrder(withTwo, surfaceId,
            [new EntityId(EntityKind.Region, "reg2"), new EntityId(EntityKind.Region, "reg1")]);

        Assert.Equal(0, surface.Regions.Single(r => r.Id == new EntityId(EntityKind.Region, "reg2")).ReadingOrderIndex);
        Assert.Equal(1, surface.Regions.Single(r => r.Id == new EntityId(EntityKind.Region, "reg1")).ReadingOrderIndex);
        var reloaded = Load(store, updated.Id).Objects[0].Surfaces[0];
        Assert.Equal(0, reloaded.Regions.Single(r => r.Id == new EntityId(EntityKind.Region, "reg2")).ReadingOrderIndex);
    }

    [Fact]
    public void SetReadingOrder_rejects_incomplete_or_foreign_sets()
    {
        var (_, surfaceId, service, store) = Setup();
        var project = Load(store, SampleProjectBuilder.Build().Id);

        var missing = Assert.Throws<LeviathanException>(() =>
            service.SetReadingOrder(project, surfaceId, []));
        Assert.Equal(ErrorCode.StageContractViolation, missing.Error.Code);

        var foreign = Assert.Throws<LeviathanException>(() =>
            service.SetReadingOrder(project, surfaceId,
                [new EntityId(EntityKind.Region, "reg1"), new EntityId(EntityKind.Region, "ghost")]));
        Assert.Contains("exactly once", foreign.Error.Message);
    }

    [Fact]
    public void SetLineOrder_reorders_lines_within_a_region_and_preserves_other_regions()
    {
        var (lineId, surfaceId, service, store) = Setup();
        var project = Load(store, SampleProjectBuilder.Build().Id);
        var surface = project.Objects[0].Surfaces[0];

        // Add a second region with one line, and a second line in the first region.
        var otherRegion = new NativeRegion
        {
            Id = new EntityId(EntityKind.Region, "reg-other"),
            FrameRef = surface.Regions[0].FrameRef,
            Polygon = [new(1, 1), new(30, 1), new(30, 20), new(1, 20)],
            ReadingOrderIndex = 1,
        };
        var otherLine = new NativeLine
        {
            Id = new EntityId(EntityKind.Line, "ln-other"),
            RegionId = otherRegion.Id,
            FrameRef = surface.Regions[0].FrameRef,
        };
        var secondLine = new NativeLine
        {
            Id = new EntityId(EntityKind.Line, "ln-second"),
            RegionId = surface.Regions[0].Id,
            FrameRef = surface.Regions[0].FrameRef,
        };
        var expanded = project with
        {
            Objects = [project.Objects[0] with
            {
                Surfaces = [surface with
                {
                    Regions = [.. surface.Regions, otherRegion],
                    Lines = [.. surface.Lines, secondLine, otherLine],
                }],
            }],
        };
        expanded = expanded with { Version = store.SaveProject(expanded) };

        var (updated, updatedSurface) = service.SetLineOrder(expanded, surface.Regions[0].Id,
            [new EntityId(EntityKind.Line, "ln-second"), lineId]);

        var regionLines = updatedSurface.Lines
            .Where(l => l.RegionId == surface.Regions[0].Id)
            .Select(l => l.Id.Suffix)
            .ToList();
        Assert.Equal(["ln-second", "ln1"], regionLines);
        // The other region's line is untouched and still present.
        Assert.Contains(updatedSurface.Lines, l => l.Id.Suffix == "ln-other");

        var reloaded = Load(store, updated.Id).Objects[0].Surfaces[0];
        Assert.Equal("ln-second", reloaded.Lines.First(l => l.RegionId == surface.Regions[0].Id).Id.Suffix);
    }

    [Fact]
    public void AddLine_creates_a_manual_region_when_none_exists()
    {
        var store = new InMemoryStore();
        var captureId = new EntityId(EntityKind.Capture, "cap1");
        var surface = new NativeSurface
        {
            Id = new EntityId(EntityKind.Surface, "surf-empty"),
            Kind = "page",
            Captures = [new NativeCapture
            {
                Id = captureId,
                Frame = new CoordinateFrame { ImageRef = captureId, ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "pending" } },
                ImageLocation = "page.png",
            }],
            Regions = [],
            Lines = [],
        };
        var project = new NativeProject
        {
            Id = new EntityId(EntityKind.Collection, "col-empty"),
            Name = "manual",
            Objects = [new NativeObject { Id = new EntityId(EntityKind.PhysicalObject, "obj"), Surfaces = [surface] }],
        };
        store.SaveProject(project);

        var (updated, updatedSurface, line) = new GeometryService(store).AddLine(
            project, surface.Id,
            [new(10, 10), new(100, 10), new(100, 40), new(10, 40)],
            [new(10, 38), new(100, 38)]);

        Assert.Single(updatedSurface.Regions);
        Assert.Equal(LayoutSource.Manual, updatedSurface.Regions[0].LayoutSource);
        Assert.Equal(updatedSurface.Regions[0].Id, line.RegionId);
        Assert.Single(store.LoadProject(updated.Id)!.Objects[0].Surfaces[0].Lines);
    }

    [Fact]
    public void DeleteLine_removes_untranscribed_but_refuses_transcribed_evidence()
    {
        var (lineId, _, service, store) = Setup();
        var project = Load(store, SampleProjectBuilder.Build().Id);
        // The fixture line has an L1 revision: deletion is refused.
        var ex = Assert.Throws<LeviathanException>(() => service.DeleteLine(project, lineId));
        Assert.Equal(ErrorCode.RevisionConflict, ex.Error.Code);

        // An untranscribed line can be removed.
        var (withExtra, surfaceWithExtra, _) = service.AddLine(project, project.Objects[0].Surfaces[0].Id,
            [new(1, 1), new(30, 1), new(30, 20), new(1, 20)], [new(1, 18), new(30, 18)]);
        var added = surfaceWithExtra.Lines[^1];
        var (afterDelete, surfaceAfter) = service.DeleteLine(withExtra, added.Id);
        Assert.DoesNotContain(surfaceAfter.Lines, l => l.Id == added.Id);
        Assert.Single(store.LoadProject(afterDelete.Id)!.Objects[0].Surfaces[0].Lines);
        Assert.Equal(
            [GeometryEditKind.LineAdded, GeometryEditKind.LineDeleted],
            surfaceAfter.GeometryEdits.Select(e => e.Kind));
    }

    [Fact]
    public void SetLineOrder_rejects_incomplete_sets()
    {
        var (_, _, service, store) = Setup();
        var project = Load(store, SampleProjectBuilder.Build().Id);
        var regionId = project.Objects[0].Surfaces[0].Regions[0].Id;

        var ex = Assert.Throws<LeviathanException>(() => service.SetLineOrder(project, regionId, []));
        Assert.Equal(ErrorCode.StageContractViolation, ex.Error.Code);
        Assert.Contains("exactly once", ex.Error.Message);
    }

    [Fact]
    public void Split_and_merge_untranscribed_lines_with_audit()
    {
        var (lineId, _, service, store) = Setup();
        var project = Load(store, SampleProjectBuilder.Build().Id);
        var surfaceId = project.Objects[0].Surfaces[0].Id;

        var (added, surfaceWithAdded, line) = service.AddLine(project, surfaceId,
            [new(10, 100), new(200, 100), new(200, 160), new(10, 160)],
            [new(10, 158), new(200, 158)]);
        Assert.NotNull(line);

        var (afterSplit, splitSurface, top, bottom) = service.SplitLine(added, line.Id, 130);
        var lines = splitSurface.Lines.Where(l => l.Id == top.Id || l.Id == bottom.Id).ToList();
        Assert.Equal(2, lines.Count);
        Assert.Contains(splitSurface.GeometryEdits, e => e.Kind == GeometryEditKind.LineSplit);

        var (afterMerge, mergedSurface, merged) = service.MergeLines(afterSplit, top.Id, bottom.Id);
        Assert.Single(mergedSurface.Lines, l => l.Id == merged.Id);
        Assert.DoesNotContain(mergedSurface.Lines, l => l.Id == bottom.Id);
        Assert.Contains(mergedSurface.GeometryEdits, e => e.Kind == GeometryEditKind.LineMerged);
        Assert.Equal(2, store.LoadProject(afterMerge.Id)!.Objects[0].Surfaces[0].Lines.Count); // fixture line + merged

        // Transcribed fixture line cannot be split or merged.
        var ex = Assert.Throws<LeviathanException>(() => service.SplitLine(afterMerge, lineId, 30));
        Assert.Equal(ErrorCode.RevisionConflict, ex.Error.Code);
        var invalid = Assert.Throws<LeviathanException>(() => service.SplitLine(afterMerge, merged.Id, 1));
        Assert.Equal(ErrorCode.StageContractViolation, invalid.Error.Code);
    }

}

public sealed class ImportScopingTests
{
    [Fact]
    public void Importing_the_same_document_twice_produces_disjoint_ids()
    {
        var store = new InMemoryStore();
        var projects = new ProjectService(store);
        var project = projects.Create("scoped");
        var interchange = new InterchangeService(projects);
        var fixture = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..",
            "LeviathanText.Formats.Tests", "Fixtures", "sample.page.xml"));

        var first = interchange.ImportPage(project, fixture);
        project = store.LoadProject(project.Id)!;
        var second = interchange.ImportPage(project, fixture);
        project = store.LoadProject(project.Id)!;

        var allLines = project.Objects.SelectMany(o => o.Surfaces).SelectMany(s => s.Lines).ToList();
        Assert.Equal(4, allLines.Count);
        Assert.Equal(allLines.Count, allLines.Select(l => l.Id).Distinct().Count());
        Assert.Equal(allLines.Count, allLines.Select(l => l.DiplomaticRevisionId).Distinct().Count());

        // Revision scopes point at the scoped line ids, not the document-local ones.
        var linesById = allLines.ToDictionary(l => l.Id);
        foreach (var surface in project.Objects.SelectMany(o => o.Surfaces))
            foreach (var revision in surface.Revisions)
                if (revision.Layer == TextLayer.L1Diplomatic)
                    Assert.Contains(revision.ScopeId, linesById.Keys);
    }
}

public sealed class ImportImageTests : IDisposable
{
    private readonly string _image = Path.Combine(Path.GetTempPath(), $"lt-import-image-{Guid.NewGuid():N}.png");

    public ImportImageTests() => File.WriteAllBytes(_image, [0x89, 0x50, 0x4E, 0x47]);

    [Fact]
    public void Valid_image_records_digest_and_dimensions_from_the_bounded_snapshot()
    {
        using var bitmap = new SkiaSharp.SKBitmap(7, 3);
        bitmap.Erase(SkiaSharp.SKColors.Red);
        using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        var bytes = png.ToArray();
        File.WriteAllBytes(_image, bytes);
        var store = new InMemoryStore();
        var projects = new ProjectService(store);
        var project = projects.Create("generated image");

        var imported = new InterchangeService(projects).ImportImage(project, _image);
        var capture = Assert.Single(Assert.Single(imported.Surfaces).Captures);
        Assert.Equal(7, capture.WidthPx);
        Assert.Equal(3, capture.HeightPx);
        Assert.Equal(new Checksum
        {
            Algorithm = "sha256",
            Digest = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)),
        }, capture.Frame.ImageChecksum);
        Assert.Equal(bytes, File.ReadAllBytes(_image));
    }

    [Fact]
    public void Image_import_creates_a_capture_only_surface()
    {
        var store = new InMemoryStore();
        var projects = new ProjectService(store);
        var project = projects.Create("image-only");

        var imported = new InterchangeService(projects).ImportImage(project, _image, "inscription-face");

        var surface = imported.Surfaces[0];
        Assert.Single(surface.Captures);
        Assert.Empty(surface.Regions);
        Assert.Empty(surface.Lines);
        Assert.Equal("inscription-face", surface.Kind);
        Assert.Equal(Path.GetFullPath(_image), surface.Captures[0].ImageLocation);
        Assert.True(store.LoadProject(project.Id)!.Objects.Count == 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Malformed_or_oversized_image_keeps_legacy_unknown_identity(bool oversized)
    {
        if (oversized)
        {
            using var file = File.Open(_image, FileMode.Open, FileAccess.Write);
            file.SetLength(ImageResolver.MaxBytes + 1);
        }
        var store = new InMemoryStore();
        var projects = new ProjectService(store);
        var project = projects.Create("legacy image");
        var imported = new InterchangeService(projects).ImportImage(project, _image);
        var capture = Assert.Single(Assert.Single(imported.Surfaces).Captures);
        Assert.Equal(new Checksum { Algorithm = "unavailable", Digest = "pending" }, capture.Frame.ImageChecksum);
        Assert.Null(capture.WidthPx);
        Assert.Null(capture.HeightPx);
        Assert.Single(store.LoadProject(project.Id)!.Objects);
    }

    [Fact]
    public void Missing_image_is_rejected()
    {
        var store = new InMemoryStore();
        var projects = new ProjectService(store);
        var project = projects.Create("image-only");

        var ex = Assert.Throws<LeviathanException>(() =>
            new InterchangeService(projects).ImportImage(project, _image + ".missing"));
        Assert.Equal(ErrorCode.InputMissing, ex.Error.Code);
    }

    public void Dispose()
    {
        if (File.Exists(_image)) File.Delete(_image);
    }

}
