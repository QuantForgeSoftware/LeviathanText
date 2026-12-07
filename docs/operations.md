# Operating LeviathanText (pilot)

Date: 2026-11-06. Local-first, single-user by default. This is a pilot operations guide,
not a production runbook.

## Components

| Component | Command | Notes |
| --- | --- | --- |
| CLI | `dotnet run --project src/LeviathanText.Cli -- --store pilot.db …` | All ingestion/export/training flows |
| API | `dotnet run --project src/LeviathanText.Api` | Binds localhost; contract JSON + SSE |
| Worker | `dotnet run --project src/LeviathanText.Worker -- --store pilot.db [--once]` | Executes durable jobs from the same store |
| Web | `cd web && npx ng serve --proxy-config proxy.conf.json` | http://localhost:4200 |

The API and worker must point at the **same** store database to share jobs.

## First run

```bash
dotnet run --project src/LeviathanText.Cli -- --store pilot.db project new "Pilot corpus"
# returns a project id (col-…)
dotnet run --project src/LeviathanText.Cli -- --store pilot.db import page <projectId> page.xml
# no PAGE? import the image alone and draw/detect lines
dotnet run --project src/LeviathanText.Cli -- --store pilot.db import image <projectId> photo.jpg --kind inscription-face
# find text later (literal, or --base to ignore marks/case)
dotnet run --project src/LeviathanText.Cli -- --store pilot.db search <projectId> νθρωπ --base
dotnet run --project src/LeviathanText.Cli -- --store pilot.db export diplomatic <projectId> <surfaceId>
```

## Image-only commands

```bash
# deterministic Otsu/binary conversion (never overwrites the source)
leviathan image binarize page.jpg page-bw.png
# bi-level bbox segmentation (color pages must be binarized first)
leviathan image segment page-bw.png lines.json --format json --direction horizontal-lr
# alias: segment then OCR in one command
leviathan image segment-ocr page-bw.png ocr.json --package ./packages/model-a --format json
# one line or a segmented page; PAGE/ALTO XML input uses the XML's own line geometry
leviathan image ocr page-bw.png ocr.txt --package ./packages/model-a --mode segment
leviathan image ocr page.xml ocr.json --package ./packages/model-a --input-format xml --linetype bbox
# bounded column-centroid dewarp (B/W or grayscale only)
leviathan image dewarp line.png line-dewarped.png --height 64
```

Image OCR writes L0-style text/records; it does not create L1 scholarly transcription. PAGE/ALTO
XML OCR accepts `auto`, `baselines` or `bbox` line types. `image segment` rejects color input;
`image dewarp` rejects true color and does not claim full center-normalizer parity.

`image binarize`, `image dewarp` and `image segment` refuse symbolic output links
and destinations that resolve to the source path. An existing regular destination
can be replaced. On Unix, replacement outputs are private to the writing user,
including when the old destination had group or other access. A distinct
hardlinked destination is replaced as a separate file, preserving the source.

Image-only paths (IIIF or scanned pages without PAGE layout):

```bash
dotnet run --project src/LeviathanText.Cli -- --store pilot.db import iiif <projectId> manifest.json --pages
dotnet run --project src/LeviathanText.Cli -- --store pilot.db import pdf <projectId> document.pdf --out ./pdf-pages --dpi 200 --text
dotnet run --project src/LeviathanText.Cli -- --store pilot.db layout detect <projectId> <surfaceId>
# remote captures are fetched once into <store-dir>/images with a sha256 record
# PDF pages become PNG captures; --text adds coordinate-bearing L2 reference lines (never L1)
```

Use `--pages` for a local IIIF Presentation 2 or 3 manuscript manifest. The canvases become separate surfaces in the publisher's order. The source identifiers, image URLs, labels and declared attribution remain available after local caching. For Presentation 2 the importer uses the embedded default sequence and direct, whole-canvas painting images. Leave out `--pages` to group alternate views of an inscription or object into one surface.

In the workspace, **Paste line readings** applies prepared diplomatic text to consecutive lines on the verified primary image. Choose the starting line, paste one reading per row, and inspect the current and proposed readings before saving. A blank row creates an empty reading. A final newline ends the pasted text. The preview validates the current reading order and the save appends the accepted readings together. If the page changes before saving, preview the current readings again.

Batch flows (durable jobs):

```bash
# Bulk import (API); then run one worker iteration (or keep the worker running)
curl -X POST http://127.0.0.1:5000/api/v1/jobs -H 'Content-Type: application/json' -d \
  '{"type":"import.dir","ownerId":"ops","projectId":"<col-id>","sourceDirectory":"/abs/pages","idempotencyKey":"import-1"}'
# then detect layout on every surface that has none
curl -X POST http://127.0.0.1:5000/api/v1/jobs -H 'Content-Type: application/json' -d \
  '{"type":"layout.project","ownerId":"ops","projectId":"<col-id>","idempotencyKey":"layout-1"}'
dotnet run --project src/LeviathanText.Worker -- --store pilot.db --once

# Recognition of a whole project needs a verified model package
dotnet run --project src/LeviathanText.Cli -- --store pilot.db train lines /abs/page-xml-dir --out ./packages/model-a --epochs 120 --diagnostics-every 10 --diagnostics-samples 3
curl -X POST http://127.0.0.1:5000/api/v1/jobs -H 'Content-Type: application/json' -d \
  '{"type":"recognize.project","ownerId":"ops","projectId":"<col-id>","modelPackagePath":"/abs/packages/model-a","idempotencyKey":"rec-1"}'
```

Check jobs with `leviathan jobs list` or `GET /api/v1/jobs`; watch with
`GET /api/v1/jobs/{id}/events` (SSE; events are advisory, the job resource is authoritative).
If a stored job is too large to fit in the stream, the server sends
`job.resync-required` with reason `snapshot_too_large` and closes the stream.
The workspace fetches the current job once over REST. Use **Refresh** to
check it again; the notice itself does not report a job outcome.

Job creation accepts `priority` (0–100; higher claimed first, ties by creation time). Authenticated
callers own the job regardless of a client-supplied `ownerId`, so quota/audit cannot be evaded by
changing that field. Set
`LeviathanText:Jobs:MaxActivePerOwner` to cap pending+running jobs per owner; `0` is
unlimited. Idempotent duplicate creation still returns the existing job.

For the disposable worker/import resource probe, build the Debug API and worker, then run
`PORT=0 scripts/profile-worker-import.sh 20 /abs/disposable-probe-output`. `PORT=0` uses an
OS-assigned loopback port; a fixed port is also supported. The script waits for its own
process's fresh listener announcement and refuses an occupied port before sending API
requests. Its exit handler stops only its API/worker children. Each run needs a dedicated
output directory: the probe replaces the store and generated PAGE fixtures there.

## Worker lease ownership

The ordinary worker entry point still runs with automatic renewal disabled. The worker
library supports explicit `LeaseRenewalOptions` on `WorkerHost`, using an independently
owned `Program.LocalStoreLeaseRenewalSession`, a positive interval shorter than the lease
and observed renewal diagnostics. There is no new CLI switch at this checkpoint. Existing
retry pacing and the entry point's drain-current-handler shutdown behavior remain in use.

A renewal captures the job ID, worker ID and claim nonce at dispatch. Each durable tick
performs at most one exact-JSON conditional update through its own SQLite connection.
The renewal task stops and joins before terminal/retry publication and connection disposal.
The legacy nonce-less `Heartbeat(jobId)` now refuses renewal; library callers must use
`HeartbeatAttempt` with the nonce captured at dispatch. Re-reading the current claim to
supply that nonce would let stale callbacks act on a replacement attempt and is unsafe.

The independent generated host/observer proof confirms actual renewal during a blocked
handler and exact final output, with stale-nonce/cancellation/contention controls. This does
not establish representative inference overhead, exactly-once side effects or a hard
native cancellation deadline. SQLite command waits are provider-bounded, not an OS wall
limit. Expiry or failed renewal is not evidence that an old publisher stopped: ordinary
polling still excludes Running jobs, and explicit recovery must establish publisher exit.
Before enabling renewal in a shared installation, drain older worker binaries that may
rewrite unknown lease nonce fields. See [the implementation and independent proof](evaluation/worker-heartbeat-independent-2026-11-06.md).

## Data-ledger audit

```bash
leviathan validate manifests data/manifests --strict
```

Checks the declared schema, contract version, change log and the required per-source fields
(rights identifiers/evidence, attribution, allowed use, checksums, units evidence). It does
not verify rights — it verifies the ledger says what it must. Warnings flag `unverified`
license values.

## Experiment runs

Recognition training diagnostics are opt-in: `--diagnostics-every N` records every N completed epochs and the final epoch (including early stopping); `0` disables them. `--diagnostics-samples N` retains the first N input-order references/predictions in each partition, bounded to 0–100. The package's `run-manifest.json` history includes evaluation loss/CER, canonical Unicode scalar insertions/deletions/substitutions, reference/output lengths, valid-frame blank posterior/argmax statistics and global optimizer step. Training diagnostics evaluate unaugmented input in evaluation mode and add work only on sampled epochs; blank rates exclude padding. Fixed strings may contain source text, so choose zero samples when only aggregate metrics should be saved.

The C# equivalents are `TrainingConfig.DiagnosticsEveryNEpochs`, `DiagnosticsSampleCount` and `CtcTrainer.EvaluateDetailed`. Evaluation and recognition restore the caller's model mode; training explicitly enables training mode within each epoch. `LineImage.BackgroundValue` declares fill outside the image: legacy ink-positive inputs default to 0; `LineInputTransform` luminance inputs declare 1. Batch padding and shift borders retain that declaration without inverting pixels. The specialized P46 experiment still needs its explicit leaf split and crop transform; these CLI telemetry options do not change generic PAGE loading.

New `train lines` packages record a typed `PreprocessingProfile` and use model package format 2. Training and package-based inference apply the same versioned recipe and model height. Old format-1 packages remain supported with their historical defaults; vague preprocessing prose is not interpreted as executable settings. C# callers can choose a `LinePreprocessingProfile` in `TrainingConfig`, use it with `P01LineDataset.Load`, and prepare inference crops through `LoadedRecognitionModel.PrepareLine`. Generic page routes reject profiles requiring externally prepared geometry. See [the preprocessing contract and compatibility rules](evaluation/preprocessing-contract.md).

C# experiment callers may opt into `LinePreprocessingProfile.LocalBackground(height)`, training-only `TrainingConfig.GammaMin`/`GammaMax`, or `TargetValidationCer`. Gamma defaults to identity and the target defaults to absent; none is an automatic new training default. Inference applies only the declared deterministic pixel recipe. The [P46 study](evaluation/p46-two-hour-study.md) records the negative matched accuracy result and its unchanged promotion gate.

Long diagnostic histories may be stored in a package-local `training-run-details.json`, referenced by byte count and SHA-256 from `run-manifest.json`. Keep the sidecar when archiving or transferring a training package. Ordinary model loading reads only the bounded 1 MiB header; explicit C# `TrainingRunManifestWriter.ReadRunDetails(manifestPath)` verifies and expands the full history, up to 64 MiB. Missing or altered details fail explicit expansion/repackaging; they do not trigger an unbounded read during inference. Small packages retain their existing manifest representation.

Training commands record a comparable run in the store:

```bash
leviathan --store pilot.db runs list [--kind recognition|layout] [--limit N]
leviathan --store pilot.db runs show <runId>
leviathan --store pilot.db runs compare bestDevCer            # ascending; --higher for metrics like devF1
leviathan --store pilot.db runs regress cer <baselineRunId> <candidateRunId> --max-regression 0.01
```

For a profile-specific gate, write criteria JSON and evaluate the whole suite:

```json
[
  {"metric":"cer","maxRegression":0.01},
  {"metric":"markErrorRate","maxRegression":0.005},
  {"metric":"devF1","maxRegression":0.01,"higherIsBetter":true}
]
```

```bash
leviathan --store pilot.db runs regress-suite <baselineRunId> <candidateRunId> --criteria criteria.json
```

Criteria may carry `"profile"` to apply only when the run's `profile` config matches. Missing
metrics fail; the command exits nonzero if any criterion regresses.

Each run stores kind/name/created/by, the **dataset digest** (split hash or layout data digest),
config map, metrics map, learning-curve series and artifact paths. The workspace lists runs and
renders the curve; `GET /runs` / `GET /runs/{id}` expose the same. This is an experiment index,
not an acceptance claim: runs retain their own labels/caveats.

## Evaluation and error drilldown

```bash
leviathan --store pilot.db evaluate lines /abs/page-xml-dir --package ./packages/model-a \
  --split dev --out dev-errors.csv --json dev-errors.json
```

This scores a packaged model on the **development or training** split only (the locked test
split is deliberately unavailable here), writes per-line CER/base/mark errors and top
confusions (CSV/JSON plus a Markdown report), and records an `evaluation` run with the split
digest. Empty hypotheses count as full-line deletions. It is an analysis aid, not an acceptance
claim: labels may not be specialist-adjudicated.

To apply frozen thresholds, pass an acceptance file; the command exits nonzero on failure:

```json
{"maxCer": 0.5, "maxMarkErrorRate": 0.1, "minLines": 100}
```

`--acceptance criteria.json` records PASS/FAIL in the JSON/Markdown report and run notes. The
tool never invents threshold values; the project owner/Greek reviewer must freeze them.

## Active-learning queue

```bash
leviathan --store pilot.db review active <projectId> [--limit 100] [--out queue.csv]
```

Ranks lines by explicit reasons: missing/empty L0, low mean confidence, never reviewed and
reviewer disagreement. Scores are a transparent review heuristic, not calibrated risk; the CSV
contains the reasons for audit.

## Review queue

`GET /api/v1/projects/{id}/review-queue[?surfaceId=…]` orders lines by stored L0 confidence
(empty outputs first, then lowest mean confidence, then no-confidence) — reproducible across
restarts. The workspace shows the queue after recognition and on reload.

## Layout models

```bash
# train a per-material layout package (page-level split; threshold tuned on dev pages)
leviathan layout train /abs/page-xml-dir --out ./packages/layout-codex --image-ext .png --epochs 100   # augmentation on; --no-augment to disable
# detect with the learned model (otherwise projection is used)
leviathan --store pilot.db layout detect <projectId> <surfaceId> --model ./packages/layout-codex
leviathan --store pilot.db layout inspect ./packages/layout-codex   # metadata, digests, threshold
```

The API selects learned models per surface kind from configuration:
`LeviathanText:Layout:Models:codex-page=/abs/packages/layout-codex` (and optionally `*` as a
default). Unknown kinds fall back to projection. Learned layout is opt-in and single-column
only; the P01-trained variant is measured but not enabled (per-page failures). Worker jobs
read the same kind-named directories from `LEVIATHANTEXT_LAYOUT_MODEL_DIR` (default
`<store-dir>/layout-models`).

## Models

`LeviathanText:Models:Directory` (default `~/.leviathantext/models`) is scanned by
`GET /api/v1/models`; clients name a package (never a path). `POST
/api/v1/surfaces/{id}/recognize {"model":"<name>"}` loads the verified package, persists L0
revisions with provenance and returns line/skip counts. Long batch work belongs in jobs.

Packages are data directories with a `run-manifest.json`, checkpoint metadata, weights and a
`model-card.md`. The card records task/format, architecture, tokenizer/preprocessing profile,
directions/scripts, runtime, provenance, license, hashes and pilot metrics. A package with an
executable payload, oversized artifact, broken label hash, future package format or
mismatched weights is rejected. A card's metrics are not an acceptance threshold.

## Model registries

```bash
leviathan models registry https://example.test/models.json
leviathan models pull https://example.test/models.json model-id ./models --allow-host example.test
```

Registry access is deny-by-default: an explicit host allow-list is required, downloads need a
SHA-256 checksum, HTTPS is required unless `--insecure-http` is used for a local test, and
archive paths/sizes are bounded.

## AI providers

AI task kinds include candidate reading, word division, expansion, accentuation, restoration,
translation, structured extraction, lexical annotation and morphological annotation.
Translation/extraction/lexical/morphological results are advisory JSON/plain-text proposals and
are refused by the text-acceptance path and the proposal panel hides acceptance for them;
advisory results can be saved as project annotations. They must not replace the Greek line reading.

Providers are configured under `LeviathanText:AiProviders:<name>` with
`ProviderId`, `Host` (`Local`/`Hosted`), `Protocol` (`OpenAiChatCompletions`/`OllamaChat`),
`Endpoint`, `ModelId`, optional `CredentialEnvironmentVariable`, timeout/token/response caps
and optional spend caps. Credentials are read from the named environment variable at call
time, never stored in proposal records. No hosted-provider accuracy or availability claim is
made; use the local scripted/Ollama smoke paths for verification.

The standalone `benchmark vlm-validate`, `benchmark vlm` and `benchmark vlm-score`
commands provide explicit PNG image input to a local LM Studio `/v1` endpoint. They use
frozen manifests and fresh artifact paths without opening the project database or accepting
outputs into a text layer. Follow the [LM Studio benchmark runbook](evaluation/vlm-lmstudio-runbook.md)
for model/projector receipts, genuine R0-assisted inputs, bounded runs, interruption and
offline scoring. Naming a VLM in the existing text-only proposal configuration does not
send an image. Benchmark `Completed` means transport completion; Greek correctness,
format compliance and image grounding still need separate checks. The
[November 4 session handoff](handoffs/vlm-session-2026-11-04.md) records the exploratory
results and remaining review requirements; no model was promoted.

## Exports

- `export diplomatic` — plain text with a mandatory loss report on stderr.
- `layout detect <projectId> <surfaceId> [--columns] [--rtl-columns] [--max-pixels N] [--model <pkg>]`
  uses single-column layout by default. With `--columns`, both the projection and learned
  detectors can save two editable regions when the gutter is clear. Add `--rtl-columns` to
  order the right column first. The API accepts `columns=true` and `rtlColumns=true`. Add
  `requireColumnSplit=true` and the primary `frameRef` to leave the page available for another
  layout attempt if the split fails. [Two-column evaluation](evaluation/layout-columns.md)
- To supply a vertical gutter, use `layout detect <projectId> <surfaceId> --columns --model <pkg> --column-gutter X`. Enter an original-image x coordinate. The detector snaps it to the nearest pixel of the layout preview and maps the resulting regions back to source coordinates. You can choose the gutter in the workspace with **Set column gutter**.
- For three or four columns, use `layout detect <projectId> <surfaceId> --columns --model <pkg> --column-gutters X1,X2[,X3]`. Enter two or three increasing source-image x coordinates. Each slice must be at least 5% of the original image width and have at least two detected rows. Regions retain the exact source gutter positions even when layout inference runs on a smaller preview. In the workspace, choose three or four columns under **Set column gutter** and click the image from left to right, enter the source positions by keyboard, or use **Suggest gutters** to fill the editable fields from the verified display image. **Detect using gutters** applies the reviewed positions.
- Use **Search for writing columns** on a fresh page to check for four or three regular columns before two columns. The multi-column checks expect a single-page capture with a width-to-height ratio up to 4:3, including the bright paper area inside a dark border. Four columns require three regular gutters and at least eight detected rows in every column. Three columns require strong evidence for two regular gutters and three well-populated writing areas, each with at least twelve detected rows. If the checks abstain, the workspace attempts two columns and leaves the page open for manual adjustment if it finds no split. The CLI flags `--check-four-columns` and `--check-three-columns` accept `--recover-tilted-gutter`.
- Use **Search columns with improved contrast** on a fresh page with stained or unevenly lit paper. A configured learned detector reads a temporary contrast-adjusted preview and saves the resulting geometry against the registered original image. OCR uses the original pixels. In the CLI, add `--normalize-layout-contrast` to `layout detect --columns --model <pkg>`. The project-scoped API accepts `normalizeLayoutContrast=true` with `columns=true` and the primary `frameRef`. [GA 053 evaluation](evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=119)
- Use **Compare column layouts** beside a fresh page image to switch between the two automatic layout previews. Inspect both sets of line boxes and choose **Save this layout** to apply the selected mode.
- In the browser, **Upload page images** keeps each admitted original JPEG or PNG in the directory with suffix `.captures` beside the database. When moving the workspace, copy that directory with the database. The saved capture paths are absolute. For each moved collection, run `leviathan --store <moved-db> migrate rebind-images <projectId> <old-captures-root> <new-captures-root> --dry-run`, then run it again without `--dry-run` after checking the matched captures.
- Start a worker against the same store to run selected-page layout or local OCR jobs. For named local OCR, use the same model directory on the API and worker via `LeviathanText__Models__Directory`.
- **Upload a PDF** keeps the uploaded original and its ordered PNG captures together in one subdirectory of `.captures`. Open the new pages to inspect their rasters or select them for layout and local OCR.
- Select individual pages or select all eligible pages for the current operation. Layout and local OCR each maintain their own selection.
- To start a new receiving document with an existing layout, use `export page <projectId> <surfaceId> --standard-layout <registered-filename>`. Supply the registered basename of the same image. PAGE 2019 requires image dimensions and integer points. This export rounds the positioned geometry, keeps reading order, and includes current L1 readings. Use the ordinary PAGE export for subpixel OCR replay or the eScriptorium machine-reading handoff for an existing matching layout.
- `export tei` / `export alto` / `export hocr` / `export abbyy` — bounded profiles (unsupported
  fields reported). TEI carries the facsimile/image link, line numbers, both layers and a
  machine-readable loss report (stderr plus an inline XML comment).
- `export edition-html <projectId> [--all] [--out <html>]` — whole-project print/reading HTML;
  the project view also downloads it.
- `export edition-html <projectId> <surfaceId> [--out <html>]` — one surface with L1, optional L2
  and a line-by-line apparatus; presentation only, with a loss report.
  Standalone/API editions embed local captures as PNG previews (at most 4 million pixels).
  Encoded input and preview PNG limits are independently 25 MiB per image and 250 MiB per
  project; oversize, corrupt or unavailable images are omitted with a loss entry. Original
  dimensions must fit the existing 12,000-pixel dimension limit. PNG/TIFF decoding can
  temporarily allocate a full first-frame bitmap before resizing; the preview bound is not
  a process-memory guarantee. HTTP(S) image references are retained without fetching them.
  Saved translation, extraction, lexical and morphological payloads appear as escaped
  apparatus text. Add `?report=true` to the edition API route for HTML plus the loss report.
- `export word-boundaries <projectId> [--out <csv>]` — proposed L2 boundary positions with
  source context; also `GET /projects/{id}/word-boundaries`. It never edits witness text.
- `export searchable-pdf <projectId> <surfaceId> <out.pdf>` — one surface; add `--all` with a
  project-level output path for one page per surface. The capture image plus invisible L1 line
  text is placed at its source rectangle. Text positioned in a different known frame is omitted
  and counted in `different-frame-lines`; it does not set the page dimensions. Unplaced lines,
  L2, alternatives and annotations are listed in the loss report. The native/TEI records
  remain authoritative. The API equivalent
  is `.../searchable-pdf`; add `?report=true` for `{ pdf: base64, lossReport }`.
- Legacy import also accepts `abbyy` FineReader XML alongside ALTO and hOCR.
  Direct PAGE, ALTO, hOCR and FineReader exports refuse known different-frame geometry
  that the format would place under the primary capture. Use native JSON or TEI for
  those records, or export a bundle to see which positioned members were omitted.
  Positioned files retain valid geometry when a current L1 pointer is invalid;
  a document comment records how many emitted lines had that reading omitted.
- `export page <projectId> <surfaceId> --escriptorium <registered-filename> --raw-model <model-identity>`
  exports the selected model's L0 readings on a PAGE layout previously imported into the project.
  It restores the original PAGE IDs from the retained attachment and requires unchanged, complete
  integer-pixel geometry. In eScriptorium, verify that the filename uniquely matches the destination
  page and its original layout is current, then import to a new transcription with override disabled.
  [CLI example](../README.md#send-machine-readings-back-to-escriptorium)
- `export training` — L1-only labels, restorations excluded, uncertainty spans listed.
- `export bundle [--images]` — zip with native JSON, training export, profile report, integrity/overlap audit,
  surface/line/fragment crosswalks, annotation CSVs, per-surface formats, searchable PDFs,
  edition HTML, a whole-project edition and a manifest. PDFs in the default bundle display
  placed diplomatic text without a raster background. `--images` / `?images=true` adds local source images up to
  25 MiB each and a 250 MiB total cap. The copied bytes must decode within the dimension
  limit and match a recorded SHA-256 when present. PDF backgrounds use the same verified
  bytes. Rejected images are listed in `images-omitted.txt`. A surface with known
  incompatible positioned geometry keeps its native and other usable outputs.
  Its `positioned-exports-omitted.json` lists the omitted ALTO, hOCR or FineReader members.
  Bundled edition HTML links to included images by relative path; it omits previews when
  images are excluded or rejected. The native project retains original paths/checksums.
- `export lines` — line-level CSV (ids, layer, annotation count, text) for external review.
- `export crosswalk <projectId> [--lines] [--out <csv>]` — read-only surface map, or a per-line
  map with native/source ids and revision; also `GET /projects/{id}/crosswalk[?lines=true]`.
- `project audit <projectId> [--json|--csv]` — read-only duplicate-ID, dangling-reference and
  annotation-range audit; also `GET /projects/{id}/integrity[?format=csv]`.
- `data audit-overlap <projectId> [--json]` — repeated external refs/image checksums/surface
  refs for corpus lineage; also `GET /projects/{id}/overlap`.
- `POST /projects/{id}/objects/{objectId}/fragments` groups existing surfaces with external
  refs/metadata; `GET` lists them, surface-level `GET/POST /surfaces/{id}/fragments` works from the editor,
  and `crosswalk?fragments=true` exports the fragment map.
  Fragment boundaries are never inferred from source availability.
- HTTP equivalents: `/projects/{id}/surfaces/{sid}/{diplomatic|tei|alto|hocr}`,
  `/projects/{id}/training-export`, `/projects/{id}/bundle`. Add `?report=true` to the TEI
  endpoint for `{ xml, lossReport }` instead of raw XML. Retained original markup is available
  at `GET /projects/{id}/attachments/{attachmentId}`.

## Source excerpts

`GET /api/v1/lines/{lineId}/crop` returns a bounded PNG crop for the line's own geometry.
The workspace shows it above the editor as a task-specific source excerpt; the full capture
link remains available. The crop is evidence review, not a new image or an L1 claim.

## Direction and script

Direction/script are declared metadata, not inferred. `PUT /lines/{id}/orientation` and
`PUT /regions/{id}/orientation` accept `{direction, script}` where `direction` is `ltr`,
`rtl`, `verticalTopToBottom`, `verticalBottomToTop` or null (inherit/undeclared); `script` is a
short ISO 15924 code such as `Grek`. The editor exposes line-level controls and the surface view
applies logical direction/vertical display. PAGE, hOCR and TEI imports/exports preserve
direction; native JSON preserves both. ALTO does not yet map direction, and recognition
remains LTR.

## Single-user local install

```bash
scripts/install-local.sh                 # ~/.leviathantext/app
scripts/install-local.sh /opt/leviathan --force
```

The installer publishes the Release CLI/API/worker and Angular assets into one prefix, then
creates `bin/leviathan`, `bin/leviathan-api` and `bin/leviathan-worker` wrappers. The API wrapper
serves the workspace at `/ui`; the CLI/worker use `$HOME/.leviathantext/store.db` unless
`LEVIATHAN_STORE` overrides it. Existing installs are moved to a timestamped backup when
`--force` is used. This is a local single-user install; it does not configure SSO or a shared
tenant.

## Packaged workspace hosting

A packaged release can serve the immutable Angular assets from the API instead of requiring a
second static server:

```bash
LeviathanText__WebRoot=/abs/release/web LeviathanText__WebPath=/ui \
  /abs/release/api/LeviathanText.Api --urls http://127.0.0.1:5000
```

The workspace is then at `/ui`; `/` remains the service/contract endpoint and `/api/v1` remains
the API. `WebRoot` is opt-in; no filesystem directory is exposed without it. The SPA fallback
returns `index.html` for non-file client routes and 404 for missing assets.

## Workspace ownership and recovery

The API supports local fallback, a configured bootstrap key, and stored user accounts.
Local fallback applies only when no bootstrap key and no stored users exist. Account
mode does not become local fallback merely because a browser omits its key. The fresh
`GET /api/v1/me` response declares the current mode and stable account ID; names are
presentation labels and never identify a draft owner. Backend authorization remains
required for every read and write.

For account deployments, set `LeviathanText:Auth:WorkspaceNamespace` (environment
variable `LeviathanText__Auth__WorkspaceNamespace`) to an operator-assigned nonempty UUID
in canonical `xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx` form. This is a public deployment
identifier, not a secret. Keep it stable for the same account identity domain, and assign
a different value when a deployment or restored database should not share browser draft
ownership with the old one. Do not copy a sample UUID across unrelated installations.
Missing or invalid configuration leaves the account without durable browser draft
ownership; the API does not generate a namespace or alter the database schema. Local and
bootstrap modes do not receive account-owned draft persistence.

The workspace validates fresh identity and project access before exposing a retained
workspace. A credential, identity, deployment, membership or uncertain access boundary
conceals private views and prevents old requests, late responses and editing actions
from acting on another workspace. Mounted unsaved work stays retained. Returning to the
same namespaced account with fresh project access can resume that work; a different
account cannot acquire it by reusing a display name. A different account may need a
fresh workspace after the old work has been resolved; the current mounted recovery flow
does not automatically discard or transfer the old editor.

Owned text journals retain the loaded base text/revision, current text, undo entries and
unconfirmed request metadata. Records are append-only and bounded: 2 MiB per record,
4 MiB and 512 records per scope, with bounded storage enumeration and JSON structure.
A full journal or storage failure is explicit and retains the mounted text; it does
not imply that the latest edit was saved durably. Before reloading after a persistence
warning, preserve the current text outside that mounted editor. Automatic compaction,
branch reconciliation and legacy draft import are pending. Legacy and foreign-owner
bytes are not silently imported, overwritten or deleted. Browser storage ownership is
an application access boundary, not operating-system encryption or protection from
other code running on the same browser origin.

A lost or ambiguous write response can mean the server committed the operation. The
workspace retains its recovery packet and blocks duplicate writes or navigation that
would discard the packet. Authoritative receipt lookup and resolution are still
pending; do not infer failure from a transport error or manually replay uncertain work.
Geometry coordinates and source capture identity stay paired in the mounted workspace,
but durable geometry recovery across reload is not yet implemented.

## Offline reads and authenticated images

Some successful reads can fall back to an owner-scoped browser cache and show an offline
banner. Workspace admission and line reconciliation use fresh reads, bypassing that
fallback; cached data cannot establish current identity or project access. Credential
and shared-authority boundaries invalidate the cache. Mutations are never automatically
replayed when connectivity returns.

Local capture previews and line crops use authenticated HTTP requests and owned Blob
URLs. The browser image URL does not contain the API key. Capture selection and crop
coordinates remain in the original source frame. Local PNG/JPEG display is verified;
TIFF browser display remains behind the imaging dependency gate. Jobs streaming also uses captured header credentials, with dispatched cursor replay and
current authorization fencing. Healthy quiet watches remain open. Transient failures have
at most three reconnects per Watch; response-header admission, parsing and input bytes are
bounded, and capacity/refusal/protocol limits stop with an explicit status requiring manual
refresh. The server still accepts its historical query-credential compatibility, and unused
legacy URL helpers remain; those are not used by the verified browser jobs flow.

## Bulk annotation import

```bash
leviathan --store pilot.db import annotations <projectId> annotations.csv
```

Header needs `line_id,kind,start,end`; optional `gap_extent`, `estimated_scalar_count`, `alternative_text`, `hand_label`,
`description` are honored. Rows pass through the normal annotation validation (ranges, lost-gap
extents, alternative text) and invalid rows are reported and skipped. The exporter's CSV can be
edited externally and re-imported. Keep its `anchored_revision` and `retracted` columns:
stale or invalid anchors and rows marked retracted are skipped. A valid active row is
an explicit new annotation with a new ID. Hand-authored files without the columns
retain the current-revision behavior.
An estimated lost span needs its exact scalar count. Keep that field when
editing an export. Malformed explicit counts skip the row; blank or absent
counts do not supply an estimate.
When an explicit anchor is present, a nonblank `surface_id` must match the
line's surface. Duplicate anchor or retraction headers, and duplicate
surface headers in an anchored file, refuse the file before any write.

## Bulk line-text import

```bash
leviathan --store pilot.db import line-text <projectId> lines.csv [--layer L1Diplomatic|L2Editorial] [--author id]
```

CSV needs `line_id` and `text` columns (quoted commas/quotes/newlines supported). Each row is
applied through the normal revision service (parent chain, provenance, conflict rules), so an
external review/adjudication sheet can be merged without bypassing history. Unknown ids and
empty rows are reported and skipped, never silently dropped. CSV remains lossy; the project
document is authoritative. An L2 row appends to that line's editorial history without
changing its current diplomatic revision.

Keep the exported `revision_id` column when editing a line export. It identifies the
source L1 for either target layer; a stale ID causes that row to be skipped. An explicit
blank ID is accepted only for a line with no current pointer or retained local L1.
A legacy file without the column does not carry this precondition.
A nonblank surface supplied with an explicit revision must match the line.
Duplicate revision headers, or duplicate surface headers in a file declaring
a revision column, refuse the file before any write.

If the file ends inside a quoted field, contains a quote inside an unquoted
field, or has text after a closing quote, the importer refuses the file before
applying any row. Fix the quoting or re-export the CSV and check its rows first.

The API checks write access for every row save. If it is lost before any row commits,
the request is refused. If earlier rows committed, the result reports how many were
applied and skipped, the one-based logical CSV record that was denied (header is
record 1), and the number of later nonblank records that were not attempted. The
earlier commits remain saved; check them before submitting any records again.
If the browser reports **Import outcome unavailable**, retain the selected
file and inspect the saved revisions first. A malformed acknowledgement
cannot establish whether any row was committed.

## Remote model registry (admin, opt-in)

The server refuses registry access unless `LeviathanText:Models:RegistryAllowHosts` names the
index/download host(s); HTTPS is required by default. The CLI (`models registry`/`models pull
--allow-host`) and workspace **Model registry** panel use the same checksum-verified download and
safe archive extraction. Pulls write under `LeviathanText:Models:Directory`; the browser never
chooses a filesystem path.

## Migration inventory (read-only)

```bash
leviathan migrate inventory <existing-tree> --out inventory.json [--csv] [--limit N] [--no-hash]
```

Scans an existing collection tree without modifying it, classifies files by content
(PAGE XML, ALTO, TEI/EpiDoc, hOCR, IIIF manifests, images, PDF, model metadata/weights,
archives, scripts, text, other), records size and SHA-256 (files up to 512 MiB), reports
unclassified files and flags duplicate content for lineage review. It is an intake aid:
importing, comparing products and any Kraken checkout inspection remain separate authorized steps.

```bash
leviathan migrate import <existing-tree> <new-project-name> [--limit N] [--out ledger.csv]
```

Creates a new project and imports discovered PAGE/TEI/ALTO/hOCR and bounded FineReader 10
ABBYY documents with local image resolution. Detached PAGE records retain markup and
explicitly report unresolved capture images. Rows record `imported`/`skipped`/`failed`, object/surface ids and a note; missing
images or parse failures are reported, never guessed. The source tree is not modified.

## TEI/EpiDoc bootstrap (layered profile)

```bash
leviathan --store pilot.db import tei <projectId> <record.xml> <photo.jpg> [--kind page] [--page <folio>] [--skip-duplicates]
```

A multi-page TEI can be imported one folio at a time with `--page <pb n=...>` (API `page`);
only the matching lines/revisions/annotations are attached to the supplied image, while the
full source is retained. Duplicate detection includes the folio, so sibling pages are not
mistaken for a repeat import.

PAGE, ALTO/hOCR/ABBYY and TEI imports also retain the bounded original markup as a
checksummed attachment (`original-*-markup`) when it fits the 2 MiB cap.

`--skip-duplicates` compares the exact source hash with retained attachments/source metadata
and reports the existing object/surface instead of creating a second import. The API equivalent
is `skipDuplicate: true`.

`leviathan validate tei <record.xml> [--schema <tei.xsd>] [--strict]` imports in memory only and
prints line/L1/L2, annotation, page-break, graphic and attachment counts. `--schema` validates
against an operator-supplied XSD (the schema is not bundled or downloaded; its SHA-256 is
shown), `--expect-schema-sha256` enforces a pinned schema identity; the bundled bounded profile is `docs/contracts/tei-bounded-profile.xsd`, and the bounded profile
lint still runs. `--strict` exits nonzero if any unsupported construct
or schema error is reported as a loss.

`import tei` reads the bounded layered profile: `<lb>` splits lines (including `@n` and
`break="no"`), visible text becomes L1, supplied text and abbreviation expansions become a
linked L2 revision, `<unclear>`, gaps, `<app>` alternatives, additions/deletions, hand shifts,
facsimile/image links, `idno`/`licence`/responsibility metadata and orientation are mapped.
Unsupported markup is aggregated in the import report and the exact source XML is retained as a
checksummed attachment when it is at most 2 MiB. Lines start without geometry; place them
manually. Use `import epidoc` instead when only the published L2 edition is available.

## Inscription bootstrap (EpiDoc)

```bash
leviathan --store pilot.db import epidoc <projectId> <record.xml> <photo.jpg>
```

For a batch of records with locally fetched images:
`leviathan import epidoc-dir <projectId> <record-dir> <image-dir> [--limit N]`. Records whose
declared/stem image is absent are skipped and reported (never guessed). The ISicily-style
published edition is split at `<lb/>` and imported as **L2 editorial reference**, never as L1. Lines start without geometry; the editor lists them under
"Unplaced text lines", where a human selects a line and draws its box. Notes/gap markup is
reported and not presented as visible evidence. `GET /surfaces/{id}/unplaced-lines` exposes
the same list.

## Reviewer packets

For known-transcription corpora, generate a self-contained review packet:

```bash
leviathan --store review.db review packet <projectId> .artifacts/review/p01 --limit 50
```

Use a new output directory or an existing one where `index.html` and
`decisions.csv` are absent and `crops/` is absent or an empty ordinary directory.
Other files in the output root stay in place. To rebuild after a partial run or
after receiving reviewer decisions, choose a different destination.
The packet uses the line's declared current L1. If that binding is
absent or invalid, the crop and separate L2 reference can still be
shown, and the current reading and correction field stay blank.

Prepared known-transcription packets:
`.artifacts/review/p01/packet-50/`, `.artifacts/review/m02a/packet-50/` and
`.artifacts/review/m01/packet-50/`. Page imports resolve images next to the XML or in a sibling
`images/`/`image/` directory, and external IDs with spaces/parentheses are sanitized rather than
dropped.

`index.html` shows each line crop, current L1, and L2 reference; the reviewer marks
agree/correct/unclear/not-visible, edits corrected text, and downloads `decisions.csv`. The page
does not mutate the project. Apply returned decisions through the review ledger:

```bash
leviathan --store review.db review preview <projectId> decisions.csv
leviathan --store review.db review apply <projectId> decisions.csv --reviewer <id>
```

`preview` validates ids/decisions and reports counts without writing; `apply` performs the ledger
writes. New packets carry a `revision_id` for the displayed L1 reading. Preserve that
column on return. If a row's reading has changed or its revision ID is missing or
invalid, preview reports it and apply skips it. A legacy CSV without the column
still applies to the current reading, so verify the displayed text first.
The current checkout also checks a supplied nonblank surface against the
line when the row names an explicit revision. Preview and apply refuse
duplicate revision headers or duplicate surface headers in a revision-bound
file before applying decisions.
Preview checks the current store without simulating any changes from earlier rows.
Apply checks each row against the current state before saving it.

`agree` records accept, `correct` creates a new L1 correction revision, and `unclear` /
`not-visible` record disputes with notes. Unknown/uncorrected rows are reported and skipped.
`review summary` now reports accepted/corrected/disputed counts alongside adjudication needs.

## Double review and adjudication

```bash
leviathan --store pilot.db review line <projectId> <lineId> --reviewer <id> --outcome accept|correct|dispute [--note …] [--text …]
leviathan --store pilot.db review summary <projectId> [--surface <surfaceId>]
leviathan --store pilot.db export adjudication <projectId> adjudication.csv
```

Annotations can be retracted from the editor (or `POST /api/v1/annotations/{id}/retract`); the
original record stays in the ledger, active views and training exports exclude it, and the
annotation CSV marks it as retracted.

Decisions are append-only and anchored to the exact reviewed revision. A `correct` decision
creates a new L1 revision (the correction) and records both revision ids. Two reviewers with
different outcomes make the line an adjudication candidate; the tooling never forces agreement
and does not adjudicate automatically. The line editor exposes the same actions.

## Backup and restore

```bash
leviathan --store pilot.db backup ./snapshots/2026-10-19
leviathan --store pilot.db restore ./snapshots/2026-10-19 --into pilot-restored.db [--force]
```

Deleting a project is destructive and requires an explicit flag:
`leviathan --store pilot.db project delete <projectId> --force`, or
`DELETE /api/v1/projects/{id}`. Back up first.

Backup uses `VACUUM INTO` (consistent snapshot), copies the image cache and writes a
checksum manifest. Give each backup a new directory. The completed snapshot is published
after the staged store passes ordinary restore verification and the cache copies and
manifest are ready. A failed verification leaves no published backup; keep the source
and seek maintainer review before relying on it as a recovery point. Stop services
before a coordinated database and image-cache snapshot. Local capture files outside
the adjacent cache need their own backup.
Restore verifies staged copies of the SQLite database and every listed image before
publishing. It places the database after the image replacements and rolls those changes
back on an ordinary publication error. Use a fresh target directory for a rehearsal and
keep both services stopped for coordinated recovery.

## Shared deployment (opt-in)

LeviathanText can run with local accounts and role-based authorization:

```bash
# bootstrap an admin (prints the key once; keys are stored only as SHA-256 hashes)
leviathan --store pilot.db user add alice --role admin
leviathan --store pilot.db user list
leviathan --store pilot.db user rotate <userId>
leviathan --store pilot.db user disable <userId>
```

Start the API with a bootstrap admin key (optional once accounts exist):

```bash
LeviathanText__Auth__ApiKey=… dotnet run --project src/LeviathanText.Api
```

Send `Authorization: Bearer <key>` or `X-Api-Key: <key>`. The current workspace
job stream uses a header. The server still accepts `?api_key=…` as a compatibility
fallback; prefer a request header.
Roles: **reader** (GET only), **annotator** (text import/edit/ordinary jobs/exports), **reviewer**
(+ review decisions), **admin** (+ server-file imports, user management and project deletion). The configured key is
an admin bootstrap credential and never replaces account management. `Auth:ReadOnly=true`
blocks all mutations regardless of role. Without a bootstrap key and without accounts the API
runs local-only and logs a warning.

Server-filesystem import routes (`import-page`, `import-image`, `import-pdf`, `import-tei`,
`import-epidoc`, `import-legacy`, `import-iiif`) and `import.dir` jobs require an administrator.
Project membership does not grant access to arbitrary server paths. Administrators ingest
the source files, then authorized project users can work with and export the resulting
images. Data-only `import-line-text` and ordinary jobs retain their existing permissions.
Local-only mode and CLI imports keep their existing operator access.

Admins can also manage accounts over HTTP (`GET/POST /api/v1/users`,
`POST /api/v1/users/{id}/disable|rotate`) or from the workspace **Accounts (admin)** panel;
new/rotated keys are shown once. The **Auth audit (admin)** panel shows recent authenticated/denied/unauthorized requests.

**Per-project membership (opt-in):** set `LeviathanText:Auth:ProjectMembership=true` to scope
non-admin access to projects they belong to. A project created through the API automatically
adds its creator; projects created by the CLI start with no members until an admin adds them.
Admins manage membership with `GET/POST /projects/{id}/members` and
`DELETE /projects/{id}/members/{userId}`, from the workspace **Project members** panel, or:

```bash
leviathan --store pilot.db project member list <projectId>
leviathan --store pilot.db project member add <projectId> <userId>
leviathan --store pilot.db project member remove <projectId> <userId>
```

Membership covers project routes and indirect entity routes (`/lines`, `/surfaces`, `/regions`,
`/annotations`); admins bypass it.

Project and surface jobs also require membership in their target when this policy is enabled.
The API checks membership before enqueueing and records the authorized project on a surface job
so the worker uses the same target. An unqualified entity ID that matches multiple projects returns
HTTP 403 for non-admin indirect requests and surface job submissions. Explicit project-scoped
routes can still identify the intended project. [Verification](evaluation/job-project-membership-2026-11-04.md).

With project membership enabled, job lists, reads, cancellation and event subscriptions
also check the job's resolved project. Same-project peers can share those jobs. Jobs with
missing or ambiguous project targets are withheld from non-admin callers. A creator's
retry with the same idempotency key returns the original job. Another authenticated
non-admin creator using that key receives a generic HTTP 409. [Review](handoffs/overnight-review-2026-11-05.md).

**Invitation tokens:** admins can issue one-time, expiring project invitations:

```bash
curl -X POST http://127.0.0.1:5000/api/v1/projects/<projectId>/invites \
  -H "X-Api-Key: $ADMIN_KEY" -H 'Content-Type: application/json' \
  -d '{"role":"annotator","expiresInHours":24}'
# returns a one-time token; the recipient accepts it
curl -X POST http://127.0.0.1:5000/api/v1/invites/accept -H 'Content-Type: application/json' \
  -d '{"token":"<token>","name":"invited-name"}'
```

Acceptance creates a normal account, returns its API key once, and adds the account to the
project. Tokens are stored as SHA-256 hashes, expire after 1–168 hours, are single-use, and only
admins can issue them. Admin invitations are refused. The workspace provides **Project members →
Create invitation** plus a public **Have an invitation?** acceptance panel. Successful and
rejected acceptances are written to the auth audit (`invite.accepted` / `invite.rejected`).

Admins can list and revoke unused invitations with
`GET /api/v1/projects/{id}/invites` and `DELETE /api/v1/projects/{id}/invites/{inviteId}`;
used invitations remain in membership history and cannot be revoked.

**Presence and sessions (advisory, shared store):** the surface view heartbeats
`POST /surfaces/{id}/presence {editorId}` every 20 seconds and displays active editors from
`GET /surfaces/{id}/presence`; `DELETE /surfaces/{id}/presence/{editorId}` clears it. Entries live
in the shared SQLite store (schema v9) and expire after 60 seconds, so processes sharing the store
see the same state. Presence is still advisory and never authorizes an edit.

Server-issued editing sessions are a separate, longer-lived coordination record:
`POST /api/v1/sessions {surfaceId?, ttlMinutes?}` returns a session bound to this server node;
`POST /api/v1/sessions/{id}/heartbeat` extends it; `DELETE /api/v1/sessions/{id}` revokes it;
`GET /api/v1/sessions?surfaceId=` and `GET /api/v1/surfaces/{id}/sessions` list them. Sessions
expire without heartbeat and are capped at 20 per user. Passing `sessionId` to the presence
heartbeat derives the displayed editor identity from the authenticated principal instead of a
client-chosen string. Sessions are coordination records, not tokens: each request is still
authenticated, and there is no push/broker.

**Geometry recovery:** `GET /surfaces/{id}/geometry-history` lists append-only before/after
snapshots; `POST /surfaces/{id}/geometry-history/{editId}/restore` restores a line polygon and
baseline from the recorded before-state as a new audit entry. Other edit kinds are not replayed.

**Concurrent text edits:** project saves use an optimistic version. A stale line revision still
fails with `revision-conflict`, but `POST /api/v1/lines/{id}/revisions` with `merge: true`
performs a three-way merge against the current revision: non-overlapping edits are combined,
overlapping edits return `conflictStart`/`conflictEnd`/`localText`/`remoteText`. The Angular
editor requests this merge on save and keeps the draft when the server refuses. Geometry,
annotation and review writes are not merged.

Entity→project resolution scans projects, which is acceptable
at pilot scale but not a high-throughput design. Authentication/authorization events are recorded:
`leviathan --store pilot.db audit list` or `GET /api/v1/audit?limit=` (admin only; mutations and
denials, never key material). The Angular workspace has an **API key panel**: paste
a key there. The job watch uses `X-Api-Key` in a request header. Reload data after
changing keys. Opt-in per-project membership, invitation panels, presence and the session API
exist; invitation email delivery, a session UI and edit locks are not implemented.

## Known limits to communicate

- TIFF is decoded through a bounded ImageSharp fallback; very large TIFF pages still require full-frame decode. PDF pages can
  be rasterized into captures (bounded DPI/page count/size). Optional PDF text is L2 reference;
  clean two-column gutter order is inferred mechanically, but complex/rotated layouts are not.
- Region/line direction and script metadata is stored and displayed; BiDi layout and vertical
  recognition are not implemented (recognition remains LTR).
- Automatic layout handles single-column pages; multi-column/curved/rotated pages are unsupported.
- Geometry edits are stored directly (no server-side geometry revision history); the editor
  has undo, and backups are the recovery path.
- Recognition L0 is not an edition; only reviewed L1/L2 is transcription evidence.
- The model packages shipped by `train lines` are pilot models trained on PAGE-derived
  labels, not specialist-adjudicated ground truth. `--profile-strict` excludes labels with
  scalars outside the Greek profile (markup leakage) and reports how many.
- Imported PAGE/ALTO/hOCR ids are namespaced per import (`ln-ln1-1a2b3c4d`), so globally
  addressed endpoints cannot act on another project's line with the same document-local id.
- `leviathan validate text <projectId>` (or `GET /projects/{id}/profile-report`) flags Latin
  letters, unknown scalars and unpaired combining marks without rewriting text.
- Lines can be split at a y position or merged with the next line **only while untranscribed**;
  once a line carries diplomatic text, both operations are refused (409) rather than detaching
  text from geometry.
- Annotation ranges are checked against the anchored revision: spans beyond the text, empty
  spans (except lost markers, which may be a position) and estimated gaps without a count are
  rejected. A lost marker without an extent defaults to `Unknown`.

### Compare PAGE line geometry offline

```bash
leviathan layout compare truth.page.xml candidate.page.xml --metric vertical-iou --threshold 0.5
leviathan layout compare truth.page.xml candidate.page.xml --metric center-distance --threshold 4
```

Both files must declare the same image filename and positive dimensions. The command reads
only the two PAGE files and records their SHA-256 digests. Vertical IoU matches polygon
bands. Center distance uses those bands or baseline bounds when the polygon is absent,
with a tolerance in source pixels. Bounds are rounded outward. Invalid or unplaced lines
fail the comparison. The scores describe vertical, single-frame geometry. Validate actual
raster identity and reading order separately before using the result for acceptance.
For empty inputs, center-distance reports perfect empty-to-empty matching. Vertical IoU
retains the layout report convention of zero precision and recall for that case.


### Current raw Jobs authorization boundary

Jobs list, selected-job snapshot and enqueue requests pin the credential captured at admission through final HTTP dispatch. A stale request is refused rather than adopting a replacement key. A current list/snapshot401 or403 invalidates shared authority and suspends protected mounted views. A current enqueue401 does the same; enqueue403 stays local because a Reader may retain valid read access while lacking permission to create a job. A missing-job404 is scope-local. Stale responses cannot invalidate a newly admitted owner. See [current browser proof](evaluation/header-job-stream-current-browser-2026-11-06.md). This does not provide uncertain-write receipts for manual annotations or L2 edits.
