# Training-data plan — Codex Bezae, BnF Grec 17, Trinity O.4.24

Created 2026-12-17 from the instructions in `README.md` in this folder.

## Goal

Acquire the manuscript images linked in `README.md`, parse and align the three
supplied diplomatic transcriptions, measure the current LeviathanText pipeline
(layout + local NOMIKOS OCR) against those transcriptions, use the observed errors
to improve recognition on this material with as few character errors as possible,
and preserve reproducible evidence for every number reported.

The three transcriptions are full-manuscript line-by-line diplomatic text, not
line-geometry files. The pipeline therefore needs: (1) exact page-image mapping,
(2) automatic line geometry, (3) a defined comparison metric, and (4) a way to use
correctly aligned line crops and labels for local model adaptation.

## Source inventory (verified before planning)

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

## Deliverables

- [x] `data/training.data/PLAN.md` (this plan, updated with execution status/results)
- [x] `data/training.data/images/{bezae,bnf_grec17,trinity_o424}/` — downloaded
      JPEGs (one per transcribed side), plus hash/URL/dimension manifest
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

## Phase 1 — Parse transcriptions and map folios

- [x] Parse each transcription into structured JSON: witness, folio, side, column,
      ordered physical lines, raw text, cleaned training label, contained editorial
      markers. Preserve raw text unchanged in `sources/transcriptions.json`.
- [x] Handle the Bezae `299r` missing `Col 1` header without losing its 33 lines;
      confirm every other page/column has non-empty text; record line-count
      statistics and full Unicode inventory.
- [x] Normalize folio keys only for image mapping (`003v`→`3v`; `007v Suppl`→`7v`),
      retaining original display folio names in outputs.
- [x] Write `scripts/transcriptions.py` and run it to produce the structured
      transcription plus a manifest of expected pages/canvases.

## Phase 2 — Acquire images from the three links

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
      manifest and scripts reviewable.

## Phase 3 — Metric definition and compliance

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

## Phase 4 — Baseline evaluation of the current program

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
- [x] Write baseline OCR JSONs and scores under the ignored working artifact folder
      (`.artifacts/training-data-2026-12-17/`) and summary metrics under
      `data/training.data/results/baseline.json`.

## Phase 5 — Error analysis and program improvements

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

## Phase 6 — Local NOMIKOS adaptation on the supplied transcriptions

- [x] Select a deterministic page-level split per witness (train/validation/test,
      e.g. 70/15/15 by sorted folio, keeping columns of one side together and
      keeping test sides untouched during fitting and epoch selection). Also reserve
      a small sanity check that CLI native inference matches the Python torch base
      model on identical crops.
- [x] Build training-line geometry and tensors using the program's own existing
      PAGE/crop/preprocessing path (nomikos-calamari 48-pixel line tensors) from
      automatic layout; accept a line pair only when detected row count and order
      support a reliable one-to-one alignment with the transcription. Record every
      accepted/rejected page and line. For editorial `[...]`/`{...}` restorations,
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
      - both witnesses/uploads for which images were available.
- [x] Export the best checkpoint to ONNX using the existing publisher exporter,
      create `nomikos-adaptation.json` + `training-receipt.json`, verify ONNX model
      hashes/codec metadata and that the unchanged CLI recognizes a held-out line
      with the package. Report the final error counts/CER and limitations (e.g.
      training subset size, editorial conventions, split leakage controls).

## Phase 7 — Verification and final report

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

## Explicit constraints

- Never edit the supplied transcription files in place; treat them as ground truth.
- Never use test-page references for model fitting or epoch selection.
- No paid cloud OCR/API calls; all recognition/adaptation is local CPU.
- Preserve prior artifacts and model packages; write new derived data under this
  folder or the new `.artifacts/training-data-2026-12-17/` directory.
- Report honest failures (download blocks, layout failures, low alignment counts)
  with counts rather than discarding failed pages.


## Execution summary (2026-12-17)

All plan phases completed. See `RESULTS.md` for:
- all 495 source images acquired and hashed (397 Bezae, 44 BnF Grec 17, 54 Trinity);
- baseline vs improved geometry vs locally adapted NOMIKOS packages on full pages and
  untouched physical-leaf test pages;
- full-page pooled letters CER **68.76% → 19.89%** across all 495 pages
  (Bezae 73.66→22.07%, Trinity 44.14→12.98%, BnF 87.91→17.27%);
- source changes in `Program.cs`, `ProjectionProfileLayout.cs`, `LayoutService.cs`,
  regression test, passing CLI/Layout/.NET/Python suites and independent C++ metric
  verification.
