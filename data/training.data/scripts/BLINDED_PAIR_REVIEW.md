# Independent blinded candidate-pair audit

This is the training-pair accuracy audit from PLAN, **not** the timed
confidence-and-gap intervention queue. It does not run recognition, infer human
decisions, export training pairs, or approve adaptation data.

## Prepare

From `data/training.data`:

```sh
python3 -B scripts/blinded_pair_review.py build \
  --output work/blinded-review-v7-ready \
  --seed 20261220 --count 100 --ambiguous 5 \
  --receipt results/v7/blinded-pair-preparation.json
```

The destination must not already exist. Preparation stages into a sibling
temporary directory, verifies source hashes again, then publishes by directory
rename. Existing v6 samples and all input files remain unchanged.

Preparation samples up to 100 distinct eligible accepted and 100 distinct
eligible rejected candidate pairs **per manuscript**, without replacement.
It uses the full rebuilt `dataset.json` and `rejected.json`, never the old
unblinded sample files. Selection and a separate mixed presentation order are
deterministic for the seed and exact input files. Accepted records require a
nonempty `trainingLabel` and `capacityOk: true`. Every case must come from a
training physical leaf, have a valid image-bound box and have proposed visible
text. Labels use `trainingLabel` when present, otherwise the existing
`transcriptions.clean_training_label(rawReference)` helper.

Unlocated records and records without proposed text are counted separately
from eligible pairs. `unlocatedOrNoProposal` is their union, not the sum of
possibly overlapping counts. Invalid boxes, nontrainable accepted records,
nontraining records, source exceptions, sample counts and shortfalls are also
reported explicitly. The versioned source exception list must match the
transcription digest. A held-out leaf mislabeled as training causes an error.

**The current v6 source cannot provide a complete 600-pair main audit: Trinity
has only 65 rejected records with both location and proposed text before
additional visible-label validation.** Preparation uses the available eligible
cases and records the exact shortfall; it never duplicates cases or substitutes
unlocated rows to reach 100. The generated receipt is authoritative for actual
counts. `humanReview: pending` is preparation status, not evidence of accuracy.

The prepared seed-20261220 package contains **568 cases**: 565 main cases
(100 accepted per manuscript; 100 rejected each for Bezae/BnF and 65 for
Trinity) plus three disjoint BnF ambiguity cases. No human decisions have been
made by this preparation. Rejected eligible pools are 281 Bezae, 124 BnF and
65 Trinity pairs after visible-label validation.

Up to five additional ambiguity cases per manuscript are drawn from remaining
eligible `suspicious` neighboring-row matches. These are disjoint from the
main samples, may be fewer than five (or zero), and have separate private
reporting. They do not enlarge the accepted or rejected precision denominators.
They look identical to every other case in the reviewer.

## Review offline

Open `work/blinded-review-v7-ready/reviewer/index.html` in a browser. No server,
network connection or model is needed. **Share only the `reviewer/` directory.**
Never share its parent directory with a blinded reviewer.

The reviewer directory contains only:
- an offline HTML interface and a JavaScript bundle with opaque case IDs,
  proposed visible text, relative opaque image paths, relative boxes and
  content-binding hashes;
- identically generated context crops with opaque filenames and stripped
  source image metadata.

There are no teacher readings, source record IDs, acceptance flags, costs,
reasons, stratum labels, original filenames or source paths in this bundle.
Neither HTML hiding nor stylesheet rules are used to conceal private fields:
those fields are absent. Proposed text is rendered with `textContent`.

For each pair, judge whether the visible proposed text matches exactly one
complete line in the outlined source region, including its extent and spacing.
Use **correct**, **incorrect**, or **uncertain** and optional notes. Context
shows neighboring rows; the blue outline identifies the candidate region.
The crop is not deskewed or retouched. No decision is prefilled.

Progress is saved locally by package ID. Browser `file:` storage can vary by
browser and folder location; a visible notice reports whether saving worked.
Export regularly, and always export before closing or moving the package.
Unjudged cases are omitted from the export, not silently counted as correct.
Notes on unjudged cases remain in browser-local progress but are not judgments.

## Validate and report

Keep `private-key.json` outside the shareable reviewer directory. It contains
the original IDs when available, source array positions, accepted/rejected
classes, private strata, record hashes, source bindings and exact crop provenance.
Source datasets, image manifest, selected/eligible source images, exception
list, transcription source, exception-listed original texts and reviewer
implementation files are hash-bound. Reviewer assets and exports are also
checked. Moving or changing source paths requires rebuilding, not relaxing a
check.

```sh
python3 -B scripts/blinded_pair_review.py report \
  --key work/blinded-review-v7-ready/private-key.json \
  --judgments /path/to/pair-judgments-PACKAGE.json \
  --output work/blinded-review-v7-ready/human-report.json
```

Reports are atomically replaced only after validation succeeds. Wrong package
IDs, unknown pair IDs, mismatched pair hashes, repeated IDs, repeated JSON
object keys, invalid decisions, changed sources/images and changed or extra
reviewer files cause rejection. Multiple exports are allowed only if they
contain disjoint case IDs. For a revised full export, submit **only the latest
file**; do not combine cumulative snapshots.
Judgment exports are hash-bound before parsing and rechecked before publication,
so replacing a receipt during a report cannot silently mix old decisions with
the replacement file's provenance. Failure preserves an existing report.
The earlier `work/blinded-review-v7/` package is preserved; use the `-ready`
package with the current source-bound reporting implementation.

Per manuscript, the report gives:
- accepted correct out of 100, incorrect, uncertain and pending counts;
- rejected exact candidate pairs judged correct as **potentially recoverable**,
  not automatically approved or proof of missing rows recovered;
- separate supplemental ambiguity counts and the original eligibility/exclusion
  counts.

The accepted precision gate stays `pending` unless exactly 100 accepted cases
were sampled and all 100 have human judgments. With all 100 judged, it is `met`
only at 98 or more **correct**; uncertain is never correct. A small requested
fixture/sample cannot meet this gate. A shortage in the rejected sample remains
explicit even if the accepted gate is eventually met.

This candidate-pair audit does **not** measure damaged-text coverage, count
newly recovered missing rows, or replace a page-level completeness audit.
It never writes human decisions into source data or exports training pairs.
The preparation receipt alone cannot complete PLAN's human-review item.

## Tests

```sh
cd data/training.data/scripts
python3 -B -m unittest test_blinded_pair_review -v
```

Tests use temporary model-free images and records. They cover absent sensitive
fields, masked/mixed source classes, deterministic selection and asset bytes,
source preservation, physical-leaf checks, ambiguity separation, eligibility
denominators, shortages, stale hashes, wrong/duplicate judgments, atomic
failure, and the incomplete-review precision gate. With Node installed, a
minimal offline DOM smoke test also executes the actual interface JavaScript
to check text-safe rendering, local persistence, navigation and JSON export.
