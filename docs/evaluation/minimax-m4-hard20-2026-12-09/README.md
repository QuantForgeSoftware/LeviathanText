# MiniMax M4 hard-page sample: quota checkpoint

**The prepared 20-page run is blocked by OpenCode Go's five-hour usage limit. It is not complete.**

The updated key worked. M4 returned valid transcriptions for **28 of 128 batches**, covering **220 of 1,073 line crops**. There are **0 complete pages**, so no whole-page M4 CER is available. Thirteen batches exhausted the final 32,768-token completion ceiling. Subsequent requests received OpenCode's `GoUsageLimitError`; the queued runner was stopped after all earlier inference requests had saved receipts.

OpenCode reports a reset at **December 9, 2026, 12:07 p.m. America/Chicago** (`2026-12-09T18:07:31Z`). Its response offers the user an optional **Use balance** setting to continue on paid credits before the reset.

DeepSeek V4.1 Flash 1017 is prepared with the same 20 pages, crops and final prompt. **No DeepSeek inference has run yet.** The user's choice about restoring allowance or waiting remains pending; no automatic restart has been scheduled.

## Coverage

- 8 pages have actual M4 responses; 9 pages have request receipts, including quota rejections.
- 50 distinct batches have request receipts.
- Missing batches by cause: `{"invalid-completion": 13, "not-attempted": 78, "quota": 9}`.
- 87 batches remain pending because of quota or because they were not started.
- Valid responses and known invalid completions are preserved. Resumption reuses valid responses and retains token-limit failures rather than repeating identical requests.

## Method and verification

The selection is the 20 highest native case-insensitive CERs in the frozen 789-page benchmark, with page ID as a tie-breaker. The six-manuscript stress sample is retrospective, not representative or unseen. The existing baselines on all 20 pages are **61.92% current native CER** and **79.72% stock Kraken CER**. These are not M4 results.

The final protocol uses `minimax-m4` through OpenCode Go, low reasoning effort, up to nine full-resolution line crops per request, and a 32,768-token completion ceiling. The prompt explicitly permits U+FFFD for unreadable characters and empty strings for entirely unreadable lines. No reference text, passage labels or competing OCR are sent to the model.

Earlier preflights exhausted 16,384 high-effort reasoning tokens, 32,768 low-effort tokens, and 8,192 tokens in a single-crop diagnostic. Two identical pilot retries were interrupted and did not return final usage. The final prompt added explicit illegibility handling before any transcript scores were inspected. All pilot records are retained.

All 1,073 crop hashes and all source bindings were reverified. Every saved valid batch's request payload was reconstructed and hash-checked, and partial outputs were reconstructed from the raw responses. All 80 baseline scores were independently verified with Python bit-vector distance and C++ dynamic programming. All seven existing benchmark publication files retained their hashes. No new Neon calls were made.

## Evidence and resumption

- [Checkpoint counts, coverage and token receipts](sample-counts.json)
- [Runner](run_sample.py)
- [Independent scorer](score_sample.py)
- [Shared finalizer](../hard20-model-comparison-2026-12-09/finalize_received.py)

Private crops, response receipts, partial transcriptions and quota evidence are under `.artifacts/experiments/minimax-m4-hard20-2026-12-09/`. The partial files are explicitly named `partial-ocr.json`; missing rows are not fabricated.

After Go access is available, resume from the repository root:

```sh
python3 docs/evaluation/minimax-m4-hard20-2026-12-09/run_sample.py --workers 6
python3 docs/evaluation/hard20-model-comparison-2026-12-09/finalize_received.py .artifacts/experiments/minimax-m4-hard20-2026-12-09 --allow-pending
python3 docs/evaluation/minimax-m4-hard20-2026-12-09/score_sample.py
```

Then run the prepared DeepSeek preflight and sample, finalize and score it, and generate the combined report. The runner now stops dispatching new requests on an explicit Go quota error while preserving in-flight results.
