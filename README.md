<!-- Copyright (c) 2026 John Baima. SPDX-License-Identifier: Apache-2.0 -->
# LeviathanText

An independent Greek recognition and scholarly transcription platform — focused first on **Koine and Classical Greek manuscripts, papyri, and inscriptions**. C# backend, CLI, and training; TypeScript/Angular browser workspace. It is not a fork of Kraken and has no Kraken or Python runtime dependency. Interoperability is defined through documented public file formats (PAGE XML, TEI P5/EpiDoc, IIIF) only.

Created and maintained by **John Baima**. Project steward: **Quant Forge Software**.

## License and contributions

Original project software and accompanying project documentation are licensed under the [Apache License, Version 2.0](LICENSE), unless a file or directory identifies separate terms. See [NOTICE](NOTICE) for attribution and scope. Third-party dependencies and assets retain their own licenses. Dataset images, transcriptions, annotations and model weights require separately recorded rights; this software license does not grant blanket rights to them. User documents and outputs are not relicensed by using LeviathanText. Copyright notices, including historical “all rights reserved” wording, do not override the Apache grant for covered original project material.

John Baima leads the official project under [GOVERNANCE.md](GOVERNANCE.md). Code contributions require reproducible evidence of a bug correction, performance improvement or broader text support, with regression checks protecting existing functions, accuracy and performance. Read [CONTRIBUTING.md](CONTRIBUTING.md), certify the [DCO](DCO) with commit sign-offs, and use the [pull-request template](.github/pull_request_template.md). AI-assisted work is welcome under the same requirements. These contribution rules govern the official project and add no restrictions to the software license or independent forks.

## Architecture

| Package | Responsibility |
| --- | --- |
| `src/LeviathanText.Contracts` | Shared contract vocabulary: identifiers, scalar ranges, text layers/revisions, scholarly annotations, closed error codes, stage envelopes, confidence semantics (implements contract set `C0-0.4-draft`) |
| `src/LeviathanText.Core` | Domain behavior: Unicode scalar/grapheme machinery, NFC normalization with annotation offset mapping, revision chains with conflict semantics, coordinate-frame registration, stage validity, idempotent job protocol |
| `src/LeviathanText.Formats` | Native JSON persistence, diplomatic text export with mandatory loss reports, bounded PAGE XML (2013 + 2019), layered bounded TEI/EpiDoc round trips with source attachments and loss reports, bounded IIIF Presentation 3 import |
| `src/LeviathanText.Imaging` | SkiaSharp decode/crop/deskew with recorded transforms and coordinate mapping |
| `src/LeviathanText.Recognition` | CRNN + CTC line recognition (label set, greedy decoder, per-grapheme confidence) |
| `src/LeviathanText.Training` | Variable-width CTC trainer: train / best-checkpoint / resume / reload, synthetic dataset, PAGE-image corpus loader |
| `src/LeviathanText.Evaluation` | Canonical-equivalent scalar/grapheme CER, separate mark-error attribution, uncertainty coverage, page-level scoring (blank-region insertions, missed lines) |
| `src/LeviathanText.AI` | Provider-neutral proposals: schema-validating adapter, scripted test double, acceptance into L2 with provenance (L1 untouched) |
| `src/LeviathanText.Application` | Use cases: project service, interchange service, recognition pipeline |
| `src/LeviathanText.Infrastructure` | SQLite local store (schema-versioned) for projects and durable jobs |
| `src/LeviathanText.Api` | Versioned REST under `/api/v1` + server-sent events for job progress |
| `src/LeviathanText.Worker` | Independently launchable durable job runner (leases, heartbeats, bounded retries) |
| `src/LeviathanText.Cli` | Local CLI — no web server required |
| `web/` | Angular 20 workspace: collection list, surface view (diplomatic + loss report), polytonic rendering checks |

## Build and verify

```bash
dotnet restore
scripts/verify-engineering.sh              # build + selected non-fitting C# suites
```

The engineering command records logs, TRX results and its exact filter in a fresh
receipt directory (`--results <new-directory>` selects it; `--no-build` reuses an
existing Release build). It explicitly disables fitting/corpus/locked flags and inherited live Ollama opt-in,
excludes the six audited fitting classes and all pilot workflows, and includes
the pure managed test-policy and output-reservation controls.
The mixed ML project runs only two explicitly audited pure LabelCodec classes;
its model/training tests are not selected. Some inference/lifecycle tests load generated or existing
fixtures; the live Ollama test is forced off by this entry point. This is functional evidence,
not a Greek accuracy or complete-suite acceptance claim.

Audited generated fitting and real-corpus ML/Pilot entry points now use independent
discovery-time capabilities: exact `LEVIATHANTEXT_RUN_FITTING=1`,
`LEVIATHANTEXT_RUN_CORPUS=1` and `LEVIATHANTEXT_RUN_LOCKED=1` for the capabilities
each selected method needs. Disabled tests skip before constructors and theory
data providers. These flags do not grant authorization; the source audit is not a
compiler-proved guarantee for every future test. Explicit experiments also require
`LEVIATHANTEXT_TEST_OUTPUT_DIR`, an existing physical absolute container under
`.artifacts/experiments` or OS temp; each run reserves a fresh child and never
reuses historical reports/models. Pilot fixture copying is corpus-opt-in at build
time; default builds do not erase files copied by an earlier opt-in build.

`P01LineDataset.Load` now loads train/dev contents only. Reserved contents require
explicit `LoadPartitions(..., DatasetPartitionAccess.TrainDevAndLocked, ...)` and
separate authorization. A reserved count of `null` means not loaded, distinct from
a measured zero; old manifests with integer counts remain readable.

`dotnet test LeviathanText.slnx` includes synthetic fitting and dataset-backed pilot
entry points when their capabilities are enabled; it is not the audited engineering
selection above. Enable fitting and dataset capabilities only for an authorized experiment. For the Angular workspace, run `npm ci`, `npm run build`
and `npm test -- --watch=false --browsers=ChromeHeadless` in `web/`.
Run `npm run verify:consumers` there to exercise the actual Angular CLI dependency
consumers covered by the bounded glob/minimatch security overrides, using offline
generated fixtures. The script cleans its own temporary directory; pass
`-- --results-dir /absolute/new-directory` to retain results in a fresh directory.
See [the security update evidence](docs/evaluation/npm-security-update-2026-11-05.md).
Development script
checks use `python3 -B -m unittest discover -s scripts/tests`; Python is not a product
runtime dependency.

## CLI (local, offline)

```bash
dotnet run --project src/LeviathanText.Cli -- --store pilot.db project new "Pilot corpus"
dotnet run --project src/LeviathanText.Cli -- --store pilot.db import page <projectId> page.xml
dotnet run --project src/LeviathanText.Cli -- --store pilot.db import tei <projectId> record.xml page.jpg
dotnet run --project src/LeviathanText.Cli -- --store pilot.db import iiif <projectId> manifest.json
dotnet run --project src/LeviathanText.Cli -- migrate inventory <existing-tree> --out inventory.json
dotnet run --project src/LeviathanText.Cli -- --store pilot.db layout detect <projectId> <surfaceId>   # auto layout (never overwrites)
dotnet run --project src/LeviathanText.Cli -- --store pilot.db export diplomatic <projectId> <surfaceId>   # loss report on stderr
dotnet run --project src/LeviathanText.Cli -- --store pilot.db export tei <projectId> <surfaceId>
dotnet run --project src/LeviathanText.Cli -- validate tei record.xml --strict
dotnet run --project src/LeviathanText.Cli -- --store pilot.db export training <projectId>   # L1-only labels + annotation status
dotnet run --project src/LeviathanText.Cli -- --store pilot.db recognize surface <projectId> <surfaceId> --package <model-package-dir>
dotnet run --project src/LeviathanText.Cli -- --store pilot.db recognize surface <projectId> <surfaceId> --package <model-package-dir> --guarded-layout-recovery
```

Add `--guarded-layout-recovery` to `recognize surface` or `recognize project` on a fresh single-column project to compare guarded primary, original, contrast, paper-grid, source-supported row-gap repair and sloped-body candidates by raw grapheme confidence before saving L0 readings. Row-repair candidates require sustained foreground ink and use a 4% repair gain threshold with a 1.75× minimum row-gap ratio; the general challenger threshold remains 7%. Multi-region column layouts, manual layouts and surfaces with existing edits keep their current geometry and column route. The same guard is available on `layout detect`.

The IIIF importer accepts local Presentation 2 and 3 manifests. Add `--pages` for a manuscript to give each canvas its own selectable page in the publisher's order. Remote captures are fetched into a checksummed local cache when an analysis stage first needs them, so later runs work offline.

The benchmark CLI can run Nemotron Parse against local manuscript crops using pinned MLX on Apple Silicon. [Adapter, replay commands and Greek manuscript results](docs/evaluation/nemotron-greek-manuscripts-2026-11-30.md)

A local Greek LoRA pilot includes reusable weights and a four-way OCR comparison on all 803 labeled lines of held-out Stavronikita 79. [Fine-tuning results and model loading instructions](docs/evaluation/nemotron-greek-lora-pilot-2026-11-30.md)

### NOMIKOS Greek handwriting recognition

**NOMIKOS Greek HTR (Calamari)** by **Astha Gupta and Krrish Agarwalla** transcribes Byzantine Greek line images. LeviathanText runs the authors' ONNX checkpoint on the local CPU. In the web workspace, choose **NOMIKOS Greek HTR (Calamari) by Astha Gupta and Krrish Agarwalla** in the surface recognition model picker. For a full page, supply line geometry or use the CLI's `--mode segment`.

```bash
dotnet run --project src/LeviathanText.Cli -- models install-nomikos
dotnet run --project src/LeviathanText.Cli -- image ocr line.png result.txt \
  --mode line --package "$HOME/.leviathantext/models/nomikos-greek-calamari"
```

Use `--format page` or `--format alto` for an XML transcription with model and author metadata. LeviathanText preserves these readings as L0 raw recognition when it imports the file again.

The installer verifies the original `best.onnx` at revision `f281965c2828df55f1b59cea70485cbec345bf86` and saves it with the authors' notice and project license. Use `--from /path/to/best.onnx` for offline installation or `--models-dir` to match a custom server model directory. The authors release NOMIKOS under Apache 2.0. The separate Hugging Face repository hosts the checkpoint and its model card. This revision lists no separate weight license. [Upstream license and attribution](https://github.com/kkkamur07/nomikos/tree/38e6a0a15c4d1652bc8f0cc7551ada9a07289696) · [Pinned model release](https://huggingface.co/nomikos-project/greek-htr-calamari/tree/f281965c2828df55f1b59cea70485cbec345bf86)

#### Private NOMIKOS adaptations

Use an explicit `--package` directory to open a local fine-tune exported with the NOMIKOS Calamari ONNX input and codec metadata. Put its graph in `adapted-nomikos.onnx` and its training receipt in `training-receipt.json`. Create `nomikos-adaptation.json` beside them. Record both SHA-256 digests and set `classes` to the exported codec size including the CTC blank. Keep the prepared directory outside your published model package.

```json
{
  "formatVersion": 1,
  "modelId": "nomikos-basel-local",
  "baseWeightsSha256": "ad92239e4c66096c833ae70c756529212adf10472fbe3ce1b558baa18a24006b",
  "weightsSha256": "<sha256 of adapted-nomikos.onnx>",
  "trainingReceiptSha256": "<sha256 of the training receipt>",
  "classes": 267
}
```

```bash
leviathan image ocr layout.page.xml readings.json --image page.jpg \
  --linetype auto --format json --package /path/to/private-nomikos
```

The CLI prints the upstream authors' attribution and the training-receipt digest. JSON results carry the local model ID, both digests and attribution. Raster-to-PAGE and ALTO exports identify the local model and checkpoint version. [Local adaptation benchmark](docs/evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md#local-nomikos-adaptation-on-the-original-basel-pages)

To offer a trusted private adaptation in the web workspace, place its three files in a dedicated subdirectory of `LeviathanText__Models__Directory`. Configure the API and worker to use the same model directory. Select the adaptation in the surface recognition picker or when queuing OCR for selected pages. The model choice identifies the base NOMIKOS authors and the training receipt. The worker checks the queued package against the installed files before saving raw readings. Install a revised checkpoint under a new directory name if you want existing queued jobs to continue using the earlier version.

On native Apple Silicon, set `LeviathanText__Recognition__ContextualConcurrency=2` when launching the API, worker, or CLI to opt in to two callers sharing one local contextual model session. The option applies to eligible contextual batches of at least 32 lines, and the process allows one extra caller at a time. Recognition keeps source line order when saving its results. The default is serial.

A private graph can include the `leviathan_ctc_character_trigrams_v1` metadata field to enable character-context decoding. The field contains integer tuples `[older, previous, label, count]` from the fitting corpus in the graph's codec. The start context is `[-2, -1]`. Graph verification covers the context counts as well as the weights. The recognizer takes confidence values from the optical alignment, and uses greedy optical decoding for long outputs that exceed the contextual work budget. [Vienna native and supplied-line results](docs/evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md#december-7-eight-hour-competitive-follow-up)

For reviewed PAGE lines with curved baselines, generate a source-bound manifest and opt into the guarded retry with a local NOMIKOS package.

```bash
leviathan image supplied-baseline-manifest layout.page.xml review.json \
  --image page.jpg --authored-by 'Page reviewer' --reviewed-page
leviathan image ocr layout.page.xml readings.json --image page.jpg \
  --format json --package /path/to/local-nomikos \
  --rectify-supplied-baselines review.json --guarded-baseline-retry
```

The retry resamples a reviewed curve when steep segments block piecewise rectification. It can trim endpoints that run at most 32 source pixels outside the contour. The usual slope, extent, and source-frame checks still apply. The JSON identifies each accepted retry and its optical crop. The supplied PAGE, image, and existing output files are preserved.

### Greek New Testament passage identification

On a surface believed to contain Greek New Testament text, open **Identify a New Testament passage** and choose the saved diplomatic reading or raw OCR. The lookup runs locally against the [Patriarchal Greek New Testament reference](data/new-testament/README.md). For an incomplete surface it analyzes the longest contiguous saved reading and shows how many lines were included.

```bash
leviathan new-testament identify manuscript-reading.txt
leviathan image ocr manuscript.jpg result.json --new-testament
```

Open **Change project GNT base text** in the lookup panel. Choose **Use my GNT reference**, enter the edition and version, select a UTF-8 TSV file, and click **Save project GNT base text**. The app uses the saved reference for every manuscript page in the project, including after you reopen it. Project editors can replace the reference or save the bundled Patriarchal GNT to restore the default. Results show the edition, verse count and SHA-256. The lookup preserves saved OCR and diplomatic text.

Custom references use one verse per row: OSIS NT book code, chapter, verse and Greek text, separated by tabs, without a header. Locations must be unique and increasing within each book; keep each book together. A subset is allowed and its verse count is reported. Inputs are limited to 4 MiB and 20,000 verses. [Format and provenance](data/new-testament/README.md)

Use the same reference with CLI lookup, image OCR metadata and review commands:

```bash
leviathan new-testament identify manuscript-reading.txt --reference my-gnt.tsv --reference-name 'Edition and version'
leviathan image ocr manuscript.jpg result.json --new-testament --reference my-gnt.tsv --reference-name 'Edition and version'
leviathan new-testament assist raw-ocr.json review.json --reference my-gnt.tsv --reference-name 'Edition and version'
leviathan new-testament apply raw-ocr.json review.json assisted.json --reference my-gnt.tsv --reference-name 'Edition and version'
```

`apply` requires the exact reference bytes and edition name used to prepare the review. If either changes, prepare a new review. Comparing against another edition changes which readings are flagged, not the observed manuscript text. [Runtime-reference validation](docs/evaluation/new-testament-runtime-reference-2026-12-08.md)

The JSON output retains the observed text and adds `newTestament` with the reference edition, likely verse range, similarity, and possible additions, omissions, and substitutions. The lookup tolerates scriptio continua and differences in case, accents, and punctuation. It preserves the original readings and exact observed excerpts. An ambiguous or weak match returns `match: null`. Check differences against the image to distinguish textual variants from OCR errors and spelling differences.

The saved-OCR evaluation reports citation accuracy, abstentions, and variant flagging across 23 sides from six unseen witnesses. [Evaluation](docs/evaluation/new-testament-lookup-unseen-2026-12-07.md)

To use the reference during OCR correction, prepare an image-review file from saved raw OCR JSON:

```bash
leviathan new-testament assist raw-ocr.json review.json
# Review the differences against the manuscript image and edit review.json.
leviathan new-testament apply raw-ocr.json review.json assisted.json
```

Every difference starts as `unreviewed` and preserves the observed reading. Set `decision` to `keep` to retain a manuscript reading, or to `correct` with explicit `replacement` text and an `imageEvidence` note after checking the image. Corrections also require `review.reviewedBy`. A correction may differ from the reference edition; copy only what the image supports, preserving case, marks, spacing and line breaks. The reference alternative is never applied automatically.

The result contains the complete original OCR document under `rawOcr`, a separate `assisted.lines` reading, and the review decisions. Source-file and reference hashes bind the review to its inputs. Existing outputs are refused. This local CLI workflow changes no project revisions and makes no new model requests. [Review format, examples and validation](docs/evaluation/new-testament-assisted-review-2026-12-08.md)

### Gemini 4 Neon for Greek manuscript lines

Choose **Gemini 4 Neon** in the surface model picker, or pass `--model gemini-4-neon` to the CLI. This sends full-resolution line images to the configured cloud provider and can incur inference charges. The recognizer transcribes the Greek as written, including accents, case and punctuation, and records the result as L0 raw recognition with model and provider information. Neon supplies no character confidence scores.

```bash
leviathan models configure-neon --provider google --default
leviathan image ocr line.png transcription.txt --mode line --model gemini-4-neon
leviathan recognize surface <projectId> <surfaceId> --model gemini-4-neon
```

For Google's API, set `GEMINI_API_KEY` or `GOOGLE_API_KEY` in the environment of the process running OCR. For OpenCode Console, use `--provider opencode` and `OPENCODE_API_KEY`. To share a credential between the CLI, API and worker under the same OS account, pipe the key to `models configure-neon` with `--key-stdin`. On macOS this saves it in an owner-only file under `~/.leviathantext/neon/`. [Google Gemini API](https://ai.google.dev/api/generate-content) · [OpenCode Console models](https://opencode.ai/docs/console/models)

`--default` selects Neon when a CLI OCR command omits the model and preselects it in the web picker. Run the configuration command again without `--default` to clear that preference. An explicit `--package` selects a local recognizer. For queued surface or project recognition, submit `"model": "gemini-4-neon"` in the job request.

#### Lowercase edition drafts

Generate a separate editorial preview from image OCR JSON. Use `--lowercase` on its own for a local case conversion. Add `--word-division` to send the line text to the configured Neon provider for proposed spaces.

```bash
leviathan image segment-ocr manuscript.jpg raw.json --model gemini-4-neon --format json
leviathan image edition-draft raw.json draft.json --lowercase --word-division
```

The draft carries the original line text, geometry, proposed space positions, and source file hash. A proposal must reproduce every source character when its inserted spaces are removed. Invalid proposals use the lowercase-only reading. The draft records provider failures, successful response token counts where available, and each line's outcome. Use `--fail-on-provider-error` with `--word-division` when an automated comparison requires all provider batches to complete. Add `--neon-usage` to the JSON image OCR command to retain provider-reported OCR token counts as well.

For proposals collected separately, use `--word-division-file proposals.json` with `--lowercase`. Supply a JSON array with one string for each OCR line in source order, including empty lines. The same validator checks each entry, and the draft records the proposal file's hash and its external provenance.

#### Local word division

Run `leviathan image edition-draft raw.json spaced.json --local-word-division model.json` with a fitted Greek spacing model. It uses the saved raw OCR locally and preserves its case, accents, punctuation, line geometry and source file. The draft records the model checksum and the Unicode scalar offsets of inserted and removed spaces. For Bezae and BnF Grec 17, the current training-only logistic models are versioned under `data/training.data/models/word-spacing/{bezae,bnf_grec17}-v2.json` with checksums in `data/training.data/models/versions.json`; Trinity O.4.24 retains its original spacing. `data/training.data/scripts/fit_spacing_model.py` refits both models byte-for-byte from training-leaf rows only, and `scripts/verify_spacing_workflow.py` checks hashes, row geometry/order, non-space equality and reversible offsets. The Bezae pilot fitted and calibrated the model on later leaves. [Held-out results](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=117)

#### Welsby’s edition of John

Use this optional profile when preparing a draft in the conventions of Alison Welsby’s Family 1 edition. It preserves case unless you add `--lowercase`. It can also render lines with validated word-division proposals.

```bash
leviathan image edition-draft raw.json welsby-draft.json --edition-profile welsby-john
```

The profile removes grave, acute, circumflex, smooth breathing and rough breathing marks on Greek letters (U+0300, U+0301, U+0342, U+0313 and U+0314). It omits an explicit punctuation set (U+002E, U+002C, U+003B, U+003A, U+0021, U+003F, U+0027, U+0022, U+2026, U+00B7, U+0387, U+037E, U+2019, U+2018, U+201C and U+201D) and represents final sigma as σ. Hyphens, spaces, overlines, diaereses, iota subscripts and brackets are preserved. The draft records the profile and casing choice alongside the original OCR text. [Welsby’s transcription conventions](https://etheses.bham.ac.uk/id/eprint/3338/1/Welsby12PhD.pdf#page=14)

#### Codex Bezae sigma drafts

Use `--edition-profile bezae-sigma` with `--lowercase` to render Greek lunate sigma as σ or ς. Use `--edition-profile bezae-sigma-latin-c` for OCR output that also uses Latin `c` for the Greek glyph. The latter maps `c` inside otherwise Greek words alongside the Greek lunate form. Standalone aliases and words with other Latin letters are preserved after lowercasing. Each draft retains its original text, layout, and validated word-boundary offsets.

```bash
leviathan image edition-draft raw.json bezae-draft.json --lowercase --edition-profile bezae-sigma-latin-c
```


In the line editor, use **Edition draft** to preview the current raw OCR beside its lowercase draft. The optional Neon word-division action sends that line’s text to the configured provider and checks that proposed word spaces preserve the source. The provenance JSON records the source revision and boundaries. Accept the proposal to create an editorial revision.

For a page scan with a visible edge from the opposite leaf, OCR accepts explicit `--target-leaf-right` and `--header-top` fractions. The first excludes rows that start beyond the chosen right edge. The second moves rows centered within the chosen top band ahead of the other rows while retaining their relative order. For example, use the following on the Bezae scans tested in the report.

```sh
leviathan image ocr page.xml draft-ocr.json --image page.jpg --model gemini-4-neon --format json   --target-leaf-right .95 --header-top .12
```

The CSNTM evaluation tracks LeviathanText’s native line detection against the released eScriptorium workflow. [Line-detection evidence](docs/evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md#leviathantext-line-detection)

#### Recover fused bands in a single-column scan

Use `--recover-fused-bands` with a learned layout package to check for an unusually tall final crop before recognition. Where projection separates the fused region into smaller crops, LeviathanText uses those crops and keeps the preceding learned layout. It can also recover a clipped first line when a projection crop covers that edge.

```bash
leviathan layout detect <projectId> <surfaceId> --model <layout-package> --recover-fused-bands
leviathan image recover-layout learned.json projection.json recovered.json
leviathan image recover-layout learned.json projection.json checked.json --guarded
```

The second command applies the same geometry rule to two saved OCR or edition-draft JSON files. Recovery checks that the recorded capture SHA-256 digests match. For legacy files missing a capture digest, use `--allow-legacy-unverified-capture` after independently checking that both files came from the same image and coordinate frame. Any recorded image name must match in both files. Edition drafts must use the same profile, case policy and local word-spacing model checksum when present. The command copies whole rows, records both input hashes and the selected row indices, and runs without an OCR call. [Basel replay and limits](docs/evaluation/csntm-greek-htr-2026-12-01/Basel-fused-band-recovery-2026-12-04.md)

Use `--guarded` to try the conservative Greek-only check on saved readings. It keeps the learned layout when the replacement creates a gap longer than one median learned crop height or lacks evidence that it removes a duplicated passage. The output records the decision and preserves the text of every selected row. [CSNTM replay and limits](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf)

For a fresh single-column surface, try the local experimental split rule with `--split-fused-lines`. For an existing single-column surface, use the read-only review command to locate potentially fused lines. It reports stable line IDs and their one-based positions. Open those lines in the existing geometry editor to inspect and split them with the source pixels visible.

```sh
leviathan layout detect <projectId> <surfaceId> --model <layout-package> --split-fused-lines
leviathan layout review-fused-lines <projectId> <surfaceId>
```

`--recover-edge-lines` can be used along with `--split-fused-lines` to test local recovery at the ends of a regular run of text. It uses neighboring line spacing and local ink evidence. This is an opt-in extension to the splitter.

Use `--recover-periodic-lines` together with both local layout flags to test a fallback for a page where detection left very few usable lines or fused a large part of the body. It looks for regular line spacing supported by ink across the page. The CLI lists stable IDs for retained crops that need review.
If periodic recovery detects zero lines, you can run another layout pass on the same surface.

With those three flags, add `--recover-first-line` to check immediately above the final layout for a missed first line. It can prepend one candidate based on the spacing and ink profile of the neighboring lines while retaining the existing crops.

For a single-column page, add `--alternate-model <layout-package>` alongside `--model <primary-package>` to try both layouts on the same image. The CLI keeps the alternate when the new crop sequence is regular, represents the useful primary rows, and supplies evidence of missing positions. It reports the selected layout and reason. Both models use the same recovery flags. The comparison runs locally and saves only the selected geometry. [82-folio validation](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=18)

With an alternate detector trained on tilted pages, add `--alternate-on-fused-slope` to try it on single-column pages with a likely fused crop and coherent writing slope. The CLI completes the requested line recovery on the primary first. It runs the alternate detector when a primary crop is more than twice the median height and the writing slope reaches one degree. To select the alternate, it requires at least as many crops and a shorter tallest crop. The CLI reports `fused-slope` when it selects the alternate. This is an experimental local option. [Paired scan evaluation](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=53)

Add `--preserve-primary-rows` with `--alternate-on-fused-slope` to retain a taller primary crop when both detectors find the same ordinary writing line and the alternate cuts further into it. The alternate still supplies the recovered rows. The CLI appends `preserved-primary-rows` to the layout method when it keeps any primary crops.

Add `--recover-body-lines` after the four local recovery flags to try a page-wide recovery pass for severely fused or missing rows. It checks one detected writing area for a long sequence with consistent spacing and ink valleys supported across the page. A successful pass replaces the chosen crop sequence before saving the layout. Review the resulting crops before transcription, especially where lines curve or cross the margins. [Evaluation on severe omissions](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=19)

For a single-column scan with wide borders, try `--isolate-writing-area` to run learned line detection inside the visible writing width. The CLI compares the result with full-width detection. It keeps the full-width layout when the isolated image yields zero crops or loses at least four crops and more than 15% of the full-width count. This option runs two local detection passes per model and exports coordinates in the original image. [Writing-area isolation evaluation](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=26)

In the workspace, use **Detect layout with line recovery** on the primary capture of a fresh single-column page. With a learned layout model configured for its surface kind, this runs the local split, edge, periodic, first-line and page-wide recovery passes with guarded writing-area isolation. The geometry editor reloads the saved lines and lists candidates marked for review. [Local workflow results](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=27)

To offer a trusted local detector as an optional layout profile, configure `LeviathanText__Layout__Profiles__codex-page__vienna__Directory` with its package directory, containing `model.pt` and `layout-metadata.json`. Change `vienna` to your chosen profile ID. Set `...__Label` to the name users should see and `...__Recovery` to `split-edges` if the validated recipe uses fused-line splitting and edge recovery. Restart the API after updating a package or its recipe. On a blank page with a primary capture, select **Load installed layout profiles**, choose the profile, and use **Preview profile layout**. **Save profile layout** checks the profile version, displayed source bytes and proposed geometry before committing.

For horizontal single-column manuscripts, `...__Recovery=single-column-writing-area` adds writing-area isolation and the periodic, first-line, and body-line recovery used by the corresponding CLI options. Preview the result on each manuscript before queuing a batch. The profile reads the original capture and returns coordinates in its original frame.

For a named batch, configure the same profile directory and recovery setting in the Worker. Select up to 12 blank pages of one kind with verified local captures. Open **Named layout for selected pages**, load the profiles, choose one, and select **Queue named layout**. The job binds the selected profile version and source identities. Each page shows its own outcome, including **No lines available** when the detector finds an empty page. [Named batch verification](docs/evaluation/named-layout-batch-2026-12-06.md)

For two columns with a clear gutter, use **Detect two columns** on the primary capture of a fresh page, or pass `--columns` to `layout detect`. Both the learned and projection detectors save two editable regions in reading order when they can separate the columns. Add `--rtl-columns` in the CLI to read the right column first. When the workspace cannot separate the columns, the page stays available for another layout attempt. The CLI falls back to its ordinary layout. [Two-column evaluation](docs/evaluation/layout-columns.md)

If the workspace cannot separate the columns, use **Set column gutter**, position the guide on the capture, then choose **Detect using gutter**. A learned layout model must be configured for that page type. In the CLI, pass `--columns --model <package> --column-gutter X`, where `X` is measured in pixels from the left edge of the original image. Leave at least 5% of the image width on each side. The page stays available for another attempt if either side has fewer than two detected rows.

For three or four columns, choose the column count and place the guides from left to right, or use **Suggest gutters** on the displayed scan. Review the suggested positions and adjust them before detecting lines. The CLI uses `--columns --model <package> --column-gutters X1,X2[,X3]`. Every column needs at least 5% of the image width and two detected rows. Add `--rtl-columns` in the CLI to reverse column order while keeping rows top to bottom.

On a fresh capture, **Search for writing columns** tries four and three regular writing columns before the learned two-column layout, including tilted gutters. In the CLI, use `--columns --model <package> --check-four-columns --check-three-columns --recover-tilted-gutter`.

For a tilted or narrow gutter, add `--recover-tilted-gutter` alongside `--columns` and an explicit learned `--model`. This experimental fallback checks for a low-ink path through several parts of the page and keeps the split when both columns yield enough lines. [Tilted-gutter evaluation](docs/evaluation/layout-columns.md#tilted-gutters)

Use `--trim-horizontal-margins` with single-column detection when wide line crops include the page edge or neighboring writing. It trims eligible crops to the detected writing area and keeps their vertical bounds and reading order. [Measured results at the ordinary image budget](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=25)

For a body layout recovered at native resolution, export PAGE XML and generate a local slope manifest. This uses the original photo and the exact exported rectangles. The command writes a manifest when there is enough ink evidence for a correction.

```sh
leviathan image body-slope-manifest layout.page.xml slopes.json --image page.jpg
leviathan image ocr layout.page.xml draft.json --image page.jpg --package /path/to/local-nomikos \
  --format json --local-slope-manifest slopes.json
```

For an untranscribed single-column PAGE layout with several fused groups across sloping writing, try `image recover-sloped-body`. It writes a separate PAGE layout and a matching local slope manifest when the scan supports a regular sequence of distinct body lines. Review the recovered rows against the image before using the result.

```sh
leviathan image recover-sloped-body layout.page.xml recovered-body --image page.jpg
leviathan image ocr recovered-body/layout.page.xml draft.json --image page.jpg \
  --package /path/to/local-nomikos --format json --local-slope-manifest recovered-body/slopes.json
```

Append `--trim-facing-leaf` to `image recover-sloped-body` when the recovered crops include writing across the gutter. The option narrows the recovered crops only when the image supports a continuous gutter and a clearly wider writing body. It keeps the recovered rows, vertical bounds, and slope correction. The original command produces full-width crops by default.

Use `--paper-supported-grid` on an untranscribed single-column PAGE layout when shadows, dark margins, or sloping writing have left large gaps in the detected rows. The command looks for regularly spaced writing across the lighter paper. It writes a separate layout and slope manifest only when it finds at least two additional supported rows and every proposed crop stays in the valid source frame. Inspect the new rows before using them for recognition. The larger handwriting transfer tests and the exact Duke comparison are in the [CSNTM supplement](docs/evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md#december-7-eight-hour-competitive-follow-up).

The project workspace also has **Review possible fused lines** beside the geometry editor. It checks the active capture and links to existing lines without changing their geometry or readings.

Use the Neon batch preview with the original image, PAGE layout and a local archived run to check which ordered calls already have compatible saved readings. Set the batch size to the historical setting when checking an experiment that grouped crops before OCR. The JSON gives archive hits, misses, ambiguous hits and token estimates using the saved receipts. The preview itself makes zero provider requests.

```sh
leviathan image neon-preview layout.page.xml --image page.jpg --archive ./direct-google-confirmatory --batch-size 8
```

Add `--reuse-batches` to preview a new partition that preserves crop order while looking for more exact saved batches. This reports a mixed replay plan for the proposed partition.

The preview records SHA-256 fingerprints for the current image and layout and for matched archive inputs. `archiveCoverage.compatibleBatchesForCapture` counts verified records for the current image, provider and optical contract, including duplicates and conflicts. The two uncached crop counts distinguish crops whose exact PNG is present anywhere in the compatible archive from crops absent from it. Replay requires a complete ordered request. `reusableBatches` and `ambiguousBatches` report those full requests.

Use `image neon-replay` to write OCR JSON from verified saved batches and run an explicit local recognizer package for the remaining crops. Each output row records whether it came from the archive or the local model. The replay makes zero provider requests. Apply an edition profile separately when the source needs one.

```sh
leviathan image neon-replay layout.page.xml replay.json --image page.jpg --archive ./direct-google-confirmatory --package /path/to/local-nomikos --batch-size 8 --reuse-batches
```

On a future Neon OCR run, add `--neon-capture --format json` and use a new output file ending in `.neon-ocr.json` to save reusable batch receipts. Put the file in the archive directory used by preview and replay. The receipt records the request and crop fingerprints, output hash and token usage. Capture saves successful batches as they complete. If a run stops before publishing the page, use its output directory as `--archive` in `image neon-preview` or `image neon-replay` to recover verified batches before rerunning anything. A batch interrupted before its receipt is saved may still have incurred a charge.

When an archive covers every placed line on the current capture, restore exact saved Google Neon readings directly into the project with `recognize surface`. The command verifies the source image and the ordered optical crops before it appends raw model readings (L0) to the existing line IDs. It preserves editorial revisions and reapplying the same verified readings adds no duplicate revisions. Replay stops if complete batch groupings disagree about any reading. This route uses the local archive and makes zero provider requests. To export a review CSV during replay, choose a new file with `--review-queue` on a local filesystem that supports hard links on macOS and Linux. If CSV publication fails after replay, the CLI confirms the saved readings. Retry the same command after resolving the export error.

```sh
leviathan recognize surface <projectId> <surfaceId> --neon-archive ./direct-google-confirmatory
```

#### Export a layout to a new receiving document

Upload the source image to the receiving document and use its registered filename. The standard PAGE 2019 export includes region order, line geometry, and any current diplomatic readings (L1).

Open the primary image view and choose **Download PAGE XML using** the displayed filename when the workspace identifies one registered image. If the receiving document uses a different filename, open the filename form and enter that name. The command line offers the same export.

To download several layouts together, check up to 12 pages with saved lines and choose **Download selected PAGE ZIP** in the collection. The archive contains one standard PAGE XML file per selected page, with the saved diplomatic readings and the existing image basename.

```sh
leviathan export page <projectId> <surfaceId> --standard-layout page.jpg > layout.page.xml
```

The exported points are rounded to the nearest source pixel. The document uses stable XML-compatible IDs derived from the native IDs. Keep the plain `export page` output for exact subpixel OCR replay.

#### Send machine readings back to eScriptorium

Start with the existing eScriptorium page image and its PAGE XML. In the workspace, upload the image with its original filename, open the blank page, then choose **Upload PAGE XML** and **Attach PAGE layout**. You can also use `leviathan import page`. Run `recognize surface` on that imported layout. Use the exact filename registered in eScriptorium and the stored identity of the model that produced the raw readings. For direct Google Neon, the command is:

```sh
leviathan export page <projectId> <surfaceId> --escriptorium page.jpg --raw-model gemini-4-neon@greek-lines-v1-google > machine.page.xml
```

From the workspace's primary image view, expand **Download machine PAGE for eScriptorium**, choose the stored model, enter the registered image filename, and download the XML.

Import the file into the same eScriptorium document under a new transcription name with override disabled. The filename must uniquely identify the destination page, and that page must retain the original line IDs and geometry. Start from a fresh PAGE export if the destination layout has changed. The handoff requires the retained source attachment and unchanged line and region geometry in integer pixels. It exports the latest raw reading for the selected model on each line. Explicit blank readings are retained in the XML. eScriptorium v26.10 leaves those rows without a machine transcription record. [Verified eScriptorium handoff](docs/evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md#page-handoff-to-an-existing-escriptorium-document)

## End-to-end smoke

```bash
scripts/pilot-demo.sh /tmp/lt-demo   # import → train → recognize → exports → backup
```

## HTTP API

```bash
dotnet run --project src/LeviathanText.Api
# projects: GET/POST /api/v1/projects, GET /projects/{id}
# ingestion: POST /projects/{id}/import-page | import-tei | import-iiif | import-image | import-pdf | import-legacy (ALTO/hOCR + image)
# search/QA: GET /projects/{id}/search?q=&mode=literal|base; GET /projects/{id}/profile-report
# review: GET /projects/{id}/review-queue[?surfaceId=] (persisted L0 confidence order)
# layout: POST /surfaces/{id}/detect-layout; PUT /surfaces/{id}/reading-order; PUT /regions/{id}/line-order
# transcription: GET/POST /lines/{id}/revisions, GET /lines/{id}/annotations, POST /lines/{id}/annotations
# geometry: PUT /lines/{id}/geometry; POST /surfaces/{id}/lines; DELETE /lines/{id}
# exports: GET /projects/{id}/surfaces/{sid}/diplomatic | tei[?report=true] | alto | hocr | searchable-pdf
#          GET /projects/{id}/training-export | bundle (zip with manifest) | lines.csv | crosswalk
# provenance/audit: GET /projects/{id}/crosswalk[?lines=true|fragments=true]
#                   GET /projects/{id}/integrity[?format=csv] | overlap[?format=csv]
#                   GET /projects/{id}/word-boundaries
# fragments: GET/POST /surfaces/{sid}/fragments
#          GET /projects/{id}/attachments/{id} (retained original markup)
# sessions: POST /sessions, POST /sessions/{id}/heartbeat, DELETE /sessions/{id},
#           GET /sessions[?surfaceId=], GET /surfaces/{id}/sessions
# AI: GET /providers, POST /proposals, POST /proposals/{id}/accept, bulk preview/accept
# models: GET /models (packages under LeviathanText:Models:Directory), POST /surfaces/{id}/recognize
# jobs: POST /jobs (idempotency key; layout.detect / layout.project / recognize.surface / recognize.project / import.dir),
#       GET /jobs (recent, ?status=), GET /jobs/{id}, GET /jobs/{id}/events (SSE with cursor replay)

# Shared deployment (opt-in): set LeviathanText:Auth:ApiKey (Bearer or X-Api-Key required
# under /api/v1); LeviathanText:Auth:ReadOnly=true blocks mutations. Local fallback applies
# only when no bootstrap key AND no stored users exist; do not expose local fallback.
# Account deployments: see docs/operations.md for stable workspace ownership configuration.
```

## Web workspace

```bash
cd web && npx ng serve --proxy-config proxy.conf.json   # http://localhost:4200
cd web && npx ng test --watch=false --browsers=ChromeHeadless
```

In a collection you can edit, select **Upload page images** to add static JPEG or PNG captures up to 16 MiB each. Select **Upload a PDF** to create one object with its pages in document order. Open a page to inspect its image and detect layout. The original uploads are stored beside the project database.

As an administrator, open **Import IIIF manifest** and choose a local Presentation 2 or 3 JSON file up to 2 MiB and 1,000 canvases. Check the title, declared rights and **Page order**, then choose **Import manuscript pages**. This registers the supported pages in publisher order and saves their source references without downloading images. If confirmation is interrupted, choose the same file again. The exact bytes reuse the original pages in that collection. [Browser import checks](docs/evaluation/iiif-browser-intake-2026-12-06.md)

For a blank page created through **Upload page images**, open **Upload PAGE XML** to attach one UTF-8 PAGE document up to 2 MiB. Use the source image's exact filename and raw pixel dimensions in PAGE. The imported layout is associated with the existing image and page, and the original PAGE markup is retained with the collection. The import report identifies source content that stays in the XML attachment. PAGE text marked as machine output stays in L0.

Choose **Show page thumbnails** to browse source images in groups of 12. The thumbnails use the same selections as the text list for layout and local OCR. Switch back with **Show text list**.

To arrange pages from one multi-page document, select the pages and open **Change collection page order**. Move the selection to the top, bottom or before another page. The list, thumbnails and selected PAGE downloads follow the saved order. PDF source page numbers and IIIF publisher order are retained. [Page order checks](docs/evaluation/collection-page-order-2026-12-06.md)

With a worker running against the same database, select pages in the collection to queue layout or local OCR. Select **Search for writing columns** in the batch controls for pages that need it. Local OCR uses a model you select and records the machine readings as L0. The collection shows the outcome for each selected page.

To freeze OCR training inputs, select prepared pages and open **Prepare reviewed training data**. Assign each physical object to training or development. The ZIP holds the exact local sources and accepted current diplomatic labels with their source geometry and exclusions. Run `leviathan validate reviewed-dataset path/to/reviewed-dataset.zip` to check the snapshot locally before an explicit training run. [Reviewed dataset workflow and validation](docs/evaluation/reviewed-training-dataset-2026-12-06.md)

To fine-tune a verified native checkpoint, run `leviathan train lines reviewed-dataset.zip --initialize-from base-package --out new-package --epochs 8`. Fine-tuning uses the checkpoint's preprocessing and alphabet, starts a fresh optimizer at a learning rate of 0.0003, and requires labeled development lines. The new package records the starting checkpoint SHA-256 and its CER on the development split so you can compare it with the fitted model.

Select prepared pages to download one standard PAGE ZIP. In a page editor, **Edit geometry / reading order** and **Edit baseline** let you move an existing point with the mouse or arrow keys, insert a point between two vertices, and remove a selected point. **Save geometry** records the change in the source image frame.

For a receiving document that also needs the images, choose **Download selected PAGE and images**. Include up to 12 prepared pages with distinct registered JPEG or PNG filenames and verified local source checksums. The 64 MiB archive includes exact source images and standard PAGE layouts in collection order. Import the ZIP into an empty eScriptorium document to register the images and associate their layouts together. [Source archive checks](docs/evaluation/page-source-archive-2026-12-06.md)

Choose **Import PAGE and images ZIP** to receive the same archive or an eScriptorium PAGE export with images. Review the ordered image and PAGE pairs, then import them together. Each page gets its own native identity. An exact archive retry returns the existing imported pages. [Archive intake and round-trip checks](docs/evaluation/page-source-zip-intake-2026-12-06.md)

Open **Greek characters** beside the diplomatic reading to insert polytonic letters and punctuation into the current draft. The OCR review queue can show only lines without saved diplomatic text while preserving their confidence order. Select **Navigate in OCR review order** to make **Save and next** follow that queue.

Open **Compare saved readings** in the line editor to compare two saved model or editorial readings. The comparison highlights changes to whole characters, including Greek letters with combining accents, and keeps the line's stored text intact.

Open **Align a reference text** on a verified page to compare a local, line-divided UTF-8 file with a saved diplomatic or OCR track. The preview shows exact pairs in page order and leaves ambiguous and unmatched rows for review. Choose **Suggest close matches** to see possible pairs. Open a pair's **Crop** to inspect the manuscript image. The preview keeps the saved project intact. [Alignment and crop checks](docs/evaluation/witness-alignment-2026-12-06.md) · [Held close-match checks](docs/evaluation/witness-close-alignment-2026-12-06.md)

In **Edit geometry / reading order**, select a line and choose **Edit outline**. Drag an outline point or nudge it with the arrow keys in source pixels. You can insert a point on the next edge or remove the selected point. **Save geometry** applies the edited outline to the registered capture and preserves the line's baseline and readings.

Choose **Edit region outline** to move existing points of a region on the registered image. **Save region outline** preserves the region's identity and reading order, its line masks and baselines, and the saved text. **Check saved outline** verifies the current outline if the save response is lost. [Region outline and PAGE round-trip checks](docs/evaluation/region-outline-2026-12-06.md)

The workspace includes the line editor (polytonic input, revisions, uncertainty/gap annotations with retraction, draft recovery), a dual-pane L1/L2 diff, a geometry/reading-order overlay with manual placement for text-first imports, double-review/adjudication, search, jobs, exports, an API-key panel, server-issued session presence with a list/revoke panel, and an opt-in AI assistance panel.

## Status and operations

- [CHANGELOG.md](CHANGELOG.md) — what changed in the current work block.

- [docs/STATUS.md](docs/STATUS.md) — one-page status: what works, measured numbers, blockers.
- [docs/architecture.md](docs/architecture.md) — module map, data flow, storage, contracts.
- [docs/operations.md](docs/operations.md) — run/backup/restore/batch/auth operations, review and inscription imports.
- [docs/release/parity.md](docs/release/parity.md) — honest reference-capability matrix (not a parity claim).
- [docs/release/security.md](docs/release/security.md) — trust model, controls and known security gaps.
- [docs/handbook/tester-preparation-checklist.md](docs/handbook/tester-preparation-checklist.md) — maintainer setup and readiness checks before inviting a tester.
- [docs/handbook/user-tester-manual.md](docs/handbook/user-tester-manual.md) — step-by-step user checks, specialist review and human-help checklist.
- [docs/handbook/transcription-guide.md](docs/handbook/transcription-guide.md) — annotator workflow.

## Measured pilot baselines (honest status)

See [docs/evaluation/pilot-p01-report.md](docs/evaluation/pilot-p01-report.md). Pilot-scale only — single documentary hand (papyri) and single-codex cross-witness probe (manuscripts); labels not yet expert-adjudicated; inscriptions have no labels yet (construction work pending). **These are baselines, not thresholds or pass/fail results.** The combined initial Greek scope is not complete until all three material gates pass.

## Documentation

- [project-plan.md](project-plan.md) — plan narrative, requirements, source register, decisions, gates and estimates
- `scripts/install-local.sh` — single-user local install with CLI/API/worker wrappers
- [todo.md](todo.md) — actionable checklist (open/in-progress items)
- [docs/contracts/](docs/contracts/) — the versioned contract set (transcription, domain/pipeline, manifest, interchange/API, examples)
- [docs/data/](docs/data/) — per-track source cards, license registers, and acquisition/audit records
- [docs/evaluation/acceptance-plan.md](docs/evaluation/acceptance-plan.md) — evaluation design and acceptance-sheet template
- [docs/handoffs/](docs/handoffs/) — instance handoffs

Local capture viewing uses authenticated, bounded PNG/JPEG previews without
rewriting original captures or geometry. See the [UI-01 frame/format contract](docs/evaluation/ui01-capture-delivery-2026-11-05.md).
Production Angular builds default to `/ui/`, matching the API's default `WebPath`;
custom hosting paths require a matching `--base-href /your-path/` production build.
Development `ng serve` retains its root path.
