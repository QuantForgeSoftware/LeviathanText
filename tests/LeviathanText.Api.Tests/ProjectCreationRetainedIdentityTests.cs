using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LeviathanText.Api.Tests;

public sealed class ProjectCreationRetainedIdentityTests
{
    [Theory]
    [InlineData("membership")]
    [InlineData("invite")]
    [InlineData("expired-invite")]
    [InlineData("used-invite")]
    public void Exact_retained_identity_refuses_creation_and_preserves_dependents(string kind)
    {
        var directory = Directory.CreateTempSubdirectory("lt-create-retained-identity-");
        try
        {
            var path = Path.Combine(directory.FullName, "store.db");
            using var store = new LocalStore(path);
            var id = new EntityId(EntityKind.Collection, "generated-reserved");
            var key = UserKeys.Hash("generated-creator-key");
            var creator = store.CreateUser("generated-creator", UserRole.Annotator, key);
            var other = store.CreateUser("generated-retained-account", UserRole.Reader, UserKeys.Hash("generated-other-key"));
            if (kind == "membership")
                store.AddProjectMember(id, other.Id);
            else
            {
                var expiry = kind == "expired-invite" ? DateTimeOffset.UtcNow.AddHours(-1) : DateTimeOffset.UtcNow.AddHours(1);
                var invite = store.CreateInvite(id, UserRole.Reader, "generated-retained-invite-hash", expiry);
                if (kind == "used-invite")
                    Assert.True(store.MarkInviteUsed(invite.Id, other.Id, DateTimeOffset.UtcNow));
            }
            var before = DependentRows(path);
            var error = Record.Exception(() => store.CreateProjectAuthorized(Project(id), creator.Id, key, bootstrap: false));
            Assert.Equal(((ErrorCode?)ErrorCode.RevisionConflict, false), ((error as LeviathanException)?.Error.Code, store.ProjectExists(id)));
            var after = DependentRows(path);
            Assert.Equal(before.Members, after.Members);
            Assert.Equal(before.Invites, after.Invites);
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Other_case_and_unrelated_dependents_do_not_reserve_the_new_identity()
    {
        var directory = Directory.CreateTempSubdirectory("lt-create-unrelated-identity-");
        try
        {
            var path = Path.Combine(directory.FullName, "store.db");
            using var store = new LocalStore(path);
            var id = new EntityId(EntityKind.Collection, "generated-fresh");
            var key = UserKeys.Hash("generated-creator-key");
            var creator = store.CreateUser("generated-creator", UserRole.Annotator, key);
            var retained = new[] { new EntityId(EntityKind.Collection, "generated-Fresh"),
                new EntityId(EntityKind.Collection, "generated-unrelated") };
            foreach (var item in retained)
            {
                store.AddProjectMember(item, "usr-generated-retained");
                store.CreateInvite(item, UserRole.Reader, $"generated-hash-{item.Suffix}", DateTimeOffset.UtcNow.AddHours(1));
            }
            var before = DependentRows(path, id);
            Assert.Equal(1L, store.CreateProjectAuthorized(Project(id), creator.Id, key, bootstrap: false));
            Assert.Equal(new[] { creator.Id }, store.LoadProjectMembers(id));
            var after = DependentRows(path, id);
            Assert.Equal(before.Members, after.Members);
            Assert.Equal(before.Invites, after.Invites);
        }
        finally { directory.Delete(recursive: true); }
    }

    private static NativeProject Project(EntityId id) => new() { Id = id, Name = "Generated project", Objects = [] };

    private static (string[] Members, string[] Invites) DependentRows(string path, EntityId? exclude = null)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = path, Mode = SqliteOpenMode.ReadOnly }.ToString());
        connection.Open();
        string[] Read(string sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.Parameters.AddWithValue("$exclude", (object?)exclude?.ToString() ?? DBNull.Value);
            using var reader = command.ExecuteReader();
            var values = new List<string>();
            while (reader.Read()) values.Add(reader.GetString(0));
            return values.ToArray();
        }
        return (Read("""
            SELECT json_array(project_id,user_id,added_at) FROM project_members
            WHERE $exclude IS NULL OR project_id COLLATE BINARY <> $exclude ORDER BY project_id,user_id
            """), Read("""
            SELECT json_array(id,token_hash,project_id,role,created_by,created_at,expires_at,used_at,used_by) FROM invites
            WHERE $exclude IS NULL OR project_id COLLATE BINARY <> $exclude ORDER BY id
            """));
    }
}
