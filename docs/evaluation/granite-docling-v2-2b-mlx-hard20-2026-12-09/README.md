# Granite Docling v2 2B: MiniMax hard20 sample

**Completed all 20 pages and all 1,073 line crops locally through LM Studio.**

Granite returned 1,073 structurally valid completions, including seven empty
transcriptions. There were no HTTP errors, truncated completions or XML parsing
failures. The run took about 35 minutes, including the short scheduling diagnostic.

## Results

Character error rate (CER), pooled by reference characters; lower is better.
CER can exceed 100% when inserted text adds more errors than the reference length.

| Arm | Pages | Case-insensitive CER | Strict CER |
| --- | ---: | ---: | ---: |
| Granite Docling v2 2B MLX | 20 | 82.52% | 93.96% |
| Current native OCR | 20 | 61.92% | 63.01% |
| Stock Kraken | 20 | 79.72% | 80.09% |

Granite was worse than the native baseline on **all 20 pages**. Against stock
Kraken, it was better on seven pages and worse on thirteen under the primary
case-insensitive metric. MiniMax M4 still has no complete pages in the saved
checkpoint, so no full-page M4 CER is claimed here.

All **120 edit distances** matched the independent C++ implementation. All
**1,073 crop hashes and request payloads** verified; the selection is
byte-identical to MiniMax’s, and all seven existing benchmark publication files
retained their hashes.

[Full numeric evidence](sample-counts.json) · [Runner](run_sample.py) · [Scorer](score_sample.py)

### Per-page case-insensitive CER

| Rank | Page | Crops | Granite | Native | Stock Kraken |
| ---: | --- | ---: | ---: | ---: | ---: |
| 1 | ga2766-137v | 35 | 88.34% | 79.14% | 88.64% |
| 2 | ga038-plate-xii-left-16d0ff6c | 29 | 92.02% | 77.66% | 90.43% |
| 3 | ga038-plate-xxxvi-left-3d0879f9 | 27 | 94.42% | 76.95% | 101.36% |
| 4 | ga038-plate-xii-right-e31a08c3 | 28 | 92.66% | 76.23% | 90.79% |
| 5 | ga038-plate-xxxvi-right-e26e19fc | 28 | 87.22% | 75.97% | 96.95% |
| 6 | ga09-200v-cd0db54b | 23 | 95.40% | 72.79% | 89.71% |
| 7 | ga2766-140v | 31 | 93.99% | 62.17% | 79.13% |
| 8 | ga01-255r-1b696af6 | 145 | 70.22% | 61.84% | 76.59% |
| 9 | ga01-258v-89097ece | 149 | 72.78% | 61.76% | 78.24% |
| 10 | ga036-62v | 23 | 88.77% | 60.86% | 76.22% |
| 11 | ga2766-138r | 31 | 91.65% | 60.00% | 74.96% |
| 12 | ga2766-142v | 35 | 93.60% | 58.77% | 74.79% |
| 13 | ga036-54v | 26 | 86.69% | 58.39% | 77.81% |
| 14 | ga036-61r | 24 | 116.91% | 57.45% | 69.77% |
| 15 | ga01-252v-1c9e6ca2 | 167 | 72.55% | 56.39% | 78.92% |
| 16 | ga01-259r-ab4fa776 | 176 | 69.64% | 56.13% | 78.88% |
| 17 | ga036-60v | 26 | 101.62% | 56.05% | 72.57% |
| 18 | ga036-59r | 25 | 92.94% | 55.74% | 71.03% |
| 19 | ga036-63r | 24 | 92.10% | 54.69% | 68.26% |
| 20 | ga1320-231v | 21 | 84.37% | 54.08% | 81.47% |

## Frozen sample

This uses the exact 20 pages and 1,073 original line crops prepared for
[MiniMax M4](../minimax-m4-hard20-2026-12-09/README.md). The private selection file
is byte-identical, and every source image, layout binding and crop hash is checked.
Selection is the 20 highest native case-insensitive character error rates in the
frozen 789-page benchmark, with page ID as the tie-breaker. This is a retrospective
stress sample across six manuscripts, not a representative or unseen holdout.

## Local inference protocol

- Model: `granite-docling-v2-2b-mlx`, IBM Granite, 8-bit MLX weights.
- Endpoint: `http://127.0.0.1:1234/v1/chat/completions`.
- Prompt: `<doclang> [<ocr>]`; one unmodified PNG crop per request.
- Temperature 0; 16,384 completion-token ceiling; four concurrent requests.
- Frozen native crop order and page reconstruction; no new layout detection.
- Only the OCR task prompt and crop pixels are sent to the model.

The original MiniMax free-form prompt with nine images was tried first. Granite
returned `(10)`, not the required JSON array. The
[IBM model card](https://huggingface.co/ibm-granite/granite-docling-v2-2b-mlx#prompts)
documents fixed task prompts and says the model does not follow free-form
instructions. A single-crop native OCR preflight succeeded structurally, and that
protocol was frozen before any Granite CER was calculated. This is a comparison
on identical images and references with a model-specific prompt and batch size;
it is not an identical-prompt comparison.

Two synthetic printed controls were also sent independently. The English string
`LOCAL VISION TEST 7392` was returned exactly, confirming that the local vision
path receives the images. The Greek string `Ἐν ἀρχῇ ἦν ὁ λόγος` produced empty
DocLang. These controls are retained separately from the manuscript sample.

The machine reports an Apple M5 Max, 64 GiB unified memory, macOS 27.2.1, LM Studio
0.4.30+2 and the selected MLX runtime 1.16.0. The loaded context is 100,000 tokens
with parallelism 4. Model weights, tokenizer, template and processor files have
SHA-256 receipts. Runtime is descriptive; concurrent workloads and image token
accounting are not controlled enough for a hardware-speed comparison.

A short scheduling diagnostic paused the client while its in-flight server
requests finished, timed three already-selected crops serially, then resumed the
client. Serial requests took 3.38–3.76 seconds each, which did not improve on the
roughly three seconds per completed crop observed with four concurrent requests.
The original four-worker run continued. The three extra timing responses are
excluded from benchmark outputs and scores; no in-flight receipts were discarded.

## Scoring and evidence

Complete DocLang XML is converted to plain text while retaining inline text and
joining top-level elements with newlines. CDATA, including literal model-emitted
placeholders or descriptions, remains part of the hypothesis. Empty valid DocLang
is scored as an empty transcription. Malformed XML, truncated completions and
transport errors leave a page incomplete; missing text is never fabricated.

Primary CER uses NFC, Unicode 15.0 full case folding, then NFC. Accents,
punctuation, spaces and line breaks remain significant. Strict NFC CER is also
reported. Each distance is independently checked with Python bit-vector and C++
dynamic-programming implementations. Every request is reconstructed and its hash
verified; page text must reconstruct exactly from the raw response receipts.
Existing benchmark publication hashes are checked for changes.

Private crops, raw responses, page transcriptions, model metadata and diagnostics
are under `.artifacts/experiments/granite-docling-v2-2b-mlx-hard20-2026-12-09/`.
The crops directory links to the existing frozen MiniMax crops. A completed
request is reused on resumption, including a recorded failure; the runner does
not silently retry or overwrite model outputs.

From the repository root:

```sh
python3 docs/evaluation/granite-docling-v2-2b-mlx-hard20-2026-12-09/run_sample.py --workers 4
python3 docs/evaluation/granite-docling-v2-2b-mlx-hard20-2026-12-09/score_sample.py
```
