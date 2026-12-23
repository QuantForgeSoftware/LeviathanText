# Results — training-data evaluation and improvements

Updated 2026-12-20. Companion to `PLAN.md`. This is the requested record of the
changes made and the measured improvements (before/after counts).
The [seventh cycle](#seventh-cycle--source-bound-human-review-workflows-2026-12-20)
adds review infrastructure; it does not claim a new CER or human-productivity gain.

## Source acquisition — complete

All 495 transcribed sides were downloaded with 0 failures; downloads are
hash-checked and recorded in `images/manifest.json` (`images/` is git-ignored,
about 423 MiB total).

| Witness | Transcribed pages | Source and mapping | Image dimensions |
| --- | ---: | --- | --- |
| Codex Bezae (Cambridge UL MS Nn.2.41) | 397 | `https://cudl.lib.cam.ac.uk/iiif/MS-NN-00002-00041`; `003v`→`3v`, nine `Suppl` leaves mapped to their CUDL canvas labels | widths 1179–1733, height 2000 (server-constrained) |
| BnF Grec 17 | 44 (87 columns) | Gallica manifest `https://gallica.bnf.fr/iiif/ark:/12148/btv1b10515747h/manifest.json`; sides `1r`–`22v` on canvases f9–f52 | native 3476–3680 × 3849–4014 (IIIF full originals) |
| Trinity O.4.24 | 54 | `https://mss-cat.trin.cam.ac.uk/Manuscript/O.4.24/manifest.json`; `f001r`–`f027v` | width 2000, height 2948–3031 |

Cached source manifests are under `sources/manifests/`; `fetch_images.py` uses
browser-compatible headers and sequential backoff for Gallica (parallel bursts
hit HTTP 429). All three supplied transcription files remain unchanged and their
SHA-256 digests match `sources/transcriptions-summary.json`. Manifest attribution:
Cambridge UL CC BY-NC 4.0, Trinity College CC BY-NC 4.0, BnF/Gallica terms.

## Metrics

`scripts/score.py` implements exact Levenshtein scoring with three profiles:
- `letters` (primary): NFD lowercase, fold `ς`/`ϲ` to `σ`, keep Greek base letters
  `α–ω` only (spaces, combining marks, punctuation and editorial brackets ignored).
- `letters_and_spaces` (secondary): same plus single normalized spaces.
- `strict`: raw NFC Unicode scalar Levenshtein.

CER is pooled edits / pooled reference scalars. Distance uses an exact Myers
bit-vector implementation; independent C++ codepoint-DP verification passed every
reported run/page/profile (see Verification).

## Full-page end-to-end results

Scores are shown as pooled letters CER; full counts and all profiles are in
`results/scores-*.json`.

| Witness | Pages | Workflow | Letters CER | Letters+spaces | Strict |
| --- | ---: | --- | ---: | ---: | ---: |
| Codex Bezae | 397 | Stock NOMIKOS, previous default `--mode segment` | 257,643 / 349,755 = **73.66%** | 72.10% | 95.96% |
| Codex Bezae | 397 | Stock NOMIKOS + guarded writing-area isolation (existing option; now default segment geometry) | 240,142 / 349,755 = **68.66%** (−5.00 pts) | 67.45% | 94.85% |
| Codex Bezae | 397 | Adapted NOMIKOS package + isolated geometry | 77,183 / 349,755 = **22.07%** (−51.59 pts vs baseline; −46.59 vs stock isolated) | 28.87% | 28.97% |
| Trinity O.4.24 | 54 | Stock NOMIKOS, previous default `--mode segment` | 42,875 / 97,127 = **44.14%** | 41.63% | 57.05% |
| Trinity O.4.24 | 54 | Stock NOMIKOS + guarded writing-area isolation | 36,796 / 97,127 = **37.88%** (−6.26 pts) | 35.41% | 51.43% |
| Trinity O.4.24 | 54 | Adapted NOMIKOS package + isolated geometry | 12,608 / 97,127 = **12.98%** (−31.16 pts vs baseline; −24.90 vs stock isolated) | 12.50% | 12.86% |
| BnF Grec 17 | 44 | Stock NOMIKOS, previous default projection columns (column split fell back to single-column full-width bands) | 30,974 / 35,234 = **87.91%** | 83.12% | 96.86% |
| BnF Grec 17 | 44 | Stock NOMIKOS + new contrast-normalized two-column geometry | 35,821 / 35,234 = 101.67% (extra rows + stock model is poor on this majuscule; see note) | 94.38% | 111.25% |
| BnF Grec 17 | 44 | Bezae-adapted transfer model on two-column geometry | 14,057 / 35,234 = **39.90%** | 45.72% | 46.41% |
| BnF Grec 17 | 44 | BnF-adapted NOMIKOS package + two-column geometry | 6,086 / 35,234 = **17.27%** (−70.64 pts vs old default) | 24.16% | 24.95% |
| **All witnesses** | **495** | Previous default stock workflows | **331,492 / 482,116 = 68.76%** | — | — |
| **All witnesses** | **495** | Adapted packages + improved geometry | **95,877 / 482,116 = 19.89%** (−48.87 pts) | 146,847 / 582,430 = 25.21% | 148,321 / 583,654 = 25.41% |

The BnF stock model on the new tight two-column layout is worse numerically than
the old merged-row layout because the stock model produces long spurious strings
on extra heading/rubric rows; the geometry change is valuable with the transfer and
adapted recognizers (and the new geometry exposes ~54–58 real rows instead of 17
full-width merged bands on f. 1r). This distinction is reported rather than hiding
the stock regression.

### Untouched held-out test-page subset

Pages were split by physical leaf number modulo 20: leaves 0–13/20 train, leaves
14–16 validation, leaves 17–19 test (both sides of a leaf share a partition). No
test tensors were materialized during fitting or epoch selection.

| Witness | Test pages | Workflow | Letters CER | Letters+spaces | Strict |
| --- | ---: | --- | ---: | ---: | ---: |
| Bezae | 59 | Previous default | 37,160 / 51,608 = 72.00% | 70.47% | 95.84% |
| Bezae | 59 | Stock isolated | 34,506 / 51,608 = 66.86% | 65.73% | 94.72% |
| Bezae | 59 | Adapted isolated | 9,626 / 51,608 = **18.65%** | 25.80% | 25.89% |
| Trinity | 6 | Previous default | 5,110 / 10,541 = 48.48% | 45.47% | 59.60% |
| Trinity | 6 | Stock isolated | 4,390 / 10,541 = 41.65% | 38.82% | 53.80% |
| Trinity | 6 | Adapted isolated | 2,071 / 10,541 = **19.65%** | 18.81% | 19.28% |
| BnF | 6 | Previous default | 4,227 / 5,041 = 83.85% | 80.18% | 94.36% |
| BnF | 6 | Stock normalized two-column | 5,375 / 5,041 = 106.63% | 97.55% | 115.53% |
| BnF | 6 | Bezae transfer on two-column | 1,812 / 5,041 = 35.95% | 42.21% | 42.59% |
| BnF | 6 | BnF adapted on two-column | 621 / 5,041 = **12.32%** | 20.51% | 20.82% |
| **All witnesses** | **71** | Previous default | **46,497 / 67,190 = 69.20%** | — | — |
| **All witnesses** | **71** | Adapted isolated | **12,318 / 67,190 = 18.33%** | — | — |

Per-page adapted vs stock isolated: Bezae improved 388/397, tied 0, regressed 9;
Trinity improved 54/54, regressed 0; BnF improved 44/44 (vs normalized stock),
regressed 0.

## Local NOMIKOS adaptation

Base checkpoint: verified published `base-best.pt` SHA-256
`e76bd0848e732eff21eca1d7aaa88164d91d3d85ff1e7bd209803f609e505899`;
installed stock ONNX `ad92239e...` was never modified. Training/validation tensors
use the program's PAGE crop and `nomikos-calamari` 48-pixel preprocessing path on
the improved geometry. Labels strip `[...]`/`{...}` editorial restorations/lacuna
markers. Lines are aligned to detected rows by DP; unequal-count substitutions with
normalized cost > 0.88 are excluded. Capacity-infeasible labels (more target symbols
than model output frames) are excluded. Codec remains 259 classes; no codec
extension was needed.

| Witness | Fit lines | Validation lines | Initialization | Base/init val letters CER | Adapted val letters CER | Selected |
| --- | ---: | ---: | --- | ---: | ---: | --- |
| Bezae | 600 | 250 | published base | 72.69% | **17.88%** | epoch 3/3 |
| Trinity | 598 | 165 | published base | 31.38% | **6.02%** | epoch 3/3 |
| BnF (from base) | 600 | 250 | published base | 99.92% | 14.22% | epoch 3/3 (not selected; validation worse) |
| BnF (selected transfer-init) | 600 | 250 | Bezae epoch-3 adapted checkpoint | 33.26% | **11.23%** | epoch 3/3 |

Training config: AdamW, lr 1e-4, weight decay 0.01, batch lines 4, grad clip 5,
CPU, 4 threads, seed 20261217, deterministic algorithms, 3 epochs. Validation
selection minimum letters edits, earliest tie. BnF labels were aligned using the
recognizable Bezae-transfer OCR text while tensors came from the improved geometry
(stock NOMIKOS text on BnF is near-random, so alignment would otherwise reject
almost every line). The selected BnF model initializes from the Bezae frozen
checkpoint (cross-witness transfer, not BnF test data); both arms' provenance is in
`work/adaptation/`.

Held-out test-line evaluation (same tensors, base vs adapted; letters CER against
raw reference):
- Bezae 1,807 lines: **69.33% → 19.25%** (−50.08 pts; improved 1,749, tied 20,
  worsened 38).
- Trinity 159 lines: **38.64% → 13.25%** (−25.38 pts; improved 158, tied 0, worsened 1).
- BnF 324 lines: **111.45% → 11.98%** (−99.46 pts; improved 324, tied 0, worsened 0).

Exported ONNX packages (loaded unchanged by the CLI; output JSON carries
`recognition` model/hash metadata):
- `models/bezae-adapted/` — `weightsSha256`
  `4cc38dae1c272b2016c47120ccd0503d9e1d9971adee56cf0e41d6787175d6f5`,
  `trainingReceiptSha256`
  `e158d036becf7610611e8bae078adc9310c8afa3d0b33470104412fdd044d147`.
- `models/trinity_o424-adapted/` — `weightsSha256`
  `fa66bd1005f9361809870c52f6e51c711e7fc750bc80006c67a2e2ac41855c7b`,
  `trainingReceiptSha256`
  `ab55b684b572fbc581d2dbfa2d6b23c0fd8d1201bfec2b8f388af76cd0511062`.
- `models/bnf_grec17-adapted/` — `weightsSha256`
  `6995eea4d75a32829518634e3c1f7a791a973d80041231e91bee00f2c693e302`,
  `trainingReceiptSha256`
  `44d179f1917d7b120a4cd6c0d5175bfbe7c6105a3fd9da02960bae6c6a87d3e3`.

## Changes made

1. **Data/evaluation tooling** under `data/training.data/scripts/`:
   - `transcriptions.py`: structured parser, stats, editorial cleaning, Bezae `299r`
     missing-column handling, folio→canvas label mapping.
   - `fetch_images.py`: cached IIIF manifests, label matching, idempotent
     hash-checked downloads, Gallica browser headers/backoff, source metadata merge.
   - `score.py` + `test_score.py`: profiles, pooling, exact Myers bit-vector
     Levenshtein (replaced slower DP; tests pass).
   - `run_ocr.py`: checkpointed segment/project/column OCR; isolated geometry,
     contrast normalization, reusable saved layouts, baseline column control,
     adapted package support.
   - `evaluate_ocr.py`: per-page/per-witness scoring, line-count mismatch reporting.
   - `prepare_dataset.py`, `scripts/tensors/`, `fine_tune.py`, `export_models.py`,
     `evaluate_adaptation.py`: physical-leaf splits, DP alignment with confidence
     and capacity gates, tensor export, CPU adaptation, optional cross-witness
     initialization, ONNX packages, held-out line evaluation.
   - `independent_distance.cpp` + `verify_results.py`: independent C++ codepoint
     Levenshtein verification of saved page metrics.

2. **Program source changes (3 files):**
   - `src/LeviathanText.Cli/Program.cs`: `image ocr --mode segment` and
     `segment-ocr` now call `DetectSegmentLayout`, applying guarded
     `BodyProfileLineRecovery.HorizontalWritingArea` isolation to the projection
     layout and mapping rows back to source coordinates; it keeps full width if
     isolation yields zero rows or loses ≥4 rows and >15%. On Bezae 3v this
     reproduced saved `layout detect --isolate-writing-area` OCR exactly (29 lines,
     identical bboxes/text). Added regression test
     `ImageCommandTests.Segment_layout_uses_guarded_writing_area_isolation_for_dark_surround`.
   - `src/LeviathanText.Layout/ProjectionProfileLayout.cs`: raised the column
     gutter floor from 10% to 25% of upper-column density so shaded parchment
     gutters are separated; BnF f. 1r went from a failed single-column fallback (17
     full-width bands) to two detected columns (46 raw / 58 contrast-normalized
     tight rows).
   - `src/LeviathanText.Application/LayoutService.cs`: projection two-column
     detection automatically uses local-contrast normalization when no learned
     model is supplied (learned-model behavior unchanged unless explicitly
     requested); `--normalize-layout-contrast` is no longer restricted to learned
     models. On BnF f. 1r default `layout detect --columns` now yields 58 tight rows
     in two regions; on all 44 sides the improved geometry matches the saved
     `stock-isolated` run.

3. **Verification evidence:** independent C++ codepoint-DP verification passed all
   reported runs/page/profile pairs: `stock-default-all` 495 pages/1,485 checks,
   `stock-isolated` 495/1,485, `adapted-isolated-all` 495/1,485,
   `stock-bnf-old-default` 44/132, `transfer-bezae-on-bnf` 44/132, plus line-level
   checks for Bezae 1,807 lines, Trinity 159 lines and BnF 324 lines.
   Tests: `dotnet test LeviathanText.Cli.Tests` **815 passed, 5 skipped, 0 failed**;
   `LeviathanText.Layout.Tests` **166 passed, 14 skipped, 0 failed**; Python scoring
   unit tests 4 passed; Release CLI build 0 errors (existing NuGet warnings only);
   `git diff --check` clean.

## Reproduction commands (from repository root)

```bash
python3 data/training.data/scripts/transcriptions.py
python3 data/training.data/scripts/fetch_images.py --workers 8
python3 data/training.data/scripts/fetch_images.py --only bnf_grec17 --workers 1   # paced if rate-limited
# baseline old default (Bezae/Trinity segment; BnF single-column control):
python3 data/training.data/scripts/run_ocr.py --run-name stock-nomikos --witness bezae --workers 6
python3 data/training.data/scripts/run_ocr.py --run-name stock-nomikos --witness trinity_o424 --workers 6
python3 data/training.data/scripts/run_ocr.py --run-name stock-bnf-old-default --witness bnf_grec17 --project-flow --no-columns --workers 4
# improved geometry, stock model:
python3 data/training.data/scripts/run_ocr.py --run-name stock-isolated --witness bezae --witness trinity_o424 --isolate-writing-area --workers 6
python3 data/training.data/scripts/run_ocr.py --run-name stock-isolated --witness bnf_grec17 --project-flow --normalize-layout-contrast --workers 4
# dataset + adaptation (PYTHONPATH publisher for Python exporter/checkpoint loader):
python3 data/training.data/scripts/prepare_dataset.py --run-name stock-isolated --run-tensors --workers 6 --align-run bnf_grec17=transfer-bezae-on-bnf
PYTHONPATH=.artifacts/experiments/greek-htr-alternatives-y3PX3y/publisher python3 data/training.data/scripts/fine_tune.py --witness bezae --epochs 3 --max-train-lines 600 --max-validation-lines 250
PYTHONPATH=.artifacts/experiments/greek-htr-alternatives-y3PX3y/publisher python3 data/training.data/scripts/fine_tune.py --witness trinity_o424 --epochs 3 --max-train-lines 600 --max-validation-lines 250
PYTHONPATH=.artifacts/experiments/greek-htr-alternatives-y3PX3y/publisher python3 data/training.data/scripts/fine_tune.py --witness bnf_grec17 --epochs 3 --max-train-lines 600 --max-validation-lines 250 --init-checkpoint data/training.data/work/adaptation/bezae/adapted-epoch-3.pt --run-dir data/training.data/work/adaptation/bnf_grec17-transfer
# export/evaluate packages, then full-page CLI runs reuse stock-isolated layouts
PYTHONPATH=.artifacts/experiments/greek-htr-alternatives-y3PX3y/publisher:.artifacts/experiments/neon-hybrid-run/local-nomikos-adaptation-original-basel/export-deps python3 data/training.data/scripts/export_models.py --witness bezae
python3 data/training.data/scripts/evaluate_ocr.py adapted-isolated-all --out data/training.data/results/scores-adapted-isolated-all.json
python3 data/training.data/scripts/verify_results.py --run-score adapted-isolated-all data/training.data/results/scores-adapted-isolated-all.json
```

## Limitations / notes

- Adaptation used 600 sampled training lines per witness from physical-leaf splits;
  BnF validation has 6 sides and test 6 sides, so per-witness BnF uncertainty is
  larger than Bezae's 397 sides.
- BnF Grec 17's automatic rows include some extra heading/rubric/decoration bands
  (58 detected vs 54 reference lines on f. 1r; 26/44 sides have unequal counts);
  extra output rows are retained and scored as emitted, matching end-to-end CER.
- The new geometry alone lowers Bezae/Trinity stock CER but raises stock BnF CER
  because stock NOMIKOS emits extra text on extra rows; transfer/adapted BnF models
  gain strongly on that geometry.
- Adapted weights are local derivatives of the pinned NOMIKOS base; source images
  and transcriptions remain study data under their institution terms and are not
  relicensed by the repository code licence. No cloud OCR/API was used and no
  source transcription file was edited.

---

## Second cycle — corrected references, monotone alignment and cache binding (2026-12-17)

The earlier section above is the first-run archive and used the parsed references as
they existed then. This section records the next implementation cycle; original
v1 references/results/weights were preserved, and new artifacts are versioned
under `sources/*-v2.json` and `results/v2/`.

### Corrected references and full-text scoring

- `scripts/transcriptions.py` now emits `sources/transcriptions-v2.json` and
  `sources/transcriptions-summary-v2.json`. It preserves every nonblank source row
  in source order, including 22 rows before the first `Col` header on 22 Bezae
  sides (headerless 299r keeps its 33 rows in column 1 without a synthetic preamble).
  Row counts are **13,008 Bezae + 2,264 BnF + 1,565 Trinity = 16,837**, every row
  carries source character/byte offsets and original source text, and tests verify
  exact sequence/offset round trips (`scripts/test_transcriptions.py`).
- Diplomatic `raw` is separate from `visible_training`/`training`. Editorial metadata
  records restorations, omissions, uncertain braces, unmatched brackets/braces,
  `OM` tokens and long rows. Counts: Bezae 77 marker lines / 55 restoration / 24
  omission / 31 `OM` tokens / 1 unmatched brace (256v) / 1 long line (504v, 204
  chars); BnF 125 / 110 / 16; Trinity 206 / 201 / 6 / 2 long lines (12v 153 chars,
  26r 162 chars). Cleaning preserves Greek Extended letters (fixed range) and tests
  verify `Ἀβγ ΆΈ` survives.
- `scripts/score.py` adds `full_text`: NFC → Unicode 15 default full case fold → NFC,
  matching LT `TextComparison.CaseInsensitiveNfc`; `strict`, `letters` and
  `letters_and_spaces` remain. Unit tests cover `Straße`→`strasse`, sigma/iota
  folding, marks/spaces/newlines.
- `evaluate_ocr.py` now requires all expected version-2 page IDs, treats missing,
  failed, record-mismatched or invalid output as an empty reading and flags it, and
  rejects unexpected output files. `verify_results.py` requires exact page-ID
  equality and independently verifies every per-page/per-profile denominator and
  pooled total with the C++ codepoint-DP implementation. v2 verification passed
  1,980 profile-page checks for each complete 495-page run (`stock-default-all`,
  `stock-isolated`, `adapted-isolated-all`) plus the BnF image-only 44-page run.
- Baseline reproduction from unchanged saved OCR against v2 references matches the
  review table exactly (`results/v2/baseline-reproduction.json`,
  reference SHA-256 `0063e60d27bde70e6dd3a9373761fbf12e5fedd103a9be0c9c7a26b38e829ea7`):
  adapted test 71 sides full-text **19,873/81,560 = 24.37%**, letters
  **12,262/67,256 = 18.23%**; validation 70 sides 25.54%/19.47%; all 495 descriptive
  25.32%/19.79%. Stock earlier boxes: test 70.03% letters; stock current boxes:
  validation 71.27% full-text / 66.72% letters; adapted earlier boxes validation
  34.06% / 28.31%; adapted current boxes 25.54% / 19.47%.
- The physical-leaf split remains leaf number modulo 20 (0–13 train, 14–16
  validation, 17–19 test), keeping both sides together. Test labels/tensors were not
  used for fitting/selection.

### Column policy and image-only detection

`run_ocr.py` no longer derives `--columns` from the parsed transcription. Explicit
`--auto-columns` probes columns from the image for every selected page and records
the column policy/paths/hashes in `_run-meta.json`; `--assisted-columns` is labeled
as a reference-assisted control. Stock BnF `--auto-columns --normalize-layout-contrast`
(`stock-bnf-image-only`) matched the assisted 43 two-column sides exactly, but the
genuine single-column 7v page was falsely split into 21 rows by image-only columns
(assisted 10 rows); BnF stock letters 102.06% vs 101.67% all 44 sides, identical
101.08% on the other 43 sides. **7v remains an open BnF single-column guard item.**

### Monotone column alignment and review pack

`prepare_dataset.py` now performs monotone alignment within each detected layout
column, never using an equal-count shortcut. The DP allows skips (`skip_ocr`,
`skip_ref`), 1 OCR→2 reference splits, 2 OCR→1 reference merges and 1:1 matches.
Match cost combines normalized text distance, crop-height ratio/tall penalty,
image ink continuity, and CTC frame capacity including repeated symbols; it records
nearby-row cost and cost gap. Evidence OCR comes from cross-witness/unseen models
(`alignment-bezae-bnf-adapted` on Bezae, 26.08% letters; `transfer-bezae-on-bnf` on
BnF; published base on Trinity). BnF 3v/4r/22v are quarantined for column mismatch;
accepted train/validation/test counts are:

| Witness | Accepted train / val / test | Train ops (match/skipO/skipR/split/merge) | Low-cost / suspicious rejected |
| --- | --- | --- | ---: |
| Bezae | 7,676 / 1,571 / 1,662 | 10,950 / 25 / 328 / 784 / 162 | 27 / 14 |
| BnF Grec 17 | 1,274 / 301 / 293 | 1,981 / 6 / 8 / 34 / 43 | 93 / 20 |
| Trinity O.4.24 | 1,060 / 159 / 134 | 1,361 / 5 / 0 / 85 / 34 | 8 / 0 |

All 66 old review flags were resolved: 61 remain accepted with the same OCR line
but point to a corrected reference row (50 to the old near row; 11 corrected by
per-column scope on BnF) and 5 are no longer emitted (`old-flags-resolution.tsv`).
An automated screen of all 14,107 accepted pairs using the adapted-reading screen
found **0** suspicious pairs (versus 66 old flags). Deterministic review packs
contain 100 accepted and 100 rejected train pairs per witness plus image, box,
reference IDs, costs and reasons in `work/review-v2-20261217/`; **human blinded
visual audit (≥98% target) remains unchecked.**

### Cache binding and discrepancy resolution

- `run_ocr.py` writes immutable per-run metadata (CLI DLL hash, package/receipt/ONNX
  hashes, column policy, flags, reference hash). Cache hits now require matching
  image hash, layout hash, output hash and full `cacheContext` (CLI/package/flow/
  flags), not just line count/output existence.
- `prepare_dataset.py --run-tensors` writes per-page `tensor-manifest.json` binding
  image SHA-256, PAGE XML SHA-256, tensor-tool hash, command, ordered boxes and every
  tensor file hash. 495 manifests cover 15,798 tensor files; all reuses verify
  hashes. Evidence OCR boxes/order and tensor boxes are asserted identical; a
  matching line count alone no longer validates a cache.
- The single PyTorch/CLI discrepancy in 2,290 saved adapted line pairs was resolved
  (`results/v2/cli-pytorch-discrepancy.json`): Bezae `417v:0006` crop tensors are
  byte-identical (`c78581cc...`) and CLI reruns deterministically `ΤΟΥΓΕΝΘΜΕΝΟΥΟΔΗΓΟΥ`
  versus PyTorch `ΤΟΥΓΕΝΟΜΕΝΟΥΟΔΗΓΟΥ` at one borderline O/Θ glyph; it is a small
  ONNX/Torch float32 argmax difference, not a crop/order error. CLI ONNX remains
  authoritative.

### Repaired-pair training controls (same 600-line / 3-epoch budget)

Using the v2 repaired pairs and bound tensors v2, 600-line/3-epoch controls were
run for all witnesses (AdamW 1e-4, batch 4, seed 20261217, CPU). Validation letters
CER (cleaned visible labels):

| Witness | Old v1 600-line validation epochs 1→2→3 | Repaired v2 600-line validation epochs 1→2→3 | Base v2 |
| --- | --- | --- | ---: |
| Bezae | 24.82% → 19.66% → 17.88% | **19.08% → 13.84% → 12.32%** | 72.15% |
| Trinity | 9.56% → 6.61% → 6.02% | **7.64% → 5.28% → 4.42%** | 30.80% |
| BnF base-from-scratch | 27.50% → 19.31% → 14.22% | **24.06% → 14.41% → 10.91%** | 98.39% |
| BnF Bezae-transfer-init | 15.50% → 13.46% → 11.23% | **12.34% → 10.04% → 8.40%** | 98.39% |

On the identical repaired v2 test-line pairs (`evaluate_adaptation.py` with
`--dataset dataset-v2.json --tensors-dir tensors-v2`), old v1 600-line models scored
10.17% Bezae, 7.43% Trinity, 10.51% BnF (letters vs raw reference, selected epoch);
repaired v2 600-line models scored **9.35% Bezae (4,194/44,852), 6.06% Trinity
(510/8,411), 12.17% BnF base-from-scratch (558/4,584) and **9.62% BnF
Bezae-transfer-init (441/4,584)**. The new BnF transfer-init repaired arm therefore
improved both validation (8.40%) and the v2 test-pair score over old v1 transfer
(10.51%). Extended-budget/12-epoch/three-seed experiments remain open.

### Verification and open plan items

- Python tests: **11 passed** (`test_score`, `test_transcriptions`, `test_alignment`);
  CLI tests: **815 passed, 5 skipped, 0 failed**; Layout tests: **166 passed, 14
  skipped, 0 failed**; Release CLI build 0 errors; `git diff --check` clean.
- Independent C++ v2 verification passed all 1,980 profile-page checks for three
  complete 495-page runs and the 132-check BnF image-only run.
- Open items from the active checklist: manual region/geometry reference set;
  Bezae grid/contrast guarded adoption incl. 96v/196v regression tests; BnF 7v
  single-column guard and one-region pages; Trinity slope/rectifier work; shared
  layout fallback/logging; human blinded visual pair audit; extended-budget/early-
  stop/three-seed training and decoder/spacing experiments; final shipping profile
  and fresh-leaf/unseen-witness confirmation.

---

## Third cycle — guarded layout recovery and source-bound guards (2026-12-17)

This cycle started from `5082532` with frozen v2 weights, correct v2 references,
and the revised manual 196v Greek-region control. The 70 validation sides were
used for evaluation only; test pages were not used to tune geometry, rules or
model choices. Source transcriptions and previous OCR/model/result packages
were left unchanged.

### What changed

- `BodyProfilePaperGrid.cs` now measures vertical ink-column occupancy across
  the body. Four paired columns (Greek beside Latin, as on Bezae 196v) restrict
  the paper grid to the first block's columns instead of tiling one rectangle
  across both scripts; two or three separated columns abstain with
  `parallel-writing-detected`. The core/anchor and horizontal crop bounds are
  restricted to the selected block, and `ProposePaperSupportedGrid` returns a
  logged reason (`supported-paper-grid`, `supported-paper-grid-primary-block`,
  `parallel-writing-detected`, or `no-supported-paper-grid`). Minimum stripe
  support is relaxed only for the narrowed active block.
- `ProjectionProfileLayout.cs` confirms a two-column gutter across five
  horizontal strips, requiring sustained ink on both sides and majority
  agreement of valley centers. Where the earlier whole-height center agrees
  within 4% of page width it is retained for continuity; otherwise the confirmed
  center is used. This splits BnF 3v/4r/22v into two ordered regions while
  keeping the short single-column 7v as one region (no false 21-band split).
- `LayoutContrast.cs` adds `HasSupportedPaperArea`, sampling the source frame to
  reject contrast amplification on mostly dark frames (lit-pixel fraction below
  0.35). `LayoutService` and segment OCR use this guard, keep the original layout
  on uncertainty, and tag contrast only when it was actually applied. Bezae 96v
  (lit fraction 0.216) keeps its original 10 boxes instead of amplification into
  33 rows on the fragment sliver.
- `GuardedLayoutChoice.cs` is the shared decision helper: try the source-guarded
  paper grid, accept the contrast candidate only when source paper support is
  present and the candidate adds at least 4 rows past the 0.85 active-row rule,
  and otherwise retain the original layout with a logged reason. It is wired
  into `LayoutService.Detect` (`--guarded-layout-recovery`), segment OCR
  (`image ocr --mode segment --guarded-layout-recovery`), `LocalSlopeManifest`
  (`image recover-sloped-body --paper-supported-grid` prints the reason), and
  `scripts/run_ocr.py --guarded-layout-recovery` (included in cache context).
- Added five Layout tests in `GuardedLayoutChoiceTests.cs` covering four-column
  primary-block restriction, two-block abstention, low-paper contrast guard,
  retained-original logging, and accepted contrast fallback. Source hashes are
  not mutated; all decisions use image geometry plus CLI flags only.

### Validation rerun from JPEGs (70 validation sides, v2 weights)

All page layouts were rebuilt from JPEGs with no saved boxes, folio rules,
expected row counts or passage text. Bezae/Trinity used
`--isolate-writing-area --guarded-layout-recovery`; BnF used
`--columns --normalize-layout-contrast`. OCR used the frozen v2 packages
(weights SHA-256: Bezae `d0ebc2e473e6e004af41c955712fb5085835bb36eedc8e1ab340e9542c088eca`,
BnF `522e3da4c7290bd3f836f9350a0dfd5f6ebc0ccd83dfb5ab3dbc3e43cac783de`, Trinity `d8d6c4c7b0ab1ac7e6c41712849de2c6a77d787736b2e6c262271dcc47ffccc8`).

| Validation (same 70 sides) | Full-text edits / 78,171 | Full-text CER | Letter edits / 64,473 | Letter CER | Better / tied / worse |
| --- | ---: | ---: | ---: | ---: | ---: |
| Frozen v2 raw, saved boxes | 18,947 | 24.24% | 12,054 | 18.70% | — |
| Guarded recovery from JPEGs | **16,678** | **21.34%** | **9,826** | **15.24%** | **18 / 52 / 0** |

Per witness (guarded minus raw edit counts): Bezae full text 17,128→14,859 and
letters 10,944→8,716 (58 sides); BnF 1,106→1,106 and 537→537 (6 sides unchanged);
Trinity 713→713 and 573→573 (6 sides unchanged). The new scores improve 18
Bezae sides and tie 40 Bezae + 6 BnF + 6 Trinity; no side worsened on either
profile. Page median/p90 improved from 21.89%/47.46% to 20.72%/32.92% full text
and 13.41%/42.31% to 13.12%/25.52% letters. Letter deletions/substitutions/insertions
were 5,252/3,806/768 versus 8,331/2,897/826 raw.

Decision counts: 15 paper-grid recoveries (14 normal + Bezae 196v primary block),
3 contrast fallbacks (Bezae 16v, 36v, 474v), 46 kept-original decisions
(including 96v low-paper guard), and 6 BnF projection-column pages. Representative
guarded effects:

| Side | Raw rows / letters | Guarded rows / letters | Result |
| --- | --- | --- | --- |
| Bezae 16v (contrast fallback) | 9 / 788 edits of 912 | 25 / 507 | full text 970→673 |
| Bezae 36v (contrast fallback) | 8 / 928 of 958 | 26 / 678 | full text 1,118→849 |
| Bezae 95v (paper grid) | 23 / 426 of 858 | 33 / 118 | full text 559→236 |
| Bezae 196v (first parallel block) | 31 / 306 of 276 | 33 / 39 | full text 357→69; region x 316–874 |
| Bezae 96v (low-paper reject) | 10 / 43 of 51 | 10 / 43 | full text 66→66; original retained |
| Bezae 476v / 175v | 26 / 366 and 29 / 197 | unchanged | missed-row cases remain open |

The guarded projection metrics are stored in
`results/v3/guarded-layout-validation.json`; independent verification is in
`results/v3/guarded-layout-validation-verification.json` (70 pages, 140 profile
checks against the C++ codepoint Levenshtein implementation, with .NET
`TextComparison`/`EditScript` and Python Myers assertions). CLI DLL SHA-256 for
the run was `13292db9e4f99464afc4a3e8689b3363456be6361d0039089ce9982fa710117a`;
reference SHA-256 was `0063e60d27bde70e6dd3a9373761fbf12e5fedd103a9be0c9c7a26b38e829ea7`.

### BnF projection diagnostics (training sides, not used for selection)

The BnF validation sides already split columns under the previous detector, so
training diagnostics verify the new strip-confirmed gutter on the collapsed
cases. Using the frozen v2 BnF package from JPEGs:

| Side | Old regions / rows | New regions / rows | Full text old→new | Letters old→new |
| --- | ---: | ---: | ---: | ---: |
| BnF 3v | 1 / 29 | 2 / 58 | 69.53% → 29.53% | 68.03% → 23.80% |
| BnF 4r | 1 / 28 | 2 / 57 | 70.42% → 28.03% | 67.65% → 22.87% |
| BnF 22v | 1 / 32 | 2 / 59 | 67.09% → 40.90% | 63.00% → 34.17% |
| BnF 7v | 1 / 10 | 1 / 10 | unchanged | unchanged |

On BnF 7v the image-only probe now matches the supplied-column count (one region,
10 rows) instead of 21 split rows; the source has 4 rows and the remaining faint
bleed-through/cleanup work is recorded in `PLAN.md`. The diagnostics are saved in
`results/v3/guarded-layout-bnf-diagnostics.json`.

### Rejected and remaining trials

- The earlier box-count contrast selector accepted Bezae 96v (10→33 rows on a
  two-row fragment) and worsened the page; the source-paper guard now rejects
  contrast on that mostly dark frame and keeps the original 10 boxes. The
  earlier unguarded paper grid on Bezae 196v also extended over both Greek and
  Latin and raised letter edits from 306 to 360; the parallel-block guard now
  restricts to the first paired block and gives 39 edits over 276 letters.
- An offline contrast-only sweep over all 64 Bezae/Trinity validation sides
  (v2 weights, `work/ocr/contrast-v2-validation`) confirmed that low-paper and
  row-gain heuristics are necessary: contrast helps many pages with more rows
  but also adds spurious bands on several Trinity sides and loses rows on others.
  It was not adopted broadly; only the guarded source-supported rule above is
  shipped, and the remaining full-text gap (1,044 edits) / letter gap (156 edits)
  to the ≤20% / ≤15% milestone stays open.
- Bezae 476v and 175v still have row deficits, stained 16v/36v remain high-error
  even after recovery, Trinity slope rectification and 7v bleed-through row
  cleanup, human pair audit, extended-budget/three-seed training, spacing
  packaging and fresh-leaf confirmation remain open plan items.

### Verification and reproduction commands

Run from `data/training.data` (unless noted). Local review scripts and receipts
are under ignored `work/plan-review-guarded-20261217/`; the layout/OCR outputs
are under `work/ocr/guarded-v2-validation/` and `work/layouts/guarded-v2-validation/`.

```sh
# from repository root
dotnet build src/LeviathanText.Cli/LeviathanText.Cli.csproj -c Release --no-restore
python3 -B -m unittest discover -s data/training.data/scripts -p 'test_*.py'
dotnet test tests/LeviathanText.Layout.Tests/LeviathanText.Layout.Tests.csproj -c Release --no-restore
dotnet test tests/LeviathanText.Cli.Tests/LeviathanText.Cli.Tests.csproj -c Release --no-restore
# from data/training.data (local evidence scripts)
python3 work/plan-review-guarded-20261217/run_validation.py
python3 work/plan-review-guarded-20261217/score_validation.py
python3 work/plan-review-guarded-20261217/verify_independent.py
python3 work/plan-review-guarded-20261217/run_bnf_diagnostics.py
```

Final checks: Python **11 passed**; Layout **171 passed, 14 skipped, 0 failed**;
CLI **815 passed, 5 skipped, 0 failed**; independent C++ verification passed all
140 profile-page checks for the 70-page validation rerun; `git diff --check` clean.

---

## Fourth cycle — confidence-selected guarded OCR candidates (2026-12-17)

Starting from `a0b61f8`, the next step was to recover the remaining missing and
fused rows without using test labels, folio IDs or expected row counts. The
70 validation sides were used to evaluate and freeze the selection rule; the
71 test sides were run once afterwards and were not used to change code, rules
or thresholds.

### What changed

- `BodyProfilePaperGrid.cs` now ignores narrow marginal columns whose width is
  below 20% of the widest detected column when deciding whether writing is
  parallel. This fixes the false parallel-writing rejection on Bezae 16v (two
  runs of width 32 and 397 px) while keeping the four-column 196v primary-block
  restriction and abstaining on genuinely comparable parallel blocks.
- `image recover-sloped-body --paper-supported-grid --normalize-layout-contrast`
  was added. It applies the paper-grid proposal to the source contrast preview
  while still writing geometry/slopes bound to the original image checksum.
  On the contrast layouts this recovered many missed/fused rows: Bezae 16v
  25→36 rows, 36v 26→34 rows, and also improved 194v (28→33 rows). The option
  rejects being used without `--paper-supported-grid`.
- `image ocr --mode segment --guarded-layout-recovery` is now a self-contained
  guarded page workflow from a JPEG. It builds candidates from the shared
  Layout guards: the guarded primary layout, the paper-supported contrast
  layout, and a paper-grid recovery on the contrast preview. It runs the loaded
  model on each candidate and logs a `recoverySelection` receipt. Selection is
  deterministic and uses only model output and geometry:
  - skip alternates when the primary reason is a restricted parallel block or
    when the primary mean grapheme confidence is ≥0.95;
  - otherwise replace the primary only when the candidate's summed raw grapheme
    confidence exceeds the current winner by ≥7% of the primary confidence sum.
  No transcriptions, reference row counts, folio IDs or test labels enter the
  decision.
- `scripts/run_ocr.py --guarded-segment-ocr` exposes that JPEG workflow and
  records its cache context. Added a CLI test for the selection receipt and a
  Layout test for the narrow marginal-fragment case. Existing non-guarded OCR
  output shapes remain unchanged.

### Validation results (70 sides, frozen v2 weights, built from JPEGs)

| Validation output | Full-text edits / 78,171 | Full-text CER | Letter edits / 64,473 | Letter CER | Better / tied / worse vs raw v2 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Frozen v2 raw, saved boxes | 18,947 | 24.24% | 12,054 | 18.70% | — |
| Guarded geometry only (third cycle) | 16,678 | 21.34% | 9,826 | 15.24% | 18 / 52 / 0 |
| **Guarded candidates by raw-model confidence** | **15,325** | **19.60%** | **8,500** | **13.18%** | **33 / 37 / 0** |

This reaches both pooled validation targets (≤20% full text, ≤15% Greek
letters). Against the previous guarded run, full text improved on 22 sides and
tied 48 (no losses); letters improved on 23 and tied 47 (no losses). Against raw
v2, letters improved on 34 and tied 36. Per witness: Bezae full text 24.96→22.71%
and letters 17.71→15.06% (58 sides); BnF unchanged 17.63%/10.57% (6 sides);
Trinity unchanged full text 5.76→5.68% and letters 5.63→5.42% (6 sides). Median/p90
improved from 20.72/32.92% to 18.23/32.20% full text and 13.12/25.52% to
10.84/25.28% letters.

Selection counts: 41 kept the guarded primary, 20 chose the contrast layout,
3 chose contrast-grid recovery (Bezae 16v, 36v, 194v), and 6 BnF pages used
projection columns. Representative effects: Bezae 16v letter edits 507→393 and
full text 673→548 over 36 rows; 36v letters 678→580 and full text 849→747 over
34 rows; 175v letters 197→107 and full text 302→202; 194v letters 176→112 and
full text 272→219; 15v letters 136→48 and full text 251→159; 196v kept the
restricted Greek primary block (39/276 letters, 69 full text); 96v kept the
original 10 boxes under the low-paper guard. Bezae 476v remains at 26 rows and
366 letter edits, and stained 16v/36v remain the largest residual error pages.

### Frozen test regression (71 sides, run once after freezing)

The same frozen recipe was run on the 71 test sides without changing thresholds
or code. Test full text fell from 23.16% (18,891/81,560) to **20.31%**
(16,565/81,560) and Greek letters from 17.66% (11,875/67,256) to **14.05%**
(9,447/67,256). Bezae test improved 24.53→20.96% full text and 17.99→13.49%
letters; BnF was unchanged; Trinity improved 18.57→17.81% and 18.96→18.00%.
There were 29 better, 40 tied and 2 worse test sides versus raw v2 fixed
layouts (Bezae 197r and 297v both kept the primary layout and worsened:
197r 173→229 full / 149→186 letters; 297v 217→242 / 116→124). These are
recorded as regressions rather than tuned away. Selection counts: 45 primary,
19 contrast, 1 contrast-grid, 6 BnF projection columns.

### Rejected trials and remaining work

- A trial that dropped dark-border rows after OCR improved contrast pages by a
  small pooled amount (letters 9,901→9,876 on 64 sides) but could remove lines
  that accidentally matched reference letters; e.g. Bezae 16v worsened 507→514
  letters and 673→679 full text. It was not adopted.
- Unthresholded summed-confidence selection picked contrast on Bezae 196v
  because confident Latin glyphs increased the confidence sum (the target
  Greek region is the primary block) and on high-confidence Trinity pages where
  contrast boxes included scan border/neighbor material. The primary-block skip,
  ≥0.95 mean-confidence skip and 7% gain threshold removed those regressions:
  without the gain threshold there were 8 worse validation pages; with it zero
  validation pages worsened versus the previous guarded run.
- Still open: Bezae 476v/175v residual row deficits (175v now uses contrast
  recovery), stained 16v/36v image quality, Trinity slope rectification and
  damaged development leaves, BnF 7v bleed-through row cleanup, human blinded
  pair audit, extended-budget/three-seed training, spacing packaging and
  fresh-leaf/unseen-witness confirmation.

### Verification, hashes and reproduction

```sh
# from repository root
dotnet build src/LeviathanText.Cli/LeviathanText.Cli.csproj -c Release --no-restore
python3 -B -m unittest discover -s data/training.data/scripts -p 'test_*.py'
dotnet test tests/LeviathanText.Layout.Tests/LeviathanText.Layout.Tests.csproj -c Release --no-restore
dotnet test tests/LeviathanText.Cli.Tests/LeviathanText.Cli.Tests.csproj -c Release --no-restore
# from data/training.data (local evidence scripts)
python3 work/plan-review-v4-20261217/run_validation.py
python3 work/plan-review-v4-20261217/score_validation.py
python3 work/plan-review-v4-20261217/verify_independent.py
python3 work/plan-review-v4-20261217/run_test.py
python3 work/plan-review-v4-20261217/score_test.py
```

Results and independent verification are stored in
`results/v4/guarded-confidence-validation.json`,
`results/v4/guarded-confidence-validation-verification.json`,
`results/v4/guarded-confidence-test.json` and
`results/v4/guarded-confidence-test-verification.json`. Independent verification
passed 140 profile-page checks on validation and 142 on test using the C++
codepoint Levenshtein implementation, with .NET `TextComparison`/`EditScript`
Audit and Python Myers assertions. Run hashes: CLI DLL
`9c1e58d8b113ac225705f9dda1e63bebb5b0666aca480441653491b76a39fa4e`,
references `0063e60d27bde70e6dd3a9373761fbf12e5fedd103a9be0c9c7a26b38e829ea7`,
Bezae weights `d0ebc2e473e6e004af41c955712fb5085835bb36eedc8e1ab340e9542c088eca`,
BnF weights `522e3da4c7290bd3f836f9350a0dfd5f6ebc0ccd83dfb5ab3dbc3e43cac783de`,
Trinity weights `d8d6c4c7b0ab1ac7e6c41712849de2c6a77d787736b2e6c262271dcc47ffccc8`.
Final tests: Python **11 passed**; Layout **172 passed, 14 skipped, 0 failed**;
CLI **816 passed, 5 skipped, 0 failed**; `git diff --check` clean.

---

## Fifth cycle — Reproducible guarded project workflow, foreground guard and versioned models (2026-12-19)

Starting from `5dc5b0c`, this local CPU-only cycle implemented the four workflow
items in the 19 December review, added a source-bound foreground row guard, and
verified the versioned v2 packages and the two training-only spacing models.
The v1 packages and all previous v4 evidence remain available for rollback.

### What changed

- **Versioned models and recipes.** `models/versions.json` is the authoritative
  manifest for v1 and v2 package descriptors, receipt hashes and model IDs,
  including the two optional spacing models. `models/v2/{bezae,bnf_grec17,
  trinity_o424}-adapted/` stores the evaluated v2 descriptors/receipts while
  `models/{witness}-adapted/` remains v1. Adapted ONNX weights stay ignored by
  Git and are bound by `weightsSha256`. `models/word-spacing/{bezae,bnf_grec17}
  -v2.json` holds the training-only logistic models consumed by
  `image edition-draft --local-word-division`; Trinity uses its original
  spacing. `scripts/fit_spacing_model.py` refits both files byte-for-byte from
  training-leaf rows only (no validation/test text, lexicon or passage lookup):
  Bezae `3908d29a59173a08486c14c595a25d2a309ca226215eeff1f9f358d0e2e31f51`
  and BnF `7fc7d7e2e7471bdb6acf94284fed0d83f029ea3d11c1a1cd12e541be64bb680c`.
  `scripts/test_models.py` verifies the manifest/descriptors/receipts/models.
- **Shared guarded OCR in the project path.** `GuardedPageOcr` now owns the
  candidate construction and deterministic raw-grapheme-confidence comparison
  used by CLI segment OCR. `RecognitionPipeline.Options.GuardedLayoutRecovery`
  and the opt-in `recognize surface` / `recognize project --guarded-layout-recovery`
  path compare `guarded-primary`, `original`, `contrast` and contrast-grid
  candidates on fresh single-column surfaces, persist chosen geometry and L0
  readings together, and log the receipt. Multi-region column layouts (BnF
  project columns), manual layouts and surfaces with existing edits preserve
  their geometry and route unchanged.
- **Original layout candidate.** Whenever a paper-grid or contrast fallback
  becomes the primary candidate, the original baseline layout is retained as an
  additional confidence candidate. On the regression checks this improved
  Bezae 197r from 34 to 13 selected boxes: full text 229→**159** edits and
  Greek letters 186→**141** (raw v2 fixed layout 173/149), removing the
  previous v4 regression. Bezae 297v stayed at 36 boxes and 242/1,135 full-text
  and 124/945 letter edits against raw v2 217/116; it remains the only reused
  test-side regression versus raw fixed layouts and is recorded, not tuned.
- **Foreground row guard.** `ForegroundRowSupport.cs` measures strong ink in
  paper-supported rows. It rejects consecutive weak rows below 0.42× the
  page's top-quartile strong-ink reference and tiny border rows below 0.22×
  median height, skips low-paper frames (96v), and preserves isolated titles
  and single rows. `ExtendPaperGrid` also requires sustained foreground ink
  before appending a candidate row in a blank field. The guard is used by
  `GuardedLayoutChoice`, segment candidate construction and projection/guarded
  `LayoutService` paths.
- **Word-division reproducibility.** `scripts/verify_spacing_workflow.py`
  reproduces the edition-draft workflow over raw OCR JSON and verifies source
  and model hashes, row order/geometry, non-space equality, and reconstructed
  draft text from the recorded scalar insertion/removal offsets. Re-running it
  on the v4 validation raw files reproduced **15,325 raw** and **11,519 draft**
  edits over **78,171** scalars exactly (Bezae 13,516→10,025; BnF 1,106→791;
  Trinity unchanged 703), with 4,000 added and 1,155 removed spaces. Current
  v5 validation raw/draft totals are **15,319 / 11,513** edits.

### Validation results (70 sides, frozen v2 weights, CPU)

| Validation output | Full-text edits / 78,171 | Full-text CER | Letter edits / 64,473 | Letter CER |
| --- | ---: | ---: | ---: | ---: |
| v4 guarded-confidence control | 15,325 | 19.604% | 8,500 | 13.184% |
| **v5 guarded + foreground/original guards** | **15,319** | **19.597%** | **8,497** | **13.179%** |
| v5 opt-in local spacing draft | 11,513 | 14.728% | 8,497 | 13.179% |

Per witness (v5 raw / draft): Bezae 58 sides 13,516/59,526 = 22.706% full,
7,411/49,213 = 15.059% letters, draft 10,025/59,526 = 16.841%; BnF 6 sides
1,105/6,273 = 17.615% full, 537/5,079 = 10.573% letters, draft 790/6,273 =
12.594%; Trinity 6 sides 698/12,372 = 5.642% full, 549/10,181 = 5.392%
letters, draft unchanged 698/12,372. Against v4: full text 2 better, 68 tied,
0 worse; letters 1 better, 69 tied, 0 worse. Improvements: BnF 16r 109→108
full; Trinity f016v 181→176 full and 139→136 letters. `96v` and `196v`
controls were unchanged (same geometry and scores).

### Frozen reused test regression (71 sides, run once after validation freeze)

Full text fell from v4 16,565/81,560 = 20.310% to **16,103/81,560 = 19.744%**;
Greek letters from 9,447/67,256 = 14.046% to **9,109/67,256 = 13.544%**. The
optional local spacing draft reached **12,201/81,560 = 14.960%** full text.
Against v4: full text 6 better, 65 tied, 0 worse; letters 3 better, 68 tied,
0 worse. Against raw v2 fixed layouts: 31 better, 39 tied and 1 worse (Bezae
297v). Per witness: Bezae 59 sides 12,999/62,386 = 20.836% full, 6,927/51,674 =
13.405% letters, draft 9,406/62,386 = 15.077%; BnF 6 sides 1,195/6,279 =
19.032% full, 578/5,041 = 11.466% letters, draft 886/6,279 = 14.111%;
Trinity 6 sides 1,909/12,895 = 14.804% full, 1,604/10,541 = 15.217% letters,
draft unchanged.

### Training-side controls and remaining work

- **Trinity f027v:** 27→**8** boxes, full-text edits 356→**171**/643
  (55.4%→26.6%), letter edits 215→**134**/520 (41.3%→25.8%).
- **BnF Grec 17 7v:** 10→**5** boxes, full-text edits 40→**27**/60
  (66.7%→45.0%), letter edits 27→**19**/50 (54.0%→38.0%).
- **Bezae 197r:** 34→**13** boxes, full-text edits 229→**159**/109 and
  letters 186→**141**/88.
- **Bezae 297v:** unchanged 36 boxes, full-text 242/1,135 and letters 124/945.
- **Bezae 96v / 196v controls:** unchanged 10/33 boxes and 66/43 and 69/39
  full/letter edits.

Not yet done: explicit manual target-block/baseline/reading-order marks and an
ambiguous-region review queue; local repairs for Bezae 476v/56v and Trinity
slope/stain controls; versioned 298v/299r exception list; recomputing all 354
training sides with leave-leaf recognition, CTC cut review and rebuilt pair
audits; larger adaptation fits; blinded human pair audit; and confirmation on
fresh physical leaves or an unseen witness. The 297v raw-layout regression
remains open with the surplus rows.

### Verification, hashes and reproduction

Run from the repository root unless noted:

```sh
dotnet build src/LeviathanText.Cli/LeviathanText.Cli.csproj -c Release --no-restore
python3 -B -m unittest discover -s data/training.data/scripts -p 'test_*.py'
dotnet test tests/LeviathanText.Layout.Tests/LeviathanText.Layout.Tests.csproj -c Release --no-restore
dotnet test tests/LeviathanText.Application.Tests/LeviathanText.Application.Tests.csproj -c Release --no-restore
dotnet test tests/LeviathanText.Cli.Tests/LeviathanText.Cli.Tests.csproj -c Release --no-restore
# from data/training.data
python3 -B work/plan-review-v5/run_validation.py
python3 -B work/plan-review-v5/score_validation.py
python3 -B work/plan-review-v5/verify_independent.py
python3 -B work/plan-review-v5/run_test.py
python3 -B work/plan-review-v5/score_test.py
python3 -B work/plan-review-v5/verify_independent_test.py
python3 -B scripts/verify_spacing_workflow.py --raw-root work/ocr/guarded-v2-validation-selection --output-root work/plan-review-v5/word-draft --result results/v5/word-division-v4-reproduction.json
python3 -B scripts/verify_spacing_workflow.py --raw-root work/ocr/guarded-v5-validation-selection --output-root work/plan-review-v5/word-draft-current --result results/v5/word-division-validation.json
python3 -B scripts/verify_spacing_workflow.py --raw-root work/ocr/guarded-v5-test-selection --output-root work/plan-review-v5/word-draft-test --result results/v5/word-division-test.json --split test
python3 -B scripts/fit_spacing_model.py --witness bezae --out work/plan-review-v5/fit/bezae-spacing.json
python3 -B scripts/fit_spacing_model.py --witness bnf_grec17 --out work/plan-review-v5/fit/bnf_grec17-spacing.json
```

Final checks: the Release CLI DLL SHA-256 is
`d720dcb1c7df52e8beed120e3d266d966e227182e3ba6a215fbc1308c8bb6b88`;
corrected references are
`0063e60d27bde70e6dd3a9373761fbf12e5fedd103a9be0c9c7a26b38e829ea7`;
v2 weights are Bezae `d0ebc2e473e6e004af41c955712fb5085835bb36eedc8e1ab340e9542c088eca`,
BnF `522e3da4c7290bd3f836f9350a0dfd5f6ebc0ccd83dfb5ab3dbc3e43cac783de`,
Trinity `d8d6c4c7b0ab1ac7e6c41712849de2c6a77d787736b2e6c262271dcc47ffccc8`.
Python **13 passed**; Layout **174 passed, 14 skipped**; Application **1031
passed, 3 skipped**; CLI **818 passed, 5 skipped** (an initial parallel
combined run saw two `VlmCancellationProcessTests` timeouts under CPU
contention; the isolated rerun passed all 823). Independent C++ Levenshtein
verification matched all 140 validation and 142 test profile-page checks, and
Python Myers/Audit checks agreed. `git diff --check` is clean.

Artifacts: `results/v5/guarded-confidence-validation.json` (+ verification),
`results/v5/guarded-confidence-test.json` (+ verification),
`results/v5/word-division-v4-reproduction.json`,
`results/v5/word-division-validation.json`,
`results/v5/word-division-test.json` and
`results/v5/spacing-fit-reproduction.json`. Local outputs, layout/OCR cache
records, fit logs and targeted control outputs remain under ignored
`work/plan-review-v5/`.

---

## Sixth cycle — Local repairs, source exceptions, rebuilt pairs and leave-target-leaf checks (2026-12-19)

This follow-up cycle started from the fifth-cycle commit and worked through the
locally feasible checklist milestones on CPU. Supplied transcription files and
images stayed read-only; v1/v2 packages and v4/v5 results remained intact.

### Source exception list and editorial audit

- Added [sources/transcription-exceptions-v1.json](sources/transcription-exceptions-v1.json),
  bound to `sources/transcriptions-v2.json` SHA-256
  `0063e60d27bde70e6dd3a9373761fbf12e5fedd103a9be0c9c7a26b38e829ea7`.
  It records Bezae canvas `298v` (canvas 577, resource `…00250.jp2`) and canvas
  `299r` (canvas 578, resource `…00251.jp2`) with source offsets
  `319838–321017` and `321017–322194`, image hashes, 33 source lines each,
  and the exact 924-letter normalized Greek duplication. `299r` is excluded
  from positive Greek pairs and adaptation tensors until manually verified,
  while diplomatic page scoring remains unchanged.
- `scripts/prepare_dataset.py` now loads and enforces the exception list before
  alignment and skips excluded pages during geometry/tensor export. The rebuilt
  run records `299r` as `excluded_source_exception` with 33 rejected
  `source-exception` reference rows. New `scripts/test_exceptions.py` checks the
  file, offsets, canvas IDs, normalization, dataset exclusion and editorial
  audit invariants.
- `scripts/audit_editorial.py` generated
  [results/v6/editorial-review.json](results/v6/editorial-review.json):
  16,837 source rows, 0 visible-label mismatches, editorial markers on 77 Bezae
  / 125 BnF / 206 Trinity rows, 55/110/201 restoration rows, 31 Bezae `OM`
  tokens, one Bezae unmatched brace, and one Bezae / two Trinity long rows.
  Flagged lines are listed with source offsets, raw and cleaned text; raw
  references stay separate from cleaned visible training labels.

### Local layout repairs and controls

- Added source-bound row-gap repair (`BodyProfileRowGaps.cs`,
  `row-gap-repair-v1`): gaps larger than 1.75× the local median pitch are filled
  at the expected pitch only when every inserted band carries sustained
  foreground ink (`>=0.42×` top-quartile reference); low-paper frames and blank
  gaps are unchanged. Added `sloped-body-recovery-v1` candidate application and
  wired `gap-repair`/`sloped-body` as confidence candidates with a 4% repair gain
  threshold; general challengers keep the 7% threshold.
- **Bezae 476v:** 26→33 boxes; full text 486→**439**/1024, letters 366→**325**/865.
- **Bezae 56v:** 29→33 boxes; full text 437→**404**/1098, letters 294→**266**/909.
- **Trinity f027r:** 25→27 boxes; full text 431→**268**/2079, letters 351→**213**/1700.
- **Trinity f002r / f025r** sloping development leaves: 28 / 27 sloped-body rows,
  full/letter edits 161/136 of 1,814/1,500 and 274/232 of 2,203/1,791.
- Row-alignment checks on all five repaired pages show 0 lost reference rows,
  0 fused/split rows, 0 merged rows, 0 duplicate boxes, 0 clipped boxes and
  0 out-of-scope rows. Details and hashes are in
  [results/v6/local-repairs.json](results/v6/local-repairs.json).
- **Stain controls:** feeding contrast-preview crops to OCR improved stained
  36v (747→678 full / 580→514 letters) but worsened 16v (548→585 / 393→433)
  and every matched clean control (114v, 135v, 155v, 156v, 174v, 195v); it
  remains experimental and is not in the frozen path.
- Targeted repeats after freezing: Trinity f027v 27→8 boxes and 215→134 letter
  edits; BnF 7v 10→5 boxes and 27→19 letter edits; controls 96v/196v unchanged.

### Final guarded OCR validation and reused test regression

| Split | Pages | Full-text edits / scalars | Full text CER | Letter edits / scalars | Letter CER | Opt-in spacing draft |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Validation | 70 | 15,239 / 78,171 | **19.494%** | 8,428 / 64,473 | **13.072%** | 11,425 = **14.616%** |
| Reused test | 71 | 15,442 / 81,560 | **18.933%** | 8,505 / 67,256 | **12.646%** | 11,493 = **14.091%** |

Against fifth-cycle v5: validation improved 2 full-text and 2 letter sides with
68 ties and 0 worse (Bezae 56v and 476v); test improved 3 full-text and 3 letter
sides with 67 ties and 1 worse (Bezae 39v worsened by 2 full-text and 4 letter
edits under gap-repair). Against raw v2 fixed layouts test is 32 better, 38
tied and 1 worse. Per-validation-witness v8: Bezae 13,436/59,526 = 22.572% full
and 7,342/49,213 = 14.919% letters; BnF 1,105/6,273 = 17.615% and
537/5,079 = 10.573%; Trinity 698/12,372 = 5.642% and 549/10,181 = 5.392%.
Independent verification passed 140 validation and 142 test profile-page
checks. Receipts and per-row hashes are
[results/v6/validation.json](results/v6/validation.json) and
[results/v6/test.json](results/v6/test.json), with corresponding verification
files and word-division receipts.

### Rebuilt 354 training-side pairs with leave-target-leaf recognizers

- First ran the stock model directly on all 354 training sides; that produced
  poor Bezae/BnF alignment (only 6,701 pairs and 2,623 `low-cost` rejections) and
  was rejected rather than used. The accepted rebuild is
  `guarded-v8-training-transfer`, using BnF v2 transferred to Bezae, Bezae v2
  transferred to BnF and stock NOMIKOS on Trinity: no target leaf was seen by
  its OCR model **as a pair-building target**. That per-leaf property is not
  independence of the training histories: the BnF v2 initializer is the Bezae
  v2 epoch-3 checkpoint (`008fb9a12fa9…`, verified in
  `models/v2/bnf_grec17-adapted/training-receipt.json`), and its 600 training
  lines came from 243 of the 280 Bezae training leaves later aligned by BnF
  v2 — 7,681 of the 8,775 rebuilt Bezae pairs. This is reuse within the
  training split; the validation and test leaves are disjoint from those
  fits. See PLAN §1.3 and §1.4 for the stock-teacher control and disjoint-fold
  rebuild required before calling these alignments independent.
- Accepted **11,304** training pairs versus 10,010 in dataset-v2: Bezae 8,775
  (from 7,676), BnF 1,406 (from 1,274), Trinity 1,123 (from 1,060). All eight
  previously zero-pair training pages now yield pairs (Bezae 102v 28, 104v 30,
  160v 32, 162v 31; BnF 22v 32, 3v 39, 4r 46; Trinity f027v 6). BnF 5r/5v
  remain explicitly quarantined for column mismatch; 299r is excluded.
- All 11,304 selected records have unique IDs, in-frame geometry, correct
  padded tensor capacity and SHA-256-verified tensor files matching manifest
  order/box bindings (`results/v6/training-pairs.json`). Deterministic
  stratified review samples (100 accepted + up to 100 rejected per manuscript)
  are prepared under `work/review-v6/` with summary in
  `results/v6/pair-audit-summary.json`; blinded human adjudication is still
  pending.

### 600-line, three-epoch old-versus-rebuilt comparisons

Validation crops were held fixed on old dataset-v2 validation records while
training used each dataset at the same 600-line, three-epoch, seed/lr/weight
decay budget (`results/v6/adaptation-comparisons.json`):

| Run | Old validation letters edits | Rebuilt validation letters edits | Result |
| --- | ---: | ---: | --- |
| Bezae base | 810 / 6,574 = 12.321% | **793 / 6,574 = 12.063%** | −17 edits (−0.259 pts) |
| BnF base | 427 / 3,915 = 10.907% | 449 / 3,915 = 11.469% | +22 edits, worse |
| BnF Bezae-init transfer | 329 / 3,915 = 8.404% | 353 (old init) / 369 (new init) | worse |
| Trinity | 432 / 9,772 = 4.421% | 458 / 9,772 = 4.687% | +26 edits, worse |
| Bezae 2,000 lines | 567 / 6,574 = 8.625% | 590 / 6,574 = 8.975% | +23 edits, worse |

Only Bezae at 600 lines improved slightly, and its 2,000-line rebuilt run was
worse (590 vs 567); BnF base/transfer and Trinity were worse at 600 lines. The
frozen v2 packages remain unchanged and the stop rule was applied after these
validation checks. As a whole-page check on the 58 Bezae validation sides,
exporting the Bezae 600-line rebuilt checkpoint to a fresh ONNX package and
rerunning the frozen guarded workflow lowered full text from v2's
13,436/59,526 = 22.572% to 12,492/59,526 = **20.987%** and letters from
7,342/49,213 = 14.919% to 6,577/49,213 = **13.364%** (34/0/24 and 41/0/17
better/tied/worse pages;
[results/v6/bezae-rebuilt600-validation.json](results/v6/bezae-rebuilt600-validation.json)).
On the 59 reused Bezae test sides that checkpoint reached 12,084/62,386 =
**19.37%** full text and 6,183/51,674 = **11.97%** letters versus v2's
12,643/62,386 = 20.27% and 6,602/51,674 = 12.78% (34/0/25 and 30/4/25
better/tied/worse).

A three-seed repeat (`results/v6/bezae-3seed-evaluation.json`, seeds
20261217–19, same budget) showed the rebuilt training pairs were slightly worse
on the 250-line validation subset pooled (2,421/19,639 = 12.328% vs
2,333/19,639 = 11.879%; old won 2/3 seeds), but the whole-page Bezae evaluation
improved in all three seeds: validation pooled **21.458%** full /
**13.662%** letters (v2 22.572%/14.919%) and reused test **19.614%** full /
**11.970%** letters (v2 20.266%/12.776%). The seed-20261217 package is
versioned as an experimental Bezae v3 candidate under
`models/v3/bezae-adapted/` with its descriptor/receipt checksum; combining it
with the unchanged v2 BnF/Trinity packages gives full-page validation
**14,295/78,171 = 18.287%** raw, **7,663/64,473 = 11.885%** letters and
**10,553 = 13.500%** spacing draft, and reused test **14,883/81,560 = 18.248%**
raw, **8,086/67,256 = 12.023%** letters and **11,044 = 13.541%** draft
(`results/v6/v3-validation.json`, `results/v6/v3-test.json`). This candidate
is not yet switched on in the default evaluation path pending fresh-leaf
confirmation; all-pair, trigram and unseen-witness checks remain open.

### Remaining fused-crop CTC cut review

For the 99 tall OCR boxes (`>=1.5×` page median height) that the rebuilt
alignment could only match to two reference rows (`split`), two ink-valley cuts
inside the central 25–75% band were generated and OCR-decoded with the same
leave-target-leaf packages used for pair building. Across 71 pages, 198 cut
alternatives were scored against both known reference rows; cuts improved the
combined normalized text distance on **97/99** candidates (Bezae 55/56, BnF
6/7, Trinity 36/36), with mean original cost 0.83/0.80/0.75 falling to
best-cut 0.28/0.47/0.36. The full per-candidate evidence, cut coordinates,
CTC readings and hashes are in
[results/v6/fused-cut-review.json](results/v6/fused-cut-review.json); 99
contact sheets showing original, alternative cuts and neighboring rows are
under `work/plan-review-v6/fused-cut-sheets/`. These are review proposals and
were not automatically added to the training set; human approval/export
remains open.

### Continuous-letter targets and train-only trigram decoding

- **Continuous-letter targets:** Training Bezae with spaces stripped from the
  rebuilt 600-line targets (same 3 epochs/seed budget) produced a validation
  letters score of 788/6,574 vs 793/6,574 for the visible-target seed-20261217
  checkpoint, but whole-page raw text lost spacing badly: validation 15,263/59,526
  = 25.64% full, 6,778/49,213 = 13.77% letters; test 15,149/62,386 = 24.28%
  full, 6,328/51,674 = 12.25% letters. Applying the local Bezae spacing draft
  recovered space CER but remained worse than visible-target v3 on both splits
  (combined validation raw 17,066 / draft **10,751** vs v3 14,295 / 10,553;
  letters 7,864 vs 7,663; test raw 17,948 / draft 11,183 vs v3 14,883 / 11,044).
  Visible-target v3 therefore remains the selected Bezae candidate.
- **Train-only trigram decoding:** A character trigram model fitted only on the
  8,775 rebuilt Bezae training labels (no validation/test text; 260-character
  vocabulary) was used to rescore a beam CTC decoder (beam 6, top-5 tokens) on
  the fixed 250-line validation subset. A weight sweep selected **0.10**:
  greedy letters 793/6,574 = 12.063% improved to **771/6,574 = 11.728%** and
  full text 1,552/7,674 = 20.224% to **1,486/7,674 = 19.364%**, with
  28/212/10 better/tied/worse lines (higher weights 0.5–0.75 worsened both
  metrics). Applying the same weight to whole-page tensor decoding of the
  Bezae v3 crops improved validation greedy full text 12,513→**12,327**/59,526
  (21.021%→20.708%; 36/7/15 pages) and letters 6,594→**6,561**/49,213
  (13.399%→13.332%; 29/10/19), and on the reused test pages full text
  12,102→**11,933**/62,386 (19.399%→19.127%; 44/5/10) and letters
  6,195→**6,121**/51,674 (11.989%→11.845%; 39/9/11). This is a separate
  diagnostic and is not yet applied to the default CLI output.
  Evidence: [results/v6/trigram-decoding.json](results/v6/trigram-decoding.json),
  `results/v6/trigram-wholepage-validation.json` and
  `results/v6/trigram-wholepage-test.json`.

### Verification, hashes and remaining open work

Final CLI DLL SHA-256 is
`a5853b1963199edfa0a5c2be7ea9d1e7c5c503df1ff8568afdcaa3eca65c3754`; reference
SHA-256 is `0063e60d27bde70e6dd3a9373761fbf12e5fedd103a9be0c9c7a26b38e829ea7`.
Python **16 passed**; Layout **175 passed, 14 skipped**; Application **1,031
passed, 3 skipped**; CLI **818 passed, 5 skipped** (isolated rerun; concurrent
runs produced two timing-sensitive VlmCancellation process failures). Independent
C++ Levenshtein verification matched all 140 validation and 142 test checks.

Still open: manual target-block/baseline/reading-order marks and ambiguity
review UI; human approval/export of the fused-cut proposals; all-pair and
all-witness finalist checks; blinded human pair audit; fresh-leaf/unseen-witness
confirmation (no new leaves exist locally). Local scripts/logs/receipts are under ignored
`work/plan-review-v6/` and new code/tests are tracked.

## Seventh cycle — source-bound human review workflows (2026-12-20)

### Confidence export and an equal-time intervention queue

Implemented the next high-value review item without using reference text to
rank or propose tasks. `image ocr --format json --include-confidence` exports
each line's mean known grapheme confidence and count; absent confidence stays
explicitly `null`/0. This works for line, segment, PAGE and ALTO input. Without
the flag, the previous JSON and text contracts are unchanged.

The new training-only run, `review-v7-training-confidence`, completed all
**354 sides with zero failures**: 280 Bezae, 32 BnF and 42 Trinity. It used the
same leave-target-leaf packages and geometry policies as
`guarded-v8-training-transfer` (BnF v2→Bezae, Bezae v2→BnF, stock→Trinity).
[The verification receipt](results/v7/confidence-export-verification.json)
checks the complete selected page set, image/model bindings and every ordered
line box and reading: **all 12,028 readings and boxes are identical**. It also
supports stock-model package bindings stored in legacy per-page run receipts,
instead of mistaking two absent adaptation metadata objects for verification.

- **Confidence:** 11,939 lines have a known mean; 89 explicitly have no
  confidence. There are 90 blank OCR lines, one of which has known confidence.
- **Queue:** 12,194 tasks: the 12,028 line regions plus 166 geometry-only
  interior-gap proposals (135 Bezae, 28 BnF, 3 Trinity). No proposal asserts
  that the gap contains a missing row.
- **Control:** the frozen seed `20261220-review-v1` allocates disjoint physical
  leaves within each witness. Rectos, versos and supplements cannot cross
  arms. Arm A has 6,016 tasks on 158 leaves; arm B has 6,178 on 159. Both use
  the same witness round-robin schedule, with confidence ranked within
  witness. Each arm has a 600-second active wall-time budget.
- **Reviewer:** the standalone offline HTML shows the original scan, target
  and neighboring context, hides strategy/confidence, requires explicit
  verification for accepted decisions, and exports a source-bound receipt.
  Time includes navigation and unfinished work; hidden tabs, window focus
  loss and missing scans pause it. Drafts resume paused, storage conflicts
  stop writes, and the budget cannot be reset by switching arms.
- **Report:** validates source hashes, arm membership, queue order,
  duplicate receipts, active time and recovered-row counts. It reports raw
  reviewer-verified Unicode edit operations per minute, not independently
  audited errors removed. Both complete budgets from the same reviewer are
  required before labeling the comparison equal-time complete.

The versioned [queue summary](results/v7/review-queue-summary.json) binds bundle
`f80ca67a83363b03c8cf224a468257aedbdb82e67439169247c278a8a103334f`.
The original-source bundle is under ignored `work/review-v7/training/`.
A second independent build with `PYTHONHASHSEED=20261220` at
`work/review-v7/training-reproduction/` reproduced the exact bundle ID,
all task data and both arm orders. Use the second directory's offline reviewer:
its current UI prevents textarea newline normalization alone from counting as
a human correction. The earlier bundle is preserved. CLI DLL SHA-256 is
`9789332a2764c16e525f4fcd6a78b953d90fd3e72551ed341db25d8c365059b2`;
the verification receipt records script hashes and all per-page input/output
hashes. Reproduction commands and interpretation limits are in
[scripts/REVIEW_QUEUE.md](scripts/REVIEW_QUEUE.md).

No human intervention sessions have been measured. These tasks neither
replace the blinded training-pair audit nor approve data for adaptation.
The equal-time human comparison, independent correction-accuracy audit and
fresh-leaf confirmation remain open.

### Independent blinded pair audit

Prepared and independently reverified a separate offline audit package at
`work/blinded-review-v7-ready/`. Its 568 cases comprise **565 main candidate pairs**
and **three supplemental BnF ambiguity cases**. Each manuscript contributes
100 accepted pairs; rejected samples contain 100 Bezae, 100 BnF and 65 Trinity
pairs. Trinity therefore has a **35-case rejected-sample shortfall**, explicitly
recorded rather than filled with duplicates or unlocated rows. After visible
label validation, eligible rejected pools contain 281, 124 and 65 pairs,
respectively.

The [preparation receipt](results/v7/blinded-pair-preparation.json) binds source
datasets, transcriptions, exceptions, images, crop provenance and reviewer
assets to build
`4c49dcf569d5d2677be429ea2247cf34d72fcdf371f4da8a739a94e8fa15bce1`.
Only the `reviewer/` subdirectory is shareable with blinded reviewers: it
contains opaque IDs, proposed visible labels and identical context-crop
presentations, without teacher OCR, acceptance, costs or original source
identifiers. The private key remains outside it. No decisions are prefilled.
The earlier package is preserved. The ready package binds a corrected reporting
implementation: judgment exports are hashed before parsing and rechecked before
publication, preventing concurrent receipt replacement from attributing old
judgments to new file hashes. A regression reproduces the former failure and
verifies that rejection preserves the previous report and a fresh retry works.

The report validates human exports against original sources and package
assets, separates ambiguity cases, and leaves the accepted-precision gate
pending until all 100 accepted cases per manuscript have human judgments.
At least 98 must be correct; uncertain never counts as correct. Rejected
matches are potentially recoverable candidate pairs, not automatically
approved training pairs or measured recovered rows. Preparation alone does
not measure damaged-text coverage or satisfy the human-audit checklist item.
See [scripts/BLINDED_PAIR_REVIEW.md](scripts/BLINDED_PAIR_REVIEW.md).

### Fused-cut approval and export

Prepared and reverified the final independent offline bundle at
`work/review-v7/fused-cuts-ready/`: **99 proposals, 198 tested cuts, 170 copied
assets and zero approvals**. Its source-bound bundle ID is
`bf453f83db964f7b611e83a11892385fa226a15fac15c810ec235e3672338de0`.
The earlier `fused-cuts/` and `fused-cuts-final/` packages are preserved. The
ready HTML invalidates saved approval and verification when the selected cut
changes and rejects multiline/control-containing labels before saving them.

The reviewer shows the original scan, neighboring context, tested alternatives
and visible-label suggestions. An approval requires a human-selected tested
cut and explicit verification of the scan and both nonempty labels. The
exporter rechecks original sources, geometry, copied assets and receipt, then
publishes two unmodified-pixel PNG crops and two exact-label `.gt.txt` files
per approved proposal into a new directory. The manifest binds output hashes,
page geometry, original source rows, label changes and the human receipt.
Publication is staged and exclusive; failures cannot replace an existing
pool. A regression exercise exposed two receipt-provenance problems: JSON
reserialization changed the copied receipt's bytes, and receipt replacement
during initial validation could mix older crop labels with a newer receipt.
The exporter now snapshots and binds receipt bytes before validation,
rejects changes, and preserves the exact original receipt bytes in the pool.
Synthetic tests reproduce both failures and pass after the fix; labels also
reject Unicode C1 controls and line separators. No proposals were automatically
accepted and no real approved export or adaptation run was created.

See [scripts/FUSED_CUT_REVIEW.md](scripts/FUSED_CUT_REVIEW.md) for commands,
receipt requirements, failure/retry tests and the source-checkout-bound
verification limit. Both this workflow and the blinded audit remain separate
from the timed intervention queue.

### Regression verification and remaining work

The Release solution build completed with **0 errors** and 96 existing NuGet
dependency-advisory warnings (including the already referenced ImageSharp
3.1.11). No dependency versions were changed in this cycle.
The full solution test confirmation passed **4,692 tests, 113 skipped,
0 failed**, including 846 CLI, 1,031 Application, 774 API, 175 Layout and
107 Worker tests. The preceding full run had one five-second Worker
`IndependentRenewalTests` timeout; all 107 Worker tests passed in isolation
and the subsequent complete solution run passed without source changes.
Native .NET tests required the normal NuGet package directory and host
loopback/native-library access; sandbox-only startup failures are not counted
as product regressions or silently presented as passing tests.

Python script regression tests passed **126/126**; the timed-review JavaScript
suite passed **17/17**. Coverage includes all four OCR runner paths, explicit
unknown confidence, missing/failed pages, stale cache receipts, source changes,
session timing/resumption, report bindings and atomic export failures/retries.
An interrupted-receipt regression also exposed failed first retries in all four
OCR paths: truncated JSON, a non-object JSON value or invalid UTF-8 caused an
exception before OCR could rerun. Such receipts now count as cache misses;
the first retry recognizes the page and writes a valid receipt, without
relaxing the source/model/output checks for actual cache hits.
Run the checks from the repository root:

```sh
NUGET_PACKAGES="$HOME/.nuget/packages" dotnet build LeviathanText.slnx -c Release --no-restore -m:1
NUGET_PACKAGES="$HOME/.nuget/packages" dotnet test LeviathanText.slnx -c Release --no-build --no-restore -m:1
cd data/training.data
python3 -B -m unittest discover -s scripts -p 'test_*.py'
node --test scripts/review_queue_ui_test.mjs
```

The source-bound OCR and both separate human-review packages were verified
against real local inputs. Synthetic fixture decisions test reporting and
export only; none were submitted as human evidence. UI coverage executes
the actual JavaScript with a model-free DOM harness, not a rendered-browser
visual or accessibility review. No new held-out CER, human correction
accuracy, reviewer productivity or approved adaptation data was measured.
The human actions in PLAN remain unchecked.

## Eighth cycle — all-pair finalist completion for Trinity and BnF (2026-12-22)

The interrupted Dec 19 all-pair runs in `work/adaptation-v6/` (epoch weights
only, no `fit-frozen.json`) were completed at 3 epochs, seed 20261217,
12 threads, with validation crops and the 250-line cap held fixed. One
variable changed at a time: rebuilt `guarded-v8-training-transfer` pairs
(`combined-dataset.json`, SHA-256 prefix `bf6057f1`, `tensors-v6-combined`)
versus old pairs (`dataset-v2/dataset.json`, prefix `eac8b299`,
`tensors-v2`). Selection is minimum validation letters edits, earliest
epoch on ties; test split untouched during fitting.

| Witness | Pairs (train) | Rebuilt-all letters | Old-all letters | Rebuilt weight prefix |
|---|---|---|---|---|
| Trinity O.4.24 | 1,123 vs 1,060 | **344 / 9,772 = 3.52%** (epoch 3, strict 388/11,680) | 364 / 9,772 = 3.72% (strict 406/11,680) | `7ccc659473c5` |
| BnF grec 17 | 1,406 vs 1,274 | **278 / 3,915 = 7.10%** (epoch 3, strict 659/4,594) | 302 / 3,915 = 7.71% (strict 699/4,594) | `6cbc0a107dcada47` |

Rebuilt pairs win both all-pair checks (20 and 24 letter edits), reversing
the 600-line result where rebuilt was worse for Trinity (458 vs 432) and
BnF base (449 vs 427); Bezae rebuilt was already better at 600 lines
(793 vs 810). Bezae all-pair (8,775 train, `work/adaptation-v6/bezae-newpairs-all`,
18 threads, 3 epochs, seed 20261217) froze at epoch 3:
**465 / 6,574 = 7.07%** letters (strict 789/7,674; weight
`7ca11447885b54cc…`), versus 590 at 2,000 lines and 793 at 600 lines.
The paired old-pairs 7,676-line Bezae all run was not run: it would have
taken another ~70 CPU-minutes past the cycle budget, and no rebuilt
candidate has beaten frozen v2/v3 on whole-page validation including
failed pages, so 3-seed finalist runs and the §4 new-leaf freeze are not
justified yet. Manual target-block/baseline/
reading-order marks, human fused-cut approvals, the equal-time human
comparison and the blinded pair audit remain unchecked; the
sustained-ink guard portion of PLAN §2 is verified above.

Verification rerun 22 Dec 2026 (after the repository move to
`/Users/johnbaima/Code/LeviathanText`): Python script suite 126/126;
`review_queue_ui_test.mjs` 17/17; `LeviathanText.Cli.Tests` 846 passed,
5 skipped (including `ImageOcrConfidenceTests` 28/28); Layout 175 passed,
14 skipped. `review_queue.py verify` reproduced the v7 bundle
(354 pages, 12,194 tasks) and `verify_review_workflow.py` reran the
confidence export end to end with identical counts (354 pages, 12,028
lines, 11,939 known / 89 unknown confidence) and identical `checks`,
differing from the saved receipt only in `baselineRoot` (pre-move
`.LeviathanText.pre-ssd-20261221` path).

### Three-seed repeat and Bezae old-pairs completion (22 Dec 2026)

Seeds 20261218 and 20261219 were trained for Trinity (1,123 lines) and
BnF (1,406 lines) at 6 threads and Bezae (8,775 lines) at 12 threads,
3 epochs, validation crops held fixed, then exported and evaluated
whole-page on the full validation splits (58 Bezae, 8 Trinity and 14 BnF
sides, guarded-segment OCR, errors=0). Crop validation subsets differ
slightly by seed (the 250-line cap samples differently), so whole-page
scores are the comparable metric.

| Witness | Seed 17 crop → whole-page full text | Seed 18 crop → whole-page full text | Seed 19 crop → whole-page full text | Pooled whole-page full text |
|---|---|---|---|---|
| Trinity O.4.24 | 344/9,772 → 611/12,372 (4.94%) | 353/9,772 → 614/12,372 (4.96%) | 350/9,772 → 606/12,372 (4.90%) | 1,831/37,116 = 4.93% |
| BnF grec 17 | 278/3,915 → 990/6,273 (15.79%) | 268/3,946 → 952/6,273 (15.18%) | 274/3,904 → 955/6,273 (15.23%) | 2,897/18,819 = 15.40% |
| Bezae | 465/6,574 → 7,027/59,526 (11.80%) | 495/6,544 → 6,947/59,526 (11.67%) | 406/6,521 → 7,133/59,526 (11.98%) | 21,107/178,578 = 11.82% |

Frozen weights: Trinity 18 `e749d82cbc8d`, 19 `5d0527fb02bb`; BnF 18
`b1c9a25979bc`, 19 `6775039a730c`; Bezae 18 `fa3d3680e0bc`,
19 `1555a3cf1393`. All selected epoch 3. Pooled letters: Trinity
1,467/30,543 = 4.80%, BnF 1,391/15,237 = 9.13%, Bezae
12,262/147,639 = 8.31%. Seed spread is ±0.15 pp on Bezae full text;
crop letters for Bezae seed 19 (406) do not predict its whole-page
score (worst of the three), so crop selection alone is unreliable at
this scale.

The missing paired Bezae old-pairs all run (7,676 lines,
`dataset-v2`/`tensors-v2`, seed 20261217, 18 threads, 3 epochs, frozen
epoch 3 at 466/6,574 = 7.09% letters, weight `2d7b3edd4b46`) ties
rebuilt-all seed 17 on crops by one letter edit, but whole-page
validation is 8,198/59,526 = 13.77% full text and 4,839/49,213 = 9.83%
letters versus rebuilt-all seed 17's 7,027 (11.80%) and 4,077 letters
(8.28%). Rebuilt pairs therefore win the paired comparison on the
selection metric, whole-page validation including failed pages, for all
three witnesses. No package is versioned from these runs: frozen v2/v3
remain selected pending §4 fresh-leaf confirmation, and the rebuilt-all
pool (not old pairs) is the basis for any next finalist.

### Stock-teacher control, spacing CV, faint check (22 Dec 2026)

Stock NOMIKOS alignment of all 354 training sides
(`guarded-v8-training-stock`, `work/dataset-stock-control/`) accepts
5,467 Bezae train lines vs 8,775 from the BnF v2 transfer teacher
(rejected low-cost 2,336 vs 20; 36 pages with <10 accepted lines vs
~30 each). Shared `(page, ref, ocr)` keys (4,968) carry identical
training labels by construction; OCR text never matches because the
teachers detect different rows. BnF stock accepts 111 vs 1,406;
Trinity stock == transfer (1,123) as expected, since Trinity used
stock in both. Stock quantifies teacher dependence — the transfer
teacher recovers 3,308 more Bezae lines — but is not a usable pool.
Disjoint-fold teachers and the equal-budget whole-page comparison
remain open (three fine-tunes; recipe in PLAN §1.4).

Spacing boundary CV (`scripts/evaluate_spacing_cv.py`, 3 physical-leaf
folds over train references, addition threshold 0.70, continuous
input): Bezae P 0.9842 / R 0.9053 (F1 0.9431); BnF P 0.9706 / R 0.7899
(F1 0.8710, fold R 0.749–0.820). Thresholds unchanged; `results/spacing-cv-v2.json`.

Faint-line check (`scripts/check_faint_contrast.py`, v4 packages,
guarded-segment, validation pages, letter accuracy): at 50% blend
toward white Bezae 115v 0.8398→0.8716 and 194v 0.8648→0.9716 (guarded
contrast recovery selected on the faint copy), BnF 14r 0.3278→0.3302;
at 75% wash 115v 0.9136 but 194v 0.7114, BnF flat. No monotone
contrast degradation in n=3 pages; no contrast-variation training
change justified yet.

### Layout §2, BnF diagnosis, spacing re-verification, freeze (22 Dec 2026)

Tall-box trigger and row-repair in `GuardedPageOcr`: compare-all stays
available; the trigger evaluates alternates only on suspicious primary
geometry (tall/empty/clipped rows), and row-repair merges only
ink-supported candidate rows into suspicious primary rows, adopting
only when the merged confidence sum beats the chosen layout by the
existing gain threshold. Freeze (exit 0 throughout): tall-trigger
matched compare-all on 8/9 pages (39v, 79v, 319v, 479v, 115v, 194v,
f016v, f017v); f019r keeps its trigger-clear geometry, so the slope
win is missed there by design. Tall-repair equalled tall-trigger on
all 9 after the gain gate rejected every merged attempt. CERs:
115v 0.1877→0.0836, 194v 0.1673→0.0570, 319v 0.1840→0.0723 (default→
tall-trigger). `GuardedPageOcrRowRepair` tests: 11 passed.

BnF (v4 `bnf_grec17-adapted`, `--auto-columns`): validation 6 sides,
letters 465/5079 = 9.16% (matches the PLAN baseline); 15r 189/878
letters, 56 boxes vs 54 reference — one spurious marginal box at the
top and one 159px box (median 64px) spanning two rows at bottom-right.
Splitting that box and OCRing the halves recovers the top row
(`ΠΟΙΗΣΕΤΕ ΤΟΥΣ ΥΙΟΥΣ` vs fused `ΟΟΧΕΥΣΡ`); PIL autocontrast was
worse on both halves. Train split: 5r 21/29 lines, 5v 20/29 —
quarantine confirmed (one column only); 7v 5/4 lines. Column-boundary
marking and a shipped layout split still need human marks.

Word-division re-verification on current v4 guarded runs
(`results/v5/word-division-v4-reverification.json`, 70 validation
sides, all hash/geometry/reversibility assertions passed): raw
full-text edits 9,593 → draft 7,933 (Bezae 7,419→6,035; BnF
990→714); letter edits identical (5,735 both); 2,346 rows preserved;
Trinity unchanged. Raw improved vs the prior reproduction
(15,325→9,593) with the §2 trigger.

Freeze on the 71 reused test sides, identical flow per package
(single-column: `--guarded-layout-recovery --tall-box-trigger`;
BnF: `--auto-columns --normalize-layout-contrast`), artifacts
`results/v5/freeze-test-{stock,v2,v4}.json`, `freeze-test-v3-bezae.json`:

| Package | Bezae full / letters | BnF full / letters | Trinity full / letters | Overall full / letters |
| --- | --- | --- | --- | --- |
| stock | 74.81% / 72.55% | 103.95% / 106.63% | 58.36% / 45.11% | 74.45% / 70.80% |
| v2 | 23.45% / 15.99% | 19.03% / 11.47% | 19.12% / 19.04% | 22.43% / 16.13% |
| v3 (Bezae only) | 20.96% / 13.62% | — | — | — |
| v4 | 12.21% / 8.85% | 16.90% / 9.44% | 14.38% / 14.69% | 12.92% / 9.81% |

v4 wins every witness; v3 remains Bezae-only. No new-leaf (§4)
confirmation was run — these are the reused test sides. Disjoint-fold
teachers, contrast-variation training and a 2,000-line Bezae pool
remain open: they need new training code (no contrast-augmentation
or line-cap controls exist) and multi-hour CPU fine-tunes; continuous
targets and trigram rescoring were already evaluated and stay
separate (visible-target v3 selected, trigram diagnostic only).
Verification after the last edit: Application.Tests 1,042 passed,
Cli.Tests 846 passed, Layout.Tests 175 passed; Python suites
`test_evaluate_ocr`, `test_line_selection`, `test_run_ocr`,
`test_review_queue`, `test_blinded_pair_review`,
`test_fused_cut_review`, `test_review_workflow` all OK.

### Disjoint-fold teachers, independent pool and contrast variation (22 Dec 2026, evening)

The "remain open" items in the previous entry are closed by this run.
Teachers: 2-fold physical-leaf split of Bezae train
(`scripts/fold_split.py`; fold 0 = even leaves, fold 1 = odd leaves).
Each teacher trained on the other fold only, 600 lines / 3 epochs /
seed 20261217, validation crops fixed. Teacher trained on fold 0
(even leaves, aligns fold 1): crop letters CER 12.05%; teacher
trained on fold 1 (odd leaves, aligns fold 0): 15.39%. Both aligned their fold with guarded segment OCR
(`work/ocr/teacher-fold{0,1}-align-fold{1,0}`, 141/139 pages, 0
errors), giving an independent pool of 8,747 train lines
(`work/dataset-v6/independent/dataset.json`) — no page was trained
on by the teacher that aligned it. Equal-budget student fits
(600 lines, 3 epochs, seed 20261217, 250 validation lines):

| Model | Crop letters CER | Whole-page validation (58 sides) full / letters |
| --- | --- | --- |
| bezae-independent-600 | 12.49% | 21.32% / 13.86% |
| bezae-combined-600-control | 12.06% | 20.99% / 13.36% |

The control reproduces `bezae-rebuilt-600` byte-for-byte. Independence
costs +0.50 pp letters CER whole-page; the independent pool is a
usable, honest training set. Evidence:
`results/v6/bezae-{independent,combined}-600-control-validation.json`.

Contrast variation (`fine_tune.py --contrast-variation`, deterministic
per-record factor in [0.55, 1.45] around the crop mean, train rows
only) at 2000 lines, 3 epochs, seed 20261217, combined pool:

| Model | Crop letters CER | Whole-page validation full / letters |
| --- | --- | --- |
| bezae-combined-2000-control | 8.97% | 16.45% / 10.59% |
| bezae-combined-2000-contrast | 8.93% | 16.48% / 10.61% |

Neutral: 3 edits better on crops, 6 edits worse whole-page. Not
adopted; retained as a control. Faint-line *verified* training (PLAN
§3) remains open. Continuous-letter targets and trigram rescoring
stay separate, as recorded in the Sixth cycle. All six packages are
registered under `v6-experiments` in `models/versions.json`.

## Twelfth cycle — 12-epoch all-pairs refits (2026-12-23)

All three witnesses refit on the 2000-line all-pairs combined pool
(`work/dataset-v6/combined-dataset.json`, `work/tensors-v6-combined`),
seed 20261217, patience 3, 12-epoch maximum, base initialization.
Tensor-crop validation (selection metric) vs the 3-epoch all-pairs fits:

| Model | Frozen epoch | Crop letters edits | Crop letters CER |
| --- | --- | --- | --- |
| bnf_grec17 base (3ep) | 3 | 278 / 3915 | 7.11% |
| bnf_grec17 base (12ep) | 12 | 185 / 3915 | 4.73% |
| bnf_grec17 Bezae-init (3ep) | 3 | 257 / 3915 | 6.56% |
| trinity_o424 base (12ep) | 12 | 258 / 9772 | 2.64% |
| bezae base (12ep) | 11 | 477 / 6574 | 7.26% |

Guarded whole-page evaluation, identical recipe per witness
(BnF `--auto-columns --normalize-layout-contrast`; Trinity and Bezae
`--guarded-segment-ocr`), packages under `models/v7/`:

| Model | Validation letters | Test letters (regression) |
| --- | --- | --- |
| bnf_grec17 12ep | 344 / 5079 (6.77%) | 324 / 5041 (6.43%) |
| bnf_grec17 v4 (same recipe) | 465 / 5079 (9.16%) | — |
| trinity_o424 12ep | 518 / 10181 (5.09%) | 794 / 10541 (7.53%) |
| trinity_o424 seed17 3ep | — | 967 / 10541 (9.17%) |
| bezae 12ep | 4218 / 49213 (8.57%) | 4497 / 51674 (8.70%) |
| bezae v4 (same recipe) | 4077 / 49213 (8.28%) | — |

Findings: the 12-epoch schedule transfers to guarded whole-page OCR for
BnF (−121 validation edits vs v4) and Trinity (−173 test edits vs the
3-epoch seed17 fit under segment OCR). For Bezae the crop gain
(587→477) does not transfer: guarded validation is 141 edits worse
than v4. Trinity under `--auto-columns` is much worse (1581 test
edits) — segment OCR is its recipe. Faint-line verified training
(control vs faint-only, 600 lines, 3 epochs) is running; the faint
quartile was regenerated (`work/faint-bnf_grec17-quartile.json`, 352
of 1406 lines, threshold mean brightness 199.3). Fresh-leaf harness
`scripts/fresh_leaf_eval.py` is built and smoke-tested (raw/draft
separate, coverage, median/p90, wins/ties/losses, paired bootstrap
CI); new physical leaves are still required to confirm any freeze.
Blinded audit bundle already built (`work/blinded-review-v7`,
build 5d90a97d…), pending human judgments.

Faint-line verified training (600 lines, 3 epochs, BnF, contrast
0.55–1.45; control = contrast variation on all lines, faint-only =
variation restricted to the 352 measured-faint lines): crop letters
433 vs 457; guarded validation letters 656 vs 679 (−23 edits, same
margin). Directionally consistent but confounded with the 600-line
budget (cf. 2000-line 12ep: 344). Not adopted as a recipe change;
needs a matched 2000-line comparison before any claim.

Seed repeat, BnF 12ep all-pairs: seed 20261218 froze epoch 12 at
165 crop letters (4.21%); guarded validation 317/5079 (6.24%) vs
seed 20261217's 185 / 344 (6.77%). Two seeds agree within 20 crop
edits; a third seed and Trinity/Bezae repeats remain open.
