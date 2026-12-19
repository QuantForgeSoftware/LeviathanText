# Versioned local NOMIKOS packages and spacing models

`versions.json` is the authoritative manifest with paths, model IDs, weight and
receipt SHA-256 checksums, and the training-only spacing model hashes.

- `models/{witness}-adapted/` remains **v1** for rollback. Its descriptor
  identifies `nomikos-training-data-*` and uses the original v1 receipts.
- `models/v2/{witness}-adapted/` holds the v2 descriptors and fitting receipts
  evaluated in `work/plan-review-5082532/` and the third/fourth cycle reports.
  The adapted ONNX weights are ignored by Git like the v1 weights; the descriptors
  and receipts remain tracked. Missing local weights can be re-exported from the
  recorded checkpoint receipts with `scripts/export_models.py`.
- `models/v3/bezae-adapted/` holds an experimental Bezae v3 candidate built from
  the rebuilt 354-side leave-target-leaf pair set (600-line, 3-epoch checkpoint,
  selected on whole-page validation and checked across three seeds). Its ONNX
  weights are ignored by Git and bound by the descriptor/receipt checksums; v3
  is not yet switched on in the default evaluation path pending fresh-leaf
  confirmation.
- `models/word-spacing/{bezae,bnf_grec17}-v2.json` are the two optional,
  training-only word-boundary logistic models for `image edition-draft
  --local-word-division`. They use no lexicon or passage lookup. Fit them from
  v2 references with `scripts/fit_spacing_model.py --witness <witness> --out <path>`;
  only training-leaf rows are used. Thresholds are add at probability >=0.70 and
  remove a single existing space at <=0.15. Trinity uses its original spacing.

Run `python3 -B -m unittest discover -s scripts -p 'test_*.py'` from
`data/training.data` to verify the manifest, descriptors, receipts and spacing
model hashes.
