# SL-MSS-FRAME-1 framing screen — 2026-11-06

**Outcome: negative screen.** All 12 requests completed HTTP200/`stop`, and all 12 runtime image-grid joins verified. Both manuscript gates and both blank-family gates failed. Neither 24-request replication nor training ran. The owned model was unloaded; a separate native `lms ps --json` returned `[]`. Debug was left unchanged.

The user authorized the next-run proposal. This experiment compares freshly collected full-page and lossless main-Greek-body crops for two manuscript pages and two printed controls, with four generated blank controls. It preserves the original Source Library evaluation references, original page bytes, prior 39-request outcomes, and all pending Greek-specialist decisions. No training or model promotion is authorized.

The twelve-stimulus cohort was frozen after independent visual containment and pixel checks. Two preliminary manuscript bounds were expanded before any inference to include a large initial and first-line accents. Crops can contain Latin annotation/header fragments and are not pure-language masks or accepted segmentation labels. Public references remain separate from inference requests. Uniform/textured blank canvases were deterministically tiled from retained generated fixture pixels to page dimensions; natural pages were never upsampled.

See the [cohort qualification](source-library-framing-cohort-2026-11-06.md), [driver qualification](source-library-framing-driver-2026-11-06.md), [scorer qualification](source-library-framing-scoring-2026-11-06.md), and [original proposal](source-library-manuscript-investigation-2026-11-06.md). Root independently ran 62 Python controls (40 existing, 22 new) and62 Node controls (41 existing, 21 new); all passed using generated test doubles and no fitting. Default preflight passed before execution. Subsequent runtime-audit tightening only adds literal payload and response-receipt checks; it does not change experimental inputs or criteria.

The registered conditions retain Qwen3-VL-8B-Instruct Q4_K_M and matching F16 projector, the original raw-text prompt, context 32768, temperature 0, top-p 1, seed 42 and output cap 16000. Screen order alternates pair direction. A single owned serving identifier and one request stream are used. Whole-campaign allocation is 90 minutes including load/preflight, offline gate work, conditional replication and cleanup, with 120 seconds reserved for cleanup and 240 seconds per request. LM Studio Debug is left unchanged.

The frozen gates required: both manuscript crops aligned with word guard≤35% and windowed CER improvement≥10absolute points against their own fresh full pages; both printed pairs aligned with at most1point windowed-accuracy loss; all four blanks actually empty after ASCII whitespace trimming; all 12 HTTP200/stop; and independently bound image-token grids. If any gate fails, none of the24conditional replication requests run. Numerical passage scores use the pinned original normalization and are not strict diplomatic or whole-page OCR accuracy.

Local evidence is under `.artifacts/vlm/source-library-framing-2026-11-06/`. `preregistration-v2.json` binds the frozen sources, cohort and criteria before inference; `screen-v1/` retains the complete plan, requests, raw responses, ledger, commands, summary and cleanup receipts. Runtime evidence will include immutable snapshots of referenced log files; such files may contain unrelated earlier entries and are not content-redacted exports. No credentials or private reference recovery is involved.

## Measured results

Word guard and windowed character error below are percentages under the original normalized reference-passage scorer. Lower is better; these are not strict whole-page or diplomatic error rates. Each cell represents one fresh request, not an average of repeated screens.

| Page | Word guard full → crop | Windowed CER full → crop | Windowed improvement | Pair gate |
|---|---:|---:|---:|---|
| IliadI manuscript |73.17% →65.85%|46.15% →36.65%|9.50points|Fail: both alignment/guard and10point gain |
| IliadXIII manuscript |75.90% →77.71%|45.09% →39.27%|5.82points|Fail: both alignment/guard and10point gain |
| Hero178 print |5.76% →7.33%|2.43% →3.31%|−0.88points|Pass: aligned; loss below1point |
| Simplicius150 print |6.67% →8.33%|1.95% →1.83%|0.11points|Pass |

The unrounded manuscript gains are 21/221=0.0950226244 and 51/876=0.0582191781. There is no threshold rounding: IliadI does not pass 10 points, and its 65.85% word guard independently exceeds 35%. IliadXIII's word guard worsened despite its windowed character improvement. Every fresh full-page output is byte-identical to that page's first baseline repetition, which supports reproducibility of this matched baseline on the current stack, not manuscript accuracy.

**Blank outcome:0/4empty.** Each response describes an image with no visible text in English prose. Manual inspection found explanatory no-text responses, not invented Greek. They nevertheless violate the frozen raw-text/empty-output workflow contract. No blank was assigned a vacuous empty-reference passage accuracy; missing output and an actual empty string remain distinct.

## Actual image delivery and closure

| Condition | Logged token grid | Vision tokens | Inferred raster, pixels |
|---|---:|---:|---:|
| IliadI full |49×82|4018|1568×2624|
| IliadI crop |56×72|4032|1792×2304|
| IliadXIII full |48×84|4032|1536×2688|
| IliadXIII crop |47×85|3995|1504×2720|
| Hero full / crop |51×79 /54×74|4029 /3996|1632×2528 /1728×2368|
| Simplicius full / crop |50×81 /58×69|4050 /4002|1600×2592 /1856×2208|
| Uniform blank full / crop |49×82 /56×72|4018 /4032|1568×2624 /1792×2304|
| Textured blank crop / full |56×72 /49×82|4032 /4018|1792×2304 /1568×2624|

Every event has one preprocessing entry and one float bitmap; decoder-batch sums match its grid product. Raster sizes use the previously audited patch16/merge2 interpretation and are not direct tensor dumps. Cropping reallocates the same approximately 4,000-token budget to less source area. Its effective linear detail is about 1.9 times greater for IliadI and 1.5 times greater for IliadXIII; this is not a larger vision-token budget or spatial tiling. The standalone extractor's timestamp-filtered `loadHparams` list is empty because the settings occur on bare continuation lines. Independent manual review recovered the fresh load section in retained `2026-11-06.12.log`: lines 111764/111773/111774/111777/111779/111780 record the qwen3vl merger, image size 768, patch 16, merge 2, minimum 8192 and maximum 4194304 image pixels, bracketed by 13:17:18 model-load entries and 13:17:23 projector completion. The matching F16 projector path is present. These are separately retained manual log observations, not retroactively added to the frozen machine sidecar or binary/tensor attestation. Future extraction should retain timed multiline load context; actual per-request grids remain independently verified.

Collection, model load and owned cleanup took 341.61 seconds (5 minutes 42 seconds); each request took 9.29–57.11 seconds, within 240 seconds. The stage started at 13:17:09 CST with a 14:47:09 CST whole-campaign deadline. The screen ended with 12 planned / 12 completed / 0 failed / 0 truncated / 0 unattempted. Conditional replication collected 0/24; these are a blocked conditional stage, not 24 failed requests or dropped screen observations. No repeated screen, quality-based retry or changed crop/prompt/settings was dispatched.

Root verified source/cohort/reference pins remained unchanged and inspected actual blank final strings. The offline runtime audit checks actual request JSON/model/prompt/settings/MIME/base64 image hashes, raw response hashes/text/HTTPstop, unique owned model/timestamp correlations and exact image-token/batch counts. It snapshots and hash-pins three referenced raw log files. Installed backend files were separately hashed during the screen. This is operator-audited provenance, not binary/tensor attestation. The scorer's `gate-receipt.json` records `passed:false`, `numericalPassed:false`, `runtimeGridEvidenceVerified:true`, reason `numerical-gate-failed`.

## What this changes

The framing hypothesis has partial support: tighter body crops improve windowed character error, while the model remains unable to match either manuscript reference reliably. Resolution/context framing alone is insufficient in this screen. The two printed controls retain alignment, but Hero loses 0.88 points, so cropping is not a universal accuracy improvement. The result does not justify adopting this model as a manuscript transcriber.

The blank failure is an instruction-format problem in these observations, not evidence of Greek fabrication. A future separately registered prompt-control screen can explicitly require an empty response when no text is visible; retain the current failure and score all natural/printed controls again. Do not silently strip commentary or treat postprocessing as a passing original experiment.

Do not spend the 24 replication requests on this failed condition. Next useful work is (a) the separately registered blank-contract control, (b) independently qualified overlapping manuscript line-band targets and overlap ownership before grading any band approach, and (c) the already planned investigation of a genuinely supported LM Studio image-budget control. A 32B condition remains a separate resource/license/prompt-controlled branch, with no acquisition or load here. None of these is evidence that more pixels, a different prompt or a larger model will fix handwriting. Greek-specialist diplomatic/reference qualification and fresh rights-cleared witnesses remain necessary before acceptance; these inspected two pages remain development material from one witness.

Independent scoring review recomputed all eight natural-page scores and verified all twelve raw request/response byte pairs, fixed settings and runtime input pins. Its result is recorded in the [scorer report appendix](source-library-framing-scoring-2026-11-06.md) and `scoring/independent-screen-closure-v1.json`.

Independent runtime review passed eight verification groups and all twelve per-slot joins. The [cohort report appendix](source-library-framing-cohort-2026-11-06.md) and `cohort/independent-screen-runtime-audit.json` bind this review; `cohort/manual-fresh-load-metadata.json` separately pins the recovered load section and unchanged backend-file hashes. No frozen runtime sidecar was rewritten.
