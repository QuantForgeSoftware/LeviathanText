# Results — training-data evaluation and improvements

Updated 2026-12-17. Companion to `PLAN.md`. This is the requested record of the
changes made and the measured improvements (before/after counts).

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
