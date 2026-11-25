using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Application.Tests;

public sealed class GeometryRestoreSnapshotTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lt-restore-snapshot-").FullName;
    private string Database => Path.Combine(_root, "native.db");
    private static readonly EntityId SurfaceId = new(EntityKind.Surface, "selected");
    private static readonly EntityId LineId = new(EntityKind.Line, "selected");
    private const string EditId = "restore-source";

    private static NativeProject Seed(LocalStore store, string snapshot, bool hasLine)
    {
        var line = new NativeLine
        {
            Id = LineId,
            RegionId = new(EntityKind.Region, "generated"),
            FrameRef = new(EntityKind.Capture, "generated"),
            Polygon = [new(0, 5), new(20, 5), new(20, 10), new(0, 10)],
            Baseline = [new(0, 10), new(20, 10)],
        };
        var surface = new NativeSurface
        {
            Id = SurfaceId,
            Kind = "page",
            Captures = [],
            Regions = [],
            Lines = hasLine ? [line] : [],
            GeometryEdits = [new GeometryEdit
            {
                Id = EditId,
                Kind = GeometryEditKind.LineGeometry,
                At = DateTimeOffset.UnixEpoch,
                Author = "fixture",
                LineId = LineId,
                Before = snapshot,
            }],
        };
        var project = new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"),
            Name = "Generated geometry restore snapshots",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = [surface],
            }],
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

    [Theory]
    [InlineData("{", true)]
    [InlineData("{", false)]
    [InlineData("null", true)]
    [InlineData("[]", true)]
    [InlineData("{}", true)]
    [InlineData("{\"polygon\":[]}", true)]
    [InlineData("{\"baseline\":[]}", true)]
    [InlineData("{\"polygon\":null,\"baseline\":[]}", true)]
    [InlineData("{\"polygon\":[],\"baseline\":null}", true)]
    [InlineData("{\"polygon\":[],\"baseline\":{}}", true)]
    [InlineData("{\"polygon\":[null],\"baseline\":[]}", true)]
    [InlineData("{\"polygon\":[{\"x\":\"1\",\"y\":2}],\"baseline\":[]}", true)]
    [InlineData("{\"polygon\":[{\"x\":1e999,\"y\":2}],\"baseline\":[]}", true)]
    [InlineData("{\"polygon\":[],\"baseline\":[{\"x\":1,\"y\":-1e999}]}", true)]
    public void Invalid_snapshot_refuses_before_publishing(string snapshot, bool hasLine)
    {
        using var store = new LocalStore(Database);
        var project = Seed(store, snapshot, hasLine);
        var before = ReadNative(project.Id);
        var beforeDatabase = File.ReadAllBytes(Database);
        var error = Record.Exception(() => new GeometryService(store).RestoreLineGeometry(project, SurfaceId, EditId));
        var after = ReadNative(project.Id);
        Assert.True(before == after,
            $"Native version {before.Version} -> {after.Version}\nBefore: {before.Json}\nAfter: {after.Json}");
        Assert.Equal(beforeDatabase, File.ReadAllBytes(Database));
        var refused = Assert.IsType<LeviathanException>(error);
        Assert.Equal(ErrorCode.StageContractViolation, refused.Error.Code);
        Assert.Equal(EditId, refused.Error.Scope);
    }

    [Theory]
    [InlineData("{\"polygon\":[],\"baseline\":[]}", false)]
    [InlineData("{\"PoLyGoN\":[{\"Y\":-4}],\"BaSeLiNe\":[{\"X\":1000000}]}", true)]
    public void Historical_snapshot_shapes_restore_and_append_audit(string snapshot, bool sparse)
    {
        using var store = new LocalStore(Database);
        var project = Seed(store, snapshot, hasLine: true);
        var before = ReadNative(project.Id);
        var outcome = new GeometryService(store).RestoreLineGeometry(project, SurfaceId, EditId);
        var saved = Assert.Single(Assert.Single(store.LoadProject(project.Id)!.Objects).Surfaces);
        var line = Assert.Single(saved.Lines);
        Assert.Equal(before.Version + 1, ReadNative(project.Id).Version);
        Assert.Equal(2, saved.GeometryEdits.Count);
        Assert.Equal(snapshot, saved.GeometryEdits[0].Before);
        Assert.Equal(outcome.Edit.Id, saved.GeometryEdits[1].Id);
        Assert.Equal("restored " + EditId, saved.GeometryEdits[1].Note);
        if (sparse)
        {
            Assert.Equal(new PointD(0, -4), Assert.Single(line.Polygon));
            Assert.Equal(new PointD(1000000, 0), Assert.Single(line.Baseline));
        }
        else
        {
            Assert.Empty(line.Polygon);
            Assert.Empty(line.Baseline);
        }
    }

    [Fact]
    public void Valid_snapshot_with_missing_line_retains_input_missing()
    {
        using var store = new LocalStore(Database);
        var project = Seed(store, """{"polygon":[],"baseline":[]}""", hasLine: false);
        var before = ReadNative(project.Id);
        var beforeDatabase = File.ReadAllBytes(Database);
        var error = Assert.Throws<LeviathanException>(() =>
            new GeometryService(store).RestoreLineGeometry(project, SurfaceId, EditId));
        Assert.Equal(ErrorCode.InputMissing, error.Error.Code);
        Assert.Equal(LineId.ToString(), error.Error.Scope);
        Assert.Equal(before, ReadNative(project.Id));
        Assert.Equal(beforeDatabase, File.ReadAllBytes(Database));
    }

    public void Dispose()
    {
        using var pool = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Database }.ToString());
        SqliteConnection.ClearPool(pool);
        Directory.Delete(_root, recursive: true);
    }
}
