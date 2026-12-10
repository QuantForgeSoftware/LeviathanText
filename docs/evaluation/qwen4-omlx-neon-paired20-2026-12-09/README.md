# Qwen4 replay on 20 pages with archived Neon OCR

Qwen4 completed **20/20 pages** using the archived Neon line geometry. The sample includes 627 line crops. No new Neon requests were made.

Character error rate (CER) is pooled by reference character count. Lower is better.

| Workflow | Matched pages | Case-insensitive CER | Strict CER |
|---|---:|---:|---:|
| Plain LT | 20 | 19.51% | 22.08% |
| LT crops + Qwen4 | 20 | 51.00% | 78.55% |
| LT + Neon, raw | 20 | 30.77% | 64.75% |
| LT + Neon, edition | 20 | 23.34% | 24.75% |
| Stock Kraken | 20 | 42.36% | 44.47% |

## Method

The cohort contains the 18 earlier and fresh published Basel and Bezae pages with saved full-page Neon readings, plus Basel 269r and 269v from the archived development runs. The two development pages were chosen by folio order before Qwen inference. These are paired retrospective results on two manuscripts.

Both recognizers had the same line geometry and page references. Qwen received individual archived line crops in batches, with the same prompt and settings as the previous local test. Historical Neon used contact sheets on the earlier pages and fresh Bezae, and direct full-resolution masked crops on fresh and development Basel. The direct Basel crops were reproduced byte-for-byte from the sealed PNG hashes. Neon edition text includes archived lowercase and word-spacing processing. Qwen received only pixels and left its emitted case and spacing as generated. Plain LT and stock Kraken used their own archived layouts on the same images and reference text.

All 264 request hashes were reconstructed and 200 distances independently checked in C++. The final retry added white padding to 1 crop(s) to fit oMLX’s aspect ratio limit while preserving source pixels. Inference and retries took about 7.3 minutes. Raw output and private provenance are in `.artifacts/experiments/qwen4-omlx-neon-paired20-2026-12-09/`.

[Numeric evidence](sample-counts.json) · [Runner](paired.py) · [Scorer](score.py) · [Earlier Neon evaluation](../csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md)

From the repository root, rebuild the crop exporter if needed, then run the replay and scorer. The replay reuses saved receipts on resumption.

```sh
dotnet build docs/evaluation/qwen4-omlx-neon-paired20-2026-12-09/crop-export/CropExport.csproj -c Release
python3 docs/evaluation/qwen4-omlx-neon-paired20-2026-12-09/paired.py
python3 docs/evaluation/qwen4-omlx-neon-paired20-2026-12-09/retry.py
python3 docs/evaluation/qwen4-omlx-neon-paired20-2026-12-09/score.py
```

## Per-page case-insensitive CER

| Cohort | Page | Plain LT | LT crops + Qwen4 | LT + Neon, raw | LT + Neon, edition | Stock Kraken |
|---|---|---:|---:|---:|---:|---:|
| bezae-earlier | ga05-60v | 34.16% | 21.24% | 22.92% | 10.44% | 52.12% |
| bezae-earlier | ga05-61v | 28.31% | 22.84% | 18.87% | 6.00% | 43.21% |
| bezae-earlier | ga05-62v | 32.01% | 28.97% | 24.16% | 11.82% | 49.24% |
| bezae-earlier | ga05-63v | 25.97% | 23.76% | 18.29% | 5.30% | 41.34% |
| bezae-earlier | ga05-64v | 42.05% | 28.09% | 17.93% | 5.65% | 58.48% |
| bezae-earlier | ga05-65v | 20.84% | 20.63% | 23.16% | 10.00% | 32.11% |
| basel-earlier | ga01-267r | 13.72% | 72.49% | 44.42% | 32.99% | 37.21% |
| basel-earlier | ga01-267v | 13.37% | 64.93% | 56.59% | 46.40% | 38.19% |
| basel-earlier | ga01-268r | 7.38% | 64.97% | 29.40% | 29.40% | 34.01% |
| basel-earlier | ga01-268v | 6.56% | 70.94% | 51.12% | 40.50% | 37.12% |
| bezae-fresh | ga05-81v | 28.74% | 29.20% | 17.52% | 4.74% | 43.61% |
| bezae-fresh | ga05-82v | 29.04% | 42.76% | 23.26% | 10.29% | 48.20% |
| bezae-fresh | ga05-83v | 26.71% | 26.39% | 17.52% | 3.46% | 56.09% |
| bezae-fresh | ga05-84v | 24.53% | 26.50% | 17.01% | 3.25% | 56.67% |
| basel-fresh | ga01-279r | 11.85% | 65.21% | 32.03% | 32.03% | 32.48% |
| basel-fresh | ga01-279v | 27.83% | 65.52% | 31.22% | 31.22% | 38.32% |
| basel-fresh | ga01-280r | 8.69% | 62.11% | 38.85% | 38.85% | 43.50% |
| basel-fresh | ga01-280v | 11.97% | 83.92% | 42.00% | 42.00% | 40.16% |
| basel-development | ga01-269r | 10.00% | 68.01% | 31.59% | 31.59% | 40.13% |
| basel-development | ga01-269v | 9.35% | 71.61% | 30.90% | 30.90% | 36.77% |
