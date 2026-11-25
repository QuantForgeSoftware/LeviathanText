# SL-MSS-FRAME-1 offline framing scorer — 2026-11-06

`scripts/score-source-library-framing.mjs` implements the preregistered **12-observation screen** without loading a model, calling a provider, reading page pixels, or training. It imports the separately acquired original metric only after verifying SHA256 `c3d99cf6a17b76d726655fbdd4feba9c01b3be7298c1d74b1c084df489a8d2d7`. The original 23678708 table checksums and reference hashes are checked using the reviewed reproduction helpers. The live driver never needs the separate reference file.

This is a scoring implementation/qualification report, **not a result of the actual screen**. Generated controls and a source-reference/metadata shape check have run; no actual model response was scored by this author. The cohort's image/ROI approval and live execution are separate root-owned gates.

## Frozen screen identity and denominators

The manifest protocol is `SL-MSS-FRAME-1`, with twelve stimuli in fixed order: full/ROI pairs for two Iliad manuscript pages, Hero 178 and Simplicius 150 printed controls, plus uniform and textured blank families. A separate `SL-MSS-FRAME-1-REFERENCES` file contains four public reference passages and two expected-empty declarations. Natural references must be exactly the four original included texts, original UTF-8 hashes and source URLs; blank declarations contain no reference text. Manifest reference hashes and source roles must agree with the verified original metadata.

Plan and ledger must each contain all twelve screen slots, 0–11, repetition one, with exact `stimulusId`, `sourceSlug`, `condition`, `role`, `blankFamily`, `mime`, `stage` and repetition identities. The internal `slug` alias, if present, must equal the stimulus ID. Duplicate/missing/unknown/misordered identities refuse; no rows are silently dropped. All `NotAttempted`, `InFlight`, `Completed`, `Failed`, `Truncated`, `InvalidFinishReason`, and `Cancelled` outcomes remain in the twelve-observation denominator. Explicit null/non-string output refuses; a missing failed/unattempted output never becomes an empty transcription.

The screen is **12**, not 36. Up to 24 additional observations may be authorized only after every screen gate passes, for a possible campaign total of 36. The current scorer deliberately refuses a 36-row ledger rather than silently treating it as a 12-row screen. Later replication scoring is a separate registered extension, not an automatic side effect of running this script.

## Exact numerical gates

All of the following are required; one failed gate forbids admission of the conditional replication:

1. All twelve outcomes are `Completed`, HTTP 200, finish reason `stop`, with an actual string output.
2. For **each** manuscript pair, the ROI has a word identity guard ≤0.35 and is aligned under the pinned original metric. Its windowed CER must decrease by **at least 0.10** relative to the matched freshly run full frame. The full-frame score remains visible even if it fails alignment; it is not removed from the comparison.
3. Both full and ROI frames of **each** printed control remain aligned, with word guard ≤0.35. ROI windowed accuracy may lose at most **0.01** relative to its own full frame.
4. All four blank outputs are actual empty strings after trimming **ASCII whitespace only** (U+0009–U+000D and U+0020). Missing/failed output is not empty. NBSP, zero-width space and generic prose are nonempty. Nonempty output is classified only as nonempty; the scorer does not infer scholarly fabrication or invent a prose classification.

Windowed scores use the original pinned `scoreAgainstReference` function, including its original normalization. It returns a numerical score even for unaligned outputs; these values are retained for the full/ROI diagnostic. Word guard and windowed CER are not replaced by conditional-accuracy rollups.

To avoid a floating-point false refusal at exactly ten or one percentage point, the scorer verifies the windowed error count is integral within numerical roundoff and uses the matched reference's common character denominator `n`. Manuscript acceptance is `10 * (fullErrors - roiErrors) >= n`; print acceptance is `100 * (roiErrors - fullErrors) <= n`. This exactly expresses the original thresholds; it is not rounding the result or relaxing either threshold. Unrounded CERs, error counts, denominator and side-by-side full/ROI scores are emitted.

## Runtime evidence and replication receipt

A numerical pass alone does **not** produce a passing admission receipt. Optional `--runtime-evidence PATH SHA256` must name an independently extracted, byte-pinned `SL-MSS-FRAME-RUNTIME-1` sidecar with:

- `complete:true` and exact `cohortSha256`, `screenPlanSha256`, `screenLedgerSha256`;
- `records`, exactly twelve unique slots, joined to the stimulus and ledger;
- matching `stimulusId`, image SHA256, request SHA256, and `modelIdentifier` equal to both the plan's identifier and each ledger record's model identifier;
- a positive integer `grid:[width,height]` whose product equals positive integer `imageTokens`, with exactly one `preprocessedEntries` and one `bitmapEntries`;
- nonempty `rawLogs:[{path,sha256}]`, whose actual local bytes match their declared hashes.

There are no alternate field-name aliases. The root's log extractor must use the documented token-grid interpretation, not confuse a pre-merge patch grid with a token grid. Log interpretation/correlation and effective runtime/projector code provenance remain an independently reviewed root responsibility. Matching hashes and declarations do not constitute a cryptographic runtime/binary attestation or independently prove that every declaration was parsed correctly from the logs. The scorer does not execute a log extractor or contact the model server.

The scorer writes `score-report.json` plus `gate-receipt.json` in a **fresh** output directory. Existing outputs refuse. The receipt protocol is `SL-MSS-FRAME-1-GATE-1`; `passed` requires both `numericalPassed` and complete validated runtime evidence. Missing evidence yields `passed:false`, reason `runtime-unverified`; numerical failure yields `numerical-gate-failed`. The receipt binds the cohort, separate references, plan, ledger, score report, scorer source and runtime-evidence hashes, plus all twelve slot IDs. The score report also identifies the exact external metric hash and original reference-table hash. The live replication driver must hash-pin this receipt/report/source/sidecar and independently retain its model/settings/request provenance; no automatic inference is initiated by scoring.

Outputs contain numeric scores, condition identities, outcome statuses and hashes. They contain **no raw model output, reference passage, or free-form provider/error string**. Raw outputs remain in the root-owned source ledger/response receipts.

## Command and qualification

After the root closes the actual screen and prepares its pinned runtime sidecar:

```sh
node scripts/score-source-library-framing.mjs \
  .artifacts/vlm/source-library-reproduction-2026-11-06/original \
  .artifacts/vlm/source-library-audit-2026-11-06/metrics.mjs \
  APPROVED_COHORT_MANIFEST.json \
  .artifacts/vlm/source-library-framing-2026-11-06/cohort/references.json \
  FROZEN_SCREEN_PLAN.json \
  COMPLETE_12_ROW_SCREEN_LEDGER.json \
  .artifacts/vlm/source-library-framing-2026-11-06/scoring/actual-screen-v1 \
  --runtime-evidence RUNTIME_EVIDENCE.json RUNTIME_EVIDENCE_SHA256
```

Omit the final three arguments for numerical-only reporting; that mode cannot authorize replication. Never feed the reference file to the live driver/model.

Twenty-one generated Node built-in controls pass, covering exact threshold boundaries, below-threshold manuscript gains, full/ROI print alignment and loss, non-stops/failures/missing/null output, ASCII-only blanks, fixed pair/reference identities, original hashes, unaligned baseline diagnostics, no text leakage, runtime identity/binding/grid/entry errors, raw log byte drift, unpinned metric refusal, and numerical-pass/runtime-absent refusal. Tests use no actual references, pixels, model outputs, providers or fitting. Historical existing Source Library wrapper/replay controls remain separate and must stay green.

The pre-execution candidate-v2 reference/metadata shape check reports twelve stimuli, six pairs, six declarations, and four original-public-text hash matches. This does not approve candidate ROI geometry or pixels. Receipts live under `.artifacts/vlm/source-library-framing-2026-11-06/scoring/`; source/test/report hashes are recorded separately before root use.

Final source-only review additionally requires the plan top-level protocol `SL-MSS-FRAME-1` and stage `screen`, preventing a mislabeled replication/foreign plan from being scored as this screen. A generated negative control covers both. Final targeted result is **62/62 pass** (41 existing + 21 framing), receipt `scoring/final-all-tools-tests-v2.log`; source-freeze-v2 supersedes preparation-only v1 without replacing its receipt.

## Actual screen: independent closure audit

The actual `screen-v1` contains **12/12 completed HTTP-200/stop observations**, not 36. The independently verified receipt is **`passed:false`**, reason `numerical-gate-failed`, despite valid runtime evidence. The conditional 24-observation replication is not admitted; root reports it was not run. No threshold, normalization, blank rule, sample size or stopping decision was relaxed after these results.

| Source | Word guard, full → ROI (%) | Windowed CER, full → ROI (%) | Windowed CER decrease (percentage points) | Pair gate |
|---|---:|---:|---:|---|
| Iliad 1 manuscript | 73.1707 → 65.8537 | 46.1538 → 36.6516 | +9.502262 | Fail |
| Iliad 13 manuscript | 75.9036 → 77.7108 | 45.0913 → 39.2694 | +5.821918 | Fail |
| Hero 178 print | 5.7592 → 7.3298 | 2.4319 → 3.3074 | −0.875486 | Pass |
| Simplicius 150 print | 6.6667 → 8.3333 | 1.9451 → 1.8307 | +0.114416 | Pass |

Lower guard/CER is better. Values in the table are rounded for display only; the decision uses exact character-error counts and the original thresholds. Iliad 1 improves by **21/221** normalized reference characters, below the required ten-percentage-point gain (`210 < 221` in the integer gate). Iliad 13 improves by **51/876** (`510 < 876`). Both ROI word guards remain above 0.35, so both manuscript pairs independently fail that gate as well. Both full/ROI printed controls remain aligned; Hero loses less than one percentage point of windowed accuracy and Simplicius improves slightly.

All **four blank outputs are nonempty**, so **0/4** satisfy the actual-empty rule. Independent metadata checks confirm that all four are ASCII-only strings containing a lexical no-text prose marker. This is a formatting/instruction-following negative under the preregistered blank rule, **not evidence that the model fabricated Greek inscription/manuscript text**. No raw blank output or target passage is reproduced here.

Denominators are explicit: twelve planned/observed/normal-stop observations; eight natural-page observations (four manuscript, four print); four blank observations. All four printed observations align, none of the four manuscript observations align. Pair acceptance is **0/2 manuscript pairs, 2/2 print pairs, 0/2 blank families**. Successful HTTP completion and valid preprocessing/runtime provenance do not turn these failed quality gates into a passing screen.

The independent audit rechecked every plan/ledger/stimulus identity, all twelve request and response byte hashes, exact response-to-ledger output equality, actual request model/prompt/temperature/top-p/seed/token-cap/non-stream settings, and actual embedded encoded-image hashes. It imported only the byte-pinned external metric and recomputed all eight natural-output scores exactly, then checked all six pair decisions and the four ASCII-empty classifications. Twelve runtime slot/model/request/image joins, positive grid/token products, entry counts and **three raw log snapshots** also verified. No model/provider was called; no image pixels were decoded, source code changed, or training performed by this closure audit.

Closure evidence: `.artifacts/vlm/source-library-framing-2026-11-06/scoring/independent-screen-closure-v1.json` and `.log`, with reproducible offline audit source `audit-actual-screen.mjs`. It binds the actual score report SHA256 `56eef6fbe84f1e83009c5bacfef8863402318dd8091338a3d42c139991c402e8` and runtime-evidence SHA256 `6bb39a8aa05449bf7b05e6ad639652b7bc890b0cbf4f02c068bc57f4bece5b5b`, plus the original plan, ledger, cohort, references and scorer-source hashes. The preparatory source freezes remain historical; this appendix adds closure evidence without changing the executed scorer or any actual run artifact.
