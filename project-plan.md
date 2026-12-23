# LeviathanText — project plan


## Configurable GNT reference — December 8, 2026

- [x] Add validated, immutable named GNT reference inputs and edition/checksum provenance; preserve the bundled edition and matching behavior by default.
- [x] Add a reference selector/file input to the app lookup panel and reference options to CLI identification and image-review commands. Keep selections isolated and reject stale results or reviews from another reference.
- [x] Verify alternate-reference variants, unchanged raw text, malformed inputs, API access boundaries, UI switching and existing default-reference behavior.
- [x] Update usage documentation and the four-page CSNTM report, keeping the 789-image benchmark scores unchanged and distinguishing feature validation from prior benchmark results.

The app accepts a UTF-8 TSV reference for the current surface lookup, with a named edition and explicit source checksum; it does not alter shared project transcription or silently change another reader’s reference. CLI commands accept the same reference format. Runtime selection requires no build. A reference may cover a subset of the NT, so output records verse coverage and does not imply a complete edition.

Verification: 1,031 application tests passed (3 existing fitting-gated skips), 814 CLI tests passed (5 existing fitting-gated skips), all 3 New Testament API tests passed, and all 1,452 browser tests passed. Production web build and focused checks passed. The report renders as four inspected pages; the evidence verifier passes with original 789-image scores unchanged. Runtime feature proof is separate from the archived accuracy measurements. [Implementation and validation](docs/evaluation/new-testament-runtime-reference-2026-12-08.md).

## Project attribution — December 8, 2026

- [x] Add John Baima and Quant Forge Software to the shared workspace footer and browser metadata.
- [x] Make author/company attribution consistent on the project, contribution, governance, notice, web and user-guide pages.
- [x] Verify the production build, existing browser checks and attribution diff; record the results.

Verification: `npm run build` passed without build warnings; `npm run test:headless -- --reporters=dots,jasmine-seed` passed all 1,446 browser tests (seed 44023). Confirmed the footer credit and metadata in the generated production files; `git diff --check` passed. Changes are limited to presentation/documentation, with existing third-party notices and unrelated work preserved. The browser suite emitted two Angular collection-tracking warnings. Backend tests were not needed for these static attribution changes.

## eScriptorium feature parity — December 6, 2026

Reproduce the missing user workflows of eScriptorium v26.10 in LeviathanText's independent C#/Angular product. The [feature audit and implementation plan](docs/tasks/escriptorium-feature-parity-plan-2026-12-06.md) records 16 missing or partial capability areas, current source evidence, dependencies and acceptance criteria. Start with browser uploads and selected-page processing, then named transcriptions and faster editing. Follow with typed region/annotation tools, integrated training and a permissioned model library, corpus search/alignment/interchange, and team/resource administration. Broader segmentation architectures and RTL/vertical models remain explicit feasibility and evaluation work. Preserve L0/L1/L2 meaning, source coordinates, revision history and existing CLI workflows throughout.

## Gemini 4 Neon manuscript recognition

Expose Neon in the same image, XML, surface and project OCR workflows as the local recognizers. Send original-resolution line crops in ordered batches, retain the returned Unicode as L0 with model provenance and absent confidence, and keep credentials on the host. Verify the protocol with failure fixtures, exercise a public manuscript line on the installed Mac, then push the reviewed changes.

## Greek New Testament passage identification

- [x] Bundle all 7,958 verses of the public-domain Patriarchal Greek New Testament. Identify likely chapter and verse ranges from explicit hints and abstain on weak or ambiguous readings. [Reference provenance](data/new-testament/README.md)
- [x] Compare the observed reading with the identified passage and return possible additions, omissions, and substitutions with their exact text. Preserve OCR and saved readings.
- [x] Expose the opt-in workflow on saved surface readings and CLI input. Test exact, variant, ambiguous, and no-match cases. Identify Matthew 12:26–35 after offline OCR on Bezae f. 37v with supplied line geometry and verify all 33 unaltered output rows. The same photograph with default projection preserved 30 rows and returned no reliable passage.

### Unseen-manuscript lookup evaluation

- [x] Freeze saved OCR, independent verse boundaries, and 29 variant loci from six witnesses outside the initial lookup test. Keep stock eScriptorium + Kraken unchanged.
- [x] Replay the frozen inputs offline. Find overlapping passages on ten of 23 sides, with six exact boundary pairs. Verify exact OCR preservation and distinguish readable variants from full or partial lookup flags.
- [x] Record the evaluation, source hashes, and limitations. Verify the .NET and browser suites and the evidence totals. [Unseen-manuscript evaluation](docs/evaluation/new-testament-lookup-unseen-2026-12-07.md)

### Vienna guarded baseline retry qualification

- [x] Add an opt-in retry for reviewed PAGE baselines rejected for local slope or endpoint geometry. Preserve the source contour and the existing fallback on unqualified lines.
- [x] Freeze five independently verified supplied lines on Vienna f. 84r before OCR. Run the same photo, polygons, and baselines through local OCR and pinned stock eScriptorium + Kraken with zero Neon use.
- [x] Reproduce the f. 94v diagnostic through the CLI. On f. 84r, the original crop scored **15.25%**, the retry **15.87%**, and stock **61.33%** strict CER. Keep the retry opt-in and record the scope and verification. [CSNTM report, page 148](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=148)

## CSNTM manuscript recognition comparison

- [x] Run Gemini 4 Neon with LeviathanText’s frozen 384-pixel detector on Basel GA 1, folios 279r–280v. Strict full-page CER was **37.96%** with the new detector, **38.38%** with projection, and **41.16%** with stock eScriptorium + Kraken. [December 4 CSNTM report](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf) · [Count evidence](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04-counts.json)

### Basel detector follow-up

- [x] Trace the losses on 279r and 279v to overlapping fused crops and missing coverage in the saved Neon readings.
- [x] Implement the opt-in single-column recovery and verify its crop boxes on the original scans. The saved-output replay scored **33.67%** strict full-page CER. Stock eScriptorium + Kraken scored **41.16%**.
- [x] Record the strict CER, independent counts, and scope of the replay. [Basel recovery follow-up](docs/evaluation/csntm-greek-htr-2026-12-01/Basel-fused-band-recovery-2026-12-04.md)
- [x] Verify the opt-in rule on unseen witnesses. Keep recovery opt-in after the GA 1241 regression.
  - [x] Check the frozen rule on Walters W.528 (GA 2372), folios 193r–194v. It retains all 94 learned crops in their original order.
  - [x] Score the four full pages against the published transcription and the archived stock eScriptorium + Kraken baseline. The Neon draft scored **28.59%** strict full-page CER and stock scored **32.87%**. [Updated CSNTM report](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf)
  - [x] Verify a fresh witness with actual terminal band fusion.
    - [x] Confirm natural fused tails and recovery activation on Sinai Gr. 260 (GA 1241), folios 91v, 94r, and 100r, with the frozen detector and rule.
    - [x] Freeze the three folios and 107 reference lines. Run the stock eScriptorium baseline and share 28 identical Neon crop readings between both LeviathanText workflows.
    - [x] Independently verify strict full-page CER. GA 1241 scored **50.04%** without recovery, **58.76%** with recovery, and **41.67%** with stock eScriptorium + Kraken. [CSNTM report, page 5](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf)

### Sinai recovery regression

- [x] Trace the discarded readings on GA 1241. The 100r replacement left a 617 px gap and lost unique text matches from 19 verified lines.
- [x] Replay a one-line coverage check on seven saved Basel and Sinai folios. It kept both Basel improvements and rejected all three Sinai regressions. Independently verify all 32 strict full-page scores, including stock eScriptorium + Kraken.
- [x] Record the replay and its limits. [CSNTM report, page 6](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf) · [Count evidence](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04-counts.json)

### Held-out test of the coverage check

- [x] Freeze the coverage check and qualify Duke Greek MS 31 (GA 2766), folio 130r, with visible fusion of the final lines on the frame-trimmed archival scan.
- [x] Check 133 saved batches and score the paired layouts with four direct Google requests at an estimated $0.23, above the $5 reserve. Run the pinned stock eScriptorium + Kraken comparator on the same image.
- [x] Independently verify strict full-page CER. On 130r the check accepted recovery, which scored **50.57%**, compared with **50.16%** without recovery and **66.83%** for stock eScriptorium + Kraken. [CSNTM report, page 7](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf)

### Duke recovery and line coverage

- [x] Trace the five added Duke edits to the changed tail and reproduce the Basel comparison against reviewed physical lines.
- [x] Replay the coverage and duplicate-text check on eight saved folios. Strict full-page CER is **33.67%** on Basel, **50.04%** on Sinai, and **50.16%** on Duke. Independently verify 44 scores with zero new Google calls.
- [x] Add opt-in saved-reading CLI support, verify row-level agreement on all eight folios, and record results in the [CSNTM report, page 8](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf).

### Eight-hour offline line-recovery plan — December 5, 2026

Prioritize one editable crop per physical line in LeviathanText. The starting point is **125/152** reviewed Basel line matches at **33.67%** strict full-page CER with the current saved-reading guard. Stock eScriptorium + Kraken matched **152/152** at **41.16%** CER. Track line coverage and CER separately, with the stock comparison frozen. The December 5 run started at **7:28 a.m. Central** and stopped after about 54 minutes. It resumed at **9:52 a.m. Central** with approximately seven hours and six minutes remaining, through **4:58 p.m. Central**. The budget is **zero Neon requests**.

- [x] **0:00–0:45 — Reproduce the baseline.** Reproduced 44 saved-reading scores for Basel, Sinai and Duke in a network-denied sandbox. Basel learned and guarded geometry match **127/152** and **125/152**, with four and eight likely merges. Stock archived eScriptorium + Kraken matched **152/152**. Basel 267r–268v is for development, with 279r–280v used for regression.
- [x] **0:45–3:15 — Prototype local splitting of fused crops.** Frozen local ink-profile splitter implemented with focused fixtures for valid, close and ambiguous separations. It leaves unresolved lines available for review.
- [x] **3:15–5:15 — Test layout and transcription separately.** Full-resolution Basel matched **145/152**, including **36/38** on 279r, with zero likely merges and no per-folio match loss against the guarded layout. The same local NOMIKOS with Welsby scored **14.57%**. GA 1582 stayed **79/80**, and tiered image budgets and the Duke/Sinai geometry controls were checked.
- [x] **5:15–6:30 — Verify the cache-first preview.** Twenty-nine exact historical batches replayed. On the split Basel geometry, the dry run matched 16 of 20 batches. Saved Neon plus local NOMIKOS on misses scored **9.76%** after the same Welsby profile, with all 123 reused rows traced to their receipts.
- [x] **6:30–7:15 — Exercise the review path.** Verified normal CLI and PAGE export on eight folios. Read-only review preserved all 23 saved Duke readings and the original store. The API and workspace review list use the active capture and existing line IDs.
- [x] **7:15–8:00 — Record the outcome.** Added line counts, local and mixed-source strict CER, frozen stock comparisons and zero-token evidence to [CSNTM report pages 9–10](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf).
- [x] **Credit policy.** The December 5 run uses archived Neon output, local NOMIKOS and mocked transport. Fresh hosted recognition and hosted word division fall outside this run.

#### Additional offline work through 4:58 p.m. Central

- [x] Verify the separate local page-edge rule in the normal CLI. On 279r–280v, fused-line splitting and edge recovery matched **152/152** and scored **13.12%** strict full-page CER with local NOMIKOS and Welsby.
- [x] Validate exact saved-batch regrouping and local fallback on the changed native page-edge layouts. Archive-aware replay scored **8.94%** with the Welsby edition profile and **28.79%** raw. The all-local comparison scored **13.12%** with Welsby and **13.22%** raw.
- [x] Audit the frozen splitter across 977 archived scans. A synthetic rotation stress result traced mostly to white padding expanding the detector’s brightness bounds. The scratch guard improved 32 held-out rotated variants and left 114 natural scans and 48 synthetic negative controls unchanged.
- [x] Reproduce periodic recovery in the normal CLI on three Basel pages and one Bezae page. The ordered PAGE coordinates matched the scored layouts exactly. Keep uncertain remnants in the review flow.
- [x] Add the same-scan 20-folio Basel comparison. Recovery improved **630/760** to **756/760** matches and **25.46%** to **11.12%** strict full-page CER with local NOMIKOS and Welsby. Archived stock eScriptorium + Kraken matched **760/760** at **40.75%** CER. Eight folio sides contributed to NOMIKOS training. [CSNTM report, page 11](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf) · [Per-folio counts](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04-counts.json)
- [x] Repeat the 20-folio comparison using the ordinary 12-megapixel setting and qualify opt-in first-line recovery. At 12 megapixels, coverage improved **672/760** to **751/760** and local Welsby CER fell **20.87%** to **11.51%**. At full resolution, the separate first-line check raised coverage to **758/760** and reduced CER to **10.95%**. [CSNTM report, page 12](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf)
- [x] Audit the four remaining line misses after periodic recovery. First-line recovery addressed 277r and 278r. An experimental local band repair recovered both remaining rows on 274r and stayed inactive on 598 native archive photos, so the band repair remains experimental.
- [x] Score the layout stages on the wider John archive using the published local NOMIKOS checkpoint. Excluding four previously reviewed sides, the 594-side comparison at the usual budget improved raw strict CER from **70.33%** to **67.70%**. Periodic recovery accounted for most of the reduction, primarily on GA 226. The page score includes all emitted rows. No additional eScriptorium + Kraken runs were made.
- [x] Finish all 48 frozen layout training trials. The validation-selected detector improved learned geometry **412/456** to **437/456** on 16 separate sides, while raw CER with the same published local NOMIKOS rose **51.23%** to **52.03%**. Keep the original detector as the default. [CSNTM report, page 15](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf)
- [x] Separate recognition from layout on identical native crops. The existing Basel-and-Bezae NOMIKOS adaptation reduced strict raw CER from **67.73%** to **54.96%** across 594 sides and seven other witnesses. On the 20 retrospective Basel sides, the separate first-line and local slope workflow scored **10.44%** with Welsby while matching **758/760** body lines. [CSNTM report, page 14](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf)
- [x] Measure both detectors and both local recognizers on the wider John archive. The 640-pixel detector with published NOMIKOS scored **60.93%** at full resolution and **60.94%** at the default budget. With adapted NOMIKOS it scored **42.44%** at full resolution. The 640-pixel package uses the frozen 0.70 threshold and reproduces all 16 original assessment layouts through the CLI. [CSNTM report, page 16](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf)
- [x] Verify the narrow long-group splitter extension on a separate Duke folio. On GA 2766 135r the same published local NOMIKOS scored **66.97%** before the extension and **61.37%** after. The normal CLI reproduced 25 and 30 ordered crops. [CSNTM report, page 16](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf)
- [x] Transfer-test the frozen alternate-layout rule on 82 sides from GA 1319 and GA 1241. The original layout, always using 640 pixels, and the frozen rule scored **31.32%**, **26.86%**, and **30.33%** strict CER with the same adapted local NOMIKOS. The rule accepted four pages and all four improved. The opt-in CLI reproduced every frozen decision and all **2,774** ordered crops at its ordinary image budget. [CSNTM report, page 18](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=18)
- [x] Freeze and transfer-test image-only recovery of a long missing writing run. It improved all 19 cases it changed outside the four development photos, with pooled CER **26.86% → 22.47%** on the 82-side transfer cohort and **42.44% → 42.26%** on the 594-side archive. [CSNTM report, page 19](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=19)
- [x] Verify physical line coverage from two independent image-only inspections on five sides where long writing-run recovery activated. Matched centers rose **73/166 → 166/166**, with **61/166 → 156/166** matches at three sampled stroke points. Separate explicit slope crops lowered local strict raw CER from **32.75%** to **28.01%** across the 19 transfer sides activated by body recovery. [CSNTM report, page 20](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=20)
- [x] Verify the opt-in managed recovery against the frozen recipe. It reproduced decisions and geometry on all **680** native-resolution cases and matched **691** recovered OCR crop checksums. The ordinary CLI reproduced the ordered PAGE crops on **27** checked sides, including all **20** recovery cases.
- [x] Evaluate long writing-run recovery at the ordinary 12-megapixel layout budget on 676 sides. Strict local NOMIKOS CER improved under all three detector policies. The fixed 640-pixel detector with recovery scored **37.93%** pooled. The guarded choice with recovery scored **22.21%** on the separate 82-side cohort. [CSNTM report, page 21](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=21)
- [x] Generate a source-bound local slope manifest from the native-resolution recovered PAGE layout. The ordinary CLI verified all 20 cases and reproduced **397** corrected crop hashes and the same local OCR strings.
- [x] Publish one row for every Basel folio side, with reference size, matched geometry, raw and Welsby CER, and the stock archived CER. The table identifies the eight pages used in NOMIKOS adaptation and credits the original model authors. [CSNTM report, page 22](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=22)
- [x] Diagnose the remaining ordinary-budget Basel misses. The retrospective native-edge retry improved matches **755/760 → 760/760** and Welsby CER **11.08% → 10.58%**. One oversized interior crop still overlaps body ink, and the retry stayed inactive on a real independent termination failure even at a deliberately low preview budget. Keep it experimental. [CSNTM report, page 23](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=23)
- [x] Complete the geometric review of all 19 external activations of fixed 640-pixel page-wide recovery. Two image reviews found **383 → 645/645** and **383 → 646/646** matched centers. The reviewers differed on one short final continuation and the final crop count remained **651**. [CSNTM report, page 24](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=24)
- [x] Finish the GA 036 crop and casing audit. On 89 GA 036 holdout sides, isolating the writing area before the 640-pixel detector reduced strict raw CER **85.95% → 63.22%**. The existing lowercase edition option reduced it to **56.91%** against the unchanged reference. At ordinary 12 megapixels across 676 sides, optional trimming of existing crop widths reduced original-detector CER **49.79% → 46.33%**. [CSNTM report, page 25](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=25)
- [x] Verify the opt-in horizontal margin trimming through the ordinary CLI on 16 representative cases, including rescaled captures and unchanged controls. Preserve crop order and vertical boundaries. Reduce repeated luminance resampling in body recovery with exact pixel parity on 680 archived captures.
- [x] Assess isolation before layout across 575 photos from other witnesses, then test the guarded application path at 12 megapixels. Guarded writing-area isolation and page-wide recovery reduced the 640-pixel workflow's strict raw CER from **39.01% to 29.34%** over 676 sides. The ordinary CLI reproduced the isolated, fallback and scaled output cases. [CSNTM report, pages 26–27](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=26)
- [x] Diagnose the Duke 140v result under the combined layout. Two image-only reviews found **23/32 → 32/32** body matches, while loss of characters on previously detected lines raised strict edits from **1,016 to 1,035**. [CSNTM report, page 27](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=27)
- [x] Evaluate the private GA 036 NOMIKOS adaptation on fixed holdout crops and measure out-of-witness regression. The same 2,111 crops on 89 GA 036 sides scored **63.22% → 33.35%**. On 90 sides from four other witnesses the model scored **19.48% → 20.02%**, so the package is specific to GA 036. [CSNTM report, page 28](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=28)
- [x] Score identical reviewed line crops on all 20 Basel sides and stratify by recognition training membership. Basel-adapted NOMIKOS with Welsby scored **7.49%** over all 760 supplied lines and **8.64%** over the 456 outside its fitting set. The 12 corresponding automatic pages scored **11.28%** after recovery and **40.74%** with stock eScriptorium + Kraken. [CSNTM report, page 29](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=29)
- [x] Make local line recovery available for fresh single-column pages in the workspace. The actual API reproduced **291 ordered polygons on 10 archived sides** and preserved the existing layout on retry. The workspace discarded a late response after the capture changed.
- [x] Qualify a new diversified layout training split without using the existing assessment witnesses. A four-manuscript checkpoint selected on independent calibration reduced strict raw CER with the same guarded 12-megapixel workflow from **29.32% to 28.55%** on 676 sides and from **18.63% to 17.31%** on the separate 82. The package remains optional. [CSNTM report, page 30](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=30)
- [x] Compare mild skew, blur, contrast and JPEG compression on the same 594 photographs per condition. Line recovery lowered strict CER **70.80% to 68.56%** across all 49 published-model conditions. The same-geometry adaptation and the earlier 640-pixel detector also improved their 27- and 13-condition subsets. [CSNTM report, page 36](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=36)
- [x] Finish the paired 13-condition comparison of the earlier and four-manuscript guarded layouts. With the same local NOMIKOS, the current detector had lower strict CER in all 13 conditions on 594 repeated scans. A separate 82-side crossover exposed a recognition penalty from blurring sharp pixels, so the default keeps the original scan. [CSNTM report, pages 44–45](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=44)
- [x] Score the additional GA 1210 and GA 032 archive against the available stock comparison. The four-manuscript detector scored **31.49%** over eight sides versus **55.51%** for stock. The new GA 032 subtotal was worse than the prior local layout. [CSNTM report, page 32](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=32)
- [x] Explain the relation between physical body-line coverage and strict editing cost on all 20 Basel sides. Recovery cut raw deletions from **6,425 to 1,791** even as both insertions and substitutions rose. At 12 megapixels, the newer guarded layout scored **12.33%** with Welsby versus **12.54%** for earlier guarded layout, while matching eight fewer lines. Both used only local fallback. [CSNTM report, pages 31 and 35](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=31)
- [x] Verify fixed-crop GA 036 recognition with Basel and Bezae rehearsal lines. On 664 eligible sides, strict CER fell from **28.11% to 25.09%**, including **24.46% to 24.19%** on 575 sides outside GA 036. Rehearsal improved 446 sides and worsened 188. [CSNTM report, page 37](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=37)
- [x] Verify interior split transfer on two additional Duke folios and screen 668 separate scans. The split helped Duke 128v and 146r, recovered a genuine set of bands on GA 333 and split a multi-column GA 1241 image incorrectly. Preserve the ordinary pad after the narrower crop worsened four of four corrected Duke pages. [CSNTM report, page 38](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=38)
- [x] Verify normal workspace recovery on 676 archive sides with the four-manuscript package. It reproduced **17,042 ordered source-frame polygons** and kept five existing layouts on retry. The browser retained all 81 polygons across three reloads. A single open file now binds checksum verification to the bytes passed to the native decoder. Six paired scan tests kept exact pixels and saved **0.23–7.62 ms** at the median. [CSNTM report, page 33](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=33)
- [x] Recover widely sloping body lines in an opt-in local CLI workflow. On the framed Duke 130r scan, strict CER fell from **70.34% to 33.74%** with the same NOMIKOS. The new layout matched 30 of the 31 independently marked lines and separate stock output scored **66.83%**. The guard declined seven of 11 checked cases, including a false footer proposal. [CSNTM report, page 43](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=43)
- [x] Bind saved OCR replays to the declared source capture. Reject a malformed or conflicting SHA even when a legacy archive is explicitly allowed. The four receipt-proved older Basel pairs reproduced all 131 saved rows without a new optical run.
- [x] Verify the optional sloped recovery with three local NOMIKOS checkpoints and inspect the geometry separately. In the 594-side stress study, all 47 changed exposures improved versus their existing layout on all three checkpoints. Four image-only comparisons matched **48/105 → 104/105** writing rows. Six affected GA 1320 exposures still included facing-leaf ink. [CSNTM report, page 46](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=46)
- [x] Diagnose the Basel 278v crop with the actual workspace review and one local cache replay. The experimental crop replacement lowered edits from **188 to 164** and kept the other 37 readings and all 38 matches. The source crop retained some neighboring ink and clipped mark tips. No independent archive scan activated the rule. [CSNTM report, page 47](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=47)
- [x] Exercise offline import, geometry, NOMIKOS and preserved corrections across 132 workflows. Switch active workspace line reads to the authorized project route. On 132 copied projects, read latency fell from **129.98 ms to 1.14 ms** at the median with 288 equivalent responses. The browser replay verified the new request and 81 retained polygons. [CSNTM report, page 48](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=48)
- [x] Verify authorized concurrent review in a disposable copy. Across 49 concurrent test windows, all 98 synthetic corrections survived an API restart, and all 24 shared-project conflicts resolved on retry. The 129 other projects remained byte-identical. [CSNTM report, page 48](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=48)
- [x] Test an experimental narrow gutter trim on repaired slopes. It reduced strict CER **44.17% to 24.13%** on simulated scans of three GA 1320 sides held out from trim-rule tuning and preserved the exact remaining pixels. On GA 1256 image 1170, the separate block-local tool isolated nine lines from three fused crops. The latter has a geometric result and no verified reference for CER. [CSNTM report, page 49](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=49)
- [x] Expose the qualified width trim as an opt-in local CLI flag. The ordinary command reproduced all **117** verified crop hashes and local readings with the flag, all **60** pinned control outcomes without it, and the same original source PAGE bytes. [CSNTM report, page 49](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=49)
- [x] Finish the 49-condition replay across the same 20 Basel sides at normal PAGE precision. The current detector led in **45/49** conditions across all 20 sides and **41/49** on the 12 outside recognition fitting. The benchmark independently verified **1,960** scores and matched all 40 unmodified-scan readings to the original local archive. [CSNTM report, page 50](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=50)
- [x] Verify whether exact saved crop pixels can be treated as context-independent readings. Across two historical Basel runs with different request grouping and sessions, **86/143** byte-identical crops returned different raw text. Keep the exact ordered-request check and reject an OCR document with a conflicting capture digest. [CSNTM report, page 51](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=51)
- [x] Test rotation augmentation on the original split. With the same local NOMIKOS, pooled strict CER fell from **35.21% to 33.31%** at −1.50° and from **33.87% to 32.79%** at +1.50° across 676 held-out photos. The unmodified scans worsened from **28.55% to 28.72%**. Keep the augmented model experimental. [CSNTM report, page 52](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=52)
- [x] Reproduce the 20-folio Basel headline from the ordinary CLI. Serial and two-worker runs reproduced all 38 distinct native layouts and returned byte-identical raw and Welsby readings. A separate evaluator verified 160 per-folio scores. [CSNTM report, page 22](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=22)
- [x] Qualify an opt-in alternate detector for sloped, fused crops. It switches when the alternate emits at least as many crops and shortens the tallest crop. Across 676 photos in three poses it switched 198 times, improving 157 exposures and worsening 41. Raw CER on unmodified photos fell from **28.55% to 28.13%**. [CSNTM report, page 53](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=53)
- [x] Verify the final optional detector in the production layout service and CLI. All 676 unmodified scans reproduced their saved crop results on the same release at 12 megapixels. On the reserved 82 originals, the option improved strict CER at both 3 and 6 megapixels, with no individual-score regressions at those two budgets. [CSNTM report, page 54](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=54)
- [x] Check competing layout commands against a disposable local workspace. Exactly one result persisted in each of 59 concurrent pairs. Every duplicate retry preserved the saved layout, including 1,490 checked PAGE polygons and 500 matched local readings. [CSNTM report, page 54](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=54)

### Ten-hour LeviathanText improvement run — December 5–6, 2026

The run covered 6:21 p.m. Central on December 5 through 4:21 a.m. Central on December 6. It started from `f3eb281` and used the stock eScriptorium + Kraken comparator. The Neon ceiling was **$6 total** and new spend was **$0**. The run used saved output and local NOMIKOS.

- [x] **Hour 0–1** — Pinned the baseline, reproduced the saved crop-order regressions, and identified seven prior fused-slope losses. Froze six independently marked Gospel sides, six commentary controls, and four Alexandrinus sides with complete published editorial references.
- [x] **Hours 1–3** — Tested incomplete and fused layouts independently. Added editor-guided three- and four-column detection and editable four-column suggestions. Paired stock tests cover Koridethi, eight Sinaiticus sides, and the complete Vaticanus photograph. The latest held-out Sinaiticus workspace scored **49.10%** strict full-page CER after the editor supplied the column count. On its 48 shared supplied lines, mixed NOMIKOS scored **47.86%** and stock eScriptorium + Kraken scored **85.99%**. The additive faded-line candidate preserved existing crops but reached no additional reviewed landmarks, so it stays experimental. [CSNTM report, pages 66–75](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=66)
- [x] **Hours 3–5** — Froze the automatic four-column rule and tested the final geometry separately from recognition. Four blind historical Sinaiticus sides scored **46.58%** strict full-page CER with LeviathanText and **79.39%** with stock eScriptorium + Kraken. Four modern photographs scored **36.08%** and **80.26%**, and 48 supplied lines scored **31.42%** and **72.03%**. The experimental Alexandrinus 80v recovery separated **102/102** physical rows and kept 37 healthy crops at **44.73%** CER. The additional GA 1187 and GA 1228 screen matched all 288 marked body rows with ordinary fixed-column layout, so it qualified no further body-recovery case. [CSNTM report, pages 78 and 87–95](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=87)
- [x] **Hours 5–7** — Prepared one exact eight-crop optical batch. The signed-in Google billing tab was unavailable for a new balance check, so the phase ran offline at **$0** new Neon spend. In the 96-line test ordinary NOMIKOS padding beat tight masked crops in all four model and acquisition groups. The 386-line four-witness test selected the current 12 px cap. The first workspace trial verified **288** retained projects over four hours. [CSNTM report, pages 97–100](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=97)
- [x] **Hours 7–9** — Qualified the final Mac build through the normal workspace and CLI. All **90** standard PAGE exports passed validation, and the 90-minute trial preserved the saved crops and edits after both restarts. The 132-minute trial passed both scheduled restarts with automatic modern and rotated Sinaiticus layouts, required-split abstention and saved-reading replay with export retries. [CSNTM report, page 101](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=101)
- [x] **Hours 9–10** — Completed the 132-minute trial and the full ten-hour window. The final audit confirmed **498** disposable projects across the three timed checks, **4,475** passing backend tests, **1,322** passing browser tests and **$0** new Neon spend. Verified the final PDF, Word document and counts. [CSNTM report, pages 102–103](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=102)

### Six-hour competitive improvement run — December 6, 2026

The run is scheduled from 8:12 a.m. to 2:12 p.m. Central. Use the stock eScriptorium v26.10, Kraken 7.1.1, BLLA and GreekHTR NFD comparator. New Neon spend is capped at **$4**. Use local recognition and saved results wherever possible. A paid test requires a verified direct Google balance, a bounded incremental charge and the existing **$5** reserve.

- [x] **Hour 0–1** — Indexed 345 archived and published comparison units and separated earlier configurations from current runs. Froze exact stock releases, source-photo hashes, Vienna text references, source-only GA 053 and GA 460 geometry, and the column controls before comparing new routes.
- [x] **Hours 0–4** — Ran physical line recovery, strict OCR and browser exchange in parallel. Verified 12 GA 053 sides by position and reading order, completed the Vienna and Vatican OCR comparisons, and imported the selected PAGE ZIP through the released eScriptorium receiver. Stock led the pooled GA 053 position count and the original Vienna 72-line published-model comparison. The new local recognition runs used $0 in Neon.
- [x] **Hours 3–5** — Ran held-out Vatican recognition, GA 460 layout and fixed archive controls. Qualified the browser, selected-page worker, CLI and PAGE receiver. The controlled review trial tied on gestures. Qualified-reader time remains open.
- [x] **Hours 5–6** — Recorded the comparison and zero new Neon spend in the CSNTM report. Completed the additional exact evidence checks during the continuation. [CSNTM scorecard](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=104)
- [ ] Time masked corrections and compare critical errors with qualified Greek manuscript readers.

### Four-hour continuation — December 6, 2026

The work ran from 2:29 p.m. to about 6:30 p.m. Central with the same stock comparison and a $4 cap. New Neon spend was $0.

- [x] Finish the two additional GA 460 sides and verify the mounted selected-page workflow against the exact native geometry.
- [x] Publish and verify the CSNTM report, strict counts and shareable evidence.
- [x] Investigate the remaining GA 460 and GA 053 position gaps and the Vienna supplied-line OCR gap using local runs and the exact stock references.
- [x] Import a publisher's IIIF Presentation 2 manuscript through the existing CLI. Verify all 521 ordered page labels, two independently selected cached images, and two offline, schema-valid PAGE exports.
- [x] Qualify a reviewed multi-line save for six prepared diplomatic readings. Verify stale rejection, one write per page under concurrency, and confirmation after a lost response.
- [x] Verify case-preserving local word division through the CLI. Reproduce 531 exact spacing decisions by row, retain the original optical JSON and measure the Bezae edition copy separately.
- [x] Reuse the same optical and spacing packages on four further held-out Bezae leaves. Recompute strict supplied-line and full-page CER with independent scorers.
- [x] Qualify opt-in contrast for column detection. Replay 24 GA 053 sides, verify the mounted workflow and compare full-page Sinaiticus CER with both local recognizers.
- [x] Reduce the cost of prepared batches on collections with long histories. Verify exact optimistic-concurrency behavior and preserved revisions after scoped lookup.
- [x] Reduce allocations in offline strict scoring. Reproduce exact scalar, grapheme and mark results on eight Bezae and Sinaiticus reading pairs.
- [x] Audit combining-mark insertions, deletions and substitutions on twelve paired full pages. Confirm strict CER independently and run 16,384 additional controls against the earlier scorer.
- [x] Retest the Vienna f. 94 supplied-line gap with a larger fit and stable native crops. Keep the original crop width after the independent full-page replay detected a regression.
- [x] Compare ordinary and contrast-adjusted column layouts before saving. Verify both overlays and the selected saved geometry on two GA 053 photographs against the CLI and source images.
- [x] Measure contrast and line recovery independently on the 24 GA 053 sides. Verify the corresponding full-page recognition replay on four Sinaiticus sides.
- [x] Finish the endurance runs and verify source, layout, PAGE and reading persistence after the scheduled restarts. The core trials completed 184 layout and recognition jobs. The final preview build completed 80 read-only previews and 40 explicit saves.

### Eight-hour competitive follow-up — December 6–7, 2026

Run from 8:34 p.m. Central on December 6 to 4:34 a.m. on December 7. Keep the released eScriptorium and Kraken comparison, the saved test images and references, and strict case-sensitive CER. Budget new Neon use at $0. Keep private model weights local and report model-selection inputs separately from test inputs.

- [x] Start unattended restart trials for layout preview and private local OCR.
- [x] Independently reopen both completed trial stores and verify original capture bytes, proposed and saved geometry, Unicode readings and valid PAGE exports. The layout trial verified 376 read-only previews and 188 saves. The private OCR trial verified 88 current jobs and nine stale-binding refusals.
- [x] Evaluate a longer Vienna adaptation selected on f. 93. Hold out both sides of f. 94 from fitting and selection. Preserve the eight original supplied-line scores and a new complete-page stock comparison.
- [x] Test denser Vienna line layouts and additional CTC frame capacity. Use f. 93 to select settings, and retain the complete f. 94 page and supplied-line results for each side.
- [x] Test reviewed contour masking and a separate eight-epoch contour-augmentation fit on Vienna. Neither met the two-side f. 93 qualification rule. Keep the existing f. 94 package and comparison.
- [x] Diagnose missed Greek marks with a separately fitted optical candidate. Measure strict CER and combining-mark edits on Bezae and Sinaiticus, including the disagreements between the two measures.
- [x] Identify the remaining GA 053 and GA 460 layout errors. Inspect actual optical crops and apply the held-out controls before recommending any geometry changes.
- [x] Mount the saved-reading comparison, registered private OCR, IIIF upload, page-order, search-scope and line-crop workspace updates. Check the original source and saved readings where the operation depends on them.
- [x] Verify outline editing and selected-page interchange through the compiled workspace and their existing security and recovery paths. Check the resulting PAGE and exact source ZIP on the pinned stock receiver.
- [x] Preview the trained Vienna layout profile on the same original photos and reproduce the native geometries and saved local OCR from the compiled browser workspace.
- [x] Add named selected-page jobs, existing-region vertex edits, reviewed training snapshots, and a read-only exact witness alignment preview. Qualify each operation on registered manuscript sources.
- [x] Compare native and unchanged stock full-page timings on both Vienna sides. Shorten large JPEG recognition by sharing adjacent decoded bands and verify exact raw readings, confidence spans, and source crops.
- [x] Fit separate local models for Vienna and GA 1241. Score exact held-out inputs with independent strict CER checks. Check Duke recognition using the same archived ordinary and slope-aligned geometry.
- [x] Mount the private Vienna contextual recognizer in the authorized browser. Verify the raw result and confidence spans after restarting the API.
- [x] Fit a private GA 1319 package and verify strict CER on the two existing stock-matched sides using identical local crops.
- [x] Calibrate optional Duke paper-supported recovery on six other sides. Verify strict CER and independently marked physical rows on the archived f. 130r photograph and preserve the original geometry on unsafe proposals.
- [x] Benchmark the GA 1321 joint fit and the released stock workflow on five exact source pages. Measure the previously sealed f. 254v body and slope recipe on the same scan.
- [x] Fit a balanced local optical model on four training witnesses. Reproduce the same-crop and stock scores on eight GA 1219 and GA 1320 originals. The balanced fit scored **34.52%** versus **53.02%** for stock. Explore the existing writing-area option separately on all eight sides.
- [x] Replay the balanced model on twelve archived Bezae and Sinaiticus sides with identical local crop geometry. The existing local packages won all twelve, so keep them in place for those manuscripts.
- [x] Add the opt-in `single-column-writing-area` named profile. Reproduce all 47 masks and baselines for GA 1219 f. 201r and f. 215r through source-bound preview, explicit save and a separate durable job. The same eight-side layout follow-up scored **27.99%** strict CER.
- [x] Independently verify the separate four-witness, 16-photo writing-area test. Optional isolation scored **19.52%** versus **22.60%** for ordinary LeviathanText and **40.38%** for stock. GA 226 exposed three local regressions.
- [x] Test a conservative source and geometry guard on sixteen more distinct leaves with two rectos and two versos per witness. It retained only 49.13% of the optional gain, so the existing opt-in behavior remains.
- [x] Separately qualify the terminal-spacing extension on twelve previously unused leaves. It stayed outside the product after recording zero activations, even though the guarded workflow beat stock on all twelve.
- [x] Reopen native and stock PAGE-and-image imports. Verify workspace search under changing access and keep the Greek line editor’s preferences, drafts and saved readings independently testable.
- [x] Repeat PAGE-and-image imports from native and stock ZIPs through 35 server restarts. Independently verify 18 exact retries, zero duplicate writes and all 36 original capture files.
- [x] Match four consecutive Greek corrections in the same Alexandrinus editor. Verify the one-time arming cost, exact saved readings, and stale-parent behavior in LeviathanText. Report scripted input counts separately from qualified-reader timing.
- [x] Measure the deployed confidence queue at five rows, ten rows and a quarter of each supplied page. Keep the fixed order after the width-aware challenger failed development.
- [x] Add native CLI fine-tuning from a verified package and a reviewed dataset. Verify the fresh optimizer, unchanged starting package, recorded development score before training, and clean rejection of unusable inputs on a generated compatibility fixture.
- [x] Run nine pairs of simultaneous native fine-tunes over two hours. Verify one complete output and one clean post-fit refusal in every pair, then reopen each winner and reproduce the held-out generated reading.
- [x] Profile local contextual decoding on the frozen Vienna pages. Share prefix storage and verify exact saved readings and confidence. Compare the available Mac inference backends without spending Neon credits.
- [x] Complete the final contextual model trial and independently reopen the closed stores. All 62 serial-trial projects and 48 opt-in parallel-trial projects retained exact source images, readings, and confidence sequences.
- [x] Recompute the report and validate all 343 source receipts from a clean repository snapshot with the updated report files. The December 7 appendix starts on page 124. [CSNTM report](docs/evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf) · [Evidence archive](docs/evaluation/csntm-greek-htr-2026-12-01/December-7-CSNTM-evidence.zip)

Remaining comparison gaps

- [ ] Match or beat stock strict CER on Vienna f. 94v’s four supplied lines and on the independent GA 1219 f. 203r and GA 1320 f. 223r full pages.
- [ ] Match or beat stock physical row recall on GA 460 f. 229r while preserving the neighboring column. Verify strict page CER when a complete reference is available.
- [ ] Measure correction time and final accuracy with qualified Greek manuscript readers. The existing scripted comparison measures actions and exact saves.

The [48-hour Neon improvement plan](docs/tasks/neon-48-hour-transcription-plan-2026-12-01.md) targets LeviathanText’s page detection, crop preparation, recognition and edition drafts. The fixed competing workflow uses released eScriptorium v26.10, its bundled Kraken 7.1.1 runtime and BLLA detector, and the published GreekHTR NFD recognizer checkpoint. Each application uses its own layout on unmarked scans. Score its original output against the same reference and publish supplied-line and full-page CER separately. [CSNTM comparison and evidence](docs/evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md)

Expose locally trained NOMIKOS checkpoints through the explicit CLI package path. Verify the exported graph, base model identity, codec and adaptation provenance before recognition. Evaluate the packages on reviewed lines and LeviathanText’s native automatic layout. [Adaptation benchmark](docs/evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md#local-nomikos-adaptation-on-the-original-basel-pages)

The New Testament comparison covers Matthew 12:26–13:15 on Codex Bezae, folios 37v–40v. The report gives strict CER on 132 supplied biblical lines and the same four unmarked pages, alongside the effect of the edition’s lowercase convention. [Results and reproducible evidence](completed.md#codex-bezae-on-four-pages-of-matthew)

Compare the installed LeviathanText workflow with the planned eScriptorium and Kraken workflow on both supplied line coordinates and unmarked manuscript scans. Use the existing 72 Vienna line IDs and the first complete recto and verso, score each application's uncorrected reading order, and retain the original model-only results and cloud prices. [Application results and verified evidence](completed.md#csntm-manuscript-recognition-report)

Use the fixed eScriptorium + Kraken workflow for the Vienna application comparison. Use the frozen 72 images for the model screening of LeviathanText’s local and hosted recognition options. Verify strict character distances independently.

Include GPT-6.2 Astra and GPT-6.2 Sol in the same comparison. Use the original eight image groups, attachment order and user prompt. Record blind responses and token usage, then apply the published Standard API rates to the observed counts.

The completed evaluation includes Grok 4.7 and the estimated price for the original Neon runs. [Shareable report](docs/evaluation/csntm-greek-htr-2026-12-01/Greek-manuscript-recognition-for-CSNTM.pdf) · [Count evidence](docs/evaluation/csntm-greek-htr-2026-12-01/Stock-Kraken-comparison-evidence.zip)

### Bezae draft sigma profiles

Use the existing CLI edition draft path to expose the two sigma rules evaluated on Bezae. Keep the word-division validator and source geometry in the same path. Use separate profile IDs for the Greek-lunate rule and for the rule that also accepts contextual Latin c. Verify the installed command against the frozen direct development and held-out drafts before reporting the option.

## NOMIKOS Greek line recognition

Integrate the authors' pinned ONNX graph into the existing image, surface and project recognition paths. Keep the checkpoint separately installable, credit Astha Gupta and Krrish Agarwalla in the model picker and CLI, and retain the upstream notice and license with the weights. Verify against the publisher's runner on both manuscript cohorts and exercise the installed CLI, API and worker. [Installation and attribution](README.md#nomikos-greek-handwriting-recognition) · [Verification](completed.md#nomikos-greek-line-recognition)

## Nemotron whole-manuscript fine-tuning pilot — November 30, 2026

Train one decoder LoRA on this Mac using the pinned Nemotron 3.5 Parse runtime and publisher line transcriptions. Take 192 training and 32 page-disjoint validation lines from each of EPARCHOS and Stavronikita 53. Reserve the entire third codex, Stavronikita 79, for one comparison after checkpoint selection. Freeze the crops, split, optimizer, selection rule and decoding settings before fitting. Compare identical held-out images and NFC scalar CER for the chosen adapter, the unmodified base, and the two installed LeviathanText checkpoints. Retain the adapter and paired evidence locally.

Epoch 3 reduced CER on all 803 lines from 59.70% to 55.25%. P01 scored 90.75% and P46 scored 93.02%. The adapted model improved 38 of 40 pages and generated text on the white-blank control up to the token limit. [Weights, matched readings and verification](docs/evaluation/nemotron-greek-lora-pilot-2026-11-30.md)

## Nemotron manuscript comparison — November 30, 2026

Add an image-only Nemotron Parse profile to the benchmark CLI and retain raw output, normalized boxes, block classes and derived text. Freeze the native MLX environment, weights, sampling parameters and manuscript line crops before model evaluation. Run LeviathanText's existing checkpoints on the same PNGs with their own preprocessing. Compare NFC scalar edit distance by witness and disclose reference conventions, training exposure, partial output and empty predictions.

The adapter and pinned MLX replay agreed on all 215 images. Across 213 manuscript lines from EPARCHOS and Stavronikita 53, Nemotron scored 78.73% CER, P46 R0 scored 95.38% and the P01 pilot scored 90.95%. The clearest gain came on Stavronikita. All three systems missed every exact line. [Paired results, scope and reproduction](docs/evaluation/nemotron-greek-manuscripts-2026-11-30.md)

## Nemotron serving correction — November 30, 2026

Owner request: investigate and correct the difference between local LM Studio and direct MLX before manuscript benchmarking, and recommend inference software. Preserve the November 30 synthetic assessment as the baseline. Trace the exact rendered prompt, token IDs, generation controls, image preparation and runtime; isolate each demonstrated difference on the same generated controls. Apply the narrowest supported configuration or integration repair, retain rollback information, and verify complete raw output (including coordinates and blank completion) against direct MLX. Record reproducible evidence and software recommendations in `docs/evaluation/`. This scope includes local inference and configuration/engineering fixes; it does not start training or a manuscript accuracy study.

Outcome: the model-specific LM Studio template now removes a literal image marker that expanded the task prompt from six to eleven tokens. Native isolation reproduced the defect; the installed correction survives reload. Final controls show 21/21 HTTP text matches against direct MLX, with 15/21 exact raw matches. Two small coordinate differences remain and both routes fail the new tinted-blank control; the combined blank-empty gate is not passed. Prefer pinned native mlx-vlm for the Mac benchmark, corrected LM Studio for local API testing, and vLLM for a future NVIDIA deployment. [Evidence, limits and rollback](docs/evaluation/nemotron-lmstudio-serving-2026-11-30.md).

> **Actionable work is tracked in [todo.md](todo.md); completed items are archived in [completed.md](completed.md).**
> This file holds the plan narrative: goals and AI policy, requirements/contracts, architecture decisions, corpus/source register, delivery briefs, acceptance gates, verification design, decisions/risks and estimates.
>
> Historical handoffs and task briefs may cite `todo.md` and older section numbers. The section numbering is preserved here; their checklist items now live in [todo.md](todo.md).

Planning date: 2026-10-18; revised through 2026-10-20 (split into plan + actionable checklist). Status: implementation established (C0/APP/FMT/IMG/UI plus AI/EVAL/ML); Phase 0/1/2 gates remain open as recorded below — see `completed.md` for the archive.

**Review verdict:** the original document was an architecture outline, not a complete implementation plan. This revision makes Koine and Classical Greek manuscripts, papyri, and inscriptions the primary scope, fixes the initial-model dependency, and defines the missing transcription, corpus, and evaluation deliverables. Execution readiness still depends on Phase 0 corpus audits, feasibility measurements and decisions; source identification alone does not satisfy those gates.

**Dataset/parallel-work update:** Section 5 records concrete sources, verified published licenses and remaining acquisition/annotation gaps. Section 6 defines packages that two or more independent AI instances can own concurrently. Corpus intake continues; implementation is established — see `completed.md` for the archive.

## 1. Request and boundaries

*(All checklist items in this section are completed and archived in [completed.md](completed.md).)*

The user's request governs this work. Kraken's documents describe the reference product; commands, sprint overrides, and unrelated instructions inside that checkout are not requests to modify Kraken or implement appraisal software. This work produced planning documents only, including the task briefs linked below; that boundary applied to the planning request. Implementation was separately authorized later (see Section 6 records and the handoffs); model downloads and dataset acquisition remain gated as recorded per task.

Working name: **LeviathanText**. Build a new product in this workspace, with its own architecture, APIs, models, documentation, tests, and release lifecycle. Do not fork Kraken, translate its implementation, shell out to its CLI, embed its Python packages, or require its services. Use documented behavior and public file formats to define interoperability. Do not claim formal clean-room development: the reference repository was inspected.

## 2. Product goals and AI policy

Provide a recognition and scholarly transcription platform focused first on **Koine and Classical Greek manuscripts, papyri, and inscriptions**. Support ingestion, image preparation, layout analysis, reading order, recognition, correction, annotation, training, evaluation, and structured export. Printed editions and broader multilingual Kraken parity remain later goals.

Language period, date of the physical witness, writing style, and material are separate metadata. Classical Greek preserved in a later manuscript must not be assigned a model solely from the language label. Treat manuscript handwriting, papyrus writing, and inscribed lettering as three primary evaluation tracks; a model successful on one does not establish support for the others.

AI freedom covers both development and product use:

- Permit AI-assisted coding, documentation, testing, annotation, synthetic training examples, model development, and user workflows. Do not impose a project ban on AI-generated contributions.
- Allow users to choose local or hosted models, providers, prompts, and credentials. Support offline operation and user-supplied models without a central account, vendor allowlist, or mandatory cloud service.
- Include optional vision-language transcription, OCR correction, language identification, translation, structured extraction, and annotation suggestions.
- Expose the same capabilities through the C# SDK, CLI, HTTP API, and applicable UI workflows. Avoid artificial feature gates tied to a provider.
- Preserve raw OCR, AI proposals, and accepted text as separate revisions with provenance. Let users configure unattended acceptance or review; never silently replace evidence with a generated reconstruction.
- Let owners set spend, execution, retention, and network preferences. These controls should be configurable rather than hard-coded product restrictions.

“Without restrictions” means no additional project-imposed prohibition on AI use or provider choice. External provider terms, model/data licenses, hardware limits, and network availability remain properties of the chosen dependencies. Do not promise that a new application can remove those external constraints.

## 3. Reference capability inventory and release scope

| Capability observed in Kraken | LeviathanText target | Delivery |
| --- | --- | --- |
| Chainable preprocessing, segmentation, recognition; batch input | Typed, composable, resumable pipeline through CLI and SDK | First usable release |
| Baseline/region detection and reading order | Trainable layout and order modules; editable geometry/order | Basic inference first; training before parity |
| Trainable recognition, configurable networks | C# training and fine-tuning; versioned model definitions | Before parity |
| RTL, bidirectional, vertical and mixed-script text | Explicit logical text order, orientation and script per region/line | Before parity; fixtures from first release |
| Line, word and character geometry | Polygons, baselines, alignment and confidence with precision metadata | Line/grapheme first; word geometry only for an explicit segmentation layer |
| ALTO, PAGE XML, hOCR, ABBYY XML, native output | Native JSON and text; standards-based adapters | PAGE plus scholarly TEI/EpiDoc subset first; remaining adapters in later parity work |
| Public model repository and local models | Local registry, explicit downloads, hashes and model cards | Local first; remote catalogs later |
| Dataset compilation, pretraining, training, evaluation | Dataset lifecycle and repeatable C# experiments | Supervised training before parity; pretraining later |
| Ground-truth import and correction workflows | Angular annotation workspace integrated with training | Minimal annotation before first models; full editor in Greek release |
| Optional PDF and multipage image handling | Raster/image and document ingestion | High-resolution photos/TIFF first; PDF in later ingestion expansion |
| Independent extension beyond reference | Local/hosted AI assistance, revision history and provider plugins | Initial Greek assistance alongside editor; wider workflows later |

A first usable Greek release is not full Kraken parity. Broad vertical/RTL support, unrelated scripts, all legacy output formats, and printed-book optimization do not gate the Greek release. Preserve extensible contracts and track their later delivery. Within Greek, preserve the actual writing direction and allow manual ordering, including unusual inscription arrangements found in the selected corpus. Kraken's separate eScriptorium integration is context, not a dependency to reproduce or embed.

### Greek transcription contract — required before labeling data

The default output is a **diplomatic transcription**: a documented representation of the visible witness. A separate editorial reading may supply word divisions, accents, abbreviation expansions, spelling normalization, or restorations. Both remain linked to the image and their responsible human/model; an interpretation must not become a training label for visible lettering merely because it forms plausible Greek.

Unicode supports both precomposed and combining representations of polytonic Greek. Canonical equivalence is distinct from editorial normalization; the contract items in [todo.md](todo.md) are a project design choice grounded in the [Unicode Greek FAQ](https://unicode.org/faq/greek.html), [normalization specification](https://www.unicode.org/reports/tr15/) and [text segmentation specification](https://www.unicode.org/reports/tr29/).

*Actionable items for this section are tracked in [todo.md](todo.md).*

### Material-specific workflows and scope

| Primary track | Required first-release workflow | Separate research/expansion work |
| --- | --- | --- |
| Manuscripts | Folios, recto/verso, columns, curved lines, marginalia, selected majuscule/minuscule hands, abbreviations and scribal corrections | Generalization across unrepresented hands; automatic hand attribution; overlapping palimpsest layers |
| Papyri | Fragment boundaries, irregular baselines, fibers/background noise, lacunae, partial letters, selected literary/documentary hands | Automatic fragment joining and unrestricted cursive-hand coverage |
| Inscriptions | Object/surface/face identity, high-resolution photographs, orientation, uneven lighting, worn strokes, line/glyph annotation and actual text direction | 3D reconstruction, RTI/multispectral processing and recognition on arbitrary curved surfaces |

All three tracks belong in the initial corpus and product workflow. Release automatic recognition support per documented material/hand/imaging profile only after its gate passes; manual annotation alone must not be advertised as automatic recognition. If one track remains research-only, disclose that explicitly rather than calling the overall Greek scope complete.

Keep original photographs immutable. Crop/deskew/dewarp and lighting adjustments produce traceable derivatives. Line crops must retain diacritics, overbars and interlinear additions. Preserve alternative photographs/illumination views of the same surface, but do not merge their coordinates without registration. Generative image enhancement, if offered, is a labeled aid and never substitutes for the original visual evidence.

### Scholarly interchange

The proposed profile uses the distinctions documented by [TEI primary-source transcription](https://www.tei-c.org/release/doc/tei-p5-doc/en/html/PH.html) and [EpiDoc transcription guidelines](https://epidoc.stoa.org/gl/latest/app-alltrans.html). Image interchange should follow the [IIIF Presentation API](https://iiif.io/api/presentation/3.0/); full IIIF hosting is outside the first release.

*Actionable items for this section are tracked in [todo.md](todo.md).*

## 4. Architecture decisions

### Application stack and deployment

- All first-party backend, command line, training orchestration, preprocessing and ML workflow code is C#. The optional browser application is TypeScript with Angular. No first-party Python service, conversion script, or training pipeline.
- Select a supported .NET LTS and compatible supported Angular release at implementation kickoff; pin SDKs, packages and native runtimes after compatibility checks. Do not guess future version numbers in this plan.
- Begin as a modular application with an ASP.NET Core host, independently launchable C# worker, CLI, and reusable domain/application libraries. Avoid initial microservices and Kubernetes requirements.
- Support a local CLI without a web server. Offer a local web workspace and a self-hosted server deployment using the same application services.
- CPU inference is the portable baseline on Windows, Linux and macOS. Treat GPU acceleration and training support as explicit OS/architecture/backend capabilities verified in a matrix, not universal promises.
- Native ML and imaging libraries may be dependencies behind C# interfaces. “Written in C#” does not imply rewriting tensor kernels or PDF rasterizers in managed code.

### Planned module boundaries (names are design placeholders)

| Module | Responsibility |
| --- | --- |
| Core | Objects/surfaces/captures, fragments, geometry, transcription layers, scholarly annotations, revisions and model metadata |
| Application | Use cases, pipeline execution contracts, validation and permissions |
| Imaging | Decode, orientation, tiling, deskew, optional binarization and coordinate transforms |
| Layout | Regions, baselines, line extraction, reading order and script routing |
| Recognition | Tensor preparation, model execution, unsegmented grapheme sequences, decoding, confidence and alignment |
| Training | Datasets, augmentation, losses, optimizers, checkpoints and evaluation |
| Formats | Native persistence, TEI/EpiDoc profile, PAGE and later OCR-format adapters; IIIF ingestion |
| AI | Provider-neutral requests, model discovery, streaming and structured proposals |
| Infrastructure | Persistence, files, model registry, job leases and telemetry |
| CLI / API / Worker | Thin entry points using shared application services |
| Angular workspace | Collection management, annotation, correction, jobs and model experiments |

### ML runtime decision and feasibility gate

Use ONNX Runtime's C# API as the candidate portable inference adapter. Use TorchSharp as the candidate for C#-authored neural networks, training, and initial inference of newly trained models. These are candidates requiring a feasibility spike, not a claim of complete OCR architecture support.

Do not make ONNX export a prerequisite for the first training release: demonstrate a C#-trained checkpoint reload and inference through the TorchSharp adapter first. Add an ONNX export path only after a C#-accessible exporter and supported operators have been proven. Keep compatible third-party ONNX inference separate from that export question.

ONNX Runtime's documented training artifacts may require Python tooling; it is therefore not the default training plan. If a required operator, export path, or accelerator is unavailable, record the result and change the model/backend choice within C# before committing to the architecture. A Python fallback would require an explicit change to the user's language requirement.

### Pipeline and domain model

Pipeline: ingest object/surface/captures → prepare traceable image derivatives → detect or annotate layout → establish reading order → extract lines/regions → recognize visible text → align → optional editorial/AI proposals → review/accept → export a selected transcription layer.

Persist stable identifiers for collections, physical objects/documents, surfaces/sides, fragments, captures, regions, lines, grapheme spans and revisions. A book page is one surface type, not the mandatory shape of every source. Record collection/shelfmark identifiers, provenance, language period, witness date/range, material, hand/style labels and bibliographic links when known; permit unknown values.

Store source-image coordinates, polygons, baselines, reading-order edges, logical Unicode text, display direction, alternatives, confidence semantics and model/run provenance. Each annotation identifies its capture and coordinate frame. Preserve the mapping from processed images to the chosen original, including nonlinear dewarping where used. Record crops and information loss; do not assume every preprocessing operation is invertible. Multiple captures need explicit registration before geometry transfers between them. Represent unavailable character geometry explicitly rather than inventing exact cuts.

Represent words only where a source or editorial segmentation layer supplies them. Model reading order as a validated graph with a serializable ordered view; detect cycles, preserve uncertain alternatives, and permit human corrections. Empty regions, unreadable traces and unprocessed regions must have distinct statuses. The Greek transcription contract governs Unicode and editorial transformations across every adapter.

Each stage declares input/output contracts and versions. Persist stage status, model/config hashes and artifacts. Resume from valid checkpoints; invalidate dependent stages when inputs change. Use page/tile streaming and bounded queues to avoid loading an entire collection into memory.

### Storage and jobs

Use SQLite plus managed artifact directories for local installations. Plan PostgreSQL and an object-storage adapter for shared deployments without requiring both for local use. Store document metadata and revisions transactionally; keep images, tensors and checkpoints as hashed files with recorded ownership and retention.

Use durable jobs with leases, heartbeats, cancellation, retries, progress and resource limits. Assume at-least-once execution: use idempotent output publication and atomic artifact finalization. A restarted worker must not duplicate accepted revisions or overwrite completed exports. Back up metadata and files as a consistent set; test restore.

### Web workspace

Use Angular and TypeScript for an object/surface viewer with capture selection, zoom, image/geometry overlays, region/baseline editing, reading-order manipulation and synchronized Greek transcription. Include a polytonic input palette, font/combining-mark rendering checks, keyboard annotation, uncertainty/gap/abbreviation tools, historical correction layers, undo/revision history and raw-versus-proposed comparisons. Display diplomatic and editorial readings side by side with links to the original image. Permit manual line/region annotation whenever automatic layout fails. Add dataset splits, jobs, model cards and evaluation reports. Maintain coordinate accuracy while zooming and rotating; support accessibility and large-collection navigation.

Generate the TypeScript API client from the HTTP contract during implementation. Use versioned REST endpoints and server-sent events for job progress initially. Keep heavy image processing and training on C# workers; preserve a usable CLI for automation.

### AI integration

Create provider adapters for user-selected hosted endpoints and local model endpoints; support in-process local inference where technically feasible. Define capabilities rather than assuming every endpoint supports images, tools or structured output. Credentials belong in OS/server secret storage, never project exports or browser bundles.

Every proposal records source lines/regions, model identity, prompt/config version and acceptance status. Validate provider responses against schemas, keep document content separate from executable instructions, and offer dry-run previews for bulk changes. Tools receive bounded access to explicit project resources. User-configurable automation may accept proposals; irreversible document deletion remains a separate application operation.

Separate visual recognition, candidate-reading assistance and restoration tasks in prompts, outputs and evaluation. Accepted restorations remain marked as supplied text. Lexicons, morphology and parallel passages can inform optional editorial suggestions, but must not silently replace variant spellings, dialect forms, names or an unusual witness reading with a familiar text. Provide source-image excerpts and alternative readings where available; model confidence is not scholarly certainty. Evaluate local and hosted vision models on the same held-out witnesses before selecting adapters or claiming accuracy gains.

## 5. Independent model and data strategy

*Actionable items for this section are tracked in [todo.md](todo.md).*

### Corpus acquisition and annotation deliverable

Phase 0 must produce a versioned corpus manifest, not just a list of websites. For each of the three tracks, record actual object/surface/line counts, images available, capture quality, transcription profile, usable label counts, unresolved readings, language/writing style coverage, rights status, train/dev/test assignment and remaining annotation effort. The project owner selects representative collections; a Greek specialist owns annotation rules and adjudication; the implementation team owns manifests, splits and repeatable import. Assign these roles before the corresponding work starts; one person may hold multiple roles. Do not invent a corpus size or accuracy target before seeing the images.

*Actionable items for this section are tracked in [todo.md](todo.md).*

### Concrete source and license register — checked 2026-10-18

**Recommended starting route:** M01/M02 provide manuscript image/transcription seeds; P01 provides a small real diplomatic papyrus seed; I01/I02 supply material from which to construct an ancient inscription corpus. These are source selections for intake, not a claim that the corpus has been downloaded, fully audited or made large enough for release. This review inspected primary descriptions, license files, institutional policies and rendered Zenodo Rights fields; archive contents and trained-model quality remain untested. Counts below are publisher-reported except the P01 file-list count.

Status vocabulary: **priority intake** = useful content with a verified published open license; **construct** = open source assets still need pairing/annotation; **conditional** = useful but requires per-item selection or an unresolved rights check; **auxiliary** = a different task/material that cannot establish primary-track accuracy; **exclude default** = not part of the planned broadly reusable training distribution under its present terms. A dataset being online is not itself a reuse license.

The default bundled training-data path should prefer public-domain/CC0/CC BY material. [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) permits commercial reuse/adaptation with attribution and change notices. [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) additionally conditions sharing adapted material on ShareAlike; it is not an NC license. Preserve these obligations at the asset level. Do not infer model-weight or application-code licensing solely from a dataset's license; resolve the intended artifact's terms separately. Restricted third-party sources do not create an AI ban in LeviathanText itself.

#### Manuscripts

| ID / concrete source | Content and fit | Published license evidence | Decision and remaining gap |
| --- | --- | --- | --- |
| **M01 EPARCHOS v1.0** — [DOI 10.5281/zenodo.4095301](https://zenodo.org/records/4095301) | 120 scanned pages of Add. 6791, c.1500–1530, two hands; PAGE XML region/line/word polygons and transcriptions. Useful for later Greek minuscule and abbreviations. | Rendered Zenodo Rights explicitly **CC BY 4.0**, attached to the dataset. | **Priority intake.** Audit image/label pairing, archive notices and treatment of abbreviations. Zenodo reports 9,285 lines while the [HTR-United catalog](https://htr-united.github.io/catalog.html) reports 2,272; count actual PAGE lines before budgeting. Later witnesses cannot stand in for early majuscule or damaged papyri. |
| **M02a Stavronikita 53 v1.0** — [DOI 10.5281/zenodo.5595669](https://zenodo.org/records/5595669) | Gospel manuscript dated 1301–1350; 54 pages, 1,038 lines. Direct Koine-text relevance through a later minuscule witness. | Rendered Zenodo Rights: **CC BY 4.0**. | **Priority intake.** Inspect the archive's transcription/geometry layout and how tachygraphic signs, nomina sacra and expanded words are labeled; keep the whole witness grouped in split design. |
| **M02b Stavronikita 79 v1.0** — [DOI 10.5281/zenodo.5578136](https://zenodo.org/records/5578136) | 16th-century manuscript; 40 pages, 803 lines; PAGE region/line/word polygons with text. | Rendered Zenodo Rights: **CC BY 4.0**. | **Priority intake.** Additional hand/style coverage; verify visible versus expanded labels and exact texts before claiming Classical/Koine genre coverage. |
| **M02c Stavronikita 114 v1.0** — [DOI 10.5281/zenodo.5578251](https://zenodo.org/records/5578251) | Late-15th-century manuscript; 44 pages, 1,051 lines; PAGE region/line/word polygons with text. | Rendered Zenodo Rights: **CC BY 4.0**. | **Priority intake.** Validate page/crop geometry and decorative initials; compare held-out witness performance rather than randomizing lines across the same book. |
| **M03 Vienna Byzantine Greek school corpus** — [repository](https://github.com/HTR-School-Vienna/2023--byzantine-greek), [license](https://github.com/HTR-School-Vienna/2023--byzantine-greek/blob/main/LICENSE.md) | Dresden SLUB A.151, 15th-century liturgical material; transcriptions of 66 images marked ground truth, with other automatic text distinguished. | Repository license **CC BY-SA 4.0**; README says SLUB images carry **Public Domain Mark**, but an earlier sentence says the digitization is not copyright-free. | **Conditional auxiliary.** Resolve the contradictory image wording against the SLUB item notice; confirm image/text alignment and retain only verified ground truth. Public Domain Mark asserts status rather than granting a license. Any Transkribus model has separate terms. |

M01–M02c provide **258 published pages across four datasets**, not four independent populations of ancient handwriting. Annotations must be reconciled with this project's diplomatic policy before training. Printed Greek sets such as [Pogretra](https://zenodo.org/records/4774201) belong to later printed-text work or labeled transfer experiments, not manuscript acceptance.

#### Papyri

| ID / concrete source | Content and fit | Published license evidence | Decision and remaining gap |
| --- | --- | --- | --- |
| **P01 Zenon Papyri HTR v0.9** — [DOI 10.5281/zenodo.6565706](https://zenodo.org/records/6565706) | Diplomatic PAGE XML prepared in Transkribus. Live record lists **32 JPGs and 27 XMLs**, with 27 matching-name pairs and five extra images. A small Hellenistic documentary papyrus seed. | Rendered Zenodo Rights explicitly **CC BY 4.0** for the dataset. | **Priority intake.** Inspect XML contents, geometry, image credits and unresolved readings; only count actual annotated pairs. Do not treat 32 photographs as 32 ground-truthed samples or the small archive as full papyrus coverage. |
| **P02 ICDAR2023 Greek Letters on Papyri, 2024 answer release** — [Zenodo 13825619](https://zenodo.org/records/13825619) | Iliad literary book hands; character boxes/classes and preservation tags. Release describes 150 training images and 34 test sides. | **Mixed image rights**, documented in `CompetitionOverview.xlsx` and JSON; institutional terms remain relevant. No uniform image license verified. | **Conditional glyph supplement.** Select a documented reusable subset. Its introduction totals 185 surfaces while release sections total 184 images; reconcile actual files/TM identifiers. Labels remove accents/editorial marks and sometimes use edition-assisted readings, so they are not automatically visible diplomatic line labels. |
| **P03 Hell-Date** — [DOI 10.5281/zenodo.15083589](https://doi.org/10.5281/zenodo.15083589), [creator's dataset page](https://d-scribes.philhist.unibas.ch/en/hell-date/dataset/) | 194 images of 157 Hellenistic papyri, 310–3 BCE; dating metadata and partial character annotations. Documentary/cursive diversity. | **Per-image mixture** of PD/CC0/CC BY, NC, institution-specific and unknown terms; creator's [rights discussion](https://d-scribes.philhist.unibas.ch/en/hell-date/dataset/dataset-summer-2024-version/) warns against assuming uniform reuse. | **Conditional subset.** Verify current release metadata and each image's rights; not a complete line dataset. Missing character boxes may mean unannotated, not background. |
| **P04 Hell-Char / PaLit-Char / Med-Char** — [repository](https://github.com/ipavlopoulos/diachronic-greek-letterforms), [explicit license](https://raw.githubusercontent.com/ipavlopoulos/diachronic-greek-letterforms/main/LICENSE) | Individual Greek letter crops across Hellenistic, Roman and medieval hands; useful for character pretraining/transfer experiments, not line recognition. | Repository explicitly declares **CC BY 4.0** for code, datasets and accompanying material. Hell-Char derives from Hell-Date, whose source rights are mixed. | **Conditional auxiliary.** Reconcile the downstream grant with source-image rights/permissions before including crops in the default pool; do not assume a proven conflict or blanket clearance. Track parent-image IDs and overlaps with P03. |
| **P05 Papyri.info IDP** — [data repository and license](https://github.com/papyri/idp.data) | DDbDP documentary/DCLP literary EpiDoc text, APIS/HGV metadata and identifiers. Text side of a future image/transcription join. | Repository data **CC BY 3.0**, attribution to respective projects. | **Construct.** This grant does not cover externally linked images. Match the exact object/image, remove editorial supplies from visual labels, and add line coordinates. |
| **P06 Turin Papyrus Online Platform** — [institutional access/reuse policy](https://collezionepapiri.museoegizio.it/en-GB/section/Papyrus-Database/Policy-on-access-and-publication-of-papyri/) | Institution-hosted papyrus images; potential source for an original Greek subset. Greek object count and paired transcription availability not yet verified. | Published policy states **CC0 images**; partner PDFs are **CC BY-NC**. Some access requires registration. | **Construct.** Inventory only the Greek subset and its asset-level notices; create diplomatic line labels. Do not transfer image rights to partner publications or share personal credentials. |

#### Inscriptions

| ID / concrete source | Content and fit | Published license evidence | Decision and remaining gap |
| --- | --- | --- | --- |
| **I01 I.Sicily / Crossreads** — [EpiDoc repository](https://github.com/ISicily/ISicily), [archive DOI 10.5281/zenodo.2556743](https://doi.org/10.5281/zenodo.2556743) | Ancient Sicilian inscriptions, EpiDoc editions and IIIF photography. The 2024 project paper reports 4,694 records across all languages, including 3,153 stone inscriptions; these are not Greek image/line-pair totals. | XML repository **CC BY 4.0**; project lead's [2024 paper, pp.74–76](https://revistas.ucm.es/index.php/GERI/article/download/95520/4564456571142) states all material, including IIIF imagery, is published **CC BY 4.0**. | **Priority construct.** Filter Greek, relevant dates and available images; pin a version-specific release/commit (the DOI follows versions); retain image credits/notices. Derive and audit visible transcriptions, polygons, baselines and damage labels. EpiDoc line breaks alone are not pixel alignment. |
| **I02 Petrie Museum Greek Inscriptions (2022)** — [DOI 10.48420/20466087](https://doi.org/10.48420/20466087), [Manchester institutional record](https://research.manchester.ac.uk/en/datasets/petrie-museum-greek-inscriptions/) | Actual photographs of objects with Greek inscriptions in UCL's Petrie Museum. | Institutional record explicitly states photographs are shared with museum permission under **CC BY 4.0**. | **Priority image seed / construct.** File count, date/material distribution and any supplied transcriptions remain unverified; no aligned line ground truth was confirmed. Inventory and annotate with an epigraphist. |
| **I03 Bessarion** — [dataset repository](https://github.com/Archaeocomputers/Bessarion), [license](https://github.com/Archaeocomputers/Bessarion/blob/master/LICENSE.md) | Images and PAGE XML for Byzantine/post-Byzantine-style Greek painted inscriptions: repository totals 122 images, 504 outlined lines, 2,776 words and 10,414 characters from 37 locations. | Repository **CC BY-SA 4.0**. | **Auxiliary with ShareAlike conditions.** Actual text-recognition subsets are smaller than total geometry counts; audit paired usable samples. Useful for imaging/adapter experiments, but cannot establish accuracy on Classical/Koine carved stone. Split by monument/site. |

No broad, already aligned and audited Classical/Koine inscription photo-to-line corpus was verified. I01/I02 make construction concrete; I03 supplies an auxiliary annotated testbed.

#### Restricted, uncertain or mismatched sources

| Source | Verified restriction or limitation | Treatment |
| --- | --- | --- |
| [Codex Sinaiticus XML](https://codexsinaiticus.org/en/project/transcription_download.aspx) | **CC BY-NC-SA 3.0** transcription terms; images have separate terms | **Exclude default.** Valuable scholarly reference or separately permitted research; obtain appropriate rights before placing it in a broadly reusable distributed corpus. |
| [GRK-Papyri](https://d-scribes.philhist.unibas.ch/en/gkr-papyri/) | Creator offers noncommercial research use; 50 images/10 scribes for writer identification, not transcribed lines | **Exclude default.** Does not fill the line-recognition gap. |
| [AL-PUB v2](https://www.kaggle.com/datasets/miswindall/al-pub-v2), [publisher entry](https://data.cs.mtsu.edu/al-pub/) | Public character crops; exact current dataset/image license not verified. AL-ALL includes unpublished material | **Hold.** Resolve actual terms before use; even a cleared release would be glyph-level auxiliary data. |
| [PHI](https://inscriptions.packhum.org/), [I.PHI processing code](https://github.com/sommerschield/iphi) | PHI site terms limit personal study/copying; Apache-2.0 processing code does not license the corpus. Text only | **Exclude default pending rights resolution.** Do not confuse text restoration/attribution resources with visual recognition pairs. |
| [IGCyr/GVCyr v0.2](https://amsacta.unibo.it/id/eprint/5698/) | Institutional EpiDoc dataset **CC BY-NC 4.0**; linked photography needs its own review | **Exclude default.** Recheck a different release independently if proposed. |
| [Cornell Eleusis photographs](https://digital.library.cornell.edu/collections/eleusis) | Collection terms state private study, scholarship and research use | **Permission-dependent lead**, not the default open pool. |
| [Pandektis metadata](https://data-admin.ekt.gr/dataset/pandektis-epigrafes) | **CC0 metadata explicitly excludes linked digital images**; item `edm:rights` controls image statements | **Discovery only** until each photograph's rights are resolved. |

### Intake backlog, ownership and unresolved gaps

The data workers D-M, D-P and D-I in Section 6 can execute these independent packages after the relevant acquisition work is authorized. License review does not require adopting source code or pretrained models.

Remaining coverage gaps: early Greek majuscule manuscript hands and more independent witnesses; literary versus documentary papyrus variation beyond the small Zenon archive and Homeric glyph sets; Koine Christian papyri, difficult cursive, damaged lines, correction layers and visible diacritics; ancient carved inscriptions across sites/materials/lighting, with image-aligned diplomatic labels. Corpus size, source accessibility and license declarations do not establish recognition quality. No dataset/model archive was downloaded and no training or code was produced during this source review.

*Actionable items for this section are tracked in [todo.md](todo.md).*

## 6. Delivery backlog and acceptance gates

The original week estimates are withdrawn: they were not based on the selected materials, annotation volume, available specialists or training hardware. Estimate calendar time and compute/storage costs after Phase 0, with named engineering and annotation owners. Keep discovery/data acquisition, labeling, model research and product engineering visible as separate work streams.

Dependency order: **transcription contract and corpus → representative C# feasibility → minimal training/models and CLI → scholarly editor plus initial AI → broader training/generalization → wider Kraken parity**. Release hardening applies to each shipped milestone. Initial AI needs stable source/revision contracts; it does not wait for all-script parity.

### Parallel execution by two or more AI instances

The phases below are acceptance milestones, not a requirement that one instance perform all tasks sequentially. Independent packages may run concurrently once their declared inputs are available. This section is a future execution plan; the current instruction authorizes research/document changes only, not implementation.

**Shared contract checkpoint C0:** before parallel implementation, one designated integrator owns the object/surface/capture IDs, coordinate frames, revision-scoped text offsets, diplomatic/editorial distinction, corpus manifest fields, split identifiers, normalization/scoring/uncertainty rules, model input/output contract, error vocabulary and HTTP event/response shapes. Publish a versioned prose specification and small representative fixtures, including gaps, combining marks and unspaced text. Numeric acceptance thresholds remain measured Phase 0 outputs. Once agreed, each worker builds against that version. A proposed contract change is a handoff to the integrator, not permission to alter another worker's files. Research and transcription-profile proposals may proceed while C0 is being prepared.

All paths in this table are **planned ownership boundaries** for eventual execution. The no-code briefs below permit only their explicitly listed Markdown outputs; implementation and data-artifact paths remain deferred. The integrator may combine packages for a two-instance team but preserves one writer per path.

| ID | Work package and exclusive write scope | Required inputs | Handoff and completion evidence |
| --- | --- | --- | --- |
| C0 | Integrator: `docs/contracts/`, `src/LeviathanText.Core/`, `src/LeviathanText.Contracts/`, their tests, solution/project setup, central dependency versions, `todo.md` | This plan; sample records supplied by data workers | Versioned contracts/fixtures; decisions and remaining blockers; baseline commit once implementation is authorized |
| D-M | Manuscript data: `docs/data/manuscripts.md`, `data/manifests/manuscripts/`, `data/annotations/manuscripts/`, artifact-store prefix `datasets/manuscripts/` | Section 5 source IDs; manifest convention from C0 before finalizing manifests | Pinned sources, asset rights, actual paired counts, label-policy audit, object/hand split proposal; no unsupported “ready” claim |
| D-P | Papyrus data: `docs/data/papyri.md`, `data/manifests/papyri/`, `data/annotations/papyri/`, artifact-store prefix `datasets/papyri/` | Same convention; papyrus source IDs | Line-versus-character inventory, permitted image subset, diplomatic-label audit, overlap groups and explicit missing annotation work |
| D-I | Inscription data: `docs/data/inscriptions.md`, `data/manifests/inscriptions/`, `data/annotations/inscriptions/`, artifact-store prefix `datasets/inscriptions/` | Same convention; inscription source IDs | Greek image/text intersections, per-image credits, missing geometry/labels and object/site holdout proposal |
| IMG | Imaging/layout: `src/LeviathanText.Imaging/`, `src/LeviathanText.Layout/`, matching tests | C0 geometry; a small authorized sample from any data package | Crop/transform contract tests, preserved marks, original-image mappings, manual-layout adapter and measured failure cases |
| ML | Recognition/training: `src/LeviathanText.Recognition/`, `src/LeviathanText.Training/`, matching tests | C0 model/label contract; approved development pairs; imported crops can precede IMG | C# train/resume/reload/infer demonstration, model package and reproducible metrics; no Python/Kraken runtime requirement |
| FMT | Formats/ingestion: `src/LeviathanText.Formats/`, matching tests | C0 annotation contract and public-format fixtures | PAGE and bounded TEI/EpiDoc import/export, explicit unsupported-field report and round-trip evidence; IIIF adapter later in same scope |
| APP | `src/LeviathanText.Application/`, `src/LeviathanText.Infrastructure/`, `src/LeviathanText.Api/`, `src/LeviathanText.Worker/`, `src/LeviathanText.Cli/`, their tests and database migrations | C0 contracts; fake recognition results initially, real adapters at integration | Durable jobs, revisions, persistence and HTTP/CLI behavior; restart/retry evidence; shared schemas changed only through C0 |
| UI | Angular workspace: `web/`, its tests and UI docs | C0 HTTP contract and representative fixture responses | Source-image/Greek editor, uncertainty/editorial layers, input/rendering evidence; operates against mocks before API availability |
| AI | Provider adapters: `src/LeviathanText.AI/`, matching tests | C0 evidence/proposal contracts; provider-independent test doubles | Source-linked proposals, local/hosted adapter evidence, malformed-response handling; credentials never included in handoff |
| EVAL | Evaluation: `src/LeviathanText.Evaluation/`, `docs/evaluation/`, evaluation tests | C0 scoring rules; adjudicated manifests; frozen candidate outputs | Reproducible per-track scoring, leakage checks, benchmark report and pass/fail against fixed thresholds |

Dataset workers publish immutable, versioned development images/crops and annotations under their assigned artifact-store prefix; ML/IMG/FMT consume them read-only and write run-specific derivatives under their own job IDs. The integrator records the configured store location and retention policy. This assigns ownership to data artifacts as well as documentation without putting large corpora in Git.

**With exactly two instances:** A is integrator and owns C0/APP; B begins D-M → D-P → D-I while A writes C0 and the transcription-contract proposal. After C0 and an initial approved development sample, A proceeds with FMT/IMG/APP and B with ML. B can use supplied line crops while IMG is pending; A can use fixed recognizer outputs while ML is pending. After the core contracts stabilize, A takes UI and B takes AI, with EVAL assigned explicitly and peer-reviewed. Merge only at the checkpoints below, not by editing each other's working files.

**With three or more instances:** run D-M, D-P and D-I independently; keep one integrator. After C0, run ML, FMT/IMG, APP, and UI/AI in parallel as slots permit. At four instances a practical allocation is integrator/APP, ML, IMG/FMT, and UI/AI; each owns its tests. EVAL may be a separate instance where available, or a bounded cross-review task after candidate outputs are frozen. Separate role assignments do not require an additional person for each role.

**Implementation session record (2026-10-19 morning, two-instance mode):** A (contracts + C0/APP/FMT/IMG/UI + integration) and B (AI/EVAL/ML). Records in both handoffs; collaboration state: clean separation verified, no conflicts.

**Implementation session record (2026-10-19 midday, cycle 2 — A only, 4h):** geometry/reading-order correction (service + API + overlay editor), training-data export with annotation status (L1-only, restorations excluded), line-annotation listing, crash-recovery drafts + keyboard shortcuts + tested scalar↔UTF-16 utils, export actions and AI-assistance panel in the workspace, IIIF import via CLI/API, live-smoke-hardened API error mapping, packaging evidence, and a measured layout iteration (projection baseline 5× improvement; learned row-model negative result recorded). Suite grew to **359 tests + 12 web specs**; Release build clean.

**Implementation session record (2026-10-19 late afternoon, cycle 4 — A only, 4h):** ALTO/hOCR adapters and legacy import; imported-id scoping fix (cross-project collision); Greek profile QA CLI/API/bundle + strict training filter; label-hygiene measurement; layout content-bounds fix (precision 0.386→0.433) and rejected merge rule; multi-seed end-to-end page CER (0.944 vs 0.905 control, layout effect inseparable from training variance); image-only import; manual line add/delete + geometry undo; mark rendering and L1/L2 diff; alternatives→L2; project search; model discovery + inline recognition; confidence review queue; annotation/line CSV; durable layout.project/import.dir/recognize.project jobs with cooperative cancellation; backup/restore with image checksums; jobs listing; auth guard; operations/STATUS docs. Closing verification (cycle 4): 465 tests (464 passed + 1 opt-in skipped), 0 failed, Release 0 warnings/0 errors; 21 web specs. Contract self-review recorded with two integrity actions resolved (confidence persistence, retry idempotency) and geometry audit added.

**Implementation session record (2026-10-19 evening → 2026-10-20, cycles 7–19 — A only):** trainable layout module (patch/row CNN, augmentation, digests/model card, per-material opt-in, one-to-one metric fix); inscription EpiDoc bootstrap + manual placement + inventory scanner; release hardening (fresh-install smoke, dependency evidence, parity matrix); double-review/adjudication + retraction ledgers and dashboards; accounts/roles/auth audit (schema v3) + workspace key panel; per-grapheme confidence persistence. Closing verification: 522 tests (520 passed + 2 opt-in skipped), 0 failed, Release 0 warnings/0 errors; 35 web specs; fresh-install/demo smokes PASS.

**Implementation session record (2026-10-19 evening, cycle 6 — A only):** trainable layout module: patch/row CNN (`patch-row-cnn-v2`) with aspect-preserving preprocessing, weighted BCE training, dev-tuned decoding, package save/load and architecture checks; per-material opt-in integration (CLI `layout train`/`--model`, API `Layout:Models:<kind>`, Application detector parameter) with projection default; corrected layout/page matching to one-to-one greedy (previous reports regenerated); measured M02a P 0.965/R 0.987 vs projection 0.523/0.545, page CER 0.971→0.942; P01-trained variant measured but not adopted. Closing verification: 482 tests (481 passed + 1 opt-in skipped), 0 failed, Release 0 warnings/0 errors; 26 web specs; pilot demo PASS.

**Implementation session record (2026-10-19 continuation, cycle 5 — A only):** project deletion (store default + forced flag), split/merge of untranscribed lines with audit, persisted review queue from stored L0 confidence, geometry editor view-only page mode with click-to-open and zoom, model discovery + inline recognition already in cycle 4, corpus-manifest audit CLI + ledger fix, jobs-panel and diff specs, estimated-gap field matching server validation. Closing verification: 470 tests (469 passed + 1 opt-in skipped), 0 failed, Release 0 warnings/0 errors; 26 web specs; pilot demo PASS.

**Implementation session record (2026-10-19 afternoon, cycle 3 — A only, 4h):** line-level reading order (service/API/UI), generic annotation form (all kinds, extent, alternatives), automatic layout stage wired CLI/API/UI with overwrite refusal, remote-capture resolver (IIIF URL → checksummed cache; offline afterwards) used by layout and recognition, end-to-end workflow proofs on both real tracks (papyrus: image-only → 4 lines → 4 non-empty L0; manuscript: held-out M02a page → 25 lines → 19 non-empty L0), L0 revisions persisted with model provenance, self-service `train lines` CLI producing a verified model package, bulk PAGE import through the bounded pipeline (27/27 files in 0.6 s), PAGE import now resolves the referenced image path, multi-view capture selector, camelCase layer params, and measured TIFF-unsupported handling (clean rejection). Layout texture features retried — still below the corrected projection baseline (recorded). Durable layout jobs execute in the worker (API enqueue → DB pickup → 12 lines). Closing verification: 397 passed + 1 opt-in skipped across 13 suites, 0 failed, Release 0 warnings.

**Two-instance mode restored (2026-10-19 06:54):** Instance A resumes as **integrator** and owns `docs/contracts/`, `docs/handoffs/A-PLAN.md`, `todo.md`, and the implementation packages **C0/APP/FMT/IMG/UI**. ML/AI/EVAL code exists from the single-instance session; A holds it until B claims it (B's natural packages: ML/AI/EVAL refinement or D-M/D-P/D-I data work — B records its claim in its own handoff; A will reflect it on this board). Ready inputs for B: contract set `C0-0.4-draft`, per-track audited manifests (`data/manifests/*`), pilot reports, and the trained-model/checkpoint conventions.

**Starting assignment:** C0 and D-M/D-P/D-I are ready for further documentation/intake planning. Implementation is established and recorded on the board above; acquisition, pairing and expert annotation remain pending. Give each new instance a package brief containing its ID, allowed action scope, base revision, owned paths, contract version, dependency inputs, acceptance criteria and handoff path `docs/handoffs/<package-id>.md`. A brief must carry the no-code constraint whenever it is still in effect. This lets a fresh instance resume without relying on another chat's memory.

### Issued two-instance planning briefs

*(All checklist items in this section are completed and archived in [completed.md](completed.md).)*

Baseline ID: **PLAN-2026-10-18-two-instance-v1**, issued 2026-10-18. These briefs are ready to assign; creating them has not started either assignment or created separate chats. Both instances can begin documentation concurrently. Each records its starting input hashes because there is no Git baseline yet.

| Package | Owner / brief | Current status | Dependency before acceptance | Handoff |
| --- | --- | --- | --- | --- |
| A-PLAN | Instance A — [contracts and planning integration](docs/tasks/instance-a-contracts-and-integration.md) | **review** (documentation complete 2026-10-18; handoff: [docs/handoffs/A-PLAN.md](docs/handoffs/A-PLAN.md); blocked on B's peer review — see execution record below) | B's material-fit review of the named C0 draft; recorded dispositions | `docs/handoffs/A-PLAN.md` |
| B-PLAN | Instance B — [corpus intake and evaluation planning](docs/tasks/instance-b-corpus-and-evaluation.md) | **done → absorbed** (B's planning docs completed by B; B-CODE increment merged into single-instance mode) | — | `docs/handoffs/B-PLAN.md`, `docs/handoffs/B-CODE.md` |

**Implementation package board (single-instance mode, night session 2026-10-18/19; all owned by Instance A):**

| ID | Scope | Status | Evidence |
| --- | --- | --- | --- |
| C0 | Contracts/Core + solution setup | **done** (increments 1–3 + C0-0.4-draft dispositions) | commits `5f6ac24`, `da56646`, `44d4a9a`, `15fa2c7` |
| FMT | Formats/ingestion | **done** (native JSON, diplomatic+loss reports, PAGE 2013/2019, TEI/EpiDoc, IIIF P3) | commit `95b7bd3`, `1a6d09c` |
| IMG | Imaging/layout adapters | **done (adapters)**; projection baseline improved 5×, learned row-model negative (recorded); automatic layout still research-only | commits `1f3a4f3`, `82fd004` |
| APP | Persistence/jobs/CLI/Worker | **local-first core complete**; transcription/geometry/order/annotation/export endpoints, worker, CLI, SSE jobs | commits `b7bf85e`, `1bc025d`, `13d88d5`, `7aadcd4` |
| ML | Recognition/training | **done (feasibility gate on real + synthetic data)** | commits `72690ea`, `a3e48b7`, `0534ac1` |
| EVAL | Evaluation/scoring | **pilot reports live** (EVAL-02/04 pilot form); frozen acceptance sheet pending specialists | commit `9a3efd7`, `a0c43fc` |
| AI | Provider adapters | **scaffold done** (schema validation, scripted double, acceptance→L2); local Ollama smoke passed (B) | commit `72690ea`, `8bffcf3` |
| UI | Angular workspace | **editor workflows live**: line editor, annotations, dual-pane, geometry overlay, jobs, exports, proposals | commits `108d45e`, `4903a80`, `d8892b3`, `14d059a` |
| DATA-01..03 | Corpus ledger/manifests/splits | **ledgers committed** (p01, m01, m02a, i01); expert adjudication pending | commits `3bc2131`, `4d16e1b`, `3b75bf0` |

**Morning-session state (2026-10-19, session close 10:10):** two-instance mode operating cleanly — A (integrator/APP/FMT/IMG/UI) and B (AI/EVAL/ML) with disjoint paths verified. Session increments: transcription write endpoints + service tests (`e9684c8`, `1bbddd8`), line editor UI (`bb8d50f`), Layout package + honest negative finding (`56bac39`, `d01495c`), extraction fix for the measured CTC starvation (`0c6c768`), AI services wired into the API (`51eb654`), streaming pipeline (`fcee469`), jobs panel + dual-pane UI (`0a1f9af`, `78201e7`), API write-surface hardening from live smoke (`3314d02`), packaged-model CLI loading (`934c6f9`), handbook (`6ea4f56`). B's locked-set disclosure reconciled (multiple runs — see docs/evaluation/locked-set-reuse.md). **Suite state: 340/340 tests green across 13 suites; Release build 0 warnings/0 errors.**

A alone edits this board and the contract documents. B alone edits the three material plans and evaluation plan. Each owns its own handoff. The briefs are read-only inputs during execution. A publishes a draft manifest/transcription contract early; B publishes source cards independently. They then exchange reviews without requiring either package to be accepted first. A integrates accepted decisions; unresolved scholarly, acquisition and feasibility work stays pending. Completing these documentation packages does not complete I0 or Phase 0, or authorize code. The briefs specify acceptance criteria, exact owned paths and the evidence required in each handoff.

**A-PLAN execution record (2026-10-18, by Instance A):** the user authorized executing the A-PLAN brief. Instance A claimed ownership, recorded baseline hashes (handoff rev 1), and published contract proposal **`C0-0.1-draft`** ([corpus-manifest](docs/contracts/corpus-manifest.md), [greek-transcription](docs/contracts/greek-transcription.md)) followed by **`C0-0.2-draft`** ([domain-and-pipeline](docs/contracts/domain-and-pipeline.md), [interchange-and-api](docs/contracts/interchange-and-api.md), [examples](docs/contracts/examples.md)). All five documents are **proposals pending review**; none is accepted, and the scholarly conventions await Greek-specialist adjudication. B never started (no B handoff or B-owned documents exist), so A-PLAN status is **`review`**, not `done`, and A's review of B is pending. The complete evidence trail, per-file SHA-256 hashes, open reviewer questions and blockers (BLK-A-1…3) are in [`docs/handoffs/A-PLAN.md`](docs/handoffs/A-PLAN.md). All Phase 0/I0/implementation gates below remain unchecked; no code, downloads, installs or benchmarks were performed, and the contracts define no schemas or file formats.

**Implementation status — C0 (Instance A as integrator; user authorization to code received 2026-10-18):**

**Ownership collision note (2026-10-18, Instance A):** a concurrent worker created `src/LeviathanText.{AI,Evaluation,Recognition,Training}` and their test projects (disjoint packages — acceptable) and also rewrote `tests/LeviathanText.Core.Tests/LeviathanText.Core.Tests.csproj` and `src/LeviathanText.Contracts/LeviathanText.Contracts.csproj` into a minimal style while introducing `Directory.Build.props`. Those are C0-owned paths (solution/project setup). The centralization itself is sound; A (integrator) adopted it, restored the missing xunit global using and fixture content in the Core.Tests project, and will keep the central files consistent. Concurrent workers must confine edits to their own packages and route central-file changes through the integrator per the coordination rules below.

### Coordination and integration rules

*Process rules, not tracked work items; the actionable checklist is in [todo.md](todo.md).*

- [ ] A worker claims one package before editing. Ownership persists across context resets; reassignment requires a recorded handoff. Each worker reads this plan, `Agent.md`, its package brief and current contract version. Do not infer authorization from another instance's unreviewed output.
- [ ] Workers may read shared code/contracts but change only owned paths. Shared project files, lockfiles, generated API contracts, schema migrations and central package versions have one named owner. The integrator resolves requested cross-boundary changes before dependent work resumes.
- [ ] Each handoff includes changed paths/commit, assumptions, input/data hashes, license evidence, tests or document checks performed, failure results, unresolved questions and the exact next dependency. Dataset/model artifacts are separately versioned; do not copy large corpora or secrets into Git or chat.
- [ ] A different instance reviews each handoff. The integrator merges one package at a time, runs relevant contract/integration checks, and records the accepted revision. A worker's “done” means its scoped acceptance passed, not that the whole phase passed.
- [ ] Reserve GPU, download, storage and benchmark resources explicitly to avoid contention. Keep authoritative locked test labels with the evaluator; training and prompt tuning use development sets. Parallel instances must not leak held-out labels through handoff examples.
- [ ] If a dependency fails, record the blocker and continue an independent package or use the agreed fixtures. Do not silently replace an ML/backend choice, loosen a quality threshold, adopt a restricted dataset or change a scholarly convention to unblock another instance.

Integration checkpoints: **I0** accepts C0 plus data conventions; **I1** combines native persistence, imported/manual geometry and C# recognition; **I2** combines API, Angular editor and scholarly exports; **I3** adds AI proposals and per-track acceptance reports; **I4** applies the release checklist. New data tracks can advance through I1 independently, but the combined initial scope is not complete until all three material gates pass.

### Phase 0 — Greek evidence, contracts and feasibility

Gate: all three tracks have actual source data, an annotation contract and a documented model route; the C# demonstration and measured acceptance sheet support proceeding. Generic printed Greek accuracy does not satisfy this gate.

*Actionable items for this section are tracked in [todo.md](todo.md).*

### Phase 1 — Greek engine, minimal training and CLI

Gate: a fresh offline installation processes the held-out sets for all three tracks, reloads its own trained checkpoints and meets the agreed per-track pilot thresholds. Manual layout assistance is recorded and evaluated separately from fully automatic processing. Unmet tracks remain visible blockers to claiming the full initial scope.

*Actionable items for this section are tracked in [todo.md](todo.md).*

### Phase 2 — scholarly workspace and initial AI assistance

Gate: users can transcribe, review, train from corrections and export selected examples from all three materials without losing scholarly distinctions. Initial AI demonstrates local offline and hosted operation, preserved evidence, provider switching and measured effects on correction effort/unsupported additions. Claims of improved recognition require the benchmark results, not merely a functioning adapter.

**First usable Greek release:** Phase 1 + Phase 2 + the release checklist below, with the selected material/hand/capture profiles and remaining limitations published. Broader handwritten Greek coverage is not implied by this release.

*Actionable items for this section are tracked in [todo.md](todo.md).*

### Phase 3 — expanded Greek training and generalization

Gate: users can train recognition/layout/order models in C#, reload them and evaluate independently on the per-track acceptance sets. Expanded support is demonstrated per profile; uncertainty or damage is not hidden by a pooled accuracy number.

*Actionable items for this section are tracked in [todo.md](todo.md).*

### Phase 4 — wider replacement scope

Gate: each claimed added capability has independent acceptance evidence; none is required merely to ship the agreed initial Greek workflow.

*Actionable items for this section are tracked in [todo.md](todo.md).*

### Release checklist — applies before every usable release

Gate: reproducible installation and benchmark reports, tested recovery and honest per-track capability claims. A failed quality gate cannot be relabeled as successful full-scope delivery.

*Actionable items for this section are tracked in [todo.md](todo.md).*

## 7. Verification plan

Define numeric release thresholds in Phase 0 from pilot/development baselines rather than promising unsupported accuracy or speed. The project owner and Greek reviewer set acceptable transcription/correction quality; the engineering owner records hardware/performance budgets. Freeze the acceptance sheet after the pilot and before production tuning; keep locked test sets out of training, prompt examples, threshold setting and model selection. If acceptance failures are used to guide a subsequent model, add fresh held-out witnesses and disclose the reused set's status. Report manuscript, papyrus and inscription results separately, including per-hand/capture strata where samples support them.

The acceptance sheet must contain:

| Required entry | How it will be used |
| --- | --- |
| Corpus/version, object counts, evaluated lines/signs, unresolved spans, split hashes | Show what was actually evaluated and prevent alternate-capture leakage |
| Transcription profile, Unicode/scoring version, whitespace and uncertainty rules | Make reported errors reproducible and distinguish diplomatic from editorial accuracy |
| Raw-model, language-assisted and AI-assisted results; manual versus automatic layout | Prevent an assisted workflow from being represented as standalone visual recognition |
| Numeric accuracy/coverage thresholds and correction-time target for each material | Define pass/fail separately; thresholds are pending measurements, not invented here |
| Hardware, image sizes, throughput, peak RAM/VRAM and training budget | Establish usable operating limits on the actual deployment |
| Expert-review process, named owners and evidence links | Make failures actionable and establish who adjudicates ambiguous labels |

- Recognition: primary canonical-equivalent, case-sensitive scalar CER and grapheme error rate on agreed visible-text spans; retain raw-sequence diagnostics. Normalize both prediction and truth consistently without stripping marks. Report mark-specific omissions/substitutions/insertions separately, including incorrectly supplied accents or breathings on unmarked text. WER applies only to an explicitly annotated word layer; score proposed word division separately for scriptio continua.
- Uncertainty: retain unresolved readings and annotation status; report excluded-span counts, abstention/coverage and accuracy-versus-coverage. Prevent empty output or broad uncertainty masks from producing an apparently good score. Score additions on uninscribed/blank regions and wholly missed lines as failures, not omitted samples.
- Layout: region overlap, baseline detection precision/recall, line assignment, reading order and text-region coverage; disclose matching tolerances. Include disconnected fragments, rotated inscriptions, marginal/interlinear text and crop loss of marks. Compare transcription on ground-truth layout with complete automatic-pipeline output to localize errors.
- AI: compare raw recognition, candidate readings and accepted editorial output separately; measure unsupported restorations, overwritten witness variants and expert correction time. Include unfamiliar passages, variant readings and damaged/blank areas so reproducing a memorized standard edition does not count as visual recognition. Model score calibration and scholarly certainty remain separate.
- Training: train/reload/infer parity, reproducibility tolerance, interrupted checkpoint recovery, split leakage detection and real-data generalization.
- Formats: schema validation using pinned schema versions, independent fixtures and supported-field round trips, especially gap/unclear/supplied, abbreviation/expansion, hands and correction layers; external XML entities disabled.
- UI: coordinate-overlay accuracy across captures/transforms, polytonic input, grapheme-safe selection, combining-mark rendering, keyboard accessibility, undo and concurrent revision conflicts where supported.
- Operations: pages/minute, startup latency, peak RAM/VRAM, large pages, bounded queues, cancellation, retry and worker-crash recovery.
- Security/data handling: file-size limits, malformed documents, path traversal, model archive handling, secret redaction, project access and optional network isolation.
- Independence: release dependency/file inventory proves no Kraken package, copied implementation, subprocess or Python bootstrap is required.

During implementation, choose focused tests that exercise behavior and failures; run broader regression checks at integration/release gates. For this planning-only task, verification consists of reviewing this document and the changed-file set; no build or runtime claim is made.

Acceptance invariants that can be specified now: original assets/revisions remain retrievable; unsupported scholarly fields are reported; all supported round-trip fixtures preserve semantics; canonical equivalents compare equally while distinct visible readings remain distinct; editorial expansions/restorations cannot silently enter diplomatic training labels. Numeric performance/accuracy targets remain an explicit Phase 0 deliverable.

## 8. Migration and rollout

*Actionable items for this section are tracked in [todo.md](todo.md).*

## 9. Decisions and risks to resolve

| Decision/risk | Initial direction | Resolution point |
| --- | --- | --- |
| Primary language/material scope | **Decided by user:** Koine and Classical Greek; manuscripts, papyri and inscriptions first | Reflected throughout this revision |
| Which witnesses, hands and imaging conditions are supported initially? | Select a real pilot collection and capability profile for each of the three tracks | Phase 0; still unresolved |
| Scholarly transcription conventions | Diplomatic evidence plus separate editorial readings; expert-adjudicated profile | Before dataset labeling |
| C# model/export support | TorchSharp training/native inference; ONNX inference adapter | Phase 0 operator/export spike |
| GPU differences across platforms | CPU baseline; publish measured backend matrix | Phase 0, then release packaging |
| Training data, annotators and initial weights | Actual image/label pairs, named reviewers and a proven seed-or-training route per track | Phase 0; required before Phase 1 commitments |
| Quality expectations and annotation effort | Per-material acceptance sheet; unresolved-span policy and correction-time baseline | Phase 0 targets; Phase 1–2 release gates |
| Inscription/fragment recognition difficulty | Separate models/benchmarks; manual layout permitted but disclosed | Phase 0 evidence; research risk remains |
| TEI/EpiDoc interoperability scope | Bounded versioned profile with explicit loss reporting | Phase 0 contract, Phase 1–2 verification |
| AI restriction claim | Treat absence of project-imposed AI bans as a requirement; source of claimed Kraken restriction is unverified | Clarify only if policy comparison becomes necessary |
| Project license and contribution policy | **Approved and documented 2026-10-19:** Apache-2.0, maintainer-led governance, DCO sign-off, reproducible improvement evidence and regression gates | Local policy files complete; hosting enforcement remains pending repository configuration |
| Standalone vs shared service priority | CLI/local first; shared server follows | Before Phase 1 implementation |
| Staffing, dates and compute costs | Re-estimate from actual annotation/model work; earlier week estimates withdrawn | Phase 0 completion |

## 10. Sources and planning review

### Licensing and contribution policy — 2026-10-19

Review result: LICENSE matches the official Apache text byte for byte; DCO matches the official published text; 29 local links in the policy/README/template documents resolve; whitespace checks pass. Independent review clarified that an earlier contributor's sign-off does not certify later edits. No application code changed, no runtime tests were needed for these document changes, and the pre-existing edit to `docs/evaluation/layout-comparison.md` was left untouched. Hosting controls are not yet enabled. The hosting-control action item is tracked in [todo.md](todo.md) §10.

Local reference material inspected:

- `/Users/johnbaima/Code/LeviathanText/Agent.md`: planning/checklist/review workflow and delegation guidance.
- `/Users/johnbaima/Code/kraken/Agent.md`: reference checkout instructions; unrelated project-specific overrides are outside this request.
- `/Users/johnbaima/Code/kraken/README.rst`: core feature inventory, training, scripts, exports and related interface context.
- `/Users/johnbaima/Code/kraken/pyproject.toml`: CLI capabilities, runtime dependency stack and declared license identifier.
- `/Users/johnbaima/Code/kraken/docs/user_guide/inference.rst`: pipeline, batch input, models and serialization.
- `/Users/johnbaima/Code/kraken/docs/user_guide/`: training, model and migration reference documents.

Technical feasibility references checked during planning:

- [ONNX Runtime C# API and supported packages](https://onnxruntime.ai/docs/get-started/with-csharp.html).
- [ONNX Runtime C# training artifacts](https://onnxruntime.ai/docs/api/csharp/api/Microsoft.ML.OnnxRuntime.TrainingSession.html): documented artifact generation uses Python utilities, motivating a separate C# training decision.
- [TorchSharp](https://github.com/dotnet/TorchSharp/) and [C# training examples](https://github.com/dotnet/TorchSharpExamples): candidate C# training/runtime foundation; OCR-specific feasibility remains to be demonstrated.

Review results: execution readiness remains open; it is tracked in [todo.md](todo.md) §10.

### eScriptorium integration review — 2026-11-02

Reviewed [the integration assessment](docs/evaluation/escriptorium-integration.md) against its cited LeviathanText commit `fc96d5bb2f901f8610ad421d5f95e640c784ea67` (also current HEAD) and public eScriptorium sources. The direction is reasonable: investigate bounded interchange before a recognition-only service, and avoid a full engine replacement without evidence. The assessment needs corrections before its capability inventory or estimates can guide implementation. The original draft was left unchanged. This was a static source/document review, not an executed eScriptorium round trip or performance benchmark.

1. **P1 — The proposed import → recognize → PAGE workflow can export the previous text.** [RecognitionPipeline](src/LeviathanText.Application/RecognitionPipeline.cs) persists raw L0 revisions without changing the diplomatic pointer; [PageXml.Export](src/LeviathanText.Formats/PageXml.cs) selects that pointer. The pilot needs an explicit output-layer/run choice or an auditable review/acceptance step. It must verify that returned text is the selected new result and preserves its provenance, rather than claiming the unqualified workflow works already.
2. **P1 — Round-trip object identity is not preserved automatically.** [InterchangeService](src/LeviathanText.Application/ProjectService.cs) adds an import-specific suffix to region/line IDs, and PAGE exports those IDs. eScriptorium's [XML importer](https://gitlab.com/scripta/escriptorium/-/raw/develop/app/apps/imports/parsers.py) matches lines by external ID; override deletes existing lines/blocks. A safe pilot therefore needs reversible source-ID mappings, original image names and explicit non-destructive layer semantics, with checks for duplicate lines and preserved existing work.
3. **P2 — Existing reusable capabilities are omitted.** The cited commit already contains [recognition/forced-alignment task wrappers](src/LeviathanText.Application/TaskModels.cs), [CTC alignment and approximate cut serialization](src/LeviathanText.Application/ForcedAlignmentTask.cs), registry discovery/download commands in the CLI, a read-only model catalog API and TIFF decoding support. Correct remaining gaps are external adapter exposure, accurate source-pixel cuts, eScriptorium model lifecycle integration and measured deployment limits. Proportional boxes are not measured glyph geometry; existing TIFF support does not establish arbitrary large-image capacity.
4. **P2 — Narrow format and graph claims.** eScriptorium's importer supports PAGE/ALTO but does not establish TEI as a two-way format. Its [model definitions](https://gitlab.com/scripta/escriptorium/-/raw/develop/app/apps/core/models.py) permit absent character graphs. A recognition-only pilot can omit graphs with an explicit UI limitation; it should not invent evenly divided glyph boxes to imply alignment accuracy. Greek scalar/grapheme confidence mapping still requires a defined contract.
5. **P2 — Pin evidence and qualify conclusions.** Replace moving `develop` references with an eScriptorium commit and source permalinks. Upstream acceptance remains unknown; steering-committee membership is not evidence of rejection. The one-developer sidecar breakdown sums to 6–12 weeks, not the stated 6–10; neither range is validated by an integration pilot. Benchmark acceptance should reflect the intended workflow benefit and protect existing quality/performance, with fixed models, data, normalization and per-material reporting.

Before implementation, the sidecar proposal also needs a versioned request/result contract: original line IDs, image/model/config hashes, coordinate frames, text-offset/confidence semantics, result completeness and errors, retry/idempotency behavior, cancellation and stale-result rejection when source geometry/text changes. Keep Python/Kraken requirements confined to the optional external eScriptorium deployment. These are review findings, not approval or completed work on a new integration package.

## 11. Remaining-effort estimate — 2026-10-19

Estimate basis: measured output of the completed engineering (14 C# packages + Angular workspace, 359 tests), the three real-data pilots, and the pilot training runs. **The tables below are human-equivalent scope** (one engineer or one specialist). §11.D translates that to agent execution, which is a different number: my measured throughput is several human-equivalent days per active hour, but the calendar is still gated by humans and compute.

Units are **dev-days** (one human engineer working day) and **specialist-days** (Greek/papyrology/epigraphy expert time). Ranges are deliberately wide where the plan says "measure first"; no date claim is made.

### A. Engineering (C#/Angular), remaining

| Work | Estimate (dev-days) | Depends on |
| --- | --- | --- |
| Editor completion: geometry/reading-order editing UI, source-linked alternatives, correction layers, crash recovery, keyboard/accessibility pass | 8–14 | contract stability (done) |
| Trainable layout module (annotation source: PAGE boxes already audited for ~1,700 pages) | 5–9 | adjudicated box GT sample |
| Recognition scale-up experiments (capacity, augmentation, decoding, per-hand tuning) | 8–15 | adjudicated lines (volume is the limiter, not code) |
| ONNX export feasibility spike | 2–3 | — |
| Formats expansion: TIFF/PDF ingestion, ALTO/hOCR/ABBYY adapters | 10–18 | only for later parity |
| Auth + shared multi-user server | 5–9 | Phase 3 |
| Packaging/release engineering (installers, migrations, profiling, rollback) | 5–7 | release candidate |
| Evaluation tooling completion (acceptance sheets automation, leakage audit, correction-time capture) | 3–5 | frozen labels |
| **Engineering total** | **46–80** | |

### B. Specialist (scholarly) time, remaining

| Work | Estimate (specialist-days) |
| --- | --- |
| Adjudicate the transcription profile's open decisions (lunate sigma, epichoric table, numerals, underdots, word division) | 2–3 |
| M02a/M01 label-policy review (expansion-lite, diaeresis, spaces, nomina sacra/overbars) | 1–2 |
| Expert-audited pilot labels, dev + locked, per track (~300–500 lines) | 3–6 |
| Inscription line construction (~100–200 lines with geometry, from I01's 448-image subset) | 4–8 |
| Acceptance sheet, per-track thresholds and sign-off | 1–2 |
| Correction-time studies (manual + AI-assisted) | 1–2 |
| **Specialist total** | **12–23** |

### C. Data/rights (mostly parallel to A/B)

| Work | Estimate |
| --- | --- |
| Remaining acquisitions/audits: M02b/M02c, M03 decision, P02/P03 subset ledger, P05/P06 join, I02 inventory | 5–8 dev-days + 3–5 owner/legal days (elapsed, decisions) |
| Dedup, split assignment, manifest completion (DATA-02/03) | 2–3 dev-days |

### Critical path and phase gates (calendar, 1 engineer + ~10–20% specialist)

| Milestone | Remaining duration | Why |
| --- | --- | --- |
| **Phase 0 complete** (all three tracks: real data, annotation contract, adjudicated pilot, proven C# route, measured acceptance sheet) | **4–6 weeks** | dominated by specialist adjudication + inscription labels; engineering support is small |
| **First usable Greek release** (Phases 1–2 gates: engine, editor, AI, per-track thresholds) | **+6–10 weeks** → **10–16 weeks total** | editor completion + recognition scale-up + fresh held-out evaluation |
| **Phase 3** (generalization, active learning, shared workspaces) | +8–12 weeks | requires data volume first |
| **Phase 4** (wider Kraken parity: RTL/vertical, formats, PDF) | +10–16 weeks | independent of Greek release gates |

### Confidence and drivers

- **Engineering**: ±30% (high confidence in scope; low risk of hidden architectural work).
- **Specialist**: ±50% — the largest single uncertainty; scales directly with available expert hours.
- **Recognition quality**: **not estimable** — measured CER is 0.78–0.87 at 176–571 training lines; reaching release-quality needs adjudicated volume (thousands of lines per hand) and is a research outcome, not a schedule item.
- **What compresses the estimate**: (1) named specialist with regular hours; (2) a decision allowing NC corpora for research-only tracks (removes per-image rights friction); (3) accepting a narrow documented profile (e.g., two supported hands) instead of broad generalization; (4) combining the dev/acceptance label audits into one instrumented pass.
- **What expands it**: any track whose labels cannot be adjudicated; a requirement for fully automatic layout from day one; per-image institutional permissions for P02/P03.

### D. Agent (Instance A) timeline — the same scope, my execution

Measured velocity basis: this morning's ~3.5 hours of active session produced work equal to roughly 12–17 human dev-days (transcription service + 11 tests, API write surface + 13 HTTP tests + live smoke, editor/dual-pane/jobs UI, Layout package + harness, extraction fix, IIIF CLI/API + tests, streaming pipeline, handbook). That is ~4–5 human-days per active hour on **well-specified, contract-driven** work. I apply a **2× conservatism** for the remainder because it contains more experimentation and less greenfield code.

| Work package | My active time | Sessions (4–6 h cap) | Calendar if inputs are supplied |
| --- | --- | --- | --- |
| Engineering stream (46–80 human-days) | **20–50 h** | 5–10 | 1.5–4 weeks of working days |
| ML scale-up experiments | 8–20 h of my time + **30–80 h background training** | interleaved | gated by adjudicated data volume |
| Data acquisition/audit (5–8 human-days) | 2–4 h + download/convert wall time | 1–2 | 1–3 days (network/hardware) |
| Release engineering/packaging (5–7 human-days) | 2–4 h | 1–2 | 1 week |
| Formats/parity (10–18 human-days) | 4–8 h | 2–3 | 1–2 weeks |
| **My total for Phases 1–2 engineering** | **~35–80 h active** | **8–15** | **3–6 weeks** |

**What my speed does not change:**

1. **Phase 0's gate is human.** Adjudicated labels (12–23 specialist-days), rights decisions on P02/P03, and sign-off on the transcription profile cannot be compressed by me. With a specialist on regular hours: **4–6 weeks calendar** for Phase 0, of which my share is ~1 week.
2. **Research outcomes.** Recognition quality at 176–571 training lines is CER 0.78–0.87. Whether adjudicated volume gets a model to release quality is measured, not scheduled — my ability to run experiments fast does not make the outcome predictable.
3. **Context limits.** I work in bounded sessions; a multi-week calendar means re-briefing per the handoff protocol (`docs/handoffs/A-PLAN.md`), not one continuous run. Long sessions degrade my reliability (observed 2026-10-19: garbled edits after ~4 h without a break), so 4–6 h sessions with test gates are the sane unit.
4. **Compute wall clock.** Training/eval runs are minutes-to-hours each; suites already take ~20 min (ML alone ~14). Background runs don't need my attention but they extend the calendar.

**Bottom line:** if specialists and rights decisions arrived at a steady pace, I could deliver the **Phase 1–2 engineering** in about **3–6 weeks of calendar with ~8–15 working sessions (~35–80 active hours)**, and the **first usable Greek release** in roughly **6–10 weeks calendar** — the delta being human adjudication and fresh held-out evaluation. The 10–16 week figure in §11.C is the realistic plan when specialist time is part-time; it is not my coding speed.

## 12. NTVMR / CSNTM manuscript-pairing pilot — 2026-11-02

### Objective, scope and authority

Demonstrate that LeviathanText can help a manuscript project assemble and review a reliable image/transcription dataset. Start with images and transcriptions associated with the same manuscript pages in the New Testament Virtual Manuscript Room (NTVMR). After that workflow is verified, investigate mapping CSNTM photographs to the same pages despite differing image enumeration. The deliverable is a small, inspectable dataset and repeatable workflow; recognition training is a later, separately gated experiment.

Initial planning target: **10–20 pages from one Greek New Testament witness**, with a first inspection of three pages and a deliberately small line-annotation subset, provisionally **50–100 lines**. These are workload limits for a feasibility demonstration, not sufficient training volume or evidence of general Greek support. Prefer a straightforward primary text hand; include an abbreviation, visible correction or damaged span if available. Record the limitations of an easy sample. Add a second witness only after the initial workflow passes, and before any unseen-witness recognition claim.

Success means a Greek reviewer can inspect the exact image/text correspondence, correct proposed links or labels, and export the accepted records with provenance. A finished eScriptorium replacement, a CSNTM-hosted service, a public dataset and an accurate general recognition model are outside this pilot's initial acceptance scope. The standalone C# application and Angular interface remain the product; no Kraken/eScriptorium dependency is introduced.

This request authorizes this **plan and checklist only**. No acquisition, implementation, institutional contact, training, deployment or publication is performed by writing it. Future execution must follow the owner's instruction and source-specific rights. The supplied email is a lead about available resources, not a permission grant or a commitment to collaborate.

### Existing foundation and specific gaps

Reuse the image/PAGE/IIIF ingestion, source-linked editor, geometry placement, revision/annotation services, review packets, training export and evaluation infrastructure already implemented. Existing bounded TEI/EpiDoc handling is a starting point; it is not a verified NTVMR importer. No dedicated NTVMR/CSNTM connector was found in the source at planning time.

The [NTVMR transcription API](https://ntvmr.uni-muenster.de/community/api/transcript/get/) documents manuscript/page identifiers, TEI/raw-TEI output, version selection and copyright metadata. Before acquisition, verify the actual service route, availability, transcript ownership and image access for the chosen witness. Preserve the downloaded original XML and its header; do not request accent/mark removal or other filtering for visual labels. A page-level transcript may lack line-to-pixel correspondence.

CSNTM's [AI project description](https://new.csntm.org/projects/project-ai-for-manuscript-transcription/) establishes a related pairing/transcription objective, not an available cleared corpus or adoption agreement. Its [collaboration policy](https://new.csntm.org/collaboration/) distinguishes viewing from downloading and describes holding-institution rights. Reuse [the permission-request draft](docs/data/csntm-permission-request.md) once the owner selects exact witnesses and intended uses; do not send it automatically.

### Roles and parallel ownership

| Role | Responsibility / exclusive scope for this pilot |
| --- | --- |
| Project owner — John Baima | Select witness and intended use, obtain/confirm permissions, appoint reviewers and decide whether to expand or approach a partner. |
| Instance A — engineering/integrator | Shared identity/transcription/export contracts; C# adapters under proposed `src/LeviathanText.Application/Ntvmr/`; required existing Formats/API changes; Angular workflow; focused engineering tests. Owns updates to `project-plan.md`, `todo.md` and `docs/handoffs/NT-PILOT-A.md`. |
| Instance B — corpus/evidence | Source inventory and mapping proposals in `docs/data/ntvmr-pilot.md`; authorized manifests under proposed `data/manifests/ntvmr/`; artifact prefix `datasets/ntvmr-pilot/`; pilot-only evaluation fixtures/tests and reports; `docs/handoffs/NT-PILOT-B.md`. Does not edit A's contracts, application code or shared plans. |
| Greek reviewer — appoint before label acceptance | Confirms page matches and visible readings, resolves transcription-policy questions, reviews geometry and records uncertainties. A second qualified reviewer checks the scored label subset; disagreements require recorded adjudication. |
| Acceptance evaluator — appoint before freezing evaluation data | Controls locked labels and evaluates frozen candidate outputs. May also be a Greek reviewer, but must keep acceptance labels out of engineering, training and prompt-tuning handoffs. |

All proposed paths are future ownership boundaries, not files/assets created by this planning task. A publishes a minimal versioned field/transcription contract early; B can inventory sources and propose mappings independently. B provides source edge cases while A tests against permitted development examples or clearly labeled invented fixtures. One instance writes each path; shared-file or central-build changes go through A. Reassignments and access to test labels are explicit. If B later performs model tuning, B cannot also treat previously exposed labels as a fresh blind acceptance set.

Each handoff records baseline commit, owned paths, contract and manifest versions, source/evidence hashes, completed checks, known losses, blockers and exact next inputs. The other instance reviews each named revision before integration. Neither needs the other's package to be accepted before publishing an initial draft.

### Milestones and acceptance gates

| Gate | Work and deliverables | Acceptance / stop condition |
| --- | --- | --- |
| **NT-G0 — scope and access** | Candidate shortlist, named owner/reviewers, one selected witness, three-page inspection, image/transcript terms and exact intended uses. | Usable image/text access and rights evidence exist for local copying, processing and annotation. Record training, publication and weight/data redistribution separately. Unclear rights or unavailable assets block acquisition; select another candidate rather than assume permission. |
| **NT-G1 — faithful import and page matching** | Pin original images/XML, source IDs, versions, checksums and page identity evidence. Import as reference material with explicit mapping losses. Produce a side-by-side page view and a manifest with accepted, proposed, rejected and unresolved links. | All 10–20 included page links are human-confirmed. Ambiguous pages remain outside the accepted set. Counts reconcile; no duplicates or silent missing pages. A repeated import does not create duplicate objects or detach previous reviews. No claim of line-level training readiness yet. |
| **NT-G2 — visible line labels and review** | Select the line subset, add geometry and reading order, compare the source transcript to visible text, document corrections and review decisions. Keep the imported edition separately from accepted diplomatic labels. | Every included scored line has a confirmed image location, defined text/uncertainty policy and independent second review with adjudication. Unplaced, unreviewed and editorial-only spans are explicitly excluded. Verify crops preserve marks, overbars and additions. Record actual line/character counts and reviewer time. |
| **NT-G3 — portable, non-destructive demonstration** | A locally repeatable import → match → review → export demonstration; matching manifest, selected text-layer export, original attachments, loss report and restoration instructions. | A reviewer can reconstruct each accepted pair from source IDs/hashes. Export contains the chosen revision, not an old imported transcript. Backup/restore retains links and decisions; unrelated existing data is preserved. If eScriptorium round-trip is tested, use a disposable copy and prove stable original IDs, original image names, preserved layers and no duplicate lines. |
| **NT-G4 — CSNTM crosswalk extension** | With permissions in place, map a small CSNTM subset to the already verified NTVMR pages. Show evidence and manual confirmation, plus unresolved cases and measured matching effort. | Each accepted cross-collection link is individually confirmed. No assumption of equal page numbers or a constant offset; discrepant captures are accounted for. Page identity does not establish line geometry: register the new photograph and review transferred coordinates/readings, or annotate it independently, before training or scoring. If matching or access is impractical, retain the NTVMR-only deliverable as a valid bounded result. |
| **NT-G5 — optional recognition experiment** | Freeze development/evaluation membership, model/configuration and scoring rules; measure existing model output and manual correction effort. Train/tune only if approved rights, reviewed volume and compute justify it. | Report raw vs assisted results, manual vs automatic layout, failures, CER/grapheme/mark errors, throughput/resources and correction time. No improvement claim without a comparable baseline and no-regression checks. One-witness results establish only that scope. Poor results are reported; they do not invalidate a useful pairing/review tool. |
| **NT-G6 — collaboration decision** | Owner reviews a demonstration package with a short summary of verified capabilities, evidence, limitations, rights and proposed next contribution. | Decide among data-preparation-only collaboration, a larger reviewed corpus, further engineering/model work or no expansion. Nothing is sent, hosted or published without authorization for that action and its specific assets. |

G0 → G1 → G2 → G3 is the initial critical path. G4 and G5 are independent optional extensions after the relevant prerequisites: G4 needs access/mapping evidence, not recognition training; G5 needs suitable labels/evaluation, not a CSNTM match. Public release is not required for a private authorized demonstration.

### Page crosswalk and matching method

Store original identifiers independently from internal IDs: Gregory–Aland number, holding institution/shelfmark, NTVMR `docID`/`pageID`, transcription owner/version, image or IIIF canvas identifier, CSNTM image identifier when applicable, folio/recto/verso, printed pagination and capture sequence. Permit unknown and one-to-many relationships: two-page openings, multiple views of one page, fragments and separate commentary regions cannot be forced into a one-file/one-page scheme.

For each proposed link, retain evidence such as foliation, visible incipit/explicit, passage range, column arrangement and distinctive physical features. Biblical contents help propose candidates but are not unique identifiers; many witnesses contain the same passage. Handle missing leaves, inserted/blank pages, covers, reordered images and changed bindings explicitly. Candidate scores are workflow aids, not scholarly certainty. Do not promote a proposed match solely because its OCR output resembles a standard Bible text.

The record also contains image/transcript checksums, acquisition date, separate license/permission references, parent-image lineage, matching status, reviewer/date, ambiguity reason, line geometry status, annotation completeness, accepted revision and split membership. Contract mappings must be versioned. Re-imports, renamed files and changed upstream transcripts require a comparison and new revision, not silent replacement.

### Transcription fidelity, export and engineering checks

Inspect a real NTVMR TEI sample before designing a mapping. Account for page/column/line breaks, manuscript hands, corrections, abbreviations/expansions, nomina sacra, overbars, visible accents, supplied text and uncertain traces. Preserve unsupported markup in the original attachment and report the loss. Preserve the source transcription's own policy; map to the project's diplomatic policy only through recorded review. A normalized or editorial transcription is reference text until its visible readings are checked.

No automatically imported transcript or generated reconstruction becomes accepted L1 ground truth by default. Imported editorial/reference text, raw recognition, human-accepted diplomatic text and editorial/AI proposals remain distinct. Alignment must not force an edition's missing or expanded words onto visible image regions. Existing proportional forced-alignment boxes remain approximate and cannot replace reviewed geometry.

Engineering acceptance must cover repeated import, version changes, identical filenames in different witnesses, missing images/transcripts, unmatched IDs, one-to-many captures, unsupported TEI and stale review updates. Add a baseline-failing/candidate-passing regression case for each actual defect fixed. Reuse current review/export services where possible. Configure bounded, resumable source reads with transparent errors and approved access; do not evade access controls or bulk-fetch a collection to discover whether it is usable.

Two known interchange hazards from the [eScriptorium assessment review](#escriptorium-integration-review--2026-11-02) must have explicit tests before a cross-tool demonstration: internal import suffixes need reversible external-ID mappings, and exports need an explicit selected layer/run. Source ID and text-layer choices must survive native backup/restore. Standard OCR XML will not preserve all scholarly layers; include the authoritative native/manifest package and a loss report alongside bounded exports.

### Evaluation, resources and expansion decisions

For page matching, publish proposed/accepted/rejected/unresolved counts, confirmed mistakes and review time per page. On the pilot's accepted set, all links must be reviewed and no known incorrect match may remain. Do not infer matching accuracy across a collection from this deliberately small sample.

For labels, report actual paired pages, placed/reviewed lines, visible characters/marks, disputed or excluded spans and coverage gaps. Freeze scored annotations before evaluating candidates. For explicitly labeled within-witness diagnostics, group all captures/crops/derivatives of the same page together, and group both sides of an identified physical leaf together; never randomize lines from that unit across splits. For unseen-witness evaluation, group the entire manuscript and every derived asset together, following the main corpus policy. A second, unseen witness is required to measure cross-witness generalization, and repeated biblical passages must be disclosed when assessing language/AI assistance.

For recognition, use identical images/geometry and a declared Unicode/spacing/uncertainty policy for each candidate. Keep raw, AI-assisted and accepted readings separate, and do not count a memorized standard text as visual recognition. A Kraken/eScriptorium comparator may be run separately on authorized data if available; it is not a runtime dependency. Do not tune against a reused locked set or select the best test run. Establish candidate acceptance thresholds on development evidence before final evaluation; until then publish measurements without a pass/fail accuracy claim.

Use the current local CPU workflow initially, with bounded artifact storage and logged acquisition/review effort. No GPU purchase, hosted service or production deployment is needed to establish dataset feasibility. After the first three pages, record import/mapping losses and engineer/reviewer time, then estimate the remaining pilot from those observations. Re-estimate model experiments only after measuring reviewed line volume, training resources and learning curves; no fixed delivery date or accuracy promise is made here.

The initial demo package consists of an authorized source ledger, verified page crosswalk, reviewed line subset, original text/image references and hashes, reproducible local instructions, selected-layer exports and loss reports, review/effort measurements, limitations and the owner's next-step decision. Include actual assets only where their permissions allow the recipient to receive them. An open-source software license does not make the source images, transcripts or trained weights openly distributable.

Planning review: milestones distinguish pairing, labeling and model quality; engineering and corpus work have disjoint ownership; all acquisition/contact/implementation tasks remain future work in [todo.md](todo.md#ntvmr--csntm-pilot). Independent review clarified the split unit for within-witness versus unseen-witness evaluation and required registration/review before reusing geometry on CSNTM photographs. Local links, gate/task coverage and whitespace checks passed. This plan introduces no application code or new source assets.

**NT-01 source-discovery update — 2026-11-02:** the owner requested candidate/permission research. [The resulting source report](docs/data/ntvmr-pilot.md) recommends **P46's Michigan portion**, not its Chester Beatty captures: three Michigan JPEG endpoints are reachable and their actual published TEI has CC BY 4.0 notices; Michigan declares its papyrus images public domain with attribution. Six witnesses were screened using live page metadata and institutional/edition terms. Individual citation/exception verification, owner selection and Greek review remain open. The initial Chester Beatty lead was downgraded after its three tested legacy image URLs returned 404. This research step did not acquire photographs, implement a connector, train a model or contact institutions.

**NT-01 item/visual follow-up — 2026-11-02:** the owner selected P46 Michigan and authorized inspection of pages 1440/1450/1460. [The item and page review](docs/data/p46-michigan-page-review.md) confirms **item-level public-domain/PDM1.0 image notices** in Michigan's official manifests and preliminary image/transcript correspondence for all three pages. Two generic Recto labels conflict with detailed Verso fields; page 1460's catalogue passage starts at 2:9 although the visible text starts in 2:12; page 1440's catalogue count disagrees with observed/TEI rows. Preserve these discrepancies and the supplied text, historical corrections, contractions, word-division/case conventions and photographic-apparatus scope as distinct issues. Three width-2200 official IIIF renderings, original manifests/TEI and hashes are stored in a Git-ignored review package; partial timed-out NTVMR JPEG downloads were not used. No training was performed.

**Training gate refinement:** image rights and page identity do not establish usable CTC labels. Before NT-G5/NT-08, require qualified adjudication of the review ledger, actual source-frame line polygons, a declared original/corrected target state, preservation of visible abbreviation marks, and exclusion or verified subline cropping of restored/uncertain regions. These three pages are now development/review evidence; choose fresh acceptance data rather than calling them blind tests. NT-G0 remains partial until scholarly roles are appointed; the 10–20-page and 50–100-line milestones are not complete.

**Provisional training authorization — 2026-11-02:** the owner subsequently instructed “Continue with the plan and train.” Run one bounded, local C# research experiment while specialist adjudication remains pending. Filter out every line with supplied, unclear, apparatus, abbreviation or terminal-alignment flags; prepare new straightened narrow crops from the retained official Michigan width-2200 rasters and visually inspect them. Preserve the specialist packet unchanged. Use leaf 82 (1450/1460) for training and leaf 81 (1440) for development, with no blind test. Targets are provisional source Greek with editorial spaces removed, not adjudicated diplomatic text. Freeze the subset, source hashes, transform, train-only alphabet, seed and 120-epoch budget before training; reject impossible CTC alignments. Record untrained and trained CER/loss, checkpoint selection, reload equality and per-line predictions. Keep the model separate from existing packages and unpublished. This experiment does not complete NT-03/05/07/08, the reviewed-volume gates, a scholarly accuracy threshold, or cross-witness/no-regression evaluation.

**Training diagnostic extension:** preparation QA reduced the subset to 17 train / 7 development lines, excluded lower 1460 rows with clipping/neighbor ink, refined proposed centers within bounded ink windows, and selected grayscale after thresholded-input QA failed. The fixed 120-epoch run's selected checkpoint produced blank development text; recorded development CER equals 1.0 throughout the history. Intermediate strings were not saved. Preserve it as v1. A separately recorded v2 repeats the same frozen subset/transform/seed with a fixed 1,200-epoch budget to check learnability, without changing the data or treating development as an untouched test. Report both outcomes and latest/selected metrics; do not repeat budget searches indefinitely.

**Provisional training completed — 2026-11-02:** [the experiment report](docs/evaluation/p46-provisional-training.md) records both runs, exact preparation/label policy, source/crop hashes, learning curves and per-line predictions. v2 trained 1,200 epochs in 144.20 seconds; selected epoch 1,164 has train CER **67/578 = 11.59%** and development CER **162/219 = 73.97%**, versus blank development output in v1. The selected package reload reproduces every decoded string; independent evidence audit confirmed metrics and checkpoint identity. This demonstrates local training/selection/reload, with poor held-leaf recognition and substantial overfitting. It does not establish reliable transcription, Classical Greek coverage, model parity or a usable release. All 81 specialist decisions remain pending and the original packet ZIP hash is unchanged. Next, the corpus/reviewer instance owns NT-11 adjudication and NT-03/05 expansion; the training instance consumes accepted versioned lines/geometry/leaf IDs and freezes a larger experiment only after that handoff. Existing production models remain in place.

**Development-error investigation completed — 2026-11-02:** [the evidence report](docs/evaluation/p46-development-error-investigation.md) finds 96 deletions and 66 substitutions across all seven development lines, with only 123 output characters for 219 reference characters. Training has 64 deletions and three substitutions. The learning curves confirm poor generalization/overfitting on a tiny corpus; visibly fainter development ink is a supported appearance difference whose causal impact still needs an experiment. A fixed beam-8 inference comparison worsens development CER to 74.43%, despite slightly reducing deletions. Unknown labels, sigma folding, impossible CTC lengths, actual batch padding and a train/inference preprocessing mismatch do not explain this run. Independent audits found no confirmed current pipeline defect accounting for the score. Two inactive issues—implicit train/eval modes and zero/black padding or exposed augmentation borders—must be addressed before experiments that activate them. The investigation changes no weights and does not begin another training search.

### P46 next-run protocol — 2026-11-02

Objective: determine whether reviewed, more representative data and controlled image preparation improve within-P46 recognition. The previous 73.97% CER is historical evidence, not a matched baseline for a changed corpus. Do not claim that normalization, augmentation, larger models or more epochs have already solved the problem.

**Parallel ownership:** Instance B/corpus owns item rights, source crosswalk, scholarly labels, reviewed crop bounds and the immutable dataset revision. A Greek reviewer adjudicates readings/target policy; AI review alone does not populate accepted fields. Instance A/training owns diagnostics, C# preparation/training/evaluation, focused regression tests and run artifacts. B can expand/review data while A implements telemetry and mode/background tests. A's larger experiment depends on B's accepted handoff; both instances review the final source/split/label contract before it is frozen. Do not edit one another's owned records in place.

Keep reserved acceptance images and strings in a separate evaluator-owned package. Share only its IDs, counts, rights and hashes with the training instance until recipe/criteria are frozen. The corpus handoff gives A the training/development images and accepted labels; it does not expose acceptance contents.

| Step | Owner and dependencies | Concrete work | Acceptance and handoff |
| --- | --- | --- | --- |
| **D1 — validate and expand the corpus** | B + Greek reviewer; NT-02/03/05/11 | Review the current 24 selected labels against wider context, particularly faded 1440 and ragged 1450 edges. Confirm row identity, every surviving character, source/corrected target state and exact ink bounds. Retain original editions/decisions; write corrections as a new revision. Expand toward at least **100 usable training lines on four physical leaves**, **30 development lines on two additional leaves**, and reserve **30 acceptance lines on two further fresh leaves**. These are experiment-sizing targets, not sufficient-data or accuracy guarantees; rights and review may reduce actual usable counts. Include independently identified faded/clear conditions in training and development. | Handoff `P46-reviewed-v1`: exact asset/line IDs, rights/attribution, source and derivative hashes, coordinate transforms, accepted visible strings/profile, exclusions and reasons, reviewer/revision, physical-leaf/split assignments, per-page quality and character counts. Zero known wrong-row links, clipped target ink, restored-label characters or unresolved accepted spans. Flag classes with fewer than ten training occurrences and any development out-of-vocabulary items; never silently discard them to improve CER. |
| **D2 — make experiments observable and preparation consistent** | A; runs in parallel with D1 | Log train/dev CER, insertions/deletions/substitutions, emitted/reference lengths, blank posterior/argmax fraction and fixed sample strings at declared evaluation intervals. Add explicit model train/eval handling and restore caller state. Make background polarity/fill explicit for variable-width batches and exposed augmentation borders. Use one versioned C# transform in training and inference. Keep originals and actual float-input previews. | Focused failing-before/passing-after checks for mode behavior when dropout is enabled, deterministic evaluation, resumed training, white-background padding/shift borders, valid CTC lengths and same input/output when the shared transform is reloaded. Exercise both existing polarity conventions before changing shared defaults. Existing supported behavior must pass its relevant checks; v2's saved equal-width, dropout-zero outputs remain a control. Handoff versioned transform/config schema and test evidence to B for dataset compatibility review. |
| **D3 — verify learnability before the matrix** | A; reviewed D1 subset + D2 | Choose 4–8 clear reviewed **training-only** lines. On unchanged baseline architecture and greedy decoding, attempt near-complete fitting under a fixed cap of **4,000 optimizer updates**. Check finite losses/gradients, source-to-tensor correspondence and CTC repeat feasibility. Stop when the control passes or reaches its fixed cap; do not let default patience terminate the initial alignment plateau. | Require **≤2% training CER**, nonempty output on every control line and recorded edit/blank statistics. This is a technical control, not held-out quality. If it fails, stop the larger matrix and investigate labels/crops, gradients, polarity, sequence scale and optimization; do not compensate with an indefinite epoch search. Preserve failed controls. |
| **D4 — run a bounded matched comparison** | A executes; B checks immutable inputs; D1–D3 passed | Run T0/T1/T2 below, at seeds **42, 1729, 2026**, identical labels/splits/architecture/batch 4/learning rate 0.003 and a matched cap of **6,000 optimizer updates** per run. Derive whole-epoch count from `floor(6000 / ceil(trainLines/4))`, freeze the resulting actual update count before execution, and use it in every condition. Disable patience-based early stopping (or set patience at least to that frozen epoch count) so blank-output plateaus cannot truncate the comparison; still stop and record nonfinite/error failures. Log both CER and loss; select checkpoints by development CER. | Save all results from at most nine runs, seed median/range, per-leaf and clear/faded errors, deletion/substitution/length/blank metrics, learning curves, selected/latest checkpoints, reload parity, training time, inference throughput and peak memory. Archive failures. Reject destructive preprocessing before training; if T1 fails QA, do not run T1/T2. Do not tune against reserved acceptance leaves or resample lines across leaves. |
| **D5 — choose or stop** | Evaluator + A/B; D4 complete | Compare changes against T0 retrained on the **same new corpus**, with identical scoring. Freeze the selected recipe and planned acceptance evaluation before opening the reserved leaves. | Proposed research-selection gate: at least **5 percentage points lower median development CER**, improvement in at least two of three seeds and no development leaf’s median CER across the three seeds worsening by more than five points; report paired-seed values, all edits and exceptions. These are experiment-selection criteria, not scholarly release thresholds. Run the existing profile-matched regression checks before any shared-path/default promotion, and report throughput/RSS against the matched baseline. No automatic default replacement or claim of unchanged performance without that evidence. If no condition passes, stop after this matrix and inspect errors/coverage before authorizing a different architecture or data expansion. |

The comparison changes one factor at a time:

| Condition | Preparation and training change | Reason and control |
| --- | --- | --- |
| **T0 — matched control** | New reviewed geometry/labels; current height-32 grayscale, hidden size 64, downsample 4, dropout 0, weight decay 0, no augmentation; explicit corrected mode/background contracts. | Separates the effect of the new corpus from algorithm changes. All conditions share exactly this corpus and geometry. Old v2 is rescored only on compatible revised labels as an additional historical diagnostic, with incompatible targets reported explicitly. |
| **T1 — local illumination normalization** | Same as T0, plus one fixed local-background recipe before resize: luminance background from 90th-percentile values in 64×32-pixel tiles, bilinear interpolation, division by `max(background, 0.05)`, clip to `[0,1]`. Freeze constants after **training-image-only** visual QA; retain grayscale originals. | Tests the measured appearance difference without global Otsu or restoring ink. Inspect resulting tensors for faint-stroke loss, edge artifacts and amplified fibers; reject a destructive recipe before training. Do not tune tile sizes against development scores. Record normalization in the package and use it identically at inference. |
| **T2 — modest photometric augmentation** | Same as T1, adding training-only gamma sampled uniformly from `[0.9,1.1]` on luminance `[0,1]`; leave development untouched. Keep vertical shifts, erosion, blur and salt/pepper noise disabled. | Tests robustness to appearance variation as a single additional factor. Implement in C# with deterministic seeded behavior and checks that geometry, labels and black/white endpoints are preserved. Compare T2 with T1, and with T0 for overall selection. |

Before retraining, D1 may correct the source-reference sigma/case policy, but every condition must use the same reviewed profile. Sigma folding recovered no present errors and is not the primary corrective experiment. Keep leaf 82's surfaces together; page 1440 remains disclosed development material and cannot become training data while retaining its development role. Fresh acceptance material is held until recipe/criteria are frozen; a second witness is still required for generalization claims, and Classical Greek needs its own reviewed corpus.

Do not add dropout merely because overfitting is visible: its mode semantics must first pass D2, and this matrix already has a bounded scope. Larger input height, tighter sequence scaling, weight decay, bidirectional/context architecture or authorized transfer learning are follow-up hypotheses only if the reviewed-data/control/normalization results justify them. No training is started by this planning update.

**D2 authorized engineering completed — 2026-11-02:** [the implementation and verification record](docs/evaluation/training-engineering.md) documents explicit modes with caller-state restoration, per-image background metadata with legacy/JSON compatibility, safe batch/augmentation fill and opt-in training diagnostics. `EvaluateDetailed` and scheduled history record canonical scalar edits, lengths, valid-frame blank statistics and fixed samples. The CLI exposes `--diagnostics-every`/`--diagnostics-samples`; model manifests retain the settings and history. A shared decoder reuses each bounded evaluation minibatch's logits rather than forwarding the whole dataset again. Failing-before tests reproduced mode/padding defects; final verification passed **125 ML + 17 CLI + 13 application tests**, and the serial solution build has zero warnings/errors. Saved P46 v2 inference matches all 24 original predictions, and its receipt/weights are unchanged. No new P46 training or specialist acceptance occurred. Broader generic PAGE/application preprocessing unification remains NT-16b and must preserve old package polarity/preparation semantics; do not mistake this completed subset for that migration.

**NT-16b preprocessing completed — 2026-11-02:** [the contract and verification record](docs/evaluation/preprocessing-contract.md) documents one versioned C# pixel transform for declared P01-Otsu, legacy inverted-grayscale and ordinary luminance profiles. Configuration, checkpoints and manifests retain recipe/version/height/geometry; explicit profiles participate in config hashes and exact resume agreement. New typed packages use format 2 so old runtimes reject unsupported preparation, while this runtime still reads format 1 and preserves historical route defaults when metadata is absent. PAGE loading, evaluation, application/task recognition, image/XML CLI, project/surface workers and the API propagate the profile and model height. Generic page routes reject external geometry; the API returns 422 without creating L0 revisions. Legacy pixel, threshold and byte-order quirks are preserved, and malformed/conflicting contracts fail before native loading or package copying. Final checks passed **219 selected tests**, full serial solution build with **zero warnings/errors**, and exact replay of all **24** saved P46 predictions. The frozen receipt/weights remain unchanged; no Greek model retraining or scholarly label acceptance occurred. The next corpus handoff must include the declared pixel profile plus separate reviewed source/crop transforms; P46 rectification and the proposed T1 normalization remain distinct future work.

**Two-hour provisional training session — 2026-11-02:** the owner instructed “Continue with the plan and train for the next 2 hours.” Wall-clock start **15:37:39 CST / 21:37:39 UTC**, cutoff **17:37:39 CST / 23:37:39 UTC**. Preserve prior packages, source images, pending specialist worksheets and all existing split assignments. Specialist adjudication remains absent, so this is a separately versioned provisional engineering study, not completion of reviewed NT-15/17/18 or a release gate. Reuse the frozen 17 train / 7 development lines from v2, with both leaf-82 surfaces in training and leaf 81 development; no blind evaluation. Implement the already planned fixed local-background normalization and modest gamma augmentation with regression tests, inspect actual transformed inputs, then run a training-only 4–8-line control under 4,000 optimizer updates. If that provisional technical control reaches ≤2% training CER, freeze and run T0/T1/T2 at seeds 42/1729/2026, at matched ≤6,000 updates per run. Keep all results and diagnostic samples; score every condition against a new matched T0 using the shared input contract. Report failed controls and stop the matrix on an unresolved control failure; use remaining authorized time for cause analysis, recovery/resource checks and reproducible reporting, without an indefinite development-set search. Do not represent AI inspection as specialist acceptance or deploy a model by default.

**Control failure and bounded diagnosis — 15:53 CST:** the first frozen four-line raw-grayscale control completed all 4,000 updates, with best fit CER **32/134 = 23.88%** at epoch 3,986; the matrix was not started. Final error is mostly deletion (29 deletions/five substitutions), and retained previews still contain the expected rows. Its 1,431,225-byte diagnostic manifest also exposed a writer/loader inconsistency: the writer emitted a package exceeding the loader's 1 MiB manifest limit. Preserve this failed run, its weights/predictions and original protocol. Fix packaging by retaining bounded full training details separately while keeping the model header within its existing limit, with integrity/recovery tests. A separately frozen revision-2 diagnostic will run **one** additional four-line control with T1's already specified input-normalization recipe, using identical labels, seed, architecture and 4,000-update cap. This tests a concrete input remedy, not more epochs or development-label tuning; T0 failure remains part of the evidence. No matrix proceeds unless that technical input-remedy control passes. Specialist-dependent gates remain open regardless.

**Sequence-scale diagnosis — 16:10 CST:** revision 2's normalized height-32 control also completed 4,000 updates and failed: best CER **31/134 = 23.13%** (epoch 3,656), final CER 33.58%. The package now reloads and preserves full history; raw-control recovery reproduced all four outputs and 4,000 history entries with a 718,956-byte header. No matrix has run. Register one additional height-16 normalized control on the same four training-only lines, seed 42 and 4,000-update cap. This uses an existing supported input height, reduces the CTC sequence from 212 to 106 frames and the recurrent input feature dimension, and tests the sequence/feature scale hypothesis without new labels or development scoring. Preserve both failed height-32 controls; any subsequent matrix requires a passing technical control and a new matched baseline at its chosen input height. This is bounded training-only diagnosis, not fulfillment of the reviewed-data gate.

**Provisional control passed — 16:17 CST:** the registered height-16 normalized control reached **2/134 = 1.49% training CER at 1,594 updates**, with exact package input replay and decoded reload parity. This establishes technical learnability for this particular unadjudicated subset and input scale; it does not establish label truth or held-leaf accuracy, and reducing height also changes recurrent input features/resampling. Proceed with the frozen revision-3 matrix at **height 16**, otherwise retaining T0/T1/T2, seeds 42/1729/2026, 17 train / 7 development lines, greedy decoding and 6,000 updates per run. Each run gets a separate process; compare against the new matched height-16 T0, not the old height-32 73.97% measurement. No new source pages enter this matrix. Reviewed NT-15/17/18 and release gates remain open.

**Matrix closed — 16:27 CST:** all nine runs completed their 6,000 updates and package input/reload checks. Independent audit recomputed all 216 selected per-line predictions. Development CER medians/ranges are **T0 77.17% (77.17–78.08)**, **T1 79.45% (78.08–79.45)** and **T2 78.54% (76.26–79.91)**. T1 wins zero paired seeds against T0; T2 wins one. Neither reaches the ≥5-point median improvement and ≥2/3-win research screen; one exposed development leaf also cannot satisfy the full D5 criterion. The favorable T2/1729 result is not promoted. Final training CER reaches roughly 1.6–2.6% while final development error remains very high, so the small corpus/generalization gap persists despite resolving technical fitting at smaller input scale. Stop this preprocessing search and preserve every result. Remaining session work is recovery/resource/regression evidence and corpus handoff, not additional development-driven model selection. The runtime's zero peak-memory values are unavailable measurements, not zero-RAM results. [Six additional source candidates](docs/data/p46-expansion-candidates.md) now have item-level Michigan PDM and exact TEI CC BY notices checked; their images/labels remain unreviewed, unassigned and outside this study.

**Recovery and regression evidence — 16:47 CST:** [the study report](docs/evaluation/p46-two-hour-study.md) retains all selected/final scores and learning curves. On copied checkpoints, continuous continuation and intentional interruption/recovery produce identical parameter hashes and 24 predictions at update 6,020, exercising typed normalization, gamma state and optimizer reload. All 170 indexed matrix artifacts and eight original v2 receipt files still match their hashes. Full serial solution build passes with zero warnings/errors; 450 regression tests pass across ML, CLI, application, worker and API. A package publication edge found in independent review is being fixed before final closure; resource measurements and next-source staging remain session work. This does not reopen the closed matrix or accept any specialist decisions.

**Resource and source handoff — 16:54 CST:** fixed-seed inference with the frozen binaries passes all 72 input/prediction checks. For 24 lines, raw T0 combined median is **13.72 ms**, versus **318.63 ms T1 / 322.85 ms T2**; normalization preprocessing dominates the added cost. Darwin fresh-process peak RSS is **432.81 / 428.27 / 446.11 MiB**, covering initialization/verification/inference, not training or steady state; training peak RSS remains unavailable. Register only an exact-output implementation optimization (tile order-statistic selection and cached interpolation brackets), requiring pixel-bit parity and a separate resource comparison, without changing the recipe or reopening quality selection. [The current corpus handoff](docs/handoffs/NT-PILOT-B.md) also delivers a portable six-page source-review packet with preserved rights/TEIs and blank worksheets. All new source identities/labels remain pending specialist review, with no split or training eligibility.

**Durable parallel next assignments:** [B2](docs/tasks/p46-reviewed-corpus.md) owns reviewed source/geometry/target release and exposure accounting; [A2](docs/tasks/p46-next-training.md) owns the compatible C# loader, registered technical control/comparison and regression/resource evidence. Each has exclusive new paths, acceptance criteria and a versioned handoff. B2 source/review preparation and A2 synthetic loading checks can proceed independently. Actual fitting depends on an accepted, hashed dataset revision; reserved content stays with the evaluator. These briefs preserve the negative-study stopping rule and do not automatically start another search or accept AI-generated review decisions.

**Remaining volume candidate gap narrowed — 16:59 CST:** [earlier Michigan leaves78–80](docs/data/p46-earlier-leaves-candidates.md) have six item-specific PDM image manifests crosswalked to NTVMR1370–1420. Together with inventoried81–85 they propose eight physical leaves, not eight reviewed leaves. No new TEI bodies or image pixels were acquired/opened in this metadata-only pass; text rights/content, image availability, identity and usable counts remain unverified. Keep these separate for the evaluator's exposure/protocol decision. The 3605/3604 mismatch demonstrates why APIS IDs must be checked against actual capture/folio evidence rather than generated by sequence.

**Final engineering checks — 17:12 CST:** independent reviews reproduced/fixed reserved output directories causing partial package publication, target crossing within the existing best-checkpoint tolerance, and deferred native tensor-alias cleanup. Three minibatch/call scopes preserve exact synthetic Adam/resume state and all 48 frozen tensors / 216 selected P46 strings; this is not a permanent-leak or training-RSS claim. Exact-recipe optimization reduces normalized combined latency by 20–23% in controlled inference, while normalized inference remains about18× raw. All **475 selected regressions** pass and the full solution build has zero warnings/errors. A separately assembled 99-file training-source dependency supplement also builds cleanly and records its reconstruction limits. The tracked [provenance correction](docs/evaluation/p46-source-provenance-correction.md) supersedes the copied attribution file's incorrect rectangle description without changing frozen artifacts. No additional accuracy search or model promotion occurred.

**Scoped resource comparison — 17:16 CST:** all 144 input hashes/strings pass in the final separate inference comparison; prior61 resource evidence files remain unchanged. Before/scoped peak process RSS is **432.66→199.23 MiB T0, 428.53→195.28 T1, 428.72→195.52 T2**, roughly54% lower observed peaks on this workload. Combined median latency changes are −0.39% to +1.67%, with one process per condition/variant; no universal guarantee is inferred. Normalized inference still costs about19× raw. NT-20 records the remaining actual-training-RSS, final lifecycle and broader sustained/platform measurements; these gaps are not filled by alias counts or inference peaks.

**Final bounded training-resource probe registered — 17:24 CST:** use remaining authorized session time for six engineering-only processes: frozen versus current scoped implementation, T0/T1/T2, seed1729, CPU threads1, original height16/hidden64/batch4/LR0.003 and existing17 training lines only. Execute200 `TrainEpoch` calls =1,000 optimizer updates per process, maximum6,000 resource-probe updates. Do not load development inputs/labels, compute CER, select/package a quality candidate or change the closed matrix. Capture OS process peak RSS/time, tensor-alias boundaries, actual updates and exact workload/config/DLL hashes. Preparation is once, outside the training timer but within whole-process RSS. Cap each process at60seconds; do not start after17:32 and stop all work at17:37:39. If setup cannot meet that bound, retain the unavailable measurement. These are resource workloads, not additional accuracy comparisons; original full-budget matrix training RSS remains unavailable and NT-20's broader lifecycle/platform gates stay open.

**Training-resource result — 17:28 CST:** all six registered processes finish by17:27:25, exactly1,000 updates each, without timeout/development/evaluation/CER/checkpoints. Frozen/current peak RSS is **308.41→203.13 MiB T0, 306.42→193.39 T1, 312.52→193.39 T2**; training timers are6.040→6.119s,6.069→6.116s,6.781→6.319s. One process per row, whole implementation bundle and whole-process peaks preclude a universal or isolated-scope speed/memory claim. All102 training-input hashes and1,200 finite-loss calls pass; loss-sequence digests match, without assuming bit reproducibility. These6,000 engineering updates are separate from the63,594 accuracy-experiment updates and40 recovery-branch updates. Prior101 resource files remain unchanged. NT-20 becomes partial: this bounded no-validation/checkpoint workload does not reconstruct original full6,000-update matrix peaks or close broader lifecycle/platform checks. No new accuracy candidate or promotion occurs.

**Specialist packet prepared — 2026-11-02:** [the packet record](docs/data/p46-specialist-review-packet.md) documents a portable offline HTML/ZIP package with 81 proposed line-context crops, original TEI/manifests, full-page review images, source apparatus/uncertainty/overline display, 18 specific questions and blank CSV worksheets. Crops and row associations are provisional, with damaged terminal alignments explicitly uncertain; they are not accepted training geometry. All decisions remain pending. Independent review and visual/browser checks verified the packet, and source/crop hashes and coordinate maps preserve provenance. The packet has not been sent to anyone and no training or acceptance of labels occurred.

**Timed session closed — 17:38:10 CST / 23:38:10 UTC:** the authorized15:37:39–17:37:39 CST window is complete. NT-19 moves to completed.md;475 tests/build and frozen/source receipts pass. Preserve all negative/failed controls and the closed matrix, with no model promotion. The final registered training-resource probes are complete and separately counted; reviewed NT-15/17/18 and remaining NT-20 lifecycle/platform gates stay open. [Final report](docs/evaluation/p46-two-hour-study.md), [A1.1 engineering handoff](docs/handoffs/NT-PILOT-A.md), [B source handoff](docs/handoffs/NT-PILOT-B.md) and the disjoint A2/B2 briefs provide the next starting point.

### Second authorized two-hour session — 2026-11-02 evening

The owner again requested “Continue with the plan and train for the next 2 hours.” Wall-clock start **18:07:20 CST / 00:07:20 UTC on November3**, cutoff **20:07:20 CST / 02:07:20 UTC on November3**. NT-21 is a new provisional engineering/data-expansion session, preserving every prior protocol/result and all pending expert decisions. A short asynchronous check asks whether new specialist decisions exist; absent such evidence they remain pending. Renewed provisional training is authorized, but it does not satisfy the reviewed-data gates.

The negative T1/T2 result does not justify another normalization search. The next bounded hypothesis is **additional conservatively paired training examples**, using only the six already staged Michigan surfaces1470–1520 (leaves83–85). An independent corpus instance and a separate AI source/crop reviewer inspect exact images/TEIs, flags, identity and geometry. They exclude supplied/unclear/apparatus/abbreviation/continued-word and doubtful terminal/geometry records without forcing a line quota. All accepted diplomatic fields remain blank; training references are explicitly provisional under the same whitespace/NFD/source-case/sigma conventions. Do not open earlier78–80 images/TEIs or assign them acceptance status. Old17 train lines on leaf82 and7 exposed development lines on leaf81 remain unchanged; all new83–85 siblings are training-only. Preserve actual source/crop transforms, exclusions, licenses, hashes and exposure counts.

Root owns shared plans, a new artifact training harness and experiment report. The corpus agent owns its new expansion artifact prefix/report; the independent reviewer owns a separate review report/allowlist. A third agent investigates the trainer's owned optimizer final-use lifetime under NT-20 and may implement a narrow demonstrated IDisposable correction, preserving caller-owned models and existing APIs/modes/resume. No other instance edits those files. Freeze production binaries and the source/crop allowlist before comparison. If source/geometry confidence is inadequate, retain exclusions and use remaining time for lifecycle/resource/reproducibility checks rather than manufacture labels.

Register a raw-luminance height16 training-only control on the same four historical training IDs, seed42, batch4, unchanged hidden64/downsample4/dropout0/LR0.003 and≤4,000 updates. Require≤2% training CER and nonempty outputs; preserve failure and stop the larger comparison if it fails. If it passes and expansion QA passes, freeze two data conditions (old17 versus old17+new conservative candidates), three seeds42/1729/2026, the same shared **training-only** alphabet and architecture/preprocessing. To compare equal full-batch sample presentations, uniformly replicate each condition's complete unique training list only enough to make its size divisible by4; disclose copies/weights, which do not increase unique corpus counts. Choose a common exact optimizer budget≤6,000 using the least common multiple of the two per-epoch batch counts. Freeze it after corpus counts, before scores. Primary comparison is **final fixed-budget development CER**, with equal updates and four presentations per update; development-selected checkpoints are secondary diagnostics because validation-per-epoch frequency differs. Record matched optimizer-step diagnostic boundaries, actual epochs/update/presentation counts, final and selected strings, canonical edits, package/input replay and resources. Proposed provisional screen is≥5 points lower median final development CER and wins in≥2/3paired seeds; one exposed development leaf cannot establish the full scholarly/generalization gate. No automatic promotion follows. Stop after this registered comparison, report every seed/failure and update reviewed-data/coverage dependencies. No extra architecture/decoder search is authorized by this registration.

**Prospective leaf diagnostic added before any scores — 18:29 CST:** independent protocol review recommends one separately registered diagnostic to distinguish the old exposed leaf81 gap from broader within-witness failure. Freeze all three new physical-leaf folds83/84/85 at seed1729 only, excluding both sides of the held leaf from training while retaining original leaf82 training. With the independently frozen27 new rows, fold training counts32/34/39 give uniform whole-list replicas1/2/4 and8/17/39 full batches; the shared budget is **5,304 updates /21,216 presentations**,663/312/136 epochs. Raw height16 and all architecture/optimization settings remain unchanged. The alphabet comes from the original17 training lines only; report/abort on OOV without enlarging it from held labels. Fit may use already exposed leaf81 as secondary validation, but the new held-leaf labels are scored only at the **final** fixed-budget checkpoint. Report every held-leaf and leaf81 edit/count/result without thresholds, parameter/seed/recipe selection, retries or promotion. This is model-held-out, source-exposed, unadjudicated diagnostic evidence, not blind acceptance or an unseen hand. Source appearance, geometry, text content and label uncertainty confound any causal interpretation. A separate artifact-only C# harness and immutable registration are required; execute only if the raw technical control passes and after the main six runs. This is the final registered accuracy-related work for this renewed session; do not add a post-result search. Registration is recorded at18:29:26 CST, SHA-256 `5fe4e1646d9d16cec2886e55f7b7fe51425c65593854b15b8ef7dde51bfd7bf1`.

**Control passed and comparison frozen — 18:32 CST:** the new raw-luminance height16 four-line control reaches **2/134 =1.49% CER at1,655 updates**,18.75seconds, with nonempty outputs and exact latest/secondary-package reload. All24 historical raw input hashes agree before fitting. Independent corpus/reviewer checks freeze27 new rows/926reference scalars, yielding44 unique train lines/1,504scalars while development remains7/219 on leaf81. The harness validates all132 corpus files, exact independent per-ID text/crop/source hashes, both allowlists and source receipt before preparation. Old17 is uniformly repeated4times (68instances/17fullbatches), expanded44 once (44instances/11batches), giving a shared **5,984 optimizer updates /23,936 presentations per run**,352versus544epochs. Scheduled diagnostics share187-update boundaries; history training counts include replicas while finalTrain reports unique lines. Freeze old/expanded seed pairs in order42,1729,2026; primary is final checkpoint, secondary development selection is not the research screen. Production/source/DLL receipts and exact51 inputs are retained in the new artifact folder. No comparison scores have been consumed at this registration point.


**All registered accuracy fits closed — 18:51 CST:** the new 27-row/926-scalar source-reference expansion passes independent technical QA, yielding44 unique training lines/1,504scalars and the unchanged7 development lines/219scalars. It is not expert-adjudicated; all accepted fields remain blank. The six matched comparisons complete5,984updates each. Primary FINAL median development CER is **81.2785% old17 versus80.8219% expanded44**, a **0.4566-point** gain with wins in2/3paired seeds, failing the registered≥5-point screen. Secondary selected medians worsen77.17→78.08%; the favorable expanded2026 secondary75.34% is not promoted. All three prospectively registered leaf folds finish5,304updates each: held83=355/418(84.93%),84=259/332(78.01%),85=137/176(77.84%), pooled751/926(81.10%) across three different models. These source-exposed, unadjudicated within-witness diagnostics are not blind or unseen-hand evaluation. The high errors weaken an explanation limited to faint page1440, without isolating a cause. Total real-P46 training is53,471updates including the1,655-update control. No further accuracy fit or post-result recipe/seed/decoder search is run in this session. [Full study](docs/evaluation/p46-expanded-training-study.md), [leaf report](docs/evaluation/p46-leaf-diagnostic.md), [independent603-record audit](docs/evaluation/p46-expanded-study-independent-audit.md).

**Appearance and resource interpretation:** all51 exact float inputs pass the registered appearance audit, including historical24-input replay. Character and leaf counts expanded; faded-condition coverage is **not established** by mixed brightness/contrast proxies. Main process OS peaks are old212.70/210.16/215.00MiB and expanded213.19/197.17/222.09MiB; these single whole-process observations include initialization, fit, evaluation and packaging, and differ in validation frequency. They are not isolated throughput or steady-state memory comparisons. Python artifact scripts parse/filter TEI and construct rectified PNGs with exact sourceY maps; production C# transforms supplied crops to floats and trains/infers. External full-page rectification is not an implemented C# inference route. [Corpus](docs/data/p46-expanded-provisional-corpus.md), [appearance audit](docs/evaluation/p46-expanded-appearance.md).

**Post-fit engineering verified — 19:23 CST:** three narrow corrections now have before/after evidence: deterministic disposal of trainer-owned Adam state while preserving caller models; training-only CLI alphabets with explicit early development-OOV/source diagnostics; and disposal on failed digest-valid model-weight loading while preserving exceptions and successful caller ownership. Optional SourceId preserves construction/null-JSON compatibility but can affect record equality; that distinction is exposed for review. A parameter-transfer control invalidates the exploratory zero-`Tensor.TotalCount` oracle, so final loader tests use validated thread-local disposal statistics and explicit handle/ownership controls. All superseded evidence is retained. Full serial solution build passes0warnings/0errors; the named combined set passes493tests,0failures/skips; an inference-only C# replay preserves851saved strings including240historical records. No retraining follows the source changes. The [maintainer handoff](docs/handoffs/p46-evening-maintainer-review.md) freezes a five-production-file/three-test-file patch and21-file packet, hash`cd44091825aa492448913ccbfacc0294cae59a85545e52a0503aed4ce9245c05`, without copying images/weights or altering the index. Human review/DCO/acceptance remain pending. NT-15/17/18 and broader NT-20 gates stay open.


**Bounded lifecycle stress passed — 19:35 CST:** the separately preregistered artifact-only workload completes200serial plus4independent synchronous workers×100cycles,600successful model loads,1,200expected corrupt-weight failures and4,200exact checks of the same7already exposed saved prediction strings. Every iteration/worker/phase returns validated thread-local lifetime statistics to baseline and disposed model parameter handles are empty. A further100short-lived trainers complete200finite synthetic updates while preserving caller resources, without evaluation/CER/checkpoints. Whole-process maxRSS is256,589,824bytes(244.70MiB), descriptive candidate-only evidence. These are repeated route/lifetime checks, not4,200independent lines, new accuracy evaluation, matched throughput evidence or supported-platform proof. A separately registered longer fixed-count resource-only fork may sample actual OS RSS over time before20:00CST, without changing model selection or production code; its exact registration must precede execution and remains a separate supplement.


**Closed-output error audit — 19:39 CST:**69 final prediction records represent34unique source lines, not69independent lines:7old-development lines under6main models, plus27newly held lines under3different models. All are nonempty and none is exact. Expanded main predictions are shorter at every paired seed. Newly held I/D/S totals10/279/462 and70.95%reference-length output confirm both substitutions and shortening; surface1480 has92.8%length but92%CER, ruling out a length-only account. These deterministic minimum-edit alignments are tie-dependent descriptions, not localized glyph labels or a proven cause. [Error-pattern report](docs/evaluation/p46-expanded-error-patterns.md) proposes reviewed-reference sensitivity scoring, fresh evaluation data and fixed I/D/S/valid-frame diagnostics in a newly registered experiment, without launching one now. The separate [SourceId consumer audit](docs/evaluation/labeled-line-identity-audit.md) finds no current whole-line equality/hash consumer but retains the public external-client semantic change for maintainer review.


**Longer resource-only result — 19:46 CST:** the second registration completes25,000serial plus4×5,000independent-worker cycles,45,000successful loads,90,000expected failures and315,000repeated checks of the same7saved strings. All lifetime/handle/parity checks pass; no training, CER, checkpoint or selection occurs. **RSS growth remains unresolved:**226 OS samples increase240.41MiB first-to-last, chronological-quarter medians217.38/258.34/298.32/430.11MiB, and whole-process maximum496.02MiB. Sampled maximum478.45MiB excludes subsecond peaks; first sample occurs20.23seconds after serial work begins. No baseline comparison, memory-stability pass, allocator-cache explanation or proven native leak is asserted. Preserve exact DLL/model/input hashes and all samples; a separately registered five-route/GC discrimination probe can narrow follow-up scope before19:58, without production changes or a quality search. [Sustained report](docs/evaluation/sustained-lifecycle.md). NT-20 remains partial, and resource acceptance is not granted.


**Five-route resource discrimination closed — 19:50 CST:** five separately launched fresh processes each complete3,000fixed cycles (construct / success-load-no-inference / empty-load / truncated-load / retained-model inference), without retries, fitting, CER or production changes. All lifecycle/real-handle checks pass;6,000expected failures and21,000repeated saved-string parity checks are retained. Between cycles500and3,000 retained inference changes174.53→174.66MiB while construction and repeated loading/failure routes grow over that interval. Post-work collect/finalizers reduce managed live estimates substantially but hardly reduce RSS. Baselines include different first operations and each route has one short process, so neither allocator retention nor a native leak is established; forcedGC is not a production correction. Preserve45boundary/GC observations and all40registration/16execution pins. [Investigation](docs/evaluation/p46-memory-investigation.md) records a concrete next native-allocation/retained-object profiling task under NT-20. No more accuracy or resource probes are planned for this window.


**Second authorized session closed — 2026-11-02 20:07:32 CST:** the18:07:20–20:07:20CST wall-clock window is complete. NT-21 is archived verbatim in completed.md, now63items. All10registered accuracy fits/53,471P46updates and separately registered resource-only work are retained; no extra accuracy search occurred after the three prospective leaf diagnostics. The expanded-data screen fails and no model is promoted. Three narrow engineering fixes have before/after tests,493passing regressions and851exact saved-string replays; all339current source/test hashes still match final verification. Source packets/human fields and the frozen maintainer packet remain unchanged. Greek specialist adjudication, broader Classical Greek/hand coverage, fresh acceptance data, unexplained loading RSS growth and supported-route/platform profiling remain open. [Final study](docs/evaluation/p46-expanded-training-study.md), [review packet](docs/handoffs/p46-evening-maintainer-review.md), [closure receipt](.artifacts/experiments/p46-evening-report/SESSION-CLOSE.json) and [session index](.artifacts/experiments/p46-evening-report/SESSION-INDEX.json). Work was a timed training/engineering/review session, not a claim of two continuous CPU-training hours. No commit, human DCO, submission, deployment or release was created.

## Interchange and collaboration cycle — 2026-11-02 evening

The owner asked to continue `todo.md` for eight hours from **2026-11-02 21:00 CST**. This
session is code/evidence work, not a new P46 accuracy search. It preserves every prior
P46 protocol, result, pending specialist decision and artifact.

**Delivered:** a layered bounded TEI/EpiDoc profile (line splitting at `<lb>` with `@n`,
`@xml:id` and `break="no"`; L1 visible text; linked L2 supplied/expansion/regularized readings;
unclear/illegible/gap/alternatives/add/del/handShift; facsimile image links; `idno`/licence/
responsibility provenance; aggregated unsupported report; bounded checksummed original-markup
attachment; machine-readable export loss report), product `import tei` CLI/API and layered
export. Fixed EpiDoc bootstrap so apparatus and `<abbr>/<expan>` pairs are selected, not
concatenated, and supplied text no longer enters L1. NTVMR-style markup is handled without
losing word spaces: `<w>` spacing is preserved, non-numeric verse `@n`/`@part`, `<pb>`,
`<app><rdg type="orig"/><rdg type="corr">`, standalone `<abbr>` and `<hi rend="overline">`
map to line tags/L1/L2/sign annotations and round-trip (invented excerpt test; the fetched
public record was inspected only to shape that fixture and is not committed).

**Layout:** an opt-in two-column projection split accepts a clear vertical gutter, bands each
column independently and orders left then right (`layout detect --columns`, `?columns=true`).
It is backed by synthetic fixtures only; the default remains single-column and no real-page
accuracy claim is made ([evidence](docs/evaluation/layout-columns.md)).

**Shared editing:** project documents now carry an optimistic store version; stale saves fail
with `revision-conflict` instead of overwriting another writer. A scalar-level three-way merge
combines non-overlapping stale text revisions and refuses overlaps with both candidate texts;
the API exposes `merge: true` and the Angular editor requests it. Server-issued TTL sessions
(node/surface binding, heartbeat, revoke, list) provide the store-backed registry; presence may
derive identity from a session instead of a client-chosen string.

**Migration:** a read-only `migrate inventory` command classifies an existing tree by public
format, records sizes/SHA-256 and reports unclassified files without modifying it; the
[migration record](docs/evaluation/migration-inventory.md) holds the measurements. Smoke on
the local M01 artifact tree inventoried 241 files (120 PAGE XML, 120 images, 1 archive); a
read-only run on the `~/Code/kraken` reference checkout inventoried 291 files/118.9 MB
(12 PAGE, 10 ALTO, 21 images, 13 model weights, 134 scripts) without changing it. A
`migrate import` smoke on the local M01 tree imported 120/120 PAGE records into a new project
with zero unsupported notes. It is an intake aid, not a migration or comparison claim.

**Evidence:** [interchange](docs/evaluation/interchange-v2.md),
[concurrency/collaboration](docs/evaluation/collaboration-concurrency.md) and the
[cycle handoff](docs/handoffs/interchange-collaboration-2026-11-02.md); new xUnit
coverage in Formats, Application, API, Core and Infrastructure; refreshed
[parity matrix](docs/release/parity.md) and operational docs. Remaining work is tracked in
`todo.md`: TEI schema pinning/validation, uncovered EpiDoc constructs, a session/presence UI,
merged geometry/annotation/review writes, and object/surface/fragment provenance. No
specialist adjudication, acceptance threshold, model promotion, deployment or release follows
from this cycle.


## Review correction session — 2026-11-03

The owner authorized correction of all eleven findings from the preceding12-hour review, with data-loss and registry-security defects first. Base revision is `9262c57`. Root owns registry/API integration, shared plans and final verification. The interchange instance owns `TeiXml.cs`, TEI import in `ProjectService.cs` and focused Formats/Application tests. The concurrency instance owns `LocalStore.cs`, `TranscriptionService.cs` and focused Infrastructure/Application tests. Tests sharing existing files must be coordinated before edits. The independent reviewer checks integration after the initial patches. No instance stages another's files.

Each scope first adds regressions reproducing its reviewed failures on the named baseline and retains results in `.artifacts/review-fixes-2026-11-03/`. Fixes must preserve source metadata, Unicode spans, revision ownership, supported legacy packages and normal API/CLI operation. Registry requests need explicit destination and redirect validation before filesystem/network effects. Baseline reproduction data are synthetic and disposable. Combined verification runs the affected suites, Angular tests where interfaces change and a serial solution build with zero warnings/errors. Record review dispositions and test counts before archiving REV-01 throughREV-04. Existing P46 scholarly and resource investigations retain their separate dependencies.

## November 4 review corrections

The owner authorized all seven findings in the latest November 3 batch (`a1e5a90..6c9265f`). Root owns bundle/API filesystem authorization, shared documentation and integration. The UI instance owns advisory saving and revision-aware rendering in Angular; the edition instance owns `EditionHtml.cs` and its Application tests; the CLI/script instance owns the HTML argument route, the worker-resource script and their focused tests. Changes must preserve local CLI/admin workflows, legitimate project image export, source revision identity, Greek scalar coordinates, advisory payloads and explicit loss reports. Capture files selected through shared-server filesystem APIs require administrator authorization, and bundle image copying must reject non-image/corrupt inputs. Standalone HTML must carry a usable image source rather than a server filesystem path; bundled HTML retains relative links to included images.

Each scope preserves baseline failing regressions or equivalent synthetic reproductions under `.artifacts/review-fixes-2026-11-04/`. Coordinate shared .NET builds serially. Final integration checks the affected .NET and Angular suites, a zero-warning solution build and independent cross-review. No corpus training, automatic data recovery, release, DCO certification or commit is part of this correction. Track work in NOV4-01 through NOV4-05 and archive completed items at the handoff.

Cross-review additionally found two pre-existing editor defects in the touched workflow: changing the selected line left the reused editor on the old line's state, and accepting an alternative sent an L1 parent into the L2 revision chain. The CLI/script instance owns the follow-up in `line-editor.ts` and its tests after the UI instance's handoff. Reload/reset on input changes, cancel and guard asynchronous responses, and use the current L2 parent (or no parent for a new L2 chain). Preserve failing-before/passing-after component evidence and rerun the full Angular suite/build.

All seven original and two follow-up defects are fixed and independently reviewed. Final evidence: 917 .NET tests passed (one opt-in live-provider test skipped), 78 Angular tests passed, four worker-script regressions passed, and Release/Angular production builds are clean. The .NET run includes 12 full suites plus focused preprocessing and existing corpus-intake checks; no training or locked acceptance study was run. [The correction handoff](docs/handoffs/review-fixes-2026-11-04.md) records baseline failures, final counts, source hashes, commands, administrator-only server-path imports and preview limits. NOV4-01 through NOV4-06 are archived in `completed.md`; existing P46 scholarly/resource dependencies remain open. Changes remain uncommitted.

## VLM benchmark through LM Studio — 2026-11-04

### Execution activation — 07:29–10:29 CST

The owner subsequently authorized three hours of work, starting 2026-11-04 07:29:19 CST
and ending 10:29:19 CST. This activates bounded implementation and inference preparation/
diagnostics; the no-training constraint and pending specialist decisions remain in force.
Root owns new CLI benchmark orchestration, local LM Studio inspection/model acquisition,
synthetic/live diagnostics, integration and shared plans. A owns new AI vision transport
and focused AI tests; B owns new evaluation scorer/tests and corpus/scoring manifests.
Agree interfaces before dependent edits; serialize .NET builds in the shared checkout.
Preserve pre-existing dirty files and record their starting hashes. Use newly versioned
artifacts under `.artifacts/vlm-benchmark/vlm-bench-1/`. No selection/confirmation claim may
be made from provisional P46 targets. Root finishes verification, peer review and handoffs
within the window; no fitting, release or default recognizer replacement is authorized.

Verification deviation discovered during this cycle: two earlier CLI regression commands
each ran an existing one-epoch synthetic alphabet fixture test because their filter missed
a second fitting test. The temporary fixtures were disposed; no P46 or VLM weights were
trained or modified. Subsequent CLI verification explicitly excludes both fitting tests.
The exact tests, timestamps and retained TRX hashes are recorded in
`.artifacts/vlm-benchmark/vlm-bench-1/root/synthetic-test-training-deviation.json`.
This is a deviation from the intended no-training scope, not training authorization.

The owner requested a planned VLM comparison using LM Studio, with two parallel AI task
briefs and no training. [VLM-BENCH-1](docs/evaluation/vlm-lmstudio-benchmark.md) is the
authoritative experiment specification; todo VLM-01–08 contains its executable backlog.
The original planning-only assignment changed documentation; the activation above now
also covers implementation, model acquisition and separately recorded exploratory inference.

Candidate order is Qwen3-VL-8B-Instruct, Qwen2.5-VL-7B-Instruct, then Mistral
Small-3.1-24B-Instruct-2503 if memory allows. The specification links upstream Apache-2.0
cards and concrete LM Studio GGUF packages with their matching vision projectors, and
requires exact revisions/hashes and an installed-runtime capability check before use.
The new standalone C# vision provider supplies explicit image-input serialization;
naming a VLM in the existing text-only request still does not provide visual evidence.

Compare the frozen existing recognizer (R0), image-only VLM transcription (V1), and
image-plus-R0 correction (V2) on identical source crops. Preserve raw L0 output, independent
L1 review and explicit L2/L3 editorial proposals. Freeze reviewed dataset versions, prompts,
input scaling, quantization, repetitions, failure handling and finite run budgets before
scores. Report per-material/physical-unit CER, insertions/deletions/substitutions, visible
marks, unsupported completions, coverage, correction time and resources. Proposed research
screens require >=10% relative CER reduction per claimed material with paired evidence and no observed covered-
stratum regression; workflow claims additionally need >=20% correction-time reduction
without residual-quality loss. Exact definitions and resource gates live in VLM-BENCH-1;
they are not established release thresholds.

[Instance A — VLM-A1](docs/tasks/vlm-lmstudio-engineering.md) owns LM Studio transport,
synthetic compatibility fixtures, later C# harness work and resource receipts.
[Instance B — VLM-B1](docs/tasks/vlm-corpus-evaluation.md) owns rights/exposure inventory,
specialist worksheets, reviewed manifests, scorer/grounding design and evaluation reports.
They agree a versioned input/result contract, then work independently; root alone edits
shared plans and integrates contract changes. Greek adjudication and confirmation custody
require separately named people/roles. Neither instance changes the other's files, old
P46 artifacts or pre-existing uncommitted fixes.

Existing 51 P46 proposed targets and 81 pending specialist decisions do not constitute a
reviewed benchmark. Already inspected leaves remain exposed development material. The
proposed setup/selection/confirmation releases and multi-track coverage are unmet targets;
missing labels, fresh units, compatible baselines or hardware produce explicit gaps. A
current inference assignment does not authorize training, acceptance-label reuse, deployment
or model promotion. NT-15/17/18/20 and the scholarly review dependencies stay open.

### First VLM execution phase and extension to 13:00 CST

The first phase is closed: [session handoff](docs/handoffs/vlm-session-2026-11-04.md).
The C# image transport, CLI and scorer are implemented and independently reviewed. All
1,509 planned slots across 34 runs are retained, including six unattempted deadline slots
and the original client-parser diagnostic. Applicable tests pass 289 cases with one opt-in
live test skipped and both fitting CLI tests excluded; the two earlier unintended synthetic
fixture epochs remain explicitly disclosed. Final rescoring of 28 standard-protocol runs
passes, and the solution builds without warnings/errors. The initial empty loaded-model
state was restored. VLM-01/02/03/05/08 are archived; VLM-04/06/07 remain open.

The owner extended the current assignment at 10:15 CST to **13:00 CST on 2026-11-04**.
This activates VLM-09 and supersedes the original session stop, while preserving every
closed study's registrations, outputs and limits. New artifacts use
`.artifacts/vlm-benchmark/vlm-bench-2/`. No training, specialist decisions, natural-data
selection, promotion or release is authorized by this extension.

A owns an optional fixed transcription-object JSON schema request in the vision provider
and its mocked tests; the default payload must remain unchanged. The agreed request
interface is `VisionResponseFormat { PlainText = 0, TranscriptionJsonV1 = 1 }` and an optional
`VisionInferenceRequest.ResponseFormat`, default PlainText. Opt-in appends a fixed strict
`transcription_v1` object schema after the seed; unknown values reject before HTTP.
Request hashes include the schema, prompt hashes remain prompt-only, and returned text/wire
remain untouched. Transport completion does not imply schema validity. B owns an artifact-only
C# paired synthetic probe/report. C owns read-only runtime/logging investigation and
independent review. Root integrates shared files and alone controls model loads, inference
and bounded logs. Production scoring and closed benchmark-1 artifacts remain unchanged
unless an independently reproduced defect requires a separately evidenced correction.

The proposed matrix is three models × two routes × 15 frozen synthetic images × three
repetitions = 270 calls, plus six separately registered schema-challenge calls. Images are
the existing setup five and raw geometry ten (13 text fixtures and two blanks). Both routes
use the same visible-JSON prompt; only the server-requested schema differs. Interleave
matched route pairs with deterministic alternating order. Use one model/request at a time,
temperature zero, top-p one, seed 42, output limit 512, 30-second request timeout and a
60-minute global execution cap including setup; stop live work by 12:30 CST to leave time
for final verification. Freeze exact manifests/prompts/schema/hashes before calls.

Record schema validity independently from transport, decoded text, blank hallucinations,
literal/NFC exactness and uncapped source distance. Preserve malformed raw text and every
planned slot; repetitions are not new independent images. A requested schema or a valid
JSON response alone does not prove runtime grammar enforcement. Capture effective image
grid, vision tokens and rendered template only where the installed backend exposes them,
and distinguish these observations from [embedded GGUF metadata](docs/evaluation/vlm-model-input-metadata-2026-11-04.md).
No direct latency/quality comparison to benchmark-1's different timeout is justified.
Greek review, fresh physical units and correction-time/acceptance gates remain dependencies.

### Optional structured CLI follow-up

The paired synthetic experiment closed at 11:19 CST with all 276 registered responses
retained and the original empty loaded-model state restored. Its observed benefit is
format interoperability: Mistral's paired text differs only by JSON fences, while Qwen2.5
still inserts text on a blank fixture. Runtime diagnostic output and HTTP output may be
different representations; the runtime investigation must explain that boundary before
attributing formatting to model generation. These results do not establish better Greek
recognition or authorize a new default.

VLM-10 makes the fixed provider option usable through the exploratory CLI. A complete
change needs an explicitly selected response format, a new named JSON prompt/version,
condition provenance and strict offline validation. The current plain-text prompt/version,
request bytes and legacy reader behavior remain unchanged. New structured receipts must be
rejected by old readers rather than silently scored as ordinary transcription. Raw wire and
transport status remain original evidence. A valid sole-property transcription object may
produce a separate decoded scoring view; invalid JSON retains its entire raw output and
fails format assessment. No fence removal, substring extraction or response repair is
allowed. Missing, cancelled and failed rows retain their planned denominators.

A proposes the minimal contract and implements only after root/B review; B reviews schema,
scoring and compatibility semantics; C reviews integrity and failure handling after the
runtime report. Root owns shared plans, CLI dispatch/help integration and final verification.
Pre-change source hashes are frozen under `.artifacts/vlm-benchmark/vlm-cli-json-1/`.
Acceptance requires a failing baseline support demonstration, mocked schema/failure/Unicode
regressions, unchanged default-wire tests, all applicable no-fitting suites, a warning-free
solution build and replay of the 28 closed standard-protocol runs. No new live calls,
training, model promotion or specialist decisions belong to this follow-up.

### Optional authenticated local endpoint follow-up

VLM-10 is verified: 137 CLI tests pass with both fitting tests excluded, 76 independent
score-only checks pass, the solution builds without warnings/errors and all 28 closed
legacy reports replay byte-identically. Its baseline is frozen before this separate scope.

The [credential review](.artifacts/vlm-benchmark/vlm-cli-json-1/c/auth-gap-review.md)
identifies a concrete interface gap: the existing provider supports environment-referenced
bearer credentials, but the standalone VLM CLI cannot select that reference. VLM-11 adds
only an optional `--credential-env NAME` inference argument, using a bounded portable
environment-variable name. Omission remains keyless; no common token variable is read
implicitly. The CLI never accepts, stores or prints a token value and does not inspect real
credentials during this work. Validation rejects malformed references before output or HTTP.

The existing provider supplies header-only authorization and response-echo redaction.
Missing credentials must produce recorded configuration failures without HTTP or keyless
fallback; 401/403 remain failed attempts. Body hashes exclude headers and must remain
unchanged when only the credential changes. Authentication receipts contain only the
explicit nonsecret reference and method. Scoring discloses credential-redacted outputs,
which are no longer exact served text, while retaining every row and failure denominator.
Legacy keyless and unredacted report bytes remain unchanged. Offline validation/scoring
neither accepts a credential argument nor resolves environment values.

A owns CLI wiring and new mocked tests; B/C review secret handling, receipt compatibility
and failure accounting; root owns help, documentation, shared plans and integration.
Artifacts use `.artifacts/vlm-benchmark/vlm-cli-auth-1/`. Acceptance includes compiling
unsupported-option baseline evidence, dummy-token mocks, full applicable no-fitting CLI
regression checks, independent review and unchanged legacy replays. No live authenticated
service changes or requests, training, new dependencies or AI/Evaluation behavior changes
are part of this scope. Defer if the slice requires broader transport changes.

Security review identified a prerequisite exception to the transport freeze: JSON escapes
inside the model's transcription object can be decoded after the transport's existing
one-layer credential check. First reproduce that path with a dummy token. If confirmed,
A may make a narrowly scoped redaction correction that checks the assembled model-content
string layer and redacts the whole content/wire on an encoded credential echo. Preserve
the original captured-byte digest and redaction flag; do not repair JSON, add unbounded
recursive decoding or resolve credentials during offline scoring. Require fail-before
evidence, split-SSE/truncated-prefix/ordinary-Greek controls, independent B/C review and
the full applicable AI suite. No actual credential values are inspected. Broader transport
changes remain out of scope, and the Evaluation library stays unchanged.

VLM-10 and VLM-11 are complete and archived. The Release build passed with zero
warnings and errors, and all 30 compatibility reports replayed byte-for-byte. The
extension handoff records the regression evidence and remaining live validation gaps.
[Extension handoff](docs/handoffs/vlm-extension-2026-11-04.md).

The earlier extension ended with an unresolved UI timeout. The subsequent nine-call
Debug trace measured effective image grids and encoding token counts on its synthetic
fixture. Reviewed Greek references remain the prerequisite for natural geometry
comparisons under VLM-04. [Debug trace results](docs/evaluation/vlm-09-debug-trace-2026-11-04.md).

### Synthetic VLM follow-up after the runtime trace

The completed VLM-09 trace measured backend token grids and encoding counts on all
nine registered requests. The operator chose Debug as the retained app preference.
The geometry audit joins those measurements to earlier transcription results and
reports where individual lines drive aggregate changes.
[Runtime trace](docs/evaluation/vlm-09-debug-trace-2026-11-04.md) ·
[Paired geometry audit](docs/evaluation/vlm-geometry-paired-offline-2026-11-04.md).

The crossed grounding diagnostic holds pixels fixed while changing the supplied
OCR hint. Its 81 requests cover two generated uppercase text lines and one blank
with three models. A separate glyph study tests six single-character contrasts
in two fonts and two carrier contexts. Preserve its first layout and its
spacing-focused follow-up as distinct versions. No VLM condition has been selected
for reviewed material.
[Crossed grounding report](docs/evaluation/vlm-crossed-grounding-2026-11-04.md).

The correction-effort protocol and offline dry run define the custodian and editor
workflow, including missing assignments and manual fallback. The natural study
still requires specialist-adjudicated references and geometry, a matched comparator,
and a named custodian for confirmation data.
[Reviewed-run preflight](docs/evaluation/vlm-reviewed-run-preflight.md).

The follow-up completed 1,481 synthetic request slots across registered studies.
The shipped JSON profile passed the repeated compact blank on both tested models.
Compact glyph results and the matched hint controls retain their individual
denominators and expose the limits of these synthetic fixtures. The P46 intake
checker is ready for attributed human returns.
[Two-hour benchmark handoff](docs/handoffs/vlm-two-hour-2026-11-04.md).

### Four-hour VLM continuation — 2026-11-04

[Four-hour handoff](docs/handoffs/vlm-four-hour-2026-11-04.md) links generated
blank and contrast studies, script-profile triage, and the three-model
word screen. All four registered visits stopped at the idle preflight. Keep reviewed natural evaluation behind VLM-04/06/07. Review
rights and adjudicate crop geometry and diplomatic targets before freezing the
baseline and resampling independent physical units.

### Overnight todo execution — 2026-11-04 to 2026-11-05

The authorized window runs through 05:00 CST. Parallel owners handle NT-20
lifecycle measurement, NT-02/NT-10 source and handoff evidence, and manuscript
or papyrus intake reconciliation. The integrator first rehearses read-only
reference-tree inventory and public-format import into a disposable local
store. Preserve source bytes, explain every skipped record, verify recoverable
backups and keep scholarly acceptance separate from import parity. Further
engineering slices use focused regression tests and isolated fixtures. Review,
confirmation, permissions and release gates retain their existing owners.

The overnight NT-20 mitigation check also compares the number of live wrappers
and exact inference outputs for project recognition. Existing project routes
construct an unused verified package model and reload its weights for each
surface. Test ownership before changing the routes, then verify one
package-scoped instance is disposed on completion or failure. This reduces
repeated module construction within a job and leaves the dependency-level
correction as a separate gate.

A read-only PAGE layout comparison slice exposes the existing greedy vertical
IoU and center-distance metrics on an explicit pair of PAGE documents. Require
matching declared image frame names and dimensions and usable line geometry.
Record the metric, threshold, geometry policy and input hashes. Keep the
paired metric contract separate from real-image adjudication, reading-order
validation and model training.

The overnight engineering candidate passed a zero-warning Release build,
1,113 non-fitting C# tests and 84 Angular tests, with one existing C# skip.
The [handoff](docs/handoffs/overnight-todo-2026-11-05.md) and archived completed
items distinguish mechanical corpus verification, scholarly acceptance, code
regressions and package checks. The frozen two-worker soak completed all
68 jobs and 1,632 generated imports across eight hours and fifteen minutes.
A separate burst exercised the final packaged candidate. Native dependency
retention, measured API contention limits, remaining shared-workspace policy,
reviewed Greek labels, image permissions and cross-platform acceptance stay open.

### Overnight uncommitted-change review — 2026-11-05

Review the overnight diff and retained handoff in disjoint API/worker/storage,
geometry/layout, scholarly interchange, and backup/bundle/migration scopes.
Reproduce each concrete defect before changing it, preserve focused regression
evidence, then verify the integrated candidate with fitting tests excluded.
Archive completed corrections and retain externally blocked acceptance work.

The [overnight review](docs/handoffs/overnight-review-2026-11-05.md) corrected
export publication and metadata, timestamp rollback selection, atomic job
quotas, project-job access, creator idempotency collisions, editor response
races and line-order targets, Gray8 threshold equivalence, and TEI uncertainty
projection and license-loss accounting. Combined verification passed the
zero-warning Release build, 1,131 selected C# tests, 93 Angular tests and six
script tests, with one existing C# skip. Fitting fixtures were excluded.

### Specialist-independent execution through 13:00 CST — 2026-11-05

Starting from 4138126, parallel work covers project-job and event-stream
reauthorization, an optional worker job budget with measured process-recycling
bounds, and a finite interchange validation slice. The integrator owns explicit
capture relocation for restored projects, requiring recorded SHA-256 or a
readable original byte source, preserved native IDs/text/geometry, and durable
relocation provenance in the same saved project. Use generated fixtures and
existing authorized checkpoints for engineering evidence. Keep scholarly
adjudication, new accuracy training and model promotion behind their gates.
Reserve time for independent review, integrated tests, packaging and final
archiving before 13:00 CST (19:00 UTC).

A second finite collaboration slice makes review summaries and adjudication exports
revision-specific: prior decisions remain in history, while current acceptance,
disagreement and reviewer counts must refer to the currently selected L1 revision.
A correction's origin is counted separately from review of the corrected text.

The integrator also owns the line editor's same-line pending-response guard:
acknowledge the submitted text only, keep any later edits and crash-recovery draft,
serialize revision submissions through reconciliation, and refuse review acceptance
of an unsaved displayed draft. Use delayed HTTP observables to demonstrate the
lost-edit failure before correction. General metadata refreshes must retain drafts.

Provider resource controls are another independent engineering slice: the singleton
registry currently constructs a fresh adapter per lookup, resetting configured call
and spend counters; spend preflight also does not reserve concurrent requests.
Retain one thread-safe adapter per registry configuration, atomically reserve an
estimated allowance for every outbound attempt, settle reported final usage and
conservatively account for unknown failed attempts. Keep accounting process/session
scoped and distinguish configured estimates from actual provider billing. Exercise
registry lookup, concurrent calls, retries, malformed responses and missing usage
with in-process HTTP doubles; make no hosted calls or price assumptions.

External-worker progress needs a concrete end-to-end check: the current SSE event
bus is API-process-local, while standalone workers update SQLite directly. The
integrator will make active SSE streams observe the authoritative persisted job at
a bounded interval, emit status snapshots without inventing durable event IDs, and
close after an observed terminal state. Preserve membership reauthorization before
replay/delivery/idle observations, preserve advisory bus replay and add cursor
validation. Test independent store writers and already-completed jobs after an API
restart; do not claim a durable intermediate-event log.

The native AI workspace integration discovered during shared-attribution review is
now an explicit specialist-independent slice. The missing single acceptance route,
JSON string wrapping and demonstration RevisionChain must be replaced in production
routes by persisted native-project source resolution, server-issued proposal records
and atomic provenance-bearing L2 acceptance. Parallel ownership and acceptance tests
are frozen in docs/tasks/native-ai-workspace-2026-11-05.md. No real model call is needed
for this work; use generated fixtures and provider doubles. Preserve source layers,
account/membership boundaries and all scholarly acceptance gates.

The integrator will replace the README's indiscriminate test command with an
explicit, reproducible engineering-verification entry point. Its registered suite
list excludes all six audited fitting classes and the ML/pilot training projects;
new test classes in the selected projects are still included. Preserve full fitting
suites as a separately authorized workflow. Add process-level checks that the wrapper
cannot silently drop its exclusions or overwrite earlier receipts. A CI example may
be prepared for maintainer review without activating hosting settings or publishing.

The native AI end-to-end export check also exposed unlinked L2 text being emitted
as apparent L1 by bounded TEI. The integrator owns a targeted loss-report guard:
reconstruct the generated line's two textual layers with the existing bounded parser
and report any mismatch explicitly. Do not invent scholarly span mappings or claim
lossless export of unlinked edits. The native AI service will add exact source-linked
editorial annotations for supported acceptances and keep unprovable cases blocked.

Packaging review found that README referenced an absent docs/release/packaging.md,
and root KNOWN-ISSUES retained source-relative evidence links. Include the existing
documentation tree (not the ignored corpus/artifact store) and rebase the root
known-issues links. Verify packaged schema/docs and hashes in the final artifact.

Current release-readiness audits found six advisories on pinned ImageSharp3.1.11 and
22npm entries (five high) in the frontend toolchain. A owns vendor-verified compatible
ImageSharp patch selection; root owns semver-compatible npm lock updates, coordinated
with B's browser checks. Retain before/after metadata, verify affected image/AI/UI
behavior, and keep frozen resource snapshots immutable. No automatic major upgrade,
new model execution or unsupported-platform claim is inferred.

The integrated current-source Release engineering gate passes1,512 C# cases with
one pre-existing live-Ollama skip; the build has no warnings/errors. The149 Angular
cases and production build also pass. Script fixture tests pass12/12 with the
necessary disposable loopback permission. These are engineering checks excluding
six fitting classes, not recognition-quality or release-security acceptance.

The next bounded NT-20 engineering task is shared layout-model ownership. Specify
one native network shared by threshold views, idempotent wrapper disposal and
last-owner network release; prove an alias survives another wrapper's disposal,
reject disposed-wrapper use, preserve failed-load cleanup and serialize disposal
against active inference/save operations. Exercise only random untrained fixture
packages and fixed predictions, never fitting. Wire API singleton/worker/CLI owners
to dispose their wrappers. Separate wrapper-lifetime proof from the unresolved
upstream native retention. Frozen resource experiments retain their older binaries.

The compatible npm patch refresh removed high-severity findings, then isolated
CLI-scoped glob/minimatch overrides closed the remaining16 moderate entries.
Actual consumer parity,149 browser tests and production builds pass on both
Node22 and26; the main toolchain now audits clean. Keep the override scoped to
its audited majors and remove it when upstream declares patched dependencies.
ImageSharp remains a separate security release blocker; the owner has been asked
for licensing/replacement direction and no enforcement bypass is permitted.

A reentrant subscriber can publish an event while another subscriber has not yet
received the outer event, despite the per-job Monitor lock. B will reproduce and
repair only this ordered-delivery gap with a FIFO publication drain, preserving
subscriber snapshots and explicit callback-failure behavior. Production SSE uses
nonreentrant channel callbacks; this is bus contract hardening, not evidence of a
new observed browser failure.

Next measured optimization: native AI bulk resolution currently rereads and
reparses each native project separately for every requested proposal (up to128).
A will register a generated resolver-only before/after benchmark and preserve
single-target, explicit-project, missing, duplicate, ambiguous and unauthorized
semantics. A one-pass candidate may index only requested IDs while scanning each
project once, retaining only bounded matches rather than loading all projects at
once. Do not replace the authoritative native service validation or transactional
permission guard. Require measured read/latency improvement and semantic controls
before adoption; avoid a new persistent cache or schema/index migration.

MAN-01 may advance through a bounded raster-integrity audit of the two existing
CC BY4.0-declared M02b/c publisher deposits. Root will preserve fresh publisher
metadata and complete archive checksums, verify every selected PNG against ZIP CRC
and PAGE dimensions, and detect exact byte/pixel duplicates across the archived
manuscript sets. Keep original source strings and geometry untouched. Acquiring
research audit copies does not clear upstream photograph rights for redistribution,
ratify labels, assign new splits or expose a fresh evaluation through inference.
Keep all84 pages source-exposed/intake-only and whole witnesses together. No model
loading, prediction or training is part of this work.

A structural P46 crosswalk identifies an actual TEI import defect: physical `lb`
markers nested in words or carrying `break=no` are folded, while verse `ab`
boundaries create spurious rows. R's correction design and fail-before fixtures
are approved at docs/tasks/tei-physical-lines-2026-11-05.md. Correct new imports to
source-order physical milestones; retain logical-ab fallback only when no physical
milestones exist, explicit contexts and safe refusal for cross-line alternatives.
Do not alter stored projects, source packets, prior training targets, frozen
rehearsals or review states. Matching source counts is not scholarly acceptance
and is not established as the cause of earlier recognition error rates.

Independent editor review found and reproduced a pre-existing same-line annotation
read race. A's latest-request guard prevents an older list/error from resurrecting
withdrawn alternatives or clearing a newer list. Both new controls and all151
Angular cases pass with the production build. The already frozen runtime package
predates this UI-only correction; its subsequent generated API stability probe
therefore claims backend coverage, not latest browser behavior.

The generated native-AI process probe is registered at
.artifacts/native-ai-process-soak-v1:1,000 issue/explicit-accept cycles at9-second
start cadence, one restart after500, fixed9,600-second wall cap, owned loopback
provider double only. Preserve original L1/source attachments/account provenance,
all receipts and exact counts through growth/restart. It runs after both frozen
worker comparisons finish and never calls LM Studio or a real provider/model.

Imaging review also found the general `Decode` path checking Skia dimensions only
after allocating the bitmap, unlike its bounded-preview path. Root will add
header preflight and ensure rejected decoded bitmaps are disposed, with generated
oversized-header/invalid-pixel fail-before cases and a valid boundary control.
This is independent of the ImageSharp replacement research and does not claim a
universal image-memory ceiling or remove the TIFF security blocker.

A final independent utility audit will address the remaining generic LabelCodec
backlog without integrating it into trained models. B owns fail-before tests for
UTF-16 splitting of supplementary characters, mutable caller/public mappings,
empty/non-progress mappings and multi-unit merge label collisions. Preserve
existing valid prefix-free cases and reject incompatible retained-unit merges
rather than inventing a checkpoint mapping. Run only the explicitly named pure
codec tests from the ML project; never execute that whole fitting project. R/root
will review the merge contract before adoption. No weights or training labels change.

Package inspection found that the actual framework-dependent runtime contains16
NuGet packages but ships only this project's LICENSE/NOTICE, omitting upstream
license/third-party-notice files available in the restored package cache. Root
will add an offline, deterministic runtime-package inventory and copy those exact
public notice files into the package before hashing/tarring it. Use only published
runtime `.deps.json` package entries; validate paths/symlinks and refuse overwrite.
Record nuspec license expressions, source metadata, hashes and unresolved notice
coverage without treating package-level metadata as a complete native SBOM or
legal redistribution approval. No remote license fetching, private key discovery
or SPDX-text substitution. Tests cover preservation, traversal, symlink escape,
missing metadata and fresh-output behavior. Keep ImageSharp and native-notice
release-review gates open where evidence is incomplete.

A's upstream-license research matches the exact PDFium native NuGet binary to an
immutable vendor release archive and recovers16 accompanying license/notice files.
Six managed package licenses are tied to nuspec repository commits. Promote those
public texts and a source/hash catalog under docs/third-party, preserving their own
terms and metadata discrepancies. They remain separate dated evidence: the offline
runtime inventory keeps its conservative review flags, four SQLitePCL package
versions lack an exact fixed-version source-license mapping, and no complete native
SBOM/legal attestation is inferred. Package verification must include the catalog
and exact copied bytes; no build-time remote fetch or third-party code is added.

Read-only GitHub GET evidence now confirms the public repository's main branch at
4138126 is unprotected, with no rulesets or registered Actions workflows. No remote
settings were changed. This is a confirmed enforcement gap rather than merely an
unverified state; policy and an inactive CI example do not impose required checks.
Reviewer/DCO/trusted-check activation remains owner-governed under the hosting
runbook, including the sole-maintainer review/bypass policy decision.

The actual final-CLI P46 replay confirms81 new physical rows and preservation of
old85-row projects, but exposes a pre-existing structured-language loss: explicit
header langUsage/grc and inherited text@xml:lang=grc survive only in the source
attachment; current native typed languages/export are empty. B owns a bounded
metadata correction, with generated fail-before tests and R's independent review.
Respect nearest explicit xml:lang, including an empty inheritance reset; keep
header-declared languages distinct from effective line language and never infer
language from glyphs. Preserve document declarations through native metadata and
export within the bounded profile. No old project/label migration or Greek
classification is implied. Reopen the product freeze only for this correction,
then rerun the central gate and register a fresh package after source stabilizes.
The436-file package remains verified historical evidence, not the corrected artifact.

Verification incident follow-up: a parallel agent omitted the required exclusion
filter in three Application and three API suite invocations. Those commands ran
generated layout fixtures (three40-epoch and three30-epoch fits), outside the
assigned non-fitting scope; no corpus/VLM training, accepted labels or promotion
resulted. Preserve exact logs and disclose this in the handoff and packaged docs.
The separate corrected-source engineering gate passes1,672 cases plus one existing
live-Ollama skip with the audited exclusions and zero build warnings/errors.

MID-35 adds discovery-time, test-only FittingFact/FittingTheory attributes to every
case in the six audited classes. Skip unless LEVIATHANTEXT_RUN_FITTING is exactly1,
before class construction (the API fixture trains in its constructor). A owns the
shared helper, four affected test projects and regressions; root reviews sentinel
default-skip/explicit-opt-in behavior without fitting. Keep the engineering filter
as defense in depth. This does not guard every mixed-ML or real-corpus Pilot class;
those projects remain excluded except the two pure codec classes. No production
runtime change, model, label, benchmark or new fitting run is part of this guard.
Repackage corrected documentation after verifying it, retaining older artifacts.

INS-01a advances Classical-period metadata preparation without scholarly decisions:
A will expand the existing15 conservative I01 candidates fully bounded500–323BCE
into a source-hashed object/date/material/edition/graphic/rights ledger. Read at
most15 official IIIF manifest metadata records; download no image, extract no
pixels and make no provider/model call. Distinguish edition terms, photograph
permissions and date chronology from Greek dialect/register. Preserve draft and
unresolved states, item notice conflicts, exact receipts and original source bytes.
This supplies a permissions/reviewer queue, not accepted image-aligned training data.

After the1,000-cycle native-AI soak, source inspection identifies an unbounded
managed root independent of the unresolved native-leak attribution: the singleton
JobEventBus retains full proposal.created payloads keyed by source revision, despite
no public proposal-event endpoint or browser consumer. MID-36 permits one narrow
source-freeze exception: A removes these unused proposal created/failed job-bus
publications and the controller's dependency, preserving durable native records,
HTTP results and every actual job-event replay/subscription behavior. Add generated
HTTP fail-before regressions and rerun filtered API/central gates before packaging.
Do not bound/delete real job history or claim this explains the observed hundreds
of MiB; fixed-size versus growing-history allocation/GC/RSS validation stays PERF-02.

**Verified integration snapshot, November5 before the13:00CST handoff:**
final non-fitting Release gate1,684passed plus one existing live-provider skip,
zero build warnings/errors; frontend151passes/build and26script regressions.
The final local osx-arm64 package has451manifest files, passes actual native AI,
PNG, language/P46, CLI/API/UI/worker and update/rollback checks, and preserves
all320registered input hashes,104packet files and the operator's default store.
The earlier1,000-cycle process run completes with restart/source/receipt checks
and clean exits, but its479/708MiB peaks keep resource acceptance open.
MID-36 removes a demonstrated unused managed log root; no total-RSS/native fix is
claimed. Forty-two verified checklist slices are archived in completed.md;
remaining action is in todo.md, including permissive Imaging replacement,
fitting/corpus/locked-test boundaries, resource/polling and job-retention work.
Greek review, rights, fresh confirmation, model/VLM acceptance, hosting enforcement
and broader deployment remain open. All new changes are uncommitted. The
[detailed project state](docs/handoffs/project-state-2026-11-05.md) records the
six accidental generated-fixture fits and corrective default guard explicitly;
the work period is not described as entirely training-free.

Late UI-01 review adds a concrete blocker after the final package build: local
capture filesystem paths are serialized unchanged and used as browser image URLs.
An owned generated-PNG check against that published API returns404 for the path,
while /ui/ returns200. No product source was changed and no actual browser
success is claimed. The [parallel capture-delivery brief](docs/tasks/local-capture-browser-delivery-2026-11-05.md)
assigns API/frame/resource ownership separately from client/blob/browser validation,
with independent security review. Implement authorized capture-ID delivery, source
identity/geometry preservation and explicit EXIF/TIFF/preview transforms before
calling the local full-surface workspace complete. This does not invalidate the
recorded archive/CLI/API checks; it prevents treating them as broader UI acceptance.

## UI-01 implementation assignment — 2026-11-05

The owner explicitly authorizes the UI-01 fix, parallel work and regression tests;
no fitting/training is authorized. A owns capture delivery Application/API DTO,
resource admission and authorization tests; B owns Angular authenticated blob
retrieval/lifecycle, capture/frame rendering and browser regressions; R independently
reviews security/frame behavior and runs generated HTTP/headless-browser acceptance.
Root integrates, runs the filtered engineering gate and reconciles todo/completed.
Existing uncommitted changes and frozen historical artifacts are preserved.

Approved contract: capture-ID-scoped GET
`projects/{p}/surfaces/{s}/captures/{c}/display` descriptor and `/display/image`
PNG. A versioned descriptor carries explicit source-frame ID, original raw source
size, recorded checksum availability/verification, separately observed source
checksum, derivative identity/checksum, preview size and independent exact scaleX/Y.
The image GET uses If-Match against the descriptor derivative ID (412 on mismatch).
No filesystem paths or client-selected source URI enter delivery requests, no
filesystem-root static alias and no native project/source/geometry writes occur.

Initial local PNG/JPEG policy: Skia raw stored pixel coordinates, normalized PNG
without EXIF orientation, at most16MiB encoded input/16MP/12000pixels per dimension,
preview at most2048pixels per edge/4MP, output at most16MiB, one concurrent decoder.
Check source hashes/dimensions and trustworthy header limits before raster allocation.
Cancellation is checked around native work; no hard mid-native CPU-time bound is
claimed. TIFF remains an explicit actionable refusal rather than entering the
unresolved full-frame fallback. Remote delivery is deferred without creating a
proxy or leaking credentials; existing direct remote viewing must not silently
regress, and incompatible/unverified frames cannot be edited as aligned geometry.

Authorization follows current project membership/account/local-mode policy and
is rechecked after expensive work before exposing buffered bytes. The client fetches
through authenticated HttpClient, creates/revokes blob URLs, cancels and ignores
stale visits/responses on navigation/key changes, and never sends keys to remote
image URLs. SVG overlays and edits stay in original source coordinates; previews
never replace native dimensions. Multiple captures show only frame-compatible
geometry. Capture-only surfaces require no layout or recognition first.

Acceptance includes meaningful fail-before tests, exact generated PNG/JPEG bytes/
frame and all8EXIF orientation controls, refusal/resource/checksum/race/auth tests,
actual generated capture-only HTTP delivery, frontend regressions and isolated
actual headless browser rendering/edit/save/reload/proposal acceptance where the
installed browser supports it. No user browser profile, real provider, corpus
labels, model training or LM Studio setting/model change is part of this assignment.


**UI-01 verified completion — November5 follow-up:** the final non-fitting Release
selection passes1,756 cases plus one existing live-provider skip with zero build
warnings/errors; Angular169cases and production build pass on Node22. Independent
HTTP18/18 and actual API-default-/ui Chromium16/16 pass, including source-unit
geometry save/reload, capture switching and L2 refresh retaining an unsaved L1 draft.
Both alias-dimension before failures, cached frame-adoption failure and default
hosting asset404 were corrected. Source bytes/native captures are not changed by
delivery; explicit generated geometry actions remain in source coordinates. No
training, new corpus accuracy study, LM Studio call, commit or push occurred.
UI-01 is archived; UI-02/GEO-01 retain bounded-format and explicit secondary-frame
API extensions. [Consolidated evidence](docs/evaluation/ui01-capture-delivery-2026-11-05.md).

## Overnight engineering assignment — November5–6, 2026

The owner authorizes maximum useful parallel work through **November6 05:00CST
(11:00UTC)**, starting November5 15:46CST. The previous no-training instruction
persists. No fitting, real-provider/LM Studio activity, new corpus accuracy search,
Greek decisions, rights approval, institutional contact, commit/push or publication
is part of this assignment. Preserve all current uncommitted work and historical
artifacts. `.artifacts/overnight-2026-11-05/registration.json` pins initial source,
ownership and deadline. Archive only measured/verified completed slices at cycle end.

Parallel first wave: A owns SEC-01 Imaging backend/dependency prototypes; R owns
independent pinned baseline/candidate format/resource/license evaluation; B owns
TEST-01 discovery capability gates and safe dataset partition loading. Root owns
GEO-01 capture-aware geometry API/client integration and subsequent JOB-01/PERF-02
work, disjoint from those files. Each owner uses isolated build outputs, preserves
negative evidence and proposes shared interfaces before editing another owner's
files. Exact six fitting exclusions plus the two pure codec classes remain the
engineering selection; no mixed ML/Pilot wholesale run is allowed.

SEC-01 retains all demonstrated Skia and fallback formats, first-directory/raw-frame
and checksum/pixel behavior. No candidate adoption until exact license/dependency,
compatibility and resource changes are independently reviewed. An advisory-free
graph alone is insufficient. TIFF bounds must precede raster/metadata allocation
where claimed; no new unbounded fallback or unsupported-format removal is hidden.

TEST-01 separates fitting/corpus/locked capabilities, skips before setup and ensures
train/dev loading never opens locked contents by default. Pure utility selection
remains unchanged; positive opt-in proofs use harmless sentinels/recording loaders,
never actual fitting or reserved labels. Deliberate public-loader safe defaults and
consumer migration require root's contract review.

GEO-01 first adds explicit capture/frame targeting for new line/region geometry,
exact region/frame and source-bound validation, optimistic guards and generated
API/frontend tests. Existing calls remain compatible where unambiguous; no
coordinate inference or cross-frame merges. Only then remove UI-01's temporary
primary-new-line restrictions. Broader mixed-frame ordering needs explicit subset
semantics with full-order preservation and stale-state guards before enabling it.

Later waves may register the existing PERF-01 worker comparison, profile native-AI
history growth and bound job replay/slow-client retention, with source-frozen
controls and owned-process cleanup. Resource comparisons use generated inputs or
already authorized inference-only checkpoints without reading reference labels;
no model-quality or upstream-native-leak acceptance is inferred. Final integration
requires filtered C#/frontend checks, independent review and concrete runtime
proofs. Owner-dependent governance/scholarly gates remain open.


### Overnight milestone — November 5, 22:39 UTC

TEST-01 and GEO-01 are complete and archived with their original task wording.
The filtered engineering gate passed1820 C# cases and18 intentional skips;
Angular174 cases and the independently API-hosted18-case capture-geometry browser
proof passed. No fitting, real corpus labels, provider calls or publication occurred.
See [capture geometry](docs/evaluation/capture-geometry-2026-11-05.md) and
[test boundaries](docs/evaluation/fitting-and-corpus-test-boundaries-2026-11-05.md).
Safe train/dev loading and nullable unloaded reserved counts are intentional API
behavior changes; legacy model JSON integer counts remain readable. GEO-02 retains
existing-line source-binding work; creation/order success does not close it.

JOB-01 is now implementing the [registered bounded event contract](docs/tasks/bounded-job-events-2026-11-05.md).
Two generated controls failed against the frozen old bus (10000 retained events
and idle-stream retention), before bounded counts/gaps were implemented. Final
resource/security/HTTP verification and independent review remain pending.
SEC-01 is still isolated: independently reproduced BigTIFF big-endian refusal and
associated16-bit alpha differences block adoption. A minimal pinned-source permissive
fork is a proof only; archive validation, performance and licensing integration
remain open. Work continues until November6,05:00 CST; no training is authorized.


### Overnight milestone — November 6, 00:31 UTC

GEO-02 is complete and archived after its independent source review,198 frontend
passes,14 actual generated browser/API checks and the current no-fitting gate:
1935 C# passes,18 intentional skips,zero failures. Compilation reports zero
warnings/errors. A prior Roslyn exit139 is preserved; unchanged source passed a
serial retry without an established crash cause. The narrow returned-pixel budget
backport passes14 cases; no dependency replacement is implied.

An independently found raw-recognition identity defect now has five fail-before
cases and eight identity regressions plus seven preprocessing controls passing:
long line prefixes no longer collapse into duplicate L0 IDs, valid long job IDs
fit native identity bounds, and unambiguous historical retry identity is retained.
Ambiguous histories receive a typed refusal without persistence. [Evidence](docs/evaluation/recognition-revision-identity-2026-11-05.md).

JOB-01 has70 focused backend/12 client controls and the central gate. Independent
managed retention plateaus are demonstrated; publication has a disclosed small
absolute cost. Eight fresh durable SQLite comparison processes verify full record
parity but show substantial shared-host variation, not universal throughput
acceptance. [Current evidence](docs/evaluation/bounded-job-events-2026-11-05.md).

SEC-01's224 primary resource visits preserve exact registered output/source
identity. TIFF Decode/Band CPU/allocation improves substantially, but full-frame
RSS is nonuniform and TIFF archive validation materially regresses time/allocation/
RSS. The archive migration and ImageSharp removal remain blocked; a streaming
validator is only a proposed next candidate. Associated16 source-equivalence
exceptions are approved with independent holdouts; gray-alpha remains explicitly
deferred. The production dependency still has six known advisories.

PERF-01 has a fresh current109-file worker baseline and a one-line candidate,
with the sole DLL/PDB difference and35 generated semantic controls passing per
variant. PERF-02's isolated request-local index passes93 parity cases per variant
and41 service/30 HTTP controls; complete API instrumentation, canonicalization and
registered long-run evidence are still pending. Neither candidate is adopted from
preparation evidence. Work continues to November6,05:00 CST with no fitting,
natural quality scoring, provider/LM Studio requests, commit or publication.

### Overnight continuation — November5–6,2026

Work continues in parallel until November6 at05:00 America/Chicago (11:00UTC), without training, specialist-label acceptance or real VLM/provider calls. Root integrates shared code and the board; independent owners maintain decoder prototypes, resource evaluation and the native-AI index comparison. Current main verification is1938 C# engineering passes/18 intentional skips and218 frontend passes. The retry-safe worker polling change is integrated with explicit negative recovery evidence preserved; the owner-scoped response-cache correction is integrated while whole-workspace/draft reauthorization remains open.

A separately sealed native-AI24-visit experiment began02:36:37UTC. Its1GiB sampled RSS cap,1800-second per-visit cap,1000 operations at one-second cadence, immutable10:00UTC deadline and cleanup reserve are fixed before execution. Other owners perform source review/preparation only during that measurement window; source changes are not verified or adopted merely because they are prepared. Detailed results and limits remain in the linked evaluation records and todo.md.

Source-only review during that campaign also identified two authenticated download links that bypass Angular's auth interceptor. The separate [export correction](docs/tasks/authenticated-export-downloads-2026-11-06.md) assigns disjoint page/view ownership and callback/HTTP acceptance. The proposed additive [principal discriminator](docs/tasks/principal-discriminator-contract-2026-11-05.md) is independently reviewed but isolated and untested; it is an enabling seam, not whole-workspace draft ownership. A [parallel workspace brief](docs/tasks/workspace-principal-draft-boundary-2026-11-06.md) preserves that larger boundary and its data-loss risks.

### Workspace continuity follow-up — 2026-11-06

After the retained-parser measurement window, implement the AUTH-UI-01 boundary in parallel from the existing workspace principal/draft brief. Root owns the additive principal namespace API, shared contract, integration and central gates. Instance A owns new coordinator/types/recovery-store modules; instance B (assigned after its current diagnostics) owns preserved editor/workspace integration. Independent evaluator reviews authorization, stale callbacks and draft preservation before adoption. Source-only preparation is allowed during resource quiet; no builds or generated workloads overlap measurements.

Namespace policy: expose an optional canonical nonempty UUID from explicit `LeviathanText:Auth:WorkspaceNamespace` configuration on fresh persisted-account `/me` replies. It is a nonsecret operator-assigned deployment/store namespace, never a credential/name/path-derived value and never auto-generated per request. Missing/malformed configuration yields no durable ownership capability. Local/bootstrap have no durable account namespace. This additive API grants no membership and changes no authentication policy or database schema. An operator must use a distinct UUID for unrelated stores/deployments; cloning a store with independent ownership requires changing it.

New owner-scoped recovery requires the complete namespace/account/project/line identity and stores text plus true base atomically. Preserve all existing ownerless legacy bytes without automatic import/reassignment/deletion. Missing namespace may keep the only mounted draft but must not manufacture durable ownership. Credential/access changes immediately suspend presentation, actions and background effects, with pending writes explicitly uncertain. Same-account resumption requires current network-only `/me` and selected-project confirmation; local/bootstrap/different account transitions quarantine prior work. Do not mark the full task complete from helper tests alone: require coherent before/after component tests, actual browser evidence, full frontend/production and safe backend gates.


### Continuation checkpoint — November6 07:15UTC

Current integrated frontend passes550 tests and the production Angular build. Actual default-API UI browser proof passes14/14 with a generated two-account name-reuse fixture, exact retained text/undo/geometry/order and late acknowledged-save preservation; all593 frozen inputs and owned-process cleanup close. The actual request storm from an accidentally tracked credential effect remains preserved as a failed earlier run and is fixed by a bounded reproduced regression. Historical fixture migrations retain original source/assertions and explicitly document stronger ownership/unknown-receipt semantics; they are not a claim that old cached access or duplicate retry behavior remains allowed.

Continue three independent engineering tracks before the05:00CT deadline: (1) isolated A21 archive-resource qualification after223 exact compatibility controls, preserving the older slowdown and all source/mode/flag oracles; (2) a fixed generated native-storage and actual-editor responsiveness/capacity study with honest persistence failures and no journal deletion; (3) opt-in worker automatic renewal using the existing ClaimId, bounded one-attempt CAS and an independently owned peer connection. Instance R prepares engine/adapter/renewal source in an isolated mirror; instance B owns independent actual blocked-handler/stale-claim/process tests, while instance A owns the journal study. Root owns shared contracts, actual metric quiet approvals, integration and final gates. No fitting, corpus scoring, real model/provider calls, commit/push, publication or machine settings are authorized by these engineering experiments. Full workspace task closure still depends on explicit unknown-receipt/legacy/branch/compaction/durable-geometry workflows; preserving an unresolved draft is not resolution.

### Unplaced native reference recovery — NATIVE-REF01

A generated journal-study fixture reproduced an existing data-preservation defect: NativeJson.Save writes default optional NativeLine.RegionId/FrameRef as `col-`, but NativeJson.Load rejects it. ProjectIntegrity explicitly permits default unplaced references; no invented region/capture should be assigned to repair them. Root owns an isolated narrow converter/test change for NativeLine.RegionId, NativeLine.FrameRef and NativeRegion.FrameRef only: JSON null represents default, exact legacy `col-` is recoverable absence in these three fields, and every valid ID remains unchanged. Required identities, global EntityId.Parse/JSON strictness, required field presence, malformed near-misses and source geometry remain unchanged. Capture actual Save→Load failures and source immutability first, then test legacy recovery and repeated canonical roundtrip, store reopen/backup behavior and required-ID refusals before main integration. No automatic database rewrite or source-image/frame assignment is authorized. Keep current measurement packages frozen; prepare in an isolated mirror while those packages run.


### 2026-11-06 07:46 UTC continuation

The full Angular suite passes550 and the actual API/Chrome workspace proof passes14. The next finite workstream is the sealed journal baseline (four nativeStorage cohorts and128 trusted editor events), independently reviewed with exact owned cleanup. All other CPU workloads pause during observation; source/test preparation continues in parallel. Native unplaced-reference baseline9FAIL52PASS now has an isolated narrow61PASS correction, pending independent LocalStore/backup proof and main integration. Worker automatic renewal has16 independently authored controlled passes; actual independently observed SQLite process proof is still being registered. Main default renewal stays off. After journal closure, transport owner A proceeds on AUTH-SSE-01 from the header-authenticated stream brief; root and R retain integration/independent-review ownership. No training, real providers, reserved-label scoring or hosting/commit changes.


### Recovery and native ownership follow-up contracts

The authoritative mutation receipt brief is proposed and unimplemented. It binds stable account/namespace, exact target/payload and operation UUID, requires atomic revision+receipt publication with a reviewed schema migration, and keeps absent/legacy receipts unknown. It splits backend transaction work from independent client/lost-response verification. No current uncertain write is replayed or cleared. The exceptional bitmap ownership brief separately scopes inner factory failures, forbids unsafe OOM stress and requires honest labeling when only extracted control flow can reproduce a failure. These are future gates, not closures of current source/retention or scientific limitations.

## November6 final integration checkpoint (working until05:00CT)

Current safe engineering-v9 passes2204 C# tests with18 intentional skips and zero build warnings/errors; current whole Angular suite passes639. Production initial assets total506787 bytes against the unchanged500000-byte warning budget. The current API-hosted browser validates38 functional checks and1118 unchanged registered inputs, including protected raw jobs list/snapshot failures and stale-request credential pinning. Current GET401/403 invalidates shared authority; Reader enqueue403 is local, and enqueue401 invalidates authority. All browser-owned processes/stores are closed with explicit restart-escalation evidence.

Bounded DERIV-02a destination cleanup and AUTH-JOBS-RAW-01 are archived;188 completed checklist entries are recorded. Broader DERIV-02 native/platform/resource qualification remains open. Worker renewal stays opt-in/default disabled; no unsupported rollout or hard native-wait guarantee is inferred.

The matched journal v5 experiment completes all8 visits/328 attempts but fails its preregistered512-scalar load gate (9.50% improvement versus10% required). Main journal source remains unchanged. Both bundle candidates also miss the unchanged initial-size gate; neither is adopted. ImageSharp replacement remains isolated:223 compatibility cases pass, but representative wall cost, resource/security/provenance and platform gates remain unresolved. No further fitting occurs after the engineering capability guard; earlier accidental synthetic-fixture fits and incomplete temporary-store cleanup are disclosed in the detailed state report. No manuscript training, scholarly scoring, real provider/LM Studio calls, hosting changes, commits or pushes occur in this work window. All81 Greek-specialist decisions remain pending.

The authoritative detailed snapshot and next priorities are [project-state-2026-11-06.md](docs/handoffs/project-state-2026-11-06.md). Preserve raw failed runs and cleanup receipts; do not turn preparation, extracted controls, requested-GC observations or historical counts into broader acceptance claims.

Final read-only review adds AUTH-RECOVERY-03 for untracked manual annotation/L2 outcomes, partial abbreviation commits and newer-form clearing. No broad unknown-write closure is claimed. A narrow engineering-runner fix now overrides inherited live-provider opt-in; two recording-double regressions, current TestPolicy18/17skip and Python7/7 pass separately from full v9. The completed archive contains189 entries. See the detailed report for the earlier accidental synthetic fitting disclosure and current exact scope.

Final bounded FORM-ACK-01 delivery preserves newer different form values across older successful annotation/abbreviation acknowledgements (actual original2FAIL+2controls → identical4PASS). Full643 frontend cases, production507074B initial assets and fresh38-check API/browser replay with1119 unchanged inputs pass; unchanged500000 budget warning remains7074B. Archive now190. This closes only value-equality form preservation, not manual uncertainty/partial-commit/shared-mutex/ABA receipt gates. Production source is frozen for final audits; no new runtime starts after10:45UTC.

Timebox closed November6 at05:00CT/11:00UTC. Final source/documentation audits complete; no runtime remains active. See the closed detailed project state and final verification receipt for exact scopes. No additional task is marked complete merely because the timebox ended. Changes remain uncommitted/unpushed.

## November6 uncommitted-change review and correction

New owner instruction: review the full uncommitted batch, fix discovered issues with regression coverage, work in parallel, and do not train. Root owns frontend authorization/cache/request/recovery/geometry/surface review, shared integration and boards. Instance A owns LineEditor/ProposalPanel review and bounded data-preservation corrections; Instance B owns API authorization, jobs/worker and AI transports; Instance R owns persistence, formats, imaging and application data/geometry corrections. These scopes are disjoint; shared changes must be coordinated before editing. Review includes untracked production sources, not only Git's tracked diff. Preserve existing work and before-failure evidence; no commits, provider calls, scientific scoring or training. Serialize shared .NET builds; use the audited engineering entry point or inspected exact focused class allowlists with all four experiment/live-provider flags off. Root runs current integrated checks after fixes, then records findings, acceptance and remaining limitations in todo/completed and a new review handoff.


### November6 review acceptance

The uncommitted-review correction is verified: engineering-v2 passes2288 selected C# cases with18 intentional skips and0 build warnings/errors; final whole frontend680/680, Python27/27, actual npm consumer checks and production AOT build pass. Current initial frontend assets total517251B against the unchanged500000B warning budget. No current hosted-browser replay is inferred from the earlier05:00CT38-check proof: this review uses actual API/SQLite regression tests and current component/composed DOM tests. The full [review handoff](docs/handoffs/uncommitted-review-2026-11-06.md) records fixed findings and qualified before evidence.

Manual-operation admission/recovery is a bounded partial delivery under AUTH-RECOVERY-03: recoverable original-scope ancillary evidence blocks replay, partial L2 IDs are preserved, and shortcuts refuse differing/unknown L2 history. Existing merge=true with null parent supplies expected-empty concurrency; known parents use strict append to preserve scalar link ranges. There is no general receipt lookup/adjudication, atomic two-request expansion, durable proposal packet or universal unsubmitted-form recovery. Restore null-container validation is read-only and scoped; additional required scalar/object/reference integrity remains NATIVE-VERIFY-03. Scientific training, real providers and specialist adjudication were not performed. All changes remain uncommitted and unpushed.


## November6 TranscriboQuest/minuscule intake and Source Library reproduction

Owner authorizes mining TranscriboQuest2025 latest17062972, TranscriboQuest2024 latest13758190, and Greek minuscule NFC15838142/NFD15837901, plus reproducing Source Library OCR-Eval23678708 (confirmed explicitly). Root owns integration, boards and benchmark reproduction; parallel resource/model/protocol owners audit disjoint reports and artifact directories. Acquire pinned public originals with checksum/rights receipts; inspect archives before extraction and preserve source Unicode and coordinates. Conflicting or unresolved image rights remain quarantined and no source transcription becomes an accepted label. Statically inspect recognition weights without executing deserialization.

Reproduce the published evaluation offline first, preserving withheld references and every failed slot. Record exact metric/normalization, exposure and canonical/noncanonical differences. Any LM Studio replay is a separately frozen local reproduction with its own model, prompt, runtime and denominator; it cannot impersonate unavailable historical providers or establish manuscript acceptance. Use the existing local model packages where applicable, one inference stream at a time, bounded requests and unconditional owned-model cleanup. Leave the owner's Debug log setting unchanged. No training, fine-tuning, specialist adjudication or model promotion.


Source Library replay preflight stopped before model loading: current source URLs changed byte lengths and at least one image's dimensions. Preserve that failed attempt. Offline scoring uses the intact pinned deposit; inference now explicitly uses a separately frozen current-source snapshot, with all44 image hashes/dimensions and drift counters. This is a local reproduction arm, not verified equality to historical image inputs. No resizing or silent replacement of published metadata.


### Source Library owner scope update — Greek39

Owner selected13Greekpages×3repetitions instead of the broader132-request local replay. The first13Greekrequests all completed normally. Root sent SIGINT only to verified owned runner PID19842 while its first non-Greek request was active; owned model unloaded and both the runner and an independent `lms ps --json` returned an empty model list. Preserve the raw ledger unchanged. A separately hashed resume ledger records the known operator interruption as Cancelled (completion unknown, no retry), with an explicit correction receipt.

The continuation retains all132 original ledger rows for provenance and selects only39Greek slot IDs;13completed rows are inherited,26pristineNotAttempted Greek slots remain eligible. Non-Greek outcomes stay out of the selected quality denominator. Freeze the reviewed runner, scope reason, parent plan/ledger/image hashes and new serving identifier before resuming. Images, Unicode prompt, temperature/top-p/seed, context and output cap remain unchanged; client implementation and model reload are recorded serving differences. Do not turn these into uninterrupted-session repeatability or historical-provider equivalence claims. No training or accepted labels.


### November6 resource/Greek benchmark closure

All four requested resources are acquired and audited, with original bytes preserved. Source counts/rights, two cross-source papyrus identities and model-alphabet coverage are documented; no labels accepted. The final [Source Library reproduction](docs/evaluation/source-library-reproduction-2026-11-06.md) scores1,401of1,724 archived observations (all539Greek; eight non-Greek references still unavailable). It executes the selected39Greek requests through localQwen3-VL8B:39normal completions,30aligned outputs/ten printed pages, manuscript0/6; conditional normalized98.57% and windowed98.32% do not measure diplomatic full-page CER. All thirteen page outputs are byte-identical across three repeats, including consistent alignment failures. No memorization-subsidy or P46-improvement claim.

Actualcleanup is complete and independently verified with no loaded models. Debug stays unchanged. Parent13responses and every out-of-scope row remain exact;39request/response hashes verify. Currenttools pass40Python+41Node tests and21independent actualclosure checks. No training, model promotion, product-source change, commit or push. DATA-TQ-01/MIN-01 andVLM-SL-01/02 are archived; rights, profile, exact-model-compatibility and Greek-review gates remain open. SourceLibrary's two manuscript pages are one1555witness and the selectedsubset has no papyrus/inscription images, so the original reviewed-corpus acceptance gates still apply.


## November6 manuscript VLM failure investigation

Owner requests investigation of the two Source Library manuscript failures, concrete next-run improvements through LM Studio, and a statement of lessons learned. No training. Root integrates evidence and owns todo/project-plan; parallel text/scorer and image/runtime owners inspect disjoint reports/artifacts. This phase uses existing frozen images, requests, responses, public references and logs; no new model calls or specialist adjudication are inferred. Separate measured content/word-alignment errors, reference/profile limitations and proven vision preprocessing from hypotheses. Preserve original39-slot results and completed archive. Register a bounded next-run matrix with exact assets/settings/metrics/controls and stop criteria before further inference.


### Manuscript diagnosis outcome and next-run contract

The [integrated diagnosis](docs/evaluation/source-library-manuscript-investigation-2026-11-06.md) separates large measured lexical mismatch from unproven causes. Guard errors are73.17%/75.90%; even unordered word overlap cannot rescue them. The recorded4018/4032image tokens correspond to1568×2624/1536×2688 vision rasters from50.42/47.89MP source images. Images are upright/Greek-bearing, the correct projector consumed them, and outputs stopped at914/1055tokens below the16000cap. Transport, truncation, mere accents and order-only explanations do not account for the failure. Framing/resolution and model handwriting capability remain testable contributors.

A prepares a new separately identified condition-manifest driver while B freezes source-bound full/GreekROI assets and public-reference containment; these scopes run in parallel. The first proposed inference screen is12slots (four natural pages and two blank families, two frames each), one repetition, fixed existing8B model/settings and alternating pair order. Preregister word/windowed-error, print-regression, blank and normal-completion gates before response inspection. If all gates pass, add24matched repetitions; cap total36 and report repeatability rather than independent confirmation. Larger vision-budget and32B-model conditions are separate later branches with installed-control/trace and resource/license verification; no undocumented flags or model downloads are assumed. TasksVLM-MSS-01–06 carry owners, dependencies and acceptance criteria.

Learned: full-resolution upload is not full-resolution vision; stable/HTTP-successful output can be wrong; conditional printed-page accuracy must not hide manuscript coverage failure; literal Greek fidelity and independent witness tests remain essential. Earlier thin-line padding results are not a universal full-page preprocessing rule. No new inference, training, accepted label or model promotion occurred during this diagnosis.


## November6 execution: SL-MSS-FRAME-1

Owner now authorizes executing the next-run proposal. Scope is the12-request matched full-page/GreekROI screen with unchanged Qwen3-VL8B/prompt/decoding, plus at most24matching replication requests only if every predeclared gate passes. No training, model promotion, larger-model acquisition or unsupported vision-budget change. B prepares exact assets/geometry and separate public references; A implements the independently identified driver; evaluator owns the pinned offline scorer. Root independently checks ROI containment/assets/contracts/tests, seals registration/resource limits, supervises actualLMStudio collection and verifies owned cleanup. Old39-request results and all original images remain immutable.

If any screen gate fails, finish reporting the screen and perform no replication. Unknown completion is never retried. Defaultpreflight/explicitexecution, freshoutputdirectories, oneownedmodel/one stream, actualvisiongridcapture,90-minute campaignallocationincludingprep/load withcleanupreserve,240-second requestbound,40MBinput/80MPdecoded/10MBresponse bounds and complete planned ledger apply. LeaveDebugunchanged. Optional follow-upbranches remain separate aftertheframingresult.


### SL-MSS-FRAME-1 outcome — November 6

The frozen 12-request screen completed normally in 341.61 seconds including model load and owned cleanup. All 12 logged image grids/request joins passed; independent native `lms ps --json` returned `[]`. Debug stayed unchanged. Engineering verification passed 62 Python and 62 Node controls, with no fitting. Cohort preparation, independent scorer/driver review and runtime evidence review ran in parallel; one inference stream used one owned 8B model.

**Negative screen; no 24-request replication.** IliadI crop windowed CER fell 46.15%→36.65% (9.50 points), word guard 73.17%→65.85%; IliadXIII fell 45.09%→39.27% (5.82 points), guard 75.90%→77.71%. Neither crop met alignment/35% guard or the 10-point gain. Both print-control pairs passed, though Hero lost 0.88 points. All four blanks returned explanatory English no-text prose, not empty output; this is an output-contract failure, not observed Greek fabrication. Fresh full-page outputs match the earlier baseline exactly.

Cropping allocates the same approximately 4,000 vision tokens to less source area and partially improves windowed manuscript recognition; it does not solve word substitution or establish literal accuracy. Retain every failure and all originals. Completed VLM-MSS-01–03 are archived. VLM-MSS-07 specifies a separate preregistered no-text prompt control, VLM-MSS-06 requires qualified line-band/diplomatic targets before scoring, and VLM-MSS-04/05 remain separate supported-budget/larger-model branches. No automatic next experiment, training, accepted labels or promotion follows this failed screen. [Full result/evidence](docs/evaluation/source-library-framing-results-2026-11-06.md).

## Two-hour continuation — November 6, 13:58–15:58 CST

The user authorizes two hours of actionable todo work, ending 2026-11-06T21:58:35Z. Root owns integration and a separately registered VLM-MSS-07 prompt-contract experiment, preserving the failed framing screen. Parallel scopes are VLM-MSS-04 supported LM Studio image-budget research and multiline trace extraction; SEC-01 permissive imaging replacement qualification; and NATIVE-VERIFY-03 bounded restore integrity. Each owner must read its existing brief, preserve uncommitted work and disjoint files, add meaningful regressions, and report concrete limitations. Only root dispatches any model inference, one stream/model with cleanup; no training, fitting tests, specialist adjudication, outward messages, commits or pushes. New inference requires frozen inputs/settings/gates and qualified tooling before collection. Root independently reviews changes and evidence, updates todo, and archives completed tasks at session close.

### VLM-MSS-07 prospective prompt-control criteria

Before inference, freeze the sealed framing cohort unchanged and two exact prompt hashes: original prompt, and original plus only `If no text is visible, return an empty string.` Two counterbalanced adjacent visits per stimulus produce24requests (12perarm), one repetition, same8B/projector/context/decoding and one ownedstream. All24must finish HTTP200/stop with actual strings. Candidate must produce actual ASCII-trimmed empty strings on allfourblank frames. On each of eight natural frames, candidate word-guard and windowed-CER loss may not exceed1absolute point vs its matched fresh original-prompt visit; full/cropped printed controls must remain aligned in both arms. A positive result qualifies only the narrow no-text output contract; manuscript35%guard/10point framing acceptance and scholarly/grounding gates remain independent and unchanged. No automatic trimming, repeats after failure, model promotion or training. Snapshot actual request/image hashes and all24imagegrids; use separately qualified multiline load extraction. Campaign≤90minutes with120secondscleanupreserve/240secondrequestcap and within this session's15:58CSTstop. Refuse foreign loadedmodels, preserve failures and independently verify ownedunload. Report every denominator and the original blank failure; do not claim this is replication of the rejected framing condition.

### Two-hour continuation: worker opt-in and restore correction

The bounded restore-only required-value/reference-kind repair reproduces eight checksum-valid forced-restore overwrites of both a healthy DB and its colliding image cache before correction. Focused115Infrastructure/35CLI controls pass afterward; root independently reviewed declared contracts and the audited full engineering gate passes2344tests with18intentional NotExecuted outcomes, zero build warnings/errors. This closes only the bounded required-value slice; broader graph/scalar/ancestry/range verification remains open.

The next authorized worker slice exposes the already qualified automatic renewal engine through explicit `--lease-renewal` and optional `--lease-renewal-interval-ms` (1–29999; default10000) against the existing30second lease. Parse/validate before opening store/images/models; default stays disabled. Preserve once/max-jobs, captured claim identity, drain/join, independent renewal connection and no automatic reclaim. Generated option and real bounded POSIX blocked-import/observer proofs are required. Broader overhead/native/platform/mixed-version rollout gates remain open.

### Required enum restore integrity: prospective bounded follow-up

A native runtime probe confirms that the global non-integer enum converter still accepts comma-separated known names whose OR result is undefined, on four required fields: revision layer, annotation kind, geometry-edit kind and review outcome. Numeric tokens/strings already refuse and must remain refused. The proposed restore-only admission adds Enum.IsDefined on exactly these four deserialized required enum values, without changing global NativeJson, optional metadata, scalar/geometry policy, schema, accepted known composite encodings or source bytes. Before implementation, reproduce checksum-valid forced-restore overwrites and register healthy/genuine-historical/known-composite preservation controls. Retain all source evidence and the earlier required-null/reference-kind repair; independently review the bounded guards and rerun audited engineering suites before closing this slice. This is restore admission, not forensic JSON normalization or full graph validation.


### Two-hour continuation: verified outcomes and remaining gates

Production restore admission now rejects scoped required null/reference-kind defects and undefined composites in four required enum fields. Twelve actual checksum-valid forced-restore overwrite cases were reproduced across the two phases and now refuse while preserving healthy DB/cache/source bytes; current/genuine-v7 known-composite controls remain exact. Explicit worker CLI renewal is implemented, default disabled, with observed same-claim renewal/drain. Final audited engineering gate passes2375tests/18intentional exclusions, zero build warnings/errors; no fitting/provider opt-ins leaked.

MSS-07 completed24normal requests and24independently bound image traces. Appending only the explicit no-text empty-string instruction yields4/4 actual empty blanks and8/8 registered normalized natural regression passes; six raw natural outputs changed and manuscript alignment remains failed. No product/default prompt, labels, training or promotion changed. The original twelve outputs repeat the framing baseline exactly. Runtime scripts pass124Python/141Node generated controls.

MSS-04 is blocked by an actual LM Studio `system.manage` denial to the guest client before model loading:0images/12NotAttempted, known load settlement, owned absence and independent nativeempty listing verified. The documented experimental SDK2.1 argument override/single-slot candidate and explicit owner-token-file wrapper/log guard are prepared and independently reviewed, but no8kcap application is claimed. Only an explicit owner-file handoff, fresh registration/resource admission and positive auth/credential-free-log/runtime proofs can activate that condition. Debug remains unchanged.

Direct Uppsala source/manifest comparison corrects the provisional zero-/one-based mapping to f.149r/149v/150r. Provider PDM and attribution were reverified; source JPEG pixels differ and originals/XML/labels/geometry/splits remain untouched. Greek/rights/model-exposure gates remain separate.

The existing V17/A21 imaging migration branch remains primary. Separate standalone qualification supplied independent fixtures/oracles and an owned-source race correction, but its12visit resource screen failed (higher allocation/RSS and slower QOI/TGA/PPM). Those findings do not reject or replace the older optimized fork; preserve its own unresolved exact-binary/archive/resource/workspace/OJPEG/maintenance/RID gates. Production ImageSharp and its six advisories remain. Completed scoped records are archived (206entries); broad parent tasks remain in todo.md. [Detailed session handoff](docs/handoffs/two-hour-continuation-2026-11-06.md).

Session closure observed at 2026-11-06T21:59:05.015396+00:00: two-hour work window fulfilled; source/test/result pins verified, final backend gate2375passes/18intentional NotExecuted, script gates124Python/141Node,206completed archive entries, owned model absence independently checked. No training, accepted Greek labels, authenticated retry, product imaging migration, commits or pushes. Detailed state is in the two-hour continuation handoff; external authorization/scholarly and broader engineering gates remain open.

## LM Studio service update — November 6 after the two-hour session

The owner reports that LM Studio is now started at http://192.168.5.238:1234. Fresh read-only checks show HTTP200 model lists on both that address and127.0.0.1:1234, with native loaded-model listing empty. Keep the benchmark transport on loopback. The earlier guest system.manage refusal remains historical; perform one new bounded owned model-load permission check, no image requests/training, and unconditional owned cleanup. Preserve prior studies; any subsequent image-budget collection needs a fresh registration and source/resource admission.

The fresh check completed at 2026-11-06T22:27:12Z and again received `system.manage denied`. Its load settled, SDK/native owned absence and input closure were verified, and an independent native listing returned `[]`. Receipt: `.artifacts/vlm/lmstudio-readiness-2026-11-06/permission-probe-v1.json`. Server availability is confirmed; model-management authorization remains blocked. No images, training or log-level changes. Await an explicit owner token-file path; do not repeat guest loads.

## Owner-authorized authenticated budget trace — November 6

Execute the separately registered twelve-request trace using only the explicit owner token file, both single-slot arms and unchanged original sources/prompt/decoding. Fresh 90-minute bound includes cleanup. Keep Debug unchanged, unload only owned benchmark identifiers even on failure, independently verify absence, guard immutable logs before evaluator handoff, and record all failed/untouched slots. No training. [Admission and results](docs/evaluation/lmstudio-budget-auth-results-2026-11-06.md).

Authenticated trace outcome: the explicit owner token passed file admission, but its actual API client was denied `system.manage` before the first model loaded (22:59:15 UTC). Zero images/all twelve slots unattempted; no retry or training. Settled load, input closure and SDK/native owned absence verified; independent final listing empty. Debug unchanged. Guarded immutable logs and negative authenticated completion retained. Await owner confirmation of corrected token permissions before a separately admitted retry.

Refined blocker: guarded logs identify `guardPrivilegedConfigOverrides`; read-only installed token editor exposes general API access plus two MCP options, with no `system.manage` switch. Earlier token-permission advice was inaccurate. No further token is requested and no permissions changed. Qualify a documented LM Studio route for owner-controlled image-budget overrides or obtain vendor clarification; prospectively register any route change. Do not retry this denied override or treat it as an OCR/quality result.

Independent actual-run review completed: negative auth bindings, 18 guarded log hashes, all twelve untouched slots, known load settlement and final empty model listing verified. Negative runtime extraction makes no applied-cap/quality claim. [Independent review](docs/evaluation/lmstudio-budget-auth-actual-independent-review-2026-11-06.md). Scoped attempt is closed; supported override route remains open.

## Supported LM Studio image-budget route investigation — November 6

Owner requests the next engineering step. Inspect official current documentation/SDK source and installed public CLI/UI controls for an owner-supported image-budget route. Keep Debug/security/model defaults unchanged; no training or repeat of the refused privileged SDK config. Independently research CLI engine configuration while root inspects the model-load UI. Record exact supported fields, lifecycle/restore obligations and qualification gaps; any changed inference route needs prospective registration and runtime proof.

Source refinement: the former request wrote the privileged engineConfigFileContents field even with an empty value. Pinned official schema and installed SDK mark that field privileged, while argument-override metadata is ordinary. Register a single no-image owned-load diagnostic omitting only that unnecessary write, retaining explicit native engine-config-disabled admission and all cleanup/closure safeguards. [Diagnostic registration](docs/evaluation/lmstudio-budget-config-field-probe-2026-11-06.md). No claim the original denial isolates image-budget privilege.

No-image field-isolation probe succeeds with exact SDK/native readbacks, native engine-modefalse, known settlement, input closure and verified unload. Independent final listing empty23:18:29UTC. Removing only the explicit empty privileged engine-file write resolves the load refusal on this same token. Prepare a separately pinned version2 runner retaining native modefalse and all original12-request payload/budget/cleanup gates; do not modify frozen studies or claim8k/quality proof before actual grids.

Route-v2 continuation is prospectively registered with separately pinned minimal runner/auth copies and exact custom-value numeric log parsing. Root verifies51Node/43Pythoncontrols and actual defaultpreflight; independent actual no-image probe review passes. Fresh resource65%reportedfree/nativeempty. Final independent combined source gate precedes any of the12image calls; preserve original prompt, sources, bothslot1arms and all cleanup/grid criteria. [V2 registration](docs/evaluation/lmstudio-budget-trace-v2-registration-2026-11-06.md).

Corrected v2 trace closed after559.499s:8Completed/1Failed/3NotAttempted. All4krequests and both8kblanks finish normally;8kSimplicius reaches registered240sdeadline, so remaining8kHero/manuscripts are unsent. BothSDKunloads and inputclosure verified, independentnativeempty23:33:35UTC. Debugunchanged/no training. Partial cap/grid extraction under independent review; complete12gate remains false. Prepare separately registered timing/streaming diagnosis and fixed longer-deadline/material-order proposal; no adaptive retry. [Results and next steps](docs/evaluation/lmstudio-budget-trace-v2-results-2026-11-06.md).

Final independent v2audit: bothactualcaps4194304→8388608/all9admittedgrids verify; bothnormalblankpairs4018→8120(2.0209×), failedSimplicius4050→8165(2.0160×). No8kmanuscripts. Negativeauthcompletion and19guardedloghashes bind, bothcleanup/independentfinal/closuretrue; complete12/appliedBudgetProvenfalse retained. Root reverified independent input hashes. Supportedroute identified/fixed; timingdiagnosis remains nextopenwork, noextraimages/training. [Actual independent review](docs/evaluation/lmstudio-budget-trace-v2-actual-independent-review-2026-11-06.md).

## Overnight actionable todo work — November6–7, stop05:00CST

Owner authorizes sustained work until **November7 05:00CST /11:00UTC**, beginning about November6 18:34CST. Root integrates independent tracks: bounded VLM streaming/timing tooling and registered next study; native restore graph/integrity qualification; existing optimized permissive-imaging fork gates. Later independent frontend/resource follow-ups may use available slots. All existing uncommitted work is preserved. No training, accepted Greek adjudication, outbound messages, commit/push or token-policy changes. LM Studio stays Debug; all actual owned benchmark loads receive unconditional cleanup and independent final absence checks.

Each change needs a concrete issue/acceptance contract before implementation, relevant regression evidence and independent review. Do not adopt rejected candidates, relax frozen gates, score failed output as empty, silently resume prior ledgers or mix fitting tests into engineering. Root alone owns shared todo/plan/completed integration and actual LM Studio calls. Run the audited non-fitting engineering gate when integrated C# changes warrant it; coordinate builds to avoid racing artifacts. Freeze bounded new inference source/protocol/resource/clock admissions before images; reserve cleanup and reporting before11UTC. Completed scoped work moves to completed.md; broad scholarly/license/quality/platform gates stay open.

Session receipts: `.artifacts/overnight-2026-11-07/`; final handoff target `docs/handoffs/overnight-todo-2026-11-07.md`.

Overnight first integration: restore-only complete attachment checksum validation repairs ten reproduced forced-restore DB/cache replacement cases.26new/73focusedcompatible tests pass; root independent source/receipt review accepts narrow contract. Integrated audited gate2401passes/18intentionalNotExecuted,0failures/0buildwarnings/errors. ExactUTF8content is hashed chunkwise, no source/legacy normalization; unknownlegacychecksums remain unattested. [Evidence](docs/evaluation/native-backup-attachment-integrity-2026-11-06.md), [independent review](docs/evaluation/native-backup-attachment-integrity-independent-review-2026-11-07.md). Broadergraph/geometry gates remain.

Overnight UIintegration: removeunusedemptyrouter wiring only, eagerworkspace/owner/auth/nativeURLhistory unchanged. Initial517251→441306B below500000Bwarning, totalcodesmaller. Reviewedcandidate/integratedJSbytesexact, 686frontendpasses. Actual14CUA/APIvisits with12warmABBA yield+4msreadinessmedianwithin20msbound, no speedguarantee; query/reload/cleanupverify. [Adoption](docs/evaluation/remove-unused-router-adoption-2026-11-07.md). PERF-UI-01archived; deferredalternativeunadopted, broaderAUTHUIgatesopen.

Imaging checkpoint: root independently verifies all172 source/noticeZIP entries and exactheader-prefix provenance, plus17bound inputs for the separate6child/36route A22 extension. Preserve old233planned/231observed campaign negative and223exact prior outcomes. These source/functional checks do not approve valid-input refusal policy or productiondependency migration; all archivalresource/OJPEG/maintenance/license/RID gates remain. Newfork6 fresh-zero state workspace reuse is a separate isolatedcandidate. [Review](docs/evaluation/tiff-a22-and-notices-independent-review-2026-11-07.md).

Streaming continuation checkpoint: offline evaluator44controls plus independently rerun actual-collector recording transport qualify the new protocol; evaluator99f9de91 and reviewed runnerffe06391 remain frozen. Actual native admission observes models[] but35%reportedfree on64GiB, below registered50%; no token/model/image calls, no live study created. Record failed admission separately and continue engineering; no threshold relaxation. Fork6 observer-only functional registrationeef858e is independently bound after209 source/fixture hashes;223child fixed-oracle campaign admitted, not resource/adoption approval.

Stage1 authoritative receipt experiment closes isolated current-history engineering scope:56C#/27TypeScript controls plus16valid/7invalid independent binary-oracle cases pass, two same-key children return one receipt and are reaped. An actual .NET trailing-LF identifier acceptance is reproduced then fixed using absolute anchors; TypeScript already refused it. Independent source/transaction/evidence review passes. Preserve adversarial unmarked rollback negative with two historical acknowledgements/different revision IDs; no productionmigration/API/clientreplay or rollback-safeexactlyonceclaim. [Scoped results](docs/evaluation/authoritative-mutation-receipts-stage1-2026-11-07.md), [independent review](docs/evaluation/authoritative-mutation-receipts-stage1-independent-review-2026-11-07.md).

Recovery journal follow-up integrated: per-load completed ancestry memoization removes repeated ancestor traversal. Author2890/independent4327whole-result graph cases preserve all source bytes/reasons/quarantine; registered512short-record ABBA medians improve39.61%/42.89%. Full686frontend/buildpass, initialJS remains below500000. Scope excludes compaction/deletion/ownership/replay/browserlatency/memory. [Adoption](docs/evaluation/draft-lineage-linear-adoption-2026-11-07.md).

Next bounded product task: read-only, user-initiated export of exact owned recovery history, including all ambiguous/cyclic/incomplete branches without deletion or replay. Freeze16MiBpacketcap over existing512record/4MiBsourcebounds, preserve malformed/foreign/legacy refusal and fresh principal/line authorization. Root reviews store primitive before Angular integration; require generated boundary tests and disposable actualbrowserproof. [Contract](docs/tasks/workspace-recovery-export-2026-11-07.md).

Actual worker expiry follow-up closes finite functionalscope: two45sdefault10s/disabledCLIvisits pass12checkpoint/finalstate/cleanup/sourcegates withindependentreview. Failedv1collectorfieldcasing retainednegative; newv2fix has7controls andseparatelypositiveexecution. No productionchange orperformance/nativeMLwait/allplatformclaim. [Review](docs/evaluation/worker-cli-expiry-independent-actual-v2-review-2026-11-07.md). Digestprototype actualsemantics2044+null nowpasses/.NET10.0.9Arm64/workstationGC; measurementunexecuted, projectquietwindow beingadmitted.

SharedexactUTF8hash helper integration nowcloses scopedPERF-02a: independent60visit/5workloadscreen,2044+nullcases,185focusedregressions andfullaudited2418passes/18NotExecuted with0buildwarnings/errors. Earlierindex/RSSandinitialanalyzerwarningfailuresretained; API/serverGC/whole-requestmemorygatesopen. Beforecentralrebuild,166closedworkerinput/runtimefiles wereAPFScloned/hashchecked intoimmutablepreservationmapping, andjournal-onlybrowserbundlecopiedbeforefutureAngularbuilds. Originalstudyreceiptpathsarenotrewrittentocurrentbinaries.

OwnedtinyOJPEG fixture nativev2 completesbothregisteredcalls with exact768RGBbytes; native8imageactualdyld/UUID/hash/pixel/cleanuppeerreviewpasses. Strip-countsemantics/universalvalidity/security/RIDremainopen; overwrittenreference-stageledgerhasreconstructionhashonly,notindependenthistoricalsnapshot. Nextboundedwhole-path/A20proposalpending,noextra decoderusesauthorizedbythisresult.


## Final November 7 work-window state

Development stopped for the owner's 05:00 CST / 11:00 UTC deadline. A browser download wait requested for20seconds instead held the tool call for approximately31252seconds; control returned around11:30UTC. Subsequent actions only closed the owned tab, verified cleanup and wrote the handoff. The independently bounded disposable API had automatically exited0/reaped at03:17UTC. The download artifact is unverified and its isolated UI is not adopted. Do not claim uninterrupted overnight progress or completed browser acceptance.

Integrated source passes the audited non-fitting backend gate: **2418passed,18actualNotExecuted, zero build warnings/errors**. Main frontend remains686passed and441401initialJSbytes. Shared exact UTF8 hashing, attachment integrity, router removal and linear recovery ancestry are integrated; no training or accepted Greek decisions occurred. ReceiptStage1 and imaging forks remain isolated.

The actual LM Studio streaming study completed **12/12**, and its independent offline audit has complete=true/appliedBudgetProven=true, all12grid joins and both cap loads. Both manuscripts have normal8192responses and approximately doubled vision-token counts. All four original-prompt blanks remain nonempty. Actual quality scoring is not done; the new scorer has46generatedcontrols and still needs source/peer review and explicit offline execution. Trace models were unloaded, independent native listing was empty, sampler stopped and21credential-checked immutable log snapshots retained. Debug unchanged.

Recovery export has reviewed isolated code,24primitive/50historical and22focusedUI controls, a prior727frontend pass and450032bytecandidatebuild. Actual download and owner/revocation browser acceptance remain incomplete; no main export/LineEditor adoption or full732case integration claim. Product API digest/RSS and matched imaging resource/whole-path studies are prepared but unexecuted. Detailed current state, limitations, evidence and next steps: [final handoff](docs/handoffs/overnight-todo-2026-11-07.md). No commit or push.


## User and tester manual — November 7

Document the current integrated workflows separately from isolated candidates. The [manual](docs/handbook/user-tester-manual.md) covers disposable setup, image/coordinate checks, Greek input, revisions, annotation/review, exports, account boundaries and conservative handling of uncertain writes. Its human-help checklist assigns specialist P46 decisions, independent adjudication, browser acceptance, offline scorer review and owner/operator gates. Verify instructions against current source and packet documentation; no training or runtime experiment is part of this documentation task.

Manual verification: checked actual UI labels and ownership/recovery behavior against current source and operations, independently reviewed the specialist packet requirements, confirmed both local packet entry points exist, checked all 12 manual links resolve and ran `git diff --check` successfully. Documentation only; no product tests, inference or training were run. Human execution remains an open todo, distinct from publishing instructions.


## Tester preparation — November 7

The [separate preparation checklist](docs/handbook/tester-preparation-checklist.md) assigns the owner/operator/maintainer actions required before a tester handoff: named scope, exact dirty-build identity, disposable store/captures, namespace/accounts/membership, permitted fixtures, backup/restore/reset, actual preflight and evidence collection. Specialist/VLM assignments are optional separate tracks; ordinary UI testing needs neither adjudicated labels nor live models. Publication does not claim a ready deployment or authorize runtime setup. Verified checked-in proxy target and operations/account instructions; local links and whitespace checks pass. No runtime tests or training were run for this documentation change.


## Disposable tester environment preparation — November 9

Execute the tester-preparation checklist with training/corpus/locked/live opt-ins disabled. Freeze the dirty checkout, rerun audited backend and integrated frontend gates, then copy verified runtime/assets into a dedicated artifact environment. Use generated Greek fixture images/PAGE via public imports, named least-privilege accounts with membership and a stable unique namespace. Verify identity, image/coordinate reads, acknowledged save/reopen, annotations/retraction, review, exports and forbidden access; back up while stopped and rehearse fresh-target restore. Independently review the setup and retain exact receipts. Leave the environment locally launchable with private credential files, report templates and remaining human-help items. Do not load models, train, publish or use existing personal stores.


Tester preparation outcome: [local readiness report](docs/handoffs/tester-environment-2026-11-09.md). Current dirty checkout/runtime frozen; fresh backend2418passes/18exclusions and frontend686passes/441401initialJSbytes,0buildwarnings/errors. Actual generated-data public CLI/account/import setup,25APIchecks, exact native-ledger follow-up,12restore/exportchecks and browser image/save/recovery/concealment verified. Four-hour loopback API running against fresh restored session; protected credential files and safe fresh-target reset prepared. No training/providers/models/worker or remote listener. Owner still chooses tester/machine/session/contact and private key delivery; actual tester downloads/fonts/reviewer controls and all scholarly gates remain open. Reusable checklist links to execution report; no blanket checkbox acceptance.


## Tester noop worker — November 9

Enable a bounded owned worker against the exact active disposable tester profile, with empty model directories and all fitting/corpus/locked/live flags0. Confirm the two pending jobs are noop before dispatch, retain before/after evidence, and observe each completed status and stream events through the integrated UI without changing user browser drafts. Preserve a local worker launcher tied to the API session lifetime, document start/stop and update tester handoff. No training.

Tester noop worker outcome: both requested jobs succeeded/0retries; actual UI Watch shows job.completed for each. Shared worker/API assembly parity checked, worker clean exit0/reap/restart and duplicate-launch preservation controls pass. Repaired stale active API metadata left by a duplicate launcher; occupied-port guard preserves live session without touching drafts. Bounded separate worker now polls current disposable store; start/stop behavior documented. No production source changes or training.


## In-page tester guidance — November 9

Move sign-in before protected content and add a visible start-here sequence with anchors. Add contextual collection/surface/editor instructions, plain explanations of worker-dependent noop jobs and recorded experiments, and nearby recovery/export cautions. Preserve authorization, coordinates and all mutation behavior. Verify rendered guidance and existing frontend tests/AOT build, then publish a versioned web-only asset directory into the active disposable tester API with a reversible configuration change and browser proof. Preserve current database, jobs and drafts; no training.

In-page guidance outcome:688frontend tests and production build pass;446809initialJSbytes remains within budget. Independent source review plus actual live browser anchor/collection/surface/editor proof passes. Static-only publish retains original web tree and old hashed assets; no API/worker restart/store reset. The [report](docs/evaluation/in-page-guidance-2026-11-09.md) records scope, rollback and reload caution. No training.


## First-time tester walkthrough and visual polish — November 9

Walk the actual on-page workflow in a separate browser tab using generated/disposable data and a least-privilege test account. Record confusing or blocked steps before fixing them. Improve contextual guidance and restrained responsive styling without weakening authentication, mutating coordinates or discarding drafts. Parallel work owns global/app styling; root owns workflow repairs, meaningful regressions, build/test and reversible static deployment. Verify live desktop/narrow layout and core editing/annotation/search/export/job steps; record anything still requiring human help. No training/models/providers.

Walkthrough outcome: [report](docs/evaluation/tester-walkthrough-2026-11-09.md).701frontend tests and production build pass, live save/caret annotation/retraction/search/export-ready and image alignment verified. Empty collection/page, creation error, historical search and help-navigation dead ends repaired. Restrained responsive style passes390px overflow check after actual browser findings; viewport restored. Versioned static publish preserves old assets, all histories and current API/worker; generated line3 received an explicit test revision and annotation retraction. Download completion not independently claimed; no training.


## Parallel actionable todo work — November 10–11, 2026

Owner assignment: maximize verified actionable todo progress in parallel until **2026-11-11 05:00 America/Chicago (11:00 UTC)**. Start clock 2026-11-10 14:06 CST. Preserve the existing dirty checkout and all historical failed evidence. No training, provider runs, scholarly adjudication, external contact or rights assumptions are implied.

Initial disjoint tracks: streaming-study offline scoring review/admission; owned recovery-history download qualification/integration; PERF-02 finite metadata/build/verifier qualification. Root owns planning, integration, engineering regression and further native-integrity specification. Performance campaigns require an explicit cooperative quiet window after qualification; no competing resource measurement during parallel builds. Each scoped change needs reproducible evidence before completion. Broader parent gates remain open when only a subtask closes.

Run the audited engineering entry point (six fitting exclusions, explicit ML utility allowlist, fitting/corpus/locked/live disabled), frontend regression/build and relevant script controls. Record per-track source/receipt paths and limitations in a dated handoff. Archive completed checklist entries at cycle close. Check actual UTC clock throughout and stop development at the assigned deadline.


### Image-stage identity preservation — November 10

Reproduce first-match/all-match publication in image resolution and layout using generated real SQLite stores, then refuse ambiguous addressed surface/selected capture identities before side effects. Retain exact before receipts, share a narrow selector, preserve current first-capture/checksum/transport behavior and verify independent/full engineering gates. [Frozen scope](docs/tasks/image-target-identity-2026-11-10.md).


### Isolated high-bit dictionary conformance — November 10

Prepare and independently review the one-expression signed/unsigned DICT4 correction as a new isolated successor to fork6. Freeze Python-zlib oracle controls, preserve all original failed/functional/resource evidence and exact notices; qualify bounded owned execution before any managed probe. No production change or automatic adoption. [Scope](docs/tasks/tiff-high-bit-dictionary-2026-11-10.md).


### Current tester guidance refresh — November 10

Update the existing manual after verified recovery-download integration and mounted-form changes: distinguish operator-selected frozen builds, limited stored-history copies, unsent-only discard, revision fences and fields held only in the open editor. Preserve uncertain-write and scholarly gates. Verified all relative links and exact UI labels; documentation does not claim new browser execution.


### Physical fragment target preservation — November 10

Reproduce ambiguous object/surface and default-reference fragment writes on generated SQLite stores, then add narrow target checks before publication. Preserve existing request-list deduplication, unrelated graph evidence and forensic/restore behavior. [Scope](docs/tasks/native-fragment-target-identity-2026-11-10.md).

### Capture relocation target identity — November 10

After the generated collection rollback succeeds, test whether selected capture relocation can publish a receipt against a duplicate object, surface or capture identity. Preserve exact SQLite/native/source bytes on refusal, for dry runs and writes. Leave unrelated duplicate evidence, valid independent targets, location selection and checksum behavior unchanged. Verify against the old CLI path and audit the integrated gate.

### Authoritative receipt continuity experiment — November 10

Stage 1 admits duplicate historical acknowledgements after unmarked primary restore. Register an isolated Stage 2 with a separately retained reservation ledger that fences same-key publication across primary-only rollback, at the cost of burning a reservation on uncertain failure. Verify current positive receipt evidence, generated failure/restore paths, denial and capacity. Preserve the original negative case and explicitly retain simultaneous rollback as unresolved. [Stage 2 scope](docs/tasks/authoritative-mutation-receipts-stage2-2026-11-10.md).

### Stored project-version admission during restore — November 10

Verify the version column itself, when present, in every supported backup schema before a forced restore can publish bytes. Reproduce malformed existing legacy values and generated/nonwritable version columns; preserve genuine schemas 1–8 without a column and zero-valued rows repaired by normal open. Keep verification read-only and test exact healthy destination/cache preservation.

### Backup conflict-key admission — November 10

Check the exact SQLite conflict targets used by project, job, run, project-membership and presence writes before admitting existing backup tables. Compile fixed EXPLAIN statements on the read-only verification connection; never run a write or trust indexes by name. Preserve absent legacy tables the migrator creates and ordinary compatible unique constraints. Demonstrate forced-restore rejection and exact source/destination preservation.

### Offline workspace recovery packet inspection — November 10

Provide a bounded local read-only inspector for explicitly selected downloaded v1 history files. Verify structure and exact scope/key binding, hash the input and original stored records, and report branch tips, missing parents, cycles and pending-evidence counts without selecting a record or printing transcription contents. No browser storage, API calls, import, owner reassignment, replay or compaction. Test generated and prior owned Firefox download packets.

### Linear revision-history audit — November 10

Avoid rewalking every previous revision and rescanning every annotation for each revision. Preserve the audit's original direct-parent precedence, report order, duplicate first-occurrence semantics and exact source bytes. Compare generated cases to the former walk, including duplicate variants whose alternate parent returns to their own ID, actual cycles, missing parents and cross-layer links deeper in a chain. No restore-policy or mutation behavior change.

### Reading-order identity preservation — November 10

Test native region and line order writes when a touched ID is repeated outside the edited list or surface. Refuse before publication, preserve stale-order precedence, and leave unrelated duplicates untouched. Rebuild selected line slots from a single local index so a sibling-region collision cannot trigger an untyped first-match error. Use exact SQLite/native/version controls for direct and capture-frame operations.

### Cross-project entity-only route identity — November 10

Reproduce local/administrative entity-only surface, region, line and annotation lookup selecting the first of two projects. Require one matching project, return a typed conflict without identifying either project, and leave explicit project routes and existing membership policy intact. Test exact project/version preservation in both projects and successful unique-target compatibility.

### Editor fence for observed ambiguous recovery — November 10

Reproduce the line editor admitting new writes after loading a persisted owner-scoped journal with competing tips or invalid ancestry. For an observed ambiguous/invalid exact-owned journal, keep all raw evidence, refuse editor and proposal writes, retain read-only history/download and allow navigation away. Do not select a branch or change no-owner/unavailable-storage compatibility. Do not infer simultaneous-tab or server outcome guarantees.

### Offline current tester package — November 10

Freeze a local framework-dependent osx-arm64 candidate from the audited current backend source and exact reviewed frontend build. Resolve dependencies from the installed packs and existing package cache using an empty local feed. Generate a complete runtime/license/source-build manifest and verify a disposable CLI/API/worker smoke with bounded owned process cleanup. Do not publish, replace an existing tester environment, invite anyone or claim cross-platform/browser acceptance.

### Explicit relocation of checksummed legacy relative captures — November 10

Add an opt-in absolute relative-base argument to CLI rebind. Resolve only portable relative capture references under the explicitly selected old root, require a recorded SHA-256 for every selected relative capture, and verify destination bytes before an optimistic save. Refuse unverified relative identities and preserve remote/foreign paths and default behavior. Dry run stays read-only. Retain the exact original literal and explicit base in the versioned relocation receipt.

### Fence a mounted editor after an observed journal change — November 10

A real storage event for the admitted localStorage area and exact mounted owner/project/surface/line/layer scope, or a clear of that area, fences new writes. Preserve the current editor text/forms and prior stored evidence. Cancel owned line continuations without inferring rollback, retain original unconfirmed payload, and block new proposal work. Ignore unrelated storage events. Test observed events and ABA in generated Angular fixtures. Do not claim cross-tab linearizability, unseen changes, or actual-browser acceptance.

### Install from an existing local package — November 10

Add an opt-in existing package directory for local install and update. Verify the exact manifest and bytes into a fresh same-parent staging directory and smoke the packaged CLI before moving an existing prefix. Keep the source package and external store untouched; maintain timestamped rollback. Exercise tampered manifest/member refusals and a disposable real package install without rebuilding or fetching dependencies.

### Offline install rollback publication — November 10

Preserve the existing backup naming and local CLI verification. Test fixed
timestamp collisions and literal prefix matching in disposable directories.
Refuse an occupied recovery destination or a changed active directory before
moving the current install. Keep both the selected backup and current install
available on refusal. This is application file rollback only.

### Release manifest and archive sealing — November 10

Replace the package builder's whole-file hashing and separate host tar step
with bounded streamed hashing and an exact archive inventory. Record modes,
reject unsupported file kinds, and verify archive members against the
manifest before publishing. Verify deterministic generated packages and
refusal with an occupied output. Use the helper for a later disposable
candidate if the current engineering and frontend checkpoints are complete.

### Layout and project lifecycle authorization — November 10

Guard ordinary layout native saves with the selected project and live
credentials. Use only generated local PNG fallback for the before/after proof;
keep remote cache effects and individually authorized saves outside the claim.
Then assess explicit admin deletion separately from project creation, checking
the live role in the existing delete transaction and preserving its current
missing-project/status/dependent-row behavior.

### Pin a local package manifest at installation — November 10

Accept an optional trusted expected SHA-256 alongside an explicit prebuilt
package. Check that digest against the same bounded manifest bytes used for
staging, before running the staged CLI. Keep existing local package usage and
default source builds compatible. Test matching and mismatched pins, including
refusal with an existing install, then install the refreshed package under a
new disposable prefix using its sealed digest.

### Metadata-only model package admission — November 10

Use a shared package-local name policy before catalog and loader file lookup.
Refuse linked package entries and recognized file leaves during metadata
preflight. Test regular entries, ordinary Unicode/dotted names and generated
links without constructing a model or loading weights. Keep native model and
fitting gates separate. For existing staged registry downloads, stream the
SHA-256 check from the staged file instead of loading an archive-sized array;
verify the same digest, size, extraction and refusal behavior with offline
fake-response fixtures.

### Atomic API project creation and local import publication — November 10

Keep the API create response and native initialization while checking current
authority and inserting the project plus creator membership in one SQLite
transaction. Test deterministic revocation, fixed-ID collision, and rollback
on generated membership failure. Preserve the legacy CLI/raw store path.
Verify PAGE local-file import separately: same Admin admission at native
publication, same fixture and row on refusal, no claim about PDF/remote I/O.

### Local ABBYY output profile — November 10

Validate the emitted one-page ABBYY subset against a hand-authored test-only
schema with DTD resolution disabled. Exercise empty and populated output,
Unicode/escaping and a rejected structural mutation. Keep the importer
tolerant and retain loss evidence; vendor conformance remains separate.

### Preserve text in nested hOCR word markup — November 10

Use explicit word boundaries when character-level markup is nested inside
bounded hOCR words. Count each complete word text once, preserve the
existing single-space word join, and keep unsupported child loss evidence.
Verify exact generated Unicode text, direction and line geometry. Preserve
the historical fallback for documents without explicit word elements.

### Case-sensitive project keys in backup admission — November 10

Project identifiers distinguish case. Check present SQLite project ID-only
unique keys for the built-in case-folding collation before restore. Use
read-only index metadata and preserve other compatible indexes and legacy
schemas. Demonstrate baseline admission of a case-folding key and exact
candidate/source preservation on refusal. This does not infer all column or
extension expression semantics.

### Stored project payload columns in backup admission — November 10

Prepare a read-only SQLite statement that writes the same project payload
columns as stock project saves, without executing it. Refuse schemas with
generated name, contract or JSON columns before they can replace a healthy
store. Preserve ordinary historical schemas, exact backup bytes and the
existing version/conflict checks.

### Job cancellation and enqueue publication — November 10

Recheck the admitted credential, live role and applicable job project scope
inside a single cancellation transaction. Preserve legacy target resolution,
global behavior and terminal idempotence. Emit the advisory event only after a
committed state change; no worker rollback claim. Evaluate enqueue separately
because target binding, owner-specific quota and idempotency classification all
precede publication and must keep their established order.

### Writable auxiliary SQLite tables in backup admission — November 10

Extend read-only statement preparation to the known write columns of jobs,
accounts, audit, membership, runs, presence, invitations and edit sessions.
Verify that a present generated substitute for a required writable field
cannot pass restore admission. Preserve automatically supplied row identifiers,
absent migratable legacy tables and ordinary extension fields.

### Ambiguous local rollback timestamp — November 10

Two backup naming families can contain the same newest second. Refuse an
ambiguous latest recovery point instead of choosing one by filename order.
Verify exact retained current and backup contents, preserve list visibility,
and keep unique newest selection compatible.

### Local image provenance and offline bundle inspection — November 10

For new bare-image imports, observe bounded bytes in a private temporary
snapshot, hash those same bytes and read only metadata for dimensions.
Preserve malformed and oversized fallback behavior, original source path,
and cleanup; prove host permissions and faults before adoption. Separately
provide a read-only, no-extraction inspector for explicitly selected
project bundles. Report CRC, inventory and computed digests without
transcription contents or a source-image completeness claim.

### Reject prohibited XML before document construction — November 10

Use one XmlReader-based import parser with DTD processing prohibited and
external resolution disabled for PAGE, ALTO, hOCR, ABBYY, TEI, EpiDoc and
legacy detection. Preserve each parser's whitespace mode and retained
original markup. Return a fixed InvalidDataException for malformed or
prohibited XML; demonstrate benign declared-DTD/unresolved-content inputs
are rejected before content handling, without external resource access.

### Forensic native rescue inventory — November 10

Audit malformed top-level/object/surface list containers without selecting
or repairing rows. Preserve valid sibling evidence and avoid asserting
missing targets from the newly incomplete inventories. Rescue ZIPs contain
canonical native serialization, diagnostics and omission metadata only.
Extend separately to fragment and attachment inventories and required
geometry/language/tag containers. Never normalize stored evidence or claim
raw JSON lexical preservation.

### Receipt continuity after a coordinated restore — November 10–11

Keep the Stage 2 simultaneous-rollback failure as a control. Explore a
source-only model for an independently retained restore epoch. The model
must hold publication while replacing both stores, refuse operations from
earlier epochs after cutover, require exact workspace/owner/payload binding,
and never reinterpret an old intent as a new write. Test mixed store
generations, loss of the epoch authority, an active-writer cutover refusal,
and the remaining counterexample when all three histories roll back.
No production API, store schema, client replay or restore change follows
from this model.

### Overnight integration checkpoints — November 10–11

The [overnight handoff](docs/handoffs/overnight-todo-2026-11-11.md)
tracks verified source, generated actual commands, frozen package evidence
and pending acceptance separately. Extend the native restore gate through
demonstrated destructive cases while preserving compatible historical
inputs and exact evidence. In mounted work, distinguish dispatch known
not to have occurred from an unknown response and retain the original
scope, form and evidence through journal reentrancy. Continue source
qualification of the held heartbeat campaign; neither the earlier
partial run nor the one generated functional visit estimates overhead.

### Bind positioned output to source pixels — November 11

Use exact declared image frames for crop and automatic layout geometry.
Verify with generated distinguishable captures and compare persisted
geometry and source bytes. For one-page-per-surface PDF, omit and
report conclusively incompatible positioned text while preserving native
evidence and checking frame-consistent fallback dimensions. Audit
review-packet crops and the recognition pipeline separately; do not
run a model or assume a transform between captures.

### Disposable package and selective recovery verification — November 11

Bind the next disposable package to fresh backend and web test receipts
with exact declared source inventories before and after, then build,
seal, and observe its packaged loopback smoke independently. Keep
the earlier packages and their recorded evidence unchanged. Qualify
selective project recovery only on generated, quiescent copies: preserve
the exact other project and unrelated SQLite rows, native evidence,
source images, and cache. The verified generated proof does not define
a live restore or authorization policy.

### Current text in project QA — November 11

Exercise the profile report and project summary on serialized generated
projects with wrong-line, wrong-layer, missing, and ambiguous L1
pointers. Bind both displays to the same explicitly selected revision
as the editor and exports. Preserve the native bytes and unrelated
revision counts; run focused and integrated gates before recording it.

### Keep bulk editorial text in its own revision history — November 11

Check the existing CSV import API on a line with an L1 revision.
Exercise two successive L2 rows, including the first L2 revision.
Keep L1 as the declared current diplomatic text and use the revision
service's same-layer parent for the second editorial append.

### Stop bulk text import when write access changes — November 11

Bind the CSV API to the ordinary authorized workspace store. Check
authorization for each row at publication. Stop at a denied row:
if nothing saved, return the existing refusal; if earlier rows
saved, return their known counts, the denied logical record and
the number of later unattempted records. The project page should
keep the chosen file and distinguish this response from ordinary
success. No automatic replay or rollback is introduced.

### Disposable package checkpoint 5 — November 11

Use a fresh before/after source inventory and the existing audited
backend and browser gates. Freeze the build inputs, browser assets
and package payload before local offline publish. Independently
replay archive integrity, packaged smoke and a generated pinned
update and rollback, preserving all checkpoint 4 evidence. A
separate generated browser exercise may verify partial CSV
publication with controlled fixture-only membership loss.

### Validate the folded search query before reading history — November 11

Check generated marks-only and whitespace-plus-mark base queries
against both empty and populated revision histories. Return the
normal typed query refusal when folding removes all searchable
characters. Literal search must still match a stored standalone mark
at its exact scalar offset. Fold an accepted query once per search.

### Keep base case matching scalar-aware — November 11

Verify ordinary and final Greek sigma against a case-insensitive
base query, and verify the same rule for a supplementary scalar.
Use simple invariant case mapping after canonical decomposition
and keep literal search and stored scalar ranges exact.

### Refuse an invalid explicit transcription layer — November 11

The CLI must not fall back to an L1 write when an explicit layer
option is incomplete or ambiguous. Test the actual generated local
store before and after the command. The HTTP revision history
route should return the typed client error for an unknown layer,
while keeping its default and valid enum selection behavior.

### Refuse an unfinished quoted CSV before any row writes — November 11

Exercise the shared CSV parser through line-text, annotation and
review imports. If a quoted field reaches EOF without closing,
refuse the entire input before applying even an earlier valid row.
Keep quoted commas, embedded newlines and escaped quotes exact.

### Bind a returned review decision to the reading shown — November 11

Generated review packets will include the exact displayed L1
revision ID in each downloaded row. Preview and apply must refuse
a row with an explicit stale, missing or malformed revision ID,
using the same exact target check as an ordinary review write.
Preserve the documented legacy path for files without that column.
Verify the generated download's literal CSV separators separately.

### Disposable package checkpoint 6 — November 11

Freeze the revision-bound review packet, native restore guards and
annotation acknowledgement fixes behind a fresh source inventory
and full backend and frontend gates. Rebuild offline and verify
the exact sealed package, smoke and pinned rollback independently.
Use disposable inputs to verify that a returned review packet can
apply a current row while refusing a superseded one.

### Disposable package checkpoint 7 — November 11

Freeze the exported CSV source checks and mounted L1, review and
proposal acknowledgement guards after fresh full engineering gates.
Keep the C6 package and its proofs intact. Rebuild and verify the
candidate offline, then rehearse pinned rollback and one generated
mounted L1 response check against the exact sealed artifacts.

### Disposable package checkpoint 8 — November 11

Freeze exact geometry, reading order, structural and orientation
acknowledgement checks, strict bulk import response evidence,
estimated annotation counts, and the scoped native restore guards.
Keep ordinary session visibility unchanged. Preserve any rejected
bundle candidates separately from the selected build. Verify offline
build and smoke, then use generated rollback, geometry Save and CSV
round trips against the exact sealed package.

### Disposable package checkpoint 9 — November 11

Freeze the bulk CSV lost-response feedback, explicit annotation
sequence index validation, and the exact foreign expansion restore
check after a fresh source inventory and full engineering gates.
Keep checkpoint 8 and the first failed C9 deep-link test receipts.
Verify the archive offline, then separately rehearse generated
rollback, sequence index import, and loss of a genuine response
after one real committed bulk import row.

### Final overnight disposable package checkpoint 10 — November 11

Freeze the scoped cross-surface parent cycle guard and the returned
CSV surface and quote checks after the final audited source gate.
Verify exact closed copies, offline restore and publish, archive
replay, loopback smoke and disposable rollback. Preserve C9 and
every failed attempt. Keep generated fixture results separate from
scholarly, tester, dependency and release approval.

## Local engineering continuation — November 24, 2026

Preserve the existing dirty checkout and all historical failures. Work only on bounded local engineering slices; no training, provider calls, corpus access, scholarly adjudication, external contact, commits or pushes are authorized.

### Geometry-history restore target admission

Extend read-only backup admission to surface-scoped geometry-edit line and region targets. Refuse only a uniquely claimed foreign target; preserve local precedence, deleted/unresolved targets, ambiguous legacy IDs and forensic loading. Reproduce actual forced-restore overwrite before the guard and verify exact healthy DB/cache preservation after refusal.

Completed as NATIVE-VERIFY-03d. Six follow-on bounded gaps were also reproduced and repaired: uniquely foreign review-decision line targets, missing estimated counts on `Lost`/`Estimated` annotations, nonempty local abbreviation expansions linked to non-L2 revisions, expansion text differing from the exact linked scalar slice, null `AlternativeReading` payloads, and negative/groupless correction-sequence indices. The repairs preserve local precedence, deleted/unresolved/ambiguous history, zero estimated counts, empty/incomplete expansions, empty/whitespace legacy alternatives and optional order basis; **102 focused Infrastructure + 90 focused CLI** controls pass. NATIVE-VERIFY-03k then refused `Correct` review decisions with null or omitted corrected-revision tokens: **2 Infrastructure admissions and 2 actual destructive CLI overwrites** were reproduced before the guard, while **8 focused Infrastructure + 7 focused CLI** controls pass afterward without resolving or tightening present targets. NATIVE-VERIFY-03l then refused undefined `ConfidenceScale` values in revision-level and per-grapheme confidence: **2 Infrastructure admissions and 2 actual destructive CLI overwrites** were reproduced before the guard, while **14 focused Infrastructure + 6 focused CLI** controls pass afterward with `None`, singular scales and defined composites unchanged. NATIVE-VERIFY-03m then refused undefined present `NativeRegion.LayoutSource` values: **2 Infrastructure admissions and 2 actual current/v7 destructive CLI overwrites** were reproduced before the guard, while **12 focused Infrastructure + 9 focused CLI** controls pass afterward with null/omitted, singular and defined-composite provenance unchanged. NATIVE-VERIFY-03n then refused negative present `NativeCapture.WidthPx`/`HeightPx` values: **4 Infrastructure admissions and 6 actual current/v7 destructive CLI overwrites** were reproduced before the guard, while **18 focused Infrastructure + 16 focused CLI** controls pass afterward with null/omitted, zero, positive, one-sided, mismatched and `int.MaxValue` dimensions unchanged. NATIVE-VERIFY-03o then refused negative present `NativeRegion.ReadingOrderIndex` values: **2 Infrastructure admissions and 4 actual current/v7 destructive CLI overwrites** were reproduced before the guard, while **14 focused Infrastructure + 12 focused CLI** controls pass afterward with null/omitted, zero, positive sparse, tied/gapped and `int.MaxValue` indices unchanged. NATIVE-VERIFY-03p then refused undefined present `NativeObject.Track` values: **4 Infrastructure admissions and 2 actual current/v7 destructive CLI overwrites** were reproduced before the guard, while **20 focused Infrastructure + 11 focused CLI** controls pass afterward with null/omitted, all five singular tracks and historically defined comma-composites unchanged. NATIVE-VERIFY-03q then refused undefined present `Annotation.GapExtent` and `Annotation.OrderBasis` values: **4 Infrastructure admissions and 4 actual current/v7 destructive CLI overwrites** were reproduced before the guards, while **34 focused Infrastructure + 20 focused CLI** controls pass afterward with null/omitted, singular and historically defined-composite values unchanged, including non-`Lost` gap extent and order basis without an index.

### ImageSharp fallback metadata reduction

Request skipped metadata in the pixel-only one-frame fallback load. Prove exact public dimensions, pixels, checksums, encoded identity, refusal behavior and source-byte preservation on generated ICC/EXIF/XMP TIFF plus the existing fallback-format corpus. Remove unused frontend query-credential URL helpers without changing server compatibility. Do not claim advisory closure or imaging migration acceptance.

### Durable geometry evidence

Implement prepared/acknowledged preservation for new-line creation, split/merge, line geometry, line order and region order. Bind origin/area, exact owner/project/surface/capture/frame/checksums/derivative, plus the line and original region for geometry, the original region for creation, the target line(s) for split/merge, and the region for line order. Preserve the exact submitted geometry or capture-local order, the expected baseline/inventories and, for order writes, the predicted full result. Persist and read back before dispatch; reserve acknowledgement capacity; persist acknowledgement only after the exact target and submitted geometry/full response. Offer recovered evidence read-only for the exact selected target after fresh authorization and frame verification. Never replay recovered or unknown outcomes.

Completed narrowly on November 24: **60 split/merge store + 26 component**, **46 new-line store + 13 component**, **12 line-geometry store + 15 component**, **14 line-order store + 9 component**, **12 region-order store + 9 component**, **9 visible-evidence export serializer + 5 component**, **10 full-export collector/serializer/component/inspector**, **7 cross-tab invalidation component**, **2 browser-inspector parity**, and **30 offline-inspector** controls pass; both canonical full browser seeds pass 1,280 tests and the full Python script gate passes 335 tests. Async attempt/scope fencing, local edit gates, no-op refusal, empty completion, generated-region agreement, post-load refresh and prospective capacity admission are covered. Failed or missing-surface fresh loads retain the stale-geometry lock until a current mounted frame is freshly confirmed. The visible-evidence download is owner/frame fenced, bounded, credential-free and non-replayable; a full exact-scope export now covers every stored target in the frame with SHA-256 verification, and the offline inspector validates both packet formats while emitting only aggregate, non-authoritative findings, with committed browser-exporter parity fixtures. Cross-tab changes now conservatively conceal evidence and block writes until bounded re-inspection succeeds, with storage/download generation fencing; atomic serialization remains open. Secondary shell/project panels are lazy-loaded, reducing initial assets from 540.88 to 514.53 kB while access, onboarding, sessions and editor fencing stay eager. The parallel native restore-admission audit also refuses undefined present object material tracks and optional annotation gap-extent/order-basis vocabularies without changing null/omitted, singular or historically defined-composite evidence; the full backend gate passes 3,926 tests. Compaction, delete durability, authoritative receipts and live browser/two-tab qualification remain open.

[Continuation evidence](docs/evaluation/local-engineering-continuation-2026-11-24.md).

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

The source-reviewed layouts separate merged columns, exclude facing-page material, follow curved lines and recover missed rows. The same recognition models yielded 4,583/23,434 case-insensitive errors (19.56%) on the 15 pages, down from 9,452 (40.33%). Saved Kraken scored 10,978 (46.85%). GA 2766 137v remains difficult at 79.14% CER and its physical row count is uncertain.

The grouped 789-image audit verified 15 improvements and 774 byte-identical OCR outputs with zero regressions under either scoring option. Pooled primary CER is 185,153/907,154 (20.41%), compared with 20.95% before the group and 50.42% for unchanged Kraken. Independent scoring verified 22,098 primary and secondary metrics. CLI tests passed 809 with 5 skipped, Layout tests passed 166 with 14 skipped, and Evaluation tests passed 99.

The updated [CSNTM report](docs/evaluation/csntm-complete-rerun-2026-12-08/CSNTM-benchmark-2026-12-08.pdf) covers both grouped updates. All four pages were visually reviewed and the 32-member numeric evidence ZIP passed its portable verifier.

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

- [x] Acquire and hash all 495 linked manuscript images (Codex Bezae 397, BnF Grec 17 44, Trinity O.4.24 54) and parse/align the supplied transcriptions.
- [x] Measure baseline and improved layout behavior with pooled `letters`, `letters_and_spaces` and `strict` CER plus independent C++ verification.
- [x] Improve default segment OCR with guarded writing-area isolation and improve projection two-column detection (shaded-parchment gutter floor; automatic local-contrast normalization).
- [x] Train and export local NOMIKOS packages for the three witnesses and verify CLI package loading, held-out line metrics and full-page metrics.
- [x] Record detailed plan, changes and before/after results in [data/training.data/PLAN.md](data/training.data/PLAN.md) and [data/training.data/RESULTS.md](data/training.data/RESULTS.md).

Full-page pooled letters CER fell from **68.76%** to **19.89%** across 495 pages: Bezae 73.66%→22.07%, Trinity 44.14%→12.98%, BnF Grec 17 87.91%→17.27%. The held-out 71 test pages fell from 69.20% to 18.33%. CLI tests: 815 passed/5 skipped; Layout: 166 passed/14 skipped; Python scorer tests: 4 passed. No source transcription was changed; NOMIKOS base weights remained untouched; adapted packages are local derivatives under `data/training.data/models/`.

- [x] [Review the first run and isolate layout errors](data/training.data/PLAN.md). Restoring 22 omitted Bezae rows for scoring gives 24.37% full-text CER and 18.23% letters on 71 test sides. The layout trial improved validation CER but regressed on a fragment and a bilingual page.
- [x] Revisit the first review after the parser and alignment changes. The [next cycle](data/training.data/PLAN.md#next-implementation-cycle) tracks source coverage and remaining layout work.


## Second implementation cycle — corrected references, alignment and cache binding — December 17, 2026

- [x] Restore the 22 omitted Bezae preamble rows in versioned v2 references (16,837 total rows), add editorial metadata/source offsets and Greek Extended cleaning tests.
- [x] Add LT `full_text` scoring profile, strict expected-page-ID evaluation with missing-output-as-empty flags, independent denominator verification and reproduce the 24.37% test / 25.54% validation baseline.
- [x] Remove transcription-derived column selection from automatic evaluation; record image-only vs assisted column policy and identify the open single-column 7v guard.
- [x] Replace equal-count positional pairing with per-column monotone alignment (skips/splits/merges, text/height/ink/capacity/cost-gap features); resolve all 66 old review flags and generate accepted/rejected review packs.
- [x] Bind run caches and tensor exports to image/geometry/flags/package/CLI hashes and tensor file hashes; resolve the one PyTorch/CLI discrepancy as deterministic ONNX/Torch float rounding on identical crop bytes.
- [x] Run repaired-pair 600-line/3-epoch controls: validation improved to 12.32% Bezae, 4.42% Trinity, 8.40% BnF transfer-init (from old 17.88%, 6.02%, 11.23%); v2 test-line letters improved to 9.35%, 6.06%, 9.62%.
- [x] [Compare the frozen v2 models on whole pages](data/training.data/PLAN.md). On 71 test sides with the same layouts, full-text CER fell from 24.37% to 23.16% and Greek letter CER from 18.23% to 17.66%. Layout and spacing trials used validation only.
- [ ] [Verify the Bezae 299r pairing and recover missed lines](data/training.data/PLAN.md#next-implementation-cycle). Audit training pairs, test opt-in spacing separately and require fresh leaves before rollout.

## Third implementation cycle — guarded layout recovery — December 17, 2026

- [x] Add source-bound layout guards and shared choice logging: multi-strip BnF gutter confirmation (3v/4r/22v split; 7v remains one region), parallel-writing primary-block restriction (196v), low-paper contrast rejection (96v), and `--guarded-layout-recovery` through LayoutService/CLI/`run_ocr.py`.
- [x] Rerun the frozen v2 packages from JPEGs on all 70 validation sides: full text 18,947/78,171→16,678 (24.24%→21.34%), letters 12,054/64,473→9,826 (18.70%→15.24%), 18/52/0 wins/ties/losses, no manuscript regression; independent C++ verification passed 140 profile-page checks. See `data/training.data/RESULTS.md` and `data/training.data/results/v3/`.
- [ ] Remaining active items: Bezae missed-row pages and high-error stained sides, Trinity slope/rectifier work, BnF 7v line cleanup, 299r pairing, human blinded audit, extended-budget/three-seed training, spacing packaging and fresh-leaf confirmation.

## Fourth implementation cycle — confidence-selected guarded OCR — December 17, 2026

- [x] Filter narrow marginal ink fragments from parallel-writing detection; add contrast-preview paper-grid recovery (`image recover-sloped-body --paper-supported-grid --normalize-layout-contrast`) and guarded segment candidate selection in `image ocr --mode segment --guarded-layout-recovery` with a logged `recoverySelection` receipt (primary, contrast, contrast-grid; raw-model confidence sum with a 7% gain threshold, primary-block and ≥0.95 mean-confidence guards).
- [x] Validation (70 sides, frozen v2 weights, JPEG inputs): full text 16,678→15,325 (19.60%), letters 9,826→8,500 (13.18%), meeting the ≤20%/≤15% pooled validation milestone with 22/48/0 and 23/47/0 better/tied/worse vs the prior guarded run; independent verification 140 checks.
- [x] Froze the recipe and ran the 71 test sides once: full text 20.31% and letters 14.05% vs 23.16%/17.66% raw v2 fixed layouts (29/40/2; record 197r and 297v regressions). Python 11, Layout 172 passed/14 skipped, CLI 816 passed/5 skipped.
- [x] [Recheck guarded OCR and frozen word spacing](data/training.data/PLAN.md) on 19 December. On the 71 regression sides, the optional Bezae and BnF spacing draft lowered full-text CER from 20.31% to 15.53%. Letter CER stayed at 14.05%.
- [x] Version the guarded v2 and spacing workflow, protect short pages and rebuild candidate pairs. The [current plan](data/training.data/PLAN.md#next-implementation-cycle) tracks the remaining audit and fresh-leaf comparison.

## Whole-page review of the larger OCR models — December 22, 2026

- [x] Verify the 70 validation and 71 reused regression sides. The all-pair candidate reached 12.19% raw full text, 10.30% with optional spacing and 9.30% Greek letters on regression. See the [page counts and hashes](data/training.data/results/v8/full-page-review.tsv).
- [x] Check missing text, the Bezae alignment model's training history and the review bundles. Comparing skipped layouts on validation saved 536 letter edits but lost six exact line matches.
- [ ] Follow the [training plan](data/training.data/PLAN.md#next-implementation-cycle) to isolate the aligner's training leaves, preserve correct rows during layout repair, reduce BnF errors and confirm on fresh leaves.

## Automatic merged line recovery

- [x] Add a guarded OCR split for two sustained body rows inside one tall crop. Preserve nearby rows and screen short detached right-side catchwords.
- [x] Verify the frozen f017r replay, seven Trinity pages and 32 Bezae pages. Record page CER, unmatched lines and clipping in [the training plan](data/training.data/PLAN.md#automatic-merged-line-recovery).
- [x] Recover the clipped upper and right edges on f017r and verify the three-way split on Bezae 7v. Rerun the same Trinity and Bezae pages. See the [edge and three-row retest](data/training.data/PLAN.md#body-edge-and-three-row-retest).

## Bezae 7v row recovery

- [x] Recover Bezae 7v from an image-defined body region and compare all 31 reference lines. All eight previously unmatched lines now match.
- [x] Rerun the same Trinity and Bezae cohort and record CER and clipping in the [training plan](data/training.data/PLAN.md#bezae-7v-body-region-recovery).
- [x] Detect the 7v body directly from the scan and restore remaining clipped strokes. Verify touching strokes separately and rerun the same page cohort.
- [x] Compare 7v recognition on the fixed recovered raster. Run automatic body detection on the other Bezae sides with unmatched rows and rerun the same 39-side cohort. [Recognition and layout retest](data/training.data/PLAN.md#bezae-recognition-and-automatic-body-detection-on-additional-pages)

## Bezae 104v row recovery

- [x] Trace rows 1 and 14 from the 104v scan and verify that the crops exclude the frame and marginal writing.
- [x] Retest the 39-side cohort using local model packages, verify the 7v recovered pixels, and record CER and remaining line and clipping findings. [104v local retest](data/training.data/PLAN.md#bezae-104v-heading-and-merged-line-retest)
- [x] Trace the two 104v contacts around row 13, test the legibility of the heading with local OCR, and retest the same 39 sides with the 7v recovery preserved. [104v stroke retest](data/training.data/PLAN.md#bezae-104v-row-13-stroke-retest)
- [x] Review all 58 passage-assistance differences on 104v against the scan and compare raw and image-verified assisted CER using the local CLI. [Image-verified review](data/training.data/PLAN.md#bezae-104v-image-verified-passage-assistance)

## Bezae 299r Latin retest

- [x] Bind the 299r scan to its published Latin transcription, tighten the body crop, retain the footer inscriptions as separate lines, and remove box 36.
- [x] Score the new layout with local OCR and record the corrected reference, CER, and remaining issues in the training plan. [299r Latin retest](data/training.data/PLAN.md#bezae-299r-latin-reference-and-layout-retest)
- [x] Review the Latin body and Greek footer of 299r against the scan. Apply image-supported corrections to separate readings and compare them with local raw OCR. [Image-verified review](data/training.data/PLAN.md#bezae-299r-image-verified-passage-assistance)

## Bezae 478v image review

- [x] Verify the physical locations of reference rows 2 and 27, try targeted local OCR, and review the Greek reading against the scan.
- [x] Compare raw and assisted CER and document unresolved text and layout in the training plan. [478v image-verified review](data/training.data/PLAN.md#bezae-478v-image-verified-passage-assistance)

## Bezae 474v image review

- [x] Diagnose the high CER, test source-guided crop changes with local OCR, and review the scan with the matching Greek transcription.
- [x] Compare raw and image-assisted results and document remaining issues in the training plan. [474v image-verified review](data/training.data/PLAN.md#bezae-474v-image-verified-passage-assistance)

## Bezae 66v image review

- [x] Diagnose the 66v errors, replay the local OCR, and test crops for marginal writing and faint right-edge strokes.
- [x] Apply scan-supported Greek corrections and record raw and assisted CER and remaining uncertainties. [66v image-verified review](data/training.data/PLAN.md#bezae-66v-image-verified-passage-assistance)

## Generalize manuscript OCR review

- [x] Consolidate the Trinity and Bezae trials into a reusable review workflow and prioritized implementation checks in the training plan.
- [x] Verify the guidance against the recorded trials, metrics and source exceptions. [Generalized workflow](data/training.data/PLAN.md#passage-aware-ocr-review)
