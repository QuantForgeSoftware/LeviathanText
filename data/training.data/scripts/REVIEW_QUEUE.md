# Timed confidence-and-gap review

This is an intervention queue, not the independent blinded training-pair audit.
It does not read transcriptions, approve training pairs, change source OCR, or
measure held-out CER. A human compares the scan with the reading and exports a
timed review receipt. No simulated reviewer results count as evidence.

## Prepare source-bound OCR

Build the Release CLI from the repository root:

```sh
dotnet build src/LeviathanText.Cli/LeviathanText.Cli.csproj -c Release
cd data/training.data
```

The opt-in `image ocr --format json --include-confidence` adds two fields per
line: `confidence` (the mean of known grapheme confidences, or `null`) and
`confidenceCount` (the number of known values). The usual JSON output is
unchanged without the flag. PAGE/ALTO OCR and direct image OCR both support it.
Unknown confidence is not treated as zero.

For the current training split, reproduce the leave-target-leaf recognition
policy used for rebuilt pairs. Use a new run directory; never overwrite a frozen
evaluation run. These commands select training leaves only:

```sh
python3 -B scripts/run_ocr.py --run-name review-v7-training-confidence \
  --witness bezae --split train --workers 2 \
  --package models/v2/bnf_grec17-adapted \
  --guarded-segment-ocr --include-confidence

python3 -B scripts/run_ocr.py --run-name review-v7-training-confidence \
  --witness bnf_grec17 --split train --workers 2 \
  --package models/v2/bezae-adapted \
  --project-flow --auto-columns --normalize-layout-contrast --include-confidence

python3 -B scripts/run_ocr.py --run-name review-v7-training-confidence \
  --witness trinity_o424 --split train --workers 2 \
  --guarded-segment-ocr --include-confidence
```

The last command uses the installed stock NOMIKOS package. `run_ocr.py` keeps a
separate source/model/CLI/cache receipt for each page; the shared `_run-meta.json`
describes only the latest invocation. Failed OCR or missing images return a
nonzero exit status, and a failed page receipt prevents a silent partial queue.
Standalone image invocations use an in-memory CLI database; disposable column
projects still use their explicitly selected stores. Your normal project store
is not used. A confidence run fails if the CLI omits the requested fields.
Truncated, non-object or non-UTF-8 cache receipts are treated as cache misses:
the first retry reruns that page and replaces the invalid receipt. They are
never accepted as evidence of completed OCR.

## Build and verify

```sh
python3 -B scripts/review_queue.py build \
  --ocr-root work/ocr/review-v7-training-confidence \
  --images-root images \
  --layout-root work/layouts/review-v7-training-confidence \
  --split train --require-confidence --arm-seconds 600 \
  --seed 20261220-review-v1 \
  --output work/review-v7/training-reproduction

python3 -B scripts/review_queue.py verify work/review-v7/training-reproduction/bundle.json

python3 -B scripts/verify_review_workflow.py \
  --bundle work/review-v7/training-reproduction/bundle.json \
  --baseline-ocr-root work/ocr/guarded-v8-training-transfer \
  --output work/review-v7/training-reproduction/confidence-export-verification.json
```

The last check requires identical images, recognition packages, line boxes,
reading order and text versus the old OCR, plus explicit confidence fields
and the complete selected page set. An explicit witness filter is preserved;
otherwise a completely missing manuscript also fails verification. Stock
package hashes can be bound through legacy or current per-page run receipts
when adaptation metadata is absent.
The bundle binds image/OCR/PAGE/run-receipt hashes and fails if sources change.
An existing output directory is never overwritten. To start a different
experiment, select a new output directory and record its seed/settings.

Legacy OCR is supported without `--require-confidence`, but nonblank lines
with unknown confidence are explicitly identified and cannot establish a
confidence-ranking benefit.

The original `work/review-v7/training/` bundle is preserved. A second build at
`training-reproduction/`, with `PYTHONHASHSEED=20261220`, reproduced the exact
bundle ID, all tasks and both arm orders. Use this second directory's reviewer:
its current UI also prevents textarea newline normalization alone from being
recorded as a human correction. Both paths already exist; choose a new output
directory for another build.

## What is sampled

- Physical leaves are deterministically split between arms within each
  manuscript. Recto, verso and supplementary sides of a leaf stay together.
  At least two leaves per manuscript are needed.
- Both arms visit manuscripts in the same round-robin order. The random arm
  uses seeded random order within manuscript. The priority arm uses the fixed
  repeating schedule: blank OCR row, gap proposal, three lowest-confidence
  rows, unknown-confidence row. Exhausted categories are skipped. Confidence
  is ranked within a manuscript, not compared across different recognizers.
- Interior gap proposals require more than 1.75 times the median row-center
  pitch and common horizontal support. Bound PAGE regions keep columns separate.
  A direct `segment` run is treated as one region. Other OCR without bound PAGE
  regions still supplies line tasks, but gap detection is disabled and flagged.
- A gap can be genuinely blank, stained, or outside the intended text. It is
  only a review proposal. This method does not detect text before the first
  row or after the last, nor reliably detect missing rows inside a fused crop.
  A page with zero detected rows becomes a whole-page review task.

Do not use this queue to choose evaluation-page layouts or model checkpoints.
The default is training leaves; validation leaves require an explicit
`--split validation`. Confirmation leaves and the blinded pair audit remain
separate.

## Review and measure

Open `work/review-v7/training-reproduction/review.html` in a browser. The page is offline and
loads the original scans by relative URL; keep it with its bundle and source
directory tree. If your browser blocks local image loading, serve the
`data/training.data` directory on localhost and open the same relative URL.

Enter a reviewer name, select arm A or B, and start. The interface hides strategy
and confidence. Review both arms for the same budget; vary arm order across
reviewers to reduce practice/order effects. Inspect the outlined target and its
neighboring rows, then record correct, corrected, not-target, or uncertain.
Explicitly verify accepted decisions. For a recovered gap, transcribe one
visible row per line and report the matching number of recovered rows.

The timer includes active navigation and review time, pauses when the tab is
hidden or the browser window loses focus, and stops at the arm budget.
Progress is saved locally when browser storage is
available; also export a receipt before closing the browser. Reopening the same
bundle/reviewer/arm resumes that session. Do not combine multiple exports of the
same session: use its latest export.

```sh
python3 -B scripts/review_queue.py report work/review-v7/training-reproduction/bundle.json \
  /path/to/reviewer-A.json /path/to/reviewer-B.json \
  --output work/review-v7/training-reproduction/reviewer-yield.json
```

The report validates source bindings, queue order, unique judgments, active
time, verified corrections and recovered-row counts. It reports reviewed items,
reviewer-verified Unicode character edits per active wall-time minute, recovered
rows, uncertainty and per-manuscript item time. Both full budgets must be
present before it labels a comparison equal-time complete.

These edit counts are the raw edit distance between original and corrected
text, not independently demonstrated errors removed from a held-out reference.
Review decisions still need an independent accuracy audit. Different leaves
also differ in difficulty: one timed session is descriptive, not a statistically
established productivity gain. Nothing is automatically exported to adaptation.

## Tests

```sh
python3 -B -m unittest discover -s scripts -p 'test_*.py'
node --test scripts/review_queue_ui_test.mjs
```
