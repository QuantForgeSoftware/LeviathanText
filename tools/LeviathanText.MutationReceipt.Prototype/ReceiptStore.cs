using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace LeviathanText.MutationReceipt.Prototype;

public sealed record ReceiptV1(int FormatVersion, string Status, string WorkspaceNamespace,
    string AccountId, string OperationId, string ProjectId, string LineId, string Layer,
    string RequestFingerprint, string ResultRevisionId, string? ResultParentRevisionId,
    string ResultText, string ResultTextSha256, long ResultProjectVersion, bool Merged, string CommittedAtUtc);
public sealed record AppendOutcome(string Code, ReceiptV1? Receipt = null);
public sealed record LookupOutcome(string Code, string? Reason = null, ReceiptV1? Receipt = null);
public sealed record UserSeed(string Id, string Role, long CredentialGeneration = 1, bool Disabled = false, string DisplayName = "Shared display name");
public sealed record ReceiptBounds(int MaximumCount = 4096, long MaximumBytes = 67_108_864,
    int MaximumSingleBytes = 98_304);
public enum PrototypePhase { AfterProjectWrite, AfterReceiptWrite, BeforeCommit, AfterCommit }
public enum InjectedFault { None, AfterProjectWrite, AfterReceiptWrite, BeforeCommit, LostCommitAcknowledgement }

/// <summary>
/// Isolated current-database-history experiment. ContinuityAdmission is a trusted modeled
/// input, NOT evidence this implementation detects restoration or arbitrary file rollback.
/// No production schema, API authentication, migration or indefinite replay guarantee.
/// </summary>
public sealed class ReceiptStore
{
    public const int PrototypeSchemaVersion = 7001;
    private readonly string _path;
    private readonly ContinuityAdmission _continuity;
    private readonly ReceiptBounds _bounds;
    private readonly long? _maximumPagesForGeneratedProof;

    public ReceiptStore(string existingPath, ContinuityAdmission continuity, ReceiptBounds? bounds = null, long? maximumPagesForGeneratedProof = null)
    {
        _path = Path.GetFullPath(existingPath); _continuity = continuity; _bounds = bounds ?? new(); _maximumPagesForGeneratedProof = maximumPagesForGeneratedProof;
        if (!MutationFingerprint.CanonicalUuid(continuity.WorkspaceNamespace)
            || _bounds.MaximumCount is < 1 or > 4096 || _bounds.MaximumBytes is < 1 or > 67_108_864
            || _bounds.MaximumSingleBytes is < 1 or > 98_304
            || maximumPagesForGeneratedProof is < 1 or > 1_000_000) throw new ReceiptContractException("InvalidConfiguration");
        using var connection = Open(); // Verify marker without initialization/migration.
    }

    public static void Create(string freshPath, string workspaceNamespace, ProjectState project,
        IReadOnlyList<UserSeed> users)
    {
        if (!MutationFingerprint.CanonicalUuid(workspaceNamespace)) throw new ReceiptContractException("InvalidOwner");
        ValidateProject(project);
        var path = Path.GetFullPath(freshPath);
        using (new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None)) { }
        using var connection = new SqliteConnection(ConnectionString(path)); connection.Open();
        using (var pragma = connection.CreateCommand())
        { pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; PRAGMA foreign_keys=ON;"; pragma.ExecuteNonQuery(); }
        using var tx = connection.BeginTransaction(deferred: false);
        using var ddl = connection.CreateCommand(); ddl.Transaction = tx;
        ddl.CommandText = """
            PRAGMA user_version=7001;
            CREATE TABLE prototype_meta(contract TEXT NOT NULL);
            INSERT INTO prototype_meta(contract) VALUES('AUTH-RECEIPT-PROTOTYPE-1');
            CREATE TABLE prototype_users(id TEXT PRIMARY KEY COLLATE BINARY, role TEXT NOT NULL,
                credential_generation INTEGER NOT NULL CHECK(credential_generation>=1), disabled INTEGER NOT NULL CHECK(disabled IN (0,1)), display_name TEXT NOT NULL);
            CREATE TABLE prototype_projects(id TEXT PRIMARY KEY COLLATE BINARY, version INTEGER NOT NULL CHECK(version>=1),
                document_json TEXT NOT NULL);
            CREATE TABLE prototype_members(project_id TEXT NOT NULL, account_id TEXT NOT NULL,
                PRIMARY KEY(project_id,account_id), FOREIGN KEY(project_id) REFERENCES prototype_projects(id),
                FOREIGN KEY(account_id) REFERENCES prototype_users(id));
            CREATE TABLE prototype_receipts(workspace_namespace TEXT NOT NULL COLLATE BINARY,
                account_id TEXT NOT NULL COLLATE BINARY, operation_id TEXT NOT NULL COLLATE BINARY,
                project_id TEXT NOT NULL, line_id TEXT NOT NULL, layer TEXT NOT NULL,
                fingerprint TEXT NOT NULL, receipt_json TEXT NOT NULL, receipt_bytes INTEGER NOT NULL CHECK(receipt_bytes BETWEEN 1 AND 98304),
                PRIMARY KEY(workspace_namespace,account_id,operation_id),
                FOREIGN KEY(project_id) REFERENCES prototype_projects(id),
                FOREIGN KEY(account_id) REFERENCES prototype_users(id));
            """;
        ddl.ExecuteNonQuery();
        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = tx;
            insert.CommandText = "INSERT INTO prototype_projects VALUES($id,1,$json)";
            insert.Parameters.AddWithValue("$id", project.Id); insert.Parameters.AddWithValue("$json", SerializeProject(project));
            insert.ExecuteNonQuery();
        }
        foreach (var user in users)
        {
            MutationFingerprint.ValidateOwner(new() { WorkspaceNamespace = workspaceNamespace, AccountId = user.Id });
            if (user.Role is not ("Reader" or "Annotator" or "Reviewer" or "Admin") || user.CredentialGeneration < 1)
                throw new ReceiptContractException("InvalidActor");
            using var insert = connection.CreateCommand(); insert.Transaction = tx;
            insert.CommandText = "INSERT INTO prototype_users VALUES($id,$role,$generation,$disabled,$name); INSERT INTO prototype_members VALUES($project,$id)";
            insert.Parameters.AddWithValue("$id", user.Id); insert.Parameters.AddWithValue("$role", user.Role);
            insert.Parameters.AddWithValue("$name", user.DisplayName);
            insert.Parameters.AddWithValue("$generation", user.CredentialGeneration); insert.Parameters.AddWithValue("$disabled", user.Disabled ? 1 : 0);
            insert.Parameters.AddWithValue("$project", project.Id); insert.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public AppendOutcome Append(AdmittedActor actor, AppendOperationV1 request,
        InjectedFault fault = InjectedFault.None, CancellationToken cancellation = default,
        Action<PrototypePhase>? generatedTestObserver = null)
    {
        string fingerprint;
        try { MutationFingerprint.Validate(request); fingerprint = MutationFingerprint.Compute(request); }
        catch (ReceiptContractException) { return new("InvalidRequest"); }
        if (!OwnerMatches(actor, request.ExpectedOwner)) return new("Denied");
        if (!_continuity.Verified) return new("ContinuityUnverified");
        try
        {
            using var connection = Open();
            using var tx = connection.BeginTransaction(deferred: false);
            if (!HasAccess(connection, tx, actor, request.ProjectId, write: true)) return new("Denied");
            var (project, version) = LoadProject(connection, tx, request.ProjectId);
            var prior = ReadReceipt(connection, tx, request.ExpectedOwner, request.OperationId);
            if (prior is not null)
            {
                if (!ReceiptTargets(prior, request.ProjectId, request.LineId, request.Layer, fingerprint)) return new("Conflict");
                if (!ReceiptEvidence(prior, project, version)) return new("OutcomeUnknown");
                tx.Commit(); return new("Committed", prior);
            }
            if (cancellation.IsCancellationRequested) return new("CanceledBeforeCommit");
            var prepared = RevisionPreparation.Prepare(project, request, actor.AccountId,
                "rev-" + Guid.NewGuid().ToString("N"));
            var document = SerializeProject(prepared.Project);
            var receipt = new ReceiptV1(1, "Committed", request.ExpectedOwner.WorkspaceNamespace,
                actor.AccountId, request.OperationId, request.ProjectId, request.LineId, request.Layer,
                fingerprint, prepared.Revision.Id, prepared.Revision.ParentRevisionId, prepared.Revision.Text,
                MutationFingerprint.TextHash(prepared.Revision.Text), checked(version + 1), prepared.Merged,
                DateTimeOffset.UtcNow.ToString("O"));
            var receiptJson = JsonSerializer.Serialize(receipt, MutationFingerprint.Json);
            int receiptBytes = Encoding.UTF8.GetByteCount(receiptJson);
            using (var count = connection.CreateCommand())
            {
                count.Transaction = tx;
                count.CommandText = "SELECT COUNT(*),COALESCE(SUM(receipt_bytes),0) FROM prototype_receipts";
                using var reader = count.ExecuteReader(); reader.Read();
                if (receiptBytes > _bounds.MaximumSingleBytes || reader.GetInt64(0) >= _bounds.MaximumCount
                    || reader.GetInt64(1) > _bounds.MaximumBytes - receiptBytes) return new("CapacityExceeded");
            }
            using (var update = connection.CreateCommand())
            {
                update.Transaction = tx; update.CommandText = "UPDATE prototype_projects SET document_json=$json,version=version+1 WHERE id=$id AND version=$version";
                update.Parameters.AddWithValue("$json", document); update.Parameters.AddWithValue("$id", request.ProjectId);
                update.Parameters.AddWithValue("$version", version);
                if (update.ExecuteNonQuery() != 1) throw new ReceiptContractException("RevisionConflict");
            }
            Observe(PrototypePhase.AfterProjectWrite);
            using (var insert = connection.CreateCommand())
            {
                insert.Transaction = tx;
                insert.CommandText = "INSERT INTO prototype_receipts VALUES($namespace,$account,$operation,$project,$line,$layer,$fingerprint,$json,$bytes)";
                insert.Parameters.AddWithValue("$namespace", request.ExpectedOwner.WorkspaceNamespace);
                insert.Parameters.AddWithValue("$account", actor.AccountId); insert.Parameters.AddWithValue("$operation", request.OperationId);
                insert.Parameters.AddWithValue("$project", request.ProjectId); insert.Parameters.AddWithValue("$line", request.LineId);
                insert.Parameters.AddWithValue("$layer", request.Layer); insert.Parameters.AddWithValue("$fingerprint", fingerprint);
                insert.Parameters.AddWithValue("$json", receiptJson); insert.Parameters.AddWithValue("$bytes", receiptBytes); insert.ExecuteNonQuery();
            }
            Observe(PrototypePhase.AfterReceiptWrite); Observe(PrototypePhase.BeforeCommit);
            cancellation.ThrowIfCancellationRequested(); tx.Commit(); Observe(PrototypePhase.AfterCommit);
            return new("Committed", receipt);

            void Observe(PrototypePhase phase)
            {
                generatedTestObserver?.Invoke(phase);
                if (fault == InjectedFault.AfterProjectWrite && phase == PrototypePhase.AfterProjectWrite
                    || fault == InjectedFault.AfterReceiptWrite && phase == PrototypePhase.AfterReceiptWrite
                    || fault == InjectedFault.BeforeCommit && phase == PrototypePhase.BeforeCommit
                    || fault == InjectedFault.LostCommitAcknowledgement && phase == PrototypePhase.AfterCommit)
                    throw new IOException("Generated bounded fault.");
            }
        }
        catch (ReceiptContractException ex) { return new(ex.Code is "RevisionConflict" or "CapacityExceeded" ? ex.Code : "OutcomeUnknown"); }
        catch (SqliteException ex) { return new(ex.SqliteErrorCode is 5 or 6 ? "StorageBusy" : "OutcomeUnknown"); }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or OverflowException or JsonException)
        { return new("OutcomeUnknown"); }
    }

    public LookupOutcome Lookup(AdmittedActor actor, LookupOperationV1 query)
    {
        try
        {
            MutationFingerprint.ValidateOwner(query.ExpectedOwner);
            if (!MutationFingerprint.CanonicalUuid(query.OperationId) || !MutationFingerprint.Entity(query.ProjectId, "col")
                || !MutationFingerprint.Entity(query.LineId, "ln") || query.Layer is not ("L1Diplomatic" or "L2Editorial")
                || query.RequestFingerprint is not { Length: 64 } || query.RequestFingerprint.Any(c => !char.IsAsciiHexDigit(c) || char.IsAsciiLetterUpper(c))) return new("InvalidRequest");
            if (!OwnerMatches(actor, query.ExpectedOwner)) return new("Denied");
            using var connection = Open(); using var tx = connection.BeginTransaction(deferred: true);
            if (!HasAccess(connection, tx, actor, query.ProjectId, write: false)) return new("Denied");
            if (!_continuity.Verified) return new("Unknown", "ContinuityUnverified");
            var prior = ReadReceipt(connection, tx, query.ExpectedOwner, query.OperationId);
            if (prior is null) return new("Unknown", "NotObserved");
            if (!ReceiptTargets(prior, query.ProjectId, query.LineId, query.Layer, query.RequestFingerprint)) return new("Conflict");
            var (project, version) = LoadProject(connection, tx, query.ProjectId);
            return ReceiptEvidence(prior, project, version) ? new("Committed", Receipt: prior) : new("Unknown", "EvidenceUnavailable");
        }
        catch (ReceiptContractException) { return new("Unknown", "EvidenceUnavailable"); }
        catch (SqliteException) { return new("Unknown", "EvidenceUnavailable"); }
        catch (Exception ex) when (ex is JsonException or IOException or InvalidOperationException)
        { return new("Unknown", "EvidenceUnavailable"); }
    }

    public (ProjectState Project, long Version, long Receipts, long ReceiptBytes) InspectGeneratedState(string projectId)
    {
        using var connection = Open(); using var tx = connection.BeginTransaction(deferred: true);
        var (project, version) = LoadProject(connection, tx, projectId);
        using var count = connection.CreateCommand(); count.Transaction = tx;
        count.CommandText = "SELECT COUNT(*),COALESCE(SUM(receipt_bytes),0) FROM prototype_receipts";
        using var reader = count.ExecuteReader(); reader.Read();
        return (project, version, reader.GetInt64(0), reader.GetInt64(1));
    }

    public void AddGeneratedProject(ProjectState project, IReadOnlyList<string> members)
    {
        ValidateProject(project);
        using var connection = Open(); using var tx = connection.BeginTransaction(deferred: false);
        using var insert = connection.CreateCommand(); insert.Transaction = tx;
        insert.CommandText = "INSERT INTO prototype_projects VALUES($id,1,$json)";
        insert.Parameters.AddWithValue("$id", project.Id); insert.Parameters.AddWithValue("$json", SerializeProject(project));
        insert.ExecuteNonQuery();
        foreach (var member in members)
        {
            using var command = connection.CreateCommand(); command.Transaction = tx;
            command.CommandText = "INSERT INTO prototype_members VALUES($project,$account)";
            command.Parameters.AddWithValue("$project", project.Id); command.Parameters.AddWithValue("$account", member); command.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public void UpdateGeneratedAccount(string id, string? role = null, long? generation = null, bool? disabled = null)
    {
        using var connection = Open(); using var tx = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand(); command.Transaction = tx;
        command.CommandText = "UPDATE prototype_users SET role=COALESCE($role,role),credential_generation=COALESCE($generation,credential_generation),disabled=COALESCE($disabled,disabled) WHERE id=$id";
        command.Parameters.AddWithValue("$id", id); command.Parameters.AddWithValue("$role", (object?)role ?? DBNull.Value);
        command.Parameters.AddWithValue("$generation", (object?)generation ?? DBNull.Value);
        command.Parameters.AddWithValue("$disabled", disabled.HasValue ? disabled.Value ? 1 : 0 : DBNull.Value);
        command.ExecuteNonQuery(); tx.Commit();
    }

    public void RevokeGeneratedMembership(string projectId, string accountId)
    {
        using var connection = Open(); using var tx = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand(); command.Transaction = tx;
        command.CommandText = "DELETE FROM prototype_members WHERE project_id=$project AND account_id=$account";
        command.Parameters.AddWithValue("$project", projectId); command.Parameters.AddWithValue("$account", accountId);
        command.ExecuteNonQuery(); tx.Commit();
    }

    public void RewriteGeneratedProjectWithoutReceipts(ProjectState project)
    {
        ValidateProject(project);
        using var connection = Open(); using var tx = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand(); command.Transaction = tx;
        command.CommandText = "UPDATE prototype_projects SET document_json=$json WHERE id=$id";
        command.Parameters.AddWithValue("$id", project.Id); command.Parameters.AddWithValue("$json", SerializeProject(project));
        command.ExecuteNonQuery(); tx.Commit();
    }

    public void BackupGeneratedSnapshot(string freshPath)
    {
        using (new FileStream(freshPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None)) { }
        using var source = Open(); using var target = new SqliteConnection(ConnectionString(freshPath)); target.Open();
        source.BackupDatabase(target);
    }

    private bool OwnerMatches(AdmittedActor actor, ExpectedOwnerV1 owner) => actor.Mode == "account"
        && actor.AccountId == owner.AccountId && owner.WorkspaceNamespace == _continuity.WorkspaceNamespace
        && actor.AccountId is not ("usr-local" or "usr-bootstrap");

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(ConnectionString(_path));
        try
        {
            connection.Open(); using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version";
            if (Convert.ToInt32(command.ExecuteScalar()) != PrototypeSchemaVersion) throw new ReceiptContractException("PrototypeSchemaMismatch");
            command.CommandText = "SELECT contract FROM prototype_meta";
            if ((string?)command.ExecuteScalar() != "AUTH-RECEIPT-PROTOTYPE-1") throw new ReceiptContractException("PrototypeSchemaMismatch");
            command.CommandText = "PRAGMA busy_timeout=50; PRAGMA synchronous=FULL; PRAGMA foreign_keys=ON;";
            command.ExecuteNonQuery();
            if (_maximumPagesForGeneratedProof is { } pages)
            { command.CommandText = "PRAGMA max_page_count=" + pages.ToString(System.Globalization.CultureInfo.InvariantCulture); command.ExecuteScalar(); }
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    private static string ConnectionString(string path) => new SqliteConnectionStringBuilder
    { DataSource = path, Mode = SqliteOpenMode.ReadWrite, Pooling = false, DefaultTimeout = 1 }.ToString();

    private static bool HasAccess(SqliteConnection connection, SqliteTransaction tx, AdmittedActor actor, string projectId, bool write)
    {
        using var command = connection.CreateCommand(); command.Transaction = tx;
        command.CommandText = """
            SELECT EXISTS(SELECT 1 FROM prototype_users AS u
            WHERE u.id=$account AND u.disabled=0 AND u.credential_generation=$generation
              AND (($write=0 AND u.role IN ('Reader','Annotator','Reviewer','Admin'))
                OR ($write=1 AND u.role IN ('Annotator','Reviewer','Admin')))
              AND EXISTS(SELECT 1 FROM prototype_projects WHERE id=$project)
              AND (u.role='Admin' OR EXISTS(SELECT 1 FROM prototype_members m
                WHERE m.project_id=$project AND m.account_id=u.id)))
            """;
        command.Parameters.AddWithValue("$account", actor.AccountId); command.Parameters.AddWithValue("$generation", actor.CredentialGeneration);
        command.Parameters.AddWithValue("$write", write ? 1 : 0); command.Parameters.AddWithValue("$project", projectId);
        return Convert.ToInt32(command.ExecuteScalar()) == 1;
    }

    private static (ProjectState Project, long Version) LoadProject(SqliteConnection connection, SqliteTransaction tx, string id)
    {
        using var command = connection.CreateCommand(); command.Transaction = tx;
        command.CommandText = "SELECT document_json,version FROM prototype_projects WHERE id=$id";
        command.Parameters.AddWithValue("$id", id); using var reader = command.ExecuteReader();
        if (!reader.Read()) throw new ReceiptContractException("InvalidTarget");
        var json = reader.GetString(0);
        if (Encoding.UTF8.GetByteCount(json) > RevisionPreparation.MaximumProjectBytes) throw new ReceiptContractException("EvidenceUnavailable");
        var project = JsonSerializer.Deserialize<ProjectState>(json, MutationFingerprint.Json)
            ?? throw new ReceiptContractException("EvidenceUnavailable");
        ValidateProject(project);
        if (project.Id != id || reader.GetInt64(1) < 1) throw new ReceiptContractException("EvidenceUnavailable");
        return (project, reader.GetInt64(1));
    }

    private static string SerializeProject(ProjectState project)
    {
        var json = JsonSerializer.Serialize(project, MutationFingerprint.Json);
        if (Encoding.UTF8.GetByteCount(json) > RevisionPreparation.MaximumProjectBytes) throw new ReceiptContractException("CapacityExceeded");
        return json;
    }

    private static void ValidateProject(ProjectState project)
    {
        if (project is null || !MutationFingerprint.Entity(project.Id, "col") || project.Lines is null || project.Revisions is null
            || project.Revisions.Count > RevisionPreparation.MaximumRevisions || project.Lines.Count > 4096
            || project.Lines.Any(x => x is null) || project.Revisions.Any(x => x is null)
            || project.Lines.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != project.Lines.Count
            || project.Revisions.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != project.Revisions.Count)
            throw new ReceiptContractException("EvidenceUnavailable");
        foreach (var line in project.Lines)
            if (!MutationFingerprint.Entity(line.Id, "ln")) throw new ReceiptContractException("EvidenceUnavailable");
        foreach (var revision in project.Revisions)
        {
            if (!MutationFingerprint.Entity(revision.Id, "rev") || !MutationFingerprint.Entity(revision.LineId, "ln")
                || revision.Layer is not ("L1Diplomatic" or "L2Editorial") || string.IsNullOrEmpty(revision.AccountId))
                throw new ReceiptContractException("EvidenceUnavailable");
            MutationFingerprint.TextBytes(revision.Text);
        }
    }

    private static ReceiptV1? ReadReceipt(SqliteConnection connection, SqliteTransaction tx, ExpectedOwnerV1 owner, string operationId)
    {
        using var command = connection.CreateCommand(); command.Transaction = tx;
        command.CommandText = "SELECT receipt_json FROM prototype_receipts WHERE workspace_namespace=$namespace AND account_id=$account AND operation_id=$operation";
        command.Parameters.AddWithValue("$namespace", owner.WorkspaceNamespace); command.Parameters.AddWithValue("$account", owner.AccountId);
        command.Parameters.AddWithValue("$operation", operationId); var value = command.ExecuteScalar();
        if (value is not string json) return null;
        if (Encoding.UTF8.GetByteCount(json) > 98_304) throw new ReceiptContractException("EvidenceUnavailable");
        var receipt = JsonSerializer.Deserialize<ReceiptV1>(json, MutationFingerprint.Json)
            ?? throw new ReceiptContractException("EvidenceUnavailable");
        if (receipt.FormatVersion != 1 || receipt.Status != "Committed" || receipt.WorkspaceNamespace != owner.WorkspaceNamespace
            || receipt.AccountId != owner.AccountId || receipt.OperationId != operationId)
            throw new ReceiptContractException("EvidenceUnavailable");
        return receipt;
    }

    private static bool ReceiptTargets(ReceiptV1 receipt, string project, string line, string layer, string fingerprint) =>
        receipt.ProjectId == project && receipt.LineId == line && receipt.Layer == layer && receipt.RequestFingerprint == fingerprint;

    private static bool ReceiptEvidence(ReceiptV1 receipt, ProjectState project, long version)
    {
        if (receipt.ResultProjectVersion < 2 || receipt.ResultProjectVersion > version) return false;
        var revision = project.Revisions.SingleOrDefault(x => x.Id == receipt.ResultRevisionId);
        return revision is not null && revision.LineId == receipt.LineId && revision.Layer == receipt.Layer
            && revision.AccountId == receipt.AccountId && revision.ParentRevisionId == receipt.ResultParentRevisionId
            && revision.Text == receipt.ResultText && MutationFingerprint.TextHash(revision.Text) == receipt.ResultTextSha256;
    }
}
