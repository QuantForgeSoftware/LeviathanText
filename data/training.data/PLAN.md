# Lowering full-page CER on Bezae, BnF Grec 17 and Trinity O.4.24

**22 December 2026 · Review of `6d81506` and the local seventh and eighth cycles**

**Use the models trained on all rebuilt pairs as the next comparison point.**
On the same 71 regression sides, raw full-text character error rate (CER) fell
from **18.25% to 12.19%** versus the v3 candidate. The optional spacing draft
reached **10.30%**. Both new readings have **9.30% Greek letter CER**.

**Prioritize missing text.** LT can be highly confident about the rows it
found while overlooking entire lines. On validation, checking the layouts
LT skipped saved 536 letter edits. Six previously correct lines lost their
exact matches. Preserve good rows when repairing a page. BnF needs separate
work on faint columns and word boundaries.

[Review workflow](#passage-aware-ocr-review) · [Next steps](#next-implementation-cycle) · [Page-by-page evidence](results/v8/full-page-review.tsv) · [Validation trials](#validation-trials-with-the-larger-models) · [Verification](#how-to-check-this-review)

## Passage-aware OCR review

Use biblical context routinely when reviewing biblical manuscripts.
Fix the page pairing and row coverage first, then diagnose recognition
and spacing. A recognizable verse helps locate ink on the scan. A
proposed letter needs support from that ink.

### 1. Verify the source and make a local baseline

- Match the witness, side, scan or canvas, language, and passage using
  visible anchors and catalogue or transcription metadata. Prefer a
  diplomatic transcription of the same witness. Use an edition in the
  appropriate language to locate the passage or suggest alternatives
  when a witness-specific transcription is unavailable.
- Map transcription records to physical rows in reading order. Identify
  headings, separate columns, mixed-language footers, marginal notes
  and catchwords before setting the scoring scope. On 299r, a repeated
  Greek transcription made a Latin page look like an OCR failure. On
  478v, two VMR records map to one stained physical row. Preserve the
  original source and document any reviewed pairing or row mapping.
  [299r source and language](#bezae-299r-latin-reference-and-layout-retest) · [478v row mapping](#bezae-478v-image-verified-passage-assistance)
- Specify the local recognizer and package for every run and deny
  network access. Record the source, reference, recognizer, layout and
  OCR output identifiers or hashes. Save the original boxes, crops and
  raw reading. Choose recognizers by the language and script of each
  region. Score mixed-language regions separately.

### 2. Diagnose high CER and choose what to review

- Rank comparable pages by raw full-text CER, with letter CER, edit
  counts and line coverage alongside. Flag source conflicts separately
  so they do not drive the OCR queue. For the top ten, show a full-page
  overlay, then the worst lines and their neighboring rows. Include the
  expected and recognized text, line IDs, edit counts, and likely cause.
- Align physical rows in order and inspect unmatched references and
  extra OCR rows on the scan. Distinguish omitted, fused, garbled and
  out-of-scope text. Check the worst matched rows too. All rows on
  474v and 66v matched, yet recognition still struggled with worn ink.
  Compare full-text and letters-only results, and use a whitespace-only
  ablation to estimate the contribution of word division.
  [474v recognition errors](#bezae-474v-image-verified-passage-assistance) · [66v spacing and edges](#bezae-66v-image-verified-passage-assistance)
- In the review overlay, show the red crop boundary following the
  same slope or bend as the blue seam, with editable points at the
  left, middle and right of the gap. Show neighboring ink and an
  original-pixel crop preview. Ask for human decisions when multiple
  seams or ink assignments remain plausible. Bind approvals to the
  exact source image and geometry and export only approved crops.
  [Fused-cut review](scripts/FUSED_CUT_REVIEW.md)

### 3. Repair layout before changing the recognizer

- Detect the body from neighboring glyph-sized ink and consistent
  reading order. Exclude frame ink, facing-page text and detached
  marginal marks from the layout estimate, while recognizing on original
  pixels. Confirm short body rows at the foot of the page. Handle
  headings as their own regions when the scan supports them. Test a
  fallback body candidate when the primary crop misses a supported band.
  [Automatic body trials](#bezae-recognition-and-automatic-body-detection-on-additional-pages) · [104v heading](#bezae-104v-heading-and-merged-line-retest)
- For a tall box, look for sustained gaps between adjacent rows.
  Try two rows first and three when two distinct gaps and three
  body readings are supported. Start with the straight seam between
  the ends of the gap. Use the gap midpoint to bend it only when
  it crosses fewer ink components. Keep straight on a tie. The
  selected Trinity trial reduced seam crossings from 65 to 47 with
  the gate, with essentially flat letter CER. Recovering a whole
  merged row had a much larger effect.
  [Midpoint gate](#midpoint-gate-and-the-final-box-on-f017r) · [Three-way split](#body-edge-and-three-row-retest)
- Check the seam and all four outer edges independently. Expand
  only into supported gaps or along a connected stroke assigned to
  the row. Treat weak ink separately from strong-ink clipping flags.
  For touching strokes, verify fragment ownership on the original
  scan. Keep detached catchwords out of body recovery. Preserve
  restored pixels even if the first recognition attempt scores worse.
  [7v restored strokes](#bezae-7v-automatic-body-and-clipping-retest) · [104v contact review](#bezae-104v-row-13-stroke-retest) · [66v weak endings](#bezae-66v-image-verified-passage-assistance)
- Replace only affected rows. Verify unmodified crops and OCR text,
  then try recognition changes on the frozen crops one at a time.
  Test side padding independently of edge expansion. On 7v, small
  white side margins recovered most of the CER cost of restoring the
  strokes. On 474v, enhanced contrast amplified show-through, and
  targeted row bands beat applying the bands to the entire page.
  [7v recognition retest](#bezae-recognition-and-automatic-body-detection-on-additional-pages) · [474v targeted bands](#bezae-474v-image-verified-passage-assistance)

### 4. Apply only scan-supported text changes and score each stage

- Use LT's local `new-testament assist <raw-ocr.json> <review.json>`
  for Greek New Testament proposals. Supply the chosen reference
  edition when appropriate. For Latin, compare against the verified
  Latin witness transcription. Inspect proposed corrections on the
  full-resolution scan with neighboring text when needed. Preserve
  visible witness spellings, abbreviations and additions. Record the
  selected hand when a later correction differs from the scoring layer.
  Keep editorial word division reversible. Flag uncertain spans and
  mark unreadable text without filling it from the passage.
  [LT review commands and receipts](../../README.md#greek-new-testament-passage-identification) · [104v decision review](#bezae-104v-image-verified-passage-assistance)
- Save the evidence and accepted edits by physical row. Use
  `new-testament apply` for compatible Greek decisions and keep
  the resulting assisted reading alongside its raw input. Score the
  original raw OCR, repaired-layout raw OCR and reference-informed
  assisted reading against the same verified reference and normalization.
  Report edit counts and denominators for full text and letters,
  unmatched rows, extraneous text and any confirmed or possible clipping.
  Unreadable letters still count as deletions when present in the
  reference. Keep superseded source pairings out of these comparisons.
- Treat layouts selected with the reference in view as reviewed page
  results. For production, freeze candidate-selection rules and evaluate
  whole pages on independent physical leaves with the recognizer blind
  to the answer, expected row count and page ID. Track recovered and
  newly lost lines, admitted marginal text and restored or newly clipped
  strokes alongside raw CER. Keep reviewed pages as regression fixtures.
  [Implementation checks](#next-implementation-cycle)

## Current whole-page results

I reran the first all-pair fits (seed 20261217, epoch 3) from the JPEGs with
the current Release CLI. All 141 expected sides succeeded. The [v3 comparison](results/v6/v3-test.json)
uses rebuilt 600-line Bezae and the v2 packages for BnF and Trinity. The
[spacing models](models/versions.json) change spaces on Bezae and BnF only.

| Split and manuscript | Sides | v3 full text | All pairs, raw | Spacing draft | All pairs, Greek letters |
| --- | ---: | ---: | ---: | ---: | ---: |
| Validation · Bezae | 58 | 20.99% | 11.80% | 9.45% | 8.28% |
| Validation · BnF | 6 | 17.62% | 15.78% | 11.38% | 9.16% |
| Validation · Trinity | 6 | 5.64% | 4.94% | 4.94% | 4.79% |
| **Validation pooled** | **70** | **18.29%** | **11.04%** | **8.89%** | **7.80%** |
| Regression · Bezae | 59 | 19.37% | 12.34% | 10.35% | 9.32% |
| Regression · BnF | 6 | 19.03% | 16.90% | 12.15% | 9.44% |
| Regression · Trinity | 6 | 12.44% | 9.17% | 9.17% | 9.17% |
| **Regression pooled** | **71** | **18.25%** | **12.19%** | **10.30%** | **9.30%** |

- Raw full-text errors fell from 14,883 to 9,944 over 81,560 scalars.
  **65 sides improved, one tied and five worsened.** The 90th percentile
  fell from 26.97% to 19.58%. Spacing removed another 1,541 edits, improving
  64 sides with seven ties and no losses. Keep the original OCR alongside it.
- Greek letter errors fell from 8,086 to 6,257 over 67,256 letters.
  Substitutions fell from 3,732 to 2,008 and insertions from 1,372 to 681.
  **Deletions rose from 2,982 to 3,568.** On the 16 sides where boxes changed
  versus v3, deletions rose by 1,005. On the other 55 they fell by 419.
  All 16 changed sides skipped alternatives at high confidence. They account
  for 13 of the 14 letter regressions.
- This historical table includes the [299r source conflict](sources/transcription-exceptions-v1.json).
  Its Latin image was scored against a repeat of the Greek reference for
  298v. Excluding that side gives 11.31% raw, 9.40% draft and 8.37% letters.
  The page review has since verified the Latin body and separate Greek
  footer references. The supplied corpus export and its Greek training
  exclusion are still in place. [Verified 299r retest](#bezae-299r-latin-reference-and-layout-retest)

## Next implementation cycle

The goal remains **≤15% raw full-text CER and ≤10% Greek letter CER per
manuscript on fresh leaves**. BnF still needs 50 fewer raw edits on validation
and 120 fewer on regression to reach 15%. The reused pages establish regression
performance only. Use the supplied transcriptions for training, review and
scoring. Keep the raw benchmark independent of reference text, expected
row counts and page IDs. Use passage evidence in the separate review.

### 1. Preserve the gain and fix two evaluation problems

- [x] Give each all-pair package a unique version and model ID. All three
      experimental IDs currently repeat v1 IDs. Record ONNX, receipt, dataset,
      split, spacing and CLI hashes in [the manifest](models/versions.json).
      Keep v2 and experimental v3 available. Reproduce the table in a clean
      project and the CLI before offering the candidate as an option.
- [x] Make [evaluate_ocr.py](scripts/evaluate_ocr.py) use the same physical-leaf
      split as [run_ocr.py](scripts/run_ocr.py). Verify expected IDs, receipts,
      images and weights. Reject duplicates and unexpected outputs. Count
      missing or failed **in-split** pages as empty and flag the run. Add tests
      for each case and preserve whole-corpus scoring for full runs.
- [x] Correct the training history before calling the Bezae alignments
      independent. The [BnF v2 initializer](models/v2/bnf_grec17-adapted/training-receipt.json)
      is the [Bezae v2 checkpoint](models/v2/bezae-adapted/training-receipt.json).
      Its 600 training lines came from **243 of the 280 Bezae training leaves**
      later aligned by BnF v2. They account for **7,681 of 8,775** rebuilt Bezae
      pairs. This is reuse within training. The validation and test leaves are
      disjoint from those fits.
- [x] Stock-teacher control: `prepare_dataset.py --run-name
      guarded-v8-training-stock` accepted **5,467 / 8,775** Bezae train lines
      (transfer teacher), rejected 2,336 low-cost vs 20, and left 36 pages
      with <10 accepted lines. Trinity stock == transfer (1,123) as expected.
      Stock is an independence control, not a usable pool. See
      `work/dataset-stock-control/`.
- [x] Disjoint-fold teachers: 2-fold physical-leaf split of Bezae train,
      teacher per fold trained on the other fold only at equal budget
      (600 lines, 3 epochs, seed 20261217; `scripts/fold_split.py`), each
      fold aligned with its teacher, independent pool assembled (8,747
      lines) and compared whole-page at equal budgets. Independence costs
      0.50 pp letters CER at 600 lines (13.86% vs 13.36% control). See
      [RESULTS](RESULTS.md) "Disjoint-fold teachers" entry.

### 2. Protect good rows when repairing a layout

- [x] Add an opt-in comparison in [GuardedPageOcr.Select](../../src/LeviathanText.Application/GuardedPageOcr.cs#L222).
      Compare all eligible alternatives and the cheaper tall-box trigger below.
      Preserve the primary-block restriction, existing gain thresholds and BnF
      column route. Log every skipped candidate, reason, geometry and crop hash.
- [x] Align candidate rows by source position and overlap. Recheck unusually tall
      boxes, empty bands and clipped ends against the scan. Replace only the
      affected rows when ink and reading order support the repair. Keep the
      original and flag ambiguous cases for review. Test [115v](images/bezae/115v.jpg)
      and [194v](images/bezae/194v.jpg) first. Measure recovered, omitted, fused,
      split, duplicated and out-of-scope lines against human marks.
- [x] Require no newly lost verified text, no manuscript CER regression and
      matching project/CLI readings. Compare extra recognition passes and elapsed
      time. Use 39v, 79v, 319v and 479v as regression checks after freezing.
      For Trinity, inspect f016v on validation and preserve f017v and f019r as
      difficult regression cases. The latter two carry 513 of 967 letter errors.
- [x] Compare straight and three-point splits on complete Trinity pages.
      [The page trial](#three-point-splits-on-complete-trinity-pages) found
      fewer clipped strokes with the midpoint and no change in unmatched
      lines. Pooled CER rose slightly. Keep straight splitting as the automatic
      choice for this comparison and offer the midpoint in review.
- [x] Retest with the midpoint enabled only when it crosses fewer ink
      components. [The follow-up](#midpoint-gate-and-the-final-box-on-f017r)
      reduced clipping signals, and splitting the final fused box on f017r
      recovered both unmatched rows.
- [x] Detect and split fused body boxes automatically in guarded OCR. Check
      f017r and test catchword exclusion and split safety on Trinity and Bezae.
      See [the automatic retest](#automatic-merged-line-recovery).
- [x] Recover the clipped top and right edges of the final fused box on f017r
      and test a three-way split on Bezae 7v. See the
      [edge and three-row retest](#body-edge-and-three-row-retest).

### 3. Lower BnF errors and improve spacing

- [ ] Mark the column boundaries, marginal notes and row ends on
      [15r](images/bnf_grec17/15r.jpg) and 15v. Together they contribute 281 of
      465 validation letter errors. On 15r the two top boxes read marginal marks
      and one right-column box spans two rows. Compare local contrast for layout,
      baseline correction and splitting that box on the original pixels. Protect
      short titles on 7v. Check the quarantined training columns on 5r and 5v.
- [x] Faint-line inference check (`scripts/check_faint_contrast.py`, v4
      packages, validation 115v/194v/14r): blending 50% toward white did not
      degrade Bezae (0.840→0.872, 0.865→0.972; guarded contrast recovery
      selected on the faint copy) and left BnF flat (0.328→0.330). At 75%
      wash Bezae split (0.914 vs 0.711). No monotone contrast effect; n=3
      pages, inconclusive for training changes.
- [ ] Compare the three-model agreement rule below with one recognizer on
      identical crops. Measure per-column errors, runtime and exact rows lost.
      Test a single model trained with verified faint lines and controlled
      contrast variation against this result. Keep raw and draft scores separate.
- [x] Boundary precision/recall on training folds
      (`scripts/evaluate_spacing_cv.py`, 3 physical-leaf folds, addition
      threshold 0.70): Bezae P 0.984 / R 0.905, BnF P 0.971 / R 0.790
      (R range 0.749–0.820; 32 training leaves). Thresholds unchanged.
- [x] Keep reversible word division available for Bezae and BnF. On BnF
      regression, 559 of 1,061 raw full-text edits involve a space. The draft
      leaves 763 edits overall. Preserve every non-space character, row, box
      and edit offset.

### 4. Audit the pairs and confirm on unseen material

- [ ] Complete the [blinded pair audit](scripts/BLINDED_PAIR_REVIEW.md).
      The current sample has 565 main cases and three ambiguity cases. Require
      ≥98 correct among 100 accepted pairs per manuscript. Report Trinity's
      65 eligible rejected cases and its 35-case shortfall. Share only the
      reviewer directory. Keep judgments tied to the pool that produced them.
- [ ] Obtain explicit human decisions for the [99 fused crops](scripts/FUSED_CUT_REVIEW.md).
      The first ten Trinity cases were approved and exported as 20 training
      crops in `work/review-v7/top-10-20261223/approved/`.
      An opt-in three-point trace lowered Greek letter errors from 188 to
      171 out of 1,329 versus joining the same automatic endpoints directly.
      With human-reviewed endpoints, adding the automatic midpoint lowered
      errors from 73 to 71. The original approved crops scored 72.
      Those were selected training crops. The subsequent
      [page trial](#three-point-splits-on-complete-trinity-pages) did not
      show a pooled CER improvement from the midpoint.
      Use the verified local copy at `work/review-v7/fused-cuts-20261222/review.html`.
      Export only approved cuts into a separate pool. Run the [timed queue](scripts/REVIEW_QUEUE.md)
      independently with 600 seconds per arm, then audit edits per minute and
      missing lines recovered. No human accuracy or productivity result exists yet.
- [ ] Hold the validation crop IDs fixed across seeds. Compare the corrected
      and current pools at matched line counts and updates, then use all approved
      pairs. Compare BnF base and Bezae initialization separately. Extend the
      three-epoch schedule only while validation improves, with patience three
      and a 12-epoch maximum. Select on complete pages and repeat finalists
      across three seeds. Keep continuous targets and trigram rescoring separate.
- [ ] Reserve new, independently transcribed leaves before tuning again.
      Include difficult Trinity and faded BnF pages. Each has only three
      physical leaves in each held-out split here. Freeze the packages, layout
      rules and spacing settings. Compare stock, v2/v3 and the finalist on the
      same images. Report page failures, coverage, edits, median, p90, paired
      uncertainty and CPU time by manuscript. Check an unseen manuscript
      before claiming general improvement.

### 5. Turn reviewed page repairs into automatic candidates

The guarded splitter currently uses a sloped straight seam. The
three-point gate, PAGE body recovery and scan-reviewed edge fixes
have separate evidence. Freeze each proposed change and compare it
against the current guarded baseline before combining the changes.

1. [ ] Add a versioned reference and region manifest for high-CER
   reviews. Cover mismatched or repeated texts, record-to-row mappings,
   scoring hand and language by region. Replay the verified 299r and
   478v mappings. Regenerate any comparable cohort table with the
   reference revision called out and preserve the original results.
   Keep the mixed-language 299r side out of the Greek-only rollup and
   report its Latin body and Greek footer separately.
2. [ ] Extend the guarded layout comparison with a body candidate and
   localized repairs on single-column pages first. Compare the body
   candidate, seam gate and weak-edge recovery in separate arms with
   the same recognizer. Log source-pixel evidence and rejected
   candidates. Replay f017r for merged rows and catchword rejection,
   7v for the three-way split and all 102 restored pixels, 104v for
   heading and frame exclusion, 66v for weak endings and marginal
   numerals, and 478v for a missed worn line. Include 299r as a
   mixed-language boundary check and 474v as a control for show-through
   and whole-page recropping. Preserve the BnF column route.
3. [ ] Update the top-ten review export with sloped or curved crop
   bounds, seam points, neighboring rows, original and candidate crops,
   and the passage, coverage and CER diagnostics above. Capture
   geometry, ink ownership and reading decisions so they can be
   replayed independently. Check that the review can reproduce the
   chosen crop and raw reading before using approved cases for training.
4. [ ] Run the frozen rules on the existing seven Trinity and 32 Bezae
   sides and on fresh leaves. Compare pooled raw CER and per-page
   regressions, visually confirmed line coverage and clipping, false
   splits, marginal text admitted, and additional OCR calls and runtime.
   Promote a candidate only when it preserves verified text and
   improves coverage or raw CER without a raw CER regression by
   manuscript. Keep the assisted score as a separate review measure.

## Three-point splits on complete Trinity pages

**23 December 2026.** Compared ten visually screened merged regions on seven
Trinity O.4.24 sides. The sample included four training sides, validation
side f014v, and reused regression sides f017r and f018v. These regions were
separate from the ten approved review cases. The sample includes bowed and
sloped rows, with f014v's first box as a nearly straight control. The run used
the frozen v4 Trinity recognizer and the same source pixels, layout, detected
split endpoints, outer crop boundaries and row ordering in both split arms.
Only the middle point differed. Both arms shifted whole pixel columns before
recognition. All other crops produced identical OCR in the two split arms.

| Method | Full-text edits / 15,133 | Full-text CER | Greek edits / 12,492 | Greek letter CER | Unmatched reference rows |
| --- | ---: | ---: | ---: | ---: | ---: |
| Leave the selected boxes fused | 2,466 | 16.30% | 2,090 | 16.73% | 28 |
| Straight split between the detected ends | 1,457 | 9.63% | 1,238 | 9.91% | 8 |
| Three-point split through the detected gap | 1,464 | 9.67% | 1,244 | 9.96% | 8 |

On the three validation and regression sides alone, full-text edits went
from 671 to 672 over 6,448 scalars (**10.41% → 10.42%**) and Greek edits
from 556 to 557 over 5,297 letters (**10.50% → 10.52%**). The midpoint helped
f017r by three Greek letter edits (269 → 266). It added two on f014v and
two on f018v. This is a targeted comparison on reused pages with known fused
regions. It does not measure how reliably a production detector finds them.

**Line coverage.** Both split arms emitted 208 rows and had no blank readings.
The same eight reference rows remained unmatched under a monotone row
comparison, which flags heavily garbled or fused rows as well as omissions.
The unmatched rows were f001r 1, f001v 1–2, f004v 1–2, f017r 27–28 and
f018v 25. Row numbers are one-based within the supplied page transcription.
None of these unmatched rows was created by adding the midpoint. On f017r
the box immediately below the tested split still spans the last two rows.

**Clipping.** Every tested region still had some ink crossing the seam.
An adaptive threshold and connected-component check flagged 65 crossings for
the straight cut and 48 for three points. There were 32 crossings unique to
the straight split and 15 unique to the three-point split. These are ink
components, including some marks and descenders, so they are a clipping
indicator rather than a count of lost letters. Visual inspection shows the
three-point cut clears several middle-right strokes in f017r box 24
(reference rows 25–26). It still cuts strokes on f004v box 22 (rows 24–25),
including at the right of center where the lower line rises. The fixed outer
box also clips strokes at the top of f004v box 22 in both arms. Box indices
are zero-based.

The experiment used image evidence to trace the gap and the transcriptions
to score the output. Some training-region locations came from the existing
fused-crop evidence, which used transcriptions to find candidates. The output
contains all page rows. All 42 full-text and Greek edit distances matched
the independent C++ scorer. See the [page counts and hashes](results/v8/three-point-page-comparison.tsv).
Local scripts, OCR and annotated clipping comparisons are in
`work/three-point-pages-20261223/`.

### Midpoint gate and the final box on f017r

**23 December 2026.** Reran the same seven Trinity sides with the same
JPEGs, v4 model, transcriptions, source boxes and detected split endpoints.
Use the three-point seam only when it crosses strictly fewer connected ink
components. Ties keep the straight seam. Selection uses image pixels alone.
The midpoint was selected on six of the original ten regions. Every
unmodified row had the same OCR as in the straight run. Both original
controls were rechecked against the same page references.

| Method | Full-text edits / 15,133 | Full-text CER | Greek edits / 12,492 | Greek letter CER | Unmatched reference rows | Ink crossings |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Straight, original ten regions | 1,457 | 9.63% | 1,238 | 9.91% | 8 | 65 |
| Three points, original ten regions | 1,464 | 9.67% | 1,244 | 9.96% | 8 | 48 |
| Gated midpoint, original ten regions | 1,461 | 9.65% | 1,239 | 9.92% | 8 | 47 |
| Straight, including the final f017r box | 1,339 | 8.85% | 1,140 | 9.13% | 6 | 67 |
| Gated midpoint, including the final f017r box | 1,343 | 8.87% | 1,141 | 9.13% | 6 | 49 |

The gate saved 18 ink crossings across either set of regions. Each region
still had at least one crossing. In the original ten regions, eight components
became newly crossed in selected crops even though total crossings fell.
For example, f001r box 22 still cuts middle strokes. The gate kept the
straight seam on f004v box 22, where the midpoint increased crossings.
These component counts flag potential clipping. Outer edges do not enter
the seam count.

**Final f017r box.** Box 25 (zero-based) contains reference lines 27 and 28.
Both had been unmatched. The overlay confirms two body lines and a
catchword below the box. Both seams crossed two ink components, so the gate
kept the straight split. Adding it to the gated run improved f017r from
311 to 193 full-text edits (**14.71% → 9.13%**) and from 266 to 168 Greek
letter edits (**15.49% → 9.78%**). Both final lines now match, and every
earlier f017r reading in that run is identical. The six remaining unmatched
rows across the sample are f001r 1, f001v 1–2, f004v 1–2 and f018v 25.
There were no blank OCR outputs.

The final box still trims visible strokes at the top and right. A separate
two-line check expanded those edges while keeping the split and leaving
the catchword outside. The larger crop reduced full-text errors from 13 to 11
over 159 characters and Greek letter errors stayed at 9 over 127. This
edge adjustment is outside the whole-page totals above.

On the three validation and reused regression sides, the gated midpoint with
the final box split had 552 full-text and 457 Greek letter edits. Straight
splitting had 553 and 458 respectively. The pooled sample favors straight
splitting by four full-text edits and one Greek letter edit. Keep the
ink-based gate available for review and prioritize recovering other missed
merged rows. The [comparison table](results/v8/gated-midpoint-page-comparison.tsv)
records all counts. All 70 edit distances, including reused controls, matched
the independent C++ scorer. The local experiment and clipping overlays are
in `work/three-point-pages-20261223/`.

### Automatic merged line recovery

**23 December 2026.** Guarded single-column OCR now checks each unusually
tall crop for two body rows. It requires a gap supported across the width
and rejects a fitted seam that crosses strong ink. It recognizes both halves
and accepts the split only when each contains body-length text and the pair
recovers enough text. The split stays inside the original crop. A separate
check skips a low, shallow, detached right-side catchword fragment when
both the image and the reading support that choice. The automatic splitter
uses a straight seam that can slope. The three-point seam remains available
in manual review. For direct CLI comparisons, use
`--guarded-layout-recovery --tall-box-trigger` and disable the new stage
with `--no-merged-line-split` for the control.

Reran the same seven Trinity sides and eight selected Bezae sides from the
JPEGs using the v4 recognizers. The Bezae group included five training sides
(7v, 12v, 66v, 104v and 243v) and three validation or reused regression
sides (115v, 194v and 39v). This comparison holds LT's layout candidates
and OCR weights fixed. The earlier hand-selected-box experiment started
with different layouts on some pages.

| Cohort | Full-text CER, control → auto | Greek letter CER, control → auto | Unmatched reference rows | Accepted splits |
| --- | ---: | ---: | ---: | ---: |
| Trinity, seven sides | 10.01% → 5.25% (1,515 → 795 / 15,133) | 10.19% → 5.26% (1,273 → 657 / 12,492) | 16 → 3 | 7 |
| Bezae, eight selected sides | 16.42% → 14.18% (1,415 → 1,222 / 8,620) | 12.59% → 10.32% (895 → 734 / 7,109) | 23 → 19 | 4 |
| Bezae, 24 additional sides | 12.86% → 12.86% (3,279 / 25,498) | 9.80% → 9.80% (2,073 / 21,148) | 42 → 42 | 0 |

The additional Bezae sample was selected by a fixed page-ID hash from 12
validation and 12 reused regression sides after the rule was frozen.
Readings and geometry matched the control on all 24. The sample retains
the Bezae 299r image and transcription conflict, which accounts for 32 of
its 42 unmatched rows. The three Bezae held-out sides in the selected group
also stayed identical. The improvements from splitting came from training
sides in these selected page sets.

**f017r and the catchword.** The normal guarded contrast layout already
separates lines 27–28. The new stage excluded the trailing catchword fragment,
leaving 29 outputs for 28 reference rows, with the extra output at the top.
Full-text CER fell from 4.73% to 4.45% and Greek letter CER from 4.60% to
4.43%. Replaying the earlier frozen 26-box layout exercised the merged-box
case directly. LT split boxes 24 and 25 into four body rows, recovering
reference lines 25–28 with no catchword output. Replay full-text CER fell
from 18.35% to 7.43% and Greek letter CER from 18.81% to 7.86%. Unmatched
rows fell from four to zero. Both replay splits stayed inside the frozen
boxes. The seam in box 25 still crosses several strokes and the old top
and right crop edges still clip visible ink.

**Remaining line coverage and clipping.** There were no newly unmatched
reference rows on either manuscript. Trinity's remaining unmatched rows
were f001r 1, f004v 1 and f018v 25. Bezae still missed or garbled rows chiefly
on 7v (11 of the 19 unmatched rows in the selected sample). The splitter
rejected one seam on 7v that crossed a strong body row. Inspection shows
that crop contains portions of three rows. The accepted Bezae seams crossed
four ink components across three of the four split boxes. Trinity's seven
accepted seams crossed 28 components, with visible clipping near the middle
on f004v and near the original outer edges on f001v and f026r. The component
count includes marks and descenders. An unmatched row can still have some
recognized text.

The [retake counts and hashes](results/v8/automatic-merged-line-retest.tsv)
record the raw scores, split counts, unmatched row IDs and clipping indicators.
All 160 edit distances agreed with the independent scorer. The CLI, Layout
and Application suites passed. Local OCR, the frozen-layout replay and the
crop overlays are in `work/auto-merged-lines-20261223/`.

### Body edge and three-row retest

**23 December 2026.** Retested the same seven Trinity and 32 Bezae sides with
the frozen v4 recognizers. The control is the previous automatic merged-line
implementation. The new stage checks for ink crossing the upper and right
edges near the end of the body text. The top can extend only into the gap
above the crop. The right extension is bounded and masks the dark area
beyond the parchment in an extended fused crop. The bottom stays fixed
above the catchword. For a taller crop with no acceptable two-way split, LT
tries two separate seams. Both need sustained support and low ink, and all
three readings must pass the same body-text checks as a two-way split.

| Cohort | Full-text CER before → after | Greek letter CER before → after | Unmatched reference rows |
| --- | ---: | ---: | ---: |
| Trinity, same seven sides | 5.25% → 5.26% (795 → 796 / 15,133) | 5.26% → 5.27% (657 → 658 / 12,492) | 3 → 3 |
| Bezae, same eight selected sides | 14.18% → 12.80% (1,222 → 1,103 / 8,620) | 10.32% → 8.95% (734 → 636 / 7,109) | 19 → 16 |
| Bezae, same 24 additional sides | 12.86% → 12.86% (3,279 / 25,498) | 9.80% → 9.80% (2,073 / 21,148) | 42 → 42 |
| f017r, frozen fused-layout replay | 7.43% → 7.28% (157 → 154 / 2,114) | 7.86% → 7.80% (135 → 134 / 1,717) | 0 → 0 |

**f017r.** The final frozen box moved from top 2628 and right 1843 to top
2611 and right 1897. Its bottom stayed at 2777. The scan overlay shows
recovered ascenders and right-end lettering. The catchword below the box
stayed outside OCR. The longer seam crossed six ink components where the old
seam crossed five. Internal clipping and losses at the torn edge remain
possible. In the normal guarded run the right edge was already wide enough
and the top of reference row 27 moved 14 pixels upward. The catchword was
still excluded. That run added one full-text and one letter edit on f017r
(94 → 95 and 76 → 77). All 28 reference rows still matched.

**Bezae 7v.** LT split zero-based box 3 into three readings matched to
reference rows 3–5. Full-text edits fell from 430 to 311 over 1,041 scalars
(41.31% → 29.88%). Greek letter edits fell from 331 to 233 over 854 letters
(38.76% → 27.28%). Eight reference rows remain unmatched (11, 12, 14, 16,
20 and 29–31). The two new seams crossed two ink components each. Inspection
also shows outer-edge clipping at the top and bottom of the original
three-row box. Other Bezae pages retained identical reads and geometry.

The [page counts and hashes](results/v8/body-edge-triple-retest.tsv)
were checked against 160 independent edit distances. The local overlays in
`work/body-edge-triple-20261223/` show the previous box in red, the updated
box in green, and the seams in blue.

### Bezae 7v body-region recovery

**23 December 2026.** On 7v, the eight unmatched rows are visible on the
scan. Several longer rows overlap or are missing from the automatic layout.
Rows 29–31 continue the short centered body text at the foot of the page.
I selected the body region `[275, 270, 1500, 1600]` from the scan to exclude
the facing leaf and page frame. The [row recovery script](scripts/recover_sloped_rows.py)
estimated a slope of −0.034 (about −1.95°), straightened the region with
integer column shifts, and found 31 row bands from the ink profile. It
selected each row's main horizontal ink group to exclude isolated marginal
marks. LT recognized the resulting PAGE boxes with the same v4 package.
The transcriptions were used to score the readings after creating the
geometry. I compared crop variants on this training side and retained the
projection bands with LT's standard padding after larger padding performed
worse on this scan.

| Cohort | Full-text CER before → after | Greek letter CER before → after | Unmatched reference rows |
| --- | ---: | ---: | ---: |
| Bezae 7v | 29.88% → 9.32% (311 → 97 / 1,041) | 27.28% → 5.74% (233 → 49 / 854) | 8 → 0 |
| Same eight selected Bezae sides | 12.80% → 10.31% (1,103 → 889 / 8,620) | 8.95% → 6.36% (636 → 452 / 7,109) | 16 → 8 |
| Same 24 additional Bezae sides | 12.86% → 12.86% (3,279 / 25,498) | 9.80% → 9.80% (2,073 / 21,148) | 42 → 42 |
| Same seven Trinity sides | 5.26% → 5.26% (796 / 15,133) | 5.27% → 5.27% (658 / 12,492) | 3 → 3 |

**Line recovery on 7v.** All 31 reference rows matched in order. The eight
recovered rows were 11, 12, 14, 16, 20, 29, 30 and 31. Their Greek letter
edit counts were 2, 4, 2, 1, 0, 2, 1 and 0 respectively. Row numbers are
one-based. The other 38 pages were rerun with identical OCR and geometry.

**Clipping on 7v.** The previous three-line box had a horizontal top at
y=403 and bottom at y=516. The rectified crops retain the 16 confidently
row-assigned ink components that crossed those two old boundaries on rows
3 and 5. The padded crops on rows 3–5 had no residual clipping flags under
the same component check. Elsewhere the audit flagged ten components on
rows 9, 12, 16, 17, 23, 25 and 29. Inspection shows descenders at the
lower boundaries of rows 9, 12, 16 and 25 and touching strokes around the
16–17 and 28–29 boundaries. These are clipping indicators, including
marks and joined strokes. All flagged rows still have matched readings.

The rectification is available through an explicit body-region and PAGE
workflow. That region and the crop choice were verified on one Bezae side.
The remaining eight unmatched rows in the selected Bezae cohort are on
12v (25, 32 and 33), 66v (9 and 21), 104v (1 and 14) and 115v (33). Trinity
still has unmatched rows at f001r 1, f004v 1 and f018v 25, with the same
crop boundaries as in the prior retest. The [page counts and hashes](results/v8/bezae-7v-row-recovery-retest.tsv)
were checked against 156 independent edit distances. All 154 Python tests
passed. The local audit and
visual overlays are in `work/bezae-7v-row-recovery/`.

Run from `data/training.data` with the existing OpenCV, NumPy and Pillow
environment and a Release CLI build.

```sh
out=work/bezae-7v-rectified
python3 -B scripts/recover_sloped_rows.py images/bezae/7v.jpg "$out" \
  --region 275 270 1500 1600
dotnet ../../src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll \
  image ocr "$out/rows.page.xml" "$out/ocr.json" \
  --image "$PWD/$out/rectified.png" --package models/v4/bezae-adapted --format json
```

### Bezae 7v automatic body and clipping retest

**23 December 2026.** The PAGE recovery script now detects the body region
from the scan when no region is supplied. It groups nearby glyph-sized ink
components, selects the group with the most ink, and pads its bounds. On
7v it selected `[339, 263, 1480, 1597]` and estimated a slope of −0.033.
All 31 body rows matched in order, including the three short rows at the
foot of the page. The transcription was used only for scoring.
[Row recovery script](scripts/recover_sloped_rows.py)

The clipping audit found ten components that crossed a crop boundary
and could be confidently assigned to one row. The recovery restored
102 strong-ink pixels across rows 9, 12, 16, 17, 23 and 25. Two further
components touched across rows 16–17 and 28–29. Checking their narrow
connections showed that each fragment already fit within its own row crop.
No flagged clipping remained under this component audit, which measures
strong ink. The restored crops cost five full-text edits and three Greek
letter edits compared with the unrestored automatic crops.

| 7v layout | Full-text CER | Greek letter CER | Unmatched reference rows |
| --- | ---: | ---: | ---: |
| Previous manual region | 9.32% (97 / 1,041) | 5.74% (49 / 854) | 0 |
| Automatic region | 9.89% (103 / 1,041) | 6.09% (52 / 854) | 0 |
| Automatic region with restored strokes | 10.37% (108 / 1,041) | 6.44% (55 / 854) | 0 |

| Same page cohort | Full-text CER before → after | Greek letter CER before → after | Unmatched reference rows |
| --- | ---: | ---: | ---: |
| Eight selected Bezae sides | 10.31% → 10.44% (889 → 900 / 8,620) | 6.36% → 6.44% (452 → 458 / 7,109) | 8 → 8 |
| 24 additional Bezae sides | 12.86% (3,279 / 25,498) | 9.80% (2,073 / 21,148) | 42 → 42 |
| Seven Trinity sides | 5.26% (796 / 15,133) | 5.27% (658 / 12,492) | 3 → 3 |

The other 38 sides ran through the existing guarded LT workflow and
reproduced their OCR output and crop geometry. The eight unmatched rows
in the selected Bezae cohort remain on 12v (25, 32, 33), 66v (9, 21),
104v (1, 14) and 115v (33). Trinity still has unmatched rows at f001r 1,
f004v 1 and f018v 25. The remaining unmatched counts on the 24 additional
Bezae sides are recorded by page in the retest. The automatic detector
and stroke restoration were evaluated on 7v, a training side. The 157
Python tests and 158 independent edit-distance checks passed.
[Per-page retest and hashes](results/v8/bezae-auto-body-retest.tsv)

Run the recovery through LT's explicit PAGE workflow from
`data/training.data`. The manifest records the body bounds, crop changes
and source image hash.

```sh
out=work/bezae-7v-automatic
python3 -B scripts/recover_sloped_rows.py images/bezae/7v.jpg "$out" --restore-clipping
dotnet ../../src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll \
  image ocr "$out/recovered.page.xml" "$out/ocr.json" \
  --image "$PWD/$out/recovered.png" --package models/v4/bezae-adapted --format json
```

### Bezae recognition and automatic body detection on additional pages

**23 December 2026.** I kept the recovered crops on 7v and compared local
models on the same raster. The v4 Bezae package still scored best. I then
tested white margins around the crops with that package. Eight pixels on
each side gave the lowest full-text CER and tied the four-pixel margin on
Greek-letter CER. Vertical padding worsened both measures. The eight-pixel
setting preserved every original crop pixel, including the 102 strong-ink
pixels restored from ten components. All 31 reference rows still matched,
and the strong-ink audit still had no unresolved clipping flags.

| 7v reading | Full-text CER | Greek-letter CER | Unmatched reference rows |
| --- | ---: | ---: | ---: |
| Previous automatic body with restored strokes | 10.37% (108 / 1,041) | 6.44% (55 / 854) | 0 |
| Same recovered crops with eight white pixels on each side | 9.51% (99 / 1,041) | 5.85% (50 / 854) | 0 |
| Earlier manual region, before stroke restoration | 9.32% (97 / 1,041) | 5.74% (49 / 854) | 0 |

I tried automatic body detection on all 13 other Bezae sides with
unmatched lines. On 66v, 75v and 97v, excluding oversized connected
components from the layout analysis kept the projections focused on the
writing. LT continued to recognize the source crops. The detector and
clipping recovery used the images alone. I selected the recovered layouts
for this retest after comparing them with the known transcriptions. Each
retained Bezae layout with newly recovered lines matched the complete
reference in order, added no unmatched OCR rows, and improved both CER
measures. These choices do not constitute an automatic selection rule for
unseen pages.

| Bezae side | Previously unmatched rows now recovered | Full-text edits before → after | Greek-letter edits before → after | Remaining ambiguous clipping flags by row |
| --- | --- | ---: | ---: | --- |
| 12v | 25, 32, 33 | 152 → 92 | 89 → 35 | None |
| 66v | 9, 21 | 184 → 137 | 116 → 71 | None |
| 115v | 33 | 90 → 79 | 37 → 29 | 3, 8, 18 |
| 334v | 4 | 106 → 85 | 65 → 39 | 8 |
| 94v | 10 | 94 → 76 | 50 → 36 | 32 |
| 75v | 4 | 97 → 51 | 50 → 12 | 5, 14 |
| 97v | 4, 8 | 96 → 44 | 53 → 14 | 25, 28, 29 |
| 178v | 33 | 137 → 101 | 85 → 49 | 18 |

The retained crops on these eight pages restored 19 ink components.
The clipping flags are possible cuts or touching components in the
strong-ink audit. On 66v, 75v and 97v the audit used the frame-filtered
mask. All flagged rows still have matched readings.

| Same page cohort | Full-text CER before → after | Greek-letter CER before → after | Unmatched reference rows |
| --- | ---: | ---: | ---: |
| Eight selected Bezae sides | 10.44% → 8.97% (900 → 773 / 8,620) | 6.44% → 4.87% (458 → 346 / 7,109) | 8 → 2 |
| 24 additional Bezae sides | 12.86% → 12.18% (3,279 → 3,106 / 25,498) | 9.80% → 9.08% (2,073 → 1,920 / 21,148) | 42 → 36 |
| Seven Trinity sides | 5.26% (796 / 15,133) | 5.27% (658 / 12,492) | 3 → 3 |

The guarded rerun reproduced the previous OCR and geometry on all 39
sides before replacing the nine tested candidates. The retained Bezae
readings still miss 104v rows 1 and 14, 14v row 31, 278v row 33 and 478v
rows 2 and 27. Some automatic variants matched the missing body text on
104v, 14v and 278v but also admitted frame, stains or marginal writing.
On 478v, the automatic variants lost additional reference matches.
The 32 unmatched rows on 299r remain the documented Latin-image and
Greek-transcription conflict. Trinity remains unmatched at f001r 1,
f004v 1 and f018v 25. All 159 Python tests and 356 independent
edit-distance checks passed.
[Per-page scores, clipping flags, and hashes](results/v8/bezae-body-recognition-retest.tsv)

One exploratory invocation omitted the local package flag and sent the
recovered 7v crops to the configured Gemini 4 Neon OCR service. That
reading was excluded from the local comparison and cohort totals.

Run from `data/training.data` with the Release CLI. For 66v, 75v and 97v,
replace `--recognition-side-padding 8` with `--ignore-frame-ink` and use
the corresponding scan and a fresh output directory. For the other
recovered Bezae sides only `--restore-clipping` is needed.

```sh
out=work/bezae-7v-margin-retest
python3 -B scripts/recover_sloped_rows.py images/bezae/7v.jpg "$out" \
  --restore-clipping --recognition-side-padding 8
dotnet ../../src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll \
  image ocr "$out/recovered.page.xml" "$out/ocr.json" \
  --image "$PWD/$out/recovered.png" --package models/v4/bezae-adapted --format json
```

### Bezae 104v heading and merged-line retest

**23 December 2026.** The earlier layout missed the faint heading on
line 1 and merged line 14 with line 15. I selected separate heading and
body bounds from the scan. The body bounds end above the marginal note
and before the facing leaf. The recovery script traces the dark left
frame, replaces it with adjacent paper color, and excludes oversized
components from the row projection. Keeping detached ink within each
body band preserves writing across damaged areas, including the left
half of line 4.

The new PAGE layout has 34 crops and all 34 match the reference in order.
There are no unmatched OCR rows. Local OCR read the visible heading as
`ΚΑΤΑ`. The seven remaining Greek letters in the reference are still
unread, so line 1 is a partial reading. Line 14 now has its own crop and
one Greek-letter substitution. The frame and marginal writing produced
no OCR rows in the retained layout.

| Page or cohort | Full-text CER before → after | Greek-letter CER before → after | Unmatched reference rows |
| --- | ---: | ---: | ---: |
| Bezae 104v | 13.33% → 11.00% (154 → 127 / 1,155) | 9.16% → 5.64% (86 → 53 / 939) | 2 → 0 |
| Bezae 7v | 9.51% (99 / 1,041) | 5.85% (50 / 854) | 0 → 0 |
| Same eight selected Bezae sides | 8.97% → 8.65% (773 → 746 / 8,620) | 4.87% → 4.40% (346 → 313 / 7,109) | 2 → 0 |
| Same 24 additional Bezae sides | 12.18% (3,106 / 25,498) | 9.08% (1,920 / 21,148) | 36 → 36 |
| Same seven Trinity sides | 5.26% (796 / 15,133) | 5.27% (658 / 12,492) | 3 → 3 |

The strong-ink audit verified 525 restored source pixels in four
components on 104v rows 3, 7, 9 and 31. Two touching or possibly clipped
components are still flagged around row 13. The 7v recovered raster,
PAGE layout and OCR reproduced byte for byte, including all ten restored
components. The other 38 sides reproduced their previous readings and
geometry. The additional Bezae cohort still has unmatched rows on 14v
(31), 278v (33), 478v (2, 27), and 32 on 299r under the documented
source conflict. Trinity still has unmatched rows at f001r 1, f004v 1
and f018v 25. Prior clipping flags on those pages are unchanged.

Every OCR invocation in this retest named a local v4 package and ran
with network access denied. All 161 Python tests and 156 independent
edit-distance checks passed.
[Local per-page scores, clipping flags, and hashes](results/v8/bezae-104v-local-retest.tsv)

Run from `data/training.data` with a Release CLI. The bounds below were
reviewed for this scan.

```sh
out=work/bezae-104v-heading-retest
python3 -B scripts/recover_sloped_rows.py images/bezae/104v.jpg "$out" \
  --region 171 289 1330 1603 --heading-region 520 141 641 178 --min-pitch 35 \
  --ignore-frame-ink --mask-left-frame --keep-detached-ink --restore-clipping
sandbox-exec -p '(version 1) (allow default) (deny network*)' \
  dotnet ../../src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll \
  image ocr "$out/recovered.page.xml" "$out/ocr.json" \
  --image "$PWD/$out/recovered.png" --package models/v4/bezae-adapted --format json
```

### Bezae 104v row 13 stroke retest

**23 December 2026.** I reviewed both flagged components on the
rectified scan. The first combines ink from rows 12 and 13 across a
stain. I divided it at rectified y=449 and verified that each crop
contains its assigned ink. The second is the long stem of the phi on
row 13. I extended that crop to include the 28 strong-ink pixels above
its old edge and the 17 below it, and masked the reviewed neighboring
fragments where they appeared in overlapping crops. The four earlier
repairs on 104v still contain their 525 restored pixels. This audit has
no unresolved clipping flags on 104v. The reviewed assignments are
bound to the rectified image and its row layout.
[Reviewed contact assignments](results/v8/bezae-104v-contact-review.json)

I tried wider and separate heading crops, local contrast adjustment,
color-channel separation and resizing with four local Bezae packages.
The v4 package sometimes returned `ΚΑΤΑΝ` on a wider crop, but nearby
variants and the other packages disagreed on the extra character. The
mark also falls in the damaged area of the scan. The retained `ΚΑΤΑ`
leaves seven reference letters unread. All 34 rows
match in order. Row 13 now reads `Δ ΑΥΤΟΥ ΟΥΚΗΝ ΕΚΕΙΝΟΣ ΤΟΦΩΣ` and
still misses the iota in `ΔΙ`. Four white pixels on each side of this
crop retained the same Greek edit count after extending it. The page
has two additional full-text edits compared with the prior retest.

| Page or cohort | Full-text CER before → after | Greek-letter CER before → after | Unmatched reference rows |
| --- | ---: | ---: | ---: |
| Bezae 104v | 11.00% → 11.17% (127 → 129 / 1,155) | 5.64% (53 / 939) | 0 → 0 |
| Bezae 7v | 9.51% (99 / 1,041) | 5.85% (50 / 854) | 0 → 0 |
| Same eight selected Bezae sides | 8.65% → 8.68% (746 → 748 / 8,620) | 4.40% (313 / 7,109) | 0 → 0 |
| Same 24 additional Bezae sides | 12.18% (3,106 / 25,498) | 9.08% (1,920 / 21,148) | 36 → 36 |
| Same seven Trinity sides | 5.26% (796 / 15,133) | 5.27% (658 / 12,492) | 3 → 3 |

The other 38 sides reproduced their previous OCR and crop geometry.
The 7v recovered raster, PAGE layout and OCR reproduced byte for byte,
including all ten restored components. The additional Bezae cohort
still has unmatched rows on 14v (31), 278v (33), 478v (2, 27), and 32
on 299r under the documented source conflict. Trinity still has unmatched
rows at f001r 1, f004v 1 and f018v 25. Earlier clipping flags on the other
sides are unchanged.

All OCR used explicit local packages with network access denied. The
162 Python tests and 156 independent edit-distance checks passed.
[Local per-page retest](results/v8/bezae-104v-strokes-local-retest.tsv)

To reproduce 104v, use a fresh output folder and the commands in the
preceding section. Add `--contact-review results/v8/bezae-104v-contact-review.json`
to the recovery command.

### Bezae 104v image-verified passage assistance

**23 December 2026.** I inspected all 58 differences against the source scan
and rectified crops. The review accepted 28 corrections, kept 25 readings
and left five undecided where damage or stitching obscured the letters.
The corrections changed 16 OCR rows. On line 13 the image shows the iota
after delta in `ΔΙ`. On line 4 the full-resolution scan shows Bezae's
`ΕΝΕΓΕΤΟ`, so both suggestions that would have changed the consonant
order were rejected. Visible abbreviations and interlinear additions
were preserved or recorded in the decision notes. [Decision receipt](results/v8/bezae-104v-passage-decisions.json)

| 104v reading | Full-text CER | Greek-letter CER | Unmatched reference rows |
| --- | ---: | ---: | ---: |
| Raw local OCR | 11.17% (129 / 1,155) | 5.64% (53 / 939) | 0 |
| Image-verified assisted reading | 8.48% (98 / 1,155) | 2.24% (21 / 939) | 0 |

The five unresolved suggestions are on rows 2, 4, 6, 10 and 21. The
heading remains `ΚΑΤΑ`, with seven reference letters unread. The
assisted comparison uses the same diplomatic transcription and scoring
rules as the raw result. The passage proposals came from LT's local
Patriarchal reference, with changes accepted from the image. This CER
measures the reviewed reading. The assisted output preserves the original
OCR and its 34-row geometry. The review replay and 140 independent
edit-distance checks passed.
[Per-page and per-line scores](results/v8/bezae-104v-passage-assisted-cer.tsv)

Apply the saved decisions with the Release CLI from `data/training.data`.
The command uses the existing local OCR, with network access disabled.

```sh
sandbox-exec -p '(version 1) (allow default) (deny network*)' \
  dotnet ../../src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll \
  new-testament apply work/bezae-104v-strokes/104v-reviewed/ocr.json \
  results/v8/bezae-104v-passage-decisions.json work/104v-assisted-replay.json
```

### Bezae 299r Latin reference and layout retest

**23 December 2026.** The IGNTP Latin TEI identifies folio 299r on
Cambridge canvas 578. Its 33 numbered body rows match the visible Latin
from the end of Mark 4 through 5:13, and its bottom-margin note supplies the two Greek
footer rows. The reference extraction uses the original hand in
corrections and retains visible abbreviations. The earlier 75.00% result
used the duplicated Greek reference from 298v. This retest uses the
Latin reference for the body and scores the Greek footer separately.
[Pinned IGNTP transcription](https://github.com/itsee-birmingham/codex-bezae/blob/e8178f122418ec215ab402b74ddf14b8f763f083/Bezae-Latin.xml) · [Source license](https://github.com/itsee-birmingham/codex-bezae/blob/e8178f122418ec215ab402b74ddf14b8f763f083/license.md)

The reviewed PAGE layout starts the body at source x=128, beyond the
facing-page writing, and ends it at x=1360, before the dark frame.
Row 1 ends at x=1010 to exclude the separately transcribed chapter
numeral. Gap boundaries and three reviewed ascender corrections
preserve the 33 body rows. Rows 34 and 35 have separate footer crops.
Box 36 is removed. LT imported and recognized all 35 supplied boxes
with the pinned local package.
[Reviewed PAGE layout](results/v8/bezae-299r-reviewed.page.xml)

| Scope and local recognizer | Full-text CER, old → reviewed crop | Letter CER, old → reviewed crop |
| --- | ---: | ---: |
| Latin body, Kraken with CATMuS Medieval 1.6.0 | 58.78% → 49.90% (609 → 517 / 1,036) | 57.04% → 46.48% (486 → 396 / 852) |
| Greek footer, Kraken with Greek Minuscule | 37.14% → 40.00% (13 → 14 / 35) | 24.14% → 31.03% (7 → 9 / 29) |
| Latin body, Tesseract Latin | 120.85% → 82.24% (1,252 → 852 / 1,036) | 100.94% → 79.11% (860 → 674 / 852) |

Both columns use the corrected references and compare the same local
recognizer before and after the crop change. Full-text CER ignores case
and normalizes whitespace. Letter CER counts letters with diacritics
folded. Kraken returned text for all 35 reviewed crops. Body rows 26, 1
and 11 have the most letter edits. The strong-ink audit's only remaining
flag is a mark crossing the top of row 1 that appears to be a pencil
bracket. The footer readings still have errors despite the separate
crops. The comparison covers 299r only.

All OCR ran with network access denied. The results include 48 independent
edit-distance checks. The crop recipes, extracted reference with attribution,
and line readings are in `work/bezae-299r-latin/`. From
`data/training.data`, run `python3 -B work/bezae-299r-latin/retest.py kraken`
or pass `tesseract` in the final argument to use that engine.
[Scores and hashes](results/v8/bezae-299r-latin-retest.tsv) · [CATMuS Medieval model](https://zenodo.org/records/21488839)

### Bezae 299r image-verified passage assistance

**23 December 2026.** I compared all 33 Latin body crops and both Greek
footer crops with the matching IGNTP transcription and inspected every
line on the scan. The review corrects the visible writing and excludes
reverse-side show-through and the pencil bracket. Editorial word spaces
and lowercase follow the scoring convention. Abbreviations such as
`spu`, `dms` and `ihs` remain abbreviated. The Greek footer has its own
image review and output. [Decision receipt](work/bezae-299r-passage-audit/review-decisions.json)

| Scope | Raw full-text CER | Assisted full-text CER | Raw letter CER | Assisted letter CER |
| --- | ---: | ---: | ---: | ---: |
| Latin body, 33 lines | 49.90% (517 / 1,036) | 0.29% (3 / 1,036) | 46.48% (396 / 852) | 0.23% (2 / 852) |
| Greek footer, 2 lines | 40.00% (14 / 35) | 0.00% (0 / 35) | 31.03% (9 / 29) | 0.00% (0 / 29) |

The Latin assisted reading keeps the visible `et` on line 13 and
`introeamus` on line 30. The scoring reference uses the underlying
first-hand readings `ec` and `introeumus`. The third full-text difference
is a punctuation mark after `dm` on line 20 that the scan does not resolve.
The assisted scores measure the scan-checked reading with the scoring
reference in view. Raw OCR keeps its own scores.

Kraken reproduced all 35 raw readings locally with network access denied.
The review verified the source pixels for every crop, retained the
35-row PAGE layout, and passed 148 independent edit-distance checks.
[Per-line and section scores](results/v8/bezae-299r-passage-assisted-cer.tsv) · [Latin assisted reading](work/bezae-299r-passage-audit/body-assisted.txt) · [Greek assisted footer](work/bezae-299r-passage-audit/footer-assisted.txt)

### Bezae 478v image-verified passage assistance

**23 December 2026.** The matching Greek transcription covers
Acts 15:21–29 on Cambridge canvas 789. The VMR export contains 34
records for 33 physical manuscript rows. The IGNTP TEI places the
uncertain epsilon of VMR record 2, a lacuna, and VMR record 3 on one
physical line. The stain at the left of that line obscures the
uncertain epsilon. The visible reading starts with `ΕΝ ΤΑΙΣ ΣΥΝΑΓΩΓΑΙΣ`.
The comparison keeps the uncertain epsilon in the reference and
combines records 2 and 3 into one row without changing the page
denominators. [Pinned IGNTP Greek TEI](https://github.com/itsee-birmingham/codex-bezae/blob/e8178f122418ec215ab402b74ddf14b8f763f083/Bezae-Greek.xml)

VMR record 27 is physical row 26. The guarded run skipped this band
between the lines ending `ΙΗΥ ΧΡΥ` and beginning `ΑΠΕΣΤΑΛΚ`. I added
the source crop `[410, 1344, 1110, 1376]` and retained all 32 previous
boxes and readings in the raw comparison. The local v4 OCR returned
`ΕΙΣ ΠΑΝΤΑΠΟΙΑΟΝ` on the new crop. The scan supports `ΕΙΣ ΠΑ`.
Abrasion prevents a firm reading of the continuation, so the assisted
output records it as unreadable. Its absent letters count as deletions
in CER. [Reviewed 33-box PAGE layout](results/v8/bezae-478v-reviewed.page.xml)

| 478v reading | Full-text CER | Greek-letter CER |
| --- | ---: | ---: |
| Previous guarded local OCR | 23.80% (247 / 1,038) | 20.02% (176 / 879) |
| Raw local OCR with the recovered crop | 22.35% (232 / 1,038) | 18.54% (163 / 879) |
| Image-assisted reading | 19.46% (202 / 1,038) | 17.97% (158 / 879) |

I reviewed all 33 physical rows and made changes on 19, including
word division and visible letter corrections. Uncertain raw passages
are flagged in the receipt, with the newly recovered row's unreadable
tail explicitly withheld. VMR record 2's uncertain letter and the
unreadable continuation of record 27 remain unresolved. The assisted
score uses the known transcription to guide image review.

All OCR used an explicit local package with network access denied.
The guarded baseline reproduced byte for byte. The Release CLI
imported all 33 supplied PAGE boxes and reproduced the targeted crop's
raw reading. All 204 independent edit-distance checks passed.
[Decision receipt](work/bezae-478v-passage-audit/review-decisions.json) · [Per-page and per-line scores](results/v8/bezae-478v-passage-assisted-cer.tsv)

### Bezae 474v image-verified passage assistance

**23 December 2026.** The matching Greek transcription covers Acts
14:16–24 on Cambridge canvas 781. All 33 OCR rows match the reference
in order. Rows 25–31 account for 72 of the 139 raw Greek-letter edits
(52%). Rows 27, 25 and 26 produce the most letter errors. The scan shows
faint recto ink across those rows, with reverse-side writing visible
through the parchment. Several original boxes also extend into the
facing-page strip. [Pinned IGNTP Greek TEI](https://github.com/itsee-birmingham/codex-bezae/blob/e8178f122418ec215ab402b74ddf14b8f763f083/Bezae-Greek.xml)

The targeted raw run uses the same v4 local package and new crops for
rows 24–31. Those crops exclude the outer margins and facing page, and
use shared vertical gaps between neighboring rows. The other rows use
the earlier guarded crops and readings. Applying the new bands to the
whole page gave 19.23% full-text CER and 15.77% Greek-letter CER.
Contrast enhancement amplified show-through and performed worse in
OCR. The targeted choice was evaluated on this known page.
[Reviewed PAGE layout](results/v8/bezae-474v-reviewed.page.xml)

| 474v reading | Full-text CER | Greek-letter CER | Unmatched reference rows |
| --- | ---: | ---: | ---: |
| Previous guarded raw OCR | 20.58% (198 / 962) | 16.99% (139 / 818) | 0 |
| Targeted raw OCR | 18.30% (176 / 962) | 14.79% (121 / 818) | 0 |
| Image-assisted reading | 9.56% (92 / 962) | 9.41% (77 / 818) | 0 |

The image review changed 26 rows, including visible letter corrections
and word divisions. It kept the visible later-hand additions `ΤΑΣ`
on row 5 and `ΣΥΝ` on row 19. The first-hand scoring transcription
represents these places differently. Worn text remains provisional,
especially on rows 25, 26, 27 and 29. The assisted score measures the
scan-checked reading with the matching transcription in view.
[Decision receipt](work/bezae-474v-passage-audit/review-decisions.json) · [Assisted reading](work/bezae-474v-passage-audit/474v-assisted.txt)

Every OCR run used an explicit local model with network access denied.
The guarded baseline reproduced byte for byte, and LT imported all
33 reviewed PAGE boxes and reproduced the eight targeted readings.
All 272 independent edit-distance checks passed.
[Per-line and page scores](results/v8/bezae-474v-passage-assisted-cer.tsv)

### Bezae 66v image-verified passage assistance

The matching Greek transcription is Matthew 20:17–26 on Cambridge
canvas 188. The IGNTP transcription and the VMR scoring reference both
identify the same 33 body rows. In the previous raw OCR, removing
whitespace from both texts before full-text scoring reduced the edit
count from 137 to 71. The largest letter errors were on rows 19, 28
and 31 at eight each. The six rows at the bottom contributed 30 of
the 71 Greek-letter edits. Faint and worn ink accounts for many errors
there, and the original crops cut into the pale endings of rows 32
and 33. [Pinned IGNTP Greek TEI](https://github.com/itsee-birmingham/codex-bezae/blob/e8178f122418ec215ab402b74ddf14b8f763f083/Bezae-Greek.xml)

The reviewed layout trims the left edges of rows 10 and 26 to exclude
the lection annotation and section numeral `ΣΒ` beside row 10 and
`ΣΓ` beside row 26. The row 10 crop removes the spurious `Η ΟΣΜ`
from OCR. Modest right extensions on rows 32 and 33 recover the visible
lambda in `ΘΕΛ` and the final `ΘΕ` in `ΓΕΝΕΣΘΕ`. The other 29
crops were preserved and returned identical local OCR text.
[Reviewed PAGE layout](results/v8/bezae-66v-reviewed.page.xml) · [Crop manifest](results/v8/bezae-66v-reviewed-manifest.json)

| 66v reading | Full-text CER | Greek-letter CER | Unmatched reference rows |
| --- | ---: | ---: | ---: |
| Previous raw OCR | 12.84% (137 / 1067) | 8.02% (71 / 885) | 0 |
| Raw OCR with four reviewed crops | 11.81% (126 / 1067) | 7.01% (62 / 885) | 0 |
| Image-assisted reading | 0.56% (6 / 1067) | 0.68% (6 / 885) | 0 |

The assisted reading changes 28 rows using legible strokes and editorial
word divisions. It preserves the manuscript's spellings and abbreviations,
including `ΑΝΑΒΕΝΟΜΕΝ`, `ΜΑΣΤΕΙΓΩΣΑΙ`, `ΙΗΣ` and the first-hand
`ΑΙΤΕΙΤΕ`. All six residual edits are on two provisional rows. Row 31
has worn ink in the middle of `ΚΑΤΕΞΟΥΣΙΑΖΟΥΣΙΝ` and after `ΑΥΤΩ`.
On row 32, the two uncertain positions are the end of `ΥΜΕΙΝ` and the
terminal eta of `ΘΕΛΗ`. The extended crops include those areas, and
the weak ink still leaves the readings unresolved. The assisted score
is for the scan-checked reading with the transcription in view.
[Decision receipt](results/v8/bezae-66v-passage-decisions.json) · [Assisted reading](results/v8/bezae-66v-assisted.txt)

All OCR ran with the explicit v4 local Nomikos package and network
access denied. The earlier raw result reproduced byte for byte. All 33
crops were checked against their OCR input and 204 independent
edit-distance checks passed. Before generalizing the four crop edits,
test margin exclusion and weak right-edge recovery on held-out Bezae
pages. Track marginal text admitted, body letters clipped, and raw
Greek-letter CER together.
[Per-line and page scores](results/v8/bezae-66v-passage-assisted-cer.tsv)

## Validation trials with the larger models

These trials use only the 70 validation sides. Each row changes one decision
relative to seed 20261217. The default and experimental readings use the same
78,171 reference scalars and 64,473 Greek letters. No scores from these
experiments were used to pick readings on the regression pages.

| Decision | Full-text edits | Full CER | Letter edits | Letter CER | Better / tied / worse full text |
| --- | ---: | ---: | ---: | ---: | ---: |
| Current guarded selection | 8,628 | 11.04% | 5,030 | 7.80% | — |
| Compare layouts even at mean confidence ≥0.95 | 8,045 | 10.29% | 4,494 | 6.97% | 7 / 63 / 0 |
| Retry only with a box ≥1.5× the page median height | 8,098 | 10.36% | 4,542 | 7.04% | 6 / 64 / 0 |
| Vote on matching boxes across the three seeds | 8,426 | 10.78% | 4,918 | 7.63% | 47 / 9 / 14 |

**Layout cost and coverage.** The first trial disabled only the mean-confidence
shortcut. LT still required gains above 7% of the primary confidence sum,
or 4% for gap repair and sloped lines. It evaluated 74 extra layouts on
45 sides. Replaying the [existing height rule](results/v6/fused-cut-review.json)
on the primary boxes alone required 24 extra layouts on 16 sides and retained
530 of 583 saved edits. Seeds 20261218 and 20261219 also improved under the
full comparison, from 8,513 to 7,890 and 8,694 to 7,944 full-text edits,
with eight and nine wins respectively and no page-level losses.

On the seven changed sides for seed 20261217, exact Greek-letter row matches
rose from 109 to 169. Counting repeated rows separately within each page,
66 matches appeared and **six disappeared**. On 115v mean confidence was
0.958. Comparing layouts reduced letter errors from 141 to 37 but the last
crop covered two lines and lost a previously correct 23-letter final row.
This is why a lower page score alone cannot authorize replacing a layout.

**Three-model agreement.** Align each other seed's reading to seed 20261217
by character on identical boxes. Accept a changed character, deletion or gap
insertion only when both agree. Preserve the first reading elsewhere. This
hurt 14 sides overall. On BnF it improved all six sides, from 990 to
932 / 6,273 full-text edits (**14.86%**) and 465 to 437 / 5,079 letters
(**8.60%**). Treat this as a BnF experiment on three leaves.

## How to check this review

<details>
<summary>Split corrections, training comparisons, checksums and reproduction</summary>

- [x] Reconcile the [eighth-cycle report](RESULTS.md#eighth-cycle--all-pair-finalist-completion-for-trinity-and-bnf-2026-12-22)
      with the actual split. Validation contains **58 Bezae, six BnF and six
      Trinity sides**. BnF used automatic project columns with normalized layout
      contrast. Bezae and Trinity used guarded segment OCR. The [saved BnF score](results/v8/scores-bnf-rebuilt-all-validation.json)
      expects all 44 sides and flags 38 outside validation as missing.
      [Bezae](results/v8/scores-bezae-rebuilt-all-validation.json) similarly flags
      339. This review checked every expected in-split ID against the original
      transcription and the run receipts. It found no in-split failures.
- [x] Complete the seed 20261217 old-pool comparison. I exported the frozen
      BnF and Trinity controls separately and ran whole-page validation.
      Full-text edits for old → rebuilt were Bezae 8,198 → 7,027, BnF
      1,037 → 990 and Trinity 665 → 611. All fits used three epochs.
      The pools also grew from 10,010 to 11,304 lines. This comparison
      cannot separate additional training examples from better alignment.
      Repeating the crop selection rule across all three seeds gives only
      four shared Bezae validation IDs out of 250 per seed, 174 of 250 BnF
      and 159 of 159 Trinity. The whole-page inputs stay fixed.
- [x] Check the [training-pair provenance](results/v6/training-pairs.json)
      against the teacher weights on all 280 Bezae training sides. Reconstruct
      Bezae v2's 600 IDs with [select_lines](scripts/fine_tune.py#L61), seed
      20261217, dataset digest prefix `eac8b299` and zero capacity exclusions.
      Its checkpoint `008fb9a12fa9` matches BnF v2's initialization. This
      supersedes the earlier claim about excluding every target leaf.
- [x] Compare raw and draft text using [LT's full-text profile](../../src/LeviathanText.Evaluation/TextComparison.cs),
      [Python](scripts/score.py) and the [independent C++ distance](scripts/independent_distance.cpp).
      All 2,390 distances agreed across the core readings, controls and trials.
      Sum edits over reference scalars after NFC, full case folding and NFC.
      Retain marks, punctuation, spaces and line breaks. Score Greek base
      letters separately. [Draft verification](scripts/verify_spacing_workflow.py)
      checked the source, spacing weights, row order, boxes and reversible edits.
      On 63 reused regression leaves, the raw gain over v3 was 6.06 percentage
      points (95% paired interval 5.12–7.00, 10,000 resamples within manuscript,
      seed 20261222). The interval describes these reused leaves.
- [x] Verify file integrity for the 568 blinded cases and the 12,194-task queue. The old
      fused-cut bundle failed verification after the checkout moved. A fresh
      local copy in `work/review-v7/fused-cuts-20261222/review.html` passed.
      All 170 assets and 99 proposals agree after resolving paths and derived
      IDs. The new bundle ID begins `a77cbf6720d0`. Start a new receipt for
      this bundle. No approvals were issued. All 126 Python and 17 review UI
      tests passed.

The [review table](results/v8/full-page-review.tsv) contains one row per side.
Score columns contain edit counts. Divide by `full_scalars` or `letters` after
summing across the chosen sides. `raw` uses seed 20261217. `compare17` through
`compare19` bypass only the confidence shortcut. `tall_retry` selects which
seed-17 comparisons to use in the cheaper trial. Empty trial fields on the
test split mean untested. Each row binds the model, OCR and draft by SHA-256.

The reference hash begins `0063e60d27bd` and the Release CLI hash begins
`458c73459cb3`. Local packages are in `work/plan-review-v8/models/` under
`<witness>-rebuilt-all`. The first seed's ONNX hashes start with `a1ee172c4216`
(Bezae), `96198a560d73` (BnF) and `743c29bbdffa` (Trinity). The diagnostic
harness reproduced all 192 original single-column validation page runs across
the three seeds before comparing alternatives. No experiment changed LT or
the frozen packages.

With the ignored local files present, recheck the saved runs from
`data/training.data`. The local `recipe.sh` records the image and spacing
commands. `old.sh` records the separate control exports. The comparison
harness and logs are in the same directory.

```sh
r=work/plan-review-6d81506
python3 -B "$r/audit.py"
python3 -B "$r/detail.py"
python3 -B "$r/probe-report.py"
python3 -B "$r/vote.py"
python3 -B "$r/ledger.py"
```

</details>

## December 19–22 review and implementation archive

<details>
<summary>Prior review, previous checklist and implementation records through cycle eight</summary>

The checklist and claims below reflect earlier runs. The current review above
supersedes the priorities, split counts, training ancestry and bundle paths.

**20 December follow-up:** the [timed review queue](scripts/REVIEW_QUEUE.md),
[blinded pair audit](scripts/BLINDED_PAIR_REVIEW.md) and
[fused-cut approval/export](scripts/FUSED_CUT_REVIEW.md) are prepared and
source-verified. Human review is next. This preparation measures no new CER
gain; the earlier measurements below remain historical evidence.

**Review of `5dc5b0c` · 19 December 2026**

**Guarded layout recovery reduced raw full-text character error rate (CER)
from 23.16% to 20.31%** on 71 previously scored test sides. The existing
word divider for Bezae and BnF reduced the separate edition draft to **15.53%**.
Both readings have **14.05% Greek letter CER**.

For a better draft today, preserve the raw reading and offer word division
for those two manuscripts. For better letter recognition, first prevent LT
from reading blank areas and neighboring text. Then rebuild the training pairs.
The improved layouts recovered substantial text on seven training sides that
previously supplied no usable pairs.

[Implementation checklist](#next-implementation-cycle) · [Page-by-page counts and hashes](results/v4/full-page-review.tsv) · [Validation experiments](#validation-experiments) · [Verification](#verification-and-reproduction)

## What changed on the same pages

The [third](results/v3/guarded-layout-validation.json) and
[fourth](RESULTS.md#fourth-cycle--confidence-selected-guarded-ocr-candidates-2026-12-17)
cycles changed layout recovery and selection. They used the same three v2
recognizers trained on 600 lines each. I verified the saved readings against
the supplied text and ran the spacing rule chosen in the previous review.
Trinity retains its original spacing. No test threshold or model was refitted.

| Pages | Sides | Fixed boxes, full text | Guarded OCR, full text | Spacing draft, full text | Guarded OCR and draft, Greek letters |
| --- | ---: | ---: | ---: | ---: | ---: |
| Bezae test | 59 | 24.53% | 20.96% | 15.20% | 13.49% |
| BnF test | 6 | 19.03% | 19.03% | 14.11% | 11.47% |
| Trinity test | 6 | 18.57% | 17.81% | 17.81% | 18.00% |
| **[Test](results/v4/guarded-confidence-test.json)** | **71** | **23.16%** | **20.31%** | **15.53%** | **14.05%** |
| [Validation](results/v4/guarded-confidence-validation.json) | 70 | 24.24% | 19.60% | 14.74% | 13.18% |

- **Raw OCR.** Test errors fell from 18,891 to 16,565 over 81,560 full-text
  scalars. Of 71 sides, 29 improved, 40 tied and two regressed. The 90th
  percentile fell from 48.55% to 30.50%. The pooled validation targets of
  20% full text and 15% letters were met. The per-manuscript targets remain open.
- **Spacing.** The draft removed another 3,897 edits, leaving 12,668 / 81,560.
  It improved 64 sides, tied six and worsened Bezae 197r by six edits. The
  90th percentile fell to 25.16%. Every line retained its non-space characters,
  order and box. On Bezae and BnF, word-boundary precision rose from 77.03%
  to 94.82% and recall from 52.02% to 89.16%. This diagnostic covers 45,155
  gaps between correctly recognized consecutive Greek letters. It excludes
  misread letters, punctuation and line breaks.
- **Greek letters.** CER fell from 17.66% to 14.05% (11,875 → 9,447 edits
  over 67,256 letters). Deletions fell from 7,648 to 4,016, while substitutions
  rose from 3,289 to 3,912 and insertions from 938 to 1,519. The 30 sides with
  matching row counts still account for 3,222 errors. Check the extent and
  content of each row as well as the count.
- **Source mismatch.** [Bezae 299r](images/bezae/299r.jpg) has Latin body
  text. Its Greek reference repeats all 924 normalized letters from
  [298v](images/bezae/298v.jpg). The table retains 299r and its 837 raw edits.
  Omitting it only as a sensitivity check gives 19.55% raw, 14.72% draft and
  13.21% letters. [197r](images/bezae/197r.jpg) has genuine Greek alongside
  Latin. A rule that drops all rectos would lose valid text.

## Prior implementation checklist

**Success criterion.** Keep the existing goal of ≤15% raw full text and ≤10%
Greek letters **per manuscript on new leaves**. On the current validation set
Bezae alone needs 4,588 fewer full-text edits and 2,490 fewer letter edits to
reach those rates. Report draft CER separately. The raw benchmark uses
layout and reading decisions made independently of the matching passage,
folio ID and expected row count.

### 1. Make the measured workflow reproducible in LT

- [x] Version the v2 packages and the two training-only spacing models with
      checksums and their fitting recipes. The descriptors in [models/](models/)
      still identify v1. The evaluated v2 files are under the Git-ignored
      `work/plan-review-5082532/`. Keep v1 available for rollback.
- [x] Bring [CLI candidate selection](../../src/LeviathanText.Cli/Program.cs)
      into the project OCR path. [LayoutService](../../src/LeviathanText.Application/LayoutService.cs)
      shares the geometric guards. The subsequent confidence comparison runs
      in segment OCR. Preserve BnF's column route. Test a fresh project against
      the CLI for the same chosen regions, line order, crops and readings.
- [x] Offer `image edition-draft --local-word-division` as an opt-in project
      draft for Bezae and BnF. Keep Trinity unchanged. Verify source hashes,
      row IDs, non-space equality and reversible edits. Reproduce the 70-side
      validation totals of 15,325 raw and 11,519 draft edits over 78,171 scalars.

### 2. Prevent false rows and recover missing ones

- [x] Keep the original layout as a candidate when a grid or contrast fallback
      becomes the primary. On 197r the fallback expanded 19 boxes to 34 for
      11 Greek rows, yielding 185 insertions among 186 letter edits. On 297v
      the grid expanded 34 boxes to 36 for 33 rows. The confidence comparison
      kept both replacements. Full-text edits rose 173 → 229 and 217 → 242.
      Use these as regression checks after freezing rules on other leaves.
- [ ] Mark target blocks, baselines, line ends and reading order on training and
      validation scans. The sustained-ink part is done: `foreground-row-guard-v1`
      requires sustained foreground ink before paper-grid extension, preserves
      isolated titles and short final lines, and skips low-paper frames
      ([BodyProfilePaperGrid.cs](../../src/LeviathanText.Layout/BodyProfilePaperGrid.cs),
      [ForegroundRowSupport.cs](../../src/LeviathanText.Layout/ForegroundRowSupport.cs)).
      Trinity f027v improved 356→171 full-text and 215→134 letter edits
      (520 letters, 27→8 boxes); BnF 7v 40→27 full-text and 27→19 letter
      edits (50 letters, 10→5 boxes); controls 96v and 196v unchanged
      ([RESULTS.md](RESULTS.md#fifth-cycle--reproducible-guarded-project-workflow-foreground-guard-and-versioned-models-2026-12-19)).
      The manual target-block/baseline/reading-order marks themselves are
      human annotation and remain open (22 Dec 2026 re-verified: still open in
      [RESULTS.md](RESULTS.md), Layout tests 175 passed, 14 skipped).
      Reject bleed-through, borders and parallel writing. Preserve ambiguous
      regions for review.
- [x] Test local repairs on Bezae 476v (26 boxes for 33 rows) and 56v. Compare
      baseline rectification on Trinity f027r and additional sloping development
      leaves. Test stain correction on 16v and 36v with matched clean controls.
      Count lost, split, fused, duplicate, clipped and out-of-scope rows as well
      as CER. Require no newly lost verified text and no manuscript regression.

### 3. Use the transcriptions to improve recognition

- [x] Preserve the source files. Record the 298v/299r conflict with canvas IDs
      and source offsets in a versioned exception list. Keep 299r out of positive
      Greek pairs until verified. Review restorations, `OM`, unmatched braces
      and long lines. Keep diplomatic scores and visible training labels distinct.
- [x] Recompute the **354 training sides** with the chosen geometry and a
      recognizer that has not seen the target leaf, including via transfer.
      Realign within each column. Start with the eight sides that previously
      yielded zero pairs. The v6 rebuild produced 11,304 pairs and recovered
      pairs on all eight previously empty sides.
- [x] Test ink-valley cuts on the 99 tall fused-crop candidates with CTC
      against both known rows. Show originals, alternative cuts and neighboring
      rows in contact sheets; keep proposals separate from approved training pairs.
- [ ] Human-review the fused-cut proposals and export approved image/text
      pairs for local adaptation. Proposals alone are not approval. The
      [offline approval/export workflow](scripts/FUSED_CUT_REVIEW.md) is ready;
      its verified bundle has 99 proposals and zero approvals.
- [x] Build a separate source-bound confidence-and-gap review queue with a
      seeded random control, disjoint physical-leaf arms, equal active-time
      budgets, an offline scan reviewer and validated correction receipts.
      See [the review workflow](scripts/REVIEW_QUEUE.md).
- [ ] Run the human equal-time comparison. Track reviewer-verified character
      edits per minute and missed rows recovered; independently audit correction
      accuracy before calling those edits errors fixed. Keep the blinded
      training-pair accuracy audit independent of this intervention queue.
- [ ] Refresh the [review samples](results/v2/alignment-review-summary.json).
      Blind reviewers to OCR, acceptance and cost. Inspect 100 accepted and
      100 rejected cases per manuscript, plus ambiguous matches. Require at
      least 98/100 correct accepted pairs per manuscript and report recovered
      rows, pages without pairs and coverage of damaged text. Use actual padded
      tensor widths for CTC capacity. Verify selected IDs, order, image, geometry,
      preprocessing and tensor hashes at both fit and evaluation. The
      [new blinded package](scripts/BLINDED_PAIR_REVIEW.md) is prepared, not
      human-reviewed: 565 main pairs and three supplemental ambiguity cases.
      Trinity has only 65 eligible located rejected pairs, a 35-case shortfall;
      do not duplicate cases or count unlocated rows as inspected pairs.
- [ ] Compare the old and rebuilt pairs at the same 600-line, three-epoch
      budget. Hold validation crops fixed and sample across damage levels. Try
      2,000 Bezae lines and all verified pairs per manuscript. Compare BnF base
      and Bezae initialization. Change one variable at a time. Stop after three
      validation checks without improvement, cap at 12 epochs and repeat
      finalists with three seeds. Compare continuous-letter targets plus a
      spacing draft and train-only trigram decoding separately. Select on
      whole-page validation, including every failed or unaligned page.
      All-pair status, 22 Dec 2026: the interrupted Dec 19 runs were
      completed at 3 epochs, seed 20261217, fixed validation crops. Rebuilt
      beats old on Trinity (344 vs 364 / 9,772) and BnF base (278 vs 302 /
      3,915). The three-seed repeat (seeds 20261217–19) confirms the
      rebuilt-all pool on whole-page validation: pooled Trinity 1,831 /
      37,116 = 4.93% full text, BnF 2,897 / 18,819 = 15.40%, Bezae
      21,107 / 178,578 = 11.82%. Bezae old-pairs all (7,676 lines, seed
      20261217) tied rebuilt on crops (466 vs 465 / 6,574 letters) but
      lost whole-page validation decisively (8,198 vs 7,027 / 59,526
      full text), so rebuilt pairs are the preferred training pool.
      Frozen v2/v3 remain selected until fresh-leaf (§4) confirmation:
      no candidate has beaten them on independent leaves, so no new-leaf
      freeze is justified yet. See
      [RESULTS.md](RESULTS.md#eighth-cycle--all-pair-finalist-completion-for-trinity-and-bnf-2026-12-22).

### 4. Confirm on independent leaves

- [ ] Freeze packages, selection rules and draft settings. Compare against
      guarded v4 and stock with identical inputs. Use the 71 reused sides for
      regression only. On new physical leaves report raw and draft counts, row
      coverage, wins/ties/losses, median, p90, paired uncertainty and CPU time
      by manuscript. Score failures as empty and flag the run. Verify parser,
      cache, Layout, CLI and project tests and publish receipts in [RESULTS.md](RESULTS.md).
- [ ] Add difficult Trinity development and confirmation leaves. Validation
      was 5.42% letters and test was 18.00%. Two sides, f019r and f017v,
      account for 1,278 of 1,897 test letter errors. BnF and Trinity each have
      three test leaves. Evaluate an unseen manuscript before claiming a general gain.

## Implementation status — 19 December 2026

The first four checklist items are implemented and verified locally on CPU.
The v2 descriptors and receipts remain under [models/v2/](models/v2/) while v1
stays in place for rollback; [models/versions.json](models/versions.json) binds
the packages and the two training-only spacing models by SHA-256. Refitting
with [scripts/fit_spacing_model.py](scripts/fit_spacing_model.py) reproduced
both spacing files byte-for-byte from training-leaf rows only.

The shared guarded OCR workflow now lives in
[GuardedPageOcr](../../src/LeviathanText.Application/GuardedPageOcr.cs) and is
available to project recognition through `recognize surface`/`recognize project
--guarded-layout-recovery` while multi-region column layouts, manual layouts
and surfaces with existing edits preserve their geometry. The fresh-project
CLI test compares chosen regions, order and readings against direct CLI OCR.
The original layout is retained as a confidence candidate whenever a grid or
contrast fallback becomes the primary.

A source-bound `foreground-row-guard-v1` now rejects weak bleed-through runs
and tiny border rows on paper-supported frames and requires sustained
foreground ink before paper-grid extension; it preserves isolated titles and
skips low-paper frames. On the training diagnostics Trinity f027v improved
from 356 to **171** full-text edits and 215 to **134** letter edits over 520
letters (27 → 8 boxes), and BnF 7v from 40 to **27** full-text edits and 27 to
**19** letter edits over 50 letters (10 → 5 boxes). Controls 96v and 196v are
unchanged. On the 70 validation sides the new workflow moved from v4's
15,325 / 8,500 edits to **15,319** full-text (19.60%) and **8,497** Greek
letters (13.18%) with no page regression, and the opt-in local draft reached
**11,513 / 78,171 = 14.73%** full text with non-space equality and reversible
offsets verified. On the 71 reused test regression sides the frozen workflow
reached **16,103 / 81,560 = 19.74%** full text and **9,109 / 67,256 = 13.54%**
Greek letters (draft **12,201 / 81,560 = 14.96%**), improving 6 full-text and
3 letter sides over v4 with no test-side regression vs v4 (297v remains the one
regression versus raw fixed layouts). Full evidence, hashes and remaining open items are in
[RESULTS.md](RESULTS.md#fifth-cycle--reproducible-guarded-project-workflow-foreground-guard-and-versioned-models-2026-12-19)
and [results/v5/](results/v5/).

The follow-up cycle added source-supported `gap-repair` and `sloped-body`
candidates to the guarded workflow (repair gain threshold 4%, minimum row-gap
ratio 1.75) and fixed the 298v/299r conflict in
[sources/transcription-exceptions-v1.json](sources/transcription-exceptions-v1.json)
with a generated [editorial audit](results/v6/editorial-review.json). Local
repairs improved Bezae 476v (486→**439** full / 366→**325** letters, 26→33
rows), Bezae 56v (437→**404** / 294→**266**, 29→33 rows), Trinity f027r
(431→**268** / 351→**213**, 25→27 rows), f002r and f025r; matched row
alignment on all five has zero lost, fused/split, merged, duplicate, clipped
or out-of-scope rows. Stain-preview correction still improved 36v but hurt
16v and matched clean controls, so it remains experimental. Final validation
v8 reached **15,239 / 78,171 = 19.49%** full text, **8,428 / 64,473 = 13.07%**
letters and **11,425 = 14.62%** with the spacing draft, improving 2 sides and
regressing none versus v5; the reused test sides reached **15,442 / 81,560 =
18.93%** full text, **8,505 / 67,256 = 12.65%** letters and **11,493 = 14.09%**
with the draft (3 better, 67 tied, 1 worse versus v5).

The rebuilt 354 training-side run (`guarded-v8-training-transfer`, using
cross-witness BnF→Bezae and Bezae→BnF transfer plus stock on Trinity so the
target leaf is never seen) yielded **11,304** source/tensor-verified candidate
training pairs versus
10,010 previously; all eight old zero-pair pages now yield pairs, 299r is
explicitly excluded, and all tensor hashes/geometry/order match. The first
600-line, three-epoch comparison improved Bezae only slightly (793 vs 810
validation letter edits) while BnF base/transfer and Trinity were worse, so
the frozen v2 packages remain in use. The 2,000-line Bezae rebuilt comparison
was also worse (590 vs 567 validation letter edits), so checks stopped. An
experimental whole-page check of the Bezae 600-line rebuild lowered validation
CER to **20.99%** full / **13.36%** letters on 58 sides, and reached **19.37%**
full / **11.97%** letters on the 59 reused test sides (v2 20.27%/12.78%).
A three-seed repeat (seeds 20261217–19) showed line-validation letters were
pooled worse (12.328% vs 11.879%), while whole-page Bezae improved in all three
seeds: validation **21.458%** full / **13.662%** letters and reused test
**19.614%** full / **11.970%** letters. The seed-20261217 checkpoint is
versioned as experimental `models/v3/bezae-adapted/` (descriptor/receipt
checksums in `models/versions.json`); with unchanged v2 BnF/Trinity, combined
full-page v3 candidate results are **18.287% / 11.885%** raw/letters validation
and **18.248% / 12.023%** test (draft 13.500%/13.541%). It remains opt-in
pending fresh-leaf confirmation. A review of 99 tall fused training crops produced
198 ink-valley cut alternatives and contact sheets; cut proposals improved
97/99 candidates and remain review evidence pending human approval, not
auto-added. A seed-20261217 continuous-letter target model recovered most
spacing loss only after the local draft and remained worse than visible-target
v3 (combined validation draft 10,751 vs 10,553; test 11,183 vs 11,044), so
visible-target v3 stays selected. Train-only character trigram rescoring at
weight 0.10 improved greedy letters 793→771 edits and full text 1,552→1,486 on
250 fixed validation lines, and whole-page Bezae v3 crops improved validation
full text **20.71%** / letters **13.33%** and reused test **19.13%** / **11.85%**.
It is a separate diagnostic and is not yet applied to the default CLI output.
Remaining open items are manual target-block/reading-order marks and ambiguity
review, approval/export of fused-cut proposals, all-pair/all-witness finalist
checks, human blinded pair audit, and new-leaf/unseen-witness confirmation.
Evidence and hashes are under
[results/v6/](results/v6/) and
[RESULTS.md](RESULTS.md#sixth-cycle--local-repairs-source-exceptions-rebuilt-pairs-and-leave-target-leaf-checks-2026-12-19).

### Review-workflow follow-up — 20 December 2026

The source-bound confidence-and-gap intervention queue is ready for human use.
The opt-in confidence export was rerun on all **354 training sides** with the
same leave-target-leaf recognizers: all **12,028** ordered readings and boxes
match the saved run exactly. The queue adds **166 interior-gap proposals** and
uses disjoint physical-leaf arms with 600 active seconds each. Confidence is
known on 11,939 lines; missing confidence is explicit, never fabricated as zero.
See [the summary](results/v7/review-queue-summary.json),
[source verification](results/v7/confidence-export-verification.json) and
[review instructions](scripts/REVIEW_QUEUE.md). No human throughput or new
CER gain is claimed; the human comparison and independent accuracy audit
remain unchecked. Evidence is in the
[seventh-cycle report](RESULTS.md#seventh-cycle--source-bound-human-review-workflows-2026-12-20).

Two separate human-review workflows are also prepared and source-verified:
the blinded pair audit has **568 cases**, including 100 accepted pairs per
manuscript, and the fused-cut reviewer has **99 proposals / 198 tested cuts**.
The audit's Trinity rejected sample is short by 35 eligible cases. Share only
`work/blinded-review-v7-ready/reviewer/` with blinded reviewers; its private key
must remain separate. For fused crops use
`work/review-v7/fused-cuts-ready/review.html`; only an explicit human receipt
can export approved pairs into a new, separate pool. Neither prepared bundle
establishes accuracy or authorizes training. No source images, transcriptions,
frozen recognizers or existing training datasets were changed.

## Validation experiments

I reproduced all 2,395 original validation line readings from their selected
boxes and slopes with the Release recognizer. Each trial kept ineligible sides
unchanged. Scores below include all 70 sides. None of these trials ran on test.

| Change to recognition input | Sides tried | Full text | Letters | Better / tied / worse full text |
| --- | ---: | ---: | ---: | ---: |
| Guarded v4 control | 70 | 19.60% | 13.18% | — |
| Feed the layout contrast preview to OCR | 69 | 24.10% | 18.08% | 3 / 1 / 66 |
| Apply the proposed slope on primary grids | 10 | 19.59% | 13.20% | 4 / 63 / 3 |
| Extend each horizontal end by 24 pixels | 67 | 19.54% | 13.06% | 41 / 4 / 25 |
| Choose wider lines by confidence and length | 67 | 19.46% | 12.96% | 35 / 10 / 25 |

**Keep all four changes experimental.** Contrast helped stained 36v but hurt
16v. The wider-line rule saved 142 letter edits and still hurt 25 pages on
full text. It required higher mean confidence, no letter loss by count and
growth capped at 10% rounded up. Try confidence ranking for review instead.
The lowest-confidence fifth of lines containing Greek letters (476 of 2,376)
contained 2,205 of 4,909 substitutions and insertions. Review blank
outputs and large gaps separately because missing letters can lack an OCR row.

### Training-page controls

Of eight training sides with no [v2 accepted pairs](results/v2/alignment-dataset-summary.json),
the four Bezae sides (102v, 104v, 160v, 162v) improved from 93.21% to 27.53%
letters pooled and the [three BnF sides](results/v3/guarded-layout-bnf-diagnostics.json)
from 66.15% to 27.14%. Trinity f027v worsened from 34.81% to 41.35%.
The old count of 575 Bezae two-row crops needs to be recomputed on new boxes.

| Training side | Guarded boxes / visible rows | Automatic letter CER | Hand-marked bands | Bands with slope correction |
| --- | ---: | ---: | ---: | ---: |
| [Trinity f027v](images/trinity_o424/f027v.jpg) | 27 / 9 | 215 / 520 = 41.35% | 30 / 520 = 5.77% | 29 / 520 = 5.58% |
| [BnF 7v](images/bnf_grec17/7v.jpg) | 10 / 4 | 27 / 50 = 54.00% | 4 / 50 = 8.00% | 3 / 50 = 6.00% |

On f027v the first box spans two rows and the detector continues deep into
blank parchment. On 7v reverse-side text shows through around three lines and
a short title. Correcting the bands produced most of the gain on both scans.
These are hand-assisted diagnostics outside the automatic results.

## Verification and reproduction

<details>
<summary>Scoring, implementation details and local evidence for this review</summary>

- [x] Verify the page IDs, image, OCR, weights, receipt and reference hashes for
      all 141 validation and test sides. Use the original physical-leaf split.
      No pages failed. The CLI hash begins `9c1e58d8b113`, the corrected
      references `0063e60d27bd`. All 11 Python tests passed.
- [x] Compare the fixed, guarded and draft readings with LT's
      [default full-text comparison](../../src/LeviathanText.Evaluation/TextComparison.cs)
      and [Python scorer](scripts/score.py). Sum page edits over reference scalars,
      preserving punctuation, marks, spaces and line feeds after NFC, full case
      folding and NFC. Report Greek base letters separately. The independent
      [C++ scorer](scripts/independent_distance.cpp) matched all 1,186 distances
      across the 423 readings, 146 crop alternatives and 24 training controls.
- [x] Resample paired leaves within each manuscript 10,000 times, seed 20261219.
      On 63 test leaves the raw improvement was 2.85 percentage points (95%
      interval 1.76–4.12), followed by 4.78 points for spacing (4.49–5.05).
      Use nearest rank for p90. These intervals describe the reused sample.
- [x] Check the [v4 selection rule](../../src/LeviathanText.Cli/Program.cs#L2375).
      Bezae and Trinity used `image ocr --mode segment --guarded-layout-recovery`.
      BnF used project columns with normalized layout contrast. Segment OCR
      skips alternatives for a restricted primary block or mean confidence
      ≥0.95. A challenger must beat the current winner by more than 7% of the
      primary confidence sum. “Primary” can already be a replacement. The
      primary grid currently passes no slope correction to the recognizer.
      The contrast grid does. The validation trial above tested that difference.
- [x] Reuse the training-only spacing files with SHA-256 prefixes `3908d29a5917`
      and `7fc7d7e2e747`, adding at probability ≥0.70 and removing at ≤0.15.
      No text lookup or matching transcription entered inference. The
      [review table](results/v4/full-page-review.tsv) stores the original and
      resulting file hashes. Trinity uses the same raw file for both.

Local evidence lives under `work/plan-review-5dc5b0c/` in this checkout.
The folder contains the score audit, drafts, candidate predictions, hand-marked
PAGE files and slope manifests. The prior local folders contain the frozen
weights, spacing models and v4 receipts. These files are ignored by Git. With
them present, recheck from `data/training.data` using the original Release build.

```sh
r=work/plan-review-5dc5b0c
python3 -B "$r/audit.py"
python3 -B "$r/verify.py"
python3 -B "$r/report.py"
python3 -B "$r/diagnose.py"
python3 -B "$r/ledger.py"
```

The other local checks are `probe.py`, `probe-report.py`, `line_review.py`,
`training_checks.py` and `manual.py`. The review changed no supplied text,
images, packages, training scripts or LT program code.

</details>

</details>

## Second review and implementation archive

<details>
<summary>Fixed-layout baseline and subsequent layout work on 17 December 2026</summary>

The following scores and conclusions record the earlier stages. The current
review above supersedes the previous priorities.

**Second review · 17 December 2026 · `5082532`**

**Recover missing lines before expanding training.** On the same 71 test sides,
the new models reduced full-text character error rate (CER) from **24.37% to
23.16%**. Greek letter CER was **17.66% on whole pages** and **8.89% on
accepted crops**. LT loses text where rows run together and sometimes reads a
neighboring column. One supplied Greek reference is paired with a Latin page.

[Next implementation cycle](#next-implementation-cycle) · [Validation trials](#validation-trials) · [Reproduction notes](#reproduction-notes) · [First review](#first-review-archive)

## What changed on complete pages

The [second cycle](RESULTS.md#second-cycle--corrected-references-monotone-alignment-and-cache-binding-2026-12-17)
restored 22 Bezae rows, added full-text scoring and replaced positional matching
with monotone alignment. Its [saved page scores](results/v2/scores-adapted-isolated-all.json)
rescore **v1 weights** against the corrected references. For this review I exported
the frozen **v2 weights** separately and reran LT on all 70 validation and 71 test
sides. The images, ordered line boxes and references were identical between runs.

| Fixed layouts | Sides | Full text v1 → v2 | v2 edits / scalars | Greek letters v1 → v2 | v2 edits / letters |
| --- | ---: | ---: | ---: | ---: | ---: |
| Bezae test | 59 | 25.78% → 24.53% | 15,302 / 62,386 | 18.52% → 17.99% | 9,298 / 51,674 |
| BnF test | 6 | 20.82% → 19.03% | 1,195 / 6,279 | 12.32% → 11.47% | 578 / 5,041 |
| Trinity test | 6 | 19.25% → 18.57% | 2,394 / 12,895 | 19.65% → 18.96% | 1,999 / 10,541 |
| **Test** | **71** | **24.37% → 23.16%** | **18,891 / 81,560** | **18.23% → 17.66%** | **11,875 / 67,256** |
| Validation | 70 | 25.54% → 24.24% | 18,947 / 78,171 | 19.47% → 18.70% | 12,054 / 64,473 |

Full-text CER improved on 62 test sides and worsened on nine. The median fell
from 20.28% to 19.12%, but the 90th percentile rose from **47.67% to 48.55%**.
The pooled reduction was 1.20 percentage points (paired leaf bootstrap 95%
interval 0.93–1.50). This measures a known manuscript with its own package on
saved layouts. The 71 previously scored sides are a regression set. BnF and
Trinity each contribute just three test leaves.

### What the crop scores miss

- **Coverage.** On identical crops the old and new models made 5,669 and 5,145
  errors respectively over 57,847 Greek letters (9.80% → 8.89%). These crops
  cover 70 of 71 sides and 2,089 of 2,419 rows. Of the other 330 rows, the
  aligner assigned **214 rows to 107 fused crops**, matched 50 rows to two
  boxes each, skipped 30 and rejected 36 one-to-one matches. Verify these
  proposed matches against the scans.
- **Concentrated errors.** The unpaired rows contain 14% of test letters but
  6,077 of 10,937 deletions and substitutions (56%) in LT's whole-page letter
  alignment. The same pattern holds on validation (5,815 of 11,228). The 938
  test insertions have no reference position. Selection favors legible crops.
  The count alone cannot distinguish faulty geometry from damage, bad
  references or recognition errors.
- **Incorrect pairing.** [Bezae 298v](images/bezae/298v.jpg) shows Greek.
  [299r](images/bezae/299r.jpg) shows the corresponding Latin body text. Their
  [source entries](Bezae_VMR-published_MAJ_spaced_TS-format.txt#L10543) have
  identical sequences of 924 Greek letters across 33 rows. This is the only such
  duplicate among 495 sides. LT found 33 boxes on 299r, accepted zero pairs and
  incurred 837 full-text edits. Keep it in the fixed table. As a sensitivity
  check only, setting it aside gives **23.67% → 22.45%** full text and
  **17.47% → 16.87%** letters on the same remaining 70 test sides.
- **Word boundaries.** In v2, 6,716 of 18,891 test full-text edits involve an
  ordinary space. On 505 accepted lines, removing spaces alone makes the folded
  reading exact. Space errors also occur in missing lines. These counts overlap.

## Validation trials

These comparisons use all 70 validation sides with the same v2 models. The
recovery rule came from the [first review](#what-changed-with-the-layout-alone).
It used LT's paper-supported grid on 15 sides and contrast recovery on four.
The optional edition draft changes spaces only. The test scores above use
the original layouts and raw OCR.

| Validation output | Full-text edits / 78,171 | Full-text CER | Letter CER | Better / tied / worse vs raw v2¹ |
| --- | ---: | ---: | ---: | ---: |
| Raw v2 on saved boxes | 18,947 | 24.24% | 18.70% | — |
| Raw v2 with layout recovery | 17,003 | 21.75% | 15.73% | 18 / 51 / 1 |
| Guarded recovery from JPEGs, third cycle ([evidence](results/v3/guarded-layout-validation.json)) | 16,678 | 21.34% | 15.24% | 18 / 52 / 0 |
| Guarded candidates selected by raw-model confidence, fourth cycle ([evidence](results/v4/guarded-confidence-validation.json)) | 15,325 | **19.60%** | **13.18%** | 33 / 37 / 0 |
| Spacing draft on saved boxes, all manuscripts | 15,497 | 19.82% | 18.70% | 61 / 1 / 8 |
| Spacing draft on saved boxes, Bezae and BnF only | 15,429 | 19.74% | 18.70% | 61 / 7 / 2 |
| Recovery plus Bezae and BnF spacing draft | 13,388 | **17.13%** | 15.73% | 63 / 6 / 1 |

¹ Full-text comparisons against the first row. The last two rows are exploratory
choices made after inspecting validation. Both include all six Trinity sides
with raw spacing. **17.13% is a draft score on validation.**

**Layout.** Ten sides with at least five fewer boxes than reference rows
accounted for 4,305 of 12,054 validation letter errors. Across all 70 sides,
the earlier replay cut deletions from 8,331 to 5,201, but insertions rose from
826 to 1,070. On Bezae 196v it included parallel Latin and raised letter edits
from 306 to 360. Restricting the same grid by hand to Greek gave 32 edits over
276 letters. Contrast returned 33 rows on the two-row fragment 96v yet improved
full text by one edit. A better CER can still admit the wrong writing.

**Guarded recovery, third cycle.** Rerunning the frozen v2 packages from JPEGs
with no saved boxes uses the shared source-bound choice and logs every decision.
On 70 validation sides, 15 used paper-grid recovery (including 196v restricted
to its first paired block), 3 used contrast fallback, and 46 kept the original
layout (96v was rejected for low paper support); BnF's 6 sides kept projection
columns. Full-text edits fell 18,947→16,678 and letter edits 12,054→9,826;
18 sides improved, 52 tied and none worsened on either profile, with no
manuscript regression. Median/p90 full text fell 21.89/47.46→20.72/32.92 and
letters 13.41/42.31→13.12/25.52. On 196v the 33 Greek-region rows reduced
letter edits 306→39 over 276 letters. On training diagnostics, BnF 3v/4r/22v
split 1→2 regions and fell from 69.53→29.53%, 70.42→28.03% and 67.09→40.90%
full-text CER ([details](results/v3/guarded-layout-bnf-diagnostics.json)).

**Guarded candidates by raw-model confidence, fourth cycle.** The guarded
segment CLI now builds the guarded primary, paper-supported contrast and
contrast-preview grid candidates from the JPEG, runs the frozen recognizer on
each, and logs a deterministic `recoverySelection` receipt. It skips alternates
when the primary uses a restricted parallel block or has mean raw grapheme
confidence ≥0.95, and otherwise requires a ≥7% gain in summed raw confidence.
On the 70 validation sides this chose 41 primary, 20 contrast and 3 contrast-grid
candidates, plus 6 BnF projection-column pages. Full-text edits fell
16,678→15,325 (**19.60%**) and letter edits 9,826→8,500 (**13.18%**) versus the
previous guarded run; 22 sides improved and none worsened on full text, 23
improved and none worsened on letters (33/37/0 and 34/36/0 versus raw v2).
Median/p90 fell to 18.23/32.20% full text and 10.84/25.28% letters. Bezae 16v
letters went 507→393 over 36 rows, 36v 678→580 over 34 rows, 175v 197→107 and
194v 176→112; 196v kept its Greek primary block (39/276 letters) and 96v kept
its original boxes. The recipe was frozen and run once on all 71 test sides:
full text 23.16→**20.31%**, letters 17.66→**14.05%** (29 better, 40 tied, 2 worse
against raw fixed layouts; 197r and 297v regressed and are recorded, not tuned).
See [validation evidence](results/v4/guarded-confidence-validation.json) and
[test evidence](results/v4/guarded-confidence-test.json).

**Spacing.** I fitted a separate local word-boundary model per manuscript from
its training text alone. LT's `image edition-draft --local-word-division`
reduced full-text CER from 28.77% to 23.39% on Bezae and 17.63% to 12.61% on
BnF. Trinity worsened from 5.76% to 6.31% on six of six sides. Every draft
retained the source hash, row order, boxes and all non-space characters.

**Manual checks.** With the same weights and hand-marked geometry, letter CER
fell from 67.65% to 15.76% on BnF 4r and 47.00% to 5.24% on Trinity f027r
(both training sides). On stained Bezae 36v, even 33 reviewed bands left
53.76% errors, down from 96.87%. That page needs a separate image-quality
experiment. These controls are excluded from every automatic score.

### Implementation record from the third and fourth cycles

- [x] **Bezae first.** It accounts for 10,944 of 12,054 validation letter edits.
      In [body recovery](../../src/LeviathanText.Layout/BodyProfileLineRecovery.cs),
      propose local replacements for large gaps and fused bands. Require repeated
      ink on the same sheet and preserve reliable neighboring rows. Detect parallel
      writing before extending boxes. Test 16v, 36v and 95v for recovery, 96v for
      facing-page bleed and 196v for script separation. Log ambiguous cases for review.
      The paper grid now counts parallel ink columns, restricts four-column paired
      writing to the first block, and abstains on two or three separated columns;
      logs include `supported-paper-grid-primary-block` and rejection reasons.
      With v2 weights: 16v contrast 970→673 full / 788→507 letters; 36v 1,118→849 /
      928→678; 95v grid 559→236 / 426→118; 196v Greek-region grid 357→69 / 306→39
      over 276 letters (33 rows, x 316–874); 96v kept original 10 boxes. 476v
      (26 boxes) and 175v (29 boxes) still miss rows and 36v remains high-error.
- [x] **BnF.** In [projection layout](../../src/LeviathanText.Layout/ProjectionProfileLayout.cs),
      confirm gutters across several horizontal strips and read each column in
      order. Retry 3v, 4r and 22v, which still collapse to one region. Preserve
      short single-column 7v. The image-only probe produced 21 rows there versus
      10 with supplied column mode and four in the source. Both need work.
      Five horizontal strips now confirm a gutter with sustained ink on both sides;
      an agreeing legacy center is retained for continuity. Training diagnostics:
      3v 1→2 regions / 29→58 rows / full 69.53→29.53% / letters 68.03→23.80%; 4r
      28→57 / 70.42→28.03% / 67.65→22.87%; 22v 32→59 / 67.09→40.90% / 63.00→34.17%.
      7v remains one region with 10 rows (matching assisted mode; source 4 rows
      still need a bleed-through line cleanup). Validation BnF is unchanged.
- [x] Share the guarded choice between the CLI and [LayoutService](../../src/LeviathanText.Application/LayoutService.cs).
      Rerun from JPEGs with no saved boxes, folio rules, expected counts or
      passage text. Compare stock and v2 on both layouts. Keep the original
      layout on uncertainty and log each choice. Reject lost or duplicated text.
      [GuardedLayoutChoice](../../src/LeviathanText.Layout/GuardedLayoutChoice.cs)
      is shared by project layout detection, segment OCR and the recovery CLI;
      `run_ocr.py --guarded-layout-recovery` records the choice per page. The
      source-paper guard rejects contrast amplification on mostly dark frames
      (96v lit fraction 0.216 < 0.35) and keeps original geometry on uncertainty.
      The full JPEG rerun comparison and hashes are in
      [results/v3](results/v3/guarded-layout-validation.json).
- [x] Compare source-guarded primary, contrast and contrast-preview-grid
      candidates with the frozen recognizer and log selection by summed raw
      grapheme confidence; ignore narrow marginal fragments when detecting
      parallel writing (16v false positive), skip alternates on a restricted
      parallel block or mean confidence ≥0.95, and require a ≥7% confidence gain.
      Validation: 70 sides, 19.60% full text / 13.18% letters, 22/48/0 and
      23/47/0 better/tied/worse versus the previous guarded run; **172 Layout
      and 816 CLI tests** cover the new guards. See
      [results/v4](results/v4/guarded-confidence-validation.json).
- [x] Freeze the confidence-selection recipe and run the 71 test sides once
      without using their labels for choices: 20.31% full text / 14.05% letters
      versus 23.16%/17.66% raw v2 fixed layouts, 29/40/2 better/tied/worse.
      Keep the two regressions (Bezae 197r, 297v) in the report.

</details>

## Reproduction notes

<details>
<summary>Verified work, limits of the evidence and local reruns</summary>

- [x] Verify 495 image hashes, source hashes, all 16,837 parsed rows and source
      offsets. All 11 Python tests passed. Keep both sides and all crops of a
      leaf together by leaf number modulo 20 (0–13 train, 14–16 validation,
      17–19 test). There are 354 training, 70 validation and 71 test sides.
- [x] Match the frozen epoch-three checkpoint hashes to the [Bezae](results/v2/adaptation-v2-bezae-600.json),
      [BnF transfer](results/v2/adaptation-v2-bnf-transfer-600.json) and
      [Trinity](results/v2/adaptation-v2-trinity_o424-600.json) results. All used
      600 training lines. Validation letter CER was 12.32% for Bezae, 4.42%
      for Trinity and 8.40% for BnF transfer versus [10.91% from base](results/v2/adaptation-v2-bnf-base-600.json).
      The sampled validation labels changed between versions. Use the identical
      v2 test pairs and complete pages for comparisons across versions.
- [x] Use isolated ONNX exports with distinct IDs. Verify image, package and
      receipt hashes, unlabelled PAGE input and box order. All 2,089 accepted
      v2 test readings matched PyTorch exactly. The original BnF layouts used
      supplied column mode. Image-only boxes matched on 43 of 44 sides, including
      all validation and test sides. Only training side 7v differed.
- [x] Compare [LT](../../src/LeviathanText.Evaluation/TextComparison.cs) with
      [Python](scripts/score.py) on 312 page readings and 89 drafts. Sum page
      distances and divide by total reference scalars. Join raw rows with LF in
      reading order, including empty OCR rows. Full text uses NFC, full case fold,
      NFC and keeps all spacing, marks and editorial signs. The letters profile
      keeps Greek base letters and folds sigma variants. Use the nearest rank
      for p90. Resample paired physical leaves within manuscript 10,000 times
      with seed 20261217 for the pooled interval.
- [x] Recheck all 15,798 tensors and [14,130 accepted pairs](results/v2/alignment-dataset-summary.json).
      The old flag screen requires at least ten recognized Greek letters. **14,107
      qualify and 23 are shorter**. Zero qualifying lines triggered it. Of the
      [66 old flags](results/v2/old-flags-resolution.tsv), 61 now match the old
      neighboring text and five disappeared. A visual audit remains open.
      In the [second-cycle report](RESULTS.md), the column headed “Train ops”
      sums all splits. The [stock controls](results/v2/baseline-reproduction.json)
      give 69.10% test letters on earlier boxes and 70.03% full text on isolated boxes.

**Why some work remains open.** The BnF v1 teacher used to align Bezae inherited
the Bezae v1 checkpoint. This limits independence on fitting leaves. The 57
sampled reference skips have no box. [Alignment](scripts/prepare_dataset.py)
uses unpadded box dimensions while the [cropper](../../src/LeviathanText.Imaging/LineCropper.cs)
adds margins. The aligner overestimates frame capacity on every accepted
crop, though every accepted label fits. [Training](scripts/fine_tune.py)
and [evaluation](scripts/evaluate_adaptation.py) still default to v1 paths.
Pass `--dataset work/dataset-v2/dataset.json --tensors-dir work/tensors-v2`
and explicit run and output paths. [Export](scripts/export_models.py) writes to
the existing package by default. This review ran a copy under a separate root.

**Local evidence.** In this checkout, `work/plan-review-5082532/` is ignored
by Git. It contains `review.py`, `exports.txt`, `receipts.json`, `page-scores.json`,
`metrics.txt`, `pairs.txt`, `sources.txt`, `spacing.txt` and `compare.txt`.
The CLI hash begins `4b793306fd92`, the references `0063e60d27bd` and dataset
`eac8b299c3df`. ONNX hashes begin `d0ebc2e473e6`, `522e3da4c729` and
`d8d6c4c7b0ab` for Bezae, BnF and Trinity. The earlier review supplied the
saved validation geometry and manual controls.

The spacing probe fits L2-regularized logistic regression per witness to
word boundaries in cleaned training rows. It uses contexts of one to four Greek
letters on each side, paired contexts up to three letters per side and features
seen at least three times.
There is no passage lookup or lexicon. Add a space at probability ≥0.70 and
remove a single existing space at ≤0.15. `spacing.py` records the exact features.
Bezae and Trinity reached the 100-iteration cap. Treat this as a feasibility trial.

To recheck the saved outputs from this folder with the local artifacts present,
run the following commands. All inference was local. Original models, OCR,
source text, result files and program code are unchanged.

```sh
r=work/plan-review-5082532
python3 -B -m unittest discover -s scripts -p 'test_*.py'
dotnet build "$r/Audit.csproj" -c Release
python3 -B "$r/measure.py"
python3 -B "$r/pairs.py"
python3 -B "$r/sources.py"
python3 -B "$r/compare.py"
```

</details>

## First review archive

<details>
<summary>Evidence from 22ccfc6 before the parser and alignment changes</summary>

The observations below describe v1. The second review and active checklist
above supersede its assumptions about parsing, alignment and training.

## What the review established

- [x] Verify all 495 distinct JPEG hashes, the three transcription hashes, local
      package and receipt hashes, and all 1,485 outputs across the historical,
      isolated and adapted runs. Reproduce the saved page-level letter distances.
- [x] Compare the three text files line by line with [the parsed references](sources/transcriptions-summary.json).
      [The parser](scripts/transcriptions.py) starts at the first `Col` when present.
      It drops **22 rows before that header** on Bezae 161v–175v, 177v–182v and
      197r. These include 20 rows with Greek letters, one `[---]` and one `OM`.
      The split contains 16 affected training sides, two validation and four test.
      The other two witnesses agree with their source rows.
- [x] Rescore the unchanged OCR with those rows included in file order. This adds
      616 Greek letters and takes Bezae from 12,986 to 13,008 rows. The historical
      71-page result moves from 18.33% to **18.23% letters**, and from 24.45% to
      **24.37% full text**. This is a reference correction. The OCR has not changed.

### Baseline for the next comparison

Use the complete source rows for all new comparisons below. Trim each reference
line as in the original parser, omit blank separators and `Folio`/`Col` headers,
and join rows in column order with one line feed. Join every OCR row, including blanks.
Sum page edit distances and divide by the sum of normalized reference scalars.
**Full text** uses [LT's default](../../src/LeviathanText.Evaluation/TextComparison.cs)
NFC → Unicode 15 full case fold → NFC, retaining spaces, punctuation, marks,
editorial signs and line breaks. [Letters](scripts/score.py) keeps Greek base
letters only and folds sigma variants. It still counts Greek text inside brackets.

| Unchanged adapted OCR | Sides | Full-text edits / scalars | Greek letter edits / letters | Unequal row counts |
| --- | ---: | ---: | ---: | ---: |
| Bezae test | 59 | 16,084 / 62,386 = 25.78% | 9,570 / 51,674 = 18.52% | 31 |
| BnF test | 6 | 1,307 / 6,279 = 20.82% | 621 / 5,041 = 12.32% | 5 |
| Trinity test | 6 | 2,482 / 12,895 = 19.25% | 2,071 / 10,541 = 19.65% | 6 |
| **Test** | **71** | **19,873 / 81,560 = 24.37%** | **12,262 / 67,256 = 18.23%** | **42** |
| Validation | 70 | 19,962 / 78,171 = 25.54% | 12,551 / 64,473 = 19.47% | 51 |
| All splits, descriptive | 495 | 147,953 / 584,405 = 25.32% | 95,538 / 482,732 = 19.79% | 327 |

The runner used the transcription's column count to request two columns on 43
BnF sides. The boxes themselves were detected from the image. A fully automatic
benchmark still needs to determine the number of columns from the image as well.

**Where the errors are.** On the 71 test sides, LT's edit alignment counts
8,079 deletions, 3,411 substitutions and 772 insertions in the letters profile.
Seven sides with at least five fewer detected rows account for 3,055 edits,
about a quarter of the total. The 29 sides with matching counts still score
12.40% letters. Counts flag risk but cannot establish coverage. In the separate
full-text alignment, 6,172 edits delete a space. A missing line can also remove
all its spaces, so these tallies cannot be added together.

### What changed with the layout alone

The earlier workflow used full-width segmentation and a single-region BnF
control. The current workflow isolates the writing area on Bezae and Trinity
and uses contrast-normalized projection on BnF.

- [x] Run the same adapted packages on all 70 validation sides using the saved
      earlier boxes, then compare with the current boxes and local recovery options.
      Keep the current BnF output in single-column experiments. Score every page
      even when recovery declines to change it.

| Validation workflow, same 70 sides | Full text | Letters |
| --- | ---: | ---: |
| Stock NOMIKOS on earlier boxes | 74.71% | 70.72% |
| Stock NOMIKOS on current boxes | 71.27% | 66.72% |
| Adapted packages on earlier boxes | 34.06% | 28.31% |
| **Adapted packages on current boxes** | **25.54%** | **19.47%** |
| Adapted + paper-supported grid where available | 24.18% | 17.71% |
| Adapted + grid, then conditional contrast fallback | 23.49% | 16.92% |

The last two rows are **validation experiments only**. On the 64 Bezae and Trinity
sides, `image recover-sloped-body` alone found no replacement layouts. With
`--paper-supported-grid` it changed 15 Bezae sides, improving 14. A separate full-width
`layout detect --normalize-layout-contrast` pass helped Bezae overall but hurt
23 of 58 Bezae sides and four of six Trinity sides on full text.

The retrospective replay used the grid when available. Otherwise it used contrast
only when that added at least four rows and the current count was below 85% of
the contrast count. Of 70 sides, 17 improved, two worsened and 51 stayed unchanged.
Full-text edits fell by 1,602, but letter insertions grew from 632 to 863.

- [x] Inspect both regressions. Bezae 96v is a fragment with a sliver of the next
      page. Contrast found 33 rows against two source rows. On 196v, the grid
      recovered 33 rows but read parallel Latin alongside the Greek. Restricting
      those same rows by hand to the Greek area reduced letter edits from 297 to
      41 out of 276. Both cases require identifying which writing belongs in scope.
- [x] Mark line bands and slopes manually on three selected difficult images and
      rerun the unchanged CLI packages. These are diagnostic examples from training
      and validation. No manual geometry enters an automatic score.

| Side | Observed problem | Automatic → manual rows | Letter CER before → after |
| --- | --- | ---: | ---: |
| BnF 4r, train | Two columns merged across the gutter | 28 → 54 | 69.19% → 18.13% |
| Trinity f027r, train | Inclined lines fused or clipped | 22 → 27 | 46.53% → 6.18% |
| Bezae 36v, validation | Broad stains across the body text | 8 → 33 | 96.14% → 61.27% |

### What limits training

- [x] Reconstruct the seeded line selections and audit [the alignment logic](scripts/prepare_dataset.py).
      Equal counts force positional pairing and bypass the 0.88 rejection rule.
      A heading on BnF 8r shifts body labels. Trinity f010v shows a shift in the
      opposite direction. **66 of 1,798 fitted pairs** merit inspection, including
      60 paired by equal count. The local review list contains 13 Bezae, 25 BnF
      and 28 Trinity pairs. The screen used adapted readings of at least ten
      Greek letters, distance ≥0.50 to the assigned line and ≤0.20 to a line within
      two positions, divided by the longer length. The model has seen those crops,
      so use these flags for review only.
- [x] Check the [training receipts](models/) against the two dataset snapshots.
      All three selected models improved through the last allowed epoch. The pools
      below contain candidate pairs before quality review and capacity filtering.

| Witness | Fit / available train pairs | Validation letters CER, epochs 1 → 2 → 3 |
| --- | ---: | ---: |
| Bezae | 600 / 8,363 | 24.82% → 19.66% → 17.88% |
| BnF, initialized from Bezae | 600 / 1,506 | 15.50% → 13.46% → 11.23% |
| Trinity | 598 / 1,161 | 9.56% → 6.61% → 6.02% |

The epoch scores use sampled, aligned lines and cleaned labels. They exclude
missed rows. The original test-line run scored 2,290 pairs for 2,415 parsed
rows. Trinity scored 13.25% letters on accepted lines and 19.65% on complete
pages. The different denominators and alignments prevent attributing the
entire difference to layout.

## Review evidence

The original controls are [stock, earlier boxes](results/scores-stock-default-all.json),
[stock, current boxes](results/scores-stock-isolated.json) and
[adapted, current boxes](results/scores-adapted-isolated-all.json).
The historical BnF control used `--no-columns`. The segment default has since
changed, so recover the earlier boxes from saved output when reproducing that run.
The original command list also assumes a BnF transfer run already exists. For a
fresh run, fit and export Bezae first, read the BnF layouts with that package,
then align and fit BnF. Export the selected `bnf_grec17-transfer` run explicitly.

The local review is under `work/plan-review-20261217/` in this checkout, ignored
by Git like the raw OCR. It used LT's `TextComparison` and `EditScript` with an
independent Python 3.12 Unicode 15 / Myers check. Recheck saved measurements
from `data/training.data` using the existing Release build.

```sh
r=work/plan-review-20261217
dotnet build "$r/Audit.csproj" -c Release
python3 -B "$r/verify.py"
```

| Local evidence | What it records |
| --- | --- |
| `audit.py`, `check_refs.py`, `*-source.json`, `verified.txt` | Original versus complete source rows, page scores and totals |
| `validation.py`, `probe-receipts.json`, `*-validation.json`, `replay.py`, `replay.json` | Validation commands, candidate scores and selection rule |
| `manual-scores.json`, `manual/`, `manual-receipts.json` | Diagnostic geometry, source hashes and OCR, including the 196v region test |
| `pairs.py`, `pairs.txt`, `fit-review.tsv` | Crop checks, line output agreement and 66 proposed matches for visual review |

The review used local CPU inference only. It changed no source texts, training
scripts, product code, model weights, or original result files.

</details>

## First run archive

<details>
<summary>Original acquisition and adaptation plan, 2026-12-17</summary>

These checkboxes record the first run. The active checklist above supersedes
its assumptions about reference completeness, matching row counts, model
selection and scoring. The [original results](RESULTS.md) use the parsed
references as they existed at the time.

Created 2026-12-17 from the instructions in `README.md` in this folder.

### Goal

Acquire the manuscript images linked in `README.md`, parse and align the three
supplied diplomatic transcriptions, measure the current LeviathanText pipeline
(layout + local NOMIKOS OCR) against those transcriptions, use the observed errors
to improve recognition on this material with as few character errors as possible,
and preserve reproducible evidence for every number reported.

The three transcriptions are full-manuscript line-by-line diplomatic text, not
line-geometry files. The pipeline therefore needs: (1) exact page-image mapping,
(2) automatic line geometry, (3) a defined comparison metric, and (4) a way to use
correctly aligned line crops and labels for local model adaptation.

### Source inventory (verified before planning)

| Witness | Folder transcription | Folio sides / columns / text lines | IIIF source |
| --- | --- | --- | --- |
| Codex Bezae, Cambridge UL MS Nn.2.41 (GA 05) | `Bezae_VMR-published_MAJ_spaced_TS-format.txt` | 397 sides, 396 column blocks (299r has no `Col` header; 33 lines), 13,008 text lines | CUDL manifest `https://cudl.lib.cam.ac.uk/iiif/MS-NN-00002-00041`; image service `https://images.lib.cam.ac.uk/iiif/...` |
| BnF Grec 17 (Paris) | `BnF-Grec17_init_JMW_MAJ_spaced_TS-format.txt` | 44 sides, 87 columns (one side has one column), 2,264 text lines | Gallica manifest `https://gallica.bnf.fr/iiif/ark:/12148/btv1b10515747h/manifest.json`; image service `https://gallica.bnf.fr/iiif/ark:/12148/btv1b10515747h/...` |
| Trinity College Cambridge MS O.4.24 | `Cam-Trin-O.4.24_init_JMW_MIN_spaced_TS-format.txt` | 54 sides (f001r–f027v), 54 columns, 1,565 text lines | Trinity manifest `https://mss-cat.trin.cam.ac.uk/Manuscript/O.4.24/manifest.json`; image service `https://mss-cat.trin.cam.ac.uk:8183/iiif/2/...` |

Transcription conventions observed: NFC Greek text with editorial word spacing and
line breaks preserved; `[...]`, `[-]`, `[---]`, `{...}` editorial lacuna/restoration
markers; Bezae and Grec 17 are majuscule (uppercase), O.4.24 is minuscule
(lowercase); occasional combining overline/other marks. Bezae has nine inserted
leaves named `NNNv Suppl` in the transcription; removing leading zeros and the
` Suppl` suffix maps all 397 folios to CUDL canvas labels. Grec 17 has two text
columns per side except one single-column side. Trinity's 54 folios map to manifest
labels `f001r`–`f027v`.

Rights/provenance: CUDL and Trinity manifests carry their stated image
attribution/licence metadata; Gallica's manifest states Bibliothèque nationale de
France attribution and Gallica terms. Source images and transcriptions are kept
as study data in this folder; they are not relicensed by the repository code
licence. No cloud OCR or paid API is required.

### Deliverables

- [x] `data/training.data/PLAN.md` (this plan, updated with execution status/results)
- [x] `data/training.data/images/{bezae,bnf_grec17,trinity_o424}/` — downloaded
      JPEGs (one per transcribed side), plus local hash/URL/dimension manifest
- [x] `data/training.data/sources/` — cached source manifests and transcription
      metadata
- [x] `data/training.data/results/` — parsing stats, baseline metrics, error
      analysis, adapted-model metrics, and comparison tables
- [x] Reproducible scripts under `data/training.data/scripts/` for image fetch,
      transcription parsing/alignment, evaluation, tensor export, and adaptation
- [x] A locally validated adapted NOMIKOS package for improved recognition on this
      material, with exact hashes and a training receipt, plus verification that the
      existing CLI can load it unchanged
- [x] Any justified program fixes in `src/` with regression tests; run the relevant
      test suites and `git diff --check`
- [x] Final `data/training.data/RESULTS.md` (the requested results/changes file)
      summarizing methods, metrics, improvements, limitations and reproduction commands

### Phase 1 — Parse transcriptions and map folios

- [x] Parse each transcription into structured JSON: witness, folio, side, column,
      ordered physical lines, raw text, cleaned training label, contained editorial
      markers. Keep the raw field in `sources/transcriptions.json`.
      The review above documents a gap in first-run coverage.
- [x] Handle the Bezae `299r` missing `Col 1` header without losing its 33 lines;
      confirm every other page/column has non-empty text; record line-count
      statistics and full Unicode inventory.
- [x] Normalize folio keys only for image mapping (`003v`→`3v`; `007v Suppl`→`7v`),
      retaining original display folio names in outputs.
- [x] Write `scripts/transcriptions.py` and run it to produce the structured
      transcription plus a manifest of expected pages/canvases.

### Phase 2 — Acquire images from the three links

- [x] Download and cache the three IIIF manifests. Verify attribution/licence
      statements in the manifests and record their hashes.
- [x] Map each transcribed folio/column page to its manifest canvas and IIIF image
      service. If any label mapping is ambiguous, resolve it by manifest order and
      by inspecting the image (not by guessing).
- [x] Download one JPEG per transcribed side:
      - CUDL Bezae: IIIF size request compatible with the existing CUDL workflow
        (`.../full/2500,/0/default.jpg`, server-constrained to its available
        resolution); verify 397 distinct source canvases.
      - Trinity O.4.24: IIIF size request `.../full/2000,/0/default.jpg`; verify 54
        distinct canvases `f001r`–`f027v`.
      - BnF Grec 17: Gallica IIIF image request using browser-compatible HTTP
        headers and the manifest canvas/service mapping; if the current IIIF image
        endpoint throttles or errors, retry with bounded backoff and test valid
        IIIF 1.1 size/quality syntaxes. Record any persistent failure explicitly and
        continue processing available witnesses rather than fabricating images.
- [x] For every downloaded image: verify JPEG decoding, record width/height, byte
      length, SHA-256, source URL, canvas ID/label, HTTP status and fetch time in
      `data/training.data/images/manifest.json`. Do not overwrite an existing valid
      image silently; verify hash before reuse.
- [x] Write `scripts/fetch_images.py` (idempotent, parallel with bounded workers,
      retries, size checks). Put downloaded JPEGs under `data/training.data/images/`
      and ensure git ignores the large binary image directory while keeping the
      manifest locally and scripts in Git.

### Phase 3 — Metric definition and compliance

- [x] Implement `scripts/score.py` with independent unit tests:
      - `strict`: NFC Unicode scalar Levenshtein, includes case, accents, editorial
        brackets, punctuation and whitespace.
      - `letters` (primary, comparable to prior LeviathanText/Transkribus Greek
        tests): NFD, lowercase, fold final sigma and lunate sigma to `σ`, keep Greek
        base letters `α–ω` only (combining marks/spaces/punctuation/editorial markers
        excluded), then Levenshtein.
      - `letters_and_spaces` (secondary): same as `letters` plus normalized single
        whitespace, trimmed.
      - CER = pooled edits / pooled reference scalars across pages within each
        witness and overall; also report per-page counts so pooling is verifiable.
- [x] Compute transcription-only self-checks and print parser stats; verify scripts
      do not mutate source transcriptions/images.

### Phase 4 — Baseline evaluation of the current program

- [x] Build the current Release CLI and verify the installed stock NOMIKOS package
      hash (`ad92239e...`) and CLI behavior.
- [x] Run the current automatic workflow on every available page:
      - Single-column Bezae and Trinity: `image ocr <image> <json> --mode segment
        --format json --package ~/.leviathantext/models/nomikos-greek-calamari`.
      - Two-column BnF Grec 17: use the CLI project/layout path with `--columns` to
        detect both columns in reading order, export the layout, then OCR the PAGE
        geometry with the same stock package. If automatic column detection fails on
        a page, record the outcome and analyze why rather than silently fixing labels.
      - Run with bounded parallelism and checkpoint each page result so reruns skip
        exact completed outputs; record runtime.
- [x] Score every page against the aligned transcription using all three profiles;
      aggregate by witness and overall; report page-level counts, blank/failed pages,
      and layout line counts versus reference line counts.
- [x] Write baseline OCR JSONs under the ignored `work/ocr/` directory and
      summary metrics under `results/scores-*.json`.

### Phase 5 — Error analysis and program improvements

- [x] Analyze systematic errors from baseline outputs:
      - line segmentation misses/extras/merges and their effect on page CER;
      - case/space behavior; sigma/lunate confusion; majuscule/minuscule behavior;
      - frequent character substitutions/insertions/deletions; alignment/residual
        line mismatches; page layout failures.
- [x] Inspect representative images/crops where errors are concentrated (use saved
      overlays/contact sheets and numerical summaries; do not change references).
- [x] Identify concrete, reproducible improvements:
      1. model adaptation (Phase 6) using correctly aligned training lines;
      2. deterministic program/preprocessing/postprocessing improvements in the
         existing CLI/recognition/layout code only where they generalize and are
         justified by held-out measurements;
      3. avoid hard-coding page-specific folio rules or leaking test references.
- [x] Implement only justified source changes with regression tests; verify existing
      workflows still pass. Record rejected ideas and why.

### Phase 6 — Local NOMIKOS adaptation on the supplied transcriptions

- [x] Select a deterministic page-level split per witness (train/validation/test,
      e.g. 70/15/15 by physical leaf number modulo 20, keeping columns of one side together and
      keeping test sides untouched during fitting and epoch selection). Also reserve
      a small sanity check that CLI native inference matches the Python torch base
      model on identical crops.
- [x] Build training-line geometry and tensors using the program's own existing
      PAGE/crop/preprocessing path (nomikos-calamari 48-pixel line tensors) from
      automatic layout; use positional pairing on equal counts and dynamic
      programming otherwise. Save accepted pairs and page rejection counts. For editorial `[...]`/`{...}` restorations,
      train on visible letters (remove bracketed editorial insertions/lacuna
      markers) and document the cleaning rule.
- [x] Start from the verified published NOMIKOS checkpoint (`base-best.pt` /
      installed ONNX base hash), extend the codec only with training-observed
      characters if needed, and fine-tune on CPU with a fixed seed, deterministic
      settings, and validation CER checkpoint selection (epochs bounded by time).
      Preserve the stock package untouched.
- [x] Evaluate adapted model on:
      - held-out test lines (same crops, per-line pooled CER vs stock and base);
      - held-out full pages via the unchanged CLI package workflow when feasible
        (automatic layout, all output rows count), comparing stock vs adapted under
        `letters`, `letters_and_spaces`, and `strict` profiles;
      - all three witnesses.
- [x] Export the best checkpoint to ONNX using the existing publisher exporter,
      create `nomikos-adaptation.json` + `training-receipt.json`, verify ONNX model
      hashes/codec metadata and that the unchanged CLI recognizes a held-out line
      with the package. Report the final error counts/CER and limitations (e.g.
      training subset size, editorial conventions, split leakage controls).

### Phase 7 — Verification and final report

- [x] Recompute pooled metrics from per-page/per-line counts with an independent
      verifier script/implementation and check against saved outputs.
- [x] Run relevant .NET tests after any source change; run Python script unit tests;
      confirm no unintended modification to source transcriptions or stock model;
      run `git diff --check` and inspect `git status`.
- [x] Update this PLAN checklist and write `data/training.data/RESULTS.md` with:
      source inventory, acquisition results, metric definitions, baselines,
      error analysis, adaptations/improvements, exact before/after CER tables,
      file paths/commands, hashes, and unresolved limitations.
- [x] Add concise project tracking notes in `project-plan.md`/`todo.md` if the
      repository workflow requires them, without overwriting unrelated history.

### Explicit constraints

- Never edit the supplied transcription files in place; treat them as ground truth.
- Never use test-page references for model fitting or epoch selection.
- No paid cloud OCR/API calls; all recognition/adaptation is local CPU.
- Preserve prior artifacts and model packages; write new derived data under this
  folder or the new `.artifacts/training-data-2026-12-17/` directory.
- Report honest failures (download blocks, layout failures, low alignment counts)
  with counts rather than discarding failed pages.


### Execution summary (2026-12-17)

The first run recorded these outcomes in `RESULTS.md`.
- all 495 source images acquired and hashed (397 Bezae, 44 BnF Grec 17, 54 Trinity);
- baseline vs improved geometry vs locally adapted NOMIKOS packages on full pages and
  physical-leaf test pages held out from fitting;
- full-page pooled letters CER **68.76% → 19.89%** across all 495 pages
  (Bezae 73.66→22.07%, Trinity 44.14→12.98%, BnF 87.91→17.27%);
- source changes in `Program.cs`, `ProjectionProfileLayout.cs`, `LayoutService.cs`,
  regression test, passing CLI/Layout/.NET/Python suites and independent C++ metric
  verification.

</details>
