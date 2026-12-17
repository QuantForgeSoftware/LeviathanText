# OCRia-1 BF16 on Basel and Bezae

OCRia returned 20 responses. All ten Bezae pages stopped normally and scored close to Qwen4. Seven of ten Basel pages reached the token limit. **Plain LeviathanText had the lowest overall character error rate (19.51%).**

| Workflow | All 20 | Bezae (10) | Basel (10) | Matched normal stops (13) | Strict, all 20 |
|---|---:|---:|---:|---:|---:|
| Plain LeviathanText | 19.51% | 29.33% | 12.14% | 24.16% | 22.08% |
| Neon edition | 23.34% | 7.04% | 35.59% | 13.93% | 24.75% |
| Neon raw | 30.77% | 20.02% | 38.85% | 24.29% | 64.75% |
| Stock Kraken | 42.36% | 48.51% | 37.75% | 44.56% | 44.47% |
| Qwen4 | 51.00% | 27.22% | 68.86% | 38.58% | 78.55% |
| OCRia-1 BF16 | 222.50% | 27.88% | 368.64% | 41.82% | 250.16% |

Lower is better. All columns except strict ignore case. Extra characters count as insertions, so CER can exceed 100%. OCRia produced 59,125 edits against 26,573 reference characters. Basel 267v alone contained 512 image labels. Basel 268v devolved into sequential numbers.

The normal-stop column compares every workflow on the same 13 pages. This subset favors Bezae and excludes OCRia's seven token-limit failures (Basel 267v, 268v, 269r, 269v, 279v, 280r and 280v). A normal stop does not guarantee a transcription. Basel 267r returned only image descriptions. The high strict CER on Bezae reflects, in part, uppercase output against predominantly lowercase references.

## How the comparison ran

The desktop oMLX server returned HTTP 409 for the installed OCRia BF16 GGUF because its Splash backend does not support that model. A separate oMLX 0.8.5 server on localhost port 18086 loaded the original [LlamaIndex OCRia-1 BF16 checkpoint](https://huggingface.co/llamaindex/OCRia-1/tree/489f5fa8f63858545368b9aff44256bbea6e46bc) as a vision model. The weight file matched the upstream SHA-256. No Q8 weights or cloud inference were used.

Two pilots used the [Qwen4 protocol](../qwen4-omlx-neon-paired20-2026-12-09/README.md). Bezae 60v returned eight strings for nine images. Basel 267r hit the 2,048-token ceiling. Neither pilot contributed to the scores.

For the scored run, OCRia received one PNG per page, assembled from the same 627 hash-checked original line crops in order, with white margins and eight pixels between lines. No crop was rescaled during assembly. The single extreme-aspect crop was used in its original form. OCRia received the checkpoint's system prompt and only the image as user input, with temperature zero, thinking disabled and 4,096 output tokens per page. The comparison measures workflows on identical references. The models differ in prompt and image presentation.

Only the outer Markdown fence and surrounding whitespace were removed. The scorer retains image labels, repetitions, internal spacing and line breaks. It uses the archived NFC and case-folding rules and pools edit counts by reference length. An independent C++ implementation checked all 40 new distances. The five archived aggregate scores were also recomputed from per-page counts.

## Reproduction

With the original private evaluation archive present, run `bash docs/evaluation/ocria-omlx-paired20-2026-12-13/serve.sh` from the repository root. This downloads about 10.4 GB if the checkpoint is absent. In another terminal run `python3 docs/evaluation/ocria-omlx-paired20-2026-12-13/replay.py` with Python 3.12, Pillow and clang++ installed. Add `--pilot` for the separate nine-image checks. Saved responses in `.artifacts/experiments/ocria-omlx-paired20-2026-12-13/` are reused after checking the request hashes.

[Per-page counts](counts.json) · [Replay and scoring](replay.py) · [Server setup](serve.sh)
