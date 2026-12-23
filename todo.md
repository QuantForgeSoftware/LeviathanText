# LeviathanText — actionable work list

## Configurable GNT reference — December 8, 2026

- [x] Implement and verify runtime GNT selection in app/API/CLI, then update the four-page CSNTM report. [Validation and usage](docs/evaluation/new-testament-runtime-reference-2026-12-08.md).

## Project attribution — December 8, 2026

[Completed attribution and verification](completed.md#project-attribution--december-8-2026).

## eScriptorium feature parity — December 6, 2026

[Feature comparison, implementation sequence and acceptance criteria](docs/tasks/escriptorium-feature-parity-plan-2026-12-06.md). Baseline: eScriptorium v26.10. This is planned work; existing OCR, review, collaboration, registry and interchange capabilities are reused.

- [x] Audit the current source against pinned eScriptorium releases/documentation and identify 16 missing or partial capability areas.
- [ ] **M0:** Design additive document/transcription/taxonomy/dataset/model/artifact contracts and migrations; implement them with their consuming milestone.
- [ ] **M1 / ES-01–02:** Browser uploads, document/page management, selected-page jobs and registered crop/rotation workflows. Start with uploads into existing collections.
- [ ] **M2 / ES-03–04, ES-11:** Named transcriptions, comparison/copy, continuous editing, virtual keyboards and font settings.
- [ ] **M3 / ES-05–06:** Vector baseline/region tools, masks, custom ontologies, image/text annotations and usage overview.
- [ ] **M4 / ES-07–08:** Browser dataset selection and native training jobs; model versions, library, downloads and direct-user sharing.
- [ ] **M5 / ES-09–10, ES-14–15:** Corpus search/replace, witness/forced alignment, IIIF P2/METS, selected asynchronous exports and OpenAPI.
- [ ] **M6 / ES-12–13:** Teams and document/model access, browser account workflows, resource accounting and qualified device/worker scheduling.
- [ ] **M7 / ES-16:** Qualify semantic region models, curved-line extraction, additional model families and selected RTL/vertical profiles.

## Gemini 4 Neon recognition

- [x] Expose and verify the opt-in Bezae sigma draft profiles on the direct Greek manuscript benchmark.

[Neon setup, provenance and verification](completed.md#gemini-4-neon-manuscript-recognition)

## Greek manuscript OCR comparison

- [x] Run the eight-hour offline line-recovery plan and record the geometry, OCR, cache and token results. Completed December 5 with zero Neon credits spent. [Time-boxed checklist](project-plan.md#eight-hour-offline-line-recovery-plan--december-5-2026)

[Held-out edition-draft benchmark](completed.md#neon-edition-draft-on-held-out-new-testament-pages)

[Codex Bezae page and line results](completed.md#codex-bezae-on-four-pages-of-matthew)

[CSNTM stock application comparison, model screening and costs](docs/evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md)

- [x] Load private NOMIKOS adaptations through explicit CLI packages and replay all 871 verified supplied and BLLA rows with package provenance.

[Completed comparison](completed.md#gemini-4-neon-and-nomikos-on-vienna-phil-gr-130) · [NOMIKOS installation](completed.md#nomikos-greek-line-recognition)

## Nemotron whole-manuscript fine-tuning pilot — November 30, 2026

[Completed pilot](completed.md#nemotron-whole-manuscript-fine-tuning-pilot--november-30-2026) · [Results and selected adapter](docs/evaluation/nemotron-greek-lora-pilot-2026-11-30.md)

## Nemotron manuscript comparison — November 30, 2026

[Completed comparison](completed.md#nemotron-manuscript-comparison--november-30-2026) · [Results and replay](docs/evaluation/nemotron-greek-manuscripts-2026-11-30.md)

## Nemotron serving correction — November 30, 2026

Serving correction archived in [completed.md](completed.md#nemotron-serving-correction--november-30-2026). [Evidence and remaining model/runtime limits](docs/evaluation/nemotron-lmstudio-serving-2026-11-30.md).

Open and in-progress checklist items, grouped by the plan sections/phases. Plan narrative, requirements, source register, architecture decisions, gates and estimates live in [project-plan.md](project-plan.md); completed items are archived in [completed.md](completed.md).

Markers: `[ ]` open, `[~]` in progress; completed items are archived at cycle end.

Historical two-hour continuation: [handoff](docs/handoffs/two-hour-continuation-2026-11-06.md). Final backend engineering gate2375passes/18intentional exclusions with zero warnings/errors; prompt-contract screen24/24 normal and its narrow gates pass. Main imaging migration and scholarly/authorization gates remain open.

Latest verification: the [November 24 local continuation](docs/evaluation/local-engineering-continuation-2026-11-24.md) passed **3,926 backend tests**, **1,280 browser tests under each of two canonical headless seeds**, **335 Python script tests**, and the production build. The build retains the pre-existing 500 kB initial-bundle warning at 514.53 kB, 14.53 kB over budget and 26.35 kB below the pre-lazy baseline; recovery stores remain lazy, with visible-evidence export at 2.44 kB and full exact-scope export at 3.74 kB. Jobs, runs, users, audit, invite, project health, members and model registry are separate lazy chunks. An ordinary default-Chrome full run earlier hit the documented per-document History throttling class once; the isolated spec and both canonical launcher runs passed. Earlier: [final checkpoint 10](docs/evaluation/tester-package-checkpoint10-2026-11-11.md) passed 3,603 backend and 1,025 browser tests and exact generated package checks; the [later checkout](docs/handoffs/overnight-todo-2026-11-11.md#final-checkout-verification--november-11-0434-cst) passed 3,622 backend tests. See [resume and owner decisions](docs/handoffs/overnight-next-actions-2026-11-11.md) before testing. Historical reviews remain historical.

Historical parallel work: November 10, 14:06 CST → November 11 **05:00 CST**. Offline scoring, recovery preservation, native integrity/ownership and qualified resource diagnostics; no training. [Session plan](project-plan.md#parallel-actionable-todo-work--november-1011-2026), [live progress handoff](docs/handoffs/overnight-todo-2026-11-11.md). The November 6–7 session and its failed evidence remain historical.

Current local continuation: November 24, 2026. Bounded native geometry-history/review-target/conditional-value/correction-token/confidence-scale/layout-source/material-track/gap-extent/order-basis/capture-dimension/reading-order restore admission, ImageSharp fallback metadata reduction/query-credential cleanup, durable new-line creation, split/merge, line-geometry, line-order and region-order prepared/acknowledged evidence with capacity and async-boundary hardening, a bounded read-only download of currently visible recovery evidence, a full exact-scope recovery export with SHA-256 verification, a read-only offline inspector with same-scope packet comparison and browser-exporter parity fixtures for that evidence, and conservative cross-tab recovery-change invalidation, plus lazy loading for secondary shell/project panels. No training, provider calls, external contact, scholarly adjudication, commits or pushes. [Evidence](docs/evaluation/local-engineering-continuation-2026-11-24.md).

## New actionable recovery/integrity items — November 24

### Ready for bounded local engineering

- [x] **AUTH-UI-01f — full exact-scope recovery export:** added a read-only full-frame packet covering every target scope in all five stores, including unselected/deleted targets. Exact owner/frame scope, store-authoritative validation, global duplicate/cap/stability refusal, distinct packet format, SHA-256 display and inspector support are covered. Focused recovery suite passes 354, both canonical seeds pass 1,280, and full Python passes 335; build is 514.53 kB. Deterministic mid-scan same-key value/key-set mutations and a 129-observation aggregate-cap case prove mixed or oversized snapshots are refused. No import, replay, compaction or delete authority.

- [x] **AUTH-UI-01g — cross-tab recovery-change invalidation:** relevant localStorage changes now conceal evidence, block editing/download and require bounded in-place re-inspection before writes resume. Storage-generation and per-download attempt fences prevent stale inspections/downloads from clearing the block or newer copy state. Seven component controls pass; the focused recovery suite passes 338 and both canonical browser seeds pass 1,263. Atomic cross-tab serialization and live two-tab qualification remain open.

- [x] **AUTH-UI-01h — browser-to-inspector parity fixture:** committed two synthetic packets generated by the actual TypeScript exporter. Browser tests deep-compare both envelopes; Python tests validate the same bytes and comparison counts (3 same, 1 changed, 1 missing, 1 new). Full Python gate passes 333 and both canonical browser seeds pass 1,266; production bundle remains 511.61 kB. No import or replay authority.

- [x] **NATIVE-VERIFY-03m — remaining closed-vocabulary admission audit:** completed the first bounded optional-field slice by refusing undefined present `NativeRegion.LayoutSource` values while preserving null/omitted, singular and defined-composite evidence. Before repair, 2 Infrastructure admissions and 2 current/v7 destructive forced restores were reproduced; afterward 12 focused Infrastructure + 9 focused CLI controls pass, with 120 broader Infrastructure and 27 full enum-class CLI controls. Full backend gate: 3,781. Keep the broader optional enum/scalar audit open for separately demonstrated fields. A TextDirection numeric-string/composite hypothesis was tested and rejected because parsing already refuses numeric strings and all member combinations remain defined; no redundant guard was added.

- [x] **NATIVE-VERIFY-03p — defined optional object material track:** refused undefined present `NativeObject.Track` values while preserving null/omitted, all five singular `MaterialTrack` members and historically defined comma-composites. Before repair, 4 Infrastructure admissions and 2 current/v7 destructive forced restores were reproduced; afterward 20 focused Infrastructure + 11 focused CLI controls pass, with 172 broader Infrastructure and 102 broader CLI required-value/enum controls. Full backend gate: 3,872. No track inference, metadata policy or forensic-loading change.

- [x] **NATIVE-VERIFY-03q — defined optional annotation vocabularies:** refused undefined present `Annotation.GapExtent` and `Annotation.OrderBasis` values while preserving null/omitted, all singular members and historically defined comma-composites. Before repair, 4 Infrastructure admissions and 4 current/v7 destructive forced restores were reproduced; afterward 34 focused Infrastructure + 20 focused CLI controls pass, with 206 broader Infrastructure and 122 broader CLI required-value/enum controls. Full backend gate: 3,926. Existing non-`Lost` gap extent and order-basis-without-index compatibility remain unchanged.

- [x] **PERF-UI-01 — initial-bundle budget reduction:** deferred jobs, runs, users, audit, invite, project health, members and model registry while keeping auth, projects, offline, sessions and rendering eager. Initial assets drop 540.88→511.61 kB (29.27 kB); separate lazy chunks are emitted and both canonical seeds pass 1,264. The 500 kB warning remains at 11.61 kB over budget; further reduction needs another separately scoped boundary.

### Requires policy or authorization first

- [ ] **AUTH-RECOVERY-02a — authoritative delete receipt:** define an idempotent delete operation identity and committed-result receipt, then integrate client recovery. Until then, keep delete mounted-only and do not treat HTTP 204 as durable target confirmation.

- [ ] **AUTH-UI-01i — recovery compaction policy:** specify operator-approved compaction that never removes unresolved evidence, the only verified copy, or acknowledgement history without an audit manifest. Requires an explicit retention/adjudication decision.

- [ ] **QA-RECOVERY-01 — local two-tab qualification:** exercise concurrent generated writes, quota exhaustion, account switches, reloads and storage events in disposable browser tabs/profiles. Record exact outcomes; this does not replace human testing or authoritative receipt resolution.

- [ ] **SEC-UI-01 — local-recovery storage threat model:** document plaintext localStorage exposure on shared machines and decide whether optional encryption or profile-isolation requirements are needed. Do not silently introduce key storage without an owner-approved design.

## Active parallel work — November 10–11

Deadline: **November 11, 2026 05:00 CST**. Root coordinates offline streaming scoring, recovery-history download and PERF-02 finite harness qualification with parallel agents. Existing work and failed evidence are preserved; training and scholarly/rights gates remain unapproved. See [session plan](project-plan.md#parallel-actionable-todo-work--november-1011-2026).





















































































































































































































































- [~] **Fork7 whole-path qualification:** first actual fixed 223-case run failed at slot 014's RSS sample admission. Fourteen complete exact A21 outcomes/verified Fork7 loads, one partial case and 208 unattempted slots retained; actual group cleanup verified. Raw rejected value unavailable, so zero versus over-cap is unknown. No retry, retuning or adoption. [Independent failure review](docs/evaluation/tiff-fork7-wholepath-v2-actual-failure-independent-2026-11-10.md).


















- [~] **PERF-02 external direct-owner supervisor:** terminal harness has 47 preserved controls; frozen broker/runtime passes 89 source controls including a complete generated 100-observer/500-product request flow. Root independently reproduces 89 passes. Separate actual harmless OS qualification passes all 15 cases with launcher, guardian and all 12 reported fixture groups absent. Actual server GC and exact response qualification passed for both pinned API builds. The fixed observer overhead screen passed all 100 requests and the 1.10 gate (observed ratio 0.9961). The separate actual product diagnostic completed 500/100/400 with exact responses/state and verified cleanup; median was lower but p95 was higher in both shared-digest visits. [Actual product result](docs/evaluation/perf02-product-v2-actual-independent-2026-11-10.md). The generic dispatcher is hard-disabled. [Actual GC/response qualification](docs/evaluation/perf02-server-gc-response-v3-actual-independent-2026-11-10.md), [actual observer result](docs/evaluation/perf02-observer-v3-actual-independent-2026-11-10.md). [Runtime source](docs/evaluation/perf02-broker-runtime-v3-source-2026-11-10.md).







## VLM benchmark through LM Studio — 2026-11-04

Protocol: [VLM-BENCH-1](docs/evaluation/vlm-lmstudio-benchmark.md). Parallel briefs:
[A — LM Studio engineering](docs/tasks/vlm-lmstudio-engineering.md) and
[B — corpus/evaluation](docs/tasks/vlm-corpus-evaluation.md). The original assignment was
planning only. The subsequent three-hour assignment (2026-11-04 07:29–10:29 CST) activated
implementation and bounded inference diagnostics. Completed engineering items VLM-01/02/03/05/08
are archived in [completed.md](completed.md). No training or fine-tuning was authorized; the
[session handoff](docs/handoffs/vlm-session-2026-11-04.md) discloses two unintended synthetic
fixture-test epochs and the corrected verification filter.

- [ ] **VLM-04 (B + Greek reviewer/evaluator; VLM-01/03):** release reviewed references and frozen scoring/grounding/correction-effort criteria, including blank/damaged controls, witness variants, uncertainty and failure accounting; keep confirmation labels under separate custody.
- [ ] **VLM-06 (A executes, B scores; VLM-04/05 and explicit execution assignment):** freeze and run R0, V1 image-only and V2 image-plus-R0 on the same eligible crops; retain all three repetitions, failures, per-track CER/I-D-S/marks, grounding audits, correction effort and latency/RSS within the registered budget. Do not train.
- [ ] **VLM-07 (evaluator + A/B; VLM-06):** select at most one condition, freeze it and confirm on fresh reviewed physical units; require documented quality, grounding and workflow/resource gates or report failure/inconclusive evidence. No automatic release, default replacement or training-label acceptance.

- [ ] **VLM-09 (A; after VLM-04):** register natural raw/padded/scaled geometry comparisons once reviewed references and crop geometry are available. Keep preprocessing selection subject to reviewed development evidence. See the [engineering brief](docs/tasks/vlm-lmstudio-engineering.md).

Completed synthetic diagnostics and the word-screen retry are indexed in the
[VLM archive](completed.md#vlm-benchmark-through-lm-studio--2026-11-04).

Engineering evidence: [transport](docs/handoffs/VLM-A1.md),
[corpus/scorer/R0](docs/handoffs/VLM-B1.md), [CLI integrity](docs/handoffs/VLM-CLI.md).
The interfaces and role boundaries are agreed; Greek specialist and confirmation custodian
assignments remain unfilled under VLM-04/07. The 51-crop pilot is exploratory and cannot
close VLM-06: 44 lines are R0-training-exposed, seven repeatedly development-exposed,
and all source references remain provisional. Successful transport completion is not
content-format validity or scholarly acceptance. VLM-02 closes installed-runtime, image-input
and bounded-request engineering checks; combined memory/grounding/workflow acceptance is
still unproven under VLM-06/07. Geometry effects differ by model, and prompt-only valid JSON
did not guarantee blank-image grounding. The [session handoff](docs/handoffs/vlm-session-2026-11-04.md)
links all closed reports and the specialist packet.

## Review corrections — 2026-11-04

*(All checklist items in this section are completed and archived in [completed.md](completed.md).)*

Seven findings from the latest November 3 development batch and two editor defects found in cross-review are fixed against `6c9265f`. The [correction handoff](docs/handoffs/review-fixes-2026-11-04.md) records the changes, baseline regressions, final checks and operational limits.

## Review corrections — 2026-11-03

*(All checklist items in this section are completed and archived in [completed.md](completed.md).)*

The owner authorized all fixes from [the 12-hour review](docs/handoffs/review-2026-11-03.md), starting with data loss and registry security. Root integrates the disjoint scopes and verifies their regression evidence.

## NTVMR / CSNTM pilot

Next-run protocol and ownership: [D1–D5 and T0–T2](project-plan.md#p46-next-run-protocol--2026-11-02); evidence: [development-error investigation](docs/evaluation/p46-development-error-investigation.md).

Current parallel briefs: [B2 reviewed corpus](docs/tasks/p46-reviewed-corpus.md) and [A2 next training](docs/tasks/p46-next-training.md). B2 can prepare source/review evidence while A2 validates the loading contract; the next accuracy study depends on a named reviewed dataset handoff and a new frozen hypothesis/protocol. [The earlier closed study](docs/evaluation/p46-two-hour-study.md) found no qualifying T1/T2 improvement; the [evening expansion study](docs/evaluation/p46-expanded-training-study.md) also fails its registered screen. Neither promotes a model.

- [ ] **NT-15 / D1 (B + Greek reviewer):** publish `P46-reviewed-v1`; adjudicate all51 current proposed line targets/crop maps (old24 plus new27), including the original81-row specialist worksheet, expand toward 100 train / 30 dev / 30 reserved acceptance lines on disjoint physical leaves, include faded training material, and hand off rights, profile, hashes, geometry and exposure counts. Extends NT-02/03/05/11; no acceptance status is inferred from source availability.
- [ ] **NT-17 / D3 (A; NT-15/16):** pass the reviewed 4–8-line training-only control (≤2% CER within 4,000 updates); freeze dataset, seeds, matched update count, scoring, quality/resource criteria and transform versions. Stop and investigate if the control fails.
- [ ] **NT-18 / D4–D5 (A executes, B/evaluator reviews; NT-17):** run the fixed nine-run T0/T1/T2 matrix at seeds 42/1729/2026 and ≤6,000 matched updates; retain all results, per-leaf errors, resource measurements and reload evidence. Select against the matched baseline or stop; reserve fresh acceptance leaves, require profile-matched regression checks before promotion, and keep NT-08 scholarly release thresholds open.
- [~] **NT-20 / resource validation (A; before promotion):** verify a dependency-level correction or bounded mitigation for the native retention reproduced in TorchSharp module construction and named-parameter marshalling. Compare exact frozen baseline/candidate workloads before claiming a correction or performance acceptance. [Native allocation report](docs/evaluation/nt20-native-allocation-attribution-2026-11-04.md). The [45,000-cycle run](docs/evaluation/sustained-lifecycle.md) rises240.41MiB in sampled RSS despite balanced lifetime counters; the [five-route probe](docs/evaluation/p46-memory-investigation.md) narrows the question without identifying a cause. Keep OS RSS, wrapper counts and training/inference measurements distinct. Trainer-owned optimizer cleanup and failed-loader cleanup have verified before/after evidence, but original full-budget matrix training RSS remains unavailable. Validate representative natural full-page recognition, remaining API/store-worker deployment routes and supported target platforms before broader claims; do not reopen the closed accuracy search. *(A bounded 2,000-request API/store read-route probe shows no monotonic RSS growth, and a 200-page single-worker import burst stayed ~130–150 MiB; the later [overnight two-worker soak](docs/evaluation/overnight-worker-soak-2026-11-05.md) completes synthetic import concurrency and sustained queue coverage, while model loading and representative natural collection workloads remain — [route probe](docs/evaluation/route-resource.md), [worker probe](docs/evaluation/worker-resource.md).)* Preserve the [bounded training-resource evidence](docs/evaluation/p46-two-hour-study.md#bounded-training-resource-probe) and [review packet](docs/handoffs/p46-evening-maintainer-review.md). New registered comparisons complete8,000 generated jobs and120 retained-P46 page attempts/3,240 L0 revisions, with54 clean worker exits and exact output parity, but no consistent peak-RSS reduction. The natural replay uses81 proposed bands and a legacy checkpoint without labels/scoring; it does not validate original-resolution/tiled workloads. [Worker comparison](docs/evaluation/nt20-worker-budget-2026-11-05.md), [P46 resource comparison](docs/evaluation/nt20-p46-page-resource-2026-11-05.md).

Plan: [project-plan.md §12](project-plan.md#12-ntvmr--csntm-manuscript-pairing-pilot--2026-11-02). Status: **P46 Michigan selected; registered provisional accuracy studies closed; no model promoted**. The [historical height-32 report](docs/evaluation/p46-provisional-training.md) records73.97% selected development CER; the [earlier matched height-16 study](docs/evaluation/p46-two-hour-study.md) records median selected CER77.17% T0 /79.45% T1 /78.54% T2. The [evening expansion study](docs/evaluation/p46-expanded-training-study.md) adds27 provisional rows, giving44train/1,504scalars and unchanged7dev/219scalars. Its primary final medians81.28→80.82% fail the≥5-point screen; the three new-leaf diagnostics remain77.84–84.93% CER. Final-fixed-budget and development-selected metrics are distinct. All81 specialist decisions remain pending; the new27 accepted fields are also blank. [Six staged surfaces](docs/data/p46-expanded-provisional-corpus.md) now have source-exposed provisional training assignments; [earlier78–80 candidates](docs/data/p46-earlier-leaves-candidates.md) remain metadata-only/unassigned. Next: B2 adjudicates all51 current line identities/targets/geometry and broadens reviewed coverage; A2 consumes an accepted version and a new prespecified hypothesis before more accuracy experiments. NT-20 retains documented resource/platform gaps. The pilot is workflow evidence, not a release model. Completed NT-12/13/14/16/16b/19/21 are archived in [completed.md](completed.md#ntvmr--csntm-pilot--2026-11-02).

- [~] **NT-01 / G0 (owner + B):** appoint Greek reviewer/evaluator, shortlist accessible image/transcript witnesses, select one and inspect three pages; record exact asset terms and intended uses. Block acquisition on unresolved rights. *(Owner selected P46 Michigan. Item manifests APIS3612/3613/3614 explicitly state public domain/PDM1.0; source TEI is CC BY4.0. All three images visually match the expected page sequence at preliminary review. Generic side labels, catalogue range/count discrepancies and label hazards are recorded. Named scholarly reviewer/evaluator and final adjudication remain pending.)*
- [ ] **NT-03 / G1 (B + Greek reviewer):** assemble and confirm 10–20 page matches with evidence, unresolved states and a repeat-import/dedup report; do not assume page-number equality.
- [~] **NT-04 / G1–G2 (A):** implement the bounded NTVMR mapping and existing-editor integration after sample inspection; preserve unsupported markup and separate source/reference text from accepted labels. Include focused import/version/error checks. *(Bounded TEI path now preserves NTVMR-style word spaces, non-numeric verse `@n`, `<pb>`, orig/corr apparatus, standalone `<abbr>` and overline signs, with an attachment and tests. Historical P46 page 1440 smoke: 30 lines / 11 L2, no unsupported-element loss, verse/overline/corr round-trip; multi-page TEI can be imported per `--page` folio. Nine archived pairs now pass import and attachment replay with the versioned source contract. The corrected physical importer now yields27/26/28 new rows and preserves explicit language metadata; old projects are not migrated. Remaining: accepted real records, three remaining annotation mappings, and editor workflow checks — [historical evidence](docs/evaluation/interchange-v2.md), [physical correction](docs/evaluation/p46-physical-tei-lines-2026-11-05.md), [language preservation](docs/evaluation/tei-language-metadata-2026-11-05.md).)*
- [ ] **NT-05 / G2 (Greek reviewers + B):** place and independently review a provisional 50–100 line subset, adjudicate disputes and publish actual usable counts, annotation policy and time spent. Keep unsupported/unreviewed spans explicit.
- [~] **NT-06 / G3 (A + B):** demonstrate selected-layer export, reversible external IDs, non-destructive repeated import and backup/restore; compare accepted records to originals. Any eScriptorium round trip uses a disposable project copy. *(TEI export now carries both layers/facsimile/verse ids, `--skip-duplicates` gives a non-destructive repeat-import report, and a backup→restore smoke on the 30-line P46 page-1440 project preserved the document and attachment. Nine archived pairs now pass duplicate checks and selected-layer restore/export parity. Local-root image portability has a byte-verified three-page P46 rehearsal. Remaining: accepted-record comparison, collection-level/remote/relative-path portability, and any eScriptorium round trip.)*
- [ ] **NT-07 / G4 (owner + B):** confirm CSNTM/holding-institution permissions and a small candidate image set before acquisition; then produce a manually verified crosswalk with gaps and effort measurements. Register/review transferred geometry or annotate each new photograph independently before calling it a training pair. No automatic contact or bulk download.
- [ ] **NT-08 / G5 (evaluator + A/B):** if authorized and justified by reviewed data, freeze splits, models, scoring and thresholds; compare raw recognition, correction effort and resources with baseline/no-regression evidence. Keep model tuning separate from locked labels; add an unseen witness before generalization claims.
- [ ] **NT-09 / G6 (owner):** review the authorized demonstration package and choose whether to seek collaboration, expand data/model work or stop. Contact, deployment and publication require their own authorized scope.
- [ ] **NT-10 (A integrator + B):** maintain disjoint ownership, versioned `NT-PILOT-A`/`NT-PILOT-B` handoffs and peer review. The versioned A/B intake and mechanical handoffs are available. Measure scholarly review and correction effort on the first three pages after the owner appoints a reviewer.
- [ ] **NT-11 (Greek reviewer + A/B; before NT-08):** adjudicate findings P46-R01–R10, place source-frame line geometry, define original/corrected and visible-mark targets, and exclude or independently crop restored/uncertain rows. Treat pages 1440/1450/1460 as development/review material and choose fresh acceptance data. Do not train from flattened TEI or partial image downloads.

## Now — doable without external inputs

- [~] **MID-23 (parallel):** update ImageSharp and frontend toolchain within compatible supported ranges to resolve the current concrete dependency advisories; verify decoding/AI/browser behavior and repeat audits. *(Frontend audit is clean and AI's strict-PNG dependency was replaced; Imaging still has six advisories. The pixel-only ImageSharp fallback now skips metadata with exact generated pixel/checksum parity, but SEC-01 owns the remaining permissive-backend and dependency work.)*

These are the active code/docs slices that do not require reviewer decisions, fresh image/label pairs, rights grants, or verified model weights. Parent capability sections below retain broader unfinished work and their acceptance gates.

## 3. Reference capability inventory and release scope

### Greek transcription contract — required before labeling data

- [~] Support polytonic accents, smooth/rough breathings, diaeresis, iota subscript/adscript and combining sequences wherever present, including later manuscript hands and editorial readings. Preserve their presence and absence. *(mark ordering/NFC mapping and per-character Unclear editing implemented; specialist ratification and broader corpus validation remain.)*

### Scholarly interchange

- [~] Define a bounded TEI P5/EpiDoc profile for surfaces/image links, lines, original/regularized readings, abbreviations/expansions, unclear/gap/supplied text, additions/deletions and responsibility. Pin schema versions and specify supported import/export round trips before implementation. *(Layered profile implemented and round-trip tested, including facsimile, `@n`/`@xml:id`, L1/L2 links and loss reporting — [evidence](docs/evaluation/interchange-v2.md). A bundled bounded-profile XSD now validates the emitted shape; official EpiDoc constructs outside the bounded vocabulary remain loss-reported.)*

- [~] Support local high-resolution image sets first and a bounded IIIF import workflow in the Greek workspace, preserving source/canvas identifiers, attribution and available views. Keep cached projects usable offline. *(IIIF P3 import with per-view captures/attribution and checksummed on-demand image cache; offline after fetch. TIFF works through an ImageSharp full-frame fallback; general tiled decode remains unsupported; high-res sets work when decodable.)*

## 5. Independent model and data strategy

- [ ] Assemble independently licensed initial corpora and consented/owned project samples. Record provenance, allowed uses and redistribution terms separately for images, annotations and weights.
- [ ] Split by physical witness/object and, for generalization tests, by hand/collection before augmentation. Keep fragments, alternate lighting captures, crops and derived images of one object in the same split. Track repeated passages and editions separately when evaluating AI or language-assisted reading.
- [~] Build region/baseline detection and reading-order training modules; specify their annotations, loss functions and evaluation contracts before implementation. *(line detection: patch/row CNN trained on PAGE boxes with page-level splits, opt-in per material, architecture/package validation, dev-tuned decoding; measured M02a P 0.965/R 0.987 vs projection 0.523/0.545 and page CER 0.971→0.942. Bounded column grouping from line centers and an opt-in two-column projection split (including RTL column order) are implemented (synthetic tests); learned reading order/column segmentation remain; P01 model not adopted).*
- [ ] Bundle or distribute an initial model only after its rights and measured capabilities are recorded. A working engine without usable weights is not a usable OCR release.
- [~] Define a native model package: architecture/version, weights, tokenizer, preprocessing, directions/scripts, runtime requirements, provenance, metrics, hashes and license metadata. *(manifest/model card now carry architecture, tokenizer/preprocessing, directions/scripts, runtime, provenance, license, metrics and checkpoint/label hashes; distribution remains blocked on verified weights/licence.)*
- [~] Reject executable model payloads; enforce archive size/path limits and compatibility checks. *(model/metadata/manifest/optimizer size bounds, executable-payload rejection and incompatible-package checks; packages are directories, so archive-path checks are not applicable.)*
- [ ] Treat Kraken `.mlmodel`/`.safetensors` weight compatibility as optional research, not guaranteed migration. Weight files alone do not define a compatible architecture. Never require Kraken to load models.

### Corpus acquisition and annotation deliverable

- [ ] Select at least one concrete pilot collection per track and prepare real image-to-line/transcription pairs. A published normalized text or isolated-character dataset is not automatically a line-recognition training set.
- [ ] Audit every proposed test transcription against its exact image, with independent second review and adjudication. Retain unresolved alternatives instead of forcing agreement; specify which spans receive exact scoring and which receive separate uncertainty scoring.
- [ ] Extend the [PAGE sign inventory](docs/data/greek-page-sign-inventory-2026-11-04.md) with reviewed visible signs, ligatures, marks and damage states. Prioritize future authorized examples by measured coverage and learning curves.
- [ ] Choose seed weights only after verifying Greek/material coverage, C# loading and distribution terms. Otherwise train the initial model in C# from authorized data; public Greek weights are not an assumed dependency.

### Intake backlog, ownership and unresolved gaps

- [ ] **MAN-01 (D-M):** resolve M02b/c upstream photo attribution, resolve the M01 folio/hand crosswalk and count discrepancies, and audit visible readings. The M01/M02a local pair audit, M02b/c PAGE/split audit and all84 M02b/c raster joins/dimensions are verified;1,809 source lines remain unaccepted. [Raster evidence](docs/data/manuscript-raster-intake-2026-11-05.md). [Local PAGE intake](docs/data/local-greek-page-intake-2026-11-04.md). Add M03 only with its distinct obligations retained. Propose witness/hand holdouts, not a random line split.
- [~] **PAP-02 (D-P):** produce an include/exclude ledger for reusable P02/P03 images; resolve P04's source-rights mapping. Match P05 texts to authorized photographs, including a Greek-only P06 inventory, and estimate missing line-label work. [Metadata rights and overlap audit](docs/data/papyrus-rights-overlap-2026-11-04.md) records preliminary ledgers, exact P05/P06 links, and unresolved item/cliplet checks.
- [~] **INS-01 (D-I):** count the intersection of Greek text + photograph + usable terms in I01 and inventory I02. Create source-linked visible readings, line geometry and uncertainty annotations; preserve the published edition separately. Keep I03 as its own auxiliary benchmark. *(tooling delivered: EpiDoc text-first import as L2 reference, manual unplaced-line box placement, namespaced ids, and static review packets with crops/current text/decision CSV + review apply; ISic001151 smoke green. [Metadata intake](docs/data/inscription-intake-2026-11-04.md) identifies 438 conservative I01 candidates and 18 Greek-text/photo I02 entries. Exact image grants, line geometry, and epigraphist decisions remain required.)* The [15-object Classical-period handoff](docs/data/classical-inscription-shortlist-2026-11-05.md) now records exact draft editions, source dates,19 object views/60 auxiliary canvases and an explicit British Museum NC-SA photo attribution; zero photographs or labels are cleared. ISic001432 is first for metadata/permission follow-up only.
- [~] **DATA-02 (integrator + data workers):** deduplicate across sources using object/TM/inventory IDs and image lineage. All views, recto/verso, fragments, crops, alternate editions and derived glyph sets from the same object stay in one split; audit P01/P02/P03/P04 overlap explicitly. *(Read-only `data audit-overlap` reports repeated external/fragment/surface refs, image checksums and cross-surface line source ids; inventory notes duplicate content. The metadata audit records P02 train/test TM overlap and P03/P04-Hell parent IDs. Exact cliplet parent and rights reconciliation remain. [Audit](docs/data/papyrus-rights-overlap-2026-11-04.md).)*
- [ ] **DATA-03 (Greek reviewer + workers):** adjudicate a development pilot, including P01 visible readings and flagged geometry, and lock separate acceptance objects. Confirm P01 upstream photograph terms before broader use or release; record ambiguity and annotation completeness. Publish actual counts and annotation effort before committing to a release accuracy or date.

## 6. Delivery backlog and acceptance gates

### Phase 0 — Greek evidence, contracts and feasibility

- [~] Select pilot manuscript, papyrus and inscription collections, representative hands/styles, target development/deployment hardware and expected collection scale. *(partially: pilot candidates pinned from the license register — P01 (papyri), M01+M02a (manuscripts), I01 (inscriptions); final selection is the project owner's; hardware = macOS arm64 CPU pilot machine only)*
- [~] Deliver the transcription handbook, corpus manifest and expert-adjudicated pilot/test sets from [project-plan.md §5](project-plan.md#5-independent-model-and-data-strategy). Label the source type and unsupported conditions explicitly. *(contract set = the handbook's core; per-track audit records live; expert adjudication pending — nothing is adjudicated yet)*
- [~] In a later implementation task, prove C# autograd, CTC loss, variable-width batching, normalization/tokenization, training, optimizer-state resume, checkpoint reload, decoding and inference on real Greek lines from the selected tracks. A toy tensor example does not pass this gate. *(papyri track: proven end-to-end incl. locked split; manuscript track: trained + page-holdout scored; cross-witness M02a→M01 gap measured; inscription track has no labels yet — mechanics only proven via TEI import path)*
- [~] Compare automatic and manually supplied layout for all three tracks. Record extraction failures and preserve marks around line boundaries. Test enough real images to expose material-specific failures; a single image per track is only a smoke test. *(measured with one-to-one matching: projection P 0.403/R 0.473; learned row-logit underperforms (negative result); patch/row CNN opt-in per material reaches P 0.965/R 0.987 on M02a held-out and lowers page CER 0.971→0.942, while P01 out-of-domain degrades and the P01-trained variant is not adopted; multi-column/curved/rotated still unsupported; projection remains the default)*
- [~] Package and run the candidate C# path on the actual target machine(s), recording native dependencies, train/inference duration, peak RAM/VRAM, pilot/development-set accuracy and unsupported accelerators. Prove high-resolution image/TIFF handling and select the imaging backend. Reserve locked test sets for acceptance after model/configuration selection. *(pilot-machine measurements recorded: 0.105 s/line training, 1614 MB allocations, CPU backend; TIFF supported through an ImageSharp fallback that still materializes a full frame; high-resolution banding remains format-dependent)*
- [~] Choose and prove the initial-model route per track: compatible seed weights or a minimal C# training run from authorized line data. If no route works for a track, retain it as an unresolved release blocker, not assumed model availability. *(papyri + manuscripts: C#-from-scratch route proven mechanically; inscription route: unresolved blocker — no labels exist)*
- [ ] Compare LeviathanText against a fixed released eScriptorium + Kraken workflow where the material has a suitable published checkpoint. Record the release, checkpoint hash and scope, and collect expert correction time as an operational baseline. [CSNTM comparison protocol](docs/evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md#comparison-protocol)
- [ ] Review and freeze the [evaluator acceptance sheet](docs/evaluation/evaluator-acceptance-sheet.md) after eligible baselines, reviewer and custodian are assigned. Record runtime versions, owners and budgets. The [ONNX feasibility decision](docs/evaluation/onnx-crnn-feasibility-2026-11-04.md) retains native TorchSharp for production.

### Phase 1 — Greek engine, minimal training and CLI

- [~] Implement image preparation, tiling, manual/imported line annotations, baseline/layout inference, extraction, recognition and alignment, with bounded resource use. *(done: import/crop/extraction, auto layout (projection R=0.506 on real pages; learned attempt underperforms — recorded), recognition + alignment plumbing, bulk import via bounded pipeline; large JPEG/PNG line extraction now uses bounded scanline bands. TIFF is supported through a full-frame fallback, without a general peak-memory guarantee. Gray8 and padded-row projection and feature scans now have exact regression evidence. Remaining: curved/merged-gutter layout and a general tiled decoder.)*
- [~] Support unspaced Greek recognition, visible diacritics and signs, uncertain spans and explicit model/profile selection per material/hand. Keep model outputs separate from expert annotations. *(label set supports spaces/diacritics; profile selection is per-run; model-vs-expert separation is contractual; unspaced accuracy unmeasured at scale)*

### Phase 2 — scholarly workspace and initial AI assistance

- [~] Add ASP.NET Core API and Angular collection/object/surface/job workflows, local capture import and bounded IIIF import. *(API: projects/imports/layout/transcription/exports/search/QA/models/jobs/review/auth/sessions; Angular: collections, surface view/editor, geometry, review, search, jobs, exports. Remaining: deeper concurrent-workspace operations (the surface view and workspace panels already manage sessions); project/surface/line deep links and previous/next surface navigation are live.)*
- [~] Implement Greek input, geometry/order correction, diplomatic/editorial views, source-linked alternatives, lacuna/uncertainty markup, abbreviations and historical correction layers. *(done: polytonic editor, geometry/order correction, dual-pane L1/L2 diff, all-kind annotations with retraction, alternatives accepted into L2, mark rendering, L0 confidence view, line source-excerpt preview, abbreviation expansion linked to L2, and correction-sequence replay/order panel. Guarded geometry saving and all resize handles are verified. Remaining: specialist validation of real expansions and evidenced orders.)*
- [~] Add local and hosted AI adapters with user-selected models/prompts, credentials, capability discovery, retries and resource/spend settings. *(B: provider schema/registry, scripted double, local Ollama transport smoke; workspace proposal panel. Hosted calls unproven; configured spend/request caps are shown in the provider picker.)*
- [~] Deliver candidate readings and optional word division, expansion, accentuation and restoration proposals, with opt-in acceptance and persistent editorial labels. Support evidence inspection and alternative readings in the editor. *(propose/accept → L2 with provenance, the editor alternative-reading flow and a source-capture link are live; task-specific source-excerpt inspection and full task coverage remain.)*
- [~] Validate keyboard input, grapheme selection, mark rendering, undo, crash recovery and source-coordinate links. Support safe local hosting; shared-server authentication/authorization must be complete before shared deployment. *(validated: Cmd/Ctrl+S/Z, scalar↔UTF-16 conversions, rendering, undo, drafts, coordinate links. Shared server now has local accounts, roles, hashed keys, user management, auth audit, opt-in per-project membership, invitation UI, presence and server-issued TTL sessions; the workspace API-key panel is live. Remaining before shared deployment: SSO/refresh-token policy and broader shared-workspace operations. Surface and admin session panels already list and revoke sessions.)*

### Phase 3 — expanded Greek training and generalization

- [~] Expand C# training into a complete experiment workflow: dataset versions, comparable runs, learning curves, error analysis and reproducible reports. *(run registry + per-line `evaluate lines` error drilldown with CER/base/mark/confusion CSV/JSON, a Markdown report artifact, caller-supplied acceptance checks and recorded evaluation runs; missing: the specialist-owned frozen threshold sheet itself.)*
- [~] Deliver trainable segmentation and hierarchical reading order, class/taxonomy changes and recovery. Keep region-based alternatives available where line extraction is unsuitable. *(line-band segmentation delivered as an opt-in learned detector; explicit-group expansion, bounded column grouping and an opt-in two-column projection split with synthetic tests exist — [evidence](docs/evaluation/layout-columns.md); learned hierarchical/column segmentation, merged/shallow gutters and recovery remain)*
- [ ] Expand recognition to new hands, fragment conditions and inscription styles using additional real data; evaluate unseen-object and unseen-hand generalization separately.
- [~] Add annotation prioritization/active learning and optional advanced pretraining; quantify regression on previously supported profiles when models change. *(transparent active-learning priority queue (missing/empty L0, low confidence, unreviewed, disagreement) with CLI/CSV; declarative per-profile regression suite over recorded run metrics; no trained prioritization model yet.)*
- [~] Add authenticated shared workspaces, concurrent edit handling, model catalog adapters and collaboration workflows if required for the deployment. *(accounts/roles/hashed keys/auth audit + workspace key panel + opt-in per-project membership + admin panels + store-backed presence + invitation tokens with UI + server-issued TTL session registry + optimistic project versions + three-way line merge done — [evidence](docs/evaluation/collaboration-concurrency.md). The surface view now creates/heartbeats/revokes a session and uses it for presence. Guarded line geometry now rejects stale edits and keeps drafts. Remaining: edit locking, merge beyond that guard, review and annotation concurrency, ownership policy for historical/global jobs without a project, active-unit revocation limits and broader workspace operations. Bound jobs now reauthorize before dispatch and between surfaces; event streams reauthorize during replay/live delivery and idle observations. An active surface may finish, and committed work is not rolled back. Project-job reads and cancellation enforce configured membership. [Job authorization evidence](docs/evaluation/job-project-membership-2026-11-04.md).)*

### Phase 4 — wider replacement scope

- [~] Add printed Greek editions/critical apparatus layouts and other scripts according to user priorities. *(Bounded edition HTML export renders L1/L2 plus a line-by-line apparatus with print CSS; full critical-edition layout and other scripts remain.)*
- [~] Add explicit RTL/BiDi/vertical direction and script metadata per region/line, and use it in editing/display/interchange without guessing from language. *(native fields + PAGE readingDirection/primaryScript + hOCR dir/ocr_vertical + ALTO BASEDIRECTION + bounded TEI rend round-trip; API orientation endpoints; editor/display support, with dual-pane direction/alignment. Remaining: full BiDi layout and vertical recognition.)*
- [~] Add ABBYY XML and PDF/document ingestion needed for Kraken parity. *(PDF page rasterization + optional coordinate-bearing PDF text as L2 reference with gap-based line segmentation and two-column gutter ordering; ABBYY XML import/export with loss reporting. Remaining: PDF figures/rotation/full reading-order model and ABBYY schema versions.)*
- [~] Extend AI to translation, structured extraction, optional lexical/morphological annotations and bulk workflows with source references. *(Translation, structured-extraction, lexical and morphological task kinds/prompts are implemented as advisory proposals; JSON-object validation applies to structured/lexical/morphological results, and acceptance is explicitly refused so they cannot replace L1/L2 text. Advisory results can be saved as project annotations (never accepted as L2 text); dedicated result dashboards and richer bulk workflows remain.)*
- [~] Reconcile every reference capability row against acceptance evidence before claiming full parity. *(2026-11-02: [parity matrix](docs/release/parity.md) refreshed — TEI/PDF/ABBYY/collaboration rows corrected, new session row added, limits restated. Acceptance thresholds remain unfrozen, so this is an evidence reconciliation, not a parity claim.)*
- [~] Consider searchable PDF, distributed execution, automatic fragment joining and advanced imaging as separately estimated extensions. *(Bounded searchable-PDF export now draws the capture with invisible L1 line text at source rectangles and reports unplaced/L2/annotation loss; distributed execution, automatic fragment joining and advanced imaging remain separate.)*

### Release checklist — applies before every usable release

- [~] Package CLI, server, workers, Angular assets and required model artifacts for the supported target matrix; verify operation without Kraken or Python. *(osx-arm64 pilot package, exact tar/manifest, native binaries, packaged CLI/API/worker, Angular assets, and disposable install/update/rollback verified. Other targets untested; model weights are intentionally not bundled.)*
- [~] Complete throughput/resource profiling, backup/restore, schema migrations, install/update/rollback checks and dependency inventory. *(backup/restore rehearsal PASS; schema v1–v9 migration tests and an old-binary migration/rollback rehearsal PASS; dependency inventory includes PDFium; throughput: single-page startup/import/layout/export/backup profile recorded, sustained collection load remains; installers/updaters and cross-platform rollback remain.)*

## 8. Migration and rollout

- [~] Import documents through public formats into a new project, keeping original files and reporting unsupported metadata. Preserve scholarly layers from TEI/EpiDoc imports; existing OCR exports may lack them and must not be presented as complete witness records. *(PAGE/ALTO/hOCR/ABBYY/TEI/EpiDoc imports now retain bounded original markup attachments and report unsupported elements; scholarly TEI layers are mapped in the layered profile, and `migrate import` creates a new project from a tree with an imported/skipped/failed ledger (M01 smoke: 120/120 PAGE records imported, zero unsupported notes). Reference rehearsal imported 8 of 22 fixtures and reconciled every ledger row and attachment hash. Bounded local-root capture relocation is byte-verified, with a real three-page P46 backup/restore/rebind/export rehearsal. Remaining: compare accepted records, collection cutover and broader external-path/deployment cases. [Rehearsal](docs/evaluation/reference-migration-rehearsal-2026-11-04.md).)*
- [ ] Run both products independently on an authorized sample; compare text, geometry, reading order, throughput and correction effort.
- [ ] Let users review discrepancies and choose models/configuration before a collection cutover.


- [ ] Keep exports and project backups sufficient to roll back a migration. Project JSON, attachments, and exact image recovery through re-established paths were rehearsed. Explicit byte-verified local-root rebinding is implemented and rehearsed; A generated separate-store collection rollback passed; shared-store selective recovery, actual cutover and remote/cross-platform portability remain open. The generated relative-path proof verifies the explicit working-directory requirement, and a downstream rebind check recovers the exact image. The original raw apply comparison remains failed because native serialization materialized omitted defaults. [Capture rollback runbook](docs/evaluation/migration-capture-portability-2026-11-04.md).

## 10. Sources and planning review

### Licensing and contribution policy — 2026-10-19

- [~] Configure required maintainer review, trusted status checks, DCO validation and protected release/default branches on the hosting service. *(git remote `origin` is configured and `main` is pushed; the November5 read-only audit confirms main is unprotected, rulesets are empty and registered Actions workflows number0; required enforcement is not configured. [Audit](docs/evaluation/governance-host-audit-2026-11-05.md). The [owner runbook](docs/governance/github-enforcement.md) records required checks, reviewer and DCO decisions, and negative verification cases)*

### Execution readiness

- [ ] Execution readiness: select real collections and hardware, secure usable image/label pairs and reviewers, prove the C# pipeline, and freeze measured acceptance thresholds.

## 12. Kraken test parity — 2026-10-21

Full 305-test inventory and status: [docs/quality/kraken-test-parity.md](docs/quality/kraken-test-parity.md). Scenarios are reimplemented in C#/xUnit; Python/Torch/Kraken internals are explicitly marked non-applicable rather than claimed.

- [~] Maintain the 305-test parity matrix and map each test to a Leviathan test or capability item.
- [~] Use the [305-test inventory](docs/quality/kraken-test-parity.md) to trace each remaining portable scenario to the relevant capability and regression evidence.
- [~] Reading order: region containment, over/under and touching lines, LTR/RTL horizontal order, real reversed rows and partial-order topological sort (`test_readingorder.py`, 15 scenarios). *(portable helper + 9 xUnit scenarios; opt-in two-column projection split now orders left-then-right on a clear gutter with synthetic tests — [evidence](docs/evaluation/layout-columns.md). Learned/hierarchical column segmentation and merged/shallow/curved cases remain.)*
- [~] Geometry: baseline ↔ bbox conversion, boundary fallback, text-direction/topline placement, degenerate boxes and input immutability (`test_container.py`, 16 scenarios). *(helper + 5 xUnit scenarios; bounded hOCR export now supplies boundary-first baseline fallback, while broader adapters/UI conversion remains.)*
- [~] Segmentation metrics: empty truth/prediction semantics, extra-prediction precision penalty, tolerance monotonicity and aggregate (`test_segmentation_metrics.py`, 5 scenarios). *(DetectionMetrics helper + 3 xUnit scenarios; offline PAGE comparison now exposes either metric with frame validation and exact input hashes. Track-level metric adoption and manual-layout acceptance remain.)*
- [~] ABBYY XML serializer/deserializer with a bounded profile and loss reporting (`test_serialization.py`). *(Bounded FineReader 10 export/import through CLI/API/bundle. A local test-only output XSD now validates generated empty and populated exports; vendor schema validation and richer metadata remain.)*
- [~] Label codec strictness: encode/decode, unknown labels, strict vs non-strict behavior and add-simple (`test_codec.py`, 11 scenarios). *(general LabelCodec + 7 xUnit scenarios; model integration remains optional; generic scalar/mapping/merge invariants are verified independently.)*
- [~] Model loading: missing/invalid packages, version compatibility, task filters and safe weight round trips (`test_loaders.py`/`test_models.py`, 21 scenarios). *(task/package-format fields, task-filtered `LoadAll`, malformed/missing-package rejection, size bounds, read-only package catalog + 8 xUnit scenarios; legacy/format migration and multi-model containers remain.)*
- [~] Training recovery: checkpoint-on-failure, resume and interruption behavior (`test_train_utils.py`/`test_ketos_training.py`, 5 scenarios). *(separate reloadable `.failure` checkpoint on exception/cancellation, original error preserved, resume already covered + 2 xUnit scenarios; segmentation/reading-order training smokes remain.)*
- [~] Dataset/baseline operations: filters, merges, input transform validation and baseline set behavior (`test_dataset.py`/`test_merging.py`, 17 scenarios). *(ordered class map, target rasterization, channel-major line input transform, PAGE/image baseline dataset loader with explicit missing-image/geometry issues + 11 xUnit scenarios; generic codec merging now has separate invariant and independent-review evidence; no checkpoint/trainer integration is claimed.)*
- [~] Imaging behavior: binarization/BW handling, page segmentation and dewarp failures (`test_binarization.py`/`test_pageseg.py`/`test_lineest.py`, 8 scenarios). *(Otsu/BW utility + 3 xUnit scenarios; bi-level page-segmentation contract + 3 tests; bounded line dewarper (grayscale/BW, color rejection, drift reduction) + 5 tests. Full center-normalizer parity remains.)*
- [~] Remote model registry/catalog behavior (`test_repo.py`, 3 scenarios). *(strict JSON parser, bounded HTTP fetch, checksum-required download, safe archive extraction, explicit host allow-list/trust gate, CLI and admin API/UI catalog + pull with 13 xUnit scenarios.)*

## Overnight change review — 2026-11-05

The corrections and regression evidence are archived in [completed.md](completed.md).
[Review record](docs/handoffs/overnight-review-2026-11-05.md).

## Midday follow-up gates — 2026-11-05

- [~] **AUTH-UI-01 (cache + workspace):** cache/selection/export fencing and preserved mounted workspace ownership are implemented. Fresh identity+selected-project confirmation, exact namespace/account continuity, synchronous quarantine, scoped dispatch/cache continuations, read-only role hints and owned crop Blob URLs pass the current680-test frontend suite and production build. Actual API-hosted two-account proof passes14 checks, including name reuse, retained L1/undo/raw geometry/order and a late committed-save acknowledgement; its earlier request-storm product failure is reproduced and fixed. [Component/browser evidence](docs/evaluation/workspace-components-boundary-2026-11-06.md), [independent review](docs/evaluation/workspace-independent-review-2026-11-06.md), [module contract](docs/evaluation/workspace-access-recovery-modules-2026-11-06.md). A reviewed linear ancestry traversal now preserves full recovery semantics and lowers generated512-record load medians by39.61%/42.89% in the two storage orders; integrated686tests/build pass. [Scoped optimization](docs/evaluation/draft-lineage-linear-adoption-2026-11-07.md). Keep this task open for explicit legacy/branch recovery resolution, journal compaction/capacity and broader responsiveness qualification, authoritative unknown-mutation receipt resolution, durable new-line creation, split/merge, line/region-order and line-geometry recovery across reload (implemented narrowly with a bounded read-only visible-evidence download; full-store export/compaction, delete and unknown-result durability remain), and broader shared-deployment coverage. Namespace/account IDs are not ownership when missing or changed; local/bootstrap recovery never invents a persisted owner. No offline cached reply reauthorizes a workspace.

- [~] **SEC-01 (owner + engineering):** remove the remaining Imaging ImageSharp3.1.11 dependency only after the [existing V17/A21 migration branch](docs/evaluation/permissive-imaging-fork-adoption-review-2026-11-06.md) passes its exact-binary/source, whole-path pixel/archive/resource, workspace/OJPEG, maintenance/license and RID gates. AI already uses Skia. The [two-hour continuation](docs/handoffs/imaging-qualification-continuation-2026-11-06.md) supplies independent source oracles and standalone ownership/format/resource controls; it does not supersede that branch or add newly approved exceptions. Its small standalone candidates are unadopted: compatibility differences and a failed allocation/latency/RSS screen remain. Reuse the new fixtures in the existing workflow; do not restart a competing adapter. The isolated A22 workspace experiment preserves223 prior exact outcomes; its original public campaign remains failed, while a separately registered6-child/36-route extension and independent source-pixel checks pass. A172-entry source/notice archive now preserves additional JCraft/Lapo headers; root independently verifies all bytes. Neither approves production valid-input refusals, source-fork maintenance or legal/security/RID gates. Separately isolated fork6 fresh-zero DEFLATE reuse preserves223frozen outcomes:176exactloadedfork6/47NotLoaded, root688hash/223receiptpair/178archiveentryrecheck. The original fork6 high-bit dictionary result remains failed. A separate isolated fork7 passes the scoped correction and source/notice closure; whole-path fork7 qualification remains open. [Fork7 result](docs/evaluation/tiff-fork7-dictionary-actual-independent-2026-11-10.md). Registered3-arm resource comparison now retains12actualvisits/72measuredcalls after exclusive quiet/headroom admission; independent review verifies all pins/raw metrics/closure. Large-input fork6 sampledRSS is1.01367×A16, and originalA21latencyfailure remainsfailed. [Actual diagnostic](docs/evaluation/tiff-fork6-matched-resource-actual-2026-11-10.md). [Qualification](docs/evaluation/tiff-fork6-fresh-workspace-functional-2026-11-07.md). Production dependencies remain unchanged; the earlier six-advisory record is retained and the authorized official NuGet refresh confirms six ImageSharp 3.1.11 advisories ([audit](docs/evaluation/dependency-audit-2026-11-10.md)). The pixel-only fallback load now requests skipped metadata, with byte-identical public-route pixel/checksum evidence on generated ICC/EXIF/XMP TIFF and existing fallback formats; unused frontend query-credential URL helpers were removed. These are bounded mitigations, not advisory closure. No vendor enforcement bypass.

- [~] **PERF-01 (engineering; qualified adoption):** production now delays idle polls and Pending retries, dispatching immediately after terminal work. Reject the unsafe null-only candidate: it exhausted retries before a delayed package became available. The revised12-visit primary ABBA study preserves exact outputs/confidences/state, and fresh engineering-v4 passes1938 cases with18 intentional skips. The fixed2.75-second recovery observation gate remains failed; both revised variants preserve retry cadence and succeed after drain. Fairness/starvation, automatic heartbeat and native-memory/all-platform claims remain open. [Independent follow-up](docs/evaluation/worker-retry-safe-followup-registration-2026-11-05.md). [Investigation](docs/evaluation/worker-idle-backoff-investigation-2026-11-05.md), [parallel validation brief](docs/tasks/worker-idle-backoff-validation-2026-11-05.md), [concrete source-only campaign proposal](docs/tasks/worker-idle-backoff-registration-proposal-2026-11-05.md). Ordinary entry-point automatic renewal remains disabled; the opt-in engine and independent automatic-renewal proof are tracked under WORKER-HEARTBEAT-01. An explicit manual heartbeat test alone does not establish automatic behavior.
- [~] **PERF-02 (engineering):** profile native-AI append-only history growth against a fixed-size-project control, separating managed live/committed heap, allocation/GC, native/process RSS and latency. The successful1,000-cycle functional run sampled479/708MiB peaks; it proves no memory correction or acceptance. The frozen index passes96 semantic cases but the registered24-visit comparison stopped after five complete visits: index-F1000 reached1041.28MiB after25 warmup requests and was stopped by its1GiB watchdog. Native state remained exact and cleanup passed; the index is NOT adopted. A separate unchanged-pair100-request GC diagnostic then completed B100/I100/I45-cap/B100. A fixed16-request collection diagnostic shows substantial collectible accumulated allocation but does not prove root absence, explain RSS or repair either failure. Product GC settings and index remain unchanged. A separately registered boundedUTF8hash helper now passes2044+nullsemantic cases and all5allocation/latencymicrobenchmark gates; F1000per-digest allocation1187.188→208B. SharedCore integration preserves exactAI/restorechecksums and error/admissionorder, passes185focusedcases plus full2418/18NotExecuted/0fail/0warningengineeringgate. [Scoped result](docs/evaluation/perf02-bounded-utf8-digest-results-2026-11-07.md), [integration review](docs/evaluation/perf02-bounded-utf8-digest-independent-integration-review-2026-11-07.md). This is no whole-request RSS/GC or priorindexfailure repair. [Incomplete campaign](docs/evaluation/native-ai-ledger-index-2026-11-06.md). Preserve source/receipts and registered workload identity; do not delete history to improve results.


- [~] **JOB-01 (engineering):** define and verify bounded real-job replay/stream retention and slow-client queues, including explicit old-cursor resynchronization and SQLite snapshot authority. MID-36 removes unused proposal payload retention only; The starting bus retained real job streams/logs without eviction; the bounded replacement is implemented and under independent resource/integration review (70 backend and12 client controls currently pass). Managed retention plateaus are demonstrated, but final publication remains slower in the generated microbenchmark; the durable-write ABBA comparison and central engineering-v4 gate now pass exact state parity. Actual browser/API proof passes16 required assertions plus a fixed300-event slow-consumer case, including process restart and credential revocation. Publish cost remains slower in isolated microbenchmarks and durable timing is nonuniform; no universal throughput acceptance. Preserve FIFO/reentrant delivery, authorization, terminal events and observable replay-gap semantics before changing that contract. [Frozen implementation contract](docs/tasks/bounded-job-events-2026-11-05.md), [current evidence and limits](docs/evaluation/bounded-job-events-2026-11-05.md).

- [ ] **UI-02 (imaging/API + independent evaluation; SEC-01):** extend bounded capture previews to TIFF and other local formats only after codec/resource/frame compatibility evidence; preserve explicit refusals until then. No unsafe full-frame fallback.

- [ ] **AUTH-RECOVERY-02 (backend receipt owner + independent UI evaluator):** provide authoritative resolution for unknown save/annotation/proposal/geometry outcomes before permitting replay; cancellation/status-zero/5xx do not prove rollback. Freeze an idempotent operation identity, exact owner/project/payload binding and committed-result receipt policy before changing endpoints. Preserve actual loaded ancestor text/revision and all submitted metadata. Add commit-then-lost-response, precommit refusal, stale-owner receipt, body-mismatch, concurrent cancellation and recovery tests. Separately design explicit legacy/branch adjudication and safe journal compaction/export; never delete the only verified copy or choose an arbitrary branch. Tracked unknown L1/AI/geometry/order writes remain blocked. General manual annotation/L2 actions still require uncertain-outcome locking and explicit partial-commit handling; do not claim comprehensive coverage or infer rollback from an error. [Preservation contract](docs/tasks/workspace-principal-draft-boundary-2026-11-06.md). [Proposed two-instance receipt contract](docs/tasks/authoritative-mutation-receipts-2026-11-06.md) specifies atomic schema/owner/payload binding and keeps legacy unknown outcomes blocked. IsolatedStage1 now passes56C#/27TS controls and independent review, with exact owner/payload fingerprints, atomic revision+receipt publication and positive lookup. Preserve the demonstrated unmarked-rollback failure (two historical acknowledgements/different revisions); continuity is modeled, not detected. Stage 2 fences primary-only rollback when a separate ledger survives; restoring both stores remains unsafe. Production schema/API/client integration, a deployed restore policy and physical retention remain open. [Stage1 review](docs/evaluation/authoritative-mutation-receipts-stage1-independent-review-2026-11-07.md).
- [~] **AUTH-RECOVERY-03 (manual-operation owner + independent evaluator):** manual annotation/retraction/L2/metadata/review writes now share synchronous admission with L1 and proposal publication. Exact original-scope workflow evidence, per-leg attempts/acknowledgements and known partial IDs are retained; eligible owner-scoped L1 recovery stores ancillary workflow evidence and blocks on reload without replay. Different/unknown L2 history is refused; safe shortcuts use exact observed-parent or atomic expected-empty preconditions. Old orientation ACKs preserve newer raw fields. Verified in the [review](docs/evaluation/manual-editor-review-2026-11-06.md), current680 frontend tests and integrated2288 C# gate. Keep open for authoritative receipt/adjudication, explicit recovery UI, anchored L2 reconciliation/range mapping, durable pending proposal evidence and unsubmitted-form/navigation recovery. Failed journal persistence and ownerless sessions remain explicitly mounted-only; this is not an L2 draft/receipt or an atomic expansion transaction. [Operation matrix and remaining gates](docs/tasks/manual-annotation-uncertain-outcomes-2026-11-06.md).
- [~] **WORKER-HEARTBEAT-01 (engine + independent evaluator; PERF-01):** opt-in engine integrated with existing captured ClaimId, one-CAS durable peer, observed faults and joined renewal shutdown. Original automatic-expiry/stale-manual-nonce defects reproduced;16 lifetime,17 durable SQLite,6 invalid-option and1 handler-fault controls pass. Actual independent host/observer proof preserves byte-identical final output: original8/12 observations expired, candidate12/12 fresh. Engineering-v8 passes2165 with18 intentional skips and zero build warnings/errors. [CLI opt-in is now implemented and verified](docs/evaluation/worker-lease-renewal-cli-2026-11-06.md): `--lease-renewal` plus optional 1–29999ms interval, default10s against the existing30slease; invalid options refuse before store/model access. Default renewal remains disabled. Fresh2-visit actualCLI study at default10sinterval crosses30sexpiry during45sOS-backed blocked imports;12independentcheckpoints preserveclaim/exclude liveexpiredreclaim, bothSIGTERMdrains/finalSQLite/ownedcleanupverify. [Independent actual review](docs/evaluation/worker-cli-expiry-independent-actual-v2-review-2026-11-07.md). Earliercollectorv1remainsnegative due receiptfieldcasing; separatev2reproduces/fixes it and haspositiveclosure. Representative overhead/ML-native wait, mixed-version rollout and supported-platform qualification remain open. [Independent proof](docs/evaluation/worker-heartbeat-independent-2026-11-06.md), [parallel contract](docs/tasks/worker-heartbeat-parallel-contract-2026-11-06.md). No schema migration or automatic reclaim of a live expired publisher.

- [~] **AUTH-JOURNAL-01 (optimization + independent evaluator):** the isolated linear-ancestry candidate preserves all5,780 graph observations;11 permanent controls pass against unchanged main. All8 matched real-storage visits complete328 exact attempts (256 successful saves/72 explicit journal-full refusals). Save gates and64-scalar load pass, but512-scalar load42.1→38.1ms (9.50%) misses the preregistered10% improvement gate. **Do not adopt, round, relax the gate or rerun this candidate.** Main store remains unchanged; responsiveness, actual-editor coverage, larger cohorts, compaction and safe capacity remain open. Transport/cap failures and verified diagnostic-profile cleanup are retained. [Matched results](docs/evaluation/workspace-lineage-matched-resource-2026-11-06.md), [initial baseline](docs/evaluation/workspace-journal-responsiveness-baseline-2026-11-06.md).

- [~] **DERIV-02 (native ownership + independent evaluator):** six named destination-initialization paths plus nested fitted scaling now dispose before failed handoff; bounded implementation is archived as DERIV-02a. Independent matched old-control-flow extraction shows30 modeled cleanup failures/8 controls versus repaired38 pass; permanent39 tests and29 byte-identical public pixel/metadata/coordinate controls pass. Keep qualification open for FullDecode/fallbackResize metadata-only handoffs, allocation failures before wrappers return, native faults/GC attribution, resource behavior and supported platforms. No untouched-public native/OOM failure or permanent-leak claim. [Independent proof](docs/evaluation/exceptional-bitmap-ownership-independent-2026-11-06.md), [handoff](docs/evaluation/exceptional-bitmap-engine-handoff-2026-11-06.md).


## Native integrity qualification


- [~] **NATIVE-VERIFY-03 (persistence + independent evaluator):** bounded required-null/reference-kind and four required-enum restore repairs are completed as NATIVE-VERIFY-03a/03b/03c in completed.md. [Required values](docs/evaluation/native-backup-required-values-2026-11-06.md) and [undefined enum composites](docs/evaluation/native-backup-required-enums-2026-11-06.md) now refuse before forced restore can replace healthy DB/cache bytes; global forensic parsing and historical/known-composite behavior remain. Latest integrated audited C# gate2401passes/18actualNotExecuted, zero warnings/errors. Complete64hex attachment SHA256/content mismatch admission now also has10actual before-fix destructive cases,26new/73focusedpasses and independent review; unknownlegacychecksum encodings remain unattested. NATIVE-VERIFY-03d now refuses geometry-history line/region targets uniquely owned by another surface before forced restore, while preserving deleted, unresolved, ambiguous and local-precedence history;4actual Infrastructure admissions and2actual destructive CLI overwrites were reproduced before the guard, and20new controls pass after it. NATIVE-VERIFY-03e–j now refuse uniquely foreign review-line targets, missing estimated counts on Lost/Estimated annotations, nonempty local abbreviation expansions linked to non-L2 revisions or text differing from the exact linked scalar slice, null AlternativeReading payloads, and negative/groupless correction-sequence indices; the gaps reproduced4Infrastructure+4CLI,1Infrastructure+1CLI,2Infrastructure+2CLI,3Infrastructure+3CLI,1Infrastructure+1CLI, and2Infrastructure+2CLI destructive admissions respectively, while102focused Infrastructure and90focused CLI compatibility controls pass after repair. NATIVE-VERIFY-03k now refuses Correct review decisions with a null or omitted corrected-revision token before forced restore, without resolving or tightening present targets;2Infrastructure admissions and2actual destructive CLI overwrites were reproduced before the guard, and8focused Infrastructure+7focused CLI controls pass after repair. NATIVE-VERIFY-03l now refuses undefined ConfidenceScale values in revision-level and per-grapheme confidence before forced restore, while preserving None, singular scales and defined composites;2Infrastructure admissions and2actual destructive CLI overwrites were reproduced before the guard, and14focused Infrastructure+6focused CLI controls pass afterward. NATIVE-VERIFY-03m now refuses undefined present NativeRegion.LayoutSource values before forced restore, while preserving null/omitted, singular and defined-composite provenance;2Infrastructure admissions and2actual current/v7 destructive CLI overwrites were reproduced before the guard, and12focused Infrastructure+9focused CLI controls pass afterward. NATIVE-VERIFY-03n now refuses negative present NativeCapture.WidthPx/HeightPx values before forced restore, while preserving null/omitted, zero, positive, one-sided, mismatched and int.MaxValue dimensions;4Infrastructure admissions and6actual current/v7 destructive CLI overwrites were reproduced before the guard, and18focused Infrastructure+16focused CLI controls pass afterward. NATIVE-VERIFY-03o now refuses negative present NativeRegion.ReadingOrderIndex values before forced restore, while preserving null/omitted, zero, positive sparse, tied/gapped and int.MaxValue indices;2Infrastructure admissions and4actual current/v7 destructive CLI overwrites were reproduced before the guard, and14focused Infrastructure+12focused CLI controls pass afterward. [Continuation evidence](docs/evaluation/local-engineering-continuation-2026-11-24.md). Keep open for separately specified graph links/ancestry/ranges, broader geometry and attachment integrity, additional required fields and broader genuine historical-schema cases. Never normalize, deduplicate or repair source bytes during verification; preserve exact source/destination/manifest bytes and the earlier failure receipts.

## November6 resource mining and Source Library OCR-Eval

- [ ] **DATA-TQ-02 (owner + resource auditor):** obtain publisher clarification of TranscriboQuest2025 GPL/CC BY annotation grants; preserve Cologne's three CC BY image grants and separate Sorbonne/Berlin restrictions. The [direct Uppsala source check](docs/data/uppsala-gr5-source-verification-2026-11-06.md) reverified the PDM-marked images and corrects the earlier folio mapping to f.149r/149v/150r (dataset zero-based indices304/305/306 → canvas305/306/307). Downloaded pixels differ; no source/geometry substitution or label acceptance. keep BnF/Vatican permissions unresolved. No outward messages are authorized by this checklist.
- [ ] **DATA-TQ-03 (Greek reviewer + corpus owner; DATA-TQ-02):** adjudicate source proxy conventions,187 Cyrillic omegas,63 empty lines across both releases, the8px empty-line overrun, physical-object overlap (including P02TM61140 and P03TM5836) and crop/transcription correspondence. Publish a reviewed eligible subset before any training or confirmation split; originals remain unchanged.
- [ ] **DATA-MIN-02 (recognition owner + evaluator):** assess a separately scoped external comparator or faithful graph conversion for the two height120 Core ML/Kraken minuscule networks; preserve205/121 codec IDs, CC BY-SA attribution and exact preprocessing. The [codec coverage audit](docs/data/greek-resource-codec-coverage-2026-11-06.md) finds substantial uppercase/proxy OOVs; resolve the profile explicitly. Require licensed, witness-disjoint reviewed lines before accuracy claims; no direct current C# loading or inference is established.

Source mining and the owner-selected Greek benchmark are closed in [the final reproduction report](docs/evaluation/source-library-reproduction-2026-11-06.md):39/39 completed,30/39 reference-aligned, manuscript0/6, cleanup independently verified; no training/model promotion. Completed work is archived below in completed.md.

- [ ] **VLM-SL-03 (future expanded scope, evaluator):** recover the eight remaining non-Greek references only through permitted ordinary access and exact target hashes (six Chinese access challenges, one Armenian punctuation discrepancy, one Hebrew rights gap) before claiming full44-page historical scoring. Current Greek reproduction is complete. Do not bypass challenges, invent repairs or redistribute private passages; do not reopen the withdrawn93 non-Greek live slots without a new execution scope.
- [ ] **VLM-SL-04 (evaluator + Greek reviewer; VLM-04/06):** follow the concrete VLM-MSS-01–06 tasks below. The Source Library run remains external print/memorization-method evidence; preserve the original reviewed-corpus, strict mark/case and matched-R0 gates before workflow/model adoption. No training authorization is implied.

## Manuscript VLM diagnosis and next LM Studio run — November 6

[Investigation and predeclared next-run proposal](docs/evaluation/source-library-manuscript-investigation-2026-11-06.md), [text audit](docs/evaluation/source-library-manuscript-text-audit-2026-11-06.md), [image/runtime audit](docs/evaluation/source-library-manuscript-image-audit-2026-11-06.md). The measured failure is large word substitution: reference-word guard errors73.17%/75.90%, versus35%. Actual vision rasters are about4.1MP from48–50MP originals. Resolution/framing and handwriting capability are hypotheses to isolate, not a proven single root cause. No new inference or training was performed in this investigation.

Completed VLM-MSS-01–03 are archived in [completed.md](completed.md). The [executed screen](docs/evaluation/source-library-framing-results-2026-11-06.md) finished 12/12 normal requests and verified cleanup; both manuscript gates and all four blank-output gates failed. Crop windowed-error gains were 9.50/5.82 points, with word guards 65.85%/77.71%. Both print controls passed. No conditional replication or training ran; Debug unchanged. The prior offline investigation statement above describes that earlier phase.

- [ ] **VLM-MSS-05 (A model owner + B evaluator; separately registered after framing diagnosis):** optionally compare lmstudio-community/Qwen3-VL-32B-Instruct-GGUF Q4_K_M with its matching F16projector on the same frozen frames/controls. Pin exact revision/files/hashes/license and actual idle-host load estimate; preserve memory margin and one loaded model. Override catalogue sampling presets to match the registered experiment. Acceptance requires manuscript/print/blank/visual-grounding evidence, not fluent reconstruction. No acquisition/load was performed today; no claim32Bwill fix Greek handwriting or fit the host automatically.
- [ ] **VLM-MSS-06 (B corpus/evaluator + Greek reviewer; VLM-MSS-01/03, VLM-04/06/07):** independently qualify any overlapping line-band targets/overlap ownership before grading or assembling outputs; never deduplicate repeated Greek words using the reference. Create separate reviewer-approved diplomatic evaluation targets for case, diacritics, sigma/allographs, abbreviations, uncertainty, omissions and insertions; retain the published literary references unchanged. Require fresh rights-cleared Koine/Classical witnesses/materials and matched R0 before acceptance. These already-inspected two pages are development data from one witness, not independent confirmation or training permission.

The [MSS-07 prompt-contract screen](docs/evaluation/source-library-prompt-control-2026-11-06.md) is archived: candidate4/4 exact-empty blanks and8/8 normalized natural regression gates pass, with24/24 normal outputs/image traces. Only2/8 natural output pairs are byte-identical; both manuscripts remain unaligned. Retain strict Greek mark/case, damaged/faint/sparse natural controls and fresh-witness requirements under VLM-04/06/07 and MSS-06. The budget trace keeps the original prompt to isolate its own factor.


## Next work after the November 7 stop

*(All checklist items in this section are completed and archived in [completed.md](completed.md).)*


The scheduled development window ended at **2026-11-07 05:00 CST / 11:00 UTC**. The browser tool returned around 11:30 UTC after an unexpectedly long download wait; subsequent work was limited to closing the owned tab, checking cleanup and writing this handoff. The disposable API had already exited cleanly at 03:17 UTC. No training, Greek-specialist decisions, commits or pushes occurred. LM Studio remains Debug; owned trace models were unloaded. All three parallel agents have finished.


## Human testing and specialist handoff

- [ ] Use the [user/tester manual](docs/handbook/user-tester-manual.md) on a named disposable build; return PASS/FAIL/BLOCKED results for image alignment, polytonic input, revisions, annotations, exports and account boundaries. Manual publication does not establish execution of these human checks.
- [ ] Return P46 specialist worksheets and independent review as described in manual section 11; keep custom packet decisions separate from the generic application review importer. All 81 decisions remain pending until actually returned and validated.

- [~] Complete the [tester-preparation checklist](docs/handbook/tester-preparation-checklist.md): freeze a build, isolate the store/captures, prepare least-privilege accounts and permitted fixtures, verify backup/reset and run preflight before inviting an ordinary tester. This document is a preparation plan, not an executed readiness sign-off.


## Tester environment execution — November 9


- [ ] Owner/tester completes the [remaining readiness actions](docs/handoffs/tester-environment-2026-11-09.md#what-still-needs-john--the-tester): tester identity/machine, session contact and private credential delivery; actual tester input/fonts/download destination and browser review controls. Remote access remains unqualified; local loopback session is prepared.

## GA 1219 sloped-line recovery — 2026-12-08

- [x] Reproduce truncated sloped-body recovery on folio 209r and fix image-supported extent without a hardcoded line count.
- [x] Verify 22 body rows and same-model OCR against frozen Kraken.
- [x] Compare other original pages and run focused layout/CLI tests; document default versus opt-in scope.

Initial measurement (superseded implementation): 22 recovered body rows, 47/938 strict edits; all 15 original control-page geometries and actual OCR outputs unchanged. The broader audit and anchored replacement are recorded below. Layout 130 passed/14 skipped; CLI slope 11 passed. Opt-in scope and exact before/after evidence: [report](docs/evaluation/ga1219-sloped-tail-recovery-2026-12-08.md).

## Kraken handwriting transfer — 2026-12-08

- [x] Compare frozen Kraken geometry with our recognizer; evaluate optional prewarp polygon masking inspired by pinned Apache-2.0 Kraken.
- [x] Preserve GA1219 fixed result, measure all16 pages, verify crop invariants and provenance, document limitations.

Outcome: explicit machine-generated PAGE baseline import is available; all 16 actual builder/OCR reruns match the measured 3,649/16,474 edits. Mixed page gains prevent a default switch; native 209r remains 22 rows/47 edits. Rejected masking removed after 15 regressions. Full CLI 799 passed/5 skipped. [Report](docs/evaluation/kraken-handwriting-transfer-2026-12-08.md).

## Complete CSNTM benchmark rerun — 2026-12-08

- [x] Inventory and freeze complete eligible unique-image full-page cohort, including missing assets and historical-only exclusions.
- [x] Fresh current native/local and separate imported-geometry runs; pinned Kraken outputs combine fresh inference and verified historical cache reuse, all rescored. Cache audit found 161 eligible historical images; four remaining duplicate passes were avoided after the user corrected the rerun policy. User omitted new Neon on December 8 and retained the $5 cap; actual new provider spend is $0.
- [x] Independently verify scores/provenance and deliver visually inspected concise CSNTM report (target four pages; maximum ten).
- [x] Bind eight historical Neon images and references to the current inventory and independently rescore all 16 raw/edition outputs; keep historical inference explicitly separate.

## Sloped-tail regression repair and v2 verification — 2026-12-08

The complete frozen audit found material regressions beyond the original 15-page control. Current-detector inputs: 787 unchanged, one improvement and one regression (+25 edits pooled). Earlier-detector inputs: 774 unchanged, 13 improvements and two regressions (-1,368 edits pooled); GA1219 199v falls back from an accepted 18-row recovery to 12 original rows. Preserve all v1 evidence.

- [x] Retain an accepted bounded body when extended search fails; append only source-supported tail rows under fixed body bounds/slope/pitch without changing accepted prefix crops.
- [x] Test failed-extension retention and prefix pixel preservation; verify 22 body lines and no OCR regression on GA1219 209r.
- [x] Freeze the source-only v2 recipe and rerun both 789-image local policies into separate directories; all scores independently verified. Against the old bounded algorithm: earlier policy 14 wins/775 ties/0 losses; current policy 2 wins/787 ties/0 losses. Preserve 3,715 accepted prefix crop pixels and OCR lines. Stock inference remains unchanged.
- [x] Finish stock and imported-geometry inference, package complete verification, and qualify the CSNTM report with development exposure.

Final complete result: 789 images / 906,951 reference scalars. Current local policy 242,870 edits (26.78% CER); earlier local policy 303,220 (33.43%); fixed Kraken 461,254 (50.86%). Current wins 729, ties 1 and loses 59 against Kraken. Kraken provenance is 785 fresh outputs plus four verified historical results, all rescored. Hybrid import succeeds on 776 images (30.20% versus native 26.26% on the same images); 13 vertical/collapsed-baseline page failures remain explicit. All 3,143 successful run scores passed independent full-DP verification; all 776 imported geometries and scores also passed separate ordered-geometry/.NET checks. Historical Neon only, $0 new spend. Worst overall fixed-policy gap: Vienna Phil. gr. 130, 94v (97.92% versus 48.40%; native emits six crops for 59 reference lines); the separate Vienna-specific profile was not used. Delivered and visually inspected all four report pages, editable Word copy and 31-member hash-verified numeric evidence bundle. Development/training exposure and fixed-policy scope are explicit. [Four-page CSNTM report](docs/evaluation/csntm-complete-rerun-2026-12-08/CSNTM-benchmark-2026-12-08.pdf).

## Vienna 94v line coverage and report update — 2026-12-08

- [x] Diagnose six-crop failure and repair image-supported body detection to capture all 59 lines without folio-specific counts or reference-driven geometry.
- [x] Verify actual ordered line coverage and same-recognizer OCR against unchanged Kraken; preserve the previous benchmark.
- [x] Check all 789 fixed-policy images for layout/OCR regressions, investigate changes, and independently verify resulting scores.
- [x] Update and visually inspect the four-page CSNTM PDF and editable Word report with exact scope, comparative results and evidence. No new Neon inference.

Verified outcome: the new optional `image recover-dense-body <PAGE> <new-directory> --image <photo>` stage produces 59 ordered curved body crops from source pixels, without folio identifiers, reference text/geometry or a required output count. The same frozen recognizer improves Vienna 94v from 8,192/8,366 edits (97.92%) to 3,212/8,366 (38.39%); unchanged Kraken is 4,049/8,366 (48.40%). Independent post-hoc geometry review confirms 59 distinct ordered rows; mean annotated-baseline inclusion is 94.14%, with remaining glyph-edge clipping disclosed. This is optional recovery, not a global default switch.

The exact stage ran on all 789 images: one adoption/improvement, 788 abstentions with byte-identical geometry/manifests/OCR, zero regressions and zero failures. Independent full-DP scoring verified all 789 updated local scores. The pooled local result is 237,890/906,951 (26.23%), against unchanged Kraken 50.86%; 730 wins, one tie, 58 losses. GA1219 209r stays at 22 rows and 47 edits. Full Layout 140 passed/14 skipped; CLI 802 passed/5 skipped. All 789 Kraken outputs were hash-verified and reused; no Neon calls or spend.

Updated and visually inspected the four-page PDF and editable Word report; the 38-member numeric evidence manifest and portable verifier pass. Prior delivery is preserved in `.artifacts/experiments/vienna-94v-repair-2026-12-08/prior-delivery/`. Final regression/source freeze, independent receipts and coverage review reside in that experiment directory. [Updated CSNTM report](docs/evaluation/csntm-complete-rerun-2026-12-08/CSNTM-benchmark-2026-12-08.pdf).

## GA 036 75v detection, recognition and case-insensitive scoring — 2026-12-08

- [x] Fix source-supported body-line coverage and recognition on GA03675v; preserve Vienna and GA1219 repairs and avoid reference-driven inference.
- [x] Make normal scoring case-insensitive by default with an explicit case-sensitive option; apply the same primary metric across every workflow and preserve raw OCR and strict secondary scores, retaining accents/punctuation/spacing/newline penalties.
- [x] Compare against hash-verified unchanged Kraken, audit all789 images for regressions, and independently verify final primary/secondary scores.
- [x] Update and visually inspect the four-page CSNTM PDF/Word report and evidence with exact normalization, exposure, results and limitations. No new Neon inference.

Verified outcome: optional `image recover-isolated-body` traces 24 body rows on GA 036 75v. On identical rectified crops, the generic recognizer makes 339/659 case-insensitive edits and the existing GA 036 profile makes 180/659 (27.31%), against the previous 451/659 (68.44%) and unchanged Kraken 443/659 (67.22%). The profile excludes leaf 75 and is applied consistently to all 101 GA 036 images; no new training occurred.

The frozen 789-image audit adopts geometry only on 75r/75v: 101 images improve, 688 remain unchanged, zero regressions. Vienna 94v retains 59 rows and GA1219 209r retains 22. Default scoring is NFC / Unicode 15 full default case fold / NFC; explicit `--case-sensitive` is available for line evaluation and VLM scoring. Raw OCR remains unchanged. All 9,474 primary/strict metrics and 5,561 normalization strings pass independent verification. New primary totals: current 212,461/907,154 (23.42%), previous 229,245/907,154 (25.27%), unchanged Kraken 457,350/907,154 (50.42%). Worst remaining gap: GA1219 199v, 76.81% versus 58.36%.

Validation: Layout 145 passed/14 skipped; Evaluation 99 passed; report tests 5 passed; CLI 807 verified (full suite 806 plus added deterministic default/strict integration), 5 existing skips. Four-page PDF and Word report rendered and visually checked; numeric evidence and all ZIP hashes verified. No new Neon calls or spend. Prior delivery preserved in `.artifacts/experiments/ga036-75v-repair-2026-12-08/prior-delivery/`. [Updated CSNTM report](docs/evaluation/csntm-complete-rerun-2026-12-08/CSNTM-benchmark-2026-12-08.pdf).

## GA 036 83v merged-line recovery — 2026-12-08

- [x] Extend the 75v source-only recovery to merged body crops already inside the writing area, preserving well-segmented pages and existing repairs.
- [x] Visually verify target coverage; compare the same fixed GA 036 profile with unchanged Kraken using default case-insensitive scores.
- [x] Apply the frozen rule to all 789 images, verify unchanged caches and independently check scores and regressions.
- [x] Update and visually verify the four-page CSNTM PDF/Word report and numeric evidence. No new Kraken or Neon inference.

Verified outcome: `isolated-strong-ink-body-v2` extends the optional 75v recovery to overlapping tall crops already within the writing area. Source-derived shear aligns regular body rows; a separately supported compact edge fragment adds the short final continuation. GA03683v has 25 physical crops (24 full rows plus continuation), visually verified in order. Unchanged GA036 profile improves from 510/714 (71.43%) to 146/714 (20.45%) case-insensitive CER; unchanged Kraken is 429/714 (60.08%). No reference text or required line count enters detection.

The frozen stage ran on all789 images: two adoptions/improvements (83v and GA1242 146r), 787 exact-cache ties, zero regressions. GA1242 improves750→358 edits with the same generic recognizer and 29 main-body rows, but a short bottom continuation remains uncaptured; glyph-edge clipping and marginal overlap are disclosed. Previous75v geometry is exactly preserved, and Vienna59/GA1219 209r22-row outputs retain byte-identical OCR. Current total211,705/907,154 (23.34%), previous212,461 (23.42%), Kraken457,350 (50.42%). All11,052 primary/strict metrics independently verified; allcachedimage/layout/model/OCR hashes checked. An initial harness manifest-flag error was archived and corrected without changing detection or recognition policy, and both affected cases were successfully rerun.

Validation: Layout148passed/14skipped, CLI807passed/5skipped, zero failures. Four-page PDF/Word report rendered and allpages visually inspected; public numeric ZIP hashes and portable verifier pass. Prior delivery archived under `.artifacts/experiments/ga036-83v-repair-2026-12-08/prior-delivery/`. No new Kraken/Neon inference or paid spend. [Updated CSNTM report](docs/evaluation/csntm-complete-rerun-2026-12-08/CSNTM-benchmark-2026-12-08.pdf).

## GA 1219 199v line detection and recognition — 2026-12-08

- [x] Diagnose current fourteen-crop failure versus earlier successful source-derived geometry; implement a guarded general recovery without reference-driven inference.
- [x] Visually check ordered source coverage and evaluate recognition with fixed models against unchanged Kraken, using default case-insensitive scoring.
- [x] Reject coverage-losing replacements using source-only guards, preserve the initial audit, and verify prior-row coverage on every final adoption.
- [x] Freeze and audit the rule on all 789 images, independently verify scores/caches and investigate regressions.
- [x] Update and visually inspect the four-page CSNTM PDF/Word report and verified numeric evidence. No new Kraken/Neon inference.

Verified outcome: new optional `image recover-paper-body <PAGE> <new-directory> --image <photo>` exports image-supported sloping rows as source polygons with bound baselines. The legacy rectangular cropper rejected the valid199v grid because slope shifts exceeded narrow crop heights; its validation remains unchanged. The new rectifier path captures22 ordered body rows, independently visually checked. Same generic recognizer:712/927 (76.81%)→153/927 (16.50%) case-insensitive CER; unchanged Kraken541/927 (58.36%). Raw updated transcription and actual source overlay are saved in the experiment.

Initial9-adoption candidate improved CER on all9, but old/new coverage review found6 replacements dropping previously covered body/header/footer text. Preserved this rejected audit; added general guards against unsupported internal grid gaps and loss of reliable prior-row coverage. No folio, reference or score inputs enter these guards. Target22 polygons/baselines remain exactly identical. Final frozen uniform789 audit:3 improvements (199v,GA1242131r,GA2766146r),786 exact-cache ties,zero score regressions/zero failures. All3 final source geometries visually checked against prior coverage. Existing75v/83v/Vienna94v/GA1219209r outputs retain byte-identical OCR; no perfect-glyph coverage claim.

Final primary total210,484/907,154 (23.20%), previous211,705 (23.34%), Kraken457,350 (50.42%). Strict secondary215,845/906,951 (23.80%). Independent verification confirms12,630 metrics and5,566 normalization strings, with all frozen image/reference/layout/model/OCR hashes checked. Largest remaining gap is Vatican rhetoric299r:36.62% versus21.72%. Final tests: Layout158passed/14skipped;CLI809passed/5skipped;zero failures. No new training, Kraken inference, Neon calls or paid spend.

Four-page PDF and Word report rendered and allpages visually inspected; portable numeric evidence verifier and ZIP hashes pass. Prior delivery preserved under `.artifacts/experiments/ga1219-199v-repair-2026-12-08/prior-delivery/`; rejected initialcandidate under `candidate-v1-audit/`, final789 outputs under `composite-final/`. [Updated CSNTM report](docs/evaluation/csntm-complete-rerun-2026-12-08/CSNTM-benchmark-2026-12-08.pdf).

## Vatican rhetoric 299r recovery and recognition — 2026-12-08

- [x] Diagnose layout and optical errors on 299r, and verify the repaired line coverage and recognition.
- [x] Compare with frozen Kraken and check all 789 images for score and coverage regressions.
- [x] Update and verify the four-page CSNTM report and companion evidence.

The existing shipped fused, edge, periodic, first-line and body recovery flags separate the merged transition on 299r and recover 33 ordered body rows from 32 crops. The configured Vatican policy adopts geometry only when it adds a supported row and preserves prior coverage. The other three Vatican layouts were retained. The existing Vatican profile was fitted on six other leaves and selected on 13r. Both decisions are documented in the frozen local workflow. No production code or model training changes were required.

On 299r, case-insensitive CER went from 902/2,463 (36.62%) to 858/2,463 (34.84%) with layout alone and 393/2,463 (15.96%) with the adapted profile. Kraken scored 535/2,463 (21.72%). All four Vatican images improved, with 785 byte-identical local outputs. The full benchmark is 208,519/907,154 (22.99%), compared with 23.20% previously and 50.42% for Kraken. No new Kraken or Neon inference was required. Some straight crop boundaries still clip glyphs and include watermark pixels.

The four-page PDF and Word report were rendered and visually checked. The portable numeric evidence verifier passed. Independent scoring checked 14,208 metrics.

## GA 1219 205r recovery and recognition — 2026-12-08

- [x] Diagnose the current crops and repair line detection. Verify source coverage and compare recognition with frozen Kraken.
- [x] Freeze and audit the rule across all 789 images, checking scores and coverage.
- [x] Update and verify the four-page CSNTM report and numeric evidence.

The source-paper recovery no longer treats multiple sub-half-pitch fragments as full rows for eligibility. Prior coverage checks still apply. On 205r, the recovered 22 ordered rows reduce case-insensitive CER from 520/949 (54.79%) to 87/949 (9.17%) with the same recognizer. Kraken scored 387/949 (40.78%). Straight crops still clip some bowed ends and include some marginal material.

The frozen 789-image audit improved six GA 1219 pages and preserved 783 OCR outputs byte for byte. All six layouts were visually checked for whole body-row losses. Total CER fell from 22.99% to 22.72%, compared with 50.42% for Kraken. Independent verification checked 15,786 metrics. Layout tests passed 161 with 14 skipped. CLI tests passed 809 with 5 skipped. The four-page PDF and Word report were rendered and reviewed, and the portable numeric evidence verifier passed.

## Vienna 94r recovery and recognition — 2026-12-08

- [x] Diagnose mixed layout and optical errors, then verify the corrected coverage and recognition on 94r.
- [x] Compare with saved Kraken and audit 789 images for regressions in coverage and scores.
- [x] Update and verify the four-page CSNTM report and numeric evidence.

Applied the existing Vienna detector and recognizer as fixed profiles. On 94r, the geometry matches 52 of 52 ordered rows against 44 for the previous layout. Combined case-insensitive CER is 3,597/7,717 (46.61%), compared with 5,700 (73.86%) before and 4,855 (62.91%) for Kraken. The same-layout recognition control makes 3,948 errors (51.16%). Straight crops may cross glyphs in the mixed-script passage.

The geometry policy adopts 86r and 94r by source coverage. On 86r, the new layout separates three more rows but makes 362 more edits than the Vienna recognizer on prior geometry. It still improves against the previous benchmark. The 59-row 94v layout stays in place. Both 94 sides were excluded from profile fitting and selection. Two 86 sides overlap fitting. The 789-image audit found four improvements, 785 byte-identical outputs and no score regressions. Pooled CER fell from 22.72% to 21.97%. All 17,364 score metrics were independently verified. No fresh Kraken or Neon inference. Four report pages rendered and visually reviewed. The portable numeric evidence verifier passed.

## GA 226 171r recovery and recognition — 2026-12-08

- [x] Diagnose and repair line coverage and recognition on 171r. Compare with frozen Kraken.
- [x] Audit all 789 images for score and coverage regressions.
- [x] Update the four-page CSNTM report and verify the numeric evidence.

The paper-grid recovery can recount overly wide strips when a source-supported grid shows enough slope. Existing gap and prior-coverage checks remain in force. GA 226 171r now yields 26 ordered main-body rows. The same recognizer makes 91/1,068 case-insensitive errors (8.52%), compared with 434/1,068 (40.64%) before and 332/1,068 (31.09%) for Kraken. Some glyph edges still cross straight crop boundaries.

Only 171r changed in the frozen 789-image audit, with 788 byte-identical outputs and zero regressions. Pooled CER improves from 21.97% to 21.93%. Checks rejected three proposals that would lose prior row coverage and one unsupported gap. Layout tests passed 166 with 14 skipped. CLI tests passed 809 with 5 skipped. Independently verified 18,942 metrics. Four report pages rendered and visually checked. The portable numeric evidence verifier passed.

## Remaining Kraken wins, grouped audit — 2026-12-08

- [x] Freeze all seven positive case-insensitive Kraken gaps from the 789-image baseline.
- [x] Examine every page and repair layout or recognition where source evidence supports adoption.
- [x] Run the combined regression audit and record outcomes. Keep the CSNTM report untouched for this pass.

All seven original disadvantages were examined and repaired with source-reviewed layouts. GA 02 uses one existing recognition profile across all 12 benchmark images. Its fitting and selection used earlier physical leaves; the three target pages are outside those leaves. The accepted PAGE inputs and explicit rectification modes are pinned in the local batch handoff. The reviewed layouts are opt-in corrections for these images. Production detector sources and the five existing publication files match their prior hashes.

The combined audit improved 16 images and verified 773 byte-identical OCR outputs, with zero score regressions. Case-insensitive CER fell from 21.93% to 20.95%. All seven repaired images now beat saved Kraken, and there are zero Kraken wins or ties in the frozen 789-image cohort. GA 2766 146v remains difficult at 53.38% CER. The surviving seam text is included. Independent scoring verified the batch. No new CSNTM report was generated.

## Closest 15 Kraken comparisons, grouped audit — 2026-12-08

- [x] Freeze the 15 smallest case-insensitive CER gaps from the latest 789-image benchmark.
- [x] Examine each source image and qualify candidate repairs for coverage and OCR.
- [x] Validate the combined result on all 789 benchmark images.
- [x] Update and visually verify the four-page CSNTM report and companion evidence.

The frozen repairs improved all 15 targeted pages, with 774 byte-identical outputs and zero primary or strict regressions. Pooled case-insensitive CER fell from 20.95% to 20.41%. Kraken remained at 50.42%. The 15 source-reviewed layouts are opt-in overrides for the matched images. No new model training or paid inference was used.

Delivered the visually checked four-page [CSNTM report](docs/evaluation/csntm-complete-rerun-2026-12-08/CSNTM-benchmark-2026-12-08.pdf), editable Word file and verified numeric evidence.

## Morpheus interlinears and OCR batch — 2026-12-08

- [x] Pin the 789-image OCR ledger and the one-page Morpheus spacing rule.
- [x] Generate and validate the candidate transcription and interlinear for every image.
- [x] Independently score the candidates against raw LeviathanText and saved Kraken, and review regressions.
- [x] Verify that the existing CSNTM report and companion files are unchanged.

Verified 789 interlinears and 4,734 scores. The 482 proposed spaces yielded 54 improvements, 558 ties and 177 regressions under both scoring options. Pooled case-insensitive CER was 20.410% raw, 20.424% with Morpheus spacing and 50.416% for saved Kraken. The proposals remain separate from the raw OCR. All five CSNTM files matched their prior hashes.

## Morpheus false splits on the 177 regressed pages — 2026-12-08

- [x] Freeze the exact 177 pages that regressed in the Morpheus batch.
- [x] Prevent false splits in the Morpheus toolkit and verify representative forms.
- [x] Rerun and independently score only the 177 pages using the new rule.
- [x] Verify that previous results and the CSNTM report are unchanged.

The Morpheus toolkit protects whole forms that parse without accents and requires written boundary evidence before suggesting a split. The targeted rerun withdrew 276 of 293 proposed spaces. All 177 pages improved versus the first Morpheus pass. Against raw OCR, 174 tied and three improved under both scoring profiles. Independent verification covered 1,416 scores. All 3,160 pinned prior artifacts and the five CSNTM files retained their hashes.

## SQLite export for manuscript readings — 2026-12-08

- [x] Locate the archived New Testament variant evidence and Morpheus reading files.
- [x] Build a portable SQLite export with provenance and original reading locations.
- [x] Verify database integrity and sample lookups from an independent process.

Verified a portable SQLite export with 29 independently transcribed variants, 1,579 machine lookup differences, and Morpheus records for 789 pages. SQLite integrity and foreign-key checks passed, and a read-only query retrieved the Alexandrinus reading at John 2:12.

## Full New Testament variant lookup and database import — 2026-12-08

- [x] Freeze the 781 New Testament pages and pin the existing reference, runtime, and database contents.
- [x] Run the offline lookup and verify every returned span against the original OCR.
- [x] Import the 781 results and candidate differences into SQLite.
- [x] Verify that prior database records and the existing CSNTM files are unchanged.

The offline lookup evaluated 781 frozen New Testament images. It proposed 572 passages and abstained on 209 pages. The SQLite import added all 781 results and 29,354 unreviewed differences, with exact source offsets and provenance. All 29 confirmed variant records, all 11 prior tables, and all five CSNTM files were verified unchanged. A clean database rebuild included the new lookup run.

## New Testament variant candidate screening — 2026-12-08

- [x] Identify the 29,354 machine differences and pin their raw OCR, archive, and edition sources.
- [x] Screen all differences using source and edition evidence, and check known and negative controls.
- [x] Import decisions and strongest candidates into SQLite without changing confirmed readings.
- [x] Verify complete coverage and unchanged CSNTM files.

Screening classified all 29,354 machine differences and identified 452 high-priority records across 425 edition spans. Of these, 61 have matching candidate evidence from more than one witness. The initial controls included exact documentary matches, corrupt blocks, word-fracture cases, and sacred abbreviations. Its strongest-candidate view and complete decisions remain separate from the 29 confirmed readings. All 14 prior SQLite tables and five existing CSNTM files retained their verified contents.

## MiniMax M4 difficult-page sample — 2026-12-09

- [x] Freeze the 20 highest current case-insensitive CER pages from the 789-page benchmark and their source geometry.
- [ ] Run fresh image-only transcription with MiniMax M4 through OpenCode Go; retain raw responses and usage.
- [ ] Independently verify primary and strict scores against the same references and saved baselines, then publish a separate sample report.

Selection is fixed before inference, sorted by descending nativeCurrent case-insensitive CER with page ID as tie-breaker. Preserve existing benchmark artifacts and configuration. Use the requested Go credential and endpoint; no new Neon calls.

Prepared and hash-verified all 1,073 crops across 20 pages/six manuscripts. Independently verified 80 existing baseline scores and unchanged publication files. Inference remains blocked: configured Go key expired (401), and the separate saved OpenCode key has an ended Go subscription (403). No successful M4 batch and no Neon requests. Restore Go access and update the saved key before resuming. Details: [sample report](docs/evaluation/minimax-m4-hard20-2026-12-09/README.md).

## DeepSeek V4.1 Flash 1017 comparison — 2026-12-09

- [x] Verify the requested model and image input support on OpenCode Go.
- [ ] After MiniMax M4, run the same frozen 20 pages and image-only prompt with DeepSeek V4.1 Flash 1017.
- [ ] Independently verify scores and report both models against the saved native and Kraken baselines.

Requested during the active MiniMax sample; preserve its selection, crops, references and existing outputs.

MiniMax sample status: Go access restored; valid nine-line preflight completed; full 128-batch run launched using explicit illegibility handling. DeepSeek V4.1 Flash 1017 is queued on the same frozen selection and crops.

MiniMax/DeepSeek quota checkpoint: valid updated Go key verified. M4 saved 28 valid batches / 220 lines, with 13 final-protocol token-limit failures and zero complete pages. The five-hour Go cap blocked further calls. All earlier inference responses were drained before stopping queued retries. Eight pages have model responses; nine have request receipts. DeepSeek remains queued. The reset is December 9 at 12:07 p.m. America/Chicago. User choice about waiting or enabling paid balance is pending; no restart was scheduled. Shared inputs, request hashes, partial outputs, 80 baseline metrics and seven unchanged publication files were verified.

## OCRia BF16 comparison — December 13, 2026

- [x] Verify oMLX vision inference with OCRia BF16.
- [x] Replay the Basel and Bezae paired sample and verify pooled CER. [Results](docs/evaluation/ocria-omlx-paired20-2026-12-13/README.md) include seven Basel token-limit failures and 40 independently checked distances.

## Training-data evaluation and local adaptation — December 17, 2026

- [x] Acquire and hash all 495 linked manuscript images and parse/align the supplied transcriptions.
- [x] Measure baseline and improved layout CER with independent verification.
- [x] Improve default segment OCR writing-area isolation and projection two-column detection.
- [x] Train/export local NOMIKOS packages for Bezae, Trinity O.4.24 and BnF Grec 17 and verify held-out/full-page improvements.
- [x] Record plan, changes and before/after results in `data/training.data/PLAN.md` and `data/training.data/RESULTS.md`.

Pooled full-page letters CER: 68.76% → 19.89% (Bezae 73.66→22.07%, Trinity 44.14→12.98%, BnF 87.91→17.27%); 71 held-out test pages 69.20% → 18.33%. CLI 815 passed/5 skipped, Layout 166 passed/14 skipped, Python scorer 4 passed.

- [x] Restore the skipped Bezae rows and [recheck full-page CER](data/training.data/PLAN.md) after the second adaptation cycle.


## Second-cycle progress — December 17, 2026

Corrected v2 reference rows total 16,837 (22 Bezae preamble rows restored); full-text
scoring and strict denominators reproduce 24.37% test / 25.54% validation baseline.
Monotone per-column alignment resolved all 66 old flags; cache/tensor hash binding
and the single CLI/PyTorch discrepancy are verified; repaired 600-line controls
improved validation to 12.32% Bezae, 4.42% Trinity and 8.40% BnF transfer-init and
v2 test-line letters to 9.35%, 6.06% and 9.62%. Human blinded pair audit, guarded
layout recovery (incl. 7v, 96v, 196v), extended-budget/three-seed training and
shipping profile remain open. See `data/training.data/RESULTS.md`.

- [ ] Follow the [next full-page CER experiments](data/training.data/PLAN.md#next-implementation-cycle). Resolve the Greek reference on Latin Bezae 299r, guard line recovery and verify the optional Bezae and BnF spacing drafts independently of raw OCR.

## Third-cycle progress — December 17, 2026

Guarded JPEG layout recovery with frozen v2 weights lowered validation full text from
24.24% to 21.34% and Greek letters from 18.70% to 15.24% on 70 sides; BnF 3v/4r/22v
split into two ordered regions and 7v stayed single-column; Bezae 196v was restricted
to its Greek parallel block and 96v kept its original layout. Independent verification
passed 140 profile-page checks; tests: Python 11, Layout 171 passed/14 skipped, CLI
815 passed/5 skipped. See `data/training.data/results/v3/` and `RESULTS.md`.

- [ ] Remaining open items: Trinity slope rectification/development leaves, Bezae missed-row cleanup, BnF 7v bleed-through rows, 299r pairing, human pair audit, extended-budget/three-seed training, spacing packaging and fresh-leaf confirmation.

## Fourth-cycle progress — December 17, 2026

Guarded candidate selection by summed raw-model confidence lowered validation full text
from 21.34% to **19.60%** and Greek letters from 15.24% to **13.18%** on 70 sides, meeting
both pooled validation targets with 22/48/0 and 23/47/0 better/tied/worse versus the
previous guarded run. Frozen test rerun: 20.31% full text / 14.05% letters versus
23.16%/17.66% raw v2 fixed layouts (29/40/2; regressions 197r and 297v recorded). Layout
172 passed/14 skipped, CLI 816 passed/5 skipped, Python 11 passed; 140 validation and 142
test profile-page checks verified independently. See `data/training.data/results/v4/`
and `RESULTS.md`.

- [x] Verify the latest raw and spacing scores, review both layout regressions and test crop changes on validation. See the [full-page review](data/training.data/PLAN.md).
- [x] Package v2 OCR and spacing, check BnF 7v and Trinity f027v and rebuild candidate training pairs.

## Whole-page review — December 22, 2026

- [x] Check the larger OCR models against all 141 expected sides, compare layout and spacing choices and update [PLAN.md](data/training.data/PLAN.md).
- [ ] [Version the all-pair candidate and fix split scoring](data/training.data/PLAN.md#next-implementation-cycle). Check teacher ancestry, protect good rows, verify BnF on additional leaves and complete the independent human audits.
- [x] Implement and verify automatic recovery for merged body lines on Trinity and Bezae. See [the automatic retest](data/training.data/PLAN.md#automatic-merged-line-recovery).
- [x] Restore the clipped outer edges and recover the eight unmatched lines on [Bezae 7v](data/training.data/PLAN.md#bezae-7v-body-region-recovery).
- [x] Detect the Bezae 7v body automatically, restore clipped ink, and rerun the same 39 sides. [Retest results](data/training.data/PLAN.md#bezae-7v-automatic-body-and-clipping-retest)
- [x] Reduce 7v CER while preserving the recovered strokes and check automatic body detection on the other Bezae sides with unmatched lines. [Cohort retest](data/training.data/PLAN.md#bezae-recognition-and-automatic-body-detection-on-additional-pages)
- [x] Recover the visible Bezae 104v heading and split lines 14 and 15, then retest the same 39 sides with local OCR. [104v local retest](data/training.data/PLAN.md#bezae-104v-heading-and-merged-line-retest)
- [x] Repair the two reviewed contacts on 104v, test the heading with local OCR, and retest the same pages while preserving the recovered 7v crops. [104v stroke retest](data/training.data/PLAN.md#bezae-104v-row-13-stroke-retest)
- [x] Review all 58 passage differences on 104v and compare the local raw OCR with the image-verified assisted reading. [Assisted CER](data/training.data/PLAN.md#bezae-104v-image-verified-passage-assistance)
- [x] Correct the 299r reference to the matching Latin source, review the body and footer geometry, and retest with local OCR. [299r Latin retest](data/training.data/PLAN.md#bezae-299r-latin-reference-and-layout-retest)
- [x] Compare local raw OCR and image-verified assisted text on 299r, with independent scores for the Latin body and the Greek footer. [299r assisted comparison](data/training.data/PLAN.md#bezae-299r-image-verified-passage-assistance)
- [x] Review Bezae 478v against the matching Greek transcription and test the physical row omitted by the guarded OCR. [478v assisted comparison](data/training.data/PLAN.md#bezae-478v-image-verified-passage-assistance)
- [x] Diagnose Bezae 474v errors, retest the lower rows with local OCR, and score the image-verified reading. [474v assisted comparison](data/training.data/PLAN.md#bezae-474v-image-verified-passage-assistance)
- [x] Diagnose Bezae 66v errors, retest four body crops with local OCR, and score the image-verified reading. [66v assisted comparison](data/training.data/PLAN.md#bezae-66v-image-verified-passage-assistance)
- [x] Generalize the manuscript OCR trials into the training plan and verify the evidence links. [Generalized workflow](data/training.data/PLAN.md#passage-aware-ocr-review)
