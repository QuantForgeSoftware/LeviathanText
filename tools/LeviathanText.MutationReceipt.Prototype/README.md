# Isolated mutation-receipt current-history prototype

This tool is an experiment for AUTH-RECOVERY-02 Stage1, **not production storage or an API**. It uses its own `user_version=7001` marker and modeled project JSON, never main SchemaVersion9, LocalStore, NativeProject publication or LineEditor. A main-schema database is refused before initialization/migration. No automatic replay, retention eviction, account reassignment, model/provider call or training is implemented.

Read the frozen [Stage1 contract](../../docs/tasks/authoritative-mutation-receipts-stage1-2026-11-07.md) and [results/handoff](../../docs/evaluation/authoritative-mutation-receipts-stage1-2026-11-07.md) before invoking anything. Operators should use only fresh owned disposable fixtures. The CLI's continuity=true value is a **modeled assumption**, not restoration or rollback detection.

## What is implemented

- Required version1 effective DTO with expectedOwner as equality precondition; server-admission actor/mode and persisted account/credential-generation/role/membership checks remain separate. No display-name or credential-hash ownership.
- Deterministic domain-separated LP32BE strictUTF8 request fingerprint, with no normalization/trim/repair. Exact C#/TypeScript encoding vectors include Greek NFC/NFD, supplementary scalars, controls and explicit parent/merge. TypeScript validates own plain descriptors and explicit layer values, not inherited enum-key lookups.
- Immediate SQLite revision/project JSON plus positive receipt transaction, unique namespace/account/operation key, exact duplicate result lookup and atomic payload/count quota. Pure bounded three-way merge helper is source-linked explicitly from existing Core; no main project/ML build reference.
- Bounded positive read-only lookup after current access checks. Missing/in-flight/evidence-lost/continuity-unverified remains Unknown. Reader downgrade permits lookup while POST requires write authority. Later text cannot replace the original receipt result.
- Controlled fault hooks, lost-acknowledgement proof, actual SQLite-full/contention checks, two owned registered child processes, and retained unsupported-rollback limitation evidence.

**Unresolved:** true non-rollback continuity/epoch/tombstones, production migration/old-binary/backup/worker compatibility, real API credential admission, actual NativeProject transaction refactor, client pending-operation integration and physical SQLite/WAL/RSS/retention behavior. No indefinite/distributed exactly-once claim.

## Current-history boundary is essential

The experiment's `ContinuityAdmission.Verified` is trusted test input. A marked restore can model disabling writes, and an explicit modeled namespace change can reject an old packet. Neither is an adopted production restore policy or an automatic detector.

The adversarial unmarked restore test deliberately retains stale continuity=true: the **same operation/fingerprint receives two historical positive receipts with different result revision IDs**, even though the final database has just one revision/receipt. This unresolved result is retained separately and must not be erased by an aggregate test-pass count. Missing lookup still returns Unknown; it never proves rollback or authorizes replay. Stage1 does not cure this risk.

## Verification and bounded invocation

TypeScript can run using this installed Node22 native type stripping:

```sh
node --test tools/LeviathanText.MutationReceipt.Prototype/tests/fingerprint-v1.test.mjs
```

C# uses an isolated artifact directory and cached existing packages. Set all four flags0, keep the six audited fitting exclusions and explicitly allow only this prototype test class. No main solution build and no ML test selection. Coordinate a quiet window with the task owner before compiling/running alongside inference or resource measurements.

```sh
export LEVIATHANTEXT_RUN_FITTING=0 LEVIATHANTEXT_RUN_CORPUS=0
export LEVIATHANTEXT_RUN_LOCKED=0 LEVIATHAN_OLLAMA_LIVE=0
export AUTH_RECEIPT_PROOF_OUT=/absolute/owned/fresh-proof-parent
export AUTH_RECEIPT_SOURCE_ROOT=/absolute/checkout/tools/LeviathanText.MutationReceipt.Prototype

# Build with --artifacts-path /absolute/owned/isolated-build-directory.
# Initial restore uses an explicitly empty local --source directory and --ignore-failed-sources;
# cached packages must already exist. Missing packages fail rather than fetching a new source.

dotnet test tools/LeviathanText.MutationReceipt.Prototype/tests/LeviathanText.MutationReceipt.Prototype.Tests.csproj \
  -c Release --no-build --no-restore -m:1 \
  --artifacts-path /absolute/owned/isolated-build-directory \
  --filter 'FullyQualifiedName!~TrainingDiagnosticsCommandTests&FullyQualifiedName!~TrainingAlphabetTests&FullyQualifiedName!~LearnedLayoutIntegrationTests&FullyQualifiedName!~LayoutModelApiTests&FullyQualifiedName!~PatchLayoutModelTests&FullyQualifiedName!~LearnedLineDetectorTests&FullyQualifiedName~LeviathanText.MutationReceipt.Prototype.Tests.AuthoritativeReceiptPrototypeTests.' \
  --logger 'trx;LogFileName=receipt-stage1.trx' --results-directory /absolute/owned/fresh-results
```

The two-process test freezes actual source, host/managed/native-runtime binaries, input bytes and initial generated DB hashes before launching exactly two children. They wait at an owned readiness barrier; each has30seconds total and5seconds cleanup. Both must be reaped. Do not confuse this registered generated experiment with a general hostile-process sandbox or physical resource benchmark.

Fixtures are generated text/data only. Main schema, native backup formats, geometry, transcriptions and specialist decisions are untouched by this tool. No provider credentials or original mutable LM Studio logs are needed.
