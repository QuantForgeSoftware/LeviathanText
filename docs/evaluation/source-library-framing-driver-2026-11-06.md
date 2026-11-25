# Source Library framing driver — 2026-11-06

Implemented a **separate `SL-MSS-FRAME-1` driver**, `scripts/run-source-library-framing.py`, for the approved 12-condition screen and explicitly gated 24-condition replication stage. This preparation performed **no inference, model loading/unloading, daemon query, training, acquisition or runtime installation**. The actual final cohort was checked locally in default preflight mode; all process/HTTP execution tests use generated fixtures and fake commands.

The existing 44×3 replay script and schema remain unchanged, SHA-256 `561be620cc98ba78626780a72348d933d20a046637837919a7e129ea68bd2447`. The new driver imports that exact reviewed module for process-group deadlines, loopback curl requests, pinned reads, command receipts and scoped cleanup; it refuses a changed helper hash. It does not route through the C# 4MP PNG/120-second VLM path.

## Cohort and admission

The pinned final manifest is `.artifacts/vlm/source-library-framing-2026-11-06/cohort/manifest.json`, SHA-256 `ba7f9f830aa376b2e5376a3f89987fc12b9d22fcf06d25325416b1c2deac1ed5`. The separate reference file remains outside the driver; it is **never opened** by this implementation. The driver reads only reference SHA-256 identifiers in the condition manifest, not target text.

The manifest contains precisely six source pairs: two Rouse manuscript pages, Hero178 and Simplicius150 printed controls, and uniform/textured generated blank families; every source has full and ROI frames. Twelve unique stimulus IDs and complete pair membership are required. Role, blank-family, expected-empty and reference-hash contracts are checked. Natural full frames preserve the source JPEG bytes; blank full frames preserve their generated PNGs; ROIs must be PNG.

Admission verifies:

- Exact encoded SHA-256/byte length, JPEG or PNG signature **and matching MIME**, dimensions, RGB mode, and no unacknowledged EXIF rotation. There is no TIFF/other-codec fallback.
- **40,000,000 encoded bytes / 80,000,000 pixels per image**, checked before full pixel allocation. These are individual admission limits, not a total process-RSS bound. Actual sealed assets are below them, including the approximately21MB blank PNG.
- Integer half-open crop bounds and scale1 transform. Full bounds must be exactly the source frame. Each source and output decoded-RGB digest is checked, and the derived pixels must equal the exact source crop. The JPEG decoder and Pillow version are recorded; no upsampling, rotation, contrast or color-policy substitution is introduced.
- Pair source/reference provenance agrees; changed files are refused. Every request rechecks the exact encoded bytes it sends, and input encoded closure is checked after model cleanup. The closed cohort includes no accepted transcription labels.

Actual sealed-cohort default preflight v1 passed in approximately9.2seconds with **12 NotAttempted rows, zero commands and no load attempt**. This is local admission evidence, not a live-model acceptance or performance benchmark. The final source has an additional v2 preflight/plan receipt under the engineering directory; use the final source manifest for its exact fingerprints. Preflight output/model identifiers must not be substituted for a later live execution plan.

## Screen execution and fixed inference

Default behaviour is **preflight only**. An explicit `--execute` and a fresh output directory are required to admit calls. Inputs/model/projector are supplied with explicit SHA-256 pins. Registered execution must use the original Qwen3-VL-8B Q4_K_M and matching F16 projector; model-key/path/vision/context admission and all hashes are recorded. The model is loaded with a generated identifier, context32768/GPUmax; requests use the unchanged original prompt, temperature0/top-p1/seed42/max output16000. Per-row `modelIdentifier` records the actual instance. No reference, book title, condition name or OCR suggestion enters the prompt.

The HTTP path is the fixed loopback endpoint, no redirects/proxies/credentials or remote acquisition, via the existing bounded curl implementation. JPEG and PNG receive correct data-URI MIME types. Only HTTP200/string output/`finish_reason=stop` is Completed; length is Truncated, other finish reasons remain explicit. Known blank fabrication or an unsuccessful completed condition does **not** skip later screen conditions: the full screen is collected unless integrity, authentication, redirect, unknown transport, deadline or receipt failure stops it. A timeout has unknown daemon completion and is never automatically retried.

All twelve screen rows retain original condition identity, slot0–11, repetition1, status, raw response/output, request/image/response hashes and elapsed time. Screen completion is **not** a numerical/runtime gate pass. Four empty-output controls are graded separately by the offline scorer; an empty reference cannot yield an automatic passage-score pass.

## Replication gate and campaign budget

Replication is a separate explicit stage. It requires pinned screen plan/ledger, `SL-MSS-FRAME-1-GATE-1` pass receipt, `SL-MSS-FRAME-RUNTIME-1` sidecar, numeric report and scorer-source hash. The driver does not run the scorer or import/vendor its external metrics library.

Before any new model admission, it checks:

1. Cohort/model/projector/fixed inference parameters and exact twelve screen identities match. All twelve are HTTP200/stop Completed, blank strings are actually empty after ASCII whitespace trimming, and natural positives are nonempty.
2. Prior request bytes reconstruct to their recorded hashes; prior raw responses hash correctly and match the ledger. Their exact rows and verified bytes are preserved in the new output.
3. The score report attests both numerical and runtime pass, has12planned/12normal/4empty blanks, and its input bindings match the gate. Semantic manuscript/print thresholds remain the responsibility of the pinned offline scorer and owner approval.
4. Runtime evidence is `complete:true`, binds the same cohort/plan/ledger, has exactly twelve unique slot/request/model/image identities, positive integer grid dimensions whose product equals imageTokens, and one preprocessed/bitmap entry. Records join by identity rather than array order. Actual pinned raw-log files are read/hash-verified. This checks supplied evidence consistency; it is not an independent reimplementation of log extraction or a daemon attestation.

The stage appends **24** new rows: repetition2 in reversed screen order (slots12–23), repetition3 in original screen order (24–35). It never reissues the first twelve. A failed/unknown replication invocation is not automatically resumable or retried. Preserve it as incomplete and obtain explicit protocol review rather than launching it again from the same gate. The driver is not a durable cross-process scheduler or server-side exactly-once receipt system; the owner must keep one registered execution per stage to maintain the36-call campaign cap.

The **90-minute maximum is one whole campaign**, including screen preflight/load, offline scoring/approval gap and replication, with at least120seconds reserved for cleanup. The screen pins UTC start/deadline; replication adopts that same deadline and clamps its active monotonic budget instead of resetting90minutes. Request children never exceed240seconds. A pre-slot admission guard retains untouched rows when insufficient request time remains; payload preparation still consumes the campaign budget. The worst-case36×240seconds exceeds90minutes, so completion is not promised and incomplete results remain visible.

Owned model cleanup runs before final receipt writes. It targets only the generated identifier, verifies absence separately and requires successful unload/verified absence for execution success; writer failure cannot skip it. Foreign models prevent admission and are never unloaded. Client child processes are scoped/reaped through the reviewed helper. SIGTERM unwinds into cleanup; repeated SIGTERM does not interrupt that reserve. **SIGKILL/host/interpreter failure, blocked filesystem/native image work and daemon-side cancellation are not universally guaranteed away**. Keep an outer owned-run watchdog and inspect actual cleanup receipts.

## Verification and handoff

The combined metadata/fixture command is:

```sh
python3 -m unittest discover -s scripts/tests -p 'test_source_library_*.py' -v
```

**62 tests passed**: the prior40 controls plus22 framing controls. New controls cover default-no-process mode, correct JPEG/PNG payloads, exact source/crop pixels even when a wrong crop is honestly rehashed, MIME/bounds/pixel limits, duplicates/missing cases, unknown outcome/denial/redirect failure, blank-screen collection, receipt/unload failure, foreign-model protection, gate/report/runtime/raw-log integrity, reordered runtime records, preserved screen rows, reversed/original replication order and shared campaign expiry. These use generated tiny images, fake HTTP/lms and the existing generated sleeper control only; no real provider/model request occurred.

Authoritative receipts/source closure are under `.artifacts/vlm/source-library-framing-2026-11-06/engineering/`. B's independent runner/scorer cross-review and root's execution registration remain required before live execution. The existing39-request dataset, previous44×3 schema and all original source/reference files are unchanged. No new framing-quality result, default preprocessing policy or model promotion is claimed.
