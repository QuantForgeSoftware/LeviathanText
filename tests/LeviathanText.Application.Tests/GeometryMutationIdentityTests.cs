using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Application.Tests;

public sealed class GeometryMutationIdentityTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lt-geometry-mutation-").FullName;
    private string Database => Path.Combine(_root, "native.db");

    private static readonly EntityId FirstId = new(EntityKind.Line, "first");
    private static readonly EntityId SecondId = new(EntityKind.Line, "second");
    private static readonly EntityId SelectedId = new(EntityKind.Surface, "selected");
    private const string EditId = "shared-edit";

    private static NativeLine Line(EntityId id, int top) => new()
    {
        Id = id,
        RegionId = new(EntityKind.Region, "generated"),
        FrameRef = new(EntityKind.Capture, "generated"),
        Polygon = [new(0, top), new(20, top), new(20, top + 5), new(0, top + 5)],
        Baseline = [new(0, top + 5), new(20, top + 5)],
    };

    private static NativeProject Seed(LocalStore store, string mode)
    {
        var first = Line(FirstId, 5);
        var second = Line(SecondId, 20);
        var duplicate = Line(SecondId, 40);
        var edit = new GeometryEdit
        {
            Id = EditId,
            Kind = GeometryEditKind.LineGeometry,
            At = DateTimeOffset.UnixEpoch,
            Author = "fixture",
            LineId = SecondId,
            Before = """{"polygon":[{"x":0,"y":10},{"x":20,"y":10},{"x":20,"y":15},{"x":0,"y":15}],"baseline":[{"x":0,"y":15},{"x":20,"y":15}]}""",
        };
        var selected = new NativeSurface
        {
            Id = SelectedId,
            Kind = "page",
            Captures = [],
            Regions = [],
            Lines = mode switch
            {
                "local-line" => [first, second, duplicate],
                "missing-local" => [first],
                _ => [first, second],
            },
            GeometryEdits = mode == "local-edit" ? [edit, edit with { Author = "second fixture" }] : [edit],
        };
        var sibling = new NativeSurface
        {
            Id = new(EntityKind.Surface, "sibling"),
            Kind = "page",
            Captures = [],
            Regions = [],
            Lines = mode switch
            {
                "global-line" => [duplicate],
                "missing-local" => [second, duplicate],
                _ => [],
            },
            GeometryEdits = mode == "global-edit" ? [edit with { Author = "sibling fixture" }] : [],
        };
        var project = new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"),
            Name = "Generated geometry mutation identities",
            Objects =
            [
                new NativeObject { Id = new(EntityKind.PhysicalObject, "selected"), Surfaces = [selected] },
                new NativeObject { Id = new(EntityKind.PhysicalObject, "sibling"), Surfaces = [sibling] },
            ],
        };
        store.SaveProject(project);
        return store.LoadProject(project.Id)!;
    }

    private (string Json, long Version) ReadNative(EntityId projectId)
    {
        var settings = new SqliteConnectionStringBuilder
        {
            DataSource = Database, Mode = SqliteOpenMode.ReadOnly, Pooling = false,
        };
        using var connection = new SqliteConnection(settings.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT json, version FROM projects WHERE id = $id";
        command.Parameters.AddWithValue("$id", projectId.ToString());
        using var rows = command.ExecuteReader();
        Assert.True(rows.Read());
        return (rows.GetString(0), rows.GetInt64(1));
    }

    private static void Mutate(GeometryService service, NativeProject project, string operation)
    {
        if (operation == "merge")
            service.MergeLines(project, FirstId, SecondId);
        else
            service.RestoreLineGeometry(project, SelectedId, EditId);
    }

    [Theory]
    [InlineData("merge", "local-line")]
    [InlineData("merge", "global-line")]
    [InlineData("restore", "local-line")]
    [InlineData("restore", "global-line")]
    [InlineData("restore", "local-edit")]
    public void Ambiguous_identity_refuses_without_changing_native_bytes(string operation, string mode)
    {
        using var store = new LocalStore(Database);
        var project = Seed(store, mode);
        var before = ReadNative(project.Id);
        var beforeDatabase = File.ReadAllBytes(Database);
        var error = Record.Exception(() => Mutate(new GeometryService(store), project, operation));
        var after = ReadNative(project.Id);
        Assert.True(before == after,
            $"Native version {before.Version} -> {after.Version}\nBefore: {before.Json}\nAfter: {after.Json}");
        Assert.Equal(beforeDatabase, File.ReadAllBytes(Database));
        var refused = Assert.IsType<LeviathanException>(error);
        Assert.Equal(mode == "local-edit" ? ErrorCode.StageContractViolation : ErrorCode.FrameUnregistered, refused.Error.Code);
        Assert.Equal(mode == "local-edit" ? EditId : SecondId.ToString(), refused.Error.Scope);
    }

    [Theory]
    [InlineData("merge")]
    [InlineData("restore")]
    public void Missing_local_line_retains_input_missing_even_with_other_surface_duplicates(string operation)
    {
        using var store = new LocalStore(Database);
        var project = Seed(store, "missing-local");
        var before = ReadNative(project.Id);
        var error = Assert.Throws<LeviathanException>(() => Mutate(new GeometryService(store), project, operation));
        Assert.Equal(ErrorCode.InputMissing, error.Error.Code);
        Assert.Equal(SecondId.ToString(), error.Error.Scope);
        Assert.Equal(before, ReadNative(project.Id));
    }

    [Theory]
    [InlineData("merge", "unique")]
    [InlineData("restore", "global-edit")]
    public void Unique_target_publishes_one_version_and_scopes_edit_lookup_to_its_surface(string operation, string mode)
    {
        using var store = new LocalStore(Database);
        var project = Seed(store, mode);
        var before = ReadNative(project.Id);
        Mutate(new GeometryService(store), project, operation);
        var result = store.LoadProject(project.Id)!;
        var selected = result.Objects[0].Surfaces[0];
        var sibling = result.Objects[1].Surfaces[0];

        Assert.Equal(before.Version + 1, ReadNative(project.Id).Version);
        Assert.Equal(2, selected.GeometryEdits.Count);
        Assert.Equal(EditId, selected.GeometryEdits[0].Id);
        if (operation == "merge")
        {
            var merged = Assert.Single(selected.Lines);
            Assert.Equal(FirstId, merged.Id);
            Assert.Equal(25, merged.Polygon.Max(point => point.Y));
            Assert.Equal(GeometryEditKind.LineMerged, selected.GeometryEdits[1].Kind);
        }
        else
        {
            Assert.Equal(10, Assert.Single(selected.Lines, line => line.Id == SecondId).Polygon.Min(point => point.Y));
            Assert.Equal("restored " + EditId, selected.GeometryEdits[1].Note);
            Assert.Equal("sibling fixture", Assert.Single(sibling.GeometryEdits).Author);
        }
    }

    public void Dispose()
    {
        using var pool = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Database }.ToString());
        SqliteConnection.ClearPool(pool);
        Directory.Delete(_root, recursive: true);
    }
}
