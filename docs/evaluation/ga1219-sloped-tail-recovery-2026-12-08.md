# GA 1219 folio 209r: sloped body recovery

> Superseded implementation record: the measurements below describe the first full-window search change. A subsequent complete archive audit found regressions outside the original 15-page control. The replacement preserves the accepted bounded body, its horizontal bounds, slope, pitch and prefix crop pixels, and appends only contiguous image-supported tail rows. Fresh replacement runs on this photograph produce 22 rows and 45/938 edits (4.80%) with the earlier detector, and 22 rows and 47/938 (5.01%) with the current detector. Both replacement policies have now been rerun on all 789 images. Against the original bounded algorithm, the earlier detector has 14 improvements, 775 ties and no regressions; the current detector has two improvements, 787 ties and no regressions. All 3,715 accepted prefix crops preserve their rectangles, pixels and OCR. The original measurements and receipts below remain historical evidence. Final replacement verification passed 133 layout tests (14 opt-in skipped), six focused imaging tests, and 799 CLI tests (five skipped). See the [complete four-page CSNTM report](csntm-complete-rerun-2026-12-08/CSNTM-benchmark-2026-12-08.pdf) for the full 789-image comparison and independently verified regression evidence.


The paper-supported recovery now finds all 22 body rows on the original photograph. The same local balanced-NOMIKOS checkpoint scores 47/938 (5.01%) strict NFC character error rate, compared with the unchanged stock eScriptorium + Kraken result of 420/938 (44.78%). No hosted recognition was run.

## Cause and change

`BodyProfileLineRecovery.ProposePaperSupportedGrid` bounded its search by the last existing crop plus 11.5% of image height. When the incoming detector missed the bottom of the body, that bound excluded the last two recoverable lines. Recovery now searches to its existing 91%-height paper limit. The image contrast, stripe consensus, periodicity, supported-gap, row-count growth and source-frame validation gates remain in force. No folio identifier, reference text or required line count enters detection.

This fixes the existing **opt-in** `--paper-supported-grid` route. Ordinary `layout detect` has not been globally changed; the measured regression panel does not justify promoting this rule for every layout or manuscript. Slope correction is carried by the local slope manifest; PAGE rectangles are its reference-coordinate bands, not source-coordinate curved polygons.

| Exact photograph and reference | Emitted rows | Edits / 938 | Strict CER |
| --- | ---: | ---: | ---: |
| Archived ordinary LeviathanText | 15 | 682 | 72.71% |
| Archived writing-area isolation | 25 | 301 | 32.09% |
| Paper-supported slope recovery before this change | 20 | 125 | 13.33% |
| Paper-supported slope recovery after this change | 22 | 47 | 5.01% |
| Frozen stock eScriptorium + Kraken | 44 | 420 | 44.78% |

The ordinary-to-recovered comparison includes activating the existing slope-aware cropper. The isolated effect of this source change is 125 to 47 edits and 20 to 22 rows, not the entire 682-to-47 improvement.

The author inspected the source-coordinate sloped-band overlay and verified one ordered band for each of the 22 visible body rows. A separate agent checked all 22 emitted readings against the corresponding reference lines. This is not a specialist glyph-level gold review. The shared slope approximates the handwriting; some large initials and local curvature still cross crop boundaries, and 47 strict errors remain.

## Other-page regression checks

An independent harness ran both pinned baseline and candidate CLIs, including actual local OCR, on the other 15 original photographs in the guard-validation panel: three GA 1219 sides and four each from GA 1320, GA 1242 and GA 226. All 15 returned exactly identical geometry and complete OCR line records. Pooled edits stayed at 3,700/15,536 (23.82%). GA 1219 220r retained its 22 recovered rows and 68 edits; the other 14 retained their original layout when recovery abstained. These are previously archived pages, not a newly unseen acceptance set.

The generated missing-tail regression fails against the old bound and passes with the change. Final layout tests: 130 passed, 14 opt-in tests skipped, zero failed. CLI slope tests: 11 passed, zero failed. CLI build succeeded with zero errors; existing ImageSharp NuGet advisory warnings remain.

## Reproduce and inspect

From the repository root, with an existing built CLI:

```sh
dotnet src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll image recover-sloped-body \
  "$PWD/.artifacts/experiments/neon-8h-2026-12-06/writing-area-guard-validation/native/ga1219-209r/ordinary/source.page.xml" \
  "$PWD/.artifacts/experiments/ga1219-sloped-replay" \
  --image "$PWD/.artifacts/experiments/neon-8h-2026-12-06/writing-area-guard-validation/stock/images/ga1219-209r.jpg" \
  --paper-supported-grid

dotnet src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll image ocr \
  "$PWD/.artifacts/experiments/ga1219-sloped-replay/layout.page.xml" \
  "$PWD/.artifacts/experiments/ga1219-sloped-replay/ocr.json" \
  --image "$PWD/.artifacts/experiments/neon-8h-2026-12-06/writing-area-guard-validation/stock/images/ga1219-209r.jpg" \
  --package "$PWD/.artifacts/experiments/neon-8h-2026-12-06/unseen-mixed-adaptation/native-package" \
  --format json --local-slope-manifest "$PWD/.artifacts/experiments/ga1219-sloped-replay/slopes.json"
```

Choose a new destination for each replay. Absolute image paths avoid resolution relative to the exported PAGE file.

Local evidence is retained under `.artifacts/experiments/ga1219-sloped-2026-12-08/`: `baseline/` and `candidate/` hold PAGE, slope manifests, actual OCR and score receipts; `candidate/geometry-review.png` shows source-coordinate crop bands; `regression/summary.json`, `run.py` and `verify.py` record and reproduce the paired other-page checks, with both CLI versions pinned. Original source SHA-256 is `917a57c53dd4182259ed367781d2c42995f01cd0a5e014fa451bda198155f375`; NFC reference SHA-256 is `d996c32ee616871a0183bc71f96f7c6242aeb9137d0d86837ecfacc1db0784a2`. Archived inputs and frozen stock outputs were not modified.
