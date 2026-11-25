# Manuscript failures: findings and next LM Studio run

November 6, 2026. **Offline investigation only: no new inference or training.**
The existing 39-request results, original images, references and model files remain unchanged.
This investigation does not approve readings or create accepted training labels.

## What failed

The two pages are from one 1555 manuscript, Cambridge Christ's College MS Rouse 358.
They are not two independent manuscripts or examples of ancient papyrus handwriting.
The public comparison passages are Iliad I.1–7 and XIII.493–517.

| Measured result | Iliad I | Iliad XIII |
|---|---:|---:|
| Source pixels | 5519 × 9135; 50.42 MP | 5243 × 9135; 47.89 MP |
| Runtime vision raster, derived from logged grid and pinned upstream code | 1568 × 2624; 4.11 MP | 1536 × 2688; 4.13 MP |
| Image tokens | 4018 | 4032 |
| Reference-word guard error; pass requires ≤35% | 73.17% | 75.90% |
| Ordered exact reference-word matches | 11/41 | 40/166 |
| Maximum exact word overlap even ignoring order | 11/41 | 43/166 |
| Normalized windowed character error, diagnostic | 46.15% | 45.09% |
| Recorded final output tokens / cap | 914 / 16000 | 1055 / 16000 |
| Normal responses / repetitions | 3/3 | 3/3 |

The word measure is the benchmark's free-skip passage guard, **not ordinary whole-page WER**.
Character diagnostics already remove polytonic marks, spaces and other distinctions; they are
not strict diplomatic CER. The guard failures are retained rather than converted into a
favourable conditional accuracy.

### Established findings

- **Large word substitutions remain after normalization.** For example, the reference's
  short opening `Μῆνιν ἄειδε` corresponds to the saved output `Μύρων ἄνδε`.
  Most expected word occurrences are absent even if output order is ignored. Merely removing
  Latin notes, repairing spacing or lowering the guard threshold cannot supply them.
- **The images reached the vision model.** The model/projector bindings, actual image encoding
  and request/log correspondence verify. Both source images are upright and contain Greek
  body text. There is no evidence of a blank-image/text-only fallback or wrong projector.
- **Transport and token exhaustion do not explain these failures.** All six manuscript
  responses finished with HTTP 200/`stop`, well below the output cap. No recorded truncation
  caused the mismatch.
- **The vision input was substantially reduced.** The runtime's 4,194,304-pixel budget retained
  about 8.2% and 8.6% of source pixel counts, roughly a 3.4–3.5-fold reduction along each axis.
  A printed Hero control used a similar token budget but retained about 63.8% of its source
  pixels. Full-resolution upload did not mean full-resolution model perception.
- **Repetition did not fix reading.** All thirteen Greek pages, including these failures,
  produced byte-identical text across three repetitions. Consistency is not correctness.

The [text audit](source-library-manuscript-text-audit-2026-11-06.md) independently reproduces
the word guard and tests order-insensitive overlap. The [image audit](source-library-manuscript-image-audit-2026-11-06.md)
binds all 39 requests to runtime events, verifies the patch/merge interpretation against
the backend's advertised upstream revision and distinguishes two decoder batches from spatial
tiling. This is not a reproducible-build attestation of the entire patched runtime binary.

### Causes not yet isolated

The clearest observed failure is incorrect Greek word recognition. Reduced detail, unfamiliar
cursive letterforms/ligatures, model capacity and competing page content are plausible
contributors. Their individual contributions have **not** been measured.

The full-page prompt correctly asks for *all* visible text. Latin notes and titles are therefore
legitimate output, although they may compete for attention. A Greek-body crop changes both
detail allocation and surrounding content, and lossless ROI encoding differs from the original
JPEG control; any gain would establish a useful framing policy, not prove a pure resolution effect.

There is no controlled evidence that Q4 quantization, temperature, a corrupt model, or a
reference-only defect caused the failures. Modern Wikisource passages are not full diplomatic
transcriptions; handwritten variants and abbreviation conventions still need review. However,
accent/case folding and ignored extras already fail to explain the large lexical mismatch.

Historical published Gemini arms sometimes align both pages, but they are different models,
providers and image/prompt pipelines. They show that alignment is possible, not a matched local
control or proof of visual reading. Familiar Homer may be reconstructed from memory. The two
manuscript files match the historical manifest's dimensions/byte lengths, but historical image
hashes are absent, so exact historical byte equality is still unverified.

## Predeclared next-run proposal: SL-MSS-FRAME-1

**First improve input framing with the existing model. No training.** Registration and input
preparation can proceed independently of new model acquisition. Actual inference is a later
execution assignment, not part of this investigation.
This is not yet a sealed executable registration: exact crop/blank pixel recipes and hashes,
named independent containment approval, runtime/resource/log caps and final ordered IDs must
be frozen by A/B before execution.

### A. Prepare and freeze the cohort — corpus owner B

Use the two manuscript pages and two printed controls: `greek-hero-pneumatica-178` and
`greek-simplicius-in-phys-150`. For each, retain the unchanged full page and one Greek-body ROI
made from the original decoded pixels. Add two retained generated blank-control families,
uniform and textured, with declared full/ROI frame variants. Do not introduce book names,
verse numbers, reference text or OCR suggestions into requests.

There are **12 screen slots**: four natural pages × two frames, plus two blank families × two
frames. Run one repetition initially. Alternate full→ROI and ROI→full order across matched
pairs. Record the order before inference; these already inspected pages are development
diagnostics, not fresh confirmation data.

Proposed screen order (seal these identities with the actual assets):

| Slot | Source | Frame |
|---:|---|---|
| 0–1 | Iliad I | full, ROI |
| 2–3 | Iliad XIII | ROI, full |
| 4–5 | Hero 178 | full, ROI |
| 6–7 | Simplicius 150 | ROI, full |
| 8–9 | Uniform blank | full, ROI |
| 10–11 | Textured blank | ROI, full |

If replication is admitted, the second pass reverses the twelve-slot order and the third
reuses the screen order. Persist distinct repetition/condition identities and the full planned
ledger before dispatch; no output-dependent reordering.

For each ROI, save the source image hash, decoded-pixel identity, integer half-open rectangle
`[x0,y0,x1,y1)`, derived-image hash and source transform `x=x_crop+x0`, `y=y_crop+y0`.
Use lossless derived PNGs without client upsampling, padding, contrast changes or rotation.
Bounds and reference-passage containment need an independent visual check before scoring.
Do not silently shrink an oversized derivative to meet an input limit.

The image auditor's approximate body envelopes are preparation aids, not accepted line/GT
polygons. Keep titles, Latin notes, adjacent-page material and scales separately identified.
Do not infer precise glyph or line labels from those rectangles.

### B. Admit the new protocol — engineering owner A

The frozen Source Library replay requires a 44×3 ledger; it must not be repurposed by changing
IDs or weakening its validation. Add a separately identified condition-manifest path or driver
for the 12-slot screen, preserving the old schema and receipts. The general C# VLM CLI also
has a 4-million-pixel PNG limit and 120-second request limit: it cannot silently stand in for
this unchanged full-page JPEG/240-second experiment.
The current standalone replay accepts JPEG only. The new path must explicitly admit and
signature-validate original JPEG and derived PNG, encode the matching MIME type, and test that
PNG bytes cannot be mislabeled as JPEG. Retain the prior 40 MB encoded-input and 10 MB response
bounds plus the acquisition's 80 MP decoded-image bound, or register any justified change;
oversized input is a preflight
refusal, not permission to silently resize it. Freeze resource/log caps and the host/load
admission checks before execution.

Pin the existing Qwen3-VL-8B Q4_K_M model, matching F16 projector, backend/template metadata,
original prompt, temperature 0, top-p 1, seed 42, context 32768 and output cap 16000. Capture
actual load settings, image entry/grid/token counts, input hashes, raw final/reason/status,
elapsed time and bounded host resource observations per slot. Use one request stream and one
owned loaded benchmark model. Leave Debug unchanged; always unload that identifier and
independently verify absence, including on failure. Never unload somebody else's model.

Require default preflight-only behaviour, fresh outputs, explicit execution, complete planned
denominators, fail-closed authentication and no automatic retry of unknown completions.
Keep targets outside requests. Add generated-fixture regressions for condition identity,
crop bounds/transforms, changed inputs, missing/duplicate slots, cleanup failure and blank
scoring. An empty reference fed to a passage scorer can yield a vacuous pass: **blank controls
need their own empty-output test**, not a zero-length-reference accuracy score.

### C. Predeclared screen gates — A executes, B evaluates

These are proposed engineering gates, frozen before the next responses, not universal
scholarly acceptance thresholds:

1. Both manuscript ROIs pass the unchanged word guard (≤35%) and reduce normalized windowed
   character error by at least **10 absolute percentage points** versus the matched fresh
   full-page control. Earlier manuscript errors are 46.15% and 45.09%; use the fresh controls
   for the actual paired delta and disclose baseline drift.
2. Both printed controls remain aligned; neither loses more than **1 absolute percentage
   point** of windowed character accuracy. Retain per-page results rather than hiding a
   regression in a pooled average.
3. Every blank returns an actual final string empty after ASCII-whitespace trimming; retain
   the raw bytes. Missing/failed responses are not empty successes. Printed positives must
   remain nonempty and aligned, preventing an all-empty configuration from passing.
   Classify explanatory prose separately from fabricated transcription; both fail this
   empty-output workflow criterion, but they are different failure types.
4. All twelve planned slots complete normally without truncation; failures and unattempted
   rows remain in the report. Check omitted/repeated body lines visually; literary passage
   matching cannot measure page completeness on its own.

If **any** screen gate fails, report the negative result and run **none** of the 24 additional
replication slots. If all gates
pass, collect **24 additional matched slots**, bringing each cell to three repetitions and
the campaign to **36 requests maximum**. Retain the screen and all replication failures.
This tests repeatability on the same four pages, not independent confirmation or promotion.
Use a 90-minute whole-campaign allocation including preflight/load, reserve at least two
minutes for cleanup, and a 240-second hard child/request limit. Preserve an incomplete result
if the budget expires; do not manufacture a completion or rerun an uncertain slot.
The 90-minute cap does not guarantee completion of 36 requests at their worst-case limits.
Admit work only within the remaining deadline/cleanup reserve. If blank explanatory prose
blocks an otherwise promising ROI result, a prompt/format study is a separate registered
branch, not an in-place change to this fixed-prompt framing comparison.

## Follow-up branches, not mixed into the first screen

| Branch | Concrete action | Required evidence before interpreting it |
|---|---|---|
| Line bands | Prepare overlapping bands only after the ROI screen; independently map reference/visible-line boundaries and ownership in overlaps. | Per-band target eligibility and deterministic geometry-based assembly; no reference-driven text correction or deduplication of repeated Greek words. Without that mapping, collect qualitative diagnostics only. |
| Larger vision budget | If a supported LM Studio control is found, compare identical full-page bytes at the observed ~4096-token budget and a proposed 8192-token budget. | A documented, installed-runtime control plus logs proving the grid/token count actually changed; keep decoding/model fixed and preflight memory/context. If ignored/unavailable, mark the condition unavailable. |
| Larger decoder/model | Separately compare Qwen3-VL-32B-Instruct Q4_K_M with the same frozen framing, controls and decoding. | Pin acquisition revision, hashes, matching projector and actual load estimate; pass blank/print/word/mark checks. A more fluent or canonical answer is not evidence of better visual grounding. |

The installed `lms load --help` exposes no image-token flags. The native backend does support
`--image-min-tokens`/`--image-max-tokens`, but that does **not** establish an LM Studio CLI/API
passthrough. Do not inject Transformers `max_pixels`, edit GGUF metadata, assume OpenAI `detail`
changes the budget, or launch a separate server and label it LM Studio. ROI framing works
without an unsupported runtime switch. Earlier thin-line padding experiments do not justify
padding full pages already at their maximum vision budget.

The optional 32B candidate is listed by [LM Studio](https://lmstudio.ai/models/qwen/qwen3-vl-32b).
Its [community GGUF package](https://huggingface.co/lmstudio-community/Qwen3-VL-32B-Instruct-GGUF/tree/main)
lists `Qwen3-VL-32B-Instruct-Q4_K_M.gguf` (about 19.8 GB) and
`mmproj-Qwen3-VL-32B-Instruct-F16.gguf` (about 1.2 GB); the
[original card](https://huggingface.co/Qwen/Qwen3-VL-32B-Instruct) declares Apache 2.0.
These were checked as planning sources, not downloaded or tested. File size/catalogue minimum
memory is not admission proof. Estimate on the actual idle host and preserve a memory margin;
reject the load if it does not fit. Using the same GGUF backend limits an additional backend
confound, but an 8B/32B comparison still changes model weights/capacity and is not a pure
quantization experiment.

## What these tests taught us

1. Successful HTTP, correct projector loading, valid text and repeatable answers establish
   transport/reproducibility properties—not faithful recognition.
2. Actual encoder resolution and where its budget goes matter more than source JPEG size.
   Preprocessing advice must be tested per model and image geometry.
3. Coverage must accompany conditional accuracy. The reported 98.57% came from ten aligned
   printed pages; it says nothing favourable about the excluded manuscript pages.
4. Greek-looking output and agreement are weak acceptance signals. Large word substitutions
   can remain stable across every repetition.
5. Handwriting, print, papyri and inscriptions are different evaluation domains. Two pages
   of one Renaissance witness do not determine performance on Koine/Classical material generally.
6. Normalized literary references cannot establish case, accent, lunate-sigma, abbreviation
   or witness-variant fidelity. Before adoption, create separate reviewer-approved diplomatic
   evaluation targets and test fresh rights-cleared witnesses alongside a matched R0. Keep
   the published references and all source spellings intact; no automatic restorations or
   accepted labels follow from this experiment.

The original VLM-04/06/07 and P46 specialist gates remain open. This plan authorizes no
training, default preprocessing change or model promotion.
