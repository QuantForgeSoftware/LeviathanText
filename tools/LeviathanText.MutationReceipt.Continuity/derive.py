"""Produce the isolated Stage 2 primary from exact Stage 1 source."""
import hashlib
import sys
from pathlib import Path

SOURCE_SHA = "d32c9fe57cd0e2ba1ff7c76f4210204202e16f1045b5ed6f6ac5707307264f4b"
source = Path(__file__).resolve().parent.parent / "LeviathanText.MutationReceipt.Prototype/ReceiptStore.cs"
raw = source.read_bytes()
if hashlib.sha256(raw).hexdigest() != SOURCE_SHA:
    raise SystemExit("Stage 1 source changed; review the derivation before building")
original = raw.decode()
start = original.index("public sealed record ReceiptV1")
end = original.index("/// <summary>", start)
s = original[:start] + "public enum ReservationPhase { BeforeReserve, AfterReserve }\n\n" + original[end:]

def replace(old, new):
    global s
    if s.count(old) != 1:
        raise SystemExit("expected exactly one matching Stage 1 source seam")
    s = s.replace(old, new, 1)

replace("namespace LeviathanText.MutationReceipt.Prototype;",
        "using LeviathanText.MutationReceipt.Prototype;\n\nnamespace LeviathanText.MutationReceipt.Continuity;")
replace("""/// Isolated current-database-history experiment. ContinuityAdmission is a trusted modeled
/// input, NOT evidence this implementation detects restoration or arbitrary file rollback.
/// No production schema, API authentication, migration or indefinite replay guarantee.""",
        """/// Generated Stage 2 primary, with independent reservation before publication.
/// The reservation history must survive the primary restore. No production integration.""")
replace("public sealed class ReceiptStore", "public sealed class ContinuityReceiptStore")
replace("private readonly ContinuityAdmission _continuity;",
        "private readonly ContinuityAdmission _continuity;\n    private readonly ReservationLedger _ledger;")
replace("public ReceiptStore(string existingPath, ContinuityAdmission continuity, ReceiptBounds? bounds = null, long? maximumPagesForGeneratedProof = null)",
        "public ContinuityReceiptStore(string existingPath, ContinuityAdmission continuity, ReservationLedger ledger, ReceiptBounds? bounds = null, long? maximumPagesForGeneratedProof = null)")
replace("        _path = Path.GetFullPath(existingPath);",
        "        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));\n        _path = Path.GetFullPath(existingPath);")
s = s.replace("7001", "7002").replace("AUTH-RECEIPT-PROTOTYPE-1", "AUTH-RECEIPT-CONTINUITY-2")
replace("        Action<PrototypePhase>? generatedTestObserver = null)",
        "        Action<PrototypePhase>? generatedTestObserver = null, Action<ReservationPhase>? reservationObserver = null)")
replace("""                if (!ReceiptEvidence(prior, project, version)) return new("OutcomeUnknown");""",
        """                if (!ReceiptEvidence(prior, project, version)
                    || _ledger.Check(request.ExpectedOwner, request.OperationId, fingerprint) != ReservationResult.Match)
                    return new("OutcomeUnknown");""")
replace("""            if (cancellation.IsCancellationRequested) return new("CanceledBeforeCommit");""",
        """            var reserved = _ledger.Check(request.ExpectedOwner, request.OperationId, fingerprint);
            if (reserved == ReservationResult.Conflict) return new("Conflict");
            if (reserved != ReservationResult.Missing) return new("OutcomeUnknown");
            if (cancellation.IsCancellationRequested) return new("CanceledBeforeCommit");""")
replace("""            using (var update = connection.CreateCommand())
            {
                update.Transaction = tx; update.CommandText = "UPDATE prototype_projects""",
        """            reservationObserver?.Invoke(ReservationPhase.BeforeReserve);
            if (cancellation.IsCancellationRequested) return new("CanceledBeforeCommit");
            var admission = _ledger.Reserve(request.ExpectedOwner, request.OperationId, fingerprint);
            if (admission == ReservationResult.Conflict) return new("Conflict");
            if (admission == ReservationResult.Full) return new("CapacityExceeded");
            if (admission != ReservationResult.New) return new("OutcomeUnknown");
            reservationObserver?.Invoke(ReservationPhase.AfterReserve);
            cancellation.ThrowIfCancellationRequested();
            using (var update = connection.CreateCommand())
            {
                update.Transaction = tx; update.CommandText = "UPDATE prototype_projects""")
replace("""            return ReceiptEvidence(prior, project, version) ? new("Committed", Receipt: prior) : new("Unknown", "EvidenceUnavailable");""",
        """            return ReceiptEvidence(prior, project, version)
                && _ledger.Check(query.ExpectedOwner, query.OperationId, query.RequestFingerprint) == ReservationResult.Match
                ? new("Committed", Receipt: prior) : new("Unknown", "EvidenceUnavailable");""")

# Bind the generated primary schema and the configured pair. Stage 1 source
# remains untouched; only this derivative accepts the stricter evidence shape.
prefix = '        ddl.CommandText = """'
begin = s.index(prefix)
end = s.index('            """;', begin) + len('            """;')
ddl = s[begin:end].replace(prefix, '    private const string PrimarySchema = """', 1)
ddl = ddl.replace('CREATE TABLE prototype_meta(contract TEXT NOT NULL);', 'CREATE TABLE prototype_meta(contract TEXT NOT NULL, workspace_namespace TEXT NOT NULL, reservation_installation TEXT NOT NULL);')
ddl = ddl.replace("INSERT INTO prototype_meta(contract) VALUES('AUTH-RECEIPT-CONTINUITY-2');",
                  "INSERT INTO prototype_meta(contract,workspace_namespace,reservation_installation) VALUES('AUTH-RECEIPT-CONTINUITY-2',$namespace,$installation);")
s = s[:begin] + """        ddl.CommandText = PrimarySchema;
        ddl.Parameters.AddWithValue("$namespace", workspaceNamespace);
        ddl.Parameters.AddWithValue("$installation", reservationInstallation);""" + s[end:]
replace("    public const int PrototypeSchemaVersion = 7002;", "    public const int PrototypeSchemaVersion = 7002;\n" + ddl)
replace("        IReadOnlyList<UserSeed> users)\n    {",
        """        IReadOnlyList<UserSeed> users, string reservationInstallation)
    {
        ReservationLedger.ValidateInstallation(reservationInstallation);""")
replace("            if (!HasAccess(connection, tx, actor, request.ProjectId, write: true)) return new(\"Denied\");",
        """            if (!HasAccess(connection, tx, actor, request.ProjectId, write: true)) return new("Denied");
            ValidatePrimarySchema(connection, tx);""")
replace("            if (!HasAccess(connection, tx, actor, query.ProjectId, write: false)) return new(\"Denied\");",
        """            if (!HasAccess(connection, tx, actor, query.ProjectId, write: false)) return new("Denied");
            ValidatePrimarySchema(connection, tx);""")
replace("            cancellation.ThrowIfCancellationRequested(); tx.Commit(); Observe(PrototypePhase.AfterCommit);",
        """            var storedReceipt = ReadReceipt(connection, tx, request.ExpectedOwner, request.OperationId);
            var (storedProject, storedVersion) = LoadProject(connection, tx, request.ProjectId);
            if (storedReceipt != receipt || storedVersion != receipt.ResultProjectVersion
                || SerializeProject(storedProject) != document || !ReceiptEvidence(receipt, storedProject, storedVersion))
                throw new ReceiptContractException("EvidenceUnavailable");
            cancellation.ThrowIfCancellationRequested(); tx.Commit(); Observe(PrototypePhase.AfterCommit);""")

old_start = s.index("    private static ReceiptV1? ReadReceipt(")
old_end = s.index("    private static bool ReceiptTargets(", old_start)
s = s[:old_start] + r'''    private void ValidatePrimarySchema(SqliteConnection connection, SqliteTransaction tx)
    {
        using var command = connection.CreateCommand();
        command.Transaction = tx;
        command.CommandText = "SELECT type,sql FROM sqlite_schema WHERE sql IS NOT NULL LIMIT 6";
        var definitions = new List<string>();
        using (var rows = command.ExecuteReader())
            while (rows.Read())
            {
                if (rows.GetValue(0) is not "table" || rows.GetValue(1) is not string sql)
                    throw new ReceiptContractException("EvidenceUnavailable");
                definitions.Add(sql);
            }
        var expected = PrimarySchema.Split(';', StringSplitOptions.TrimEntries)
            .Where(sql => sql.StartsWith("CREATE TABLE ", StringComparison.Ordinal));
        if (!definitions.Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal), StringComparer.Ordinal))
            throw new ReceiptContractException("EvidenceUnavailable");
        command.CommandText = "SELECT contract,workspace_namespace,reservation_installation FROM prototype_meta LIMIT 2";
        using var pair = command.ExecuteReader();
        if (!pair.Read() || pair.GetValue(0) is not "AUTH-RECEIPT-CONTINUITY-2"
            || pair.GetValue(1) is not string workspace || workspace != _continuity.WorkspaceNamespace
            || pair.GetValue(2) is not string installation || installation != _ledger.InstallationId || pair.Read())
            throw new ReceiptContractException("EvidenceUnavailable");
    }

    private static ReceiptV1? ReadReceipt(SqliteConnection connection, SqliteTransaction tx, ExpectedOwnerV1 owner, string operationId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = tx;
        command.CommandText = """
            SELECT project_id,line_id,layer,fingerprint,receipt_json,receipt_bytes
            FROM prototype_receipts WHERE workspace_namespace=$namespace AND account_id=$account AND operation_id=$operation
            LIMIT 2
            """;
        command.Parameters.AddWithValue("$namespace", owner.WorkspaceNamespace);
        command.Parameters.AddWithValue("$account", owner.AccountId);
        command.Parameters.AddWithValue("$operation", operationId);
        using var rows = command.ExecuteReader();
        if (!rows.Read()) return null;
        if (rows.GetValue(0) is not string project || rows.GetValue(1) is not string line
            || rows.GetValue(2) is not string layer || rows.GetValue(3) is not string fingerprint
            || rows.GetValue(4) is not string json || rows.GetValue(5) is not long bytes
            || bytes is < 1 or > 98_304 || Encoding.UTF8.GetByteCount(json) != bytes || rows.Read())
            throw new ReceiptContractException("EvidenceUnavailable");
        var receipt = JsonSerializer.Deserialize<ReceiptV1>(json, MutationFingerprint.Json)
            ?? throw new ReceiptContractException("EvidenceUnavailable");
        if (receipt.FormatVersion != 1 || receipt.Status != "Committed" || receipt.WorkspaceNamespace != owner.WorkspaceNamespace
            || receipt.AccountId != owner.AccountId || receipt.OperationId != operationId
            || !ReceiptTargets(receipt, project, line, layer, fingerprint))
            throw new ReceiptContractException("EvidenceUnavailable");
        return receipt;
    }

''' + s[old_end:]

out = Path(sys.argv[1]).absolute()
with out.open("x", encoding="utf-8", newline="\n") as f:
    f.write("// Deterministically derived from the frozen Stage 1 ReceiptStore.cs.\n" + s)
