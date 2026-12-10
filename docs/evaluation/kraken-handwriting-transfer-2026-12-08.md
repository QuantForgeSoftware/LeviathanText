# Kraken handwriting geometry transfer — 2026-12-08

We now accept explicitly machine-generated PAGE baselines through the local OCR workflow. This reuses our existing linear/piecewise rectifier and our existing recognizer; it does not bundle Kraken, Python, segmentation weights, or a new handwriting model. Native detection remains the default.

The 16-page frozen experiment yields 3,649/16,474 strict character edits (22.15%) with Kraken geometry and our recognizer, versus 3,747 (22.74%) for fixed native geometry. This is a mixed result: six pages improve, one ties, and nine regress. It does not qualify an automatic geometry replacement. In particular, GA1219 209r stays on the fixed native route: 47/938 edits (5.01%) versus 214 with imported Kraken geometry. No reference text is used to select a production route.

## What was extracted and what was rejected

We inspected Kraken 7.1.1, commit `a314f84f42da49a34079a4166305a7f378bb9c71`. Its [polygon extraction implementation](https://github.com/mittagessen/kraken/blob/a314f84f42da49a34079a4166305a7f378bb9c71/kraken/lib/segmentation.py#L1335-L1632) uses source-space polygon masking followed by rectification. Curved lines additionally use baseline arclength/perpendicular displacement and a bevelled mesh. Our native implementation uses an x-preserving vertical displacement and does not reproduce that full mesh.

The usable integration is PAGE interchange: retain Kraken's exact source-frame polygons, baselines, original IDs and order; bind them to the unchanged photograph/PAGE hashes; rectify with existing C# code; recognize locally. `--generated-by` explicitly records machine provenance, without pretending geometry was human-reviewed. The existing `--authored-by`/`--reviewed-page` workflow remains available. Legacy `authoredBy` is retained in schema v1 for compatibility; new `generatedBy` distinguishes generated inputs and flows into the optical receipt.

We also implemented and tested prewarp polygon masking as a separate candidate. It increased edits from 3,649 to 3,869, regressing 15 of 16 pages. We removed that candidate from production; its patch, binaries and outputs remain in ignored evidence. Hard polygon edges can discard useful ink, so the idea must not be described as a successful port. No model changes or paid/hosted calls were made.

The pinned source file has Benjamin Kiessling's 2019 Apache-2.0 header, matching its [repository license](https://github.com/mittagessen/kraken/blob/a314f84f42da49a34079a4166305a7f378bb9c71/LICENSE). No Kraken source code is copied or redistributed in this change. Downloaded reference source SHA256: `f310f8f4a67a34c6dff759618afb99186f5e3b144a2782bb78607084fe737a27`; LICENSE SHA256: `a8ad31b1c3f40dca5a84119351b8fa8ddc868edd77fad8a8ebf6d8f2d16fa4ae`.

## Reproduction

Supply an existing Kraken PAGE export with polygons and baselines in the photograph's coordinate frame. Use absolute paths and new output names:

```sh
dotnet src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll image supplied-baseline-manifest /absolute/kraken.page.xml /absolute/generated-baselines.json --generated-by 'Kraken / segmentation-model-version' --all-lines --image /absolute/page.jpg
dotnet src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll image ocr /absolute/kraken.page.xml /absolute/generated-ocr.json --image /absolute/page.jpg --package /absolute/local-model-package --format json --rectify-supplied-baselines /absolute/generated-baselines.json
```

Use repeated `--line <original-PAGE-id>` instead of `--all-lines` for an explicitly selected subset. This controls rectification selection; it does not delete other PAGE rows. Missing baselines, mismatched source hashes/vertices, inconsistent generator attribution, or mixed reviewed/generated declarations fail validation. Unsupported/healthy baselines retain the original crop. The experiment used the unchanged `nomikos-balanced-nt-local` package in `.artifacts/experiments/neon-8h-2026-12-06/unseen-mixed-adaptation/native-package`. All 669 frozen Kraken rows remained present: 570 linear rectifications, 4 piecewise, 95 ordinary crops.

## Benchmark and regression checks

Each score is NFC-normalized Unicode-scalar Levenshtein distance on LF-joined output versus the same full-page reference; no marginalia filtering or postprocessing. Frozen Kraken segmentation is shared between the imported polygon and rectified arms. Stock Kraken includes its own recognizer, so that comparison does not isolate geometry.

| Workflow | Edits / 16,474 | CER |
|---|---:|---:|
| Fixed native | 3,747 | 22.74% |
| Imported Kraken polygons, native recognizer | 4,017 | 24.38% |
| Imported Kraken baselines, native rectification/recognizer | 3,649 | 22.15% |
| Rejected prewarp mask | 3,869 | 23.49% |
| Frozen stock Kraken | 7,390 | 44.86% |

Rectification alone improves 14 pages versus the same imported polygon crops, ties 1 and regresses 1. The latter changes 91→94 edits. All per-page outcomes follow, including losses:

| Page | Fixed native | Imported polygons | Imported rectified | Rejected mask | Stock Kraken |
|---|---:|---:|---:|---:|---:|
| ga1219-209r | 47 | 258 | 214 | 233 | 420 |
| ga1219-220r | 68 | 301 | 284 | 306 | 460 |
| ga1219-206v | 88 | 146 | 142 | 171 | 392 |
| ga1219-218v | 184 | 285 | 276 | 293 | 456 |
| ga1320-220r | 307 | 388 | 325 | 339 | 476 |
| ga1320-239r | 336 | 302 | 276 | 275 | 476 |
| ga1320-217v | 325 | 353 | 330 | 351 | 519 |
| ga1320-238v | 308 | 308 | 308 | 309 | 525 |
| ga1242-131r | 198 | 222 | 193 | 198 | 511 |
| ga1242-141r | 277 | 350 | 326 | 331 | 640 |
| ga1242-130v | 229 | 242 | 226 | 232 | 545 |
| ga1242-140v | 298 | 376 | 304 | 323 | 614 |
| ga226-166r | 89 | 91 | 94 | 103 | 339 |
| ga226-180r | 497 | 145 | 111 | 143 | 323 |
| ga226-165v | 148 | 114 | 105 | 117 | 346 |
| ga226-179v | 348 | 136 | 135 | 145 | 348 |

Full CLI suite: 799 passed, 5 skipped, 0 failed. Focused manifest tests: 21 passed, including generated attribution and reviewed/generated flag isolation. Existing source-hash, geometry, bounds, duplicate-ID and no-overwrite tests remain active. Prior layout repair validation remains documented separately.

Evidence is retained under `.artifacts/experiments/kraken-handwriting-transfer-2026-12-08/`: `run.py`, `run_mask.py`, `summary.json`, `counts.json`, `masked-summary.json`, `masked-counts.json`, `rejected-mask.patch`, pinned binaries and each page's exact PAGE/manifests/optical JSON. This is a small frozen set, not evidence that imported geometry improves arbitrary pages.

The shipped `--generated-by` builder was then exercised on all 16 PAGE files with fresh OCR runs. All complete line records match the initial imported-rectified experiment exactly, and every receipt has verified generator/source/layout/manifest provenance (`generated-summary.json`, `generated-counts.json`, `run_generated.py`). The current build independently reran the existing GA1219 209r slope route: unchanged 22 rows and 47/938 edits.
