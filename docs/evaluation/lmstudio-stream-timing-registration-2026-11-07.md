# SL-MSS-BUDGET-STREAM-1 — prospective streaming timing diagnostic

Status: tooling prepared with generated controls only. Root must independently review, run actual-input default preflight, freeze a fresh timestamped resource/source admission and authorize the actual execution directory before any model call. This author did not read an owner credential, query LM Studio, load a model, send an image, inspect mutable original logs or train. Earlier source studies and their complete denominators remain frozen.

## Problem and isolated changes

The prior corrected nonstreaming twelve-slot trace closed **8Completed / 1Failed / 3NotAttempted**. The8k Simplicius print reached its registered240-second deadline. Its actual image grid was larger, but no complete HTTP response was admitted. Server logs observed after client cancellation cannot retroactively make that request complete. These are engineering timing questions, not evidence that the transcription was wrong, memory failed or decoding looped. [Prior actual review](lmstudio-budget-trace-v2-actual-independent-review-2026-11-06.md).

This separately identified route preserves the same sealed six full frames, model/projector, full SDK tree, 32k context, GPUmax, one prediction slot, explicit4,096/8,192 image-budget override and actual native configuration-file modefalse. Preserve original prompt, temperature0/top-p1/seed42 and max output16000. Only the wire `stream` flag changes from false to true; no `stream_options`, prompt, resize or additional request field is inserted. LM Studio's [official compatibility contract](https://lmstudio.ai/docs/developer/openai-compat/chat-completions) lists `stream` among supported payload fields. Requested support remains distinct from actual endpoint qualification.

The new study also prospectively changes the request ceiling to **600 seconds equally in both arms**, the source order, and whole-campaign maximum to **9,000 seconds**. These are declared methodological changes, so this is not a same-stack latency replication of the earlier study. It must not be described as one factor isolation of image budget against the old nonstreaming runs. No mid-request deadline extension or adaptive retry.

## Fixed order and denominator

Two unique owned model instances, budget4096 then budget8192, unloaded and verified between arms. Within **each** arm use this exact order:

1. Iliad I (`greek-iliad-1`).
2. Iliad XIII (`greek-iliad-13-idomeneus`).
3. Uniform blank (`blank-uniform`).
4. Textured blank (`blank-textured`).
5. Hero178 (`greek-hero-pneumatica-178`).
6. Simplicius150 (`greek-simplicius-in-phys-150`).

All twelve slots exist before execution; sources are never changed using observed outputs. Both manuscript requests therefore precede the previously slow print in the8k arm. A load/readback/transport/parser/receipt/non-normal-finish failure stops collection and leaves unsent rows `NotAttempted`. All failed, truncated and untouched outcomes remain visible. No repeated image is admitted automatically and partial text is never called an empty completion.

## Frozen candidate sources and default preflight

| Source | SHA256 |
| --- | --- |
| `scripts/run-lmstudio-budget-stream.mjs` | `ffe06391ee55ecd23bd821731a25ae186dcbc770e51b8fcf2a178f8f398744e0` |
| `scripts/run-lmstudio-budget-stream-base.mjs` | `f2a4630072a104f5adc62d82094f1cfcafcd176daba18448c328898542451588` |
| `scripts/run-lmstudio-budget-stream-auth.mjs` | `6d2e270f9800d52541159922f1a1a1059c1ec859cfc5010f14349c251913bfb6` |

The base/auth lifecycle copies differ from their frozen v2 sources only in comments, source import/pin and the bounded whole-campaign ceiling/default9000 instead of5400. Request streaming,600-second request handling, same-order arms and distinct completion are implemented by the new subclass, leaving prior implementations/results unchanged. New helpers are imported by the top-level stream runner; operators should not use the helpers' standalone entry points as this study's runner.

The original config remains `.artifacts/vlm/lmstudio-runtime-control-2026-11-06/budget-trace-config-v2.json`, SHA256 `80dda523ec4c0b074e86f1456444ca5aca989aea6599b2af2939ba9b91388e0b`. Its protocol identifies the trusted original input configuration; the new plan and stream summary identify `SL-MSS-BUDGET-STREAM-1`. The prior895-file SDK inventory, cohort/model/projector and installed CLI pins are rechecked before credential/SDK access and after cleanup. This remains a sealed-cohort runner, not a generic untrusted-image decoder guarantee.

Default mode performs full pinned local preflight only: no credential path access, SDK import, native command, model or HTTP call. Root must run it on actual files and a fresh output directory before a separately registered execution. Require fresh SDK/native idle lists, host64GiB/atleast50% reported system memory free and enough remaining owner-authorized time before05:00CST. These are sampled admission indicators, not backend/GPU peak guarantees. Only root handles the already supplied explicit token file; no ambient lookup, permissions change, credential-store discovery or internal-client identity.

## Timing, framing and bounded ownership

The wire adapter uses one fixed loopback `POST /v1/chat/completions` with explicit Bearer token and no redirects/retries. It admits only HTTP200 `text/event-stream` and one choice at index0 with assistant text/reasoning-content deltas. Unsupported tools/delta fields and ambiguous identity drift refuse. UTF8 is decoded incrementally with fatal errors, supporting LF/CRLF and ordinary SSE data framing. Bounds:10MB total received before refusal,1MB per event/frame. Received and retained byte counts are separate.

The request has a600-second absolute deadline plus the same ceiling on inactivity. The outer lifecycle watchdog aborts at its registered request ceiling and allows at most10seconds for client settlement before scoped model cleanup. A late transport result may retain guarded supplemental partial evidence; `outerGateRefused:true` prevents admission even if it contains finish/DONE. Additional settlement is not additional inference authorization. Unknown settlement blocks later requests and is reported explicitly.

Client receipts record transport start/settlement UTC, headers, first byte, first data event, first/last nonempty content delta, finish, DONE, HTTP end, event/delta counts and largest observed content gap. These are client observations. First content is not an exact first-model-token or server-prefill timestamp; TCP/server buffering and instrumentation can contribute. Client sampled RSS maximum is explicitly this Node process, sampled at start/chunks/settlement, not a true process peak, backend process RSS, GPU pressure or resource acceptance. Root may separately attribute guarded server prompt-progress and process-memory evidence without conflating these clocks/metrics.

Normal completion requires client-admitted HTTP end **and** finish_reason `stop` **and** `[DONE]`, all within the client gate, with a complete known transport settlement **and** a nonempty bounded response id/model, exact SSE/canonical identity agreement and response.model equal to the registered owned requested identifier. A missing/foreign identity is Failed even when source transport reached its terminal frames. Raw bounded SSE bytes are preserved separately from reconstructed JSON. `responseFormat:'SSE-reconstructed-json'` makes the latter's origin explicit. Partial/aborted output lives only in stream sidecars; it never becomes a completed row's `raw_text` or final response. `length` and other terminal reasons remain non-normal and stop collection. A server-side stop after client abort never rescues the row.

Both arms retain bounded120-second load,20-second getter/readback,10-second uncertain-load settlement,120-second final cleanup reserve and TTL900 safeguards. Whole campaign max9000 includes cleanup; the full12 worst-case600-second requests plus bounded loads/readbacks/closure fit below that maximum with additional margin, but an actual owner stop can require a smaller whole budget and must preserve untouched outcomes. Never dispatch when a complete600-second request interval plus reserved cleanup is unavailable. SDK/native identity, path, vision, context, parallel1, exact override echo and explicit native engine-config modefalse must match before images. Omission of the privileged empty field is not proof inherited file mode is disabled. Public SDK projection does not attest backend environment absence.

Cleanup is unconditional per attempted owned instance: SDK unload, bounded native fallback targeting only that identifier, SDK/native absence, known load settlement and separate operator final native listing. Foreign models are never unloaded. Keep Debug unchanged; do not edit saved load/security/default settings or use a replacement backend. No training.

## Credential boundary and independent completion

The existing explicit-file authentication implementation protects SDK metadata and canonical HTTP response bytes. The stream adapter additionally checks parsed events, bounded cross-delta tails and **the complete retained raw stream and full assembled content/reasoning state before persistence**. Known complete token/passkey, Base64, percent and ASCII Unicode encodings refuse export. On credential echo, raw/partial text is withheld and only fixed diagnostics/timing counters remain. This is not detection of arbitrary covert encodings. No arbitrary provider error messages are printed/stored.

A successful parent `auth-completion.json` is necessary but **insufficient**. This study requires **positive `stream-completion.json`** with protocol `SL-MSS-BUDGET-STREAM-COMPLETION-1`, exact current stream-summary, parent auth-completion, plan, ledger, closure and admission hashes, all source pins, no receipt errors and twelve completed known-settled stream rows. Parent lifecycle summary retains its historical base protocol; `stream-summary.json` and the new completion are the authoritative study boundary. Never use the old budget extractor as a passing proof for this distinct stream/order/deadline protocol.

Root must guard mutable Debug logs using the same explicitly admitted file and existing hash-pinned log guard, then hand the evaluator only immutable credential-checked snapshots and public receipts. Actual load caps and twelve grid/request/image/terminal-response joins are still required independently. All six paired image grids must increase; MSS/page-sized blanks ratio≥1.8 and prints strictly increase, with no full8k-fill requirement. Required loader cap4194304→8388608pixels, patch16/merge2/min8192 unchanged. No quality/adoption/training claim follows from successful transport or a larger grid.

## Generated verification and remaining gates

96 generated controls pass: the copied30-base/21-auth regression selections plus45 stream-specific controls. They exercise fragmented Greek UTF8/CRLF/multiline framing; optional usage; stage timing; strict finish/DONE/end; bounds; malformed/identity/tool input; credential encodings and split deltas; stalled/disconnected/aborted requests; late HTTP terminal results after an outer deadline; exact decoded payload difference; all12 source order; default no-token/no-provider preflight;9000 ceiling; unchanged native false-mode/slot admission; foreign model preservation; scoped unload fallback; late/unknown load and request settlement; cancellation; source drift; output/mandatory-completion failures. Generated input/SDK/model/native files are fake and cannot establish real endpoint support or performance.

Receipts/pins: `.artifacts/vlm/lmstudio-stream-engineering-2026-11-07/`. Actual input preflight, independent source review, timestamped resource/stop admission, real stream compatibility, guarded runtime logs, actual backend/process timing and full matrix remain unexecuted by this author. No implementation or test changed original benchmark sources, source images, transcriptions, geometry, splits or specialist decisions.

### Transport completeness is not normal-stop acceptance

`stream.complete` and sidecar `partialOutputOnly` describe admitted **transport-terminal closure**, not a scholarly or normal-stop result. For example, a valid finish_reason `length` followed by DONE/end can have `stream.complete:true`, `partialOutputOnly:false` and a retained reconstructed terminal JSON, while the ledger is **Truncated**, has no accepted `raw_text` and the campaign is negative. Acceptance requires the conjunction of ledger `Completed`, finish_reason `stop`, verified owned response identity, stream completion, known settlement and every binding/lifecycle gate. Never use `partialOutputOnly` alone as an acceptance predicate.

## Prospective response-identity admission amendment

The initial unexecuted candidate source `444b4554490de4dd7da7440ce98e13fd3ebf412ca5db20aa447d729a1135be13` and its92-test review remain historical; its exact source is retained privately as `stream-source-444b4554.mjs.txt`. Root found that optional decoder identity could reach a Completed runner row without matching the owned requested instance. Three generated otherwise normal stop/DONE/end cases reproduced the defect (missing id, missing model, foreign model); before controls are retained with exit1. No actual input preflight or provider execution used that candidate.

The amended source now requires a nonempty bounded id/model (max1024 UTF16codeunits), exact SSE-state/canonical JSON identity agreement and response.model exactly equal to the row's owned modelIdentifier **before** writing any final response or raw_text. Missing/mismatched identity marks the row Failed with fixed diagnostics and responseIdentityVerified:false; effective streamComplete/sidecarcomplete become false and partialOutputOnly:true. sourceTransportComplete may remain true as supplemental framing evidence. RawSSE/partial text can remain guarded supplemental evidence but cannot satisfy completion. The decoder utility stays general; this admission is mandatory in the runner.

The new mandatory stream-completion success additionally requires all twelve rows' responseIdentityVerified:true. Normal generated fixtures now report the owned request model.96 controls pass, including the three regression cases and bounded/stable canonical/SSE identity checks. All44 retained completed actual nonstreaming responses (8budget-v2/24prompt/12framing) have nonempty bounded ids and model exactly matching their owned ledger identifier; this consistency check reads only retained public receipts, not credentials or mutable logs, and does not establish actual SSE endpoint behavior. Source/test pins and the hash-bound retained-response check are in source-pins-v2.json and previous-response-identity-audit-v1.json. New peer review is required; the historical444b approval does not approve this amended source.

Amended-source peer review complete: [independent source review](lmstudio-stream-timing-independent-source-review-2026-11-07.md) pins `ffe06391ee55ecd23bd821731a25ae186dcbc770e51b8fcf2a178f8f398744e0`, independently reruns96controls and finds no blocker. Root actual-input/resource/time admission remains required; no actual provider call occurred in this engineering task.
