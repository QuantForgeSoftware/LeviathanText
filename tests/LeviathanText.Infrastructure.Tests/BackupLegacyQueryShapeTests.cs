using LeviathanText.Contracts;
using LeviathanText.Formats;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Infrastructure.Tests;

public sealed class BackupLegacyQueryShapeTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("lt-legacy-shapes-").FullName;
    static NativeProject Project() => new() { Id = new(EntityKind.Collection, "legacy"), Name = "Generated legacy", Objects = [] };
    static void Sql(string path, string sql, string? json = null)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open(); using var command = connection.CreateCommand(); command.CommandText = sql;
        if (json is not null) command.Parameters.AddWithValue("$json", json);
        command.ExecuteNonQuery();
    }
    string Seed(int schema, string projectIdDeclaration = "TEXT PRIMARY KEY")
    {
        var path = Path.Combine(root, Guid.NewGuid().ToString("N") + ".db");
        Sql(path, $"CREATE TABLE projects(id {projectIdDeclaration},name TEXT NOT NULL,contract_version TEXT NOT NULL,json TEXT NOT NULL{(schema == 0 ? ",version INTEGER NOT NULL DEFAULT 1" : "")}); PRAGMA user_version={schema}; INSERT INTO projects(id,name,contract_version,json) VALUES('col-legacy','Generated legacy','{ContractVersion.Current}',$json)", NativeJson.Save(Project()));
        return path;
    }
    public static TheoryData<string, int> Malformed => new()
    {
        { "jobs", 0 }, { "jobs", 1 }, { "jobs", 7 }, { "jobs", 8 },
        { "users", 7 }, { "auth_audit", 7 }, { "project_members", 7 }, { "runs", 7 },
        { "presence", 7 }, { "invites", 7 }, { "edit_sessions", 7 },
    };
    [Theory, MemberData(nameof(Malformed))]
    public void Existing_malformed_legacy_table_is_refused_without_writing(string table, int schema)
    {
        var path = Seed(schema); Sql(path, $"CREATE TABLE {table}(broken TEXT)"); var bytes = File.ReadAllBytes(path);
        Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(path));
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    [InlineData(5)] [InlineData(6)] [InlineData(7)] [InlineData(8)]
    public void Genuine_minimum_legacy_shape_remains_read_only_and_migrates(int schema)
    {
        var path = Seed(schema); var bytes = File.ReadAllBytes(path);
        LocalStore.VerifyBackupDatabase(path); Assert.Equal(bytes, File.ReadAllBytes(path));
        using var store = new LocalStore(path); Assert.Equal("Generated legacy", store.LoadProject(Project().Id)!.Name);
        store.CreateUser("generated", UserRole.Reader, "generated-hash");
        Assert.Single(store.LoadUsers());
    }
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Legacy_views_cannot_impersonate_tables_even_with_expected_columns(bool completeShape)
    {
        var path = Seed(7); Sql(path, completeShape
            ? "CREATE VIEW users AS SELECT '' id,'' name,'' role,'' key_hash,'' created_at,0 disabled"
            : "CREATE VIEW users AS SELECT '' broken");
        var bytes = File.ReadAllBytes(path); Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(path));
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }
    [Fact]
    public void Present_compatible_legacy_table_keeps_case_insensitive_names_and_extra_columns()
    {
        var path = Seed(7);
        Sql(path, "CREATE TABLE USERS(id TEXT PRIMARY KEY,name TEXT NOT NULL UNIQUE,role TEXT NOT NULL,key_hash TEXT NOT NULL UNIQUE,created_at TEXT NOT NULL,disabled INTEGER NOT NULL DEFAULT 0,extra TEXT)");
        var bytes = File.ReadAllBytes(path); LocalStore.VerifyBackupDatabase(path); Assert.Equal(bytes, File.ReadAllBytes(path));
        using var store = new LocalStore(path); store.CreateUser("generated", UserRole.Reader, "generated-hash"); Assert.Single(store.LoadUsers());
    }
    [Fact]
    public void Jobs_without_rowid_cannot_satisfy_recent_job_reads()
    {
        var path = Seed(7);
        Sql(path, "CREATE TABLE jobs(id TEXT PRIMARY KEY,type TEXT,status TEXT,idempotency_key TEXT,retries INTEGER,json TEXT) WITHOUT ROWID");
        var bytes = File.ReadAllBytes(path); Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(path));
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }
    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void Generated_project_version_cannot_support_normal_writes(int schema)
    {
        var path = Path.Combine(root, Guid.NewGuid().ToString("N") + ".db");
        Sql(path, $"""
            CREATE TABLE projects(id TEXT PRIMARY KEY,name TEXT NOT NULL,contract_version TEXT NOT NULL,json TEXT NOT NULL,
                version INTEGER GENERATED ALWAYS AS (1) VIRTUAL);
            PRAGMA user_version={schema};
            INSERT INTO projects(id,name,contract_version,json) VALUES('col-legacy','Generated legacy','{ContractVersion.Current}',$json);
            """, NativeJson.Save(Project()));
        var before = File.ReadAllBytes(path);
        Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(path));
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 7)]
    [InlineData(7, 0)]
    [InlineData(8, 7)]
    public void Valid_legacy_stored_versions_are_verified_without_writes_and_migrate(int schema, int version)
    {
        var path = Seed(schema);
        if (schema != 0)
            Sql(path, "ALTER TABLE projects ADD COLUMN Version INTEGER NOT NULL DEFAULT 1");
        Sql(path, $"UPDATE projects SET Version={version}");
        var before = File.ReadAllBytes(path);
        LocalStore.VerifyBackupDatabase(path);
        Assert.Equal(before, File.ReadAllBytes(path));
        using var store = new LocalStore(path);
        Assert.Equal(Math.Max(1, version), store.LoadProject(Project().Id)!.Version);
    }

    public static TheoryData<string, string> MissingConflictKeys => new()
    {
        { "projects", "CREATE TABLE projects(id TEXT,name TEXT NOT NULL,contract_version TEXT NOT NULL,json TEXT NOT NULL)" },
        { "jobs-id", "CREATE TABLE jobs(id TEXT,type TEXT,status TEXT,idempotency_key TEXT UNIQUE,retries INTEGER,json TEXT)" },
        { "jobs-idempotency", "CREATE TABLE jobs(id TEXT PRIMARY KEY,type TEXT,status TEXT,idempotency_key TEXT,retries INTEGER,json TEXT)" },
        { "project-members", "CREATE TABLE project_members(project_id TEXT UNIQUE,user_id TEXT UNIQUE,added_at TEXT)" },
        { "runs", "CREATE TABLE runs(id TEXT,kind TEXT,name TEXT,created_at TEXT,created_by TEXT,dataset_digest TEXT,config_json TEXT,metrics_json TEXT,history_json TEXT,artifacts_json TEXT,notes TEXT)" },
        { "presence", "CREATE TABLE presence(surface_id TEXT,editor_id TEXT,updated_at TEXT); CREATE UNIQUE INDEX partial_presence ON presence(surface_id,editor_id) WHERE editor_id IS NOT NULL" },
    };

    [Theory, MemberData(nameof(MissingConflictKeys))]
    public void Missing_conflict_targets_refuse_even_with_complete_read_columns(string missing, string definition)
    {
        var path = Seed(7);
        if (missing == "projects")
            Sql(path, "DROP TABLE projects");
        Sql(path, definition);
        var before = File.ReadAllBytes(path);
        var error = Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(path));
        Assert.Contains("conflict", error.Message);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Fact]
    public void A_compatible_unique_index_is_accepted_by_actual_conflict_compilation()
    {
        var path = Seed(7);
        Sql(path, "CREATE TABLE presence(surface_id TEXT,editor_id TEXT,updated_at TEXT); CREATE UNIQUE INDEX present_pair ON presence(editor_id,surface_id)");
        var before = File.ReadAllBytes(path);
        LocalStore.VerifyBackupDatabase(path);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Case_folding_unique_project_id_keys_are_refused_without_writing(bool additionalIndex)
    {
        var path = Seed(7, additionalIndex ? "TEXT PRIMARY KEY" : "TEXT COLLATE NOCASE PRIMARY KEY");
        if (additionalIndex)
            Sql(path, "CREATE UNIQUE INDEX project_alias ON projects(id COLLATE NOCASE)");
        var before = File.ReadAllBytes(path);
        var error = Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(path));
        Assert.Contains("case-folding", error.Message);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Fact]
    public void Case_insensitive_nonunique_project_search_index_does_not_merge_native_ids()
    {
        var path = Seed(7);
        Sql(path, "CREATE INDEX project_search ON projects(id COLLATE NOCASE)");
        var before = File.ReadAllBytes(path);
        LocalStore.VerifyBackupDatabase(path);
        Assert.Equal(before, File.ReadAllBytes(path));
        using var store = new LocalStore(path);
        var upper = Project() with { Id = new(EntityKind.Collection, "LEGACY"), Name = "Generated distinct" };
        Assert.Equal(1L, store.SaveProject(upper));
        Assert.Equal("Generated distinct", store.LoadProject(upper.Id)!.Name);
        Assert.Equal("Generated legacy", store.LoadProject(Project().Id)!.Name);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("contract_version")]
    [InlineData("json")]
    public void Generated_native_payload_column_is_not_admitted_as_writable(string generated)
    {
        var path = Path.Combine(root, Guid.NewGuid().ToString("N") + ".db");
        var declarations = new[] { "name", "contract_version", "json" }.Select(column =>
            column == generated ? $"{column} TEXT GENERATED ALWAYS AS (payload) VIRTUAL" : $"{column} TEXT NOT NULL");
        var columns = new[] { "id", "name", "contract_version", "json" }.Where(column => column != generated).ToArray();
        string Value(string column) => column switch
        {
            "id" => "'col-legacy'", "name" => "'Generated legacy'",
            "contract_version" => $"'{ContractVersion.Current}'", "json" => "$json", _ => "NULL",
        };
        Sql(path, $"""
            CREATE TABLE projects(id TEXT PRIMARY KEY,{string.Join(",", declarations)},payload TEXT NOT NULL);
            PRAGMA user_version=7;
            INSERT INTO projects ({string.Join(",", columns)},payload)
              VALUES ({string.Join(",", columns.Select(Value))},{Value(generated)});
            """, NativeJson.Save(Project()));
        var before = File.ReadAllBytes(path);
        var error = Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(path));
        Assert.Contains("writable project payload", error.Message);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    public static TheoryData<string, string> GeneratedAuxiliaryColumns => new()
    {
        { "jobs", "CREATE TABLE jobs(id TEXT PRIMARY KEY,type TEXT,status TEXT GENERATED ALWAYS AS ('Pending'),idempotency_key TEXT UNIQUE,retries INTEGER,json TEXT)" },
        { "users", "CREATE TABLE users(id TEXT PRIMARY KEY,name TEXT,role TEXT,key_hash TEXT,created_at TEXT,disabled INTEGER GENERATED ALWAYS AS (0))" },
        { "auth_audit", "CREATE TABLE auth_audit(id INTEGER PRIMARY KEY,at TEXT,user_id TEXT,user_name TEXT,role TEXT,action TEXT,method TEXT,path TEXT,status INTEGER GENERATED ALWAYS AS (200))" },
        { "project_members", "CREATE TABLE project_members(project_id TEXT,user_id TEXT,added_at TEXT GENERATED ALWAYS AS ('fixed'),PRIMARY KEY(project_id,user_id))" },
        { "runs", "CREATE TABLE runs(id TEXT PRIMARY KEY,kind TEXT,name TEXT,created_at TEXT,created_by TEXT,dataset_digest TEXT,config_json TEXT,metrics_json TEXT,history_json TEXT,artifacts_json TEXT,notes TEXT GENERATED ALWAYS AS ('fixed'))" },
        { "presence", "CREATE TABLE presence(surface_id TEXT,editor_id TEXT,updated_at TEXT GENERATED ALWAYS AS ('fixed'),PRIMARY KEY(surface_id,editor_id))" },
        { "invites", "CREATE TABLE invites(id TEXT PRIMARY KEY,token_hash TEXT,project_id TEXT,role TEXT,created_by TEXT,created_at TEXT,expires_at TEXT,used_at TEXT GENERATED ALWAYS AS (NULL),used_by TEXT)" },
        { "edit_sessions", "CREATE TABLE edit_sessions(id TEXT PRIMARY KEY,user_id TEXT,user_name TEXT,node_id TEXT,surface_id TEXT,created_at TEXT,last_seen_at TEXT,expires_at TEXT,revoked_at TEXT GENERATED ALWAYS AS (NULL))" },
    };

    [Theory, MemberData(nameof(GeneratedAuxiliaryColumns))]
    public void Present_generated_auxiliary_write_columns_are_refused_without_writing(string table, string schema)
    {
        var path = Seed(7);
        Sql(path, schema);
        var before = File.ReadAllBytes(path);
        var error = Assert.Throws<InvalidDataException>(() => LocalStore.VerifyBackupDatabase(path));
        Assert.Contains($"'{table}' lacks writable application columns", error.Message);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    public void Dispose() => Directory.Delete(root, recursive: true);
}
