# Local engineering continuation — November 24, 2026

This session continued the open items in `todo.md` without training, provider calls, corpus access, scholarly adjudication, external contact, commits or pushes. The existing dirty checkout and historical failed evidence were preserved.

## Baseline

- Audited backend engineering gate: **3,640 passed**, zero failures. The script's selected suites do not discover the eighteen intentionally excluded fitting cases.
- Frontend: **1,025/1,025** Chrome Headless tests passed.
- `git diff --check` passed before the session changes.

Receipts: `.artifacts/engineering-2026-11-24-baseline/`.

## NATIVE-VERIFY-03d — geometry-history target ownership

`LocalStore.VerifyBackupDatabase` already refused uniquely foreign line/region/frame references on current geometry, fragments, retractions and revision links. It did not check the optional line or region target carried by a surface-scoped `GeometryEdit`.

The new read-only guard refuses a geometry edit whose present target is uniquely claimed by another surface. It preserves:

- local targets and local precedence when the same legacy ID is also present elsewhere;
- deleted targets absent from the current inventory;
- unresolved targets;
- ambiguous duplicate target identities;
- all existing forensic deserialization and historical-schema behavior.

Before the guard, the new Infrastructure theory reproduced **4/11** malformed admissions. Two representative malformed cases were also exercised through the actual CLI `restore --force` publication path: both returned exit 0 and replaced the healthy destination database and colliding image-cache bytes. After the guard, all **11 Infrastructure + 9 CLI** controls pass; refusals preserve exact source, manifest, healthy destination, cache and staging state.

Receipts: `.artifacts/native-geometry-edit-2026-11-24/`.

Files:

- `src/LeviathanText.Infrastructure/LocalStore.cs`
- `tests/LeviathanText.Infrastructure.Tests/BackupGeometryEditReferenceTests.cs`
- `tests/LeviathanText.Cli.Tests/RestoreGeometryEditReferenceCommandTests.cs`

This closes only the demonstrated foreign geometry-history target overwrite path. It does not certify every native graph link, range, geometry value or historical schema.

## NATIVE-VERIFY-03e–03j — review targets and conditional annotation values

Three further restore-only admission gaps were reproduced before repair:

- a surface-scoped `ReviewDecision` could name a line uniquely owned by another surface, even when its revision token resolved to that same foreign line;
- `Lost` + `Estimated` annotations could omit the conditionally required `EstimatedScalarCount`;
- a complete, nonempty, uniquely resolved local abbreviation expansion could point to an L0/L1 revision instead of L2;
- that same complete local expansion could carry text different from its exact linked scalar slice;
- `AlternativeReading` annotations could omit the alternative payload;
- correction sequences could carry a negative index or an index without a group.

The review-target guard compares surface occurrences, preserving local precedence, duplicate surface IDs, deleted/unresolved lines and ambiguous legacy ownership. Before it, **4/11 Infrastructure** cases were admitted and **4/10 checksum-valid CLI** cases returned exit 0 and replaced the healthy destination database/cache. The conditional-count guard refuses only the missing estimated count; zero, `Known`, `Unknown`, omitted extent and unrelated kinds remain accepted. The expansion-layer guard applies only to nonempty, complete, uniquely resolved local links; empty, incomplete, unresolved, ambiguous, foreign-sparse and unrelated-kind evidence remains compatible.

The expansion-text guard compares the exact ordinal Unicode scalar slice only for those same complete nonempty local links. Before it, **3/13 Infrastructure** and **3/27 CLI** mismatch/null/empty-text cases were admitted and published. Exact NFD/astral text remains accepted. The alternative-reading guard refuses null/omitted text only, preserving empty and whitespace legacy evidence. The sequence guard refuses negative indices and present indices with a null group, while preserving zero, `int.MaxValue`, group-without-index, absent `OrderBasis` and `Inferred` evidence. Before repair, the alternative/sequence theories reproduced **1/12 Infrastructure + 1/12 CLI** and **2/12 Infrastructure + 2/12 CLI** destructive admissions respectively.

After repair, **102 focused Infrastructure** and **90 focused CLI** controls pass, including all prior geometry/review/expansion compatibility cases. Refusals preserve exact source database, manifest, destination database, cache bytes and staging cleanup. Global forensic deserialization is unchanged.

Files:

- `src/LeviathanText.Infrastructure/LocalStore.cs`
- `src/LeviathanText.Infrastructure/NativeBackupRequiredValues.cs`
- `tests/LeviathanText.Infrastructure.Tests/BackupReviewLineReferenceTests.cs`
- `tests/LeviathanText.Cli.Tests/RestoreReviewLineReferenceCommandTests.cs`
- `tests/LeviathanText.Infrastructure.Tests/BackupNativeRequiredValueTests.cs`
- `tests/LeviathanText.Cli.Tests/RestoreNativeRequiredValueCommandTests.cs`
- `tests/LeviathanText.Infrastructure.Tests/BackupExpansionLayerTests.cs`
- `tests/LeviathanText.Cli.Tests/RestoreExpansionScalarRangeCommandTests.cs`

These are narrow admission repairs, not full native graph, range, geometry or historical-schema certification.

A broader guard rejecting every revision whose `ScopeId` is uniquely owned by another surface was reviewed but **not adopted**. It would break six deliberately preserved forced-restore compatibility cases: foreign same-shape parent tokens, ambiguous cross-surface parent/child evidence, foreign same-scope L2 review tokens, local-line/foreign-revision tokens, and differently owned annotation-anchor lines. General foreign-scoped rows remain visible through the existing `dangling-revision-scope` audit finding.

## NATIVE-VERIFY-03k — correction review token presence

`ReviewOutcome.Correct` normally creates a corrected revision and records its token, but restore admission checked only that a present `CorrectedRevisionId` had the right kind. A checksum-valid backup could therefore carry a `Correct` decision with a null or omitted token, pass verification and replace a healthy destination database/cache under `restore --force`.

Before repair, the new controls reproduced **2 Infrastructure admissions** and **2 actual destructive CLI overwrites**. The new guard refuses only `Correct` with a null corrected-revision token; it keeps the existing kind check for present tokens and performs no target resolution, deduplication, scope comparison or layer/parent policy. Accept and Dispute without tokens, Dispute with a same-scope token, and Correct with unresolved, ambiguously duplicated, local-precedence or otherwise historically compatible present targets remain unchanged.

After repair, **8 focused Infrastructure + 7 focused CLI** controls pass, including exact preservation of source database/image, manifest, destination database, colliding cache, unrelated cache and staging cleanup. Broader review/required-value controls pass **86 Infrastructure + 61 CLI**. The existing defined-composite/genuine-v7 enum fixture now carries the required token while retaining its comma-name payload and byte-exact non-migrating purpose; all **12** enum controls pass. The full audited C# engineering gate passes **3,740/3,740**.

Receipts: `.artifacts/native-review-correction-token-2026-11-24/` and `.artifacts/engineering-2026-11-24-native-review-token-v2/`.

Files:

- `src/LeviathanText.Infrastructure/NativeBackupRequiredValues.cs`
- `tests/LeviathanText.Infrastructure.Tests/BackupNativeRequiredValueTests.cs`
- `tests/LeviathanText.Cli.Tests/RestoreNativeRequiredValueCommandTests.cs`
- `tests/LeviathanText.Cli.Tests/RestoreNativeRequiredEnumCommandTests.cs`

This closes only the demonstrated missing-token admission path. It does not certify correction text, revision ancestry, target uniqueness or the broader native graph.

## NATIVE-VERIFY-03l — defined native confidence scales

Revision-level and per-grapheme `Confidence` values carried a closed `ConfidenceScale`, but restore admission validated only confidence ranges. The shared JSON converter accepts comma-separated enum names on non-Flags enums, so `"calibrated, annotatorUncertainty"` deserialized to undefined scale value `3` and could pass verification with an otherwise valid confidence value.

Before repair, the new controls reproduced **2 Infrastructure admissions** and **2 actual checksum-valid forced-restore overwrites**. The new guard checks `Enum.IsDefined` only for non-`None` confidence scales at both locations. It leaves `Confidence.None`, all three singular scales, defined comma-name composites, numeric/unknown-name parser refusals, scalar-range behavior, global forensic loading and all optional enum policies unchanged.

After repair, **14 focused Infrastructure + 6 focused CLI** controls pass. Broader required-value/validation controls pass **108 Infrastructure**, and the full enum restore class passes **18 CLI**. Positive controls preserve exact raw comma-name JSON and database bytes in both current and genuine v7 stores; refusals preserve source database/image, manifest, healthy destination, colliding/unrelated cache and staging cleanup. The full audited C# engineering gate passes **3,760/3,760**.

Receipts: `.artifacts/native-confidence-scale-2026-11-24/` and `.artifacts/engineering-2026-11-24-native-confidence-v1/`.

Files:

- `src/LeviathanText.Infrastructure/NativeBackupRequiredValues.cs`
- `tests/LeviathanText.Infrastructure.Tests/BackupNativeRequiredValueTests.cs`
- `tests/LeviathanText.Cli.Tests/RestoreNativeRequiredEnumCommandTests.cs`

This closes only the demonstrated undefined-scale admission path. It does not change confidence calibration, coverage, value-range or graph policy.

## NATIVE-VERIFY-03m — defined optional region layout provenance

`NativeRegion.LayoutSource` is optional for historical evidence, but a present value must use the closed `manual | imported | automatic` vocabulary. Restore admission did not inspect it, so `"manual, imported"` deserialized to undefined value `3` and could pass verification with an otherwise valid region.

Before repair, the new controls reproduced **2 Infrastructure admissions** and **2 actual destructive forced restores** in current and genuine-v7 stores. The new guard checks `Enum.IsDefined` only when `LayoutSource` is present. Null, omitted, all singular values and defined comma-name composites remain accepted byte-exactly; numeric/unknown-name parser refusals, global forensic loading and every other optional field policy remain unchanged.

After repair, **12 focused Infrastructure + 9 focused CLI** controls pass. Broader required-value/validation controls pass **120 Infrastructure**, and the full enum restore class passes **27 CLI**. Refusals preserve source database/image, manifest, healthy destination, colliding/unrelated cache and staging cleanup. The full audited C# engineering gate passes **3,781/3,781**.

Receipts: `.artifacts/native-layout-source-2026-11-24/` and `.artifacts/engineering-2026-11-24-native-layout-v1/`.

Files:

- `src/LeviathanText.Infrastructure/NativeBackupRequiredValues.cs`
- `tests/LeviathanText.Infrastructure.Tests/BackupNativeRequiredValueTests.cs`
- `tests/LeviathanText.Cli.Tests/RestoreNativeRequiredEnumCommandTests.cs`

This closes only the demonstrated optional layout-provenance admission path. It does not require provenance, infer layout source, or tighten direction, material, gap, order or metadata policy. A follow-up `TextDirection` hypothesis was tested and rejected: numeric strings already fail `NativeJson.Load`, and comma-name combinations of the four members always OR to a defined value. No redundant direction guard was added.

## NATIVE-VERIFY-03n — non-negative native capture dimensions

Optional `NativeCapture.WidthPx` and `HeightPx` values were not inspected during restore admission. A checksum-valid payload could therefore carry a negative width, height or both, pass verification and replace a healthy destination database/cache under `restore --force`.

Before repair, the new controls reproduced **4 Infrastructure admissions** and **6 actual destructive forced restores** across current and genuine-v7 stores. The new guard refuses only negative present dimensions. Null/omission remains unknown, zero remains legacy/unavailable, and positive, one-sided, mismatched or `int.MaxValue` values remain accepted without new image, checksum, geometry or route-limit comparisons.

After repair, **18 focused Infrastructure + 16 focused CLI** controls pass. Broader required-value/validation controls pass **138 Infrastructure + 66 CLI**. Accepted payloads remain byte-exact in current, schema-zero and genuine-v7 stores; refusals preserve source database/image, manifest, healthy destination, colliding/unrelated cache and staging cleanup. The full audited C# engineering gate passes **3,815/3,815**.

Receipts: `.artifacts/native-capture-dimensions-2026-11-25/` and `.artifacts/engineering-2026-11-25-native-capture-dimensions-v1/`.

Files:

- `src/LeviathanText.Infrastructure/NativeBackupRequiredValues.cs`
- `tests/LeviathanText.Infrastructure.Tests/BackupNativeRequiredValueTests.cs`
- `tests/LeviathanText.Cli.Tests/RestoreNativeRequiredValueCommandTests.cs`

This closes only the demonstrated negative-dimension admission path. It does not require known sizes, validate image bytes or impose decoder/display limits.

## NATIVE-VERIFY-03o — non-negative native reading-order indices

Optional `NativeRegion.ReadingOrderIndex` values were not inspected during restore admission. A checksum-valid payload could therefore carry `-1` or `int.MinValue`, pass verification and replace a healthy destination database/cache under `restore --force`.

Before repair, the new controls reproduced **2 Infrastructure admissions** and **4 actual destructive forced restores** across current and genuine-v7 stores. The new guard refuses only negative present indices. Null/omission remains undeclared, zero remains the valid first position, and positive sparse values, gaps, ties and `int.MaxValue` remain accepted without contiguity, uniqueness, renumbering or frame-existence checks.

After repair, **14 focused Infrastructure + 12 focused CLI** controls pass. Broader required-value/validation controls pass **152 Infrastructure + 78 CLI**. Accepted payloads remain byte-exact in current, schema-zero and genuine-v7 stores; refusals preserve source database/image, manifest, healthy destination, colliding/unrelated cache and staging cleanup. The full audited C# engineering gate passes **3,841/3,841**.

Receipts: `.artifacts/native-reading-order-2026-11-25/` and `.artifacts/engineering-2026-11-25-native-reading-order-v1/`.

Files:

- `src/LeviathanText.Infrastructure/NativeBackupRequiredValues.cs`
- `tests/LeviathanText.Infrastructure.Tests/BackupNativeRequiredValueTests.cs`
- `tests/LeviathanText.Cli.Tests/RestoreNativeRequiredValueCommandTests.cs`

This closes only the demonstrated negative-ordinal admission path. It does not constrain source-declared `NativeLine.LineNumber`, normalize order, or infer layout.

## NATIVE-VERIFY-03p — defined optional object material track

Optional `NativeObject.Track` values were not inspected during restore admission. The shared JSON enum converter accepts comma-separated names on this non-Flags enum, so combinations such as `papyrus, mixed` deserialize to undefined `MaterialTrack` value `5`. A checksum-valid payload could therefore pass verification and replace a healthy destination database/cache under `restore --force`.

Before repair, the new controls reproduced **4 Infrastructure admissions** and **2 actual destructive forced restores** across current and genuine-v7 stores. The new guard refuses only present undefined tracks. Null/omission remains undeclared, all five singular members remain accepted, and historically defined comma-composites remain accepted byte-exactly; because `Manuscript` is value zero, some composites intentionally continue to resolve to another defined member without normalization.

After repair, **20 focused Infrastructure + 11 focused CLI** controls pass. Broader required-value/validation selections pass **172 Infrastructure + 102 CLI**. Accepted payloads remain byte-exact in current, schema-zero and genuine-v7 stores; refusals preserve source database/image, manifest, healthy destination database, colliding/unrelated cache and staging cleanup. Global forensic deserialization remains unchanged. The full audited C# engineering gate passes **3,872/3,872**, with zero build warnings/errors and the same eighteen intentionally excluded fitting cases outside the gate. Independent review found no remaining issue.

Receipts: `.artifacts/native-material-track-2026-11-25/` and `.artifacts/engineering-2026-11-25-native-material-track-v1/`.

Files:

- `src/LeviathanText.Infrastructure/NativeBackupRequiredValues.cs`
- `tests/LeviathanText.Infrastructure.Tests/BackupNativeRequiredValueTests.cs`
- `tests/LeviathanText.Cli.Tests/RestoreNativeRequiredValueCommandTests.cs`

This closes only the demonstrated undefined-track admission path. It does not infer track from surface kind, reinterpret metadata, or certify every remaining optional enum/scalar field.

## NATIVE-VERIFY-03q — defined optional annotation vocabularies

Optional `Annotation.GapExtent` and `Annotation.OrderBasis` values were not inspected during restore admission. The shared JSON enum converter accepts comma-separated names on these non-Flags enums, so `estimated, unknown` and `explicit, inferred` deserialize to undefined value `3`. A checksum-valid payload could therefore pass verification and replace a healthy destination database/cache under `restore --force`.

Before repair, the new controls reproduced **4 Infrastructure admissions** and **4 actual destructive forced restores** across current and genuine-v7 stores. The new guards refuse only present undefined values. Null/omission remains undeclared, all singular members remain accepted, and historically defined comma-composites remain accepted byte-exactly. Existing permissive contexts remain unchanged, including gap extent on non-`Lost` annotations and order basis without a sequence index.

After repair, **34 focused Infrastructure + 20 focused CLI** controls pass. Broader required-value/validation selections pass **206 Infrastructure + 122 CLI**. Accepted payloads remain byte-exact in current, schema-zero and genuine-v7 stores; refusals preserve source database/image, manifest, healthy destination database, colliding/unrelated cache and staging cleanup. Global forensic deserialization remains unchanged. The full audited C# engineering gate passes **3,926/3,926**, with zero build warnings/errors and the same eighteen intentionally excluded fitting cases outside the gate. Independent review found no remaining issue.

Receipts: `.artifacts/native-annotation-vocabulary-2026-11-25/` and `.artifacts/engineering-2026-11-25-native-annotation-vocabulary-v1/`.

Files:

- `src/LeviathanText.Infrastructure/NativeBackupRequiredValues.cs`
- `tests/LeviathanText.Infrastructure.Tests/BackupNativeRequiredValueTests.cs`
- `tests/LeviathanText.Cli.Tests/RestoreNativeRequiredValueCommandTests.cs`

This closes only the demonstrated undefined annotation-vocabulary admission paths. It does not reinterpret extent/order semantics, require either optional field, or certify every remaining optional enum/scalar field.

## SEC-01 bounded metadata reduction and query-credential removal

The ImageSharp fallback's pixel-only `Image.Load<Rgba32>` now requests `SkipMetadata = true`, matching its existing one-frame `Identify` preflight. A generated little-endian TIFF fixture carries valid ICC, EXIF and XMP profiles and is admitted through the ImageSharp fallback rather than Skia.

The same **43 focused imaging controls** pass before and after the one-option change. Sixteen emitted public-route receipts (full decode, bounded decode, band decode, dimensions, source/checksum and pixel hashes across TGA/QOI/TIFF/PNM cases) are byte-identical between the old and candidate decoder. The metadata TIFF has identical public pixels to the same opaque TIFF without metadata.

The unused `eventsUrlWithKey` and `ApiClient.lineCropUrl` query-credential helpers were removed. Production line crops already use `HttpClient` with the authenticated interceptor and object URLs. Focused auth/controller/editor controls pass **30/30**. Server-side legacy query-auth compatibility is unchanged.

Receipts: `.artifacts/imaging-metadata-2026-11-24/`.

Files:

- `src/LeviathanText.Imaging/ImageDecoder.cs`
- `tests/LeviathanText.Imaging.Tests/FallbackPixelTransferTests.cs`
- `web/src/app/auth.ts`, `web/src/app/api-client.ts` and focused specs

This reduces requested metadata work in one fallback route. It does **not** resolve the six ImageSharp 3.1.11 advisories, qualify tiled/BigTIFF parsing, or close SEC-01/MID-23.

## AUTH-UI-01c — durable geometry evidence and async/capacity hardening

A new bounded append-only store preserves line-order intent and exact acknowledgements across reload:

- scope includes browser origin/storage area, workspace namespace/account, project, surface, capture, source frame, source dimensions, recorded/observed/display checksums, derivative and region;
- submitted capture-local order, full expected order and predicted full result remain separate;
- prepared evidence is written and read back before API dispatch; a failed preservation write blocks dispatch;
- acknowledgement evidence is written only for the exact predicted region and full response;
- inspection is read-only, bounded to 2,048 scanned keys, 128 scoped records, 64 KiB per record and 1 MiB per exact scope;
- wrong owner, origin, frame, capture or target records are not hydrated;
- recovered records appear in a read-only comparison for the selected region only after fresh authorized project loading and exact raster/frame verification;
- no recovered record authorizes replay, and a transport-loss outcome remains mounted-only/unknown while its prepared record stays unresolved after reload.

Focused controls pass **14 line-order store + 9 line-order component integration** cases, including prepared/acknowledged reload, zero dispatch on recovery, owner/frame mismatch, exact acknowledgement, transport loss, read/write quota refusal, capacity exhaustion, access-boundary preparation fencing, empty completion and raster-before-payload hydration.

Region-order evidence uses a separate surface-scoped append-only store bound to origin/area, owner, project/surface/capture, exact frame/checksums and derivative. It preserves the capture-local submitted order, full expected surface order and predicted full result. Preparation is verified before dispatch; acknowledgement requires the exact surface ID and full order. Recovered records are read-only and never authorize replay. Focused controls pass **12 store + 9 component integration** cases, including prepared/acknowledged reload, wrong owner/frame, transport loss, quota refusal, zero dispatch on recovery, access-boundary preparation fencing, empty completion and raster-before-payload hydration.

Files:

- `web/src/app/geometry-order-recovery.ts`
- `web/src/app/geometry-order-recovery.spec.ts`
- `web/src/app/region-order-recovery.ts`
- `web/src/app/region-order-recovery.spec.ts`
- `web/src/app/geometry-editor.ts`
- `web/src/app/geometry-existing-source.spec.ts`
- `web/src/app/capture-display.fixture.ts`
- `docs/tasks/geometry-order-durable-recovery-contract-2026-11-11.md`

Line geometry uses a separate line-and-original-region-scoped append-only store bound to origin/area, owner, project/surface/capture, exact frame/checksums/derivative, line and original region association. It preserves the exact submitted polygon/baseline and original expected geometry. Preparation is written and read back before dispatch; acknowledgement requires the exact submitted line ID, frame and every submitted coordinate. Recovered records are displayed read-only for the selected line after fresh authorization and raster/frame verification, and never hydrate editable state or authorize replay.

An independent review reproduced async admission races, a no-op redispatch after a known refusal, incomplete completion handling and local edit-gate gaps. Geometry, new-line, region-order and line-order submission now use attempt tokens plus load/scope generations, revalidate current owner, exact display evidence, local `readOnly`/structural gates, selection and expected values after loading recovery, reject no-op geometry drafts, and treat observable completion without an exact response as unknown. Split, merge and delete also retain an unknown packet on empty completion. Unplaced-line selection makes recovered geometry evidence reachable without invalid resize handles. Acknowledgement-persistence warnings remain visible even when later evidence inspection fails. Focused controls pass **12 line-geometry store + 15 component integration** cases.

Files:

- `web/src/app/line-geometry-recovery.ts`
- `web/src/app/line-geometry-recovery.spec.ts`
- `web/src/app/geometry-editor.ts`
- `web/src/app/geometry-existing-source.spec.ts`
- `web/src/app/geometry-editor.spec.ts`
- `web/src/app/geometry-display-frame.spec.ts`
- `web/src/app/workspace-components-boundary.spec.ts`

New-line creation now has a separate frame-and-original-region-scoped store. It preserves the exact submitted polygon/baseline and pre-dispatch surface line/region inventories. Preparation reserves and verifies both prepared and acknowledgement capacity before dispatch, using the accepted ASCII entity-ID grammar and maximum accepted response-ID sizes for server-generated IDs. Acknowledgement requires a new line ID, exact frame and geometry, and either the exact original region or a genuinely new server-generated region when the original association was null; the editor and store apply the same rule. Recovered records are read-only for the active region or null association after fresh authorization/raster/frame verification and are refreshed again after the successful fresh load; they never recreate an editable draft or authorize replay. Focused controls pass **46 store + 13 component integration** cases, including generated-region acknowledgement, existing-region refusal, transport loss, quota refusal, empty completion, acknowledgement-warning visibility, local gate changes and an access boundary during preparation.

`saveGeometry`, `submitGeometry`, `createLine`, `submitNewLine`, `saveOrder`, `saveLineOrder`, `splitSelected` and `mergeSelectedWithNext` share async preparation paths. Awaiting them means preparation/dispatch was attempted, not that the server acknowledged the write. Delete remains mounted-only, but split, merge and delete enter the existing unknown-outcome path if their observables complete without the required response.

All five recovery stores now enforce prospective 2,048-key, 128-record and 1 MiB scope admission, reserve acknowledgement capacity before dispatch (exact bytes where the response identity is known, maximum accepted ID sizes for server-generated identities), and re-inspect after verified writeback. localStorage has no atomic cross-tab compare-and-set: post-write inspection blocks dispatch on observed overflow, but concurrent writers can still leave a scope invalid and block further saves until explicit operator reconciliation. Cross-tab serialization remains open.

Files:

- `web/src/app/line-creation-recovery.ts`
- `web/src/app/line-creation-recovery.spec.ts`
- `web/src/app/geometry-editor.ts`
- `web/src/app/geometry-existing-source.spec.ts`
- `web/src/app/geometry-display-frame.spec.ts`

Split/merge recovery now uses a separate frame-scoped append-only store. Split records preserve the exact target geometry and split Y; merge records preserve both exact line geometries and IDs. Both retain the full pre-dispatch surface line inventory. Preparation reserves and verifies prepared/acknowledged capacity; split acknowledgement requires two distinct new server-format line IDs absent from the expected inventory, while merge acknowledgement requires the exact first line ID. Legacy `ln`-prefixed target IDs without the server hyphen remain accepted.

Recovered split/merge evidence is read-only, frame-scoped, refreshed only after a successful fresh project/raster load, and never authorizes replay. All recovery snapshots are cleared synchronously on access/account boundaries and require the live owner, mounted frame owner and successful fresh-load generation before presentation. The async path revalidates owner, frame, raster verification, local edit gates, selected line geometry and expected inventory after loading recovery; transport loss and empty completion remain unknown. Structural actions require a successful current fresh-load generation and mounted frame owner, and are blocked while a fresh read is pending, a structural packet exists, or the preceding geometry read failed. Focused controls pass **60 store + 26 component integration** cases, including prepared/acknowledged reload, wrong owner/frame, quota refusal, access/local-gate/raster boundaries, account-boundary concealment, fresh-load failure, post-write reload failure, single-flight protection, post-load hydration and acknowledgement-warning visibility. Legacy `ln`-prefixed targets without the server hyphen and punctuation-first server IDs remain accepted.

Files:

- `web/src/app/line-restructure-recovery.ts`
- `web/src/app/line-restructure-recovery.spec.ts`
- `web/src/app/geometry-editor.ts`
- `web/src/app/geometry-existing-source.spec.ts`
- `web/src/app/geometry-editor.spec.ts`

## AUTH-UI-01d — bounded visible recovery evidence download

The geometry editor can now download a read-only JSON copy of the prepared/acknowledged observations currently visible for the authorized owner and source frame. The packet contains line geometry, new-line creation, split/merge, region order and line order evidence; it is capped at 4 MiB and 128 records per kind, projects only known evidence fields, and excludes authentication or transport credentials. The action remains available to view-only users but never authorizes a write, import or replay.

Availability requires the live owner, mounted frame owner, successful current fresh-load generation and exact raster/frame evidence. The same gate is rechecked after the lazy serializer loads and before URL creation/click; owned object URLs are revoked on every exit. A same-generation raster/context abort clears the busy state and replaces the preparation status with a retention notice, while access/account boundaries synchronously clear all copy state. Independent review confirmed the boundary and cleanup behavior after one status-transition repair.

Focused controls pass **9 serializer + 5 component integration** cases, including all five evidence kinds, exact UTF-8 byte counts, non-ASCII scope preservation, credential/future-field exclusion, empty snapshots, deterministic output, record/byte limits, malformed evidence refusal, view-only copying, stale-context refusal, post-import boundary revalidation, browser-copy failure and aborted-status cleanup. The broader focused geometry/recovery suite passes **331/331**.

Files:

- `web/src/app/geometry-recovery-export.ts`
- `web/src/app/geometry-recovery-export.spec.ts`
- `web/src/app/geometry-editor.ts`
- `web/src/app/geometry-existing-source.spec.ts`
- `docs/handbook/user-tester-manual.md`

This is a preservation copy of visible evidence only. It is not a full browser-store export, an authoritative receipt, an import format or compaction.

## AUTH-UI-01e — offline visible evidence inspector

`scripts/inspect-geometry-recovery.py` reads an authorized downloaded packet without modifying it or revealing operation IDs, account/project identifiers, coordinates or inventory values. It validates the exact envelope and all five observation schemas, requires one common owner/project/surface/capture/frame/checksum scope, distinguishes prepared from acknowledged records, and checks each acknowledgement against its exact target and submitted payload. Geometry, inventory, order and response relationships are validated; malformed, mixed-scope, duplicate-operation, oversized or unsafe JSON is refused.

The CLI supports a separately recorded `--trusted-sha256` check before parsing, uses no-follow exact-file reads with before/after metadata verification, rejects symlinks/FIFOs and emits only aggregate counts, input hash and explicit `submissionKnown: false` / `replayAuthorized: false` findings. It never imports, applies, compacts or settles a write.

A read-only `--compare-to` mode validates two packets and requires the same nonempty common owner/project/surface/capture/frame/checksum scope before reporting same, changed, original-only and candidate-only record counts. `--trusted-comparison-sha256` verifies the second file's exact bytes before parsing. The comparison never displays operation IDs or record content, selects a branch, settles a write or authorizes replay.

Focused controls pass **26/26**, covering product-shape aggregate output, empty/prepared packets, schema and notice exactness, duplicate keys, nonfinite/negative-zero numbers, byte/record/point/depth budgets, scope consistency and per-store text/ID rules, target-scope rules, geometry and inventory validation, exact order-slot preservation, exact acknowledgement matching, new-line ID non-reuse, split/merge rules, malformed submissions, operation collisions, non-ASCII scope preservation, timestamp non-disclosure, trusted digests, read-only CLI file handling, and same-scope packet comparison with exact change/retention counts. The full Python script gate passes **331/331**.

Files:

- `scripts/inspect-geometry-recovery.py`
- `scripts/tests/test_inspect_geometry_recovery.py`
- `docs/handbook/user-tester-manual.md`

Delete durability remains open because its 204 response carries no target receipt. Durable unknown-result receipts, full-store export/compaction, cross-tab serialization and live two-tab/actual-browser qualification also remain open. No authoritative server receipt or replay policy is implied.

## AUTH-UI-01g — cross-tab recovery-change invalidation

The geometry editor now listens for relevant localStorage `storage` events, including `clear`. A change conceals all recovered evidence, blocks editing and recovery download, and requires an explicit bounded re-inspection of the applicable owner/frame/target scopes before writes resume. Unrelated keys and other storage areas are ignored, the listener is removed on destroy, and local drafts are not discarded.

A storage-generation counter fences all five lazy recovery inspections. A second cross-tab change during re-inspection prevents stale completion from clearing the block. Recovery downloads also pin that generation plus a per-download attempt token, so a pre-event snapshot cannot finish after successful re-inspection and stale cleanup cannot overwrite a newer copy's busy/status. Independent review confirmed the boundary after one stale-download race repair.

Focused controls pass **7 component integration** cases, covering relevant/unrelated events, storage clears, write blocking, successful and failed re-inspection, a second event during inspection, stale post-refresh downloads and overlapping-copy cleanup. The broader focused geometry/recovery suite passes **338/338**; both canonical browser seeds pass **1,263/1,263**.

This is conservative stale-state invalidation only. localStorage still has no atomic compare-and-set, so concurrent writers can race; cross-tab serialization and live two-tab qualification remain open.

Files:

- `web/src/app/geometry-editor.ts`
- `web/src/app/geometry-existing-source.spec.ts`
- `docs/tasks/geometry-order-durable-recovery-contract-2026-11-11.md`
- `docs/handbook/user-tester-manual.md`

## PERF-UI-01 — secondary-panel lazy loading

Jobs, runs, users, audit, invitations, project health, project members and model registry now load through Angular `@defer` blocks. Auth, projects, offline status, sessions and the rendering diagnostic remain eager, preserving onboarding/session request behavior and all workspace/editor fencing. Jobs and experiment-run help anchors retain empty placeholders until their panels load, so in-page navigation still works without changing the current project query.

The production build’s initial assets drop from **540.88 kB to 511.61 kB**, a **29.27 kB reduction**. Separate lazy chunks are emitted for every deferred panel; recovery stores and the visible-evidence serializer remain lazy as before. The pre-existing 500 kB warning remains, now **11.61 kB** over budget. Focused shell/navigation controls pass **19/19**, and both canonical browser seeds pass **1,264/1,264**. Independent review found no remaining issue in the bounded split.

Receipts: `.artifacts/browser-2026-11-25-lazy-panels-v1/`.

Files:

- `web/src/app/app.ts`
- `web/src/app/app.html`
- `web/src/app/app.spec.ts`
- `web/src/app/projects-page.ts`

This is a measured partial budget improvement, not full budget closure. Further reduction requires another separately scoped boundary without weakening eager access, onboarding or editor behavior.

## AUTH-UI-01h — browser-to-inspector parity fixtures

Two synthetic recovery packets are generated with the actual TypeScript serializer and committed under `web/src/app/fixtures/`. Browser controls call the real exporter and deep-compare both parsed envelopes; Python controls read the same committed bytes, validate the expected five-kind aggregates and exercise comparison mode with **3 same, 1 changed, 1 original-only and 1 candidate-only** records. The fixtures use synthetic identities and placeholder digests, contain no credentials, are imported only by the browser spec, and never confer import or replay authority.

Focused controls pass **2 browser exporter + 2 Python inspector** cases. The full Python gate passes **333/333**, both canonical browser seeds pass **1,266/1,266**, and the production bundle remains **511.61 kB**. Independent review confirmed the two-sided parity and content-free inspector output.

Receipts: `.artifacts/auth-ui-parity-v1/`.

Files:

- `web/src/app/fixtures/geometry-recovery-evidence-v1.json`
- `web/src/app/fixtures/geometry-recovery-evidence-v1-candidate.json`
- `web/src/app/geometry-recovery-export.spec.ts`
- `scripts/tests/test_inspect_geometry_recovery.py`

This protects exporter/inspector schema parity only. It does not add packet import, authoritative receipt resolution or full-store export.

## AUTH-UI-01f — full exact-scope recovery export

The geometry editor can now download every stored recovery record for the exact live owner/project/surface/capture/frame/checksum scope, not only currently visible selections. The collector discovers each target scope encoded in the five store prefixes, including unselected and deleted line/region targets, excludes foreign scopes, and delegates record pairing/acknowledgement validation to the existing store inspectors. It refuses malformed keys, duplicate global operation IDs, more than 128 target scopes per store, more than 128 observations per kind, or a key/value snapshot that changes during collection.

Full packets use the distinct `leviathan.geometry-recovery-full-export` format and the same bounded, credential-free, non-replayable record schema as visible packets. The UI rechecks live owner, mounted frame, successful fresh load, raster state, storage generation and per-download attempt through collection, SHA-256 hashing and download. It displays the exact packet SHA-256 for separate trust verification and revokes the object URL on every exit. The offline inspector accepts full packets and refuses comparison against the visible format.

Focused controls pass **10 collector + 1 serializer mode + 3 component integration + 2 inspector** cases, including deterministic same-key value and key-set mutations during the scoped scan plus a 129-observation aggregate-cap case across three valid store scopes. The broader recovery suite passes **354/354**, both canonical browser seeds pass **1,280/1,280**, and the full Python gate passes **335/335**. The build passes at **514.53 kB**; full export is a separate **3.74 kB** lazy chunk. Independent review found no remaining issue.

Receipts: `.artifacts/auth-ui-full-export-v1/`, `.artifacts/browser-2026-11-25-full-export-stability-v1/`, and `.artifacts/browser-2026-11-25-full-export-boundaries-v1/`.

Files:

- `web/src/app/geometry-recovery-full-export.ts`
- `web/src/app/geometry-recovery-full-export.spec.ts`
- `web/src/app/geometry-recovery-export.ts`
- `web/src/app/geometry-recovery-export.spec.ts`
- `web/src/app/geometry-editor.ts`
- `web/src/app/geometry-existing-source.spec.ts`
- `scripts/inspect-geometry-recovery.py`
- `scripts/tests/test_inspect_geometry_recovery.py`
- `docs/handbook/user-tester-manual.md`

This is a read-only preservation copy. It does not import, compact, delete, settle or authorize replay of any record.

## Final verification

- Audited backend engineering gate: **3,926 passed**, zero failures, zero build warnings/errors. Receipts: `.artifacts/engineering-2026-11-25-native-annotation-vocabulary-v1/`.
- Canonical headless launcher: **1,280/1,280** with seed `41358` and **1,280/1,280** with seed `38777`. Receipts: `.artifacts/browser-2026-11-25-full-export-boundaries-v1/`.
- Python script controls: **335/335**. Receipt: `.artifacts/auth-ui-full-export-v1/python/python-scripts.log`.
- Production build: passed at **514.53 kB** initial assets with the pre-existing 500 kB budget warning, **14.53 kB** over budget and **26.35 kB** below the 540.88 kB pre-lazy baseline. Recovery stores remain separate lazy chunks; visible-evidence export is **2.44 kB** and full exact-scope export is **3.74 kB** lazy. Jobs, runs, users, audit, invite, project health, members and model registry remain separate lazy chunks.
- `git diff --check`: passed.

One ordinary `npm test -- --browsers=ChromeHeadless` full run earlier in this continuation failed the `ProjectsPage (search)` query-string assertion after the documented Chrome per-document History throttling class. The same spec passed 2/2 in isolation, and both subsequent canonical `npm run test:headless` runs passed all 1,280 tests. No application change was made to suppress or reinterpret that ordinary-Chrome failure.

## Remaining boundaries

No parent capability is closed by these bounded slices. The imaging migration still requires whole-path compatibility, allocation/resource, maintenance/license, RID and deployment decisions. Geometry recovery now preserves line geometry, line order, region order, new-line creation, and split/merge narrowly, and can export bounded visible and full exact-scope copies, but still lacks delete durability, compaction, broader operation coverage and authoritative unknown-result resolution. The broader optional native enum/scalar audit remains open for separately demonstrated fields. Human testing, Greek specialist decisions, corpus rights, reviewed labels and model-weight work remain outside this session.
