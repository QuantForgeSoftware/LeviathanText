using LeviathanText.MutationReceipt.Prototype;
using Microsoft.Data.Sqlite;

namespace LeviathanText.MutationReceipt.Continuity;

public sealed class ContinuityTests : IDisposable
{
    private const string NamespaceId = "aa000000-0000-0000-0000-000000000001";
    private const string Installation = "continuity-stage2-generated";
    private const string Account = "usr-owner";
    private const string Project = "col-stage2";
    private const string Line = "ln-line";
    private static readonly AdmittedActor Actor = new("account", Account, 1);
    private readonly string _root = Directory.CreateTempSubdirectory("lt-receipt-continuity-").FullName;
    private string Primary => Path.Combine(_root, "primary.db");
    private string Ledger => Path.Combine(_root, "external.db");
    private string PrimarySnapshot => Path.Combine(_root, "before-primary.db");
    private string ExternalSnapshot => Path.Combine(_root, "before-external.db");

    private static AppendOperationV1 Request(int key = 1, string text = "α\u0313β") => new()
    {
        FormatVersion = 1, ExpectedOwner = new() { WorkspaceNamespace = NamespaceId, AccountId = Account },
        OperationId = $"bb000000-0000-0000-0000-{key:D12}", ProjectId = Project, LineId = Line,
        Layer = "L1Diplomatic", Text = text, RequestedParentRevisionId = null, Merge = false,
    };

    private static LookupOperationV1 Query(AppendOperationV1 request) => new(request.ExpectedOwner,
        request.OperationId, request.ProjectId, request.LineId, request.Layer, MutationFingerprint.Compute(request));

    private ContinuityReceiptStore Store(string? path = null, string? ledger = null, string installation = Installation) =>
        new(path ?? Primary, new(NamespaceId, true), new ReservationLedger(ledger ?? Ledger, installation));

    private ContinuityReceiptStore Create(int capacity = 4096)
    {
        ContinuityReceiptStore.Create(Primary, NamespaceId, new(Project, [new(Line)], []),
            [new(Account, "Annotator"), new("usr-other", "Annotator")], Installation);
        ReservationLedger.Create(Ledger, Installation, capacity);
        return Store();
    }

    private ReservationResult Reservation(AppendOperationV1 request) => new ReservationLedger(Ledger, Installation)
        .Check(request.ExpectedOwner, request.OperationId, MutationFingerprint.Compute(request));

    private static void NoCommit(ContinuityReceiptStore store)
    {
        var state = store.InspectGeneratedState(Project);
        Assert.Equal(1, state.Version);
        Assert.Empty(state.Project.Revisions);
        Assert.Equal(0, state.Receipts);
    }

    private static void Restore(string snapshot, string destination)
    {
        foreach (var suffix in new[] { "-wal", "-shm", "-journal" })
            Assert.False(File.Exists(destination + suffix));
        File.Copy(snapshot, destination, overwrite: true);
    }

    [Fact]
    public void Primary_only_rollback_preserves_reservation_and_one_historical_acknowledgement()
    {
        var store = Create();
        var request = Request();
        store.BackupGeneratedSnapshot(PrimarySnapshot);
        var first = store.Append(Actor, request);
        Assert.Equal("Committed", first.Code);
        Assert.NotNull(first.Receipt);
        var external = File.ReadAllBytes(Ledger);
        Restore(PrimarySnapshot, Primary);
        var restored = File.ReadAllBytes(Primary);
        store = Store();

        Assert.Equal("Unknown", store.Lookup(Actor, Query(request)).Code);
        var replay = store.Append(Actor, request);
        Assert.Equal("OutcomeUnknown", replay.Code);
        Assert.Null(replay.Receipt);
        Assert.Equal("Conflict", store.Append(Actor, request with { Text = "different" }).Code);
        Assert.Equal(ReservationResult.Match, Reservation(request));
        NoCommit(store);
        Assert.Equal(restored, File.ReadAllBytes(Primary));
        Assert.Equal(external, File.ReadAllBytes(Ledger));
        Assert.Single(new[] { first, replay }, outcome => outcome.Receipt is not null);
    }

    [Fact]
    public void Both_store_rollback_retains_two_historical_acknowledgements_as_a_negative_control()
    {
        var store = Create();
        var request = Request();
        store.BackupGeneratedSnapshot(PrimarySnapshot);
        File.Copy(Ledger, ExternalSnapshot);
        var first = store.Append(Actor, request);
        Assert.Equal("Committed", first.Code);

        Restore(PrimarySnapshot, Primary);
        Restore(ExternalSnapshot, Ledger);
        var restored = Store();
        Assert.Equal(ReservationResult.Missing, Reservation(request));
        Assert.Equal("Unknown", restored.Lookup(Actor, Query(request)).Code);
        var second = restored.Append(Actor, request);
        Assert.Equal("Committed", second.Code);
        Assert.NotEqual(first.Receipt!.ResultRevisionId, second.Receipt!.ResultRevisionId);
        Assert.Equal(first.Receipt.RequestFingerprint, second.Receipt.RequestFingerprint);
        Assert.Equal(1, restored.InspectGeneratedState(Project).Receipts);
    }

    [Theory]
    [InlineData(InjectedFault.AfterProjectWrite)]
    [InlineData(InjectedFault.AfterReceiptWrite)]
    [InlineData(InjectedFault.BeforeCommit)]
    public void Faults_after_reservation_never_allow_replay(InjectedFault fault)
    {
        var store = Create();
        var request = Request();
        var primary = File.ReadAllBytes(Primary);
        Assert.Equal("OutcomeUnknown", store.Append(Actor, request, fault).Code);
        Assert.Equal(ReservationResult.Match, Reservation(request));
        Assert.Equal("Unknown", Store().Lookup(Actor, Query(request)).Code);
        Assert.Equal("OutcomeUnknown", Store().Append(Actor, request).Code);
        NoCommit(store);
        Assert.Equal(primary, File.ReadAllBytes(Primary));
    }

    [Theory]
    [InlineData(ReservationPhase.BeforeReserve, ReservationResult.Missing)]
    [InlineData(ReservationPhase.AfterReserve, ReservationResult.Match)]
    public void Lost_progress_around_reservation_leaves_exact_primary(ReservationPhase phase, ReservationResult expected)
    {
        var store = Create();
        var request = Request();
        var primary = File.ReadAllBytes(Primary);
        Assert.Equal("OutcomeUnknown", store.Append(Actor, request, reservationObserver: observed =>
        {
            if (observed == phase) throw new IOException("generated interruption");
        }).Code);
        Assert.Equal(expected, Reservation(request));
        NoCommit(store);
        Assert.Equal(primary, File.ReadAllBytes(Primary));
    }

    [Fact]
    public void A_lost_primary_acknowledgement_can_resolve_only_against_both_evidence_sources()
    {
        var store = Create();
        var request = Request();
        Assert.Equal("OutcomeUnknown", store.Append(Actor, request, InjectedFault.LostCommitAcknowledgement).Code);
        var firstLookup = Store().Lookup(Actor, Query(request));
        Assert.Equal("Committed", firstLookup.Code);
        Assert.NotNull(firstLookup.Receipt);
        var later = Request(2, "later") with { RequestedParentRevisionId = firstLookup.Receipt.ResultRevisionId };
        Assert.Equal("Committed", store.Append(Actor, later).Code);
        var primary = File.ReadAllBytes(Primary);
        var ledger = File.ReadAllBytes(Ledger);

        Assert.Equal(firstLookup.Receipt, store.Append(Actor, request).Receipt);
        Assert.Equal(firstLookup, store.Lookup(Actor, Query(request)));
        Assert.Equal(primary, File.ReadAllBytes(Primary));
        Assert.Equal(ledger, File.ReadAllBytes(Ledger));
        var replacement = Path.Combine(_root, "empty-ledger.db");
        ReservationLedger.Create(replacement, Installation);
        Assert.Equal("Unknown", Store(ledger: replacement).Lookup(Actor, Query(request)).Code);
        Assert.Equal("OutcomeUnknown", Store(ledger: replacement).Append(Actor, request).Code);
        Assert.Equal(ReservationResult.Missing, new ReservationLedger(replacement, Installation)
            .Check(request.ExpectedOwner, request.OperationId, MutationFingerprint.Compute(request)));
    }

    [Fact]
    public void Deterministic_refusals_and_pre_reservation_cancellation_do_not_consume_keys()
    {
        var store = Create();
        var primary = File.ReadAllBytes(Primary);
        var external = File.ReadAllBytes(Ledger);
        var request = Request();
        Assert.Equal("Denied", store.Append(Actor with { CredentialGeneration = 2 }, request).Code);
        Assert.Equal("Denied", store.Append(Actor with { AccountId = "usr-other" }, request).Code);
        Assert.Equal("InvalidRequest", store.Append(Actor, request with { FormatVersion = 2 }).Code);
        Assert.Equal("RevisionConflict", store.Append(Actor, request with { RequestedParentRevisionId = "rev-stale" }).Code);
        using var cancel = new CancellationTokenSource();
        Assert.Equal("CanceledBeforeCommit", store.Append(Actor, request, cancellation: cancel.Token,
            reservationObserver: phase => { if (phase == ReservationPhase.BeforeReserve) cancel.Cancel(); }).Code);
        Assert.Equal(ReservationResult.Missing, Reservation(request));
        NoCommit(store);
        Assert.Equal(primary, File.ReadAllBytes(Primary));
        Assert.Equal(external, File.ReadAllBytes(Ledger));
    }

    [Fact]
    public void Cancellation_after_reservation_burns_the_key_without_a_primary_commit()
    {
        var store = Create();
        var request = Request();
        using var cancel = new CancellationTokenSource();
        Assert.Equal("OutcomeUnknown", store.Append(Actor, request, cancellation: cancel.Token,
            reservationObserver: phase => { if (phase == ReservationPhase.AfterReserve) cancel.Cancel(); }).Code);
        Assert.Equal(ReservationResult.Match, Reservation(request));
        Assert.Equal("OutcomeUnknown", store.Append(Actor, request).Code);
        NoCommit(store);
    }

    [Fact]
    public void Capacity_is_bounded_without_eviction_and_only_current_access_can_read_receipts()
    {
        var store = Create(capacity: 1);
        var request = Request();
        var first = store.Append(Actor, request);
        Assert.Equal("Committed", first.Code);
        var other = Request(2) with { RequestedParentRevisionId = first.Receipt!.ResultRevisionId };
        Assert.Equal("CapacityExceeded", store.Append(Actor, other).Code);
        Assert.Equal(ReservationResult.Match, Reservation(request));
        Assert.Equal(ReservationResult.Missing, Reservation(other));
        Assert.Equal(1, store.InspectGeneratedState(Project).Receipts);

        store.UpdateGeneratedAccount(Account, role: "Reader", generation: 2);
        Assert.Equal("Denied", store.Lookup(Actor, Query(request)).Code);
        Assert.Equal("Denied", store.Append(Actor with { CredentialGeneration = 2 }, request).Code);
        Assert.Equal(first.Receipt, store.Lookup(Actor with { CredentialGeneration = 2 }, Query(request)).Receipt);
    }

    [Fact]
    public void Missing_wrong_or_corrupt_ledger_cannot_admit_publication()
    {
        Create();
        var primary = File.ReadAllBytes(Primary);
        var external = File.ReadAllBytes(Ledger);
        var missing = Path.Combine(_root, "missing.db");
        var corrupt = Path.Combine(_root, "corrupt.db");
        File.WriteAllBytes(corrupt, "not SQLite"u8.ToArray());
        var request = Request();
        Assert.Equal("OutcomeUnknown", Store(ledger: missing).Append(Actor, request).Code);
        Assert.False(File.Exists(missing));
        Assert.Equal("OutcomeUnknown", Store(ledger: corrupt).Append(Actor, request).Code);
        Assert.Equal("OutcomeUnknown", Store(installation: "wrong").Append(Actor, request).Code);
        NoCommit(Store());
        Assert.Equal(primary, File.ReadAllBytes(Primary));
        Assert.Equal(external, File.ReadAllBytes(Ledger));
        Assert.Equal("not SQLite"u8.ToArray(), File.ReadAllBytes(corrupt));
    }

    [Fact]
    public void Ledger_write_lock_refuses_without_primary_publication_or_reservation()
    {
        var store = Create();
        var primary = File.ReadAllBytes(Primary);
        var external = File.ReadAllBytes(Ledger);
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Ledger, Mode = SqliteOpenMode.ReadWrite, Pooling = false,
        }.ToString()))
        {
            connection.Open();
            using var locked = connection.BeginTransaction(deferred: false);
            Assert.Equal("OutcomeUnknown", store.Append(Actor, Request()).Code);
        }
        Assert.Equal(ReservationResult.Missing, Reservation(Request()));
        Assert.Equal(primary, File.ReadAllBytes(Primary));
        Assert.Equal(external, File.ReadAllBytes(Ledger));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Primary_clones_share_one_atomic_external_admission(bool changeFingerprint)
    {
        var first = Create();
        var otherPrimary = Path.Combine(_root, "clone.db");
        first.BackupGeneratedSnapshot(otherPrimary);
        var second = Store(otherPrimary);
        var firstRequest = Request();
        var other = changeFingerprint ? firstRequest with { Text = "competing payload" } : firstRequest;
        using var barrier = new Barrier(2);
        void Synchronize(ReservationPhase phase)
        {
            if (phase == ReservationPhase.BeforeReserve && !barrier.SignalAndWait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("Generated concurrency barrier did not close");
        }
        var results = await Task.WhenAll(
            Task.Run(() => first.Append(Actor, firstRequest, reservationObserver: Synchronize)),
            Task.Run(() => second.Append(Actor, other, reservationObserver: Synchronize))
        ).WaitAsync(TimeSpan.FromSeconds(10));

        var winner = Assert.Single(results, result => result.Code == "Committed");
        var loser = Assert.Single(results, result => result.Code != "Committed");
        Assert.Equal(changeFingerprint ? "Conflict" : "OutcomeUnknown", loser.Code);
        Assert.Null(loser.Receipt);
        Assert.Equal(1, first.InspectGeneratedState(Project).Receipts + second.InspectGeneratedState(Project).Receipts);
        Assert.Equal(ReservationResult.Match, new ReservationLedger(Ledger, Installation)
            .Check(firstRequest.ExpectedOwner, firstRequest.OperationId, winner.Receipt!.RequestFingerprint));
    }

    [Fact]
    public void Unexpected_primary_trigger_is_refused_before_reservation()
    {
        var store = Create();
        Execute(Primary, """
            CREATE TRIGGER hide_receipt AFTER INSERT ON prototype_receipts
            BEGIN DELETE FROM prototype_receipts WHERE operation_id=NEW.operation_id; END;
            """);
        var primary = File.ReadAllBytes(Primary);
        Assert.Equal("OutcomeUnknown", store.Append(Actor, Request()).Code);
        Assert.Equal(ReservationResult.Missing, Reservation(Request()));
        NoCommit(store);
        Assert.Equal(primary, File.ReadAllBytes(Primary));
    }

    [Theory]
    [InlineData("line_id='ln-elsewhere'")]
    [InlineData("receipt_bytes=receipt_bytes+1")]
    [InlineData("receipt_json=CAST(receipt_json AS BLOB)")]
    [InlineData("fingerprint=printf('%064d',0)")]
    public void Contradictory_receipt_columns_cannot_authorize_or_consume_a_new_reservation(string assignment)
    {
        var store = Create();
        var request = Request();
        File.Copy(Ledger, ExternalSnapshot);
        Assert.Equal("Committed", store.Append(Actor, request).Code);
        Execute(Primary, "UPDATE prototype_receipts SET " + assignment);
        var primary = File.ReadAllBytes(Primary);
        Assert.Equal("Unknown", store.Lookup(Actor, Query(request)).Code);
        Assert.Equal("OutcomeUnknown", store.Append(Actor, request).Code);
        Restore(ExternalSnapshot, Ledger);
        Assert.Equal("OutcomeUnknown", Store().Append(Actor, request).Code);
        Assert.Equal(ReservationResult.Missing, Reservation(request));
        Assert.Equal(primary, File.ReadAllBytes(Primary));
    }

    [Fact]
    public void A_differently_configured_but_valid_pair_is_refused()
    {
        Create();
        var other = Path.Combine(_root, "other.db");
        var otherLedger = ReservationLedger.Create(other, "another-installation");
        var request = Request();
        Assert.Equal("OutcomeUnknown", Store(ledger: other, installation: "another-installation").Append(Actor, request).Code);
        Assert.Equal(ReservationResult.Missing,
            otherLedger.Check(request.ExpectedOwner, request.OperationId, MutationFingerprint.Compute(request)));
        NoCommit(Store());
    }

    [Fact]
    public void Unexpected_external_schema_is_unavailable_and_retains_bytes()
    {
        var store = Create();
        Execute(Ledger, "CREATE VIEW unexpected AS SELECT * FROM reservations");
        var external = File.ReadAllBytes(Ledger);
        Assert.Equal(ReservationResult.Unavailable, Reservation(Request()));
        Assert.Equal("OutcomeUnknown", store.Append(Actor, Request()).Code);
        NoCommit(store);
        Assert.Equal(external, File.ReadAllBytes(Ledger));
    }

    private static void Execute(string path, string sql)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadWrite, Pooling = false,
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
