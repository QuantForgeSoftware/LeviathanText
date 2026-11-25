# Source-only fresh DEFLATE workspace hypothesis

The closed A21 large-input archive comparison remains failed: median49.659ms versus A16's39.401ms (+26.03%), with managed allocation5.329 versus23.429MiB. This proposal does not retune/repeat that campaign or attribute its wall-time difference to a particular method. The retained source/observations support one separate allocation hypothesis; a new candidate has not been implemented, built or measured.

## Retained observations and source arithmetic

The two A21 large visits became faster in their last measured calls, while their earlier samples remained around50ms. Retained evidence suggests tiered/background compilation or codec-state phase as possibilities, but actual inherited CLR tuning was not fully captured. There is no method profile or causal proof in those samples. Do not discard the slow calls, change warmup after seeing results or call later samples the original campaign's accepted result.

The source establishes a concrete repeated allocation independently of that uncertainty. `DeflateCodec.ZIPPreDecode` calls `ZStream.inflateInit()` for each strip/tile. That replaces the Inflate state and constructs a new InfBlocks. Its two principal arrays are a32,768-byte window and4,320 `int` Huffman slots (17,280bytes), or50,048 array-payload bytes per segment, before object/array headers and smaller state. Both A16 and A21 share this codec; repeated allocation alone does **not** explain their differential latency.

For the registered6MP image's96tiles, reusing those two arrays after the first segment would model4,754,560 avoided payload bytes (95×50,048). This conservative model counts only the95 reuse opportunities after the first tile; it does not count any additional setup/first-predecode opportunity. Actual initializer call counts have not been instrumented. It is a source arithmetic target, not a measured allocation saving or promise of faster decoding. It accounts for much of A21's remaining managed allocation and motivates a separately qualified candidate.

## Concrete candidate with fresh-state semantics

Do **not** replace `inflateInit` with ordinary `inflateReset`. Reset retains historical window/Huffman bytes and other state; malformed/recoverable input may observe a difference. The existing source-only rejection of that shortcut remains valid.

Instead, an isolated next fork could introduce an internal TIFF-specific initializer that captures only the previous exact-sized window and Huffman arrays, clears their **entire** extents, then constructs new Inflate and InfBlocks objects with those zero arrays. All other fields, arrays, code tables, counters, mode/check/dictionary/marker state and error behavior must follow the same fresh constructors as before. The existing public/default initialization API remains unchanged. An absent, freed or wrong-sized prior array takes the original fresh-allocation path. Cleanup/encode transitions remain original; no process-global pool or cross-decoder buffer is introduced.

This has a precise falsifiable preservation argument: the reused arrays are zero-filled like new arrays, and all remaining state is newly initialized. It avoids treating state reset as fresh construction. Before accepting that argument, an independent source review must confirm that no old object/alias, concurrent operation, external state or callback can access the reused arrays after replacement. TIFF/ZStream per-instance synchronous use is the intended scope, not a new thread-safety guarantee.

Likely changed vendor files are `Internal/DeflateCodec.cs`, `zLib/ZStream.cs`, `zLib/Inflate.cs` and `zLib/InfBlocks.cs`, plus a separately labeled fork version. Root must approve that larger maintenance patch and pin exact source/build/binary closure. Do not compose the separate A20 OJPEG policy at the same time; preserve factor attribution. Do not alter production or the now-qualified A22 workspace experiment.

## Acceptance before resource claims

1. Freeze current fork5, candidate fork6, exact A21/A22 owner source, toolchain, relevant explicitly named CLR tuning and identical managed/native graphs. Record only nonsecret runtime settings; never dump ambient environment/credentials.
2. Generated sequential-stream controls must compare fresh-init baseline and candidate byte-for-byte in outputs, input/output counts, return/error state and diagnostics. Seed the prior workspace with nonzero data. Cover dynamic/fixed/stored blocks, empty/dictionary/checksum/truncated/backreference/corrupt streams, mixed valid/invalid/valid order, varied sizes, early/partial reads, disposal and encoding transitions. Include independently constructed malformed cases where stale history would differ. Source counts must prove the full arrays are cleared and old state is not retained.
3. Reuse the frozen exact TIFF acceptance/pixel/snapshot/late-strip/tile/Predictor/BigTIFF cohorts, preserving warnings/errors, recoverable decisions, source/first-frame identity and all preexisting negatives. An allocation-only microbenchmark does not close pipeline correctness.
4. Only after root grants an exclusive quiet window, prospectively register a matched process comparison. Retain every cold/warmup/measured call and exact old A21 failure. New candidate versus A21 assesses this change; an additional old TargetSize1/A16 arm is needed before claiming the earlier legacy gap is repaired. Freeze thresholds/order/repetitions before runs and measure CPU, managed allocation, sampled RSS and strict output decisions separately.
5. Report failure/inconclusive if allocation improves but latency/compatibility gates fail. Do not infer native/process/total memory or untested RID performance from buffer reuse.

Source pins and arithmetic are retained in `.artifacts/experiments/sec01-a22-workspace-v1/fresh-deflate-workspace-source-hypothesis-v1.json`. No new decoder, process campaign, model, corpus, provider or training operation was run for this proposal.
