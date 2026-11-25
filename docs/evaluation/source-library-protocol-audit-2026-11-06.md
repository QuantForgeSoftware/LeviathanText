# Source Library OCR-Eval v0.3 protocol audit — 2026-11-06

This independent audit establishes an implementable offline scoring recipe for [Zenodo record 23678708](https://zenodo.org/records/23678708). It does not reproduce model inference, inspect page pixels, establish Greek transcription correctness, or train anything. Only public metadata, small documentation, JSONL tables, and pinned public source were retrieved. No images, weights, credentials, model/provider calls, MongoDB connection, or upstream executable harness were used. Root's separate reproduction directory is not modified by this audit.

Evidence is in `.artifacts/vlm/source-library-audit-2026-11-06/`. `audit.mjs` performs only local table/hash/count checks; `audit-results.json` records results and SHA256s. All seven downloaded deposit files match their Zenodo API MD5 declarations. The uncompressed runs SHA256 matches the deposit's `checksums.txt`: `374e84e68c64f37193659360b6cc82982a6afd270a2ef1622b8566d0200bc326`. All 27 included reference texts match their exact UTF-8 reference SHA256. These are integrity checks against publisher declarations, not signature or scholarly-validation claims.

## Pinned original implementation

The deposit README identifies export commit **`6a5456b9f41bdb4ce7a1f287d5aba22741bb0c82`** (2026-07-23). The GitHub tree API resolves the stated short commit to that exact full commit. The later October deposit includes documentation/licensing corrections; this audit does not equate the entire deposit with the July exporter output.

- [metrics.mjs at the pinned commit](https://github.com/Embassy-of-the-Free-Mind/sourcelibrary-v2/blob/6a5456b9f41bdb4ce7a1f287d5aba22741bb0c82/scripts/eval/lib/metrics.mjs): self-contained, no imports. Local SHA256 `c3d99cf6a17b76d726655fbdd4feba9c01b3be7298c1d74b1c084df489a8d2d7`. Entry point: `scoreAgainstReference(reference, raw_text, script)`.
- [qa-eval.mjs](https://github.com/Embassy-of-the-Free-Mind/sourcelibrary-v2/blob/6a5456b9f41bdb4ce7a1f287d5aba22741bb0c82/scripts/eval/qa-eval.mjs): original scorecard request path and default prompt. **Do not run it to rescore:** it has provider/database execution paths.
- [export-eval-dataset.mjs](https://github.com/Embassy-of-the-Free-Mind/sourcelibrary-v2/blob/6a5456b9f41bdb4ce7a1f287d5aba22741bb0c82/scripts/eval/export-eval-dataset.mjs): explains joining batch/model/run output to observations and reading pipeline OCR from MongoDB. The archived tables avoid needing those services.
- [gemma4-ollama-sweep.py](https://github.com/Embassy-of-the-Free-Mind/sourcelibrary-v2/blob/6a5456b9f41bdb4ce7a1f287d5aba22741bb0c82/scripts/eval/gemma4-ollama-sweep.py) and `runners.mjs`: additional provider-specific settings, not a common inference contract across every arm.

Upstream repository source is identified as AGPL-3.0 by the deposit. The local copies are audit evidence, not code incorporated into production or relabeled under this project's license.

## Denominators and schema

| Scope | Raw rows | First-per-key rows | Stored aligned, raw | Stored aligned, deduplicated |
|---|---:|---:|---:|---:|
| All 44 pages | 1,737 | 1,724 | 1,405 | 1,396 |
| All 13 Greek pages | 543 | 539 | 469 | 465 |
| Greek canonical Iliad opening | 42 | 42 | 26 | 26 |
| Remaining 12 Greek noncanonical pages | 501 | 497 | 443 | 439 |

Raw rows comprise **1,693 API + 44 pipeline** observations. Every row has string `raw_text`; all 1,737 `scoring_version` fields are empty. Preserve raw rows and original scores; do not claim stored scores are individually version-stamped.

The deduplication key is **`(run_id, slug, model, run_index)`**, retaining the first row in file order. `run_id` is a batch name, not a unique observation ID. `(slug,model,run_index)` alone incorrectly collapses API/pipeline or different batches. There are 13 surplus rows under the correct key, four in Greek. The publisher documents repeated identical outputs with small score differences. Deduplication changes the observation denominator, not the number of independent pages.

`pages.jsonl` joins by unique `slug` and supplies `script`, edition, book metadata, `page_class`, and remote image URL/resolution. `references.jsonl` supplies reference text or null, text-inclusion flag, source URL/license, canonicity, exact reference hash and audit note. `runs.jsonl` supplies source, batch, arm, repetition index, finish reason, raw output and stored scores. Keep provider/width/prompt tags in model identity. The Greek data contain **22 distinct exported model-arm strings**, not 22 independently controlled model architectures.

All 13 Greek reference texts are included: 11 First1KGreek and two Wikisource, each declared CC BY-SA 4.0. Greek pages comprise 11 printed pages and two pages from a 1555 Iliad manuscript. Only **`greek-iliad-1`** is canonical. **`greek-iliad-13-idomeneus`** is its low-canonicity same-scan pair. Other Greek pages are Dioscorides, Hero, Philo and Simplicius. This is not a papyrus/inscription corpus or a representative Koine/Classical handwriting benchmark. Canonicity is a publisher exposure-risk label, not linguistic period assignment or evidence that a particular model memorized a text.

## Exact score semantics

1. Strip whole editorial wrapper blocks (`meta`, `summary`, `keywords`, `vocab`, `language`, `scan-quality`, `script`, `page-type`, `columns`, `warning`). Strip listed inline tags while retaining their contents. Rejoin letter-plus-hyphen/¬ followed by a line break before tokenization.
2. For Greek: lowercase; NFD-decompose; remove combining U+0300–U+036F; NFC-compose; map final sigma `ς` and lunate sigma `ϲ` to `σ`. Keep only letters matching **`[α-ω]`** within each whitespace-delimited token; drop empty tokens and join by one space. Thus accents, breathings, diaeresis, combining iota subscript, case, punctuation, numbers, non-Greek text and some archaic forms are not assessed. This metric cannot measure polytonic fidelity.
3. Word identity guard: discard normalized words of length ≤1. Match the reference as an ordered subsequence, with OCR-only words skipped at **zero** cost; substitution/reference deletion cost one. Use the first exact three-word reference-head occurrence to select the output window; cap at `6 * reference_units + 60`; without an anchor take the first `max(cap,400)` units. **Aligned iff guard error ≤0.35**. Chinese uses a different character guard ≤0.30; use each reference's script instead of forcing Greek rules across the corpus.
4. Character score: remove normalized spaces, operate on Unicode scalar arrays, and apply the same free-skip dynamic program, with a 12-character reference-head anchor. `CER = distance/reference_normalized_characters`, `charAccuracy = 1-CER`. Reference deletions and substitutions count; **extra OCR characters anywhere in the selected window are free**. This is not conventional full-page Levenshtein CER.
5. The same pinned function additionally returns `charAccuracyWindowed`, based on fitting alignment: leading/trailing extras free, interior insertions charged. The deposit does not store this companion. Report it as a newly computed companion under the pinned scorer, not as an original archived observation. It still uses destructive script normalization and is not strict diplomatic CER.
6. The function returns numeric scores even when the guard fails; the exported table can contain null `cer`/`char_accuracy` instead. Preserve that reporting mask: exclude unaligned outputs from conditional accuracy aggregates and report their alignment rate separately. Do not silently turn them into zero-error or zero-accuracy observations. A failed guard can reflect recognition failure, wrong text, omission, truncation or reference/edition mismatch; it does not diagnose the cause.

The upstream comments acknowledge optimistic free skips and windowed penalties for legitimate apparatus. Neither score establishes full-page completeness, line geometry, reading order, punctuation/diacritic correctness, or faithful reproduction of damage/abbreviation. For our benchmark add separately named strict diplomatic CER/coverage measures; do not replace the original score while calling the result a reproduction.

## Implementable offline reproduction

1. Freeze metadata, files, checksums and this full upstream commit. Decompress runs and verify the uncompressed SHA256 before parsing. Verify every included reference's exact UTF-8 hash before normalization.
2. Preserve all 1,737 raw observations with stable original row numbers. Produce a separate first-per-key 1,724-row view, including the 539 Greek rows. Join `slug` to page/reference; fail on missing or duplicate join identities.
3. Import only the self-contained pinned `metrics.mjs` in an offline process. Call `scoreAgainstReference(reference_text,raw_text,script)` for the 27 included references (all 13 Greek). Keep computed full precision separate from stored rounded values. Compare alignment, normalized lengths and rounded scores; retain all mismatches rather than assuming unstamped scores are exactly recoverable.
4. Report per exact arm, source, page and repetition, then per canonicity/source-class subgroup. Publish both alignment numerator/denominator and aligned-only accuracy; explicitly choose macro page/observation or normalized-character weighting. Match page/repetition availability for paired comparisons and show discarded/missing cells. Do not pool duplicates, serving providers, width/prompt arms or canonical/noncanonical pages without qualification.
5. Full 44-page rescoring is **not self-contained**: 17 reference texts are withheld. Their hashes and retrieval notes identify targets, not a redistribution permission. No need to fetch them for Greek replay; do not silently recover restricted passages from upstream source and republish them. The 334-page difficulty companion has no references/runs and is not an additional scored test set.

## Inference replay through LM Studio is a new arm

The exact original default user prompt is: “Transcribe ALL text visible in this image using the appropriate Unicode script. Output ONLY the raw text. No commentary, no translation, no labels, no markdown.” It appears at `qa-eval.mjs:57`; scorecard uses `args.prompt || DEFAULT_PROMPT`, with `maxTokens:16000`. Runner defaults temperature zero. The Gemma/Ollama sweep instead uses `num_predict:8000`, `think:false` and 1600-pixel images. Mistral's document endpoint ignores the chat prompt; `@annotated` rows use an override not serialized in the deposit's per-run schema.

Therefore exact historical inference cannot be reconstructed from JSONL alone. LM Studio replay must record local model/version/hash/quantization, chat template, endpoint/runtime, prompt, token cap/stop/temperature, image bytes/hash/resize policy, finish reason, raw output and failures as an explicitly new local serving arm. Retain original source-resolution settings where feasible and distinguish any intentional change. Images are remote pointers, not included or licensed by the deposit; confirm item-level image rights separately. Do not feed reference text/canonicity annotations to the model. The publisher's CANARY explicitly excludes training on this evaluation material; keep it evaluation-only.

## License and validity limits

The top-level Zenodo API says CC BY 4.0, but the deposit README explicitly assigns **references.jsonl CC BY-SA 4.0**, other deposited files CC BY 4.0; public-domain reference rows remain public domain. Respect row-level source declarations and include attribution/share-alike notices with redistributed reference material. Seventeen withheld rows comprise TITUS, ctext.org, an unspecified Sefaria edition and a modern-critical-text-derived passage; inclusion of metadata/hashes is not permission to redistribute their text. This audit verifies the deposited declarations, not legal clearance of each upstream source or any photograph.

The archive supports offline numerical re-evaluation of included-reference outputs. It does not support a claim that local model inference, general Greek OCR/HTR accuracy, memory contamination, manuscript palaeography, or Greek specialist acceptance has been reproduced. The edition mismatch noted for Dioscorides (Wellmann 1907 reference versus 1549 Ruel print) is a material confound; retain its audit note and show a separate result rather than silently treating editorial variation as a visual error.

## Independent reproduction-wrapper review addendum

Reviewed `scripts/reproduce-source-library.mjs` and the actual `offline/` outputs in the separate reproduction directory. Added **15 hermetic Node built-in tests** in `scripts/tests/reproduce-source-library.test.mjs`; all pass under Node v22.22.2. They use generated strings and temporary files only: exact reference hash before normalization, withheld-text refusal, reference identity, first-copy and full-key deduplication, conflicting-output rejection, aligned/scorable versus withheld denominators, observation versus page weighting, empty results, refusal to execute an unpinned scorer, consumed-byte checksum integrity and required checksum coverage. No provider calls or fitting occur. An initial floating-point exact-equality assertion in the new test was corrected to a numerical tolerance; its failed log is retained as a test-authoring failure, not a product defect.

Two integrity issues were reported to the wrapper owner and fixed there: its original checksum loop could verify a plain runs file while subsequently parsing a different gzip file; it also did not require checksum declarations for all three consumed tables. The final verifier always verifies the consumed gzip's decompressed bytes, parses its verified in-memory bytes, requires all three declarations, and rejects duplicate checksum paths. The permanent tests cover both bypass patterns. These were source-review findings; the archived original directory had no shadow plain runs file, so they did not invalidate the existing results. The final verifier successfully checks all eight publisher-declared logical files in the original directory.

`offline-output-independent-check.json` independently verifies all **1,724 output row identities and preserved first-copy published values** against the original 1,737 rows. The resulting denominator is **1,037 scorable observations + 687 withheld-reference observations**; **900/1,037** scorable observations align. Greek remains **465/539** aligned, with no withheld Greek references. Stored alignment counts across all 1,724 observations must not be confused with this smaller scorable-reference denominator. Root's reported values are numerically consistent: Greek aligned observation mean 0.9823751624; aligned page macro 0.9784264260; windowed page macro 0.9630711999. These conditional normalized-reference accuracies are not full-page diplomatic accuracy.

The **two published-score differences are not explainable by four-decimal rounding alone**. Original input rows 1378 and 1380 (`scorecard-outputs-2026-07-22`, `greek-philo-opificio-38`, `qwen3-vl-plus`, repetitions 1 and 3) store CER 0.0009. The pinned scorer gives **2/1068 = 0.0018726591760299626**, a difference of about 0.000972659. Later duplicate rows 1381 and 1383 have identical respective raw outputs and already store CER 0.0019, matching the pinned result when rounded. This establishes inconsistent archived scoring across duplicate copies, consistent with the README's warning about rescoring and absent version stamps. It does **not** establish precisely which historical scorer/reference state produced 0.0009. Preserve the first rows as prescribed, report both differences, and do not choose later matching copies to manufacture perfect reproduction.

Review receipts: `.artifacts/vlm/source-library-audit-2026-11-06/wrapper-tests.log`, `offline-output-independent-check.json`, and `wrapper-review-manifest.json`. No source beyond the owned new test was edited by this reviewer; the wrapper owner implemented its integrity fixes. Actual inference replay is outside this addendum.

## Offline scoring of the local replay ledger

`scripts/score-source-library-replay.mjs` is a separate offline-only scorer for the actual local replay plan/ledger. It does not call LM Studio/providers, load weights, retrieve reference passages, or train. It verifies original source-table checksums and the exact external scorer SHA256 before executable import; optional private recovery uses the independently pinned overlay helper. It records consumed plan, ledger, scorer, source-table and overlay hashes. It does not independently authenticate a serving model or regenerate the request/response receipt chain; those remain the replay driver's registered provenance responsibility.

The full ledger must retain **132 unique slots = 44 pages × 3 repetitions**, matching exact slot/slug/repetition/script identities against the verified source inventory. Missing, duplicated, mismatched or unknown-status rows refuse rather than silently reducing the denominator. Explicit statuses are `NotAttempted`, `InFlight`, `Completed`, `Failed`, `Truncated`, `InvalidFinishReason`, and `Cancelled`. Completed/truncated response status must agree with HTTP success and `stop`/`length`; no missing output is converted into an empty transcription. Explicit terminal string output—including a truncated or failed final output—is scored where the reference is available, while its original outcome status stays unchanged. Explicit empty strings remain actual outputs; unattempted/inflight rows cannot masquerade as final text.

A plan may specify `selectedSlotIds`, an explicit nonempty unique integer subset. The user-prioritized Greek plan selects **39 slots over all three repetitions**, while every historical global slot remains in the ledger/output. Reports distinguish **global 132-slot accounting** from **selected 39-slot quality/coverage accounting**, so non-Greek unattempted/cancelled work does not enter the user's selected Greek quality denominator. Optional declared `selectedRequests` and `onlyScript` must agree with the actual selection. The two Greek manuscript pages are one 1555 Iliad witness (six planned observations), compared with eleven printed pages (33); one Greek page is canonical (three observations), twelve noncanonical (36). These counts do not establish corpus representativeness or independent manuscript witnesses.

Each scope reports outcome counts, reference-available planned slots, explicit final textual outputs, scorable textual outputs, aligned outputs, and three separate ratios:

- aligned/scorable textual outputs: conditional alignment coverage;
- aligned/reference-available planned slots: coverage retaining failed/missing/unattempted work;
- completed-with-`stop`/planned slots: finished-stop fraction, distinct from reference accuracy.

Aligned-only normalized accuracy and the windowed companion are reported both by observation and by page macro average. Failed/truncated output accuracy cannot silently become finished-stop accuracy; outcome counts and per-slot statuses remain available for filtering/review. No unconditional diplomatic/full-page OCR accuracy is claimed. Unknown or unavailable reference text remains unscored, rather than becoming a fabricated failure or pass.

The outputs are deliberately restricted to identities, statuses, numeric scores and hashes: **no reference text, raw model output or free-form provider/error strings** is copied to `scored.jsonl` or `summary.json`. Original outputs remain in the separate ledger/receipt directory. Require a fresh output directory; existing results are not overwritten.

Example after the selected replay has closed (replace the two explicit plan/ledger paths with the frozen selected-run artifacts):

```sh
node scripts/score-source-library-replay.mjs \
  .artifacts/vlm/source-library-reproduction-2026-11-06/original \
  .artifacts/vlm/source-library-audit-2026-11-06/metrics.mjs \
  GREEK_SCOPE_PLAN.json \
  COMPLETE_132_ROW_LEDGER.json \
  .artifacts/vlm/source-library-reproduction-2026-11-06/live-greek-scored-v1 \
  .artifacts/vlm/source-library-private-references-2026-11-06/recovered-references.private.json \
  e39f5e07c020922549b92053f4c5acb5aa79e1be44930faad1888fa0a7369b8d
```

Omit both final arguments for public-reference-only scoring. The new scorer's fourteen hermetic controls cover global/selected denominators, missing/failed/cancelled/truncated outputs, explicit empty and unaligned strings, withheld/private references, identity/selection/finish mismatches, unknown statuses, no text leakage, and scorer pin refusal. Combined with the existing 22 wrapper controls, **36/36 Node built-in tests pass** under Node v22.22.2. Receipt: `.artifacts/vlm/source-library-audit-2026-11-06/live-scorer-and-wrapper-tests.log`. These tests use generated strings and inventory metadata only; they do not read actual replay response contents or execute a scoring run on them. Root owns the actual post-closure scoring run.

### Final source/selection review corrections

The archived wrapper's group schema now keys cells by the JSON tuple **`[source, model]`**, with explicit `source` and `model` fields. This separates API and production-pipeline observations even when their model names match; pipeline OCR can use a different production prompt/system. Its all-observation summaries remain explicitly pooled accounting, not a model-arm ranking. A generated regression verifies distinct API/pipeline cells and their different conditional accuracies. Existing historical public/private outputs were not edited; the reproduction owner creates fresh final outputs with the new wrapper/source hash.

Independent review also caught two live-scorer scope defects before final use: a declared Greek-only scope could select just one convenient Greek slot, and an explicit unscoped `onlyScript:null` was incorrectly refused. A non-null script declaration now requires **every matching planned slot**, while null/absent script is unscoped; empty/non-string declarations refuse. The Greek declaration therefore requires all 39 Greek observations and cannot cherry-pick successes. Two independent reviewer controls and two owned controls cover these cases. Final targeted Node test result: **41/41 pass** (23 archive-wrapper, 16 replay-scorer, two independent scope controls), receipt `.artifacts/vlm/source-library-audit-2026-11-06/final-source-group-scope-tests.log`. No actual inference or rescoring was performed by this correction review.
