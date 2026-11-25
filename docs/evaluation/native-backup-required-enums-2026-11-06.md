# Required core enum restore admission — November 6

**Implemented and verified bounded restore admission.** Four checksum-valid forced restores previously replaced healthy DB/cache bytes with undefined required enum values; all four now refuse. The original prospective policy is retained as `registered-policy.md`.

NativeJson's existing strict converter rejects numeric JSON tokens and numeric strings, including known 0 and unknown 999 values. A local direct parsing probe confirms that comma-separated names on these non-Flags enums can nevertheless deserialize to undefined underlying values: `l1Diplomatic, l2Editorial`→Layer 3; `morphologicalAnnotation, added`→AnnotationKind 23; `lineSplit, regionOrientation`→GeometryEditKind 13; `correct, dispute`→ReviewOutcome 3. Defined-name composites also load and must remain preserved. No global parser/converter change is proposed.

Registered invariant: during restore admission only, require `Enum.IsDefined` on exactly four declared required core fields: `TextRevision.Layer`, `Annotation.Kind`, `GeometryEdit.Kind`, `ReviewDecision.Outcome`. Do not extend this to optional metadata/material/direction fields, impose geometry/range/graph rules, normalize source encodings or change historical migration policy. Preserve every previously accepted defined value/encoding, including defined composites. Existing numeric refusals remain unchanged; no new numeric format is introduced.

Before editing, four checksum-valid forced restores must demonstrate actual healthy database/cache replacement using the undefined composites. Positive controls must preserve exact source/restored bytes for all four defined composites in both current and genuine v7 minimum stores. The candidate will add only these field guards and a small shared helper to the restore-specific required-value validator. Global NativeJson and LocalStore source remain unchanged.

Evidence is retained under `.artifacts/experiments/native-verify-enums-v1/`, separate from the immutable earlier required-value correction. No training/fitting/model/provider call, source-label acceptance, commit or push is authorized by this registration. Root owns independent review and the final integrated gate; no new implementation expansion after 21:40 UTC.


## Actual before/after results

The native direct probe executes 24 cases: sixteen numeric-token/numeric-string forms already refuse with JsonException; four defined name-composites load as declared value 1; four undefined name-composites load as 3/23/13/3. After the restore-specific fix, global forensic parsing still accepts the same undefined composites, demonstrated by the unchanged direct-load assertions in every refused restore case. No broader parser policy was silently introduced.

Before the guard, the new twelve-case actual CLI selection reports 4 malformed forced-restore failures and 8 healthy controls. Every malformed case returned exit 0 and changed both the healthy destination database and colliding cache hashes; `actual-before-overwrites.json` retains the four actual observations. These are successful destructive publications, not checksum-tampering or sentinel-only preflight failures.

The final focused selection passes **47/47**: twelve new cases plus 35 prior backup/restore/null-container/required-value controls. All four malformed restores now return 1 and retain exact source DB, backup manifest, healthy target DB, colliding image cache, unrelated cache and cache-count bytes, with no leftover restore staging directory. All eight defined-composite controls preserve source and restored DB bytes, exact raw JSON encoding and store schema for current 9 and genuine minimal v7 snapshots. No verification/publication migration or normalization occurs.

The source change is exactly four `RequireDefined` calls and one small generic `Enum.IsDefined` helper inside `NativeBackupRequiredValues`. No LocalStore, global NativeJson/ContractJson, enum definition, Worker or schema changed. The earlier required-value phase's five source/test/report files are retained immutably against its original closure hashes in `prior-required-value-source-v1/`, with an explicit map; its original manifest and before/after results remain unchanged.

All invocations force fitting/corpus/locked/live-provider flags to 0 and select inspected generated CLI cases with the audited six-class exclusions. Builds have no warnings/errors; tests have no failures/skips after correction. The initial sandbox console launch stalled before producing obj/output; it was stopped by its exact owned PID and replaced by a native 90-second bounded process, retained separately. All owned probe/test processes exited. No model/provider/LM Studio, fitting, training, source-label acceptance, commit or push occurred.

Keep the broader NATIVE-VERIFY-03 graph/ancestry/range/attachment/geometry, optional metadata policy, forensic-intake and additional genuine historical-schema qualification open. This slice closes the demonstrated required closed-vocabulary overwrite paths. Root owns independent review and the subsequent integrated no-fitting engineering gate.
