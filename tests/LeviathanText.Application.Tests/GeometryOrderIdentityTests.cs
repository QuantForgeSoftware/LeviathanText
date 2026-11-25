using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Application.Tests;

public sealed class GeometryOrderIdentityTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lt-geometry-order-id-").FullName;
    private string Database => Path.Combine(_root, "store.db");
    private static EntityId Id(EntityKind kind, string value) => new(kind, value);
    private static readonly EntityId SelectedSurface = Id(EntityKind.Surface, "selected");
    private static readonly EntityId SelectedCapture = Id(EntityKind.Capture, "selected");
    private static readonly EntityId RegionA = Id(EntityKind.Region, "a");
    private static readonly EntityId RegionB = Id(EntityKind.Region, "b");
    private static readonly EntityId LineA = Id(EntityKind.Line, "a");
    private static readonly EntityId LineB = Id(EntityKind.Line, "b");

    private static NativeProject Seed(LocalStore store, string duplicate)
    {
        var capture = new NativeCapture
        {
            Id = SelectedCapture, ImageLocation = "/generated/not-opened.png", WidthPx = 100, HeightPx = 100,
            Frame = new CoordinateFrame { ImageRef = SelectedCapture, ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "generated" } },
        };
        var selected = new NativeSurface
        {
            Id = SelectedSurface, Kind = "page", Captures = [capture],
            Regions = [new NativeRegion { Id = RegionA, FrameRef = capture.Id, ReadingOrderIndex = 0 },
                       new NativeRegion { Id = RegionB, FrameRef = capture.Id, ReadingOrderIndex = 1 }],
            Lines = [new NativeLine { Id = LineA, RegionId = RegionA, FrameRef = capture.Id },
                     new NativeLine { Id = duplicate == "sibling-line" ? LineA : Id(EntityKind.Line, "unrelated"),
                         RegionId = RegionB, FrameRef = capture.Id, Script = "preserve" },
                     new NativeLine { Id = LineB, RegionId = RegionA, FrameRef = capture.Id }],
        };
        var otherId = Id(EntityKind.Region, "other");
        var unrelated = Id(EntityKind.Line, "unrelated");
        var other = new NativeSurface
        {
            Id = Id(EntityKind.Surface, "other"), Kind = "page", Captures = [],
            Regions = [new NativeRegion { Id = duplicate == "global-region" ? RegionA : otherId, FrameRef = default }],
            Lines = [new NativeLine { Id = duplicate == "global-line" ? LineA : unrelated,
                RegionId = otherId, FrameRef = default, Script = "other-page" }],
        };
        var seeded = new NativeProject
        {
            Id = Id(EntityKind.Collection, "generated"), Name = "Generated order identities",
            Objects = [new NativeObject { Id = Id(EntityKind.PhysicalObject, "selected"), Surfaces = [selected] },
                       new NativeObject { Id = Id(EntityKind.PhysicalObject, "other"), Surfaces = [other] }],
        };
        store.SaveProject(seeded);
        return store.LoadProject(seeded.Id)!;
    }

    private static (NativeProject Project, NativeSurface Surface) Apply(GeometryService service, NativeProject project,
        string operation, bool stale = false) => operation switch
    {
        "region" => service.SetReadingOrder(project, SelectedSurface, [RegionB, RegionA],
            expectedRegionIds: stale ? [RegionB, RegionA] : [RegionA, RegionB]),
        "capture-region" => service.SetCaptureReadingOrder(project, SelectedSurface, SelectedCapture, [RegionB, RegionA],
            stale ? [RegionB, RegionA] : [RegionA, RegionB]),
        "line" => service.SetLineOrder(project, RegionA, [LineB, LineA],
            expectedLineIds: stale ? [LineB, LineA] : [LineA, LineB]),
        _ => service.SetCaptureLineOrder(project, SelectedSurface, SelectedCapture, RegionA, [LineB, LineA],
            stale ? [LineB, LineA] : [LineA, LineB]),
    };

    [Theory]
    [InlineData("region", "global-region")]
    [InlineData("capture-region", "global-region")]
    [InlineData("line", "global-line")]
    [InlineData("capture-line", "global-line")]
    [InlineData("line", "sibling-line")]
    [InlineData("capture-line", "sibling-line")]
    public void Ambiguous_touched_identity_refuses_before_publication(string operation, string duplicate)
    {
        using var store = new LocalStore(Database);
        var seeded = Seed(store, duplicate);
        var bytes = File.ReadAllBytes(Database);
        var native = NativeJson.Save(seeded);
        var thrown = Record.Exception(() => Apply(new GeometryService(store), seeded, operation));
        var after = store.LoadProject(seeded.Id)!;
        Assert.True(bytes.SequenceEqual(File.ReadAllBytes(Database)),
            $"Database changed at version {seeded.Version} → {after.Version}; exception {thrown?.GetType().Name ?? "none"}.");
        Assert.Equal(native, NativeJson.Save(after));
        var error = Assert.IsType<LeviathanException>(thrown).Error;
        Assert.Equal(ErrorCode.FrameUnregistered, error.Code);
        Assert.Equal((duplicate == "global-region" ? RegionA : LineA).ToString(), error.Scope);
    }

    [Theory]
    [InlineData("region", "global-region")]
    [InlineData("capture-line", "global-line")]
    public void Stale_expected_order_retains_precedence(string operation, string duplicate)
    {
        using var store = new LocalStore(Database);
        var seeded = Seed(store, duplicate);
        var bytes = File.ReadAllBytes(Database);
        var error = Assert.Throws<LeviathanException>(() => Apply(new GeometryService(store), seeded, operation, stale: true));
        Assert.Equal(ErrorCode.RevisionConflict, error.Error.Code);
        Assert.Equal(bytes, File.ReadAllBytes(Database));
    }

    [Theory]
    [InlineData("region")]
    [InlineData("capture-region")]
    [InlineData("line")]
    [InlineData("capture-line")]
    public void Unrelated_duplicate_lines_survive_a_valid_order_write(string operation)
    {
        using var store = new LocalStore(Database);
        var seeded = Seed(store, "unrelated");
        var (saved, surface) = Apply(new GeometryService(store), seeded, operation);
        Assert.Equal(seeded.Version + 1, saved.Version);
        Assert.Equal(NativeJson.Save(seeded with { Objects = [seeded.Objects[1]] }),
            NativeJson.Save(seeded with { Objects = [saved.Objects[1]] }));
        Assert.Single(surface.GeometryEdits);
        if (operation.Contains("region"))
            Assert.Equal(new[] { RegionB, RegionA }, surface.Regions.OrderBy(r => r.ReadingOrderIndex).Select(r => r.Id));
        else
            Assert.Equal(new[] { LineB, Id(EntityKind.Line, "unrelated"), LineA }, surface.Lines.Select(l => l.Id));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
