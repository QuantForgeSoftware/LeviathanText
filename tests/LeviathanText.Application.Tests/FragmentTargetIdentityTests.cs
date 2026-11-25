using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Application.Tests;

public sealed class FragmentTargetIdentityTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("lt-fragment-target-").FullName;
    private string Database => Path.Combine(root, "generated.db");

    private static NativeProject Seed(LocalStore store, string mode)
    {
        NativeSurface Surface(string suffix, string kind) => new()
        {
            Id = new EntityId(EntityKind.Surface, suffix), Kind = kind, Captures = [], Regions = [], Lines = [],
        };
        var page = Surface("selected", "selected generated page");
        var sibling = Surface("sibling", "other evidence α\u0313😀");
        var target = new NativeObject { Id = new(EntityKind.PhysicalObject, "selected"), Surfaces = [page] };
        var other = new NativeObject { Id = new(EntityKind.PhysicalObject, "other"), Surfaces = [sibling] };
        if (mode == "duplicate-object") other = other with { Id = target.Id };
        if (mode == "duplicate-surface-local") target = target with { Surfaces = [page, sibling with { Id = page.Id }] };
        if (mode == "duplicate-surface-global") other = other with { Surfaces = [sibling with { Id = page.Id }] };
        var objects = new List<NativeObject> { target, other };
        if (mode == "unrelated-duplicates") objects.Add(other with { Surfaces = [Surface("second-other", "second unrelated evidence")] });
        var project = new NativeProject { Id = new(EntityKind.Collection, "generated-fragment"), Name = "Generated fragment integrity", Objects = objects };
        store.SaveProject(project);
        return store.LoadProject(project.Id)!;
    }

    private (string Json, long Version) ReadRaw(EntityId projectId)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Database, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open(); using var query = connection.CreateCommand();
        query.CommandText = "SELECT json, version FROM projects WHERE id=$id"; query.Parameters.AddWithValue("$id", projectId.ToString());
        using var rows = query.ExecuteReader(); Assert.True(rows.Read());
        return (rows.GetString(0), rows.GetInt64(1));
    }

    [Theory]
    [InlineData("duplicate-object")]
    [InlineData("duplicate-surface-local")]
    [InlineData("duplicate-surface-global")]
    [InlineData("default-reference")]
    public void Ambiguous_or_default_fragment_target_refuses_before_native_publication(string mode)
    {
        using var store = new LocalStore(Database); var project = Seed(store, mode);
        var target = project.Objects[0]; var selected = mode == "default-reference" ? default : target.Surfaces[0].Id;
        var before = ReadRaw(project.Id); var beforeDb = File.ReadAllBytes(Database);
        var error = Record.Exception(() => new ProjectService(store).AddFragment(project, target.Id, surfaceIds: [selected]));
        var after = ReadRaw(project.Id); var afterDb = File.ReadAllBytes(Database);
        var reloadError = Record.Exception(() => store.LoadProject(project.Id));
        var proof = Environment.GetEnvironmentVariable("FRAGMENT_TARGET_IDENTITY_PROOF_OUT");
        if (!string.IsNullOrEmpty(proof))
        {
            var directory = Directory.CreateDirectory(Path.Combine(proof, mode)).FullName;
            void Write(string name, byte[] bytes) { using var file = new FileStream(Path.Combine(directory, name), FileMode.CreateNew); file.Write(bytes); }
            Write("before.db", beforeDb); Write("after.db", afterDb);
            Write("before.native.json", Encoding.UTF8.GetBytes(before.Json)); Write("after.native.json", Encoding.UTF8.GetBytes(after.Json));
            using var parsed = JsonDocument.Parse(after.Json);
            Write("receipt.json", JsonSerializer.SerializeToUtf8Bytes(new
            {
                error = error?.GetType().Name, code = (error as LeviathanException)?.Error.Code.ToString(), reloadError = reloadError?.GetType().Name,
                databaseUnchanged = beforeDb.AsSpan().SequenceEqual(afterDb), versionBefore = before.Version, versionAfter = after.Version,
                beforeSha256 = Convert.ToHexStringLower(SHA256.HashData(beforeDb)), afterSha256 = Convert.ToHexStringLower(SHA256.HashData(afterDb)),
                fragmentCounts = parsed.RootElement.GetProperty("project").GetProperty("objects").EnumerateArray().Select(o => o.GetProperty("fragments").GetArrayLength()).ToArray(),
            }));
        }
        Assert.True(error is LeviathanException, $"Expected typed refusal; actual={error?.GetType().Name ?? "success"}, reload={reloadError?.GetType().Name ?? "success"}, version={before.Version}->{after.Version}");
        Assert.Equal(ErrorCode.StageContractViolation, ((LeviathanException)error!).Error.Code);
        Assert.Null(reloadError); Assert.Equal(before, after); Assert.Equal(beforeDb, afterDb);
    }

    [Theory]
    [InlineData("healthy")]
    [InlineData("unrelated-duplicates")]
    public void Unique_fragment_targets_keep_request_deduplication_and_unrelated_evidence(string mode)
    {
        using var store = new LocalStore(Database); var before = Seed(store, mode);
        var target = before.Objects[0]; var selected = target.Surfaces[0].Id;
        var (updated, fragment) = new ProjectService(store).AddFragment(before, target.Id, surfaceIds: [selected, selected]);
        Assert.Equal(selected, Assert.Single(fragment.SurfaceIds)); Assert.Equal(before.Version + 1, updated.Version);
        var after = store.LoadProject(before.Id)!;
        Assert.Equal(fragment.Id, Assert.Single(after.Objects[0].Fragments).Id);
        var reconciled = after with { Version = before.Version, Objects = [after.Objects[0] with { Fragments = target.Fragments }, .. after.Objects.Skip(1)] };
        Assert.Equal(NativeJson.Save(before), NativeJson.Save(reconciled));
    }

    public void Dispose()
    {
        using var pool = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Database, Mode = SqliteOpenMode.ReadWriteCreate }.ToString());
        SqliteConnection.ClearPool(pool); Directory.Delete(root, true);
    }
}
