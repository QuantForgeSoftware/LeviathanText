# Fused-cut human review

This independent workflow turns the existing v6 fused-cut evidence into an
offline review bundle, validates human decision receipts, and exports only
explicitly approved image/text pairs. It does not run OCR, train, alter the
existing dataset, or automatically promote any proposal (including “best” cuts).
The two candidates without an improved automatic proposal are still reviewable:
all tested alternatives remain evidence, not acceptance.

Run from `data/training.data`, with Python 3 and Pillow installed:

```sh
python3 -B scripts/fused_cut_review.py prepare --out work/review-v7/fused-cuts
python3 -B scripts/fused_cut_review.py verify --bundle work/review-v7/fused-cuts
```

Open `work/review-v7/fused-cuts/review.html` directly in an offline browser.
The page includes full source scans with box/cut overlays, a larger neighboring-row
context, original contact sheets, tested-cut selection and editable labels.
Open the source link for native resolution. Every cut starts unselected and every
verification starts unchecked. Suggestions use `visible_training` where available;
diplomatic raw rows and original source offsets are preserved in the bundle.
Source text is not evidence that a label is visually correct.

For each approval a human must select a tested cut, inspect the scan, and explicitly
verify both nonempty training labels against it. Correct editorial/restoration
labels where necessary: labels need not equal the source suggestion. Changing a
label invalidates its verification and any saved decision. Save approval,
rejection, or deferral explicitly; navigation discards unsaved edits.
Enter a reviewer name and download saved decisions before closing.
The page does not persist decisions or import an earlier receipt.

The local ten-case reviewer also supports manual sloping splits. Click near
either end of the gap, or use the two endpoint sliders. Inspect both crop
previews and confirm the text before approval. Its receipt uses
`"splitY": [leftY, middleY, rightY]` in place of `cutY`. Each coordinate
must be an integer source-image row strictly inside the original box.
The split connects the three points with two segments. Use **Suggest from
scan** to locate low-ink gaps in three parts of the image, then adjust the
points as needed. The exporter straightens the split by shifting whole
pixel columns. The manifest records the original box and the saved points.
Earlier two-point receipts remain valid.
When the red outer edges follow the slope, the reviewer also records
`"cropPadding": [above, below]`. These are source pixel distances above
and below the split at every column. The full tilted region must fit
inside the source image. Earlier receipts still use their original geometry.

Keep the downloaded receipt outside the bundle and outside all original inputs:

```sh
python3 -B scripts/fused_cut_review.py verify \
  --bundle work/review-v7/fused-cuts \
  --receipt work/review-v7/fused-cut-human-receipt.json
python3 -B scripts/fused_cut_review.py export \
  --bundle work/review-v7/fused-cuts \
  --receipt work/review-v7/fused-cut-human-receipt.json \
  --out work/review-v7/fused-cut-approved
```

Each approved proposal produces two `.png` and two `.gt.txt` files. There are
also `manifest.json` and a copy of the exact human receipt. Crops use unmodified
source pixels and integer half-open page coordinates. Horizontal crops use
these directly. Manual splits use the column shifts described above. Labels preserve human text exactly, followed
by one LF. Labels must be single-line, nonblank, and free of control characters.
The manifest records pixel geometry, source scan hash, source rows, label changes,
receipt hash, bundle ID and each output file hash. This is a separate reviewed
pool; adding it to an adaptation dataset is deliberately not implemented.
The copied receipt preserves the original bytes, including formatting, so its
SHA-256 equals the manifest's `receiptSha256`. Receipt changes during initial
validation or crop generation abort the export; a fresh retry uses the new
decisions consistently.

## Binding and rejection rules

- Deterministic full-length proposal IDs bind scan/sheet hashes, geometry, tested
  cuts, page/row identity, source rows/offsets, and label suggestions. Bundle IDs
  additionally bind absolute source paths, the complete proposal/transcription
  files, and all original transcription files and hashes.
- Verification rehashes originals and copied assets and reconstructs proposals
  from source. A changed source, source suggestion, geometry, sheet or bundle
  invalidates the bundle/receipt; prepare a new bundle in a new directory.
- Both declared `train` and physical leaf modulo 20 (0–13) are required.
  Duplicate proposals, duplicate JSON keys, unknown IDs, conflicting/duplicate
  decisions, stale bundle IDs, invalid/out-of-frame geometry or untested `cutY` values,
  missing reviewer and unverified/empty approvals are rejected.
- Partial review receipts are allowed. Omitted/rejected/deferred proposals never
  export. Empty approval sets cannot create an export directory. Nonapprovals
  cannot carry training selections.
- Existing output paths, protected input directories and export destinations
  inside a bundle are rejected. Files are staged under a sibling temporary
  directory, flushed, reverified, then published with an atomic exclusive
  directory rename. macOS/Linux are supported; there is no unsafe replace
  fallback. Failure removes the stage and permits a fresh retry. Abrupt process
  termination may leave an unpublished `.partial-*` directory; it is never a
  completed export. Parent directories may be created.

Receipt shape (documentation only, not an approval):

```json
{
  "schema": "fused-cut-human-review-v1",
  "bundleId": "<exact bundleId>",
  "reviewer": "<human reviewer>",
  "decisions": [
    {
      "proposalId": "<exact proposalId>",
      "decision": "approve",
      "cutY": 123,
      "topLabel": "<human verified visible text>",
      "bottomLabel": "<human verified visible text>",
      "scanVerified": true,
      "topLabelVerified": true,
      "bottomLabelVerified": true
    }
  ]
}
```

Use `{"proposalId":"…","decision":"reject"}` or `"defer"` without training
fields for other decisions. Receipts are human attestations, not authenticated
identities or proof of review quality. A manually fabricated receipt could lie
about review; the software checks consistency, not human perception.

## Tests and scope

```sh
python3 -B -m unittest discover -s scripts -p test_fused_cut_review.py -v
git diff --check -- scripts/fused_cut_review.py scripts/fused_cut_review.html \
  scripts/test_fused_cut_review.py scripts/FUSED_CUT_REVIEW.md
```

Synthetic fixture approvals exist only inside temporary test directories.
Tests cover deterministic preparation/no approvals, corrected labels, exact crop
pixels and output hashes, stale originals/copied assets, bundle tampering,
train-only and geometry guards, conflicting decisions, missing verifications,
empty/multiline labels, protected/existing destinations, injected copy/crop/
publication failures, source changes during export, cleanup/retry, and exclusive
publication when a competing empty output directory appears.
When Node.js is installed, a DOM-mocked form logic test also checks that approvals
need explicit verification, editing/cut changes invalidate saved approval and
verification, and downloaded receipts contain only saved decisions. This is not
a rendered-browser visual test.

The bundle is source-checkout-bound: verification requires the original absolute
paths and files; the copied images alone permit offline inspection, not standalone
relocated verification. The HTML itself is a local convenience form, not a
trusted verifier; run the CLI on its receipt. No accuracy, review productivity,
or adaptation gains are measured here. Human review and independent accuracy
auditing remain outstanding.

## Local exercise (2026-12-20)

All 13 synthetic tests passed, including the Node.js form logic test,
single-line/control-character label checks and receipt-replacement/
byte-preservation regressions.
Both `prepare --out work/review-v7/fused-cuts` and
`verify --bundle work/review-v7/fused-cuts` succeeded on the real inputs.
After tightening cut-change verification invalidation in the HTML, a second
new bundle was prepared at `work/review-v7/fused-cuts-final`. The latest bundle,
`work/review-v7/fused-cuts-ready`, also rejects invalid multiline/control-containing
labels before an approval can be saved; use its `review.html` for human review.
Earlier bundles were preserved without modification.
All have 99 proposals, 198 tested cuts, 170 copied assets and zero approvals
(172 files per directory: assets, `bundle.json`, `review.html`).
All three directories are Git-ignored. No real human receipt, approved export or
training run was created. Their source-bound bundle ID is:

`bf453f83db964f7b611e83a11892385fa226a15fac15c810ec235e3672338de0`

```sh
python3 -B scripts/fused_cut_review.py prepare --out work/review-v7/fused-cuts-ready
python3 -B scripts/fused_cut_review.py verify --bundle work/review-v7/fused-cuts-ready
```

These exact paths now exist: another `prepare` to any of them intentionally fails
instead of overwriting it. Use another new directory for future preparation.
