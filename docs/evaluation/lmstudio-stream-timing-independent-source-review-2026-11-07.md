# Independent streaming timing source review

**Current reviewed runner:** `ffe06391ee55ecd23bd821731a25ae186dcbc770e51b8fcf2a178f8f398744e0`. The corrected final source passes **96 independent generated controls**,0failures/0skips. Base/auth pins remain unchanged. The earlier444b candidate and92-control assessment below are historical and superseded by the owned-response gate correction; neither candidate has been executed by this reviewer.

## Final owned-response identity correction

Root independently reproduced three cases where the original transport accepted missing responseid, missing model or a stable wrong model as success. Stable stream identity alone did not bind the response to the requested owned instance. The final source now requires nonempty bounded response/streamid and model fields, exact stream/canonical identity agreement and model equality to the registered owned identifier before writing any final response or ledgerraw_text. Refusal sets responseIdentityVerifiedfalse and semanticstreamCompletefalse; guarded raw/partial evidence remains supplemental and cannot rescue the row. Positive study completion additionally requires all twelve identityVerifiedtrue ledger rows.

This reviewer examined that exact delta and independently reran all three suites:96pass/0fail/0skip, receipt `.artifacts/vlm/lmstudio-stream-engineering-2026-11-07/independent-source-controls-v2.txt`. No blocking issue remains on the corrected source. Real endpoint identity behavior, guarded runtime joins/cleanup and scholarly acceptance remain separate gates.

## Initial candidate review — historical, superseded


The initial SL-MSS-BUDGET-STREAM-1 tooling received the source/generated-control assessment below; its response-identity omission was subsequently corrected as recorded above. Approval is for a fresh, root-admitted bounded diagnostic only, not actual endpoint compatibility, runtime resource acceptance, image-grid application, OCR quality or adoption. This reviewer did not read the token file or mutable original logs, contact a provider, load a model, send an image or train.

## Source pins and deltas

- `scripts/run-lmstudio-budget-stream.mjs`: `444b4554490de4dd7da7440ce98e13fd3ebf412ca5db20aa447d729a1135be13`
- `scripts/run-lmstudio-budget-stream-base.mjs`: `f2a4630072a104f5adc62d82094f1cfcafcd176daba18448c328898542451588`
- `scripts/run-lmstudio-budget-stream-auth.mjs`: `6d2e270f9800d52541159922f1a1a1059c1ec859cfc5010f14349c251913bfb6`

Direct comparison with frozen budget-v2 shows that the new lifecycle helper changes only comments and the whole-campaign default/ceiling from5400to9000seconds; its auth copy changes comments, that helper import/pin and default. No original source or earlier result is changed. The new subclass declares its distinct stream/order/deadline protocol. It preserves all sealed-image/model/projector/SDK/native pins, explicit token-file admission, fixed loopback endpoints, native configuration-file-disabled/one-slot identity gates and scoped model cleanup.

## Reviewed boundaries

- Fatal incremental UTF8; bounded10MB total bytes and1MB frame/event; LF/CRLF and data framing; one assistant choice; explicit refusal of unsupported delta fields, identity drift, malformed framing, missing finish/DONE/HTTP end, or events after DONE. Optional usage does not substitute for completion.
- Exact nonstream payload preservation except `stream:true`; same original prompt, image bytes and decoding. Both prospectively fixed orders put manuscripts before blanks/prints; all twelve rows exist before dispatch.
- Independent600-second absolute and inactivity request deadlines, outer cancellation/late-result gate, bounded10-second client settlement and explicit unknown settlement. A terminal result arriving after an outer refusal remains supplemental partial evidence; it cannot turn the row into Completed. Client receipt phases are distinguished from exact server prefill/first-token timing. Node RSS sampling is explicitly client-only, not backend/GPU or true peak.
- Parsed-event and bounded cross-delta checks plus full raw/assembled-state credential checking before persistence, including declared complete token/passkey and known encoded forms. Credential-bearing raw/partial bytes are withheld; provider errors remain fixed diagnostics. This is not arbitrary covert-encoding detection.
- Bounded load/getter/late-load handling, SDK unload/native fallback, both loaded-model listings, source/input closure, receipt-failure paths and mandatory distinct stream completion. Parent lifecycle/auth success alone is insufficient. All source/hash bindings and twelve known-settled normal rows remain required.

A transport-complete stream with `finish_reason:length` is still a Truncated ledger row and stops collection; `stream.complete`/`partialOutputOnly` alone must not be read as normal-stop acceptance. The authoritative boundary is the distinct stream completion plus ledger/sidecar consistency, source closure and independent runtime/cleanup audit.

## Verification

The reviewer independently ran the final three generated suites: **92 passed,0 failed,0 skipped**. The receipt is `.artifacts/vlm/lmstudio-stream-engineering-2026-11-07/independent-source-controls-v1.txt`. Cases include framing/fragmentation/Greek UTF8, response/frame bounds, malformed events, known credential encodings and cross-delta echoes, missing terminal frames, stalled/disconnected/aborted streams, late accepted results after outer cancellation, exact payload/order, default no-token/no-provider behavior, native false-mode/slot refusal, foreign preservation, load/request settlement, source drift and mandatory receipt failures. These doubles cannot establish real server framing or performance.

No blocking source issue was found. Before execution, root must pin the exact source/config/tests, pass actual default preflight, refresh idle/resource/remaining-owner-time admission and freeze the fresh directory/deadlines. After execution, hand the independent evaluator only credential-guarded immutable logs and public receipts; qualify actual client/server closure, request/image/grids, both caps, all failures and final owned absence. No retry, silent parameter change, model promotion or training follows from this review.
