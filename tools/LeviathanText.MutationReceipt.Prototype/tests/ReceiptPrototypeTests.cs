using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LeviathanText.MutationReceipt.Prototype;
using Microsoft.Data.Sqlite;

namespace LeviathanText.MutationReceipt.Prototype.Tests;

public sealed partial class AuthoritativeReceiptPrototypeTests
{
    private const string NamespaceId = "11111111-1111-4111-8111-111111111111";
    private const string OtherNamespace = "33333333-3333-4333-8333-333333333333";
    private static readonly AdmittedActor Actor = new("account", "usr-alpha", 1);
    private static ProjectState EmptyProject(string id = "col-pilot") => new(id,
        [new("ln-one"), new("ln-two")], []);
    private static AppendOperationV1 Request(string text = "generated α", string? parent = null,
        bool merge = false, string layer = "L1Diplomatic") => new()
    {
        FormatVersion = 1, ExpectedOwner = new() { WorkspaceNamespace = NamespaceId, AccountId = Actor.AccountId },
        OperationId = Guid.NewGuid().ToString("D"), ProjectId = "col-pilot", LineId = "ln-one",
        Layer = layer, Text = text, RequestedParentRevisionId = parent, Merge = merge,
    };
    private static LookupOperationV1 Query(AppendOperationV1 request) => new(request.ExpectedOwner,
        request.OperationId, request.ProjectId, request.LineId, request.Layer, MutationFingerprint.Compute(request));
    private sealed class Fixture : IDisposable
    {
        public string DirectoryPath { get; } = Path.Combine(Path.GetTempPath(), "leviathan-receipt-prototype-" + Guid.NewGuid().ToString("N"));
        public string Database { get; }
        public ReceiptStore Store { get; }
        public Fixture(ReceiptBounds? bounds = null)
        {
            Directory.CreateDirectory(DirectoryPath); Database = Path.Combine(DirectoryPath, "generated.sqlite");
            ReceiptStore.Create(Database, NamespaceId, EmptyProject(),
                [new("usr-alpha", "Annotator"), new("usr-beta", "Annotator"), new("usr-reader", "Reader"), new("usr-admin", "Admin")]);
            Store = new(Database, new(NamespaceId, true), bounds);
        }
        public void Dispose() => Directory.Delete(DirectoryPath, recursive: true);
    }
    private static string HashFile(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
    private static string StateFingerprint(ReceiptStore store, string project = "col-pilot")
    {
        var state = store.InspectGeneratedState(project);
        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        { state.Project, state.Version, state.Receipts, state.ReceiptBytes }, MutationFingerprint.Json)));
    }
    public static IEnumerable<object[]> ValidVectors()
    {
        using var json = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "fingerprint-v1.json")));
        foreach (var row in json.RootElement.GetProperty("valid").EnumerateArray())
            yield return [row.GetProperty("name").GetString()!, row.GetProperty("request").GetRawText(),
                row.GetProperty("expectedEncodingHex").GetString()!, row.GetProperty("expectedSha256").GetString()!];
    }
    public static IEnumerable<object[]> InvalidVectors()
    {
        using var json = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "fingerprint-v1.json")));
        foreach (var row in json.RootElement.GetProperty("invalid").EnumerateArray())
            yield return [row.GetProperty("name").GetString()!, row.GetProperty("request").GetRawText()];
    }

    [Theory] [MemberData(nameof(ValidVectors))]
    public void FrozenVectorBytesAndHashMatchIndependentOracle(string name, string raw, string encodingHex, string expectedHash)
    {
        _ = name; var request = MutationFingerprint.Decode(Encoding.UTF8.GetBytes(raw));
        Assert.Equal(encodingHex, MutationFingerprint.Hex(MutationFingerprint.Encode(request)));
        Assert.Equal(expectedHash, MutationFingerprint.Compute(request));
    }
    [Theory] [MemberData(nameof(InvalidVectors))]
    public void FrozenInvalidVectorsAreRejected(string name, string raw)
    {
        _ = name; Assert.Throws<ReceiptContractException>(() => MutationFingerprint.Decode(Encoding.UTF8.GetBytes(raw)));
    }
    [Fact]
    public void StrictScalarAndByteBoundsRejectRepairAndOversize()
    {
        Assert.Equal(65536, MutationFingerprint.TextBytes(new string('α', 32768)).Length);
        Assert.Equal(65536, MutationFingerprint.TextBytes(string.Concat(Enumerable.Repeat("🙂", 16384))).Length);
        foreach (var text in new[] { "\ud800", "\udc00", "\ud800A", new string('a', 32769), new string('α', 32769), string.Concat(Enumerable.Repeat("🙂", 16385)) })
            Assert.Throws<ReceiptContractException>(() => MutationFingerprint.TextBytes(text));
    }
    [Fact]
    public void WireDecoderRequiresExactKnownMembersAndRejectsDuplicateKeysAndInvalidUtf8()
    {
        var raw = JsonSerializer.Serialize(Request(), MutationFingerprint.Json);
        foreach (var malformed in new[]
        {
            raw.Replace("\"merge\":false", "\"merge\":false,\"merge\":true"),
            raw.Replace("\"merge\":false", "\"unknown\":1"),
            raw.Replace("\"merge\":false", "\"merge\":\"false\""),
            raw.Replace("\"requestedParentRevisionId\":null,", ""),
            raw.Replace("\"L1Diplomatic\"", "\"__proto__\""),
            raw.Replace("\"L1Diplomatic\"", "\"constructor\""),
            raw.Replace("\"L1Diplomatic\"", "\"toString\""),
        }) Assert.Throws<ReceiptContractException>(() => MutationFingerprint.Decode(Encoding.UTF8.GetBytes(malformed)));
        Assert.Throws<ReceiptContractException>(() => MutationFingerprint.Decode([255, 254]));
        Assert.Throws<ReceiptContractException>(() => MutationFingerprint.Decode(new byte[MutationFingerprint.MaximumWireBytes + 1]));
    }
    [Fact]
    public void CommittedReceiptAndPublicationShareOneTransactionAndExactDuplicateResult()
    {
        using var f = new Fixture(); var request = Request("Ἐν ἀρχῇ");
        Assert.Equal("Unknown", f.Store.Lookup(Actor, Query(request)).Code);
        var first = f.Store.Append(Actor, request); Assert.Equal("Committed", first.Code); Assert.NotNull(first.Receipt);
        var before = StateFingerprint(f.Store); var duplicate = f.Store.Append(Actor, request);
        Assert.Equal(first, duplicate); Assert.Equal(before, StateFingerprint(f.Store));
        var state = f.Store.InspectGeneratedState(request.ProjectId);
        Assert.Single(state.Project.Revisions); Assert.Equal(2, state.Version); Assert.Equal(1, state.Receipts);
        Assert.Equal(first.Receipt!.ResultRevisionId, state.Project.Lines[0].L1RevisionId);
        Assert.Equal("Committed", f.Store.Lookup(Actor, Query(request)).Code);
        Assert.Equal(first.Receipt, f.Store.Lookup(Actor, Query(request)).Receipt);
    }
    [Fact]
    public void AcknowledgementLossIsResolvedOnlyByPositiveOwnedLookup()
    {
        using var f = new Fixture(); var request = Request();
        var lost = f.Store.Append(Actor, request, InjectedFault.LostCommitAcknowledgement);
        Assert.Equal("OutcomeUnknown", lost.Code); Assert.Null(lost.Receipt);
        Assert.Equal("Committed", f.Store.Lookup(Actor, Query(request)).Code);
        Assert.Single(f.Store.InspectGeneratedState(request.ProjectId).Project.Revisions);
        var resolved = f.Store.Append(Actor, request); Assert.Equal("Committed", resolved.Code);
        Assert.Single(f.Store.InspectGeneratedState(request.ProjectId).Project.Revisions);
    }
    [Theory]
    [InlineData(InjectedFault.AfterProjectWrite)] [InlineData(InjectedFault.AfterReceiptWrite)] [InlineData(InjectedFault.BeforeCommit)]
    public void PrecommitFaultsPublishNeitherProjectNorReceiptAndAbsenceRemainsUnknown(InjectedFault fault)
    {
        using var f = new Fixture(); var request = Request(); var before = StateFingerprint(f.Store);
        Assert.Equal("OutcomeUnknown", f.Store.Append(Actor, request, fault).Code);
        Assert.Equal(before, StateFingerprint(f.Store)); Assert.Equal("Unknown", f.Store.Lookup(Actor, Query(request)).Code);
        Assert.Equal("NotObserved", f.Store.Lookup(Actor, Query(request)).Reason);
    }
    [Theory]
    [InlineData(PrototypePhase.AfterProjectWrite)] [InlineData(PrototypePhase.AfterReceiptWrite)] [InlineData(PrototypePhase.BeforeCommit)]
    public void CancellationBeforeCommitRollsBackControlledWritesButCannotSettleAClientPacket(PrototypePhase phase)
    {
        using var f = new Fixture(); using var cancellation = new CancellationTokenSource(); var request = Request();
        var before = StateFingerprint(f.Store);
        var outcome = f.Store.Append(Actor, request, cancellation: cancellation.Token,
            generatedTestObserver: current => { if (current == phase) cancellation.Cancel(); });
        Assert.Equal("OutcomeUnknown", outcome.Code); Assert.Equal(before, StateFingerprint(f.Store));
        Assert.Equal("Unknown", f.Store.Lookup(Actor, Query(request)).Code);
    }
    [Fact]
    public void CancellationAfterCommitIsNotRollback()
    {
        using var f = new Fixture(); using var cancellation = new CancellationTokenSource(); var request = Request();
        var result = f.Store.Append(Actor, request, cancellation: cancellation.Token,
            generatedTestObserver: phase => { if (phase == PrototypePhase.AfterCommit) cancellation.Cancel(); });
        Assert.Equal("Committed", result.Code); Assert.True(cancellation.IsCancellationRequested);
        Assert.Equal("Committed", f.Store.Lookup(Actor, Query(request)).Code); Assert.Equal(1, f.Store.InspectGeneratedState(request.ProjectId).Receipts);
    }
    [Fact]
    public void InflightLookupCanBeUnknownWhileTheWriteLaterCommits()
    {
        using var f = new Fixture(); var request = Request(); LookupOutcome? inflight = null;
        var result = f.Store.Append(Actor, request, generatedTestObserver: phase =>
        { if (phase == PrototypePhase.AfterProjectWrite) inflight = f.Store.Lookup(Actor, Query(request)); });
        Assert.Equal("Unknown", inflight?.Code); Assert.Equal("NotObserved", inflight?.Reason);
        Assert.Equal("Committed", result.Code); Assert.Equal("Committed", f.Store.Lookup(Actor, Query(request)).Code);
    }
    [Fact]
    public void EveryBoundFieldChangeCannotReuseAnOwnedOperationKey()
    {
        using var f = new Fixture(); f.Store.AddGeneratedProject(EmptyProject("col-other"), [Actor.AccountId]);
        var request = Request("Ἐν\nλόγος"); Assert.Equal("Committed", f.Store.Append(Actor, request).Code);
        var before = StateFingerprint(f.Store); var otherBefore = StateFingerprint(f.Store, "col-other");
        var variants = new[]
        {
            request with { Text = request.Text.Normalize(NormalizationForm.FormD) },
            request with { Text = request.Text.Replace("\n", "\r\n") }, request with { Text = request.Text + " " },
            request with { Text = "different" }, request with { Layer = "L2Editorial" },
            request with { RequestedParentRevisionId = "rev-parent" }, request with { Merge = true },
            request with { ProjectId = "col-other" }, request with { LineId = "ln-two" },
        };
        foreach (var changed in variants)
        {
            Assert.NotEqual(MutationFingerprint.Compute(request), MutationFingerprint.Compute(changed));
            Assert.Equal("Conflict", f.Store.Append(Actor, changed).Code);
            Assert.Equal(before, StateFingerprint(f.Store)); Assert.Equal(otherBefore, StateFingerprint(f.Store, "col-other"));
        }
        foreach (var changed in new[]
        {
            request with { ExpectedOwner = request.ExpectedOwner with { AccountId = "usr-beta" } },
            request with { ExpectedOwner = request.ExpectedOwner with { WorkspaceNamespace = OtherNamespace } },
        })
        {
            Assert.Equal("Denied", f.Store.Append(Actor, changed).Code); Assert.Equal(before, StateFingerprint(f.Store));
        }
        Assert.Equal("InvalidRequest", f.Store.Append(Actor, request with { FormatVersion = 2 }).Code);
        Assert.Equal("InvalidRequest", f.Store.Append(Actor, request with { RequestedParentRevisionId = "" }).Code);
    }
    [Fact]
    public void OwnerNameReuseAndFreshProjectAccessDoNotTransferReceiptOwnership()
    {
        using var f = new Fixture(); var request = Request(); Assert.Equal("Committed", f.Store.Append(Actor, request).Code);
        var before = StateFingerprint(f.Store); var beta = new AdmittedActor("account", "usr-beta", 1);
        Assert.Equal("Denied", f.Store.Lookup(beta, Query(request)).Code);
        Assert.Equal("Denied", f.Store.Append(beta, request).Code);
        var ownUnknown = Query(request) with { ExpectedOwner = request.ExpectedOwner with { AccountId = beta.AccountId } };
        Assert.Equal("Unknown", f.Store.Lookup(beta, ownUnknown).Code); Assert.Equal("NotObserved", f.Store.Lookup(beta, ownUnknown).Reason);
        Assert.Equal(before, StateFingerprint(f.Store));
    }
    [Theory] [InlineData("local")] [InlineData("bootstrap")]
    public void OwnerlessModesCannotAcquireDurableMutationAuthority(string mode)
    {
        using var f = new Fixture(); var request = Request(); var before = StateFingerprint(f.Store);
        Assert.Equal("Denied", f.Store.Append(Actor with { Mode = mode }, request).Code);
        Assert.Equal("Denied", f.Store.Lookup(Actor with { Mode = mode }, Query(request)).Code);
        Assert.Equal(before, StateFingerprint(f.Store));
    }
    [Fact]
    public void UnknownPersistedAccountAndStaleCredentialAdmissionRefuseBeforePublication()
    {
        using var f = new Fixture(); var unknown = Request() with { ExpectedOwner = new() { WorkspaceNamespace = NamespaceId, AccountId = "usr-missing" } };
        Assert.Equal("Denied", f.Store.Append(new("account", "usr-missing", 1), unknown).Code);
        f.Store.UpdateGeneratedAccount(Actor.AccountId, generation: 2); var request = Request(); var before = StateFingerprint(f.Store);
        Assert.Equal("Denied", f.Store.Append(Actor, request).Code); Assert.Equal(before, StateFingerprint(f.Store));
        Assert.Equal("Committed", f.Store.Append(Actor with { CredentialGeneration = 2 }, request).Code);
    }
    [Fact]
    public void ReadRoleDowngradeKeepsPositiveLookupButRefusesNewOrRepeatedPost()
    {
        using var f = new Fixture(); var request = Request(); Assert.Equal("Committed", f.Store.Append(Actor, request).Code);
        f.Store.UpdateGeneratedAccount(Actor.AccountId, role: "Reader"); var before = StateFingerprint(f.Store);
        Assert.Equal("Committed", f.Store.Lookup(Actor, Query(request)).Code);
        Assert.Equal("Denied", f.Store.Append(Actor, request).Code);
        Assert.Equal("Denied", f.Store.Append(Actor, Request()).Code); Assert.Equal(before, StateFingerprint(f.Store));
    }
    [Fact]
    public void DisabledAccountOrRevokedMembershipCannotLookupOrCommit()
    {
        foreach (bool disabled in new[] { false, true })
        {
            using var f = new Fixture(); var request = Request(); Assert.Equal("Committed", f.Store.Append(Actor, request).Code);
            if (disabled) f.Store.UpdateGeneratedAccount(Actor.AccountId, disabled: true); else f.Store.RevokeGeneratedMembership(request.ProjectId, Actor.AccountId);
            var before = StateFingerprint(f.Store);
            Assert.Equal("Denied", f.Store.Lookup(Actor, Query(request)).Code); Assert.Equal("Denied", f.Store.Append(Actor, request).Code);
            Assert.Equal(before, StateFingerprint(f.Store));
        }
    }
    [Fact]
    public void LaterCurrentTextDoesNotChangeAnOlderPositiveReceipt()
    {
        using var f = new Fixture(); var firstRequest = Request("first"); var first = f.Store.Append(Actor, firstRequest).Receipt!;
        var second = f.Store.Append(Actor, Request("later", first.ResultRevisionId)); Assert.Equal("Committed", second.Code);
        var before = StateFingerprint(f.Store); var replayed = f.Store.Append(Actor, firstRequest);
        Assert.Equal(first, replayed.Receipt); Assert.Equal(first, f.Store.Lookup(Actor, Query(firstRequest)).Receipt);
        Assert.Equal(before, StateFingerprint(f.Store)); Assert.Equal("later", f.Store.InspectGeneratedState(first.ProjectId).Project.Revisions[^1].Text);
    }
    [Fact]
    public void MissingResultEvidenceAfterLegacyRewriteStaysUnknownInsteadOfAllowingReplay()
    {
        using var f = new Fixture(); var request = Request(); Assert.Equal("Committed", f.Store.Append(Actor, request).Code);
        f.Store.RewriteGeneratedProjectWithoutReceipts(EmptyProject());
        var before = StateFingerprint(f.Store); var lookup = f.Store.Lookup(Actor, Query(request));
        Assert.Equal("Unknown", lookup.Code); Assert.Equal("EvidenceUnavailable", lookup.Reason);
        Assert.Equal("OutcomeUnknown", f.Store.Append(Actor, request).Code); Assert.Equal(before, StateFingerprint(f.Store));
    }
    [Fact]
    public void NonoverlappingStaleParentMergeBindsRequestedAndResultingTextSeparately()
    {
        using var f = new Fixture(); var original = f.Store.Append(Actor, Request("abc def")).Receipt!;
        var remote = f.Store.Append(Actor, Request("abc DEF", original.ResultRevisionId)).Receipt!;
        var request = Request("ABC def", original.ResultRevisionId, merge: true); var result = f.Store.Append(Actor, request);
        Assert.Equal("Committed", result.Code); Assert.Equal("ABC DEF", result.Receipt!.ResultText); Assert.True(result.Receipt.Merged);
        Assert.Equal(remote.ResultRevisionId, result.Receipt.ResultParentRevisionId);
        Assert.Equal(MutationFingerprint.Compute(request), result.Receipt.RequestFingerprint);
        Assert.Equal(MutationFingerprint.TextHash("ABC DEF"), result.Receipt.ResultTextSha256);
        Assert.Equal(result.Receipt, f.Store.Lookup(Actor, Query(request)).Receipt);
        var before = StateFingerprint(f.Store); Assert.Equal("RevisionConflict", f.Store.Append(Actor, Request("abc GHI", original.ResultRevisionId, merge: true)).Code);
        Assert.Equal(before, StateFingerprint(f.Store));
    }
    [Fact]
    public void ExplicitNullParentAndEditorialLayerHaveIndependentCurrentHistories()
    {
        using var f = new Fixture(); var one = f.Store.Append(Actor, Request()).Receipt!; var before = StateFingerprint(f.Store);
        Assert.Equal("RevisionConflict", f.Store.Append(Actor, Request("wrong null")).Code); Assert.Equal(before, StateFingerprint(f.Store));
        Assert.Equal("Committed", f.Store.Append(Actor, Request("editorial", layer: "L2Editorial")).Code);
        var state = f.Store.InspectGeneratedState(one.ProjectId); Assert.Equal(2, state.Project.Revisions.Count);
        Assert.Equal(one.ResultRevisionId, state.Project.Lines[0].L1RevisionId); Assert.NotNull(state.Project.Lines[0].L2RevisionId);
    }
    [Fact]
    public void CountAndByteCapacityChecksAreAtomicAndNeverEvictPositiveReceipts()
    {
        using (var f = new Fixture(new(MaximumCount: 1)))
        {
            var firstRequest = Request(); var first = f.Store.Append(Actor, firstRequest).Receipt!; var before = StateFingerprint(f.Store);
            Assert.Equal("CapacityExceeded", f.Store.Append(Actor, Request("next", first.ResultRevisionId)).Code);
            Assert.Equal(before, StateFingerprint(f.Store)); Assert.Equal(first, f.Store.Append(Actor, firstRequest).Receipt);
            Assert.Equal("Committed", f.Store.Lookup(Actor, Query(firstRequest)).Code);
        }
        using (var f = new Fixture(new(MaximumBytes: 1)))
        {
            var before = StateFingerprint(f.Store); var request = Request(); Assert.Equal("CapacityExceeded", f.Store.Append(Actor, request).Code);
            Assert.Equal(before, StateFingerprint(f.Store)); Assert.Equal("Unknown", f.Store.Lookup(Actor, Query(request)).Code);
        }
    }
    [Fact]
    public void ActualSqliteWriteContentionReturnsBusyWithoutPublishingAnything()
    {
        using var f = new Fixture(); var request = Request(); var before = StateFingerprint(f.Store);
        using (var blocker = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = f.Database, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString()))
        {
            blocker.Open(); using var locked = blocker.BeginTransaction(deferred: false);
            var watch = Stopwatch.StartNew(); Assert.Equal("StorageBusy", f.Store.Append(Actor, request).Code);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
        }
        Assert.Equal(before, StateFingerprint(f.Store)); Assert.Equal("Unknown", f.Store.Lookup(Actor, Query(request)).Code);
    }
    [Fact]
    public void ActualSqliteFullFailureLeavesNoPublicationAndCannotSettleAClientPacket()
    {
        using var f = new Fixture(); long pages;
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = f.Database, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString()))
        { connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "PRAGMA page_count"; pages = (long)command.ExecuteScalar()!; }
        var bounded = new ReceiptStore(f.Database, new(NamespaceId, true), maximumPagesForGeneratedProof: pages);
        var before = StateFingerprint(f.Store); var request = Request(new string('x', 32768));
        Assert.Equal("OutcomeUnknown", bounded.Append(Actor, request).Code); Assert.Equal(before, StateFingerprint(f.Store));
        Assert.Equal("Unknown", f.Store.Lookup(Actor, Query(request)).Code);
    }
    [Fact]
    public void ForeignMainSchemaIsRefusedWithoutMigrationOrFileChanges()
    {
        using var f = new Fixture(); var path = Path.Combine(f.DirectoryPath, "main-schema-nine.sqlite");
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false }.ToString()))
        { connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "PRAGMA user_version=9; CREATE TABLE sentinel(value TEXT); INSERT INTO sentinel VALUES('retain')"; command.ExecuteNonQuery(); }
        var before = HashFile(path); Assert.Throws<ReceiptContractException>(() => new ReceiptStore(path, new(NamespaceId, true))); Assert.Equal(before, HashFile(path));
    }
    [Fact]
    public void PurePreparationDoesNotMutateInputsOrNormalizeRequestedUnicode()
    {
        var project = EmptyProject(); var request = Request("α\u0313"); var before = JsonSerializer.Serialize(project, MutationFingerprint.Json);
        var prepared = RevisionPreparation.Prepare(project, request, Actor.AccountId, "rev-generated");
        Assert.Equal(before, JsonSerializer.Serialize(project, MutationFingerprint.Json)); Assert.Equal(request.Text, prepared.Revision.Text);
        Assert.NotEqual(request.Text.Normalize(NormalizationForm.FormC), prepared.Revision.Text);
    }
    [Fact]
    public void IdentityFieldsRejectFinalLineTerminatorsWithoutNormalization()
    {
        var request = Request();
        foreach (var suffix in new[] { "\n", "\r", "\u2028", "\u2029" })
        foreach (var changed in new[]
        {
            request with { ExpectedOwner = request.ExpectedOwner with { WorkspaceNamespace = NamespaceId + suffix } },
            request with { ExpectedOwner = request.ExpectedOwner with { AccountId = Actor.AccountId + suffix } },
            request with { OperationId = request.OperationId + suffix }, request with { ProjectId = request.ProjectId + suffix },
            request with { LineId = request.LineId + suffix }, request with { RequestedParentRevisionId = "rev-base" + suffix },
        }) Assert.Throws<ReceiptContractException>(() => MutationFingerprint.Encode(changed));
    }

}
