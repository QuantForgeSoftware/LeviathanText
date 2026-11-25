using LeviathanText.MutationReceipt.Prototype;
using Microsoft.Data.Sqlite;

namespace LeviathanText.MutationReceipt.Continuity;

public enum ReservationResult
{
    New,
    Match,
    Conflict,
    Unavailable,
    Full,
    Missing,
}

/// <summary>
/// Durable operation reservations retained independently of the primary database.
/// Only a successful Reserve returning New authorizes a fresh primary write.
/// </summary>
public sealed class ReservationLedger
{
    public const int MaximumReservations = 4096;

    private const string MetadataSchema = """
        CREATE TABLE ledger_metadata (
            singleton INTEGER NOT NULL PRIMARY KEY CHECK (singleton = 1),
            installation_id TEXT NOT NULL COLLATE BINARY,
            maximum_count INTEGER NOT NULL CHECK (maximum_count BETWEEN 1 AND 4096)
        ) STRICT
        """;

    private const string ReservationsSchema = """
        CREATE TABLE reservations (
            workspace_namespace TEXT NOT NULL COLLATE BINARY CHECK (length(workspace_namespace) = 36),
            account_id TEXT NOT NULL COLLATE BINARY CHECK (length(account_id) BETWEEN 1 AND 128),
            operation_id TEXT NOT NULL COLLATE BINARY CHECK (length(operation_id) = 36),
            fingerprint TEXT NOT NULL COLLATE BINARY CHECK (length(fingerprint) = 64),
            PRIMARY KEY (workspace_namespace, account_id, operation_id)
        ) STRICT, WITHOUT ROWID
        """;

    private readonly string _path;
    private readonly string _installationId;
    internal string InstallationId => _installationId;

    public ReservationLedger(string existingPath, string installationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(existingPath);
        ValidateInstallation(installationId);
        _path = Path.GetFullPath(existingPath);
        _installationId = installationId;
    }

    internal static void ValidateInstallation(string installationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installationId);
        if (installationId.Length > 256)
            throw new ArgumentException("The installation ID exceeds 256 characters.", nameof(installationId));
    }

    /// <summary>Explicitly provision a fresh ledger. Request paths always open existing files.</summary>
    public static ReservationLedger Create(string freshPath, string installationId, int maximumCount = MaximumReservations)
    {
        if (maximumCount is < 1 or > MaximumReservations)
            throw new ArgumentOutOfRangeException(nameof(maximumCount));
        var ledger = new ReservationLedger(freshPath, installationId);
        // Claim the name without replacing evidence. A failed provisioning remains
        // unavailable until the operator chooses a fresh path explicitly.
        using (new FileStream(ledger._path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }

        using var connection = ledger.Open(SqliteOpenMode.ReadWrite);
        ConfigureWrite(connection);
        using var transaction = connection.BeginTransaction(deferred: false);
        Execute(connection, transaction, MetadataSchema);
        Execute(connection, transaction, ReservationsSchema);
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO ledger_metadata (singleton, installation_id, maximum_count)
            VALUES (1, $installation, $maximum)
            """;
        insert.Parameters.AddWithValue("$installation", installationId);
        insert.Parameters.AddWithValue("$maximum", maximumCount);
        insert.ExecuteNonQuery();
        transaction.Commit();
        return ledger;
    }

    public ReservationResult Reserve(ExpectedOwnerV1 owner, string operationId, string fingerprint) =>
        Inspect(owner, operationId, fingerprint, reserve: true);

    public ReservationResult Check(ExpectedOwnerV1 owner, string operationId, string fingerprint) =>
        Inspect(owner, operationId, fingerprint, reserve: false);

    private ReservationResult Inspect(ExpectedOwnerV1 owner, string operationId, string fingerprint, bool reserve)
    {
        try
        {
            MutationFingerprint.ValidateOwner(owner);
            if (!MutationFingerprint.CanonicalUuid(operationId) || !IsFingerprint(fingerprint))
                return ReservationResult.Unavailable;

            using var connection = Open(reserve ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly);
            if (reserve)
                ConfigureWrite(connection);
            using var transaction = connection.BeginTransaction(deferred: !reserve);
            if (ReadCapacity(connection, transaction) is not { } capacity)
                return ReservationResult.Unavailable;

            var status = FindReservation(connection, transaction, owner, operationId, fingerprint);
            if (status != ReservationResult.Missing || !reserve)
                return status;

            using var count = connection.CreateCommand();
            count.Transaction = transaction;
            count.CommandText = "SELECT count(*) FROM (SELECT 1 FROM reservations LIMIT $bound)";
            count.Parameters.AddWithValue("$bound", capacity + 1);
            var used = (long)count.ExecuteScalar()!;
            if (used > capacity)
                return ReservationResult.Unavailable;
            if (used == capacity)
                return ReservationResult.Full;

            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO reservations (workspace_namespace, account_id, operation_id, fingerprint)
                VALUES ($namespace, $account, $operation, $fingerprint)
                """;
            BindKey(insert, owner, operationId);
            insert.Parameters.AddWithValue("$fingerprint", fingerprint);
            if (insert.ExecuteNonQuery() != 1)
                return ReservationResult.Unavailable;
            transaction.Commit();
            return ReservationResult.New;
        }
        catch (Exception error) when (error is SqliteException or ReceiptContractException
            or IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            return ReservationResult.Unavailable;
        }
    }

    private SqliteConnection Open(SqliteOpenMode mode)
    {
        var settings = new SqliteConnectionStringBuilder
        {
            DataSource = _path,
            Mode = mode,
            Pooling = false,
            DefaultTimeout = 1,
        };
        var connection = new SqliteConnection(settings.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA busy_timeout=50";
            command.ExecuteNonQuery();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static void ConfigureWrite(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA synchronous=FULL";
        command.ExecuteNonQuery();
        command.CommandText = "PRAGMA synchronous";
        if (command.ExecuteScalar() is not 2L)
            throw new InvalidOperationException("The reservation ledger requires FULL synchronization.");
    }

    private int? ReadCapacity(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA journal_mode";
        if (command.ExecuteScalar() is not "delete")
            return null;

        // The scoped key must be uniquely constrained. Extra schema objects can
        // change the meaning or effects of a reservation and are unavailable evidence.
        command.CommandText = "SELECT type, name, sql FROM sqlite_schema ORDER BY name LIMIT 3";
        using (var rows = command.ExecuteReader())
        {
            if (!IsTable(rows, "ledger_metadata", MetadataSchema)
                || !IsTable(rows, "reservations", ReservationsSchema) || rows.Read())
                return null;
        }

        command.CommandText = "SELECT singleton, installation_id, maximum_count FROM ledger_metadata LIMIT 2";
        using var metadata = command.ExecuteReader();
        if (!metadata.Read() || metadata.GetValue(0) is not 1L
            || metadata.GetValue(1) is not string installation
            || !string.Equals(installation, _installationId, StringComparison.Ordinal)
            || metadata.GetValue(2) is not long maximum || maximum is < 1 or > MaximumReservations
            || metadata.Read())
            return null;
        return (int)maximum;
    }

    private static bool IsTable(SqliteDataReader rows, string name, string definition) =>
        rows.Read() && rows.GetValue(0) is "table" && rows.GetValue(1) is string actualName && actualName == name
        && rows.GetValue(2) is string actualDefinition && actualDefinition == definition;

    private static ReservationResult FindReservation(SqliteConnection connection, SqliteTransaction transaction,
        ExpectedOwnerV1 owner, string operationId, string fingerprint)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT fingerprint FROM reservations
            WHERE workspace_namespace = $namespace AND account_id = $account AND operation_id = $operation
            LIMIT 2
            """;
        BindKey(command, owner, operationId);
        using var rows = command.ExecuteReader();
        if (!rows.Read())
            return ReservationResult.Missing;
        if (rows.GetValue(0) is not string recorded || !IsFingerprint(recorded) || rows.Read())
            return ReservationResult.Unavailable;
        return string.Equals(recorded, fingerprint, StringComparison.Ordinal)
            ? ReservationResult.Match
            : ReservationResult.Conflict;
    }

    private static bool IsFingerprint(string? value) =>
        value is { Length: 64 } && value.All(c => char.IsAsciiHexDigit(c) && !char.IsAsciiLetterUpper(c));

    private static void BindKey(SqliteCommand command, ExpectedOwnerV1 owner, string operationId)
    {
        command.Parameters.AddWithValue("$namespace", owner.WorkspaceNamespace);
        command.Parameters.AddWithValue("$account", owner.AccountId);
        command.Parameters.AddWithValue("$operation", operationId);
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
