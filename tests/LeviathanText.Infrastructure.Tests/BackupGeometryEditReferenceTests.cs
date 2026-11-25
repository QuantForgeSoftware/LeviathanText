using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Infrastructure.Tests;

/// <summary>Generated restore-admission controls; no images, models, providers or fitting.</summary>
public sealed class BackupGeometryEditReferenceTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("lt-backup-geometry-edit-").FullName;

    [Theory]
    [InlineData("foreign-line", false)]
    [InlineData("foreign-region", false)]
    [InlineData("foreign-line-same-surface-id", false)]
    [InlineData("foreign-region-same-surface-id", false)]
    [InlineData("local-line", true)]
    [InlineData("local-region", true)]
    [InlineData("local-precedence", true)]
    [InlineData("unresolved", true)]
    [InlineData("ambiguous-foreign", true)]
    [InlineData("deleted-legacy", true)]
    [InlineData("no-target", true)]
    public void Geometry_history_may_not_name_a_uniquely_claimed_foreign_target(string scenario, bool accepted)
    {
        var file = Path.Combine(root, scenario + ".db");
        using (var store = new LocalStore(file)) store.SaveProject(Generated(scenario));
        byte[] before = File.ReadAllBytes(file);

        if (accepted)
        {
            LocalStore.VerifyBackupDatabase(file);
            Assert.Equal(before, File.ReadAllBytes(file));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(file));
            Assert.Equal(before, File.ReadAllBytes(file));
        }
    }

    static NativeProject Generated(string scenario)
    {
        var lineId = new EntityId(EntityKind.Line, "edited-line");
        var regionId = new EntityId(EntityKind.Region, "edited-region");
        var local = new NativeSurface
        {
            Id = new(EntityKind.Surface, "local"), Kind = "page", Captures = [], Regions = [], Lines = [],
            GeometryEdits =
            [
                new GeometryEdit
                {
                    Id = "generated-edit", Kind = GeometryEditKind.LineGeometry, At = DateTimeOffset.UnixEpoch,
                    Author = "generated", LineId = Target(scenario, lineId), RegionId = RegionTarget(scenario, regionId),
                },
            ],
        };
        var foreign = new NativeSurface
        {
            Id = scenario.EndsWith("-same-surface-id", StringComparison.Ordinal)
                ? local.Id : new(EntityKind.Surface, "foreign"),
            Kind = "page", Captures = [],
            Regions = [new NativeRegion { Id = regionId, FrameRef = default }],
            Lines = [new NativeLine { Id = lineId, RegionId = default, FrameRef = default }],
        };
        if (scenario == "local-line" || scenario == "local-region" || scenario == "local-precedence")
        {
            local = local with
            {
                Regions = scenario == "local-line" ? [] : [new NativeRegion { Id = regionId, FrameRef = default }],
                Lines = scenario == "local-region" ? [] : [new NativeLine { Id = lineId, RegionId = default, FrameRef = default }],
            };
        }
        if (scenario == "ambiguous-foreign")
            foreign = foreign with { Lines = [foreign.Lines[0], foreign.Lines[0] with { Direction = TextDirection.Rtl }] };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated",
            Objects =
            [
                new NativeObject { Id = new(EntityKind.PhysicalObject, "local"), Surfaces = [local] },
                new NativeObject { Id = new(EntityKind.PhysicalObject, "foreign"), Surfaces = [foreign] },
            ],
        };
    }

    static EntityId? Target(string scenario, EntityId id) => scenario switch
    {
        "no-target" or "foreign-region" or "foreign-region-same-surface-id" or "local-region" => null,
        "deleted-legacy" => new EntityId(EntityKind.Line, "deleted-before-current-inventory"),
        "unresolved" => new EntityId(EntityKind.Line, "outside-inventory"),
        _ => id,
    };

    static EntityId? RegionTarget(string scenario, EntityId id) =>
        scenario is "foreign-region" or "foreign-region-same-surface-id" or "local-region" ? id : null;

    public void Dispose() => Directory.Delete(root, recursive: true);
}
