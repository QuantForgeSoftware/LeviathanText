using System.Text.Json;
using LeviathanText.MutationReceipt.Continuity;
using LeviathanText.MutationReceipt.Prototype;

// Fixed generated process-death proof. Use only a fresh root controlled by the launcher.
if (args.Length != 2 || !Path.IsPathFullyQualified(args[1])) return 2;
const string Workspace = "aa000000-0000-0000-0000-000000000001";
const string Installation = "continuity-stage2-crash-proof";
const string Project = "col-stage2";
const string Line = "ln-line";
const string Account = "usr-owner";
var primary = Path.Combine(args[1], "primary.db");
var external = Path.Combine(args[1], "external.db");
var request = new AppendOperationV1
{
    FormatVersion = 1, ExpectedOwner = new() { WorkspaceNamespace = Workspace, AccountId = Account },
    OperationId = "bb000000-0000-0000-0000-000000000001", ProjectId = Project, LineId = Line,
    Layer = "L1Diplomatic", Text = "α\u0313β", RequestedParentRevisionId = null, Merge = false,
};
var actor = new AdmittedActor("account", Account, 1);
var fingerprint = MutationFingerprint.Compute(request);
var ledger = new ReservationLedger(external, Installation);
if (args[0] == "seed")
{
    ContinuityReceiptStore.Create(primary, Workspace, new(Project, [new(Line)], []), [new(Account, "Annotator")], Installation);
    ReservationLedger.Create(external, Installation);
    Console.WriteLine("{\"seeded\":true}");
    return 0;
}
if (args[0] is not ("hold" or "verify")) return 2;
var store = new ContinuityReceiptStore(primary, new(Workspace, true), ledger);
if (args[0] == "hold")
{
    store.Append(actor, request, reservationObserver: phase =>
    {
        if (phase != ReservationPhase.AfterReserve) return;
        var ready = JsonSerializer.SerializeToUtf8Bytes(new { pid = Environment.ProcessId, fingerprint, phase = "after-reservation-before-primary-write" });
        using (var file = new FileStream(Path.Combine(args[1], "ready.json"), FileMode.CreateNew, FileAccess.Write, FileShare.Read))
        {
            file.Write(ready);
            file.Flush(flushToDisk: true);
        }
        Thread.Sleep(TimeSpan.FromSeconds(12));
        throw new IOException("Owned controller did not kill the child before the safety cutoff.");
    });
    return 3;
}

var query = new LookupOperationV1(request.ExpectedOwner, request.OperationId, Project, Line, request.Layer, fingerprint);
var before = store.InspectGeneratedState(Project);
var reservation = ledger.Check(request.ExpectedOwner, request.OperationId, fingerprint);
var lookup = store.Lookup(actor, query);
var replay = store.Append(actor, request);
var after = store.InspectGeneratedState(Project);
var success = before.Version == 1 && before.Receipts == 0 && before.Project.Revisions.Count == 0
    && after.Version == 1 && after.Receipts == 0 && after.Project.Revisions.Count == 0
    && reservation == ReservationResult.Match && lookup.Code == "Unknown" && lookup.Receipt is null
    && replay.Code == "OutcomeUnknown" && replay.Receipt is null;
Console.WriteLine(JsonSerializer.Serialize(new
{
    success, fingerprint, reservation = reservation.ToString(), lookup = lookup.Code, replay = replay.Code,
    version = after.Version, receipts = after.Receipts, revisions = after.Project.Revisions.Count,
}));
return success ? 0 : 4;
