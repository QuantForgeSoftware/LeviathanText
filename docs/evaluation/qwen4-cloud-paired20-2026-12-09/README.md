# MiniMax and DeepSeek on the Qwen4 Basel and Bezae cohort

The 12:08 p.m. Chicago continuation on December 9 uses the 20 pages from the latest Qwen4 replay with archived Neon OCR. Both cloud models share the 627 ordered crops, page references and Qwen4 primary transcription prompt. For the single crop recovered by Qwen4 with white padding, both cloud runs use the same padded image. The earlier MiniMax hard-page checkpoint remains in its original directory. [Qwen4 and archived Neon benchmark](../qwen4-omlx-neon-paired20-2026-12-09/README.md)

The new runs use OpenCode Go, low reasoning effort, a 32,768-token completion ceiling and at most nine crops per request. Qwen4 had its own local decoding settings and recovery prompts. Historical Neon used the archived layout with a mix of contact-sheet and direct-crop requests. The comparison reports raw Neon and the archived edition output separately.

From the repository root, verify the Go allowance first. Run MiniMax and wait for every batch to have a terminal outcome before starting DeepSeek. Exit code 2 indicates a Go quota stop. Query the reset time and schedule continuation from the saved receipts after the next reset. If DeepSeek access fails, inspect its saved error before dispatching more requests. Exit code 1 can indicate a model completion failure. The coverage counts record which pages still need an attempt.

```sh
python3 docs/evaluation/qwen4-cloud-paired20-2026-12-09/paired.py minimax-m4
python3 docs/evaluation/qwen4-cloud-paired20-2026-12-09/paired.py deepseek-v4.1-flash
```

Each run reconstructs outputs from saved receipts and refreshes the [comparison](comparison.md) and [per-page counts](comparison-counts.json). CER uses the same reference and Unicode profiles as Qwen4. The paired CER columns use only complete pages shared by all workflows. Cloud scores are independently verified by C++ edit distance. Inference receipts and transcriptions live under `.artifacts/experiments/qwen4-cloud-paired20-2026-12-09/`.
