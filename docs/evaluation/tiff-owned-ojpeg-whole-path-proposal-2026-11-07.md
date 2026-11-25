# Proposed exact-branch C# OJPEG compatibility qualification

Source-only proposal: **no new build, C# decoder call, additional native visit, A20/A22 composition or production change**. The separate [actual native audit](tiff-owned-ojpeg-independent-native-audit-2026-11-07.md) accepts the narrow768-byte result while retaining the original reference-stage ledger gap and unsettled entropy-strip convention. Those old artifacts remain unchanged; this proposal does not repeat the two CLI calls.

Source/oracle proposal: `.artifacts/experiments/sec01-owned-ojpeg-wholepath-proposal-v1/source-proposal-v1.json`, SHA256 `2d2825a1b4e558671a6ec9a9049c3c3807bdd0322276b36718baa0069e56848f`. All owner files for exact retained A19/A20/A21 and all vendor files for fork5/fork6 are pinned. Native reference RGB remains `fa690df57f34ad004a77e9f0a7c811656213c1a7d57bcad384a080905e268a31`; fixture SHA is `695908209180efebe0c5ac1835aa6c0053f4a901192a6db25e0910e58cac2013`.

## Three exact historical/applicability arms

1. **A19 + fork5**: retained historical baseline for A20 comparison.
2. **A20 + fork5**: exact retained source-only preopen proposal. Do not repair/transplant whole files to manufacture a cleaner comparison.
3. **Qualified current A21 owner + fork6**: separate current applicability arm. It does not isolate the A20 delta and contains no A20/A22 policy composition.

The source precheck disproved an initial two-file historical-delta assumption: retained A20 also lacks A19's approximately52-line contiguous RGB8 validation optimization in `TiffSampleDecoder.cs`. The three differences are that file plus `FallbackRasterDecoder.cs` and `SafeTiffDecoder.cs`. `source-precheck-v1.json` preserves the failed assumption; it stopped before any build/decode/oracle output. The fixed fixture is Photometric6/Compression6, which fails that RGB8 optimization's explicit RGB/compression predicates. That exclusion supports a narrow functional comparison for this fixture, not general A20-effect/performance attribution. No historical source was changed.

A20 statically marks raw Compression6 and throws `RejectedArchive` with reason `unsupported-tiff-old-jpeg` before managed Decode/Band/ValidateFirstFrame open calls. Metadata Identify remains readable. Public decode/band still tries native Skia first, so public acceptance may bypass that managed refusal. The experiment must determine the actual paths instead of claiming a universal preopen/native-parser boundary from the source guard.

## Immutable pixel/source oracles

Freeze canonical row-major RGB and opaque RGBA outside any API timer. Full-frame RGBA SHA is `32ce66c369833eeb679aeca07bc4ba461b9deedf894a99a8490913c8c7b36755`; literal source rows4–11 yield16×8 band RGB SHA `5c45a8fd05a6101de7c92ac6d4c6ffb2ca017e6ed46227df791eeaaa3c2ab28e` and RGBA SHA `6bf624ce8d9849bcdd5a92bec133d115050c4b5da335c18a3913c4d168f93764`. These were generated only from already sealed decoded reference bytes, before any C# visit; the original arithmetic image formula is not JPEG ground truth.

Use `SKBitmap.GetPixel` to compare R,G,B,A with exact alpha255, never endian-dependent backing bytes. Every accepted rendering route requires exact canonical pixels, zero tolerance, unchanged source identity and explicit raw-frame coordinates. Do not resize, flip, shift, convert or repair an unexpected result to match; retain a rounding/upsampling difference as a negative. No EOF/strip/table byte modification is proposed.

## Fixed15-slot matrix and decision rules

Five routes, each in A19/A20/current-A21 order, each in a separate owned process (maximum15 visits):

| Route and fixed arguments | Fixed result/decision |
| --- | --- |
|Dimensions|16×16; source file/hash unchanged in all arms|
|Decode|An accepted result must be opaque16×16 and exact full RGBA; original encoded byte count/checksum preserved|
|DecodeBounded maxPixels256|An accepted result must remain16×16, original dimensions16×16, scale1; no resampling required/allowed|
|DecodeBand top4/height8|An accepted result must be16×8 and exact original rows4–11; no coordinate repair|
|ValidateEncodedSnapshot|A19/current-A21 positive support hypothesis: TIFF16×16, existing mode; independently confirm generic one-strip/full-raster flagtrue before sealing. A20 source-conformance hypothesis: typed old-JPEG refusal before managed open.|

Public decode/band's native-first branch is an explicit diagnostic question: pre-register native acceptance with exact pixels versus the exact managed old-JPEG refusal as distinct outcomes, bound to inspected source/route evidence. Do not treat both as a compatibility pass. Actual managed assembly loading alone proves resolution identity, not that a particular codec method executed; combine it with exact source-bound route/diagnostic behavior and the TIFF-specific snapshot path.

**Primary compatibility gate:** any route accepted by A19 but refused by A20 is an observed functionality regression, even if the refusal was intentional and its implementation matches the A20 source proposal. Preserve its before/after decision and valid/native-accepted input identity. Never relabel it corrupt or call migration successful. If A19/current-A21 cannot decode this fixed fixture, their OJPEG support hypothesis fails and remains a gap. The15-slot ledger retains all completed/failed/untouched outcomes; stop on unexpected error, drift, pixel/coordinate mismatch or watchdog failure rather than selecting further favorable visits. No production adoption can follow this small matrix alone.

## Build/runtime preservation before execution admission

The runtime/helper package is **not built or execution-sealed yet**. A20 has no qualified compiled graph. Its retained project still references fork4; directly building it would select the wrong vendor and risk touching previous proof outputs. Do not run that original project. First root reviews a new candidate-only raw-reference build adapter that compiles exact retained Imaging source against frozen qualified Core/Contracts/fork5/Skia/PDF libraries, without rebuilding dependencies. Keep original project/source files untouched. A19 uses its retained matched owner identity; current A21 uses its qualified owner identity/fork6.

Use fresh build-project/output/obj/runtime directories exclusively, with an explicit isolated build graph and no default shared bin/obj/central output. Disable project-reference rebuilding; do not copy entire A20/A22 owner files into a current candidate. Inspect all input/output mappings and snapshot every referenced compiled/native byte before building. Preserve any root-mapped worker/current-proof clones and full hashes; build only after coordination with root's central gate/quiet windows. Compare staged closures file-by-file and seal the exact helper, owner, vendor, dependency/native graph, commands, fixture/oracle and diagnostics before a separate execution binding. No binary/source equivalence is invented for the unbuilt A20 arm.

The future fixed helper command shape is `dotnet <fresh-runtime>/<arm>/OjpegWholePathProbe.dll <fixed-route> <fixed-fixture> <fresh-result>`. Root reviews actual helper source and literal complete15-command list before execution. It must reference Imaging/Core/Contracts only, no AI/model project. An observer-only hook attests naturally loaded managed assembly location/SHA/ALC (including actual owner and vendor identity); never preload to hide probing errors. Native-only public success must remain distinguished from managed OJPEG evidence. Actual Skia/CLR native provenance is separately pinned/observed; CLI LibTIFF/libjpeg proof does not establish Skia's embedded codec identity.

## Bounded execution and future receipt improvement

Prospectively use concurrency1, at most15 children,64KiB input/log/result bounds,10s wall/5s CPU/128MiB **observed-sample-only** RSS per child and a joined240s global guard. Root reviews CLR suitability before build/execution; no caps are raised after failure. Count samples; report null if unobserved; make no true-peak/hard-RSS/total-memory/performance assertion. Dispose native bitmaps/streams or kill/reap owned processes on every exceptional path, and rehash source/runtime/input/oracles before/after every visit. Freeze allowed deprecation-only diagnostics; any recovery/corruption/error or wrong resolution identity refuses qualification.

**New mandatory prospective receipt rule:** before advancing the live ledger or dispatching the next child, write the completed stage ledger, raw result/pixel hashes, source/runtime/input/oracle bindings and admission time to an exclusive immutable stage file. Bind the next admission to that file's hash; retain all originals and use no overwrite/reconstruction as a substitute. This closes a future controller requirement only. It does not retroactively repair or erase the earlier native reference-stage provenance gap.

This matrix can identify a concrete accepted-input regression or a current path gap, not settle no-JIF/EOI semantics, hostile header exposure, broader OJPEG compatibility, other RIDs, model compatibility, maintenance/security/license obligations or old latency failures. A20 preopen disposition and A22 valid-input scratch refusals remain separate compatibility decisions. Any eventual composition requires its own reviewed source/version/functional/resource evidence.
