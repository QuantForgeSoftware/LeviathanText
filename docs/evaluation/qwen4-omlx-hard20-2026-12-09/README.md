# Qwen4 OCR on the frozen 20-page stress sample

Qwen4 completed all **20 pages and 1,073 line crops** locally through oMLX in about 5.0 minutes. Character error rate (CER) is pooled by reference character count. Lower is better.

| System | Matched pages | Case-insensitive CER | Strict CER |
|---|---:|---:|---:|
| Plain LT | 20/20 | 61.92% | 63.01% |
| LT + Qwen4 | 20/20 | 62.97% | 86.46% |
| LT + Neon | 0/20 | — | — |
| LT + Granite Docling | 20/20 | 82.52% | 93.96% |
| Stock Kraken | 20/20 | 79.72% | 80.09% |

On case-insensitive CER, Qwen beat plain LT on 10 pages, tied on one and lost on nine. It beat Granite on all 20 and stock Kraken on 19. Plain LT had the lowest pooled CER under both scoring profiles.

The verified archived LT + Neon edition runs cover different images. On those separate four-page cohorts, case-insensitive CER was **5.43% on Bezae** and **35.81% on Basel**. Those scores cannot establish Neon’s rank on these 20 pages. [Historical Neon benchmark](../csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md)

## Method and verification

The byte-identical MiniMax selection contains the 20 pages with the highest native case-insensitive CER in the frozen 789-page benchmark. Qwen and Granite used the same 1,073 frozen LT line crops. The native and stock Kraken results are carried over from the pinned baseline. This retrospective sample measures recognition on difficult pages under the recorded layouts. [MiniMax sample](../minimax-m4-hard20-2026-12-09/README.md) · [Granite results](../granite-docling-v2-2b-mlx-hard20-2026-12-09/README.md)

oMLX 0.8.6rc1 served the exact `Qwen4-35B-A3B-oQ4e-mtp` ID. The run used the original MiniMax prompt and batches of up to nine PNGs, temperature zero, a 2,048-token output limit, two client workers and a request setting that disabled thinking. Each request contained only the task prompt and crop images. oMLX supports multiple image inputs in its local vision engine. [oMLX vision-engine source](https://github.com/jundot/omlx/blob/main/omlx/engine/vlm.py)

Invalid batch results were split into smaller groups. Seventeen crops that still failed the JSON contract as single items were retried using a plain transcription prompt. The scorer preserved emitted text, including internal newlines. An explicit unreadable marker was scored as empty. Four early plain responses with multiple lines were recovered by retaining their text verbatim. The saved receipts preserve the original parser outcomes.

The scorer reconstructed and verified all 253 benchmark requests and independently checked 40 Qwen page distances with Python bit-vector and C++ dynamic programming. Both profiles preserve accents, spaces and punctuation. The primary profile applies NFC, Unicode 15 full case folding and NFC again. The strict profile uses NFC alone.

[Numeric results](sample-counts.json) · [Runner](run_sample.py) · [Scorer](score_sample.py)

Raw request receipts and page OCR are saved under `.artifacts/experiments/qwen4-omlx-hard20-2026-12-09/`.

## Per-page case-insensitive CER

| Rank | Page | Plain LT | LT + Qwen4 | LT + Neon | LT + Granite Docling | Stock Kraken |
|---:|---|---:|---:|---:|---:|---:|
| 1 | ga2766-137v | 79.14% | 78.06% | — | 88.34% | 88.64% |
| 2 | ga038-plate-xii-left-16d0ff6c | 77.66% | 74.07% | — | 92.02% | 90.43% |
| 3 | ga038-plate-xxxvi-left-3d0879f9 | 76.95% | 73.98% | — | 94.42% | 101.36% |
| 4 | ga038-plate-xii-right-e31a08c3 | 76.23% | 76.23% | — | 92.66% | 90.79% |
| 5 | ga038-plate-xxxvi-right-e26e19fc | 75.97% | 74.21% | — | 87.22% | 96.95% |
| 6 | ga09-200v-cd0db54b | 72.79% | 88.79% | — | 95.40% | 89.71% |
| 7 | ga2766-140v | 62.17% | 74.78% | — | 93.99% | 79.13% |
| 8 | ga01-255r-1b696af6 | 61.84% | 57.61% | — | 70.22% | 76.59% |
| 9 | ga01-258v-89097ece | 61.76% | 56.27% | — | 72.78% | 78.24% |
| 10 | ga036-62v | 60.86% | 56.87% | — | 88.77% | 76.22% |
| 11 | ga2766-138r | 60.00% | 74.66% | — | 91.65% | 74.96% |
| 12 | ga2766-142v | 58.77% | 76.44% | — | 93.60% | 74.79% |
| 13 | ga036-54v | 58.39% | 68.24% | — | 86.69% | 77.81% |
| 14 | ga036-61r | 57.45% | 64.18% | — | 116.91% | 69.77% |
| 15 | ga01-252v-1c9e6ca2 | 56.39% | 49.50% | — | 72.55% | 78.92% |
| 16 | ga01-259r-ab4fa776 | 56.13% | 50.65% | — | 69.64% | 78.88% |
| 17 | ga036-60v | 56.05% | 68.29% | — | 101.62% | 72.57% |
| 18 | ga036-59r | 55.74% | 54.71% | — | 92.94% | 71.03% |
| 19 | ga036-63r | 54.69% | 56.48% | — | 92.10% | 68.26% |
| 20 | ga1320-231v | 54.08% | 77.04% | — | 84.37% | 81.47% |
