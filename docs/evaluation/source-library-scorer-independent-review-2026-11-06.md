# Source-library offline scorer independent review — 6 November 2026

Scope: `scripts/score-source-library-replay.mjs`, `scripts/reproduce-source-library.mjs`, and their generated-fixture Node tests. No actual replay scoring, live model/provider call, private overlay, raw reference file or running replay artifact was read or altered. The separately acquired pinned metrics module was read as source only to assess metric/output semantics; it was not invoked with actual text.

## Findings

Two generated `validateReplay` regressions reproduced before correction:

1. A plan declaring `onlyScript='greek'` could select just one of39Greek observations and set `selectedRequests=1`. The scorer checked that selected slots were Greek, but not that they exhausted the declared script scope. The independent test failed with “Missing expected exception.” This could shrink a selected denominator while retaining132global rows.
2. The reusable runner emits `onlyScript:null` for an unscoped plan. The scorer treated null as a declared script and rejected the legitimate all132selection. The independent test threw “Selected script scope mismatch.” This was a runner/scorer compatibility gap, not a failure of the live Greek plan.

The original scorer source and actual failure logs are preserved in `.artifacts/experiments/source-library-scorer-independent-review-v1/`. Independent tests live in `scripts/tests/source-library-scorer-independent.test.mjs`. The scorer owner was asked to correct declared-scope exhaustiveness and null handling without changing the running frozen replay/plan/ledger.

## Source conclusions and qualifications

Global132rows and planned status counts are retained. Completed/Truncated/InvalidFinishReason require textual output, HTTP200 and a matching finish-reason category. Failed and Cancelled remain in denominators; explicitly present final text may be scored without promoting either status to completed. Missing or unattempted outputs are not invented. Withheld references are excluded from the scorable denominator, while planned reference-available coverage is reported separately. Empty groups have null ratios rather than fabricated accuracy.

The scoring wrapper emits an allowlist of identity/status/coverage fields, output SHA256 and numeric metric fields; ledger raw text, reference text and error strings are not copied. Private recovered text must match the original reference hash, and file overlays require a separately supplied whole-file digest and original source URL/provenance. These are integrity checks, not independent rights verification or a guarantee that hashes reveal no information about known candidate strings.

The executable metrics file is checked against the fixed SHA256 before import. Publisher logical input checksums are verified before their JSON is used. Plan/ledger validation rejects missing/duplicate identities, altered page/repetition/script joins, unknown statuses and contradictory terminal states. The wrapper records plan/ledger/input hashes; it is not an independent attestation of daemon execution, image identity, or model weights.

Metrics are normalized reference-passage comparisons, not diplomatic or whole-page OCR accuracy. Greek normalization strips diacritics and folds sigma variants; word alignment and a bounded subsequence comparison precede conditional accuracy. Windowed accuracy charges interior extras but still permits free text outside the reference passage. Conditional aligned means and page macro means must be reported with alignment/coverage/status denominators, especially the selected39/global132 distinction. The hardcoded description of two Greek manuscript pages versus eleven printed pages is tied to the pinned collection, not a general property of Greek manuscripts.

Test execution and post-fix scope results are appended below after owner handoff. No actual score is calculated in this review.

## Correction and independent verification

The owner corrected both cases: a non-null declared script must select **every** planned slot of that script; explicit null is unscoped, while empty/non-string declarations are refused. Both independent regressions passed unchanged. No change was made to the running replay's frozen helper, plan or ledger.

The inspected explicit generated test command was:

```sh
LEVIATHANTEXT_RUN_FITTING=0 LEVIATHANTEXT_RUN_CORPUS=0 LEVIATHANTEXT_RUN_LOCKED=0 LEVIATHAN_OLLAMA_LIVE=0 node --test scripts/tests/reproduce-source-library.test.mjs scripts/tests/score-source-library-replay.test.mjs scripts/tests/source-library-scorer-independent.test.mjs
```

**41/41 passed**:23reproduction-helper,16replay-scorer and2independent cases. The historical requested36count grew through the2owner scope cases,2independent cases and1separate source/model-group regression. The latter confirms API and pipeline observations with identical model names remain separate; its product change belongs to the owner/root, not this review. All tests use generated data; the untrusted-import controls verify refusal before executable import/output creation. No actual score or private reference was accessed.

After this correction, no further concrete blocker was found in the bounded source review. The normalized metric/privacy/provenance qualifications above remain. Final source/test/report hashes and the logs are retained in `final-review-receipt.json` beside the original failure evidence.

## Final Greek replay closure audit

After the run closed, an independent read-only audit verified the final `live-greek-reviewed-v1` ledger and `final-live-greek-scored-v1` output, without executing a scorer, reading reference text, contacting LM Studio or changing frozen files. Evidence: `.artifacts/experiments/source-library-scorer-independent-review-v1/final-live-closure-audit.json`, with21checks all passing and exact input/output hashes.

- All132global slots remain:39Completed,1Cancelled and92NotAttempted. The selected scope is exactly39Greek observations over13pages, with repetitions1/2/3 and HTTP200/stop for every selected observation.
- Parent plan/ledger pins match. Original first13completed rows are unchanged; the26new rows originate from pristine unattempted slots. All non-Greek/out-of-scope rows, including cancellation, remain unchanged.
- All39stored request and response hashes match their ledger. The13inherited response files are byte-identical to their parent files; all response content/finish reasons match their ledger. Each of the13pages has the same raw-output hash across all three repetitions.
- Scored-row identity, selected flags and output hashes match the ledger; scorer summary plan/ledger digests match the final files. Existing numeric outputs aggregate to30/39aligned observations,10/13pages. Manuscript pages contribute0/6aligned; printed pages30/33aligned.
- Conditional aligned observation accuracy is0.9857432111192622 and windowed accuracy0.9832481304404278. These remain normalized, conditional reference-passage metrics; they are not39/39accurate observations or manuscript-recognition success. Deterministic repeated output does not establish correctness.
- Stored cleanup says unload succeeded, owned model absent and remaining identifiers empty. The separately captured independent native listing receipt records `models=[]` and CLI exit0. This review verified those recorded receipts; it performed no new service/process probe.

No material discrepancy was found against the requested closure claims. Actual source image historical-byte identity and daemon-selected projector limitations remain as previously documented.
