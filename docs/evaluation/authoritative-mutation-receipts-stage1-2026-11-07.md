# AUTH-RECOVERY-02 Stage1 — current-history experiment

The isolated prototype demonstrates atomic project/revision+receipt publication and bounded positive receipt lookup **within one current SQLite history**. It does not implement production recovery. Main SchemaVersion9/API/LocalStore/LineEditor were not edited by this instance, and no model/provider, credential, source-label, fitting or training workflow was used. [Frozen Stage1 contract](../tasks/authoritative-mutation-receipts-stage1-2026-11-07.md), [tool README](../../tools/LeviathanText.MutationReceipt.Prototype/README.md).

## Concrete implementation

Owned files are under `tools/LeviathanText.MutationReceipt.Prototype/`. The tool uses a distinct schema marker7001 and its own modeled project document. The pure existing Core ThreeWayMerge source is explicitly linked; no main project or ML dependency is built. Package graph is the existing Microsoft.Data.Sqlite/Core10.0.13 and SQLitePCLRaw2.1.13 components. Cached packages restored from an explicitly empty local feed; no new remote source was used.

A required version1 effective DTO binds canonical expected namespace/account, operation UUID, project/line, L1/L2, exact scalar-valid text, explicit nullable requested parent and merge flag. ExpectedOwner only checks equality with the modeled server actor; it cannot select another owner. Current persisted account, credential-generation, role and membership checks occur inside the immediate write/read transaction. Local/bootstrap/unknown-owner paths do not acquire durable authority. Actual API authentication middleware is not represented by the trusted `AdmittedActor` fixture and remains an integration gate.

The deterministic binary SHA256 format is domain-separated strict UTF8 with LP32BE byte lengths, layer/presence/merge bytes and no normalization. The16valid/7invalid input fixture was frozen before implementation at SHA256 `9b0d7a09d23b1b904163394a946b6bf514259fa5dcd608a1dccf8a59b21315b3`. C#/TypeScript reproduce every golden encoded byte/hash or reject the malformed input. Root independently recomputed the vectors from the written specification in JS; another independent reviewer recomputed them in Python without relying on either implementation. Those independent receipts are retained separately.

The store reads the unique namespace/account/operation key under an immediate SQLite transaction. Exact matching committed receipt returns its original result, even when the current line later changed. A bound-field mismatch conflicts; stale expected owner/current access denies without mutation. New candidate revision, modeled project JSON/version and positive receipt commit in the **same transaction**. Failed precommit publication creates neither record; an acknowledgement lost after commit is resolved only by a later positive owned lookup. Lookup absence/in-flight/evidence loss remains Unknown.

The fixed payload/count limits and no-eviction policy are those of the frozen contract. At capacity a new operation refuses; older matching receipts remain observable. Bounds concern receipt payload/count and modeled project document, not full physical SQLite/WAL/backup/RSS behavior. No silent compaction, ID reclamation or indefinite availability is claimed.

## Verification

- Initial isolated functional selection:55C#controls passed after cache-only builds. An initial sandbox VSTest IPC permission refusal aborted before tests and is retained; the authorized native invocation succeeded. Successful isolated builds report0warnings/0errors; the initial restore's macOS CSSM diagnostic remains in its log and is not a behavioral regression.
- Static review added final-line-terminator identity controls. Actual old .NET code failed the targeted regression (1executed/1failed: no exception on an invalid terminal-LF identity). Only the prototype account/entity regex anchors changed from `^...$` to absolute `\A...\z`. The TypeScript non-multiline regex already rejected LF/CR/U+2028/U+2029; its added boundary test passed before any code change, and TS source stayed unchanged. Do not present a nonexistent TS failure.
- Final isolated C# selection: **56passed/0failed/0skipped**, duration about2seconds, including the new boundary and registered process/rollback tests. Exact TRX is `functional-v4/functional-v4.trx`; the old55pass snapshot, before-failure TRX and all earlier observations remain retained.
- TypeScript26baseline controls and its separate additional line-terminator boundary control passed. They cover exact vectors/scalars/byte limits, unknown/missing fields, accessor refusal, inherited enum names and exact Unicode/newline/whitespace distinctions. No combined27test rerun is asserted by this author after the boundary addition; the independent reviewer may rerun it.

Every C# test invocation set fitting/corpus/locked/live flags0, retained all six audited fitting-class exclusions and selected only `LeviathanText.MutationReceipt.Prototype.Tests.AuthoritativeReceiptPrototypeTests.`. Outputs are under a separate `--artifacts-path`; no main solution/shared output build. No training test was invoked.

## Actual bounded process proof

The final registered proof uses **two independent owned processes**, each capped30seconds with5seconds cleanup, and a shared generated SQLite database/request. Before dispatch it pins the source inputs, compiled prototype/test/native SQLite/runtime components, request bytes and initial database. Both children reach the readiness barrier, race the same owned operation and return identical positive receipts. Final state is exactly **1revision /1receipt /project version2**; both child processes exit0 and are reaped. The source/runtime hashes recheck after the proof. This is single-history serialization evidence, not a throughput or general exactly-once claim.

Precommit faults after project publication, after receipt insertion and before commit preserve the original logical document/receipt state; cancelled-before-commit cases remain Unknown to an uncertain client. Commit-then-lost-ack resolves through the positive receipt. In-flight lookup can be Unknown while the writer later commits. Actual SQLite contention refuses without publication, and a max-page-count SQLite-full failure leaves no committed operation. Role downgrade/read-only lookup, revocation/current credential generation, same-name/different-account ownership, bound-field conflicts, later text and stale-parent merge are also covered.

## Retained unresolved restoration result

The **unmarked rollback adversarial experiment deliberately demonstrates an unresolved limitation**. It commits and acknowledges an operation, replaces the generated DB with an older same-namespace snapshot and incorrectly retains the external continuity=true assumption. Lookup is Unknown/NotObserved, but a caller can then resubmit the same ID/fingerprint and obtain a **second historical positive receipt with a different result revision ID**. The final DB contains only one revision/receipt; examining that final count alone would hide the two-history duplicate.

The artifact is `UNRESOLVED-negative-result.json`, classified `UnresolvedUnsupportedRollbackRisk`, with historicalAcknowledgements2, sameRequestFingerprinttrue, different result IDs, rollbackDetectionProvenfalse and restorationIdempotencyAcceptedfalse. Its first/second acknowledgement and source hashes remain retained. Aggregate56passing test assertions mean this limitation was observed as specified, **not** that restoration passed.

A marked-boundary test models disabling receipt-enabled writes and keeps lookup Unknown; a separately supplied namespace-boundary activation rejects the old packet. This only exercises supplied trusted test inputs. It does not detect arbitrary file rollback, adopt namespace rotation as production policy, guarantee proper operator actions or close backup/retention gates. Durable external non-rollback epoch/tombstones and integration remain future decisions.

## Evidence and remaining gates

Private artifact root: `.artifacts/overnight-2026-11-07/receipt-stage1/`:

- `source-pins-v1.json` plus `source-snapshot-v1/`: historical55-control source state before the additional ASCII regression.
- `source-pins-v2.json`: final prototype/code/test fixture pins; manifest SHA256 `da30d0ed60b4bc1f93a4b369f25b9327864481d8e14c17aa71d7e27a0064625b`.
- `identity-before-v1/`, `functional-v4/`, build/IPC/Node boundary logs and `lab-result-v1.json`.
- `process-proofs-v2/`: final two-process registration/result/cleanup with generated input/DB snapshots, marked-boundary model and separate unresolved negative rollback proof. Prior `process-proofs-v1` remains historical.

Root owns independent final source review and shared plan changes. Stage1 does not implement schema migration, old binary/backup restore/worker compatibility, real authorized NativeProject transaction integration, stable non-rollback receipt retention, new API endpoints or client request-ID/reconciliation flows. Those gates remain open. Existing operation-less uncertain packets cannot be retroactively fingerprinted as safe replay; current manual annotation/L2/AI/geometry/order recovery gaps are not closed by this text-only prototype.

## Independent final review

[Independent source and evidence review](authoritative-mutation-receipts-stage1-independent-review-2026-11-07.md) found no blocker within this explicitly isolated current-history scope. It independently reran56C#controls/0skip from the existing isolated DLL,27Node controls, and separately recomputed16valid/7invalid encoding vectors in Python. The reviewer inspected both owned-process cleanup and the retained two-history rollback negative. Its binding is `.artifacts/overnight-2026-11-07/receipt-stage1-independent-review/review-receipt-v1.json`. Production/restoration gates above remain open.
