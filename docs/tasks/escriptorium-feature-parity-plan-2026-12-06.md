<!-- Copyright (c) 2026 John Baima. SPDX-License-Identifier: Apache-2.0 -->
# eScriptorium feature gaps and implementation plan

December 6, 2026. Initial audit and implementation progress.

LeviathanText supplies recognition, correction, review, interchange and collaboration. The initial audit identified gaps in browser workflows, named transcriptions, region and baseline editing, configurable annotations, and browser training. The checklist below records the first verified browser changes. Broader model architectures and writing systems remain open.

## Comparison baseline

- **LeviathanText:** source audit at `79e8e254364d8af8ba3cd130d5a038ed2e81ada6` and its starting working tree. The initial table records the findings from that audit. The browser checks and later OCR benchmarks belong to the December 6 run.
- **eScriptorium:** latest stable release returned by the upstream release API on December 6: **v26.10**, released November 12, 2026, commit `51b2ee62c307bd13eb0f6bad894f124eee7265cc`. Its v26.07 and 26.04 release notes identify features retained in this release. [Release API](https://gitlab.com/api/v4/projects/scripta%2Fescriptorium/releases?per_page=12) · [v26.10 release](https://gitlab.com/scripta/escriptorium/-/releases/v26.10)
- **Precedence:** pinned release notes/source take precedence over older walkthroughs. In particular, eScriptorium now supports creating/copying named transcription layers and training across documents; some walkthrough text still says otherwise. [26.04 release](https://gitlab.com/scripta/escriptorium/-/releases/26.04) · [v26.10 release](https://gitlab.com/scripta/escriptorium/-/releases/v26.10)
- **Target:** reproduce user capabilities in the existing C#/Angular product. Preserve the independent runtime and documented interchange boundary in [the project plan](../../project-plan.md) and [contribution rules](../../CONTRIBUTING.md). Native execution of arbitrary Kraken `.mlmodel`/safetensors architectures is not implied by feature parity. Compatible model adapters require a separate capability demonstration.

“Partial” below means that useful implementation exists but does not complete the corresponding eScriptorium workflow. “Missing” means no corresponding product path was found in the inspected contracts, services, API and workspace. These are source-audit findings, not a new usability or deployment certification.

## Existing capabilities to extend

Do not rebuild these as new features:

- OCR/HTR and model selection, including native recognition, NOMIKOS ONNX and the configured Neon provider; automatic layout with current column/recovery options.
- Line creation, movement, resizing, deletion, guarded split/merge, manual reading order and image-linked editing.
- L0 raw recognition, L1 diplomatic and L2 editorial revisions; annotations, confidence display, draft recovery, three-way text merge and double review/adjudication.
- Bounded PAGE, ALTO, hOCR, TEI/EpiDoc, PDF and IIIF Presentation 3 workflows; training export, bundles, native backup/restore, edition HTML and searchable PDF.
- Local accounts, roles, project membership, invitation tokens, presence, sessions and audit trails.
- Durable jobs with progress, cancellation, retries and an optional active-job quota; experiment/run history and an admin model-registry browser.
- Native CTC training/checkpoints/resume and learned line-layout training. The missing training feature is primarily product integration and a broader set of trainable models.

Evidence: [current README](../../README.md), [API routes](../../src/LeviathanText.Api/Program.cs), [workspace](../../web/src/app/surface-view.ts), [geometry service](../../src/LeviathanText.Application/GeometryService.cs), [trainer](../../src/LeviathanText.Training/CtcTrainer.cs), [model registry](../../web/src/app/model-registry-panel.ts), [job admission](../../src/LeviathanText.Api/JobEnqueuer.cs). The older [reference matrix](../release/parity.md) is useful historical context, but its November 5 descriptions are not the current feature inventory.

## Gaps at the start of the run

| ID | eScriptorium capability | LeviathanText now | Planned addition |
| --- | --- | --- | --- |
| ES-01 | Browser image/PDF/XML/ZIP uploads and IIIF URL import. [Import guide](https://escriptorium.readthedocs.io/en/latest/import/) | **Partial:** import services/API/CLI exist, but browser file import is CSV text for existing lines. Image/PDF/XML API requests use server paths. | Upload intake, import preview, progress, errors and retry; manifest URL ingestion; reuse current parsers. |
| ES-02 | Project → document → page management, metadata/tags, ordered pages, selections and batch processing; page crop/rotate and document workflow states. [Pinned API](https://gitlab.com/scripta/escriptorium/-/blob/v26.10/app/apps/api/views.py) | **Partial:** collections, physical objects, surfaces, metadata and project-wide jobs exist. No equivalent document-management screen or selected-page workflow was found. | Logical documents, thumbnail/list dashboard, metadata/tag editing, page ordering/moving, archive state, selected-page jobs and image preparation. |
| ES-03 | Named transcription versions, creation, comparison, independent histories, and current-page copying into a new/existing version. [Transcription guide](https://escriptorium.readthedocs.io/en/latest/transcribe/) · [v26.10](https://gitlab.com/scripta/escriptorium/-/releases/v26.10) | **Partial:** semantic layers and histories exist, but there is no independent named-transcription identity. L1/L2 comparison is not arbitrary version comparison. | Named transcriptions within each semantic layer, page/document switching, comparisons and audited copying. |
| ES-04 | Continuous page transcription, synchronized image/text highlighting, line navigation, and an enlarged line editor with image zoom/pan. [Transcription guide](https://escriptorium.readthedocs.io/en/latest/transcribe/) · [v26.10](https://gitlab.com/scripta/escriptorium/-/releases/v26.10) | **Partial:** page overlay, page zoom, line crops and individual line editing exist. The workspace requires explicit save/navigation; there is no equivalent continuous page editor. | Linked page/text panes, save-and-next, multiline paste, resizable crop view, line-image zoom/pan, and visible save/conflict state. |
| ES-05 | Editable baseline vertices and region polygons, line/region selection and typing, linking/unlinking lines to regions, mask recalculation and region edit protection. [Segmentation guide](https://escriptorium.readthedocs.io/en/latest/segment/) · [v26.07](https://gitlab.com/scripta/escriptorium/-/releases/v26.07) | **Partial:** arbitrary point arrays can be stored and line geometry edited through the API, but the browser primarily moves/resizes boxes. Full region CRUD, vertex tools and mask-only processing are missing. | Vector tools, region management, batch selection, reassignment, baseline/topline/centerline interpretation and independent mask generation. Region protection here means preventing accidental edits, not claiming collaborative edit locks. |
| ES-06 | Document ontologies, project defaults, YAML exchange, custom image/text annotation categories, colors/components/comments, and an ontology/character overview. [Annotation guide](https://escriptorium.readthedocs.io/en/latest/annotate/) · [v26.07](https://gitlab.com/scripta/escriptorium/-/releases/v26.07) | **Partial:** source type tags and a rich fixed scholarly annotation vocabulary exist. Configurable schemas and independent image annotations do not. | Versioned custom types and templates, image polygons, text-range categories, reusable components and document-wide usage summaries. |
| ES-07 | Browser training/fine-tuning of recognizers and segmenters, selected pages across documents, saved training collections, training permissions, epoch versions and downloads. [Training guide](https://escriptorium.readthedocs.io/en/latest/train/) · [26.04](https://gitlab.com/scripta/escriptorium/-/releases/26.04) | **Partial:** native CLI/library training, checkpoint resume and run display exist. Worker handlers do not expose a training job, and no training wizard or reusable browser dataset selection exists. | Snapshot-based training wizard, native training jobs, explicit fine-tune versus resume, progress/cancel, epoch artifacts and model registration. |
| ES-08 | User-owned models, uploads/downloads, document association, sharing with users/teams, and links to a wider model catalog. [Sharing guide](https://escriptorium.readthedocs.io/en/latest/collaborate/) · [v26.07](https://gitlab.com/scripta/escriptorium/-/releases/v26.07) | **Partial:** installed package discovery, checksummed remote registry pulls and model pickers exist. They are not a user-owned, permissioned model library. | Model ownership/access grants, upload validation, version cards, document defaults, downloads and a curated compatible catalog. |
| ES-09 | Cross-project/document/transcription search with image snippets, fuzzy/contextual results, and scoped word/regex find-and-replace. [Search guide](https://escriptorium.readthedocs.io/en/latest/search/) · [Pinned forms](https://gitlab.com/scripta/escriptorium/-/blob/v26.10/app/apps/core/forms.py) | **Partial:** project-local literal/base search scans revision history. No global search, fuzzy search, named-version filter or replacement workflow. | Permission-filtered index, scope/current-history filters, crop/context results, bounded regex and previewed revision-producing replacements. |
| ES-10 | Align reference witness text to OCR lines, reuse witness texts, choose regions/coverage, and optionally handle hyphenation; separate forced alignment. [Pinned alignment forms](https://gitlab.com/scripta/escriptorium/-/blob/v26.10/app/apps/core/forms.py) · [Pinned API](https://gitlab.com/scripta/escriptorium/-/blob/v26.10/app/apps/api/views.py) | **Partial:** CSV import and CTC forced-alignment utilities exist. They are not a document-level witness-alignment workflow. The task adapter's character boxes are explicitly proportional approximations. | Reference-text library, text-to-text alignment jobs and review, plus a separately qualified text-to-image alignment path. |
| ES-11 | Configurable virtual keyboards with sequences/shortcuts and JSON exchange; custom transcription fonts at user/project/document scope. [Keyboard guide](https://escriptorium.readthedocs.io/en/latest/virtual_keyboard/) · [v26.07](https://gitlab.com/scripta/escriptorium/-/releases/v26.07) | **Missing workflow:** Greek Unicode input/rendering works, but there is no keyboard designer or managed font/settings inheritance. | Greek-friendly keyboard presets, custom mappings/import/export and accessible font/display preferences. |
| ES-12 | Teams, document-level sharing, user suggestions, browser account/profile/password workflows, invitations and configurable default permissions. [Collaboration](https://escriptorium.readthedocs.io/en/latest/collaborate/) · [Users](https://escriptorium.readthedocs.io/en/latest/users/) · [v26.10](https://gitlab.com/scripta/escriptorium/-/releases/v26.10) | **Partial:** accounts, API keys, roles, memberships and token invitations exist. Teams, document/model grants and normal browser account recovery are missing. | Team membership, inherited grants, train/invite capabilities, browser sign-in/profile/recovery, and configurable invitation delivery. |
| ES-13 | CPU/GPU/disk usage reporting and quotas, per-page task reporting, GPU-oriented queues, operational health checks. [Prediction/tasks](https://escriptorium.readthedocs.io/en/latest/predict/) · [Administration](https://escriptorium.readthedocs.io/en/latest/administrators/) · [v26.07](https://gitlab.com/scripta/escriptorium/-/releases/v26.07) | **Partial:** durable local workers and an active-job-count quota exist. Resource accounting and device-capability scheduling are not equivalent. | Resource ledgers/budgets, per-page task groups, capability-aware worker routing and deployment health/readiness. |
| ES-14 | METS-based exchange, IIIF Presentation 2 ingestion, selected-page/type/version exports, archive export and a persistent per-user downloads list. [Export guide](https://escriptorium.readthedocs.io/en/latest/export/) · [Pinned parsers](https://gitlab.com/scripta/escriptorium/-/blob/v26.10/app/apps/imports/parsers.py) · [v26.07](https://gitlab.com/scripta/escriptorium/-/releases/v26.07) | **Partial:** bounded XML formats, IIIF P3, bundles and backups exist. No METS adapter, P2 parser, arbitrary version/type selection or saved export-job library was found. | P2/METS adapters, selection-aware asynchronous exports, archive choices and downloadable artifacts with expiry. The pinned eScriptorium IIIF parser reads P2 `sequences/canvases`; do not describe P3 as its advantage. |
| ES-15 | Generated API schema plus interactive Swagger/ReDoc documentation. [v26.07](https://gitlab.com/scripta/escriptorium/-/releases/v26.07) | **Missing:** REST exists; the API project explicitly says it serves no OpenAPI document. | Publish a versioned schema and interactive examples using a maintained dependency; check schema/client agreement. |
| ES-16 | Trainable semantic region segmentation, curved baseline/mask workflows, multiple model families including D-FINE/combined segmentation and PP-OCR recognition, and models for broader scripts/directions. [Presentation](https://scripta.gitlab.io/escriptorium/) · [v26.07](https://gitlab.com/scripta/escriptorium/-/releases/v26.07) · [v26.10](https://gitlab.com/scripta/escriptorium/-/releases/v26.10) | **Partial:** Greek-focused models, native learned line detection, imported polygon/direction metadata and bounded dewarping exist. These do not establish learned region classification, general curved/vertical/RTL recognition or equivalent model-family coverage. | Independently implemented/adapted native models and image geometry, evaluated per material/script/device. Preserve this as an explicit research and data workstream. |

## Implementation decisions

1. **Documents organize evidence; they do not replace physical identity.** Add logical document membership/order over existing object/surface IDs. Do not assume every `NativeObject` is a whole book: imports can already produce separate objects. Preserve recto/verso, fragment and external-identifier relationships when moving a page between logical documents.
2. **Named transcriptions are separate from L0/L1/L2.** Add a stable transcription ID and metadata; revision heads are keyed by line, semantic layer and transcription. Maintain an explicit default accepted L1 head for existing callers. Migrate historical revisions into default tracks without changing their IDs or inventing model-run boundaries. New runs receive explicit tracks. A view selection must not change training labels.
3. **Copying creates provenance.** Preserve the distinction between absent text and an explicitly empty reading. Copying into an editable track creates new revisions recording source revisions; it never rewrites source OCR or repoints existing reviews. A copy into L1 requires an explicit human choice of diplomatic status. Annotation anchors remain tied to their original revisions unless deliberately remapped.
4. **Custom labels extend scholarly semantics.** Keep the built-in scholarly annotation kinds. Add stable, versioned custom taxonomy IDs for region/line/page types and text/image categories. Renames retain identity; retiring a type does not erase annotations. Unknown imported types survive as source metadata until mapped.
5. **Long operations use durable jobs and immutable inputs.** Reuse the worker/lease/SSE infrastructure. A training, export, alignment or selected-page run records input IDs, revisions, image hashes, parameters and requesting principal. Recheck access at execution/download. Replays must not duplicate outputs.
6. **Reuse browser recovery and coordinate contracts.** New editors must participate in workspace identity, stale-save detection and draft recovery. Cropping/rotation create registered image derivatives; source pixels and source coordinates remain recoverable.
7. **Native model compatibility is explicit.** Advertise each package's task, architecture, preprocessing, alphabet, writing direction and available device. Unsupported foreign weights receive an explanation rather than an apparent successful installation. General foreign-checkpoint conversion is a separate feasibility task; public PAGE/ALTO/METS data exchange is the default migration route.

## Delivery sequence and acceptance

Calendar estimates follow the first working increment and the model/device feasibility results. The sequence below is a dependency plan, not a promise that annotation, new model training or supported-platform qualification fits a fixed number of days.

### M0 — Additive contracts and migration design

**Scope:** shared foundations for ES-02/03/05/06/07/08/12/13/14. Design together; implement each additive schema change with the milestone that needs it. Browser uploads into existing collections can proceed immediately.

- Specify logical documents, named transcriptions, custom taxonomies, dataset selections, model grants and artifact/job records. Extend the versioned contracts and migration rules.
- Audit all revision-head consumers: recognition, review, annotations, AI proposals, search, training export, native JSON, backup/restore and offline drafts. Add named-track scoping without invalidating existing IDs.
- Separate immutable model versions from mutable display names; make grants usable for direct user sharing before team support lands.

**Touchpoints:** [contracts](../../src/LeviathanText.Contracts/TextRevision.cs), [native model](../../src/LeviathanText.Formats/NativeProject.cs), [store](../../src/LeviathanText.Infrastructure/LocalStore.cs), [revision chains](../../src/LeviathanText.Core/Revisions/RevisionChain.cs), [API client](../../web/src/app/api-client.ts), [workspace access](../../web/src/app/workspace-access.ts).

**Done when:** an existing project can migrate, reopen, export and restore with unchanged source IDs, old revision/review/annotation references and default L1 behavior. Two independent named readings can evolve without sharing revision heads or cached drafts.

### M1 — Browser ingestion and document/page dashboard

**Scope:** ES-01/02 and the selected-page foundation of ES-13/14. Depends on only the relevant M0 document/job additions.

- First deliver multipart image/PDF/PAGE/ALTO intake into existing collections. Stage files under application-owned storage, verify matching images and persist an import receipt. Reuse import services; browser requests do not need server filesystem paths.
- Add a manifest-URL flow and an import preview showing page order, source identifiers, metadata and unsupported content. Add multi-file/ZIP import after single-file intake, with explicit duplicate/matching behavior.
- Add logical document metadata, tags, ordered thumbnails and a compact list. Support reorder/move/archive and selected-page layout/recognition jobs, with per-page progress and cancel/retry of failed pages.
- Add crop/rotate as explicit preparation operations over image derivatives. Exported geometry must map to its declared frame.

**Touchpoints:** [project service](../../src/LeviathanText.Application/ProjectService.cs), [API](../../src/LeviathanText.Api/Program.cs), [image resolver](../../src/LeviathanText.Application/ImageResolver.cs), [worker](../../src/LeviathanText.Worker/WorkerHost.cs), [collections screen](../../web/src/app/projects-page.ts), [capture delivery](../../src/LeviathanText.Api/CaptureDisplayController.cs).

**Done when:** from a browser on a different computer, a user can create a collection/document, upload a small image/PDF/XML corpus, reorder pages, recognize a subset, reload and resume review without asking an operator to copy files. Duplicate names, interrupted imports and a changed crop frame must produce clear, recoverable outcomes.

### M2 — Named transcriptions and efficient editing

**Scope:** ES-03/04/11. Depends on M0 transcription identity; uses M1 page navigation.

- Create/name/archive tracks, select them per document/page, compare any two and copy a page into another track. Model runs and imports identify their destination explicitly.
- Add continuous transcription with linked image highlighting, save-and-next/previous and multiline paste. Confirm saves before navigation; preserve drafts and pending writes on failures or changes of user/document/track.
- Add resizable line-image zoom/pan, keyboard presets and custom key sequences/shortcuts, JSON keyboard exchange and font preferences inherited from document/project/user settings.

**Touchpoints:** [transcription service](../../src/LeviathanText.Application/TranscriptionService.cs), [current diplomatic selection](../../src/LeviathanText.Application/CurrentDiplomaticRevision.cs), [recognition pipeline](../../src/LeviathanText.Application/RecognitionPipeline.cs), [line editor](../../web/src/app/line-editor.ts), [dual pane](../../web/src/app/dual-pane.ts), [surface view](../../web/src/app/surface-view.ts).

**Done when:** imported text, two model runs and an accepted diplomatic transcription coexist on the same page. Copy/diff preserves explicit blanks, polytonic combining marks, history and annotation provenance. Switching tracks or using save-and-next cannot apply a delayed response to another line. A keyboard configuration can be exported, reimported and used at the intended caret position.

### M3 — Regions, baseline tools and custom annotations

**Scope:** ES-05/06. Depends on M0 taxonomy/geometry contracts; annotation views use M2 track identities.

- Add region creation/edit/deletion, arbitrary vertex insertion/removal, baseline vertices, multi-selection, line-region linking and type assignment. Keep existing guarded split/merge behavior for transcribed lines until an explicit text-repartition workflow is implemented.
- Add mask-only calculation that preserves baselines/text; support line-only and region-only processing. Declare baseline/topline/centerline semantics and coordinate transforms.
- Add editable document ontologies, project templates, YAML import/export, stable colors and independent image annotations. Text categories anchor to exact revision/scalar ranges.
- Add region edit protection and a document overview by type, annotation and character usage. Do not present UI protection as a multiuser lock.

**Touchpoints:** [geometry service](../../src/LeviathanText.Application/GeometryService.cs), [capture-bound geometry API](../../src/LeviathanText.Api/CaptureGeometryController.cs), [annotation contracts](../../src/LeviathanText.Contracts/Annotations.cs), [geometry editor](../../web/src/app/geometry-editor.ts), [formats](../../src/LeviathanText.Formats/NativeProject.cs).

**Done when:** a page containing main text, headings and marginalia can be drawn, typed, linked, reordered and exported with the same IDs and source coordinates. Mask recalculation cannot replace transcription. Renaming a custom type preserves its annotations; old annotations remain readable after type retirement and backup/restore. Stale concurrent geometry edits still fail safely.

### M4 — Training workspace and model library

**Scope:** ES-07/08. Depends on M0 identities/grants, M1 page selection, M2 label selection and M3 layout labels where applicable. Broader semantic models remain M7.

- Let users save page selections across documents, choose reviewed L1 labels, inspect exclusions and freeze a dataset snapshot. Group related captures/physical objects in one split; keep reserved acceptance data outside ordinary selection.
- Add durable `train.recognizer` and `train.segmenter` handlers around supported native trainers. Separate new training, fresh-optimizer fine-tuning and exact checkpoint resume. The current CLI's from-scratch flow and library resume are not a general base-model fine-tuning feature.
- Record progress, epoch metrics/checkpoint digests, best-model selection, cancel/resume state and an immutable output version. Publish the completed version to the user's library only after validation.
- Extend the existing registry with user uploads/downloads, model cards, document association, direct-user access grants and compatible catalog entries. Add team grants in M6. Keep pretrained model acquisition and rights metadata visible.
- Require a training capability and bounded resource admission before exposing training submission. Reuse run history rather than introducing a competing experiment ledger.

**Touchpoints:** [CTC trainer](../../src/LeviathanText.Training/CtcTrainer.cs), [checkpoint store](../../src/LeviathanText.Training/CheckpointStore.cs), [training export](../../src/LeviathanText.Application/TrainingDataExport.cs), [model registry](../../src/LeviathanText.Application/ModelRegistry.cs), [run contracts](../../src/LeviathanText.Contracts/Runs.cs), [worker handlers](../../src/LeviathanText.Worker/IJobHandler.cs), [runs panel](../../web/src/app/runs-panel.ts).

**Done when:** a user selects pages from two documents, freezes reviewed training/development labels, trains a supported recognizer or line segmenter, observes progress, downloads a checkpoint and runs the resulting model on a separate page. Job restart/cancellation does not overwrite a source model. Dataset/model digest, alphabet and preprocessing mismatches are rejected. No validation or editorial text is silently promoted into training data.

### M5 — Corpus search, alignment and interchange

**Scope:** ES-09/10/14/15. Depends on M1 document/selection identity, M2 tracks and M3 types. Export/artifact jobs reuse M4's artifact primitives where appropriate.

- Add global indexed search with authorization filtering, current/history and track scopes, line crops, context and controlled fuzzy matching. Add word/regex find-and-replace as a preview followed by explicit, version-checked revisions; retain original text and a replacement receipt.
- Implement reference-witness alignment in C#: map reference text to current OCR lines, retain unmatched passages and score ambiguity. Store the result as a proposed reference/editorial track for review. Add optional hyphenation as a declared transformation; it must not silently become visible lettering in L1.
- Separately expose CTC forced alignment after validating time-step-to-source-pixel mapping. Do not call the existing proportional character boxes accurate localization.
- Add IIIF P2 alongside P3, and bounded METS import/export with page order, images, metadata and transcription mapping. Reuse PAGE/ALTO adapters and explicit loss reports. Do not promise full proprietary eScriptorium database/model migration.
- Add asynchronous selected-page/track/type exports with optional images, a saved export configuration, download history, expiry and artifact access checks. Include full native archives and an explicit contributor-anonymization option while retaining internal provenance.
- Publish versioned OpenAPI and interactive API documentation; qualify a currently maintained schema dependency rather than restoring the dependency previously removed for an advisory.

**Touchpoints:** [search](../../src/LeviathanText.Application/SearchService.cs), [forced alignment](../../src/LeviathanText.Application/ForcedAlignmentTask.cs), [IIIF](../../src/LeviathanText.Formats/IiifImport.cs), [bundles](../../src/LeviathanText.Application/ProjectBundle.cs), [API project](../../src/LeviathanText.Api/LeviathanText.Api.csproj).

**Done when:** global results exclude inaccessible projects; replacement preview and application agree under concurrent edits; witness alignment leaves uncertain passages unresolved. PAGE/ALTO/METS interchange preserves declared page order, track and type selection or reports losses. Exports remain downloadable after restart and become unavailable after expiry/revocation. API examples exercise the published schema against the actual routes.

### M6 — Team administration and resource operations

**Scope:** ES-12/13 and team grants in ES-08. Depends on M0 document/model permissions and durable job identities. Minimal training permissions/admission already ship with M4.

- Add team ownership/membership, inherited project/document/model grants, collaborator suggestions and configurable default train/invite permissions. Keep access checks consistent across list/search, image previews, jobs, models and downloads.
- Add browser session sign-in, profile management and account recovery using maintained ASP.NET facilities, while retaining API keys for automation and the local single-user mode. Add invitation/reset delivery configuration and bulk invitations; this plan does not send messages to anyone.
- Add per-user/project CPU/GPU time and storage accounting, configurable budgets, queue status and per-page task groups. An active-job limit remains useful but is not a resource quota.
- Introduce worker capability reporting and queue routing for supported accelerators. Qualify a network-backed durable store/broker before claiming multi-host operation; shared local SQLite is not that deployment architecture.
- Add health/readiness endpoints and operator views for failed/stuck tasks and resource use.

**Done when:** a two-team scenario proves inherited access and revocation across every affected endpoint. A user can sign in, recover access and manage their profile. Resource limits refuse new work consistently, and jobs are not assigned to workers lacking the required device/model capability. Multi-host support is advertised only after a restart/lease/failure qualification on that topology.

### M7 — Broader segmentation, model families and writing directions

**Scope:** ES-16 and the engine side of ES-05/07/13. Depends on M3 typed geometry, M4 datasets/training/library and M6 device capabilities.

- First define representative Greek page fixtures for curved lines, mixed headings/marginalia and semantic region types. Implement/qualify baseline-aware extraction and masks, then learned region classification/detection. Compare independently against the pinned eScriptorium workflow on identical images.
- Investigate C#-accessible inference and training for additional native architectures and compatible ONNX packages. Treat equivalents of D-FINE/combined segmentation and PP-OCR as explicit feasibility projects, not simple file-loader work. Keep unsupported families visibly unsupported.
- Extend direction-aware geometry, Unicode BiDi editing, label codecs and recognition for selected RTL/vertical profiles. A direction field or reversed string is not proof of recognition support. Add fonts/keyboards and models per declared profile.
- Qualify accelerated training/inference per OS, architecture and device; retain portable CPU behavior. New script/model support includes corpus and model provenance, representative labels and regression evidence for current Greek workflows.

**Done when:** each advertised profile has usable models, demonstrated train/reload/infer behavior where training is claimed, accurate geometry/direction, and per-profile evaluation evidence. Report layout coverage, reading order, CER/mark errors, correction effort, latency and memory separately. Feature availability does not establish better OCR accuracy or universal script support.

## First implementation increments

Start with a browser-only path from an empty collection to corrected text. These are concrete, reviewable increments; do not wait for all later schema work:

- [x] **ES-01a, browser image upload.** A collection editor can add multiple original captures. Mounted JPEG checks covered a rejected file within a batch, duplicate submission, interruption, revocation, and reopening after restart.
- [x] **ES-01a, PDF intake.** A collection editor can add a bounded PDF as ordered page captures. Two original manuscript photographs embedded in one PDF were opened in their original order. A malformed file produced no pages. An exact retry reused the two captures, which remained readable after an API restart.
- [x] **ES-02a, durable jobs for selected pages.** The collection can queue layout and named local OCR. It shows per-page results. Mounted checks verified that both operations leave unselected pages alone.
- [x] **ES-01b, attach one PAGE file to a registered image.** The workspace reuses the exact image and checks its frame, filename and dimensions. Basel and Bezae fixtures retained 71 source rows and their model-attributed L0 readings.
- [x] **ES-02a, thumbnail selection.** The optional view displays up to 12 local capture thumbnails at a time and keeps the same page selection. Six exact thumbnail images used 352,932 bytes across the six sources.
- [ ] **ES-03a, named transcription identity and migration.** Add the default-track migration and two independent tracks. Wire review, training, and search selection before exposing arbitrary copying.
- [x] **ES-04a, save and next.** The browser supports the combined action by button and keyboard. Mounted checks covered delays, focus, combining marks, and retained source OCR.
- [x] **ES-04a, filter the OCR queue by current diplomatic text.** Two manuscript pages kept their exact confidence order. Saving a reading removed it from the filtered list after the authorized read confirmed it.
- [x] **ES-04a, advance in OCR review order.** A confirmed keyboard save moved to the next ranked row on two source pages. Both cases had a different next row in physical reading order.
- [x] **ES-05a, edit line baseline points.** Mounted manuscript checks covered moving points under zoom, a one-pixel keyboard move, adding or removing a midpoint, native save history, and standard PAGE export.
- [x] **ES-05a, compare automatic layouts before saving.** Editors can inspect the original and contrast-adjusted proposals on the same image. Tests on both sides of GA 053 f. 248 verified each overlay, unchanged project versions during preview, and exact native geometry after an explicit save.
- [x] **ES-11a, polytonic Greek input.** The line palette inserts letters and punctuation as complete graphemes. Native draft, undo and durable save preserved exact code points on two manuscript pages.
- [ ] **ES-11b, custom keyboard definitions and fonts.** Add configurable mappings and round-trip keyboard exchange.
- [x] **ES-14a, selected standard PAGE export.** One ZIP download exported two chosen pages and preserved 323 line geometries and nine saved diplomatic readings. Both PAGE files matched their individual exports after normalizing the generation timestamps.
- [x] **ES-01, browser IIIF files.** A local Presentation 2 or 3 manifest can be previewed and imported from the browser. The 521-canvas GA 053 preview and import retained publisher order, references, rights and attribution. The retry reused its existing object after the browser lost the successful response. [Mounted IIIF evidence](../evaluation/iiif-browser-intake-2026-12-06.md)
- [x] **ES-02, page display order within a document.** The browser saved an independent presentation order and retained it after reloading and retrying an identical PDF. The original PDF page numbers and source checksums stayed bound to their captures. [Mounted page-order evidence](../evaluation/collection-page-order-2026-12-06.md)
- [x] **ES-03, comparison of saved readings.** The line editor compared two stored model results or a saved diplomatic reading and highlighted whole graphemes. Both Bezae cases displayed exact saved Unicode and whitespace.
- [x] **ES-04, zoom on the selected crop.** Authenticated Chrome enlarged two original Bezae crops up to 300%, panned with the keyboard and restored Fit. Those operations reused the original crop bytes.
- [x] **ES-05, edit a line outline.** The mounted editor inserted a point on the closing edge and saved the edited source-frame polygon on Bezae f. 81v. Its baseline, other lines and saved readings were preserved.
- [x] **ES-05, edit an existing region outline.** The mounted workspace moved a vertex on Vaticanus f. 1352 and confirmed the save after a lost response. PAGE export and reimport preserved all three regions, 133 line masks and baselines, and four diplomatic readings. [Region editing evidence](../evaluation/region-outline-2026-12-06.md)
- [x] **ES-05 and ES-08, installed local layout profiles.** The browser previewed and explicitly saved the configured private Vienna detector on both sides of f. 94. The overlay and all 110 saved lines matched the native CLI. The existing local model picker now includes trusted private NOMIKOS packages.
- [x] **ES-02 and ES-05, named layout for selected pages.** One browser request queued both Vienna sides. The Worker saved 110 lines with the same geometry and order as the single-page previews. A blank-source control returned `no-lines` and preserved the project version. [Batch evidence](../evaluation/named-layout-batch-2026-12-06.md)
- [x] **ES-07, reviewed dataset snapshot.** The browser exports exact registered source images, reviewed diplomatic lines and explicit train/development groups. The CLI validated the real-source snapshot. A separate generated snapshot completed one CPU epoch and recognized a held-back line after loading the checkpoint. [Dataset evidence](../evaluation/reviewed-training-dataset-2026-12-06.md)
- [x] **ES-09, current diplomatic collection search.** The collection can search authoritative L1 heads with the existing literal and base modes. Tests covered empty heads, exact scalar offsets, revoked access and stale responses.
- [x] **ES-10, exact witness alignment preview.** The workspace can align an imported line-divided reference against saved readings without changing the project. On Alexandrinus 70r it found two of 102 exact pairs and exposed ambiguity after duplicating one reference row. [Witness alignment evidence](../evaluation/witness-alignment-2026-12-06.md)
- [x] **ES-10, optional close witness matches.** The frozen matching rule proposed 83 correct pairs on 102 Alexandrinus rows and 23 on 23 Walters rows. Both held cases had zero wrong proposals. The user can inspect possible matches and unresolved rows alongside the exact saved crops. [Close-match evidence](../evaluation/witness-close-alignment-2026-12-06.md)
- [x] **ES-14, selected PAGE and original images.** An unmodified v26.10 receiver imported the browser ZIP and preserved both original images, 323 line masks and baselines, seven regions and nine diplomatic readings. [Stock ZIP intake evidence](../evaluation/page-source-archive-2026-12-06.md)
- [ ] **ES-04a, named-track comparison.** Add comparison and review across the independent tracks after ES-03a.
- [ ] **ES-07a, browser training for the supported native recognizer.** Follow the M4 dataset, permission, and job rules. Then extend to existing line segmentation and richer models.

## Verification and completion rules

- Each implementation milestone needs a browser scenario and corresponding API/service checks for its new behavior. Use generated documents for workflow tests; no live provider call or expensive training run is needed for this planning change.
- Before claiming training functionality, perform a separately scoped small fitting run exercising the real train/checkpoint/reload path. Respect the repository's fitting/corpus/locked-data capabilities and experiment output rules. Mocked orchestration tests do not demonstrate model training.
- Before claiming stronger layout/OCR support, freeze representative development/evaluation splits and compare baseline/candidate results per affected manuscript, papyrus and inscription profile under [the acceptance plan](../evaluation/acceptance-plan.md). Existing historical CER tables are not acceptance for these new features.
- Run the applicable engineering/web checks and document migration, Unicode, geometry, permission, recovery and export results. Preserve existing tests and report unavailable checks.
- Mark each ES row complete only when the relevant UI, API, persistence, export and documented limitations agree. Track “workflow parity” separately from “model/profile coverage”; leave research rows open until qualified.

## Evidence map for implementation review

| Finding | Primary local evidence |
| --- | --- |
| Imports exist but use server paths; browser CSV does not create pages | [API request records/routes](../../src/LeviathanText.Api/Program.cs), [collection screen](../../web/src/app/projects-page.ts) |
| Semantic layers/history are present; independent named tracks are absent | [TextRevision](../../src/LeviathanText.Contracts/TextRevision.cs), [NativeProject](../../src/LeviathanText.Formats/NativeProject.cs), [revision chain](../../src/LeviathanText.Core/Revisions/RevisionChain.cs) |
| Existing geometry and recovery should be extended | [GeometryService](../../src/LeviathanText.Application/GeometryService.cs), [geometry editor](../../web/src/app/geometry-editor.ts), [November recovery evidence](../evaluation/local-engineering-continuation-2026-11-24.md) |
| Training is real but not a browser/worker workflow | [CtcTrainer](../../src/LeviathanText.Training/CtcTrainer.cs), [CLI training cases](../../src/LeviathanText.Cli/Program.cs), [worker registration](../../src/LeviathanText.Worker/Program.cs), [training evidence](../evaluation/training-engineering.md) |
| Registry, roles and jobs are foundations, not absent features | [registry panel](../../web/src/app/model-registry-panel.ts), [LocalStore](../../src/LeviathanText.Infrastructure/LocalStore.cs), [UserKeys](../../src/LeviathanText.Infrastructure/UserKeys.cs), [JobEnqueuer](../../src/LeviathanText.Api/JobEnqueuer.cs) |
| Search and alignment are bounded | [SearchService](../../src/LeviathanText.Application/SearchService.cs), [ForcedAlignmentTask](../../src/LeviathanText.Application/ForcedAlignmentTask.cs) |
| IIIF currently targets P3; broader interchange is explicit work | [IiifImport](../../src/LeviathanText.Formats/IiifImport.cs), [existing interchange evidence](../evaluation/interchange-v2.md) |
| OpenAPI is deliberately absent pending a maintained dependency | [API project comment](../../src/LeviathanText.Api/LeviathanText.Api.csproj) |

Upstream source checks used the pinned [core models](https://gitlab.com/scripta/escriptorium/-/blob/v26.10/app/apps/core/models.py), [forms](https://gitlab.com/scripta/escriptorium/-/blob/v26.10/app/apps/core/forms.py), [core routes](https://gitlab.com/scripta/escriptorium/-/blob/v26.10/app/apps/core/urls.py), [API routes](https://gitlab.com/scripta/escriptorium/-/blob/v26.10/app/apps/api/urls.py), [API views](https://gitlab.com/scripta/escriptorium/-/blob/v26.10/app/apps/api/views.py) and [import parsers](https://gitlab.com/scripta/escriptorium/-/blob/v26.10/app/apps/imports/parsers.py), alongside the linked release notes and walkthroughs. The source review confirms features; it does not claim every deployment enables optional search, email or GPU services.
