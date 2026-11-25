# Why the two Greek manuscript pages failed alignment — text audit, 6 November 2026

The measured failure is **large lexical mismatch in the Greek body**, not merely accents, marginal notes or a harsh full-page scoring denominator. On the two public reference passages, the pinned word identity guard reports73.17% and75.90%error, against a35%acceptance threshold. Most reference-word occurrences are absent even if all output word order is ignored. All three repetitions are byte-identical for each page, so repeated sampling did not improve these outputs.

This is offline diagnosis of existing results, not a new inference, model comparison run, training step or accepted ground truth. References are the two included public Wikisource passages in the checksum-pinned Source Library release; no private overlay was read. Originals and frozen run files were not changed.

## Inputs and scope

Both pages come from one1555witness: Cambridge, Christ's College, MS Rouse358. `greek-iliad-1` is page9, with public reference IliadI.1–7; `greek-iliad-13-idomeneus` is page365, with public reference XIII.493–517. These references are passages, not complete diplomatic transcriptions of the pages, marginalia or Latin notes. The published source-class metadata identifies single-column manuscripts with marginalia. Two pages of one witness are not two independent manuscript traditions or a representative Greek-handwriting benchmark.

The public reference attributions are [Wikisource IliadI](https://el.wikisource.org/wiki/Ιλιάς/Α) and [Wikisource IliadXIII](https://el.wikisource.org/wiki/Ιλιάς/Ν), as supplied in the release. Exact UTF-8 SHA256 was checked before analysis. No new network/reference retrieval was required.

The current downloaded image receipts match the published byte lengths and dimensions:7,391,813bytes/5519×9135 and6,087,700bytes/5243×9135. Current image hashes are `fe0958d6d486f0a678f12280f99a6338c9c5e0c4ef129e09831d309bedeb228e` and `3c13054b5cbf4196854a2f1d51a46d283dab8e638467df755cbc697c4ad75799`. Matching sizes/dimensions do not establish historical byte identity: the published historical rows do not bind these exact image hashes.

## Measured diagnostic results

All six current observations completed with HTTP200/`stop`. Per repetition, completion usage is914tokens for I.1 and1055for XIII, far below the16,000output cap; there is no recorded length truncation or timeout causing the alignment failures.

| Diagnostic, identical in all three repetitions | IliadI.1–7 | IliadXIII.493–517 |
|---|---:|---:|
| Normalized guard reference words | 41 | 166 |
| Normalized output words, whole page | 128 | 173 |
| Pinned free-skip word guard error | 30/41=73.17% | 126/166=75.90% |
| Exact guard word matches | 11 | 40 |
| Maximum exact reference-word overlap ignoring all order | 11/41 | 43/166 |
| Reference occurrences absent even ignoring order | 30/41 | 123/166 |
| Best contiguous normalized word-span error, supplementary | 34/41=82.93% | 132/166=79.52% |
| Pinned normalized free-skip character error, diagnostic only | 28.05% | 38.58% |
| Pinned normalized windowed character error, diagnostic only | 46.15% | 45.09% |

The unordered overlap uses token multiplicities, not just distinct vocabulary. Thus an order-only rearrangement cannot supply the30or123missing exact word occurrences. The uncapped free-skip word dynamic program independently reproduces the pinned guard on these outputs, so its head/window cap is not the reason for failure here. The strict contiguous-word-span diagnostic frees the page prefix/suffix but charges internal insertions; it is a reference-passage diagnostic, **not ordinary whole-page WER**. One optimal trace has28substitutions+4deletions+2interior insertions for I.1, and123substitutions+4deletions+5insertions for XIII; trace alignment is not a unique scholarly word correspondence.

The character diagnostics are deliberately not promoted to unconditional OCR accuracy: their word guards failed. In particular, the free-skip character calculation can retain widely scattered correct characters while skipping output extras, giving a much more flattering result than the windowed calculation. Both strip Greek accents/breathings and fold sigma forms. The large residual windowed errors therefore cannot be explained by diacritic encoding alone, and they remain after spaces are removed from character scoring. This does not prove word spacing has no effect; it rules out spacing/diacritics as a complete explanation.

## What is actually different in the text

The first reference begins `Μῆνιν ἄειδε` (IliadI.1); the corresponding output-body opening is `Μύρων ἄνδε`. Later content retains some function words and phrases but changes many word stems, proper names and endings. On XIII, repeated `Ἰδομενεὺς` in the public passage appears as `Ἰδόρεναῖς` in the output. These short examples illustrate substitutions visible in the saved strings, not corrected manuscript readings or an adjudicated diplomatic transcript.

The output is predominantly Greek-script text, with additional titles and Latin marginal-note material. It is not an English translation substituted for the page. Latin notes are compatible with the original request to transcribe all visible text; their presence is not by itself a prompt violation. The Greek normalizer removes Latin characters, and the identity guard skips extra output words for free. Consequently, stripping Latin notes or a page header alone cannot restore the missing Greek vocabulary.

I.1 contains substantial material beyond the seven-verse reference, as expected for a whole-page request. XIII has approximately the reference's body length but many substitutions. The current text appears to follow a body-line sequence with notes appended; actual line-region correspondence and marginal reading order require image review. No geometry or line pairing was accepted from this text-only comparison. The separate image review reports upright Greek and supplies a resolution hypothesis; this audit does not turn that hypothesis into a causal finding.

## Historical published arms: evidence of possibility, not a matched control

The public archive has58unique rows for these two pages. Recalculation uses the same pinned metrics, with grouping by **source+model**, not model name alone. No same-configuration published local Qwen3-VL8B arm was found among these rows; `qwen3-vl-plus` and `qwen-vl-max` are different API arms and must not be relabeled as the local8B experiment.

| Published source/model arm | I.1 aligned / observations; guard range | XIII aligned / observations; guard range |
|---|---|---|
| API / gemini-3.1-pro-preview | 3/3;0% | 3/3;3.61–33.13% |
| API / gemini-3-flash-preview | 3/3;0% | 3/3;3.61–10.84% |
| Pipeline / gemini-3-flash-preview | 1/1;0% | 1/1;4.22% |
| API / gemini-3.1-flash-lite | 3/3;0% | 3/3;17.47% |
| API / mistral-ocr-latest | 0/3;65.85% | 0/3;75.30–100% |
| API / qwen3-vl-plus | 1/3;19.51–43.90% | No rows |
| API / qwen-vl-max | 0/3;65.85–85.37% | No rows |
| API / claude-sonnet-5@w2000 | No rows | 3/3;11.45–19.28% |

Other arms and individual observation diagnostics are retained in the artifact, including the annotated arms as distinct names. Missing rows are not failures, and repeated observations are not independent manuscripts. These results demonstrate that the benchmark/reference can align with some historical outputs; they do not establish an attainable local8B ceiling, current-image causal control or a fair model ranking. Providers, pipelines, image preprocessing and prompts may differ; original historical image bytes are unverified. Canonical Homer can also invite memorization: successful alignment is not proof that an arm read the handwriting. The archive's “non-canonical” label for XIII is a benchmark category, not proof of zero memorization risk for Homer.

## Concrete next diagnostic plan, with no current inference

1. Preserve these outputs, public reference hashes, image hashes, model/projector and actual vision-grid receipts as the baseline. Do not alter the guard threshold to convert failures into passes.
2. Verify source-image line regions against the public passage, separately marking body, title and Latin marginalia. Any specialist correction remains proposed until reviewed; retain raw full-page coordinates.
3. Pre-register a small image-frame experiment: unchanged full-page control, Greek-body ROI and overlapping line bands. Record source→crop transforms and exact input hashes; compare the same public passage under the unchanged prompt/model settings. No book/title hint should be mixed into a visual-resolution arm.
4. If a book hint is later tested, make it a separate explicitly memorization-sensitive control. Separate recognition improvement from reconstruction of a known canonical passage.
5. Keep passage coverage, normalized word guard, windowed character error and truncation/status counts together. Inspect substitutions and omitted lines before choosing training targets. No new inference or training has been authorized by this offline audit itself.

Reproducible artifact: `.artifacts/vlm/source-library-manuscript-investigation/text/audit.mjs`, `audit.json` and `audit.log`. The program hash-checks the pinned metrics module and both public reference strings; it invokes only local deterministic text calculations. Full input hashes are recorded. It does not call a provider, load model weights, read private references or mutate source outcomes.
