using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;

namespace LeviathanText.MutationReceipt.Prototype.Tests;

public sealed partial class AuthoritativeReceiptPrototypeTests
{
    private static string NewProofDirectory(string name)
    {
        var root = Environment.GetEnvironmentVariable("AUTH_RECEIPT_PROOF_OUT");
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root))
            throw new InvalidOperationException("An explicit owned prototype proof-output directory is required.");
        var directory = Path.Combine(root, name + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory); return directory;
    }
    private static void SaveProof(string directory, string name, object value) =>
        File.WriteAllBytes(Path.Combine(directory, name), JsonSerializer.SerializeToUtf8Bytes(value, MutationFingerprint.Json));
    private static Dictionary<string, string> ProofSources()
    {
        var source = Environment.GetEnvironmentVariable("AUTH_RECEIPT_SOURCE_ROOT");
        if (string.IsNullOrWhiteSpace(source) || !Path.IsPathFullyQualified(source))
            throw new InvalidOperationException("An explicit source root is required for the registered proof.");
        var selected = Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
            .Where(path => Path.GetExtension(path) is ".cs" or ".csproj" or ".ts" or ".mjs" or ".json")
            .Select(Path.GetFullPath).Order(StringComparer.Ordinal).ToList();
        selected.Add(Path.GetFullPath(Path.Combine(source, "../../src/LeviathanText.Core/Text/ThreeWayMerge.cs")));
        return selected.ToDictionary(path => path, HashFile, StringComparer.Ordinal);
    }
    private static void RestoreOwnedGeneratedSnapshot(string backup, string target)
    {
        // Caller-owned random fixture paths only; never an actual LocalStore or user database.
        foreach (var suffix in new[] { "-wal", "-shm" }) if (File.Exists(target + suffix)) File.Delete(target + suffix);
        File.Copy(backup, target, overwrite: true);
    }
    [Fact]
    public void FrozenFixtureHashMatchesReviewedIndependentOracle()
    {
        Assert.Equal("9b0d7a09d23b1b904163394a946b6bf514259fa5dcd608a1dccf8a59b21315b3",
            HashFile(Path.Combine(AppContext.BaseDirectory, "fixtures", "fingerprint-v1.json")));
    }
    [Fact]
    public async Task TwoRegisteredIndependentProcessesRaceOneKeyAndCommitExactlyOnceInCurrentHistory()
    {
        using var f = new Fixture(); var proof = NewProofDirectory("two-process-current-history"); var sources = ProofSources();
        var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? Environment.ProcessPath;
        Assert.NotNull(host); Assert.True(Path.IsPathFullyQualified(host)); Assert.True(File.Exists(host));
        Assert.Equal("dotnet", Path.GetFileNameWithoutExtension(host));
        var assembly = typeof(ReceiptStore).Assembly.Location;
        Assert.True(File.Exists(Path.ChangeExtension(assembly, ".runtimeconfig.json")));
        var request = Request("generated concurrent α");
        var requestPath = Path.Combine(f.DirectoryPath, "race-request.json");
        File.WriteAllBytes(requestPath, JsonSerializer.SerializeToUtf8Bytes(request, MutationFingerprint.Json));
        File.Copy(requestPath, Path.Combine(proof, "request.json"));
        f.Store.BackupGeneratedSnapshot(Path.Combine(proof, "initial-generated.sqlite"));
        var initialDatabaseHash = HashFile(f.Database);
        var flags = new[] { "LEVIATHANTEXT_RUN_FITTING", "LEVIATHANTEXT_RUN_CORPUS", "LEVIATHANTEXT_RUN_LOCKED", "LEVIATHAN_OLLAMA_LIVE" }
            .ToDictionary(name => name, Environment.GetEnvironmentVariable);
        Assert.All(flags, pair => Assert.Equal("0", pair.Value));
        var binaries = new Dictionary<string, string>
        {
            [host!] = HashFile(host!), [assembly] = HashFile(assembly),
            [typeof(AuthoritativeReceiptPrototypeTests).Assembly.Location] = HashFile(typeof(AuthoritativeReceiptPrototypeTests).Assembly.Location),
            [typeof(SqliteConnection).Assembly.Location] = HashFile(typeof(SqliteConnection).Assembly.Location),
        };
        foreach (var file in Directory.EnumerateFiles(AppContext.BaseDirectory, "*", SearchOption.TopDirectoryOnly)
            .Where(path => Path.GetExtension(path) == ".dll" || path.EndsWith(".deps.json", StringComparison.Ordinal) || path.EndsWith(".runtimeconfig.json", StringComparison.Ordinal)))
            binaries[file] = HashFile(file);
        binaries[typeof(object).Assembly.Location] = HashFile(typeof(object).Assembly.Location);
        var nativeName = OperatingSystem.IsWindows() ? "e_sqlite3.dll" : OperatingSystem.IsMacOS() ? "libe_sqlite3.dylib" : "libe_sqlite3.so";
        var native = Path.Combine(AppContext.BaseDirectory, "runtimes", RuntimeInformation.RuntimeIdentifier, "native", nativeName);
        Assert.True(File.Exists(native)); binaries[native] = HashFile(native);
        SaveProof(proof, "registration.json", new
        {
            protocol = "AUTH-RECEIPT-TWO-PROCESS-1", registeredUtc = DateTimeOffset.UtcNow,
            maximumOwnedChildren = 2, maximumChildWallSeconds = 30, readinessSeconds = 10, cleanupSecondsPerChild = 5,
            currentDatabaseHistoryOnly = true, modeledContinuityVerified = true, rollbackDetectionProven = false,
            requestSha256 = HashFile(requestPath), initialDatabaseHash, sourcePins = sources, binaryPins = binaries, flags,
        });
        var go = Path.Combine(f.DirectoryPath, "race.go"); var children = new List<Process>();
        var watches = new Dictionary<int, Stopwatch>(); var outputTasks = new Dictionary<int, Task<string>>();
        var errorTasks = new Dictionary<int, Task<string>>(); var cleanup = new List<object>(); var results = new List<AppendOutcome>();
        try
        {
            for (int index = 0; index < 2; index++)
            {
                var start = new ProcessStartInfo(host!) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
                foreach (var argument in new[] { assembly, "append", f.Database, NamespaceId, Actor.AccountId, "1", requestPath, go }) start.ArgumentList.Add(argument);
                var child = new Process { StartInfo = start }; Assert.True(child.Start()); children.Add(child);
                watches[child.Id] = Stopwatch.StartNew(); outputTasks[child.Id] = child.StandardOutput.ReadToEndAsync(); errorTasks[child.Id] = child.StandardError.ReadToEndAsync();
            }
            var ready = Stopwatch.StartNew();
            while (Directory.GetFiles(f.DirectoryPath, "race.go.ready.*").Length != 2)
            {
                Assert.True(ready.Elapsed < TimeSpan.FromSeconds(10), "Owned generated children did not reach the registered barrier.");
                Assert.All(children, process => Assert.False(process.HasExited)); await Task.Delay(10);
            }
            File.WriteAllText(go, "go");
            foreach (var child in children)
            {
                var remaining = TimeSpan.FromSeconds(30) - watches[child.Id].Elapsed;
                Assert.True(remaining > TimeSpan.Zero); using var cap = new CancellationTokenSource(remaining);
                await child.WaitForExitAsync(cap.Token);
                var output = await outputTasks[child.Id]; var error = await errorTasks[child.Id];
                Assert.True(Encoding.UTF8.GetByteCount(output) <= 262144); Assert.True(Encoding.UTF8.GetByteCount(error) <= 262144);
                File.WriteAllText(Path.Combine(proof, "child-" + child.Id + ".stdout.json"), output);
                File.WriteAllText(Path.Combine(proof, "child-" + child.Id + ".stderr.txt"), error);
                Assert.Equal(0, child.ExitCode);
                results.Add(JsonSerializer.Deserialize<AppendOutcome>(output, MutationFingerprint.Json)!);
            }
            Assert.Equal(2, results.Count); Assert.All(results, result => Assert.Equal("Committed", result.Code));
            Assert.Equal(results[0].Receipt, results[1].Receipt);
            var state = f.Store.InspectGeneratedState(request.ProjectId);
            Assert.Single(state.Project.Revisions); Assert.Equal(1, state.Receipts); Assert.Equal(2, state.Version);
            f.Store.BackupGeneratedSnapshot(Path.Combine(proof, "final-generated.sqlite"));
            Assert.All(sources, pair => Assert.Equal(pair.Value, HashFile(pair.Key)));
            Assert.All(binaries, pair => Assert.Equal(pair.Value, HashFile(pair.Key)));
            SaveProof(proof, "result.json", new
            {
                protocol = "AUTH-RECEIPT-TWO-PROCESS-RESULT-1", currentHistoryAtomicRacePassed = true,
                processCount = 2, sameReceipt = true, revisionCount = state.Project.Revisions.Count,
                state.Receipts, state.Version, resultRevisionId = results[0].Receipt!.ResultRevisionId,
                initialDatabaseHash, finalDatabaseHash = HashFile(f.Database), sourceClosureVerified = true,
                rollbackDetectionProven = false, indefiniteExactlyOnceClaimed = false,
            });
        }
        finally
        {
            foreach (var child in children)
            {
                bool killed = false;
                if (!child.HasExited)
                {
                    child.Kill(entireProcessTree: true); killed = true;
                    using var reserve = new CancellationTokenSource(TimeSpan.FromSeconds(5)); await child.WaitForExitAsync(reserve.Token);
                }
                cleanup.Add(new { pid = child.Id, exited = child.HasExited, exitCode = child.HasExited ? child.ExitCode : (int?)null, killed, elapsedSeconds = watches[child.Id].Elapsed.TotalSeconds });
                child.Dispose();
            }
            SaveProof(proof, "owned-process-cleanup.json", new { complete = cleanup.Count == 2 && children.Count == 2, owned = cleanup });
        }
    }
    [Fact]
    public void MarkedRestoreRequiresModeledContinuityAndDoesNotAuthorizeOldPacketReplay()
    {
        using var f = new Fixture(); var proof = NewProofDirectory("marked-restore-assumption"); var request = Request();
        var backup = Path.Combine(f.DirectoryPath, "before.sqlite"); f.Store.BackupGeneratedSnapshot(backup);
        var backupHash = HashFile(backup); Assert.Equal("Committed", f.Store.Append(Actor, request).Code);
        RestoreOwnedGeneratedSnapshot(backup, f.Database); Assert.Equal(backupHash, HashFile(backup)); Assert.Equal(backupHash, HashFile(f.Database));
        var marked = new ReceiptStore(f.Database, new(NamespaceId, false)); var before = StateFingerprint(marked);
        Assert.Equal("ContinuityUnverified", marked.Append(Actor, request).Code);
        var unknown = marked.Lookup(Actor, Query(request)); Assert.Equal("Unknown", unknown.Code); Assert.Equal("ContinuityUnverified", unknown.Reason);
        Assert.Equal(before, StateFingerprint(marked));
        var boundary = new ReceiptStore(f.Database, new(OtherNamespace, true));
        Assert.Equal("Denied", boundary.Append(Actor, request).Code); Assert.Equal("Denied", boundary.Lookup(Actor, Query(request)).Code);
        var fresh = Request("new explicit namespace intent") with { ExpectedOwner = new() { WorkspaceNamespace = OtherNamespace, AccountId = Actor.AccountId } };
        Assert.Equal("Committed", boundary.Append(Actor, fresh).Code);
        SaveProof(proof, "result.json", new
        {
            protocol = "AUTH-RECEIPT-MARKED-RESTORE-MODEL-1", modeledBoundaryBlocksOldPacket = true,
            backupSourceHashUnchanged = HashFile(backup) == backupHash, namespaceRotationIsApprovedProductionPolicy = false,
            externalContinuityAdmissionWasSupplied = true, rollbackDetectionProven = false,
        });
    }
    [Fact]
    public void UnmarkedFileRollbackDemonstratesUnresolvedSameNamespaceDuplicateRisk()
    {
        using var f = new Fixture(); var proof = NewProofDirectory("NEGATIVE-unmarked-rollback"); var sources = ProofSources();
        var request = Request("one user intent, two historical commits"); var backup = Path.Combine(f.DirectoryPath, "before.sqlite");
        f.Store.BackupGeneratedSnapshot(backup); var backupHash = HashFile(backup);
        SaveProof(proof, "registration.json", new
        {
            protocol = "AUTH-RECEIPT-UNMARKED-ROLLBACK-NEGATIVE-1", sourcePins = sources,
            backupSourceHash = backupHash, requestFingerprint = MutationFingerprint.Compute(request),
            expectedUnresolvedRisk = "Two historical acknowledgements can exist when the external continuity assumption stays stale after unmarked rollback.",
        });
        var first = f.Store.Append(Actor, request); Assert.Equal("Committed", first.Code);
        var firstStateHash = StateFingerprint(f.Store); SaveProof(proof, "first-ack.json", first);
        RestoreOwnedGeneratedSnapshot(backup, f.Database); Assert.Equal(backupHash, HashFile(backup)); Assert.Equal(backupHash, HashFile(f.Database));
        // Deliberately stale external continuity=true. The prototype must not pretend to detect this.
        var staleAssumption = new ReceiptStore(f.Database, new(NamespaceId, true));
        var missing = staleAssumption.Lookup(Actor, Query(request)); Assert.Equal("Unknown", missing.Code); Assert.Equal("NotObserved", missing.Reason);
        var second = staleAssumption.Append(Actor, request); Assert.Equal("Committed", second.Code);
        Assert.NotEqual(first.Receipt!.ResultRevisionId, second.Receipt!.ResultRevisionId);
        SaveProof(proof, "second-ack.json", second); Assert.All(sources, pair => Assert.Equal(pair.Value, HashFile(pair.Key)));
        var final = staleAssumption.InspectGeneratedState(request.ProjectId);
        SaveProof(proof, "UNRESOLVED-negative-result.json", new
        {
            protocol = "AUTH-RECEIPT-ROLLBACK-LIMITATION-1", classification = "UnresolvedUnsupportedRollbackRisk",
            historicalAcknowledgements = 2, distinctResultRevisionIds = new[] { first.Receipt.ResultRevisionId, second.Receipt.ResultRevisionId },
            sameOperationId = request.OperationId, sameRequestFingerprint = first.Receipt.RequestFingerprint == second.Receipt.RequestFingerprint,
            currentDatabaseRevisionCount = final.Project.Revisions.Count, currentDatabaseReceiptCount = final.Receipts,
            firstStateHash, finalStateHash = StateFingerprint(staleAssumption), missingLookupWasUnknown = true,
            externallySuppliedContinuityWasStale = true, rollbackDetectionProven = false,
            restorationIdempotencyAccepted = false, indefiniteExactlyOnceClaimed = false,
        });
        Assert.Equal(1, final.Receipts); Assert.Single(final.Project.Revisions);
    }
}
