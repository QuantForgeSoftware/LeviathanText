# Owned OJPEG native result

The two fixed native calls completed with identical 16×16 top-left RGB output: **768 bytes, zero differing scalars, maximum/mean delta0**. Pixel SHA256 is `fa690df57f34ad004a77e9f0a7c811656213c1a7d57bcad384a080905e268a31`. This is one wholly generated fixture's accepted behavior on the pinned local native graph; the [separate actual peer review](tiff-owned-ojpeg-independent-native-audit-2026-11-07.md) found no blocker to that scoped result.

Root executed the exact [v2 registration](tiff-owned-ojpeg-native-qualification-registration-2026-11-07.md), SHA256 `6be4289d86f7531621517e54a4a8069fdf6ba85d57fbb09581fb1b007b5e6907`. The v1 controller was never executed. The registered output directory retained its `native-results-v1` name; that name does not indicate use of the earlier controller. No input, flag, byte-count convention, warning gate or pixel tolerance changed after execution.

## Observed route and provenance

| Slot | Fixed tool | Result | Native diagnostics | RSS observations |
| --- | --- | --- | --- | --- |
|0|jpeg-turbo3.2.0 `djpeg`, strict/non-smoothed RGB PNM|Exit0; complete RGB16×16 reference|None|4 samples; maximum32,768 bytes|
|1|LibTIFF4.7.2 `tiff2rgba`, allocation16MiB/uncompressed/no-alpha|Exit0; single-strip RGB8 TIFF, explicit top-left orientation|Exactly one predeclared OJPEG deprecation warning|1 sample; maximum180,224 bytes|

These short-lived sampled RSS values can miss the decoder's working interval. They are not true peaks, hard RSS bounds, memory acceptance or performance measurements. Both visits report sample counts and no memory-acceptance assertion. The registered observed-sample cap was not triggered; this does not prove a total-process limit.

Observed dyld identities matched pinned child PID, resolved path, Mach-O UUID and file SHA. The reference observed its executable plus libjpeg; the container observed its executable plus six non-system libraries. Their union is the eight inspected images: djpeg, tiff2rgba, libtiff, libjpeg, libwebp, libsharpyuv, libzstd and liblzma. Full identities are in `native-dependency-freeze-v1.json` and each attempt's `loadedImageAttribution`. Notably, both routes use the same libjpeg3.2.0 image, SHA256 `b26a2bfeec68b9d5d000e308cfc9b7a203793a10bfd1c66cb695e97aac0f68f4`; this is not independent entropy-decoder agreement. Actual system shared-cache observations (80/81 entries) are retained and explicitly not individually file hashed. No native security/license or whole-OS clearance follows.

The reference RGB file and admission receipt were sealed before the candidate call. Recorded admission precedes the candidate start timestamp. The admission's first-stage attempts hash matches a deterministic reconstruction from the unchanged final reference row plus the frozen untouched candidate row. `reconstructed-reference-attempts-v1.json` is labeled reconstructed evidence; it is **not** an independently retained original snapshot or independent clock observation. Future controllers should retain that stage snapshot directly if temporal receipt review needs the original file.

Both owned children were reaped, both per-visit watchdogs and the global watchdog joined, and the two known PIDs were checked absent. Registered source/input/install-receipt/eight non-system binary hashes remain unchanged. Author/operator post-run audit independently reread the fixed artifacts, reparsed both outputs and dyld observations, checked all exact hashes and repeated known-PID absence. This audit authored the runner/parser and is **not** the separately required actual-result peer review. That separate review is now retained and agrees on the narrow result, while preserving the reference-stage ledger provenance gap.

## Scope that remains open

`containerDecoded`, `exactRgbMatch` and `qualifiedNativeFixture` are true for this fixed run. `stripCountConventionIndependentlySettled` and `universalFormatValidityAsserted` remain false. JIF513/514 may allow reading without independently demonstrating the entropy strip-count/EOI convention; no additional/no-JIF visit was silently introduced. Original unqualified construction artifacts and nine structural controls remain historical, unchanged records.

This does not yet demonstrate LeviathanText's public C# decode/band/snapshot behavior, managed old-JPEG security, A20/A22 policy composition, model compatibility, a representative OJPEG corpus, supported RID behavior or production migration. The next proposal is a separately reviewed bounded whole-path fixture qualification, not a policy/code adoption or resource rerun.

Evidence root: `.artifacts/experiments/sec01-owned-ojpeg-qualification-v1/`. Native result SHA256 `19896eca76501cfd6cc7644cd826c7f5a1781c366b47b7141d61605ae453b101`; attempts SHA256 `46cbb9d76c2b6a7f582c78743b6b282351b5df41fa87b69850f00937ebd27243`. `operator-audit-native-v1.json` records the source-author audit and its at-the-time peer-review requirement; the separately linked report now supplies that review. No additional image-codec calls, training or production changes occurred during this audit.
