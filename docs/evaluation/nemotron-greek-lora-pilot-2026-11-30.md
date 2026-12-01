# Greek manuscript fine-tuning pilot

November 30, 2026. On every labeled line in the published **Stavronikita 79** collection, a small decoder LoRA reduced Nemotron's character error rate from **59.70% to 55.25%**. It saved 1,211 edits across 27,248 reference characters. The two installed LeviathanText OCR checkpoints scored 90.75% and 93.02%. All four systems missed every exact line. [Adapter ZIP with configuration and usage](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/nemotron-greek-lora.zip) · [Inspect the 803 line images and all four readings](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/readings.html)

## Held-out results

Each system recognized the same verified PNG for each line. CER divides total insertions, deletions and substitutions by total reference Unicode scalars after NFC normalization. Case, accents, punctuation, spaces and sigma forms count. The primary denominator covers all 803 lines on all 40 published pages, including editorial marks in the source references. [Product scoring policy](vlm-benchmark-scoring.md) · [Paired scores and per-page results](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/paired-comparison.json)

| Recognizer | Edits | CER | Exact lines |
| --- | ---: | ---: | ---: |
| Nemotron with Greek LoRA | 15,055 | 55.25% | 0 / 803 |
| Base Nemotron, same 8-bit weights | 16,266 | 59.70% | 0 / 803 |
| LeviathanText P01 augmented pilot | 24,727 | 90.75% | 0 / 803 |
| LeviathanText P46 R0 final checkpoint | 25,346 | 93.02% | 0 / 803 |

The paired reduction was **4.44 percentage points**, or **7.45% fewer edits** than base, calculated before rounding. Tuning improved 442 lines, tied 78 and worsened 283. It improved 38 pages, tied one and worsened one. On the 520 lines without editorial delimiters, CER fell from 56.67% to 53.27%. On the other 283 it fell from 64.72% to 58.55%. [Line-level edits and raw output](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/paired-lines.jsonl)

Tuning reduced deletions from 4,298 to 2,750 and substitutions from 11,531 to 11,071. Insertions rose from 437 to 1,234. Base Nemotron used Latin letters on 172 lines. The tuned model used Greek letters on every line and Latin letters on none. Two publisher references contain Latin letters. Both Nemotron runs returned complete, parseable outputs on all 803 manuscript lines.

The white-blank control exposed a regression. The base returned empty text. The tuned checkpoint produced Greek-looking text until the 512-token limit on both independent server loads. The first evaluation wrapper stopped on that warmup status, before any tuned manuscript generations. The successful retry retained the truncation and continued with the same weights, images, decoding settings and scorer. This adapter still requires human review, including for plausible-looking additions. [Base control outputs](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/base-warm/results.jsonl) · [First tuned controls](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/tuned-warm/results.jsonl) · [Repeated tuned controls](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/tuned-verified-warm/results.jsonl)

## Data split and training

The whole held-out codex was outside the earlier two-manuscript Nemotron benchmark. Source archives, line selection, geometry, optimization settings, checkpoint-selection rule and decoding settings were frozen before training. All 803 eligible test lines were scored. No held-out image or transcript entered fitting or checkpoint selection. There were zero identical page hashes, crop hashes or NFC line transcriptions between the test set and either source split. [Frozen protocol](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/protocol.json) · [File hashes](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/freeze.json) · [Split and page assignments](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/splits.json)

| Use | Manuscript sources | Pages represented | Lines |
| --- | --- | ---: | ---: |
| Training | EPARCHOS and Stavronikita 53 | 112 | 192 each, 384 total |
| Validation | Separate pages of the same two codices | 24 | 32 each, 64 total |
| Final test | Stavronikita 79 | 40 | 803 |

Within each training witness, selection used a deterministic hash of the page and line ID, the project's development-page assignment and a quota per witness. Training and validation used direct line transcriptions without editorial markup delimiters. The targets combined the PAGE line rectangle in crop coordinates, NFC publisher text, the `Text` class and the end token. Images were cropped using the same LeviathanText line margins as the earlier benchmark. The transcriptions are publisher labels, provisional for diplomatic use. Geometry was supplied for every test line. One held-out codex measures transfer to that witness. The original model's pretraining exposure is unknown. [Crop preparation](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/prepare.py) · [Earlier matched benchmark](nemotron-greek-manuscripts-2026-11-30.md)

The run used the Apple M5 Max, CPython 3.11.18, `mlx-vlm==0.8.0` and `mlx==mlx-metal==0.32.4`. Vision features were frozen and cached. A direct full-model forward pass matched the cached-feature training path exactly on the training probe. The tied embedding and original weights stayed frozen. Rank-8 LoRA with alpha 16 and zero dropout updated the query and value projections in all ten decoder layers, **286,720 trainable parameters**. AdamW used a 0.0002 learning rate, weight decay 0.01, bias correction, gradient-norm clipping at 1 and four accumulated lines per update. Cross-entropy covered only the target tokens. [Pinned wheel lock](assets/nemotron-mlx-0.8.0-macos-arm64-py311.lock) · [Training driver](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/fit.py) · [Training checks](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/fit-setup.json)

The fixed budget was three epochs, 96 updates per epoch. Source-validation loss per target token was 5.203 for the base, then 1.803, 1.674 and 1.575 after each epoch. The lowest validation loss selected epoch 3 before test inference. Its 1,151,457-byte adapter has SHA-256 `04bf8e82e8c6a2224db2f60b017aeb6577df78541f7d4c0d90ed226a09033951`. Base weights SHA-256 is `ce996e62d3d3e5d6ed4f347ff87bfaa4bbe2a2d9a964b754882c7f48efd3213c`. [Checkpoint selection](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/selection.json) · [Adapter configuration](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/checkpoints/epoch-3/adapter_config.json)

## Inference and verification

The project CLI used the same six-token task prompt, one image, greedy decoding, a 1.1 repetition penalty and 512 output tokens for both Nemotron arms. Separate pinned local servers loaded the base alone or the base with the selected adapter. Both reported six input tokens and `stop` on all manuscript requests. A fresh native MLX load matched all 40 saved LoRA tensors exactly and reproduced the served output on the first, middle and last lines for both variants. The existing P46 and P01 packages used their own preprocessing and default greedy CTC decoding. Both are papyrus-trained. Each CPU checkpoint repeated its predictions exactly in three passes, and the public `image ocr` command matched all six spot checks. A second edit-distance implementation matched the project scorer on all 3,212 model/line pairs. [Base reload](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/base-reload.json) · [Tuned reload](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/tuned-reload.json) · [Public OCR checks](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/public-ocr-check/checks.json) · [Independent distance check](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/compare.py)

To serve the selected adapter on this Mac, run the following from the repository root. The original LM Studio model directory supplies the base weights.

```sh
pilot=.artifacts/experiments/nemotron-greek-lora-20261201T010804Z
prior=.artifacts/experiments/nemotron-manuscripts-20261130T210846Z
HF_HUB_OFFLINE=1 "$prior/mlx-env/bin/python" -m mlx_vlm.server \
  --host 127.0.0.1 --port 18743 --max-num-seqs 1 --vision-cache-size 0 \
  --model "$HOME/.lmstudio/models/geoHeil/Nemotron-3.5-Parse-MLX-8bit" \
  --adapter-path "$PWD/$pilot/checkpoints/epoch-3"
```

The complete local replay script creates a fresh experiment directory, repeats the predeclared fit, runs the four recognition arms and rebuilds the paired report. Runtime setup and archive hashes are recorded with the evidence. [Replay script](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/replay.sh) · [Evidence inventory](../../.artifacts/experiments/nemotron-greek-lora-20261201T010804Z/evidence.json)

## Data attribution

The EPARCHOS deposit credits Aleksandros Papazoglou, Ioannis Pratikakis, Kleopatra Markou and Lazaros Tsochatzidis. Stavronikita 53 and 79 credit Ioannis Pratikakis, Aleksandros Papazoglou, Symeon Symeonidis and Lazaros Tsochatzidis. All three carry a record-level CC BY 4.0 license. The pages were cropped locally, and the original direct line strings were retained alongside the OCR readings. [EPARCHOS](https://doi.org/10.5281/zenodo.4095301) · [Stavronikita 53](https://doi.org/10.5281/zenodo.5595669) · [Stavronikita 79](https://doi.org/10.5281/zenodo.5578136) · [Project raster audit](../data/manuscript-raster-intake-2026-11-05.md)
