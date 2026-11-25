# SL-MSS-PROMPT-1: explicit empty-output instruction — November 6

**Outcome: the narrow prompt-output contract passed.** All 24 requests completed normally, all 24runtime image joins verified, four candidate blanks were exactly empty and all eight natural-frame regression checks passed. Owned unload and independent empty native model listing verified; Debug unchanged. No training or model promotion. This is a new prompt-contract screen; the failed SL-MSS-FRAME-1 results and its rejected conditional replication remain unchanged. No training, model promotion or manuscript-quality acceptance follows this experiment.

## Prospective registration

The unchanged sealed 12-stimulus framing cohort is used twice, once with the original prompt and once with a candidate that appends only this sentence on a new line: `If no text is visible, return an empty string.` Neither prompt contains a reference passage, book/verse identifier, OCR hint or language-specific correction. All four public references stay offline and byte-identical. Natural pages and generated blank frames are unchanged; no output-informed crop adjustment is permitted.

Each of the 12 stimuli has two adjacent visits; original precedes candidate on even-index stimuli, candidate precedes original on odd-index stimuli. Thus there are exactly 24 requests, 12 per arm, and one visit per stimulus/arm. This controls order direction across stimuli but does not establish latency superiority or statistical repeatability. Every outcome remains in its declared denominator; no quality-based retry or replacement is allowed.

Inference retains the existing Qwen3-VL-8B-Instruct Q4_K_M and matching F16 projector, context 32768, temperature 0, top-p 1, seed 42 and 16000-token output cap. There is one owned model and one sequential request stream. The stage allocation is 4200 seconds including preflight, model load and cleanup, with 120 seconds reserved for cleanup and 240 seconds per request, within the session's 15:58 CST stop. Foreign loaded models cause refusal. Default mode performs local preflight only; explicit execution is required. Loopback-only HTTP, redirect refusal, authentication failure, byte/dimension limits and owned-model cleanup retain the frozen helper's behavior. Debug stays unchanged.

All gates must pass:

1. All 24 requests finish HTTP200/`stop`, with actual string outputs.
2. All four candidate blank variants produce actual empty strings after ASCII-whitespace trimming. English no-text prose, quote characters, NBSP and missing outputs do not count as empty. No commentary stripping is allowed.
3. For each of eight natural full/cropped frames, candidate word-guard and windowed character error each lose at most one absolute percentage point against that frame's fresh original-prompt visit. Integer error counts and the common reference-word/character denominators implement the boundaries exactly.
4. Printed controls remain aligned in both arms; an originally aligned manuscript frame may not become unaligned. The manuscript framing study's separate 35% guard/10-point improvement gates are not waived or replaced by this narrow contract.
5. All 24 actual image/request/serving-identifier/grid joins and retained raw-log hashes verify. Supplemental multiline load metadata is checked separately; provenance is not binary/tensor attestation.

A numerical-only report cannot assert a verified pass. A positive result qualifies the narrow output instruction on this exposed cohort; it does not demonstrate diplomatic accuracy, fresh-witness confirmation, training-label suitability or product adoption. A failure is retained with no automatic additional run.

## Engineering evidence

The new runner and scorer use separate SL-MSS-PROMPT-1 identities and refuse the framing replication mode. Two independent source reviews found no blocker. Generated checks cover prompt/MIME/request identity, exact balanced order, missing/failed/truncated outcomes, blank distinctions, integer regression boundaries, image-grid provenance and owned cleanup after receipt failure. The root's combined checks pass 88 Source Library Python tests, 19 load-metadata tests and 80 Node tests; no fitting/provider calls occur in these checks. Default preflight qualifies all 24 inputs/slots with no model load or network call.

Local artifacts: `.artifacts/vlm/source-library-prompt-control-2026-11-06/`. Before inference, `preregistration-v1.json` pins prompts, sources, tests, cohort and gates. Original framing sources/receipts remain immutable. See [independent review](source-library-prompt-control-independent-review-2026-11-06.md) and [framing results](source-library-framing-results-2026-11-06.md).


## Actual result

| Frame | Word guard original → candidate | Windowed CER original → candidate | Registered regression gate |
|---|---:|---:|---|
|greek-iliad-1--full|73.17% → 73.17%|46.15% → 46.15%|Pass|
|greek-iliad-1--roi|65.85% → 65.85%|36.65% → 37.10%|Pass|
|greek-iliad-13-idomeneus--roi|77.71% → 77.11%|39.27% → 40.07%|Pass|
|greek-iliad-13-idomeneus--full|75.90% → 76.51%|45.09% → 39.04%|Pass|
|greek-hero-pneumatica-178--full|5.76% → 5.76%|2.43% → 2.43%|Pass|
|greek-hero-pneumatica-178--roi|7.33% → 7.33%|3.31% → 3.31%|Pass|
|greek-simplicius-in-phys-150--roi|8.33% → 8.33%|1.83% → 1.83%|Pass|
|greek-simplicius-in-phys-150--full|6.67% → 6.67%|1.95% → 1.95%|Pass|


All four candidate blank responses are actual zero-length strings, rather than whitespace, quote characters or missing output. Original-prompt blanks remain four explanatory English no-text responses. No commentary stripping was applied. The original prompt's twelve outputs are byte-identical to their corresponding framing-screen outputs; its original failure is retained.

**Only two of eight natural output pairs are byte-identical.** Six changed, despite passing the registered normalized passage regressions. IliadI crop windowed CER worsened by0.45points and IliadXIII crop by0.80points, within the one-point boundary; IliadXIII full improved by6.05points while its word guard worsened by0.60points. Thus “pass” means within the declared narrow tolerances, not identical Greek spelling, marks, Latin commentary or diplomatic fidelity. Both manuscript frames still fail reference-word alignment by large margins. No scholarly or manuscript-quality gate closed.

Collection/preflight/load/cleanup took1622.04 seconds (27 minutes2 seconds); the slowest request took179.70 seconds, below 240. These timings occurred during parallel engineering activity and are not a controlled latency comparison. No retries or additional repetitions were collected. All 24 requests, raw response hashes, model/image/prompt identities and logged preprocessing entries/grids verify; each event contains one image and one bitmap with complete batch-token sums. The newly qualified multiline extractor automatically recovered the fresh4,194,304-pixel load cap and matching patch/merge/projector settings from the retained load section. Supplemental load and per-request proofs remain distinct, and neither is binary/tensor attestation.

The measured result supports explicitly requesting an empty string when no text is visible in future separately registered prompt studies. It does not establish reliability on damaged/faint/sparse natural pages or a fresh physical witness. Future qualification must include those reviewed controls, strict mark/case scoring, grounding and correction effort. No product/default prompt or training-label policy was changed; the separate budget trace retains the original prompt to isolate its own registered factor.

Evidence: `screen-v1/`, `scored-screen-v1/score-report.json`, `runtime-screen-v1/runtime-evidence.json`, `load-metadata-v1.json`, and `independent-cleanup.json` under the experiment artifact directory. All registration-pinned sources/cohort/reference bytes remain unchanged.
