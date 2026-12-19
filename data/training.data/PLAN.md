# Lowering full-page CER on Bezae, BnF Grec 17 and Trinity O.4.24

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

## Next implementation cycle

**Success criterion.** Keep the existing goal of ≤15% raw full text and ≤10%
Greek letters **per manuscript on new leaves**. On the current validation set
Bezae alone needs 4,588 fewer full-text edits and 2,490 fewer letter edits to
reach those rates. Report draft CER separately. Never choose a layout or
reading from the matching passage, folio ID or expected row count.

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
      validation scans. In [grid recovery](../../src/LeviathanText.Layout/BodyProfilePaperGrid.cs),
      require sustained foreground ink before extending a run into a blank
      field. Test BnF 7v and Trinity f027v below. Retain short final lines and
      isolated titles. Reject bleed-through, borders and parallel writing.
      Preserve ambiguous regions for review. Check 96v and 196v as controls.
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
- [ ] Recompute the **354 training sides** with the chosen geometry and a
      recognizer that has not seen the target leaf, including via transfer.
      Realign within each column. Start with the eight sides that previously
      yielded zero pairs. For each remaining fused crop, test cuts at ink valleys
      against both known rows with connectionist temporal classification (CTC).
      Show the original, alternative cuts and neighboring rows on the scan.
      Export approved image and text pairs for local adaptation.
- [ ] In a separate review queue, compare low-confidence lines plus detected
      gaps against random sampling at equal reviewer time. Track verified
      errors fixed per minute and missed lines recovered. Keep the accuracy
      audit independent of this queue.
- [ ] Refresh the [review samples](results/v2/alignment-review-summary.json).
      Blind reviewers to OCR, acceptance and cost. Inspect 100 accepted and
      100 rejected cases per manuscript, plus ambiguous matches. Require at
      least 98/100 correct accepted pairs per manuscript and report recovered
      rows, pages without pairs and coverage of damaged text. Use actual padded
      tensor widths for CTC capacity. Verify selected IDs, order, image, geometry,
      preprocessing and tensor hashes at both fit and evaluation.
- [ ] Compare the old and rebuilt pairs at the same 600-line, three-epoch
      budget. Hold validation crops fixed and sample across damage levels. Try
      2,000 Bezae lines and all verified pairs per manuscript. Compare BnF base
      and Bezae initialization. Change one variable at a time. Stop after three
      validation checks without improvement, cap at 12 epochs and repeat
      finalists with three seeds. Compare continuous-letter targets plus a
      spacing draft and train-only trigram decoding separately. Select on
      whole-page validation, including every failed or unaligned page.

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
target leaf is never seen) yielded **11,304** verified train pairs versus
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
