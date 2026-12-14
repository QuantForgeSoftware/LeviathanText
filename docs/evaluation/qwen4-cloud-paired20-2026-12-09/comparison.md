# OCR comparison on the Qwen4 Basel and Bezae pages

All workflows use the same 20 source pages and references. The cloud models use the 627 Qwen4 crop rows. 3 whole pages currently have complete transcriptions from every workflow.

| Workflow | Complete pages | CER on completed subset | CER on common pages | Strict CER on common pages |
|---|---:|---:|---:|---:|
| MiniMax M4 | 6/20 | 28.43% | 29.96% | 95.47% |
| DeepSeek V4.1 Flash 1017 | 7/20 | 18.71% | 17.65% | 85.29% |
| Qwen4 | 20/20 | 51.00% | 23.90% | 88.63% |
| Archived Neon raw | 20/20 | 30.77% | 19.49% | 95.84% |
| Archived Neon edition | 20/20 | 23.34% | 6.28% | 6.28% |
| Plain LT | 20/20 | 19.51% | 28.85% | 30.58% |
| Stock Kraken | 20/20 | 42.36% | 50.10% | 51.40% |

Use the common-page columns for direct comparisons. The completed-subset column can use different pages.
CER is pooled by reference character count. The primary score ignores letter case.

[Per-page scores and coverage](comparison-counts.json) · [Protocol](README.md)
