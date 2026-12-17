# Lowering full-page CER on Bezae, BnF Grec 17 and Trinity O.4.24

**Review of 22ccfc6 · 2026-12-17 · Next cycle open**

**Fix the reference parser and line layout before expanding training.** With the
same adapted NOMIKOS weights, a trial of LT's existing recovery options reduced
validation letter CER from **19.47% to 16.92%**. Two pages got worse because LT
included writing outside the target text. Test safeguards before changing the default.

The [first run](RESULTS.md) reported 19.89% CER for Greek letters across all 495
sides, including training pages. For someone correcting a new page from a known
manuscript, the more useful baseline is **24.37% full-text CER on 71 held-out
sides** after accounting for omitted source rows. Stock NOMIKOS scored 70.03%
on those same layouts. Most of the improvement depended on selecting a package
adapted to each manuscript. Accuracy on an unfamiliar hand remains open.

[Implementation checklist](#next-implementation-cycle) · [Layout experiments](#what-changed-with-the-layout-alone) · [Review evidence](#review-evidence)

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

## Next implementation cycle

**Proposed targets.** First reach ≤20% full-text and ≤15% letters on all 70
validation sides pooled. Then aim for ≤15% full-text and ≤10% letters **per
manuscript** on independent pages. Score raw OCR and editorial drafts separately.
Keep recognition and training on local CPUs. Preserve all original artifacts.

### 1. Repair the references and freeze the comparison

- [x] In `scripts/transcriptions.py`, preserve text before the first column header
      in source order. Test 161v, the marker-only cases, 197r, headerless 299r and
      BnF's column boundaries. Require every nonblank content row exactly once in
      sequence, with source offsets and original text. Verify 13,008 + 2,264 + 1,565
      = 16,837 rows. Keep the supplied files read-only.
- [x] Version the derived references. Preserve the diplomatic text for scoring and
      separately mark visible training text, restorations, omissions and uncertain
      spans. Review `OM`, unmatched braces and unusually long lines against the image.
      Test that Greek Extended letters survive cleaning. Count editorial differences
      separately so invisible restorations never become required optical predictions.
- [x] Add the LT full-text profile to `score.py` with cross-language tests. Keep
      `letters`, `letters_and_spaces` and strict NFC for continuity. In
      `evaluate_ocr.py` and `verify_results.py`, require the exact expected page IDs.
      Count missing/failed output as empty, flag the run and verify every denominator.
      Reproduce the [baseline table](#baseline-for-the-next-comparison) before
      comparing a candidate.
- [x] Freeze the existing physical-leaf split (leaf number modulo 20, 0–13 fit,
      14–16 validation, 17–19 test). Keep both sides, columns, variants and crops
      together. Choose alignment rules, thresholds and models on training and
      validation only. Keep test labels and tensors out of fitting. Use the
      already reported 71 sides for regression after the recipe is fixed.
- [x] Remove the reference-derived column count from the automatic evaluation.
      `scripts/run_ocr.py` currently decides when to pass `--columns` from the
      parsed transcription. Compare image-only detection with explicitly supplied
      column settings and label the latter as assisted. Keep the choice of a known
      manuscript package explicit.

### 2. Improve automatic layout with the weights frozen

- [ ] Mark a small reference set of regions, line extents and reading order on
      train/validation images. Include clean controls, matched-count failures,
      fragments, stains, short rows, slopes and narrow gutters. Record missed,
      split, fused, duplicate and clipped lines. Keep this geometry out of the
      automatic path. Compare the same recognizer on automatic and reviewed crops.
- [ ] **Bezae first.** It contributes 9,570 of 12,262 test letter edits. In
      `ProjectionProfileLayout` and `BodyProfileLineRecovery`, propose the grid or
      local-contrast alternative for large gaps and fused bands. Require paper and
      repeated ink across the target region. Preserve reliable rows and endpoints.
      Separate parallel scripts and reject facing-page slivers. Flag ambiguous
      regions for review. Include 96v and 196v in regression tests. Keep folio IDs
      and reference row counts out of the decision.
- [ ] **BnF.** The saved PAGE layouts have one region on 3v, 4r and 22v despite two
      columns. Retry a weak gutter using local ink valleys in several horizontal
      strips. Detect lines within each region and read down the left, then the
      right. Preserve genuine single-column 7v and uneven fragments. Separate stamps
      and headings from body text without discarding their source geometry.
- [ ] **Trinity.** Test local slope estimation and baseline rectification before
      splitting tall bands. Check ascenders, descenders and both line ends, including
      narrow inner margins. Retain the current crop when slope evidence is weak.
- [ ] Share validated behavior between `Program.DetectSegmentLayout` and
      `LayoutService`. Compare stock and adapted models on both layouts. Stock BnF
      worsened from 87.91% to 101.67% letters on all 44 sides. Keep a separate
      stock regression check. Reject a default that loses verified body text,
      introduces neighboring writing or worsens a witness. Log every fallback.

### 3. Turn the known transcriptions into reliable training pairs

- [x] Replace the equal-count shortcut in `prepare_dataset.align_lines` with
      monotone alignment within each column, allowing skips, splits and merges.
      Use a recognizer trained on other leaves for alignment evidence. Combine
      normalized text distance, crop height, ink continuity, CTC frame capacity
      including repeated symbols, and the cost gap to the next-best alignment.
- [ ] Review the 66 flags in `work/plan-review-20261217/fit-review.tsv` (partial: resolution table and deterministic 100-accepted/100-rejected per-witness review packs generated; visual blinded audit remains) and an
      independent stratified sample of accepted and rejected training pairs.
      Save image, box, reference row IDs, costs and reasons.
      Recut fused rows before fitting. Quarantine unresolved pairs. Aim for ≥98%
      correct one-to-one matches in a blinded audit of 100 accepted pairs per
      witness, and report coverage so excluding difficult pages cannot hide losses.
- [x] Bind `run_ocr.py` caches and tensor exports to image, ordered geometry, crop
      settings, model, command and build hashes as applicable. Verify transfer OCR
      and exported tensor boxes match in order. Store immutable per-run datasets,
      selected IDs, packages and receipts. A matching line count cannot validate a
      cache. Resolve the one different reading in 2,290 saved PyTorch/CLI line pairs.

### 4. Test more data, then decoding and spacing

- [ ] Reproduce the 600-line cap and three-epoch control (partial: repaired 600-line/3-epoch controls run; extended budgets, early-stop sweep, and 3 seeds remain) in `fine_tune.py`. Compare
      repaired pairs at the same budget, then 2,000 for Bezae and all verified
      pairs per witness. Sample across hands, damage levels and supplements.
      Compare the published base with Bezae transfer for BnF. Change one factor
      at a time. Start with the existing optimizer, allow up to 12 epochs and stop
      after three validation checks without improvement. Repeat finalists with
      three seeds and report the range and CPU time.
- [ ] Keep validation crops fixed for optical comparisons. Select the deployment
      candidate by pooled full-text CER across all validation pages, checking
      letters and coverage for each witness. On stained or faint lines compare
      original pixels, local background correction and training-only variations
      in contrast, blur and skew. If reviewed crops still fail, compare a
      pooled majuscule model with witness adaptation on identical crops.
- [ ] Compare greedy decoding with LT's optional character-trigram decoder using
      training text only. For unspaced majuscule, test a continuous-letter optical
      target plus `image edition-draft --local-word-division`. Measure boundary
      precision/recall and full-text CER. Require identical non-space scalars,
      line order and source IDs for spacing-only drafts. Keep raw readings available.
      Never supply the matching passage, expected line count or transcription at inference.

### 5. Decide what ships

- [ ] Freeze the recipe before the CLI test run. Publish edits and denominators,
      paired page wins/ties/losses, median and 90th percentile CER, failures,
      reviewed coverage and runtime by witness. Bootstrap paired differences by
      physical leaf. BnF and Trinity each have only three test leaves. Use new
      leaves for confirmation and an unseen witness before claiming a general gain.
- [ ] Require lower pooled full-text and letter CER, no witness regression and no
      newly lost reviewed rows. Run parser, alignment, scoring and cache tests,
      CLI/Layout regression suites and independent distance verification. Preserve
      the previous packages for rollback. Record scripts, commands, hashes, failed
      trials and results in a new section of [RESULTS.md](RESULTS.md).
- [ ] Expose the winning settings as an opt-in LT project profile. Let users
      import a known transcription, review doubtful line matches on the scan,
      and export accepted pairs for local adaptation. Verify a fresh project can
      recognize another leaf without loading that leaf's transcription.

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
