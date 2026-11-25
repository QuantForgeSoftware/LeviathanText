# Isolated A22 TIFF RGBA workspace qualification

Status: eleven safe arithmetic controls and all223 prior A21 cases pass on the fixed-policy assembly. The first combined campaign stopped at a mistaken diagnostic RGB8 oracle; its failure is retained. A separately registered source-justified extension now passes all36 public routes plus its additional source-pixel and paired-output checks. Production ImageSharp, A21 binaries/results and all earlier negatives are unchanged.

## Scope and approval

Root approved an isolated candidate experiment only. A22 composes the already measured A21 source with the separately reviewed extra-owned-RGBA workspace policy. It does **not** include source-only A20's managed preopen OJPEG disposition. No production compatibility-policy, fork adoption or dependency removal is approved.

The proposed fixed limit is 536,870,912 bytes for each named extra owned generic page/block or JPEG-segment RGBA buffer. It deliberately introduces refusals for some valid within-axis TIFF images. It does not count the returned bitmap, precise-format buffers, vendor/native state, encoded staging, simultaneously retained buffers, concurrent decodes or total process RSS. A bounded returned image is not a bound on all intermediate memory.

The old source-only review is retained in [the workspace-policy review](tiff-rgba-workspace-policy-independent-review-2026-11-06.md). Existing [A21 archive latency/allocation tradeoffs](tiff-a21-archive-resource-comparison-2026-11-06.md), OJPEG/native-first policy, provenance/maintenance/license and RID gates remain independently open.

## Exact composition and safe proof strategy

Artifacts: `.artifacts/experiments/sec01-a22-workspace-v1/`; source: `.artifacts/experiments/sec01-adapter-v1/candidate-v22/src/LeviathanText.Imaging/`.

The cumulative patch changes only four owned existing files plus a new `TiffRgbaWorkspace.cs`: two generic int-array allocations use the checked guard; ordinary JPEG-segment and non-scanline fallback allocations are fenced; the typed error propagates to `RejectedArchive` with invariant reason/workspace/requested/limit details. A21's strip/tile optimization and all remaining owned source are byte-identical. No vendor code was edited/recompiled.

The exact qualified A21 Core/Contracts/fork5 DLLs are referenced in isolated builds. Full staged runtime closures preserve every prior dependency/native byte; intended Imaging DLL/PDB change only. The new public-route helper uses the qualified old runtime dependency graph with only its own project/library/runtime names replaced, preserving package/native resolution. Every source/build/helper/runtime byte is pinned before execution. Other RID assets are hash-only, not executed or newly qualified.

The fixed512MiB assembly is distinct from a separately pinned diagnostic assembly whose source changes only the cap to64bytes. That diagnostic exercises public propagation with tiny real inputs, never a huge baseline or candidate allocation. It is not the intended candidate and cannot prove a512MiB whole-pipeline bound.

Eleven fixed-policy generated controls pass: 11585² versus11586²,12000×11184/11185, the exact scalar512MiB boundary, invalid/huge integer dimensions, no allocator entry after refusal and a six-element actual zero-initialized array. Boundary dimensions outside the public axis contract are explicitly arithmetic controls, not admitted imagery.

## Registered functional checks

`functional-registration-v3.json` SHA256 `2958d529b1289f83c26188da912b59056e6754ac5df185e5b5dc26da0bafaf30` freezes the unchanged223-case A21 pixel/metadata/snapshot/typed-variant cohort, plus60 public outcomes from five real tiny sources: two generic bilevel TIFFs, one JPEG-tiled TIFF, one precise RGB TIFF and one native PNG. All fixed-policy routes must remain accepted; the64B diagnostic expects only the specified generic/JPEG extra-scratch refusals, with metadata/precise/native behavior preserved.

The campaign admits one owned child at a time,15seconds wall/10seconds CPU/512MiB sampled RSS/64KiB logs per child and a joined900-second global watchdog. Every child is reaped in finally; source/runtime closure and exact oracles are checked. Any unexpected outcome stops without retries or tolerance changes. Positive closure is written only after the global watchdog joins. No performance acceptance follows from these functional watchdog observations.

## Preparation disclosures

The first arithmetic-test command incorrectly passed the restore-only `--configfile` switch to `dotnet test`; it failed before test execution and remains retained. A corrected sandbox invocation built but VSTest's local IPC bind was denied, leaving an aborted TRX. The subsequent native invocation used the same isolated binary with no rebuild and passed11/11. No fitting/model/provider operation occurred.

All three isolated builds report zero MSBuild warnings/errors. Restore logs retain a local `CSSM_ModuleLoad()` diagnostic; this is not suppressed or presented as a security audit. Package restore used cached packages with an empty source list. Source-fork advisory/maintenance and license qualification are not established by a successful build.

## First campaign outcome and retained mismatch

The registered233-child campaign stopped after231children. All223 previous A21 cases match their exact frozen pixel/metadata/validation/typed-variant oracles on the new fixed512MiB assembly. The observed children exit0 and are reaped; separate postfailure source/runtime hash closure passes. This does not turn the combined campaign into a success.

Of60 planned public route outcomes,48 were observed:44 matched and4 did not;12 PNG route outcomes remained untouched. The mistaken preregistration called the RGB8 source a precise rendering control. A21 source actually uses its special contiguous RGB8 decoder only for snapshot validation; ordinary Decode/Bounded/Band use generic RGBA storage. At the diagnostic64B limit those four rendering refusals are therefore consistent with the intended guard, while dimensions and snapshot validation remain accepted. No candidate code, source byte, threshold or old expected record changed after observing the mismatch. The original registration, literal oracle, controller output and `first-mismatch-v1.json` stay retained.

A separate source-justified extension freezes only6new child visits/36public route outcomes: retain the known RGB8 generic-render refusal/snapshot-positive boundary and add a genuine unsigned16-bit RGB precise path plus native PNG. The latter source structures and full/band RGBA hashes are derived directly from uncompressed TIFF samples and PNG filter reversal before further candidate calls. It repeats none of the223 unchanged prior cases and is not an unseen holdout or a relabeling of the failed campaign. `extension-registration-v1.json` SHA256 `38d1934c989dcd2072a62188a69b512cdd7c455945113a039a260d0382f01f58` requires fresh root binding before execution.

Fixed512MiB Imaging DLL SHA256 `67a8d190a912452458b081d9c856a48eeca4652c712f58b395921f98eee03a50`; distinct64B diagnostic SHA256 `8362b3f12767b6e9cfdebd19e2d3d60fd8da21111835e16f25aa26e1eaed8755`. The latter's source differs only in the one cap constant and is never substituted for intended-candidate evidence.

## Source-justified extension outcome

Root's exact binding approved registration `38d1934c989dcd2072a62188a69b512cdd7c455945113a039a260d0382f01f58` for this distinct extension only. All **6 owned children exit0 and are reaped**, with no limit trigger; the joined900-second watchdog closes cleanly. All **36 literal route outcomes** match. Ten source-derived full/band pixel checks and14 accepted fixed-versus-diagnostic equality checks also pass. These24 additional assertions are not24 new routes and do not erase the original campaign's4 failed/12 untouched public outcomes. None of the223 already passing prior cases was repeated.

The extension confirms the source-supported distinction: at diagnostic64B, ordinary RGB8 rendering refuses generic page/block RGBA while its special snapshot validator still accepts; genuine unsigned16-bit RGB retains its precise byte-buffer rendering/validation; native PNG remains unaffected. Full/band opaque RGBA digests match direct uncompressed TIFF sample quantization and independent PNG filter reversal. Returned bitmaps or precise byte buffers may exceed64B because the experimental cap deliberately governs only named extra RGBA scratch.

A separate post-run closure check rehashes both fixed and diagnostic source/build inputs, the unchanged A21 source, all staged runtime and referenced dependency/native bytes, real fixtures, results and receipts. All match. Native `/bin/ps` observation of the six known owned IDs returns none. `extension-independent-closure-v1.json` binds these observations and all relevant artifact hashes; this is a separate operator check, not independent-person review or a resource/performance acceptance.

This qualifies the bounded policy's arithmetic and public refusal propagation on the stated safe controls, plus exact unaffected A21 replay. No actual huge TIFF raster or over512MiB allocation ran; no original huge-baseline failure is claimed to have been executed. Production compatibility policy remains unapproved. A20 OJPEG/native-first admission, total/aggregate resource bounds, archive latency/allocation, maintenance/license/release-source integration and RID/model compatibility remain open.
