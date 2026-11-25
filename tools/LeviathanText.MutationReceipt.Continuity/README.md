# Isolated Stage 2 receipt continuity proof

This prototype uses a separate, pre-provisioned SQLite reservation ledger to prevent a second publication when an old primary snapshot removes a receipt but the reservation ledger survives. It derives its primary store from the exact Stage 1 source; Stage 1 and the main application stay unchanged.

Only an authorized call that successfully commits a new reservation can publish a revision and receipt. A present reservation alone cannot resolve an uncertain result. If the reservation survives a primary failure or restore without a usable receipt, the operation stays unknown and cannot publish again. There is no automatic retry, reset or eviction. Both stores rolling back can still admit the same key again. Installation and workspace metadata bind the configured pair; an attacker or operator replacing both histories coherently is outside the proof.

Use generated local stores only. The commands below assume cached dependencies, a disposable output directory outside the source tree, and no overlapping measured run.

```sh
export LEVIATHANTEXT_RUN_FITTING=0 LEVIATHANTEXT_RUN_CORPUS=0
export LEVIATHANTEXT_RUN_LOCKED=0 LEVIATHAN_OLLAMA_LIVE=0
stage2="$PWD/tools/LeviathanText.MutationReceipt.Continuity"
out="$(mktemp -d)"
mkdir "$out/empty-feed" "$out/results"
python3 -I -B "$stage2/derive.py" "$out/ContinuityReceiptStore.cs"
testproj="$stage2/tests/LeviathanText.MutationReceipt.Continuity.Tests.csproj"
dotnet restore "$testproj" --source "$out/empty-feed" --artifacts-path "$out/build" -p:NuGetAudit=false
dotnet test "$testproj" -c Release --no-restore -m:1 \
  --artifacts-path "$out/build" -p:ContinuityGeneratedSource="$out/ContinuityReceiptStore.cs" \
  --filter 'FullyQualifiedName!~TrainingDiagnosticsCommandTests&FullyQualifiedName!~TrainingAlphabetTests&FullyQualifiedName!~LearnedLayoutIntegrationTests&FullyQualifiedName!~LayoutModelApiTests&FullyQualifiedName!~PatchLayoutModelTests&FullyQualifiedName!~LearnedLineDetectorTests&FullyQualifiedName~LeviathanText.MutationReceipt.Continuity.ContinuityTests.' \
  --logger 'trx;LogFileName=stage2.trx' --results-directory "$out/results"
```

The proof executable is a fixed generated fixture, not an operator command. Its bounded registered invocation includes an owned child that receives SIGKILL after the independent reservation commit and before primary publication. See the [scope](../../docs/tasks/authoritative-mutation-receipts-stage2-2026-11-10.md) and [results](../../docs/evaluation/authoritative-mutation-receipts-stage2-2026-11-10.md).
