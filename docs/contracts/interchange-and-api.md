# Interchange and API contract

Contract: **C0-0.4-draft** (proposal, not accepted). Issued 2026-10-18 by Instance A (A-PLAN). Status: **draft, open for review**. Revision history: 0.2 (initial) → 0.3 (native JSON serialization conventions §2.0 added; conventions implemented in `LeviathanText.Contracts.Serialization.ContractJson`). Depends on the transcription contract (greek-transcription.md) and domain-and-pipeline.md.

Source requirements: project-plan Section 3 (scholarly interchange, bounded TEI/EpiDoc profile), Section 4 (web workspace, AI integration), Section 6 (FMT/UI/AI package inputs), Section 7 (formats, AI, UI verification). This document is **prose and tables only**; it defines no OpenAPI file, no generated client, no schemas.

## 1. Supported formats and bounded mappings

### 1.1 Format inventory

| Format | Direction | Scope for the Greek release | Everything else |
| --- | --- | --- | --- |
| Native JSON | both | Full-fidelity project interchange | — |
| Diplomatic plain text (UTF-8) | export (import: labeled plain text) | L1 text, linearized in reading order | No geometry, layers, or uncertainty; loss report mandatory |
| TEI P5 / EpiDoc (bounded profile) | both | See §1.2; bounded `rend="direction:…;script:…"` orientation mapping | Unsupported markup → attachment + report |
| PAGE XML (supported subset) | both | Regions/lines, polygons, baselines, text, optional `readingDirection`/`primaryScript` | Unsupported elements → report |
| IIIF Presentation 2 and 3 | import (bounded) | Canvas/image references into workspace | No IIIF hosting. See §1.4 for caching. |
| ALTO (v4 subset) / hOCR (XHTML subset) | both (pilot) | Line boxes + line text; polygons/bbox and baselines; hOCR direction (`dir`, `ocr_vertical`); unsupported elements → report; no word segmentation is synthesized | ABBYY XML and PDF remain unsupported (recorded if offered input); ALTO direction is not mapped |

### 1.2 TEI/EpiDoc bounded profile

Pinned versions are an implementation-time decision; the contract requires pinning + fixture-based round trips before adapters ship (project-plan §3).

| Scholarly distinction | Native representation | EpiDoc/TEI mapping | Round-trip rule |
| --- | --- | --- | --- |
| Surface / image link | Surface entity + capture reference | `facsimile` → `surface xml:id`/`graphic url,n,width,height` | Round-trips; missing link appears in the export loss report |
| Line | Line entity | `lb n=` inside edition div, incl. `break="no"` and nested `textpart` | Round-trips incl. `@n` and `@xml:id` |
| Diplomatic text | L1 revision | Visible `lem`/edition text; supplied and expansion text excluded | Round-trips as visible text |
| Regularized reading | L2 revision + `alternative-reading` | `reg`/`orig` (or `sic`/`corr`) inside `choice` | Both readings round-trip |
| Abbreviation + expansion | L1 span + L2 link (`ExpansionRevisionId`/`ExpansionRange`) | `expan`/`abbr` (or `choice`) | Both halves round-trip |
| Unclear / illegible | `unclear` / `illegible` annotation | `<unclear reason=…>` | Round-trips as annotation; literal underdots never enter L1 |
| Gap (lost text) | `lost` + extent class | `gap` with `extent`/`reason` | Known/estimated/unknown extent is explicit; `unit` is not representable and is reported |
| Supplied text | L2 `supplied` | `supplied` (and `supplied reason`) | Never imported into L1; annotation anchored to L2 |
| Addition / deletion (witness) | L3 correction annotations | `add`/`del` (+ `addSpan`/`delSpan`) | Mapped; sequence preserved only where source orders it |
| Different hand | `different-hand` annotation | `handShift`/`@new`/`@hand` | Unattributed hands round-trip as unattributed |
| Alternative readings | `alternative-reading` set | `app`/`rdg` | All readings preserved; no silent lemma choice |
| Responsibility / provenance | Document metadata + revision metadata | `respStmt`/`change`/`idno`/`licence` | Document metadata round-trips; automatic revision-author mapping remains partial |

Unsupported/unknown elements: preserved in an **original-markup attachment**, reported by name/count in the import report, never silently flattened (project-plan §3). Import reports list every mapping decision that discarded information. Attachments are bounded (currently 2 MiB) and checksummed; larger sources are parsed but not retained, and the caller must keep the original file. Implementation evidence: [interchange-v2](../evaluation/interchange-v2.md).

### 1.3 Loss reporting (mandatory, all exports)

Every lossy export carries a machine-checkable loss report: which distinctions were dropped or flattened, per category (geometry, uncertainty, alternatives, editorial layers, provenance), with counts. "Explains any information lost in plain text or OCR-only formats" is a hard rule (project-plan §3). Export without a loss report for a lossy format is a contract violation.

### 1.4 IIIF import (bounded)

- Import preserves: source/canvas identifiers, attribution, license/rights statement text, and available views (multiple images of one surface are separate captures — never coordinate-merged without registration, project-plan §3).
- The CLI accepts a local manifest with `import iiif <projectId> <manifest.json> --pages` to keep each supported canvas as its own surface in published sequence order. Presentation 2 reads direct whole-canvas painting images in the embedded default sequence. It omits partial-canvas and unsupported image bodies and reports skipped canvases or additional eligible image bodies. It retains the declared attribution, rights URI, canvas label, image URL and image service identifier when present.
- The administrator's `POST /api/v1/projects/{id}/import-iiif` route accepts `manuscriptPages: true` and returns ordered `surfaceIds` and the declared rights URI. The grouped view keeps its single `surfaceId` response.
- Cached projects must remain usable offline; the cache records what was fetched and when.

## 2. HTTP API behavior (prose contract)

Versioned REST under a versioned prefix (e.g. `/api/v1/…`). JSON bodies only; UTF-8; all text fields are Unicode scalar text per greek-transcription.md §4. Resource shape follows the domain model (objects, surfaces, captures, regions, lines, revisions, annotations, jobs, models, exports).

### 2.0 Native JSON serialization conventions (implemented in `LeviathanText.Contracts.Serialization.ContractJson`)

These conventions apply to every contract record on the wire:

| Value kind | JSON form |
| --- | --- |
| Property names | camelCase |
| Enums | camelCase strings (`"revisionConflict"`, `"l1Diplomatic"`, `"notYetTranscribed"`); unknown strings and integer values are hard errors when read (schema-strict) |
| `EntityId` | its string form (`"ln-line17"`) |
| `ScalarRange` | `{"start":n,"end":m}` (half-open, scalar offsets) |
| `Confidence` | `"none"` or `{"value":x,"scale":"…"}` — absent confidence is `"none"`, never `0` |
| `Checksum` | `{"algorithm":"sha256","digest":"…"}` |
| Numbers | strict (no quoted numbers, no NaN/Infinity) |
| Records with dictionary payloads (e.g. `LeviathanError.Details`) | compare by content, not reference (round-trip equality holds) |


Native placement references have a narrow absence representation: `NativeLine.regionId`,
`NativeLine.frameRef` and `NativeRegion.frameRef` remain required properties but may be
JSON null for explicitly unplaced text/geometry. Their property-specific converter maps
null to the existing default `EntityId` and writes that absence as null. The exact old
writer sentinel `"col-"` is recovered as absence only in these three fields; loading
never rewrites the original document or assigns a region/capture. Other malformed
values, missing required properties and absent/malformed required entity identities
remain errors. Valid IDs are retained without new kind restrictions during native
forensic loading; semantic integrity is evaluated separately. This correction is integrated following narrow codec and persistence verification; see the [regression evidence](../evaluation/native-unplaced-reference-2026-11-06.md).


### 2.1 Core resource behaviors

| Area | Contract |
| --- | --- |
| Revisions | Reads may address any revision; writes target a parent revision and fail `revision-conflict` on stale parents (domain-and-pipeline.md §6). With `merge: true`, a stale parent is resolved by a bounded three-way merge; overlapping edits still fail with `conflictStart`/`conflictEnd`/`localText`/`remoteText`. |
| Project saves | A loaded project carries a store version; a stale save fails `revision-conflict` instead of overwriting a newer document. |
| Sessions | Server-issued, store-backed coordination records (`POST /sessions`, heartbeat, revoke, list). They bind a user to a node/surface and expire unless heartbeat; they are not authentication tokens or locks. |
| Provenance crosswalk | Read-only CSV rows per surface, line and fragment: native ids, external refs, image hash, revision/source ids. It never renumbers or merges entities. |
| Fragment grouping | Optional native fragment records group surfaces of one object with external refs/metadata. Project/object and surface-level GET/POST endpoints exist; boundaries are explicit and importers do not infer them from source availability. |
| Annotations | Created/updated against a named revision; scalar offsets in, scalar offsets out; server-side UTF-16 conversion endpoints are pure functions and versioned. |
| Geometry | Always bound to a coordinate frame; cross-frame requests without registration fail `frame-unregistered`. |
| Exports | Synchronous for bounded sizes; otherwise a job. Response includes export version, profile version, and (when lossy) the loss report inline or by reference. |
| IIIF import | A job; result lists imported canvases, captured attribution/rights, and anything skipped. |

Collection browsing sends `X-Leviathan-Project-View: pages` to
`GET /projects/{id}`. This read returns page names and the ordered object, surface,
region, line and capture identities at the current project version. The page and geometry
editors request `X-Leviathan-Project-View: surface=<surface-id>` for exact native surface data.
The response checks collection-wide identity uniqueness and includes the owning object's ID,
surface count and PAGE source checksum when present. Both views require the same project
access and send `Cache-Control: no-store`. The endpoint varies by the view header.

For `GET /lines/{id}`, `diplomatic` and `currentDiplomaticRevisionId` refer to the
same declared current L1. Both are explicitly `null` when no current revision
is declared, even if chronological `history` is nonempty. Clients should use
the explicit ID for anchors and save parents. An invalid declared pointer
refuses the read rather than selecting a historical or other-layer reading.

The surface diplomatic overview reports `rows[].hasSavedText` with each line ID.
It is true when the declared current diplomatic revision resolves and contains
non-whitespace text. The overview keeps the original text and missing-revision markers.
The OCR queue can filter on this flag while preserving the relative rank of shown lines.

### 2.2 Jobs and events

| Concern | Contract |
| --- | --- |
| Job creation | Returns job ID + status URI. Inputs validated up front; unknown model/profile → immediate rejection with the §6 vocabulary codes. |
| Progress | Server-sent events first (project-plan §4): `job.progress` (stage, percent/bounded counters), `job.stage-change`, `job.completed`, `job.failed` (with error object), `heartbeat`. Events are advisory; the job resource is authoritative. |
| Ordering/resume | Bounded process-local advisory replay after nonnegative `Last-Event-ID`; SQLite job state is authoritative. A trimmed/evicted/unknown cursor or live-queue loss emits `job.resync-required` with an empty SSE ID (clear browser cursor), then a freshly authorized snapshot. Snapshots have no event ID; terminal observations close the stream. Process restarts do not preserve history. Subscription-capacity refusal sends an explicit resync/snapshot and closes; clients must refresh rather than retry indefinitely. [Bounded contract](../tasks/bounded-job-events-2026-11-05.md), [worker observations](../evaluation/external-worker-job-events-2026-11-05.md). |
| Idempotency | Job creation accepts a client idempotency key; duplicate creation returns the existing job (domain-and-pipeline.md §5). |
| Cancellation | `cancel` on the job resource; event `job.cancelled`. Cooperative per §5 semantics. |

### 2.3 AI proposals over HTTP

| Field | Contract |
| --- | --- |
| Proposal creation | Client names: target spans (revision + scalar offsets), task type (`candidate-reading`, `word-division`, `expansion`, `accentuation`, `restoration` — visually separate tasks, project-plan §4), provider/model config reference, prompt version. |
| Provider passthrough | Provider identity, model, prompt/config version recorded on every proposal. Credentials are server-side only; never accepted from or returned to the browser. |
| Proposal record | Proposed text + span links + task + provenance + confidence semantics (§4 of domain contract) + acceptance status (`proposed`/`accepted`/`rejected`/`expired`). |
| Acceptance | Accepting a proposal creates an L2 revision with provenance; L1 is untouched. Bulk acceptance requires a dry-run preview first (project-plan §4). |
| Malformed responses | Provider responses failing schema validation become failed proposal attempts with the validation reason recorded; they never surface partial text as a proposal. |

### 2.4 Implemented endpoint inventory (pilot)

This is a summary of the implemented surface, not a new contract. Route names are stable
within the pilot; shapes follow §2.0 and errors use the closed vocabulary.

| Area | Routes |
| --- | --- |
| Projects | `GET/POST /projects`, `GET/DELETE /projects/{id}`, `GET /projects/{id}/stats` |
| Ingestion | `POST /projects/{id}/import-page`, `…/import-iiif`, `…/import-image`, `…/upload-image`, `…/upload-pdf`, `…/import-legacy` |
| Capture preview | `GET /projects/{id}/surfaces/{sid}/captures/{cid}/display` returns a JSON descriptor. `?includeImage=true` requests its bounded PNG and descriptor together. `GET …/display/image` accepts the descriptor’s quoted `derivativeId` as `If-Match`. |
| Page thumbnail | `GET /projects/{id}/surfaces/{sid}/captures/{cid}/display/thumbnail` returns a PNG no larger than 192 pixels per edge or 256 KiB. The route requires ordinary project read access and verifies the selected local source capture. Its derivative identity is specific to thumbnails. |
| Layout | `POST /surfaces/{id}/detect-layout`, `PUT /surfaces/{id}/reading-order`, `PUT /regions/{id}/line-order`, `POST /surfaces/{id}/lines`, `DELETE /lines/{id}`, `PUT /lines/{id}/geometry` |
| Transcription | `GET/POST /lines/{id}/revisions`, `GET /lines/{id}` (chronological L1 `history`, all-layer `revisions`, and explicit current L1 text/ID), `GET/POST /lines/{id}/annotations` |
| Orientation | `PUT /lines/{id}/orientation`, `PUT /regions/{id}/orientation` (direction/script; null = inherit/undeclared) |
| Exports | `GET /projects/{id}/surfaces/{sid}/{diplomatic,tei,alto,hocr}`, `GET /projects/{id}/{training-export,bundle,lines.csv,annotations.csv}`, and the capture-scoped PAGE layout export below |
| Search/QA | `GET /projects/{id}/search?q=&mode=literal|base`, `GET /projects/{id}/profile-report` |
| Greek New Testament lookup | `POST /projects/{id}/surfaces/{sid}/identify-new-testament` or `POST /surfaces/{sid}/identify-new-testament` for a uniquely resolved surface |
| Models | `GET /models` (packages under a configured directory), `POST /surfaces/{id}/recognize` (name only, verified package) |
| Jobs | `POST /jobs`, `GET /jobs[?status=]`, `GET /jobs/{id}`, `GET /jobs/{id}/events` (SSE), `POST /jobs/{id}/cancel` |
| AI | `GET /providers`, `POST /proposals`, `POST /proposals/{id}/accept`, bulk preview/accept |
| Auth (opt-in) | API key via `Authorization: Bearer`, `X-Api-Key`, or `?api_key=` (SSE); `Auth:ReadOnly` blocks mutations |

New Testament lookup accepts `{"reading":"diplomatic"}` for current L1 or `{"reading":"raw"}` for latest L0. It requires project read access and compares the longest contiguous saved reading against the bundled Greek reference. The response gives `reference`, `reading`, `hasText`, `analyzedLines`, `totalLines` and `match`. Weak, ambiguous and insufficient readings return `match: null`. A match gives `start`, `end`, `similarity`, `referenceExcerpt` and `variants`. Each variant gives a `kind` of `addition`, `omission` or `substitution`, exact `observed` and `reference` excerpts, and a half-open `observedStart` / `observedEnd` range in UTF-16 code units of the analyzed reading joined by LF. The similarity score uses Greek base letters. The lookup leaves project text and geometry unchanged.

`POST /projects/{id}/surfaces/{sid}/detect-layout?columns=true&checkThreeColumns=true&checkFourColumns=true&frameRef=…&preview=true` compares a proposed column layout with the displayed source. Set `normalizeLayoutContrast=true` for the contrast-adjusted route. With project write access and the primary capture available locally, the response supplies `surfaceId`, `frameRef`, `lineCount`, `method` and `previewPolygons` in original-image coordinates. The project version remains unchanged. To apply the chosen mode, submit the same parameters without `preview`.

Use `GET /projects/{id}/surfaces/{sid}/layout-profiles` to list the installed profiles for a page type. The response includes each profile's name, label and version digest. Send the chosen `layoutProfile`, `layoutProfileVersion`, primary `frameRef` and observed `layoutSourceSha256` with `preview=true` to the project-scoped layout endpoint. Apply the resulting layout by sending the same binding with the returned `layoutPreviewSha256` and omitting `preview`. The save checks the observed source bytes and ordered proposed geometry. For a legacy capture with a pending checksum, the same save records the verified SHA-256. A source or preview mismatch returns HTTP 409. A profile that finds no lines leaves the page available for another detection attempt.

`POST /projects/{id}/surfaces/{sid}/diplomatic-batch` saves up to 64 prepared L1 readings in one project write. Supply the preview's `projectVersion`, `frameRef`, `imageSha256` and `rows` of `lineId`, `parentRevisionId` and `text`. A null parent expects the line to have no current L1 revision. The route verifies the primary image and the current revision heads. It rejects the batch if any target is stale, belongs to a different frame, or appears twice. Matching existing readings leave their current revisions in place. A successful response returns the project `version` and the new `lineId` and `revisionId` pairs. Ordinary project write permissions apply.

`POST /projects/{id}/upload-image` imports one static JPEG or PNG of up to 16 MiB as a new `codex-page` surface. Image admission checks the workspace preview policy before saving a page. The raw source edge limit is 12,000 pixels, with up to 32 million source pixels for JPEG and 16 million for PNG. Send the original bytes as `application/octet-stream` and the URI-encoded basename in `X-Leviathan-Image-Name`. The endpoint requires project write access and returns `objectId`, `surfaceId`, `captureId`, and `reused`. Repeating the same filename and bytes in the same project returns their existing IDs. Administrator host-path imports support separate imaging and archival workflows.

`POST /projects/{id}/upload-pdf` uses the same transport and write access check. Send the URI-encoded basename in `X-Leviathan-Pdf-Name`. It imports one PDF of up to 64 MiB and 50 pages as an object with ordered PNG captures. The result contains `objectId`, `reused` and ordered `pages` of `{ surfaceId, captureId }`. Rasterization starts at 200 DPI and reduces the capture resolution as needed for the workspace preview limits. Documents above the whole-document raster budget are rejected before publication. The original PDF is retained and checksummed, with its filename in object metadata. The browser import creates page images without text or layout. Repeating the same filename and bytes in the same project returns the existing object and pages.

`POST /projects/{id}/surfaces/{sid}/captures/{cid}/upload-page?frameRef=…` attaches one UTF-8 PAGE 2013 or 2019 document of up to 2 MiB to a blank browser-uploaded image page with a single source capture. Send the XML as `application/octet-stream` with the URI-encoded XML basename in `X-Leviathan-Page-Name` and the preview's quoted `derivativeId` in `If-Match`. The PAGE image basename and raw pixel dimensions must match the selected capture. Coordinates must be integer source pixels within the image bounds. The endpoint requires current project write access and refuses stale previews and pages with existing layout or history. It saves the original markup with its SHA-256 and preserves the supplied geometry, the registered capture, and the existing object and surface IDs. The response contains `objectId`, `surfaceId`, `captureId`, `frameRef`, `version`, `lineCount`, `regionCount`, `attachmentSha256` and grouped parser `issues`. Standard PAGE text is imported as L1. PAGE with the existing machine recognition marker keeps its model identity and L0 readings.

If the upload response is lost, send a read-only `GET` to the same capture's `upload-page` route with `frameRef`, `attachmentSha256`, and the same `If-Match` and `X-Leviathan-Page-Name` headers. Compute SHA-256 over the submitted bytes excluding a leading UTF-8 BOM. With current write access, a matching retained attachment and unchanged imported layout return the same response fields at the current project version. A missing or nonmatching attachment or layout returns 204. A stale capture preview returns 412. The browser verifies the current whole project before showing the recovered layout and offers a manual retry if the page is still blank.

`POST /projects/{id}/upload-page-source-zip?preview=true` inspects a ZIP with 1–12 PAGE and image pairs. Send the ZIP as `application/octet-stream` with a 64 MiB limit both before and after extraction. The numbered LeviathanText `page/` and `images/` members follow PAGE number order. The flat eScriptorium PAGE archive follows its local `METS.xml` physical order. Each JPEG or PNG is bounded by capture admission, each PAGE XML file by 2 MiB and the combined PAGE files by 12 MiB. PAGE image basenames, raw dimensions and positioned geometry are checked. The preview returns `archiveSha256`, `manifestSha256`, `format` and ordered `pages` with file names, dimensions, geometry counts and grouped parser issues.

Confirm with the same POST and ZIP body, omit `preview`, and send the quoted `archiveSha256` in `If-Match`. Current project write access is required for both operations. A successful confirm appends one separate native object for each page in one project save. It retains the exact images, the PAGE markup and the ordered source manifest. A provided UTF-8 BOM is removed from the stored PAGE text, while the source manifest retains the original member checksum. The receipt includes the current `version`, `reused` and ordered page identities and image checksums. Repeating the exact ZIP rechecks its saved sources and returns their existing identities. A changed archive returns 412. A changed saved association or source returns 409.

`PUT /projects/{id}/surfaces/{sid}/captures/{cid}/regions/{rid}/outline` updates the outline of an existing region. Send the preview's quoted `derivativeId` as `If-Match` and a JSON body with the loaded `expectedVersion`, the region's exact `expectedPolygon`, and the proposed `polygon`. Points use raw `x` and `y` coordinates. The outline needs 3–256 vertices and must stay simple in both raw and standard PAGE pixel coordinates. The route checks new conflicts with the saved same-frame region and line geometry and requires current project write access. It returns `regionId`, `frameRef`, `polygon`, and the current `version`. A changed project version or prior outline returns 409 and a stale preview returns 412. The update preserves the region's other fields, region and line order, line geometry, and text.

Submit `layout.project` to `POST /jobs` with `projectId` and `surfaceIds` to select pages for layout. Set `searchWritingColumns` to `true` to use the learned column search on those pages. For selected local OCR, send `recognize.project` with the same selection and the registered `localModelName`. The worker checks the source-frame identity and checksum for layout or the saved crop geometry for OCR. The OCR job also binds the installed checkpoint. Queue a new job if the installed package changes. Job outputs contain an aggregate followed by one receipt per selected page. Supply the same idempotency key when retrying the same selection after a lost response.

`GET /projects/{id}/surfaces/{sid}/captures/{cid}/page-layout?frameRef=…&imageFilename=…` returns standard PAGE 2019 XML with the saved geometry, reading order and current diplomatic readings (L1). Address the primary capture and its source frame and supply the receiving document's exact registered image basename, up to 255 characters. The response is `application/xml` with `Cache-Control: no-store`. It requires ordinary project read access and makes no changes to the project.

The surface view can supply `registeredPageLayoutFilename` for an unambiguous browser upload with saved layout. When the client chooses that filename, `requireRegisteredName=true` rechecks it during the download. A stale or ambiguous registration returns 412. The receiver can still supply its own filename through the standard route.

`GET /projects/{id}/page-layout.zip?version=…&target=surf-…~cap-…~cap-…` downloads standard PAGE for up to 12 distinct pages with saved line layout. Repeat `target` for each selected surface, primary capture and frame. Supply the exact current project version. The endpoint requires project read access and returns `application/zip` with `Cache-Control: no-store`. Entries are numbered in request order and each PAGE file names its registered image basename. Registered image names must be distinct. The archive contains PAGE XML only, with a 2-MiB limit per document and a 12-MiB total limit.

Standard PAGE stores source coordinates as integer pixels. Export rounds fractional points and refuses a projected baseline or polygon with too few distinct points, a polygon with zero projected area, or new overlapping edges in opposite directions. The native project retains the saved coordinates.

Supply one explicit `rawModel` identity on that route for the existing eScriptorium-page handoff. The export uses the retained original PAGE identifiers and the selected model's latest machine readings (L0). It requires the imported integer geometry and original PAGE attachment to remain valid. An empty, repeated or unknown model selection fails the request.

The diplomatic surface response contains the plain `text`, its `lossReport`, and ordered `rows` of `{ lineId, text }`. Each row retains its source line identity and any newline inside the reading. The plain output remains the row texts joined by newlines. The response is served with `Cache-Control: no-store`.

The combined preview carries the UTF-8 JSON descriptor as standard Base64 in
`X-Leviathan-Capture-Display`. The header is bounded to 4,096 ASCII bytes. The
body is `image/png`, `ETag` is the quoted `derivativeId`, and `Cache-Control`
is `no-store`. The PNG and descriptor come from the same verified render
within the requested project, surface and capture. If the descriptor exceeds
the header budget, the endpoint returns its normal JSON descriptor. A server
that ignores `includeImage` also returns that JSON representation. In either
case the client can request the PNG using the conditional legacy endpoint.

The workspace uses same-origin `/api/v1` requests, including through its
development proxy. A separately configured cross-origin proxy must allow
the workspace origin and expose `X-Leviathan-Capture-Display` and `ETag` to
deliver the combined representation. A missing header can use the legacy
descriptor and conditional image under the current capture and credential.
If the first response exposed its `ETag`, the fallback descriptor must match it.
An authorization failure, source failure or mismatched descriptor stops that
preview request.

## 3. UI-facing behavior contracts (prose)

| Concern | Contract |
| --- | --- |
| Client generation | The TypeScript client is generated from the versioned HTTP contract during implementation (project-plan §4); this document is its prose source. |
| Text editing | Grapheme-aware selection/editing; editing operates on grapheme boundaries, scalar offsets under the hood. |
| Layers | L0/L1/L2/L3/L4 views are separately addressable; raw-vs-proposed comparisons are first-class views. |
| Undo/revision history | Undo acts through revision creation (new revision superseding), never by deleting history. |
| Rendering checks | Combining-mark rendering checks and the polytonic input palette are required workspace features (project-plan §4). |
| Coordinate fidelity | Overlay accuracy across zoom/rotation is a verification item (project-plan §7); the API must return geometry in stated frames sufficient to support this. |
| Offline | Cached projects usable offline; network calls are explicit user-configurable behaviors (project-plan §2). |

The line editor's **Greek characters** palette inserts a complete selected character
or combining sequence into the current diplomatic draft. It expands a partial
grapheme selection to its boundaries and preserves adjacent source characters.
The ordinary save and undo controls apply to the draft.

## 4. Open questions for reviewers

1. B/EVAL: does the acceptance plan need export/round-trip fixtures enumerated per material (e.g. an EpiDoc fixture with `gap extent=unknown`), and should those fixture *names* be fixed at contract level now?
2. AI (future): should proposal tasks have a closed or open vocabulary? (Proposed closed, with `other:<text>` escape hatch.)
3. UI (future): is server-sent-events-only progress acceptable through Phase 2, or should the contract reserve WebSocket upgrade semantics now? (Proposed: SSE only, revisit at Phase 3 shared workspaces.)
