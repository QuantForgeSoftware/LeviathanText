# DERIV-02 metadata handoff ownership

The remaining full-decode and fallback-resize destinations now remain locally owned until their managed result wrapper is constructed and published. A small additive repair extends the existing per-call `BitmapConstructionProbe` and local transfer-flag/finally pattern; it adds no global hook, enum member, public signature or dependency. `Decode(string)` forwards to an internal `DecodeCore(path, null)` so permanent generated controls can observe the same handoff. Production uses null probes; ordinary branch/flag overhead has not been timed.

The repair covers bounded native full decode, bounded small ImageSharp fallback, bounded fallback resize (original plus scaled destination), and full `Decode` through native/fallback paths. Fallback ownership starts immediately after the bitmap factory returns and spans dimensions, integer-fit metadata and wrapper construction. The resized target has independent ownership; its original is always released unless directly handed to the caller. Exact native decode/resampling arguments, pixel operations, checksum/metadata values and existing exception mapping remain unchanged.

## Retained before/candidate proof

Evidence is in `.artifacts/experiments/deriv02-handoff-2026-11-10/`. Original main source and dependency/native bytes were frozen before preparation. Matched instrumented-old and candidate assemblies compile Imaging alone against the same captured dependencies. The old extraction adds identical per-call observations without adding the new ownership guards; it is explicitly not an untouched public binary.

Tiny generated PNG/JPEG/TIFF fixtures drive the proof. The actual TIFF fixture has no Skia codec and exercises the existing ImageSharp fallback. The unchanged original public binary first produced 15 fixture/full-decode/bounded records. Both extracted old and candidate results match those records exactly, including encoded hash, pixels, dimensions, scale, checksum and wrapper liveness.

Seventeen generated managed-fault cases retain destination wrappers and inspect their handles before test cleanup. All 17 old-extraction cases leave one or more captured owned destinations live; all 17 candidate cases promptly dispose every captured destination. Five successful handoffs per arm preserve the live returned bitmap and release non-returned intermediates. The controls observe failures before metadata work and after managed wrapper construction but before publication. They model exceptional control flow; no actual record-constructor OOM or native failure was induced.

Every case ran in its own owned process with a 15-second child wall bound and 64 KiB output caps. All children exited and were reaped. The three builds report zero warnings/errors; restore emits an existing host CSSM diagnostic, retained in logs. No resource/performance comparison was run. Registration, source/runtime/fixture hashes, raw observations and exact ordinary-public results remain preserved; old wrappers are deliberately disposed by the test after recording their failure state.

## Product verification and limits

After isolated evidence and root's conditional approval, integration checked unchanged source-baseline hashes and applied only the candidate `ImageDecoder.cs` repair plus `BitmapMetadataHandoffOwnershipTests.cs`. The product test build reports zero warnings/errors. Targeted existing ownership/format/preview tests plus the 23 new permanent controls pass **78/78**, zero skips/failures. `integrated-closure.json` binds source and actual TRX result elements. The initial sandbox test attempt was aborted by vstest's denied local communication socket; its receipt remains distinct from the successful approved native invocation.

These controls establish prompt wrapper disposal on generated managed exceptions after a bitmap factory returns. They do not establish actual OOM behavior, successful allocation before any wrapper returns, a native constructor/destructor fault, permanent native leakage, reduced RSS, universal timing or other-platform qualification. A native codec or ImageSharp owner throwing while an outer `using` unwinds a successful return remains outside this fault seam; broader native-cleanup behavior is not claimed fixed. Existing ImageSharp dependencies/advisories and prior imaging qualification/resource failures are unchanged. The parent DERIV-02/native/platform/resource gates remain open.

No provider, model, training, scholarly data, external photograph, imaging fork migration or competing decoder adapter was involved.

Root's integrated audited engineering gate (`.artifacts/engineering-2026-11-10-native-diagnostics-ownership/`) passes2,495tests with18intentionalNotExecuted, zero failures and a zero-warning/error Release build. Root independently reviewed the minimal product handoff patch and retained source/evidence. Whitespace-only cleanup is bound separately without replacing the earlier receipt. No resource/native-OOM claim follows.
