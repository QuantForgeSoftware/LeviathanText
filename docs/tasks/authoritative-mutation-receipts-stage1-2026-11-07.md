# AUTH-RECOVERY-02 Stage1 — isolated current-history receipt experiment

Root approved this isolated experiment on November7UTC, not a production schema/API/client migration or restore-policy adoption. Main SchemaVersion9, LocalStore, API, TranscriptionService and LineEditor stay unchanged. No providers, credentials, models, labels, fitting or training. The prototype has its own disposable SQLite schema/files under an owned tool/test artifact scope. Its types/publication model are not a native-project compatibility claim.

## Scope and explicit limit

Prove bounded account-owned L1/L2 request fingerprints, positive receipt lookup and atomic project-revision/receipt publication **inside one current SQLite database history**. No automatic uncertain-packet replay is introduced. Receipt absence always means Unknown/NotObserved, never rollback or permission to redispatch. Capacity refuses fresh writes instead of evicting evidence or recycling IDs.

Root permits a modeled externally supplied continuity-admission gate for controlled restore scenarios. It is an assumption/input, **not verified rollback detection**. A supported future restore/receipt deletion would have to disable receipt-enabled writes until a separately reviewed non-rollback continuity/epoch/tombstone or explicit namespace-boundary activation exists. The experiment may model an operator namespace rotation that quarantines old-owner packets, but it must not adopt that global policy. Arbitrary unmarked file rollback with stale external continuity input remains impossible to detect from the rolled-back database alone.

Retain a negative adversarial demonstration: commit an operation, acknowledge it, restore an older same-namespace database without marking the boundary and leave the modeled continuity admission incorrectly true. A later same-ID/fingerprint append can commit a different revision in the new history. Record two historical acknowledgements/different result revision IDs as **unresolved risk**, not green restoration/idempotency proof. Never conceal this by checking only the final restored database's revision count. No distributed/indefinite exactly-once claim.

## Versioned effective DTO and ownership

`AppendOperationV1` has these required camelCase fields, no unknown or missing members:

| Field | Value |
| --- | --- |
|formatVersion|integer1|
|expectedOwner|object with required workspaceNamespace and accountId|
|operationId|canonical lower-case nonempty UUID D string|
|projectId|canonical `col-` identity, suffix1..63 ASCII `[A-Za-z0-9_.:-]`|
|lineId|canonical `ln-` identity, same suffix bounds|
|layer|exact `L1Diplomatic` or `L2Editorial`|
|text|exact submitted scalar-valid text; empty is valid|
|requestedParentRevisionId|explicit null or canonical `rev-` identity; required even when null|
|merge|JSON boolean; required even when false|

The effective owner is derived from a fresh persisted account admission plus explicit operator WorkspaceNamespace. The request's expectedOwner is only an equality precondition, never an actor selector. Require mode `account`, an existing enabled account, matching current credential-generation admission, exact namespace/account equality and current target project access. Local/bootstrap/missing namespace/unknown persisted account remain blocked. `usr-local` and `usr-bootstrap` cannot become persisted receipt owners. Names, API-key hashes, paths and sessions never identify durable ownership. The prototype models credential-generation equality as an integer admission marker; it is not actual authentication middleware.

Namespace is canonical lower-case nonempty UUID D. Account ID is1..128 ASCII `[A-Za-z0-9_.:-]`, excluding reserved local/bootstrap aliases. Current generated persisted `usr-<12hex>` values fit; legacy/custom production IDs outside the new contract remain a future compatibility gate, not silently normalized or reassigned.

Lookup has the same expectedOwner/target/layer/operationId plus exact lower-case64-hex requestFingerprint. It rechecks current read access, including after role downgrade. It never reveals another owner's operation existence or submitted text through a global lookup. Write/replayed POST requires current write access even if a receipt exists; Reader may positively look up an owned receipt while membership/current credential remain valid.

## Exact fingerprint encoding — freeze before implementation

SHA256 over this deterministic **binary** sequence; output lower-case64-hex. JSON property order/escaping is not part of this sequence. No trimming, normalization, case folding or newline replacement.

1. ASCII domain bytes `LT-AUTH-REVISION-1` followed by a single zero byte.
2. workspaceNamespace as LP32BE UTF8.
3. effective accountId as LP32BE UTF8.
4. operationId as LP32BE UTF8.
5. projectId as LP32BE UTF8.
6. lineId as LP32BE UTF8.
7. one layer byte:01 for L1Diplomatic,02 for L2Editorial.
8. one parent presence byte:00 for explicit null;01 followed by LP32BE UTF8 requestedParentRevisionId otherwise.
9. one merge byte:00 false,01 true.
10. exact submitted text as LP32BE strict UTF8.

LP32BE means an unsigned32-bit **byte length** in network order followed by exactly that many UTF8 bytes, with no terminator. All strings must be Unicode scalar-valid before encoding. Reject lone high/low UTF16 surrogates; .NET replacement fallback and TextEncoder's implicit repair cannot define the fingerprint. Supplementary scalars, combining marks, embeddedNUL, quote/backslash/tab, LF/CRLF and trailing whitespace remain exact. Namespace/identity fields are validated ASCII forms; their casing is not repaired.

Requested and effective result identities stay separate: request fingerprint binds submitted text/parent/merge. A successful merge can result in different text/current parent, recorded separately with result revision ID, result parent, exact result text SHA256, result project version and merged flag. Result text SHA256 is simply strict UTF8 result bytes, explicitly distinct from the domain-separated request fingerprint.

## Fixed bounds and retention

- Request/result text each at most65,536 UTF8 bytes and32,768 Unicode scalars. A first UTF16 length bound prevents large unnecessary encodings; strict UTF8/count validation follows.
- Encoded fingerprint input at most70,000bytes; effective JSON operation body at most262,144bytes at its future untrusted decoder boundary.
- Serialized positive receipt at most98,304 UTF8bytes.
- At most4,096 receipts and67,108,864 summed serialized receipt payload bytes in the isolated store. Admission/count/bytes check is in the same immediate write transaction as publication. Tests may inject smaller fixed quotas to exercise the boundary; they do not change production defaults.
- Prototype project document at most2MiB and4,096 revisions. No new project creation, image/provider work, source text IO or waits inside the publication transaction.
- No time expiry, auto-GC, eviction or ID reclamation in Stage1. Positive matching receipts remain readable at capacity; new distinct operations refuse. Receipt payload/count bounds do not establish a physical SQLite/WAL file/RSS bound; those remain separate resource/retention gates.

The bounded experiment therefore can eventually stop accepting new operations. It cannot solve indefinite availability/retention by dropping receipts. Any later compaction or epoch/tombstone design needs independent review before production adoption.

## Positive receipt and failure vocabulary

Committed positive receipt fields: formatVersion1/statusCommitted, workspaceNamespace/accountId/operationId/projectId/lineId/layer, requestFingerprint, resultRevisionId/resultParentRevisionId, resultText/resultTextSha256, resultProjectVersion, merged and committedAtUtc. Fixed bounded identity/diagnostic data only; no credentials, key hashes, authorization values, source paths or arbitrary exception strings. Existing receipt returns exactly its original stored result even when a later edit changed the current line.

Lookup outcomes:

- `Committed`: exact owner/target/fingerprint and retained committed result evidence match. This proves that operation's older commit in this history, not permission to overwrite a later line.
- `Unknown` with fixed reason `NotObserved`, `EvidenceUnavailable` or `ContinuityUnverified`: no settlement/replay authority. Missing result revision after a legacy rewrite cannot remain a trustworthy positive receipt.
- `Conflict` for same owned operation key with bound payload/target mismatch; no mutation.
- `Denied` for missing/stale/incorrect owner, credential-generation or current access. Do not disclose another owner's receipt existence.

Append outcomes additionally include fixed `InvalidRequest`, `RevisionConflict`, `CapacityExceeded`, `ContinuityUnverified`, `StorageBusy`, `StorageFailure` and `OutcomeUnknown`. Only a positively retained committed receipt settles a lost acknowledgement. A caught exception, cancellation, missing row or current text match is not rollback evidence. Definitive precommit refusal is returned synchronously without a committed receipt; if its response is lost, subsequent absence remains Unknown.

## Atomic candidate seam

Use an immediate SQLite write transaction, then current persisted account/credential/role/membership checks. Read receipt uniqueness key `(workspace_namespace,account_id,operation_id)` before pure revision preparation. Exact matching receipt returns the original result after current write access and target evidence checks; mismatch conflicts. Missing receipt permits a *new admitted current-history experiment operation* only under the modeled continuity gate, not reuse of an uncertain client packet.

Pure revision preparation receives the current project/line history and exact requested parent. Unlike the legacy no-parent overload, explicit null expects no existing line/layer revision. Nonmerge requires current parent equality. Merge requires a retained ancestor in the same line/layer; non-overlapping edits may use the current pure ThreeWayMerge implementation, overlapping edits refuse. No mutation or provider call occurs in preparation. Serialize the updated modeled project document, enforce bounds, publish project JSON/version and receipt in **one** transaction, then commit. Same-key concurrent processes serialize and observe one result; a uniqueness violation is never retried as a new operation.

The prototype does not wrap self-committing TranscriptionService calls in an unrelated outer transaction. Main migration/newer-binary refusal, old-schema/backup/restore/worker/client integration remain unimplemented and must stay open.

## Generated proof registration

After root's contract review, use owned disposable files and exact source/runtime/input/binary SHA receipts. No main solution build. Prototype/test outputs must use isolated artifact paths; coordinate the build with root's quiet window. All fitting/corpus/locked/live flags0. Any C# xUnit invocation uses the audited six excluded classes plus an explicit prototype-class allowlist; no ML project is invoked.

Register finite concurrency proof: two independent owned child processes, at most30seconds each, generated same-key requests and one owned database; wait/reap both and retain process exit/output/result hashes. No unbounded stress or user stores. Fault injection covers precommit stages, commit acknowledgement loss, cancellation boundaries, mismatched request/target/owner, current access revocation before transaction, role downgrade/read-only lookup, stale-parent merge, capacity, SQLite contention and unknown/in-flight lookup. Retain the unmarked-rollback adversarial result as a negative scope limitation.

Inputs/vectors freeze in `tools/LeviathanText.MutationReceipt.Prototype/fixtures/fingerprint-v1.json`; independent language/reference implementations must reproduce exact encoded bytes/hash or reject the declared invalid scalar input. No vector is produced by normalizing the implementation's output. Independent review remains required before any production adoption.
