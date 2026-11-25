using LeviathanText.Contracts;
using LeviathanText.Formats;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Infrastructure.Tests;

public sealed class ProjectVersionExhaustionTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lt-project-version-exhaustion-").FullName;
    private string Database => Path.Combine(_root, "store.db");
    private static readonly EntityId ProjectId = new(EntityKind.Collection, "generated");

    private NativeProject Seed(long version, int schema = LocalStore.SchemaVersion)
    {
        var project = new NativeProject { Id = ProjectId, Name = "original", Objects = [] };
        using (var store = new LocalStore(Database))
            store.SaveProject(project);

        using var connection = Open(SqliteOpenMode.ReadWrite);
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE projects SET version = $version";
        command.Parameters.AddWithValue("$version", version);
        Assert.Equal(1, command.ExecuteNonQuery());
        command.Parameters.Clear();
        command.CommandText = $"PRAGMA user_version={schema}";
        command.ExecuteNonQuery();
        return project with { Version = version };
    }

    private SqliteConnection Open(SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Database, Mode = mode, Pooling = false,
        }.ToString());
        connection.Open();
        return connection;
    }

    private (string Name, string Json, string Version, string Type) ReadNative()
    {
        using var connection = Open(SqliteOpenMode.ReadOnly);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name, json, CAST(version AS TEXT), typeof(version) FROM projects";
        using var rows = command.ExecuteReader();
        Assert.True(rows.Read());
        return (rows.GetString(0), rows.GetString(1), rows.GetString(2), rows.GetString(3));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Saturated_version_refuses_before_primary_publication(bool unversioned, bool authorized)
    {
        var project = Seed(long.MaxValue);
        using var store = LocalStore.OpenExisting(Database);
        var actor = authorized ? store.CreateUser("fixture", UserRole.Admin, "generated-key") : null;
        var beforeBytes = File.ReadAllBytes(Database);
        var before = ReadNative();
        var candidate = project with { Name = "must not publish", Version = unversioned ? 0 : project.Version };
        long? acknowledged = null;

        var error = Record.Exception(() => acknowledged = authorized
            ? store.SaveProjectAuthorized(candidate, actor!.Id, requireMembership: true)
            : store.SaveProject(candidate));

        var after = ReadNative();
        Assert.True(before == after && beforeBytes.SequenceEqual(File.ReadAllBytes(Database)),
            $"Acknowledged {acknowledged}, persisted {after.Name}, SQLite version {after.Version} ({after.Type}).");
        var refused = Assert.IsType<LeviathanException>(error);
        Assert.Equal(ErrorCode.StageContractViolation, refused.Error.Code);
        Assert.Equal(ProjectId.ToString(), refused.Error.Scope);
        Assert.Equal("project-version-exhausted", refused.Error.Details!["reason"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Last_representable_increment_is_a_valid_integer_save(bool unversioned)
    {
        var project = Seed(long.MaxValue - 1);
        using var store = LocalStore.OpenExisting(Database);
        var updated = project with { Name = "last increment", Version = unversioned ? 0 : project.Version };

        Assert.Equal(long.MaxValue, store.SaveProject(updated));
        Assert.Equal(long.MaxValue, store.LoadProject(ProjectId)!.Version);
        var saved = ReadNative();
        Assert.Equal("last increment", saved.Name);
        Assert.Equal("integer", saved.Type);
        Assert.Equal(long.MaxValue.ToString(), saved.Version);
    }

    [Theory]
    [InlineData(long.MaxValue - 1, long.MaxValue)]
    [InlineData(long.MaxValue, long.MaxValue - 1)]
    public void Stale_save_retains_conflict_even_when_one_version_is_saturated(long stored, long expected)
    {
        var project = Seed(stored);
        using var store = LocalStore.OpenExisting(Database);
        var bytes = File.ReadAllBytes(Database);
        var before = ReadNative();

        var error = Assert.Throws<LeviathanException>(() =>
            store.SaveProject(project with { Name = "stale", Version = expected }));

        Assert.Equal(ErrorCode.RevisionConflict, error.Error.Code);
        Assert.Equal(expected.ToString(), error.Error.Details!["expectedVersion"]);
        Assert.Equal(stored.ToString(), error.Error.Details!["currentVersion"]);
        Assert.Equal(before, ReadNative());
        Assert.Equal(bytes, File.ReadAllBytes(Database));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Current_authorization_refusal_precedes_version_exhaustion(bool unversioned)
    {
        var project = Seed(long.MaxValue);
        using var store = LocalStore.OpenExisting(Database);
        var user = store.CreateUser("fixture", UserRole.Reader, "generated-key");
        var before = ReadNative();
        var bytes = File.ReadAllBytes(Database);

        Assert.Throws<ProjectWriteAccessDeniedException>(() => store.SaveProjectAuthorized(
            project with { Name = "denied", Version = unversioned ? 0 : project.Version },
            user.Id, requireMembership: false));

        Assert.Equal(before, ReadNative());
        Assert.Equal(bytes, File.ReadAllBytes(Database));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(LocalStore.SchemaVersion)]
    public void Backup_refuses_saturated_version_without_rewriting_evidence(int schema)
    {
        Seed(long.MaxValue, schema);
        var before = ReadNative();
        var bytes = File.ReadAllBytes(Database);

        Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(Database));

        Assert.Equal(before, ReadNative());
        Assert.Equal(bytes, File.ReadAllBytes(Database));
    }

    [Fact]
    public void Backup_accepts_the_version_with_one_remaining_increment()
    {
        Seed(long.MaxValue - 1);
        var bytes = File.ReadAllBytes(Database);
        LocalStore.VerifyBackupDatabase(Database);
        Assert.Equal(bytes, File.ReadAllBytes(Database));
    }

    public void Dispose()
    {
        using var pool = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Database }.ToString());
        SqliteConnection.ClearPool(pool);
        Directory.Delete(_root, recursive: true);
    }
}
