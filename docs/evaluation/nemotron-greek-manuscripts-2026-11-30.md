# Nemotron and LeviathanText on Greek manuscript lines

November 30, 2026. On 213 lines from two Greek minuscule manuscripts, the unmodified 8-bit Nemotron model made 7,141 character edits against the publisher transcriptions. LeviathanText's P46 checkpoint made 8,651 and its P01 pilot made 8,249. The largest gain came on Stavronikita 53. All three systems missed every exact line. I would keep Nemotron available for a reader to consult and keep automatic acceptance off for these hands. [Read the manuscript crops and all three outputs side by side](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/side-by-side.html) · [Line-by-line JSONL](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/paired-lines.jsonl) · [Machine-readable comparison](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/paired-comparison.json)

## Results

Character error rate (CER) is insertions, deletions and substitutions divided by the number of reference characters. The scorer uses Unicode scalars after NFC normalization. Spaces, accents, punctuation, case and sigma forms all count. The figures below pool edits and reference characters within each row. Repetitions and blank controls contribute zero extra manuscript lines. [Scoring policy](vlm-benchmark-scoring.md)

| Manuscript | Lines | Reference characters | Nemotron CER | P46 R0 CER | P01 pilot CER |
| --- | ---: | ---: | ---: | ---: | ---: |
| EPARCHOS / Add. 6791 | 114 | 5,782 | 88.34% | 94.45% | 90.97% |
| Stavronikita 53 | 99 | 3,288 | 61.83% | 97.02% | 90.91% |
| **Both manuscripts** | **213** | **9,070** | **78.73%** | **95.38%** | **90.95%** |

Nemotron made fewer edits than P46 on 183 lines, tied on 12 and made more on 18. Against P01 it won 153, tied 18 and lost 42. All 213 manuscript predictions from each system were nonempty. The two CRNNs typically returned short strings. Deletions accounted for 8,350 of P46's 8,651 edits and 6,689 of P01's 8,249. Nemotron's largest error category was substitutions, with 5,718.

On EPARCHOS, 109 of Nemotron's 114 predictions contained a Latin letter and only 18 contained a Greek letter. All 114 references contain Greek letters and three also contain Latin letters. On Stavronikita, 94 of 99 predictions contained Greek and 23 contained Latin. These counts can overlap. On the white blank Nemotron returned empty text. On the tinted blank it emitted `la cane to` in a `Picture` block. P46 returned `ε` and P01 returned `εωο` on both blanks. [Parsed blocks and per-line scores](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/adapter-score.json)

## Samples and baselines

The six pages from each codex were selected before manuscript inference. The frozen protocol used the repository's ordinal development-page split and took six evenly spaced pages from each eligible list. All lines with valid geometry and a direct, nonblank PAGE transcription were eligible. Sixteen lines with editorial markup delimiters were excluded. The same RGB PNG for each retained line, cropped with LeviathanText's default line margins, went to all three systems. The references came from the publisher's direct line field. They can contain editorial word division, abbreviation expansions and diacritic conventions. The study measured recognition with supplied line geometry on two previously studied codices. Manuscript-wide layout quality, independent diplomatic accuracy and transfer to new codices remain unmeasured. [Frozen cohort hashes](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/cohort/freeze.json) · [Source pages, line polygons and exclusions](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/cohort/provenance.json) · [Project source audit](../data/local-greek-page-intake-2026-11-04.md)

- **EPARCHOS v1.0** is a Greek manuscript dated around 1500–1530 with two named hands. The deposit credits Aleksandros Papazoglou, Ioannis Pratikakis, Kleopatra Markou and Lazaros Tsochatzidis. [Publisher deposit](https://zenodo.org/records/4095301)
- **Stavronikita 53 v1.0** is a four-Gospel manuscript dated 1301–1350. The deposit credits Ioannis Pratikakis, Aleksandros Papazoglou, Symeon Symeonidis and Lazaros Tsochatzidis. Both deposits carry a record-level CC BY 4.0 license. Images were cropped for the local comparison. [Publisher deposit](https://doi.org/10.5281/zenodo.5595669) · [Project source and rights inventory](../data/manuscripts.md)

The primary installed comparison was the documented seed-42 P46 R0 fixed-budget final checkpoint, epoch 544, step 5,984, weights SHA-256 `e25845ad1f29d7ec125f57ca83f7cb5d5f2ddc5fc1bd226bf3a3a25193c8fc39`. The secondary comparison was the installed P01 height-16 augmented pilot, step 2,398, weights SHA-256 `03952a43d94bf9e53d8f5de886d3470057a2db55222c01d14172111a47b06fda`. Both were trained on papyrus. The project also records a manuscript-specific Stavronikita experiment. Its temporary weights were unavailable on this Mac, so its historical scores cannot supply a matched comparison here. [P46 checkpoint selection](../handoffs/VLM-B1.md) · [Historical manuscript experiment](../data/manuscripts.md#10-man-02a-execution-record-2026-10-19-single-instance-mode-instance-a-absorbed-all-packages)

Each OCR checkpoint used the production model loader, its own height-16 preprocessing and default greedy CTC decoder, with one crop at a time and two CPU threads. The standalone public `image ocr --mode line` command reproduced all six spot checks across the two checkpoints, both manuscripts and the white control. [OCR replay source](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/BaselineReplay/Program.cs) · [Public CLI checks](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/public-cli-check/checks.json)

## Adapter and inference runtime

The CLI accepts `--response-format nemotron-parse-v1` and `--nemotron-runtime mlx-vlm|lm-studio`. The adapter sends the model's six control tokens and one image, retains raw output, and decodes normalized rectangles, classes and text in emission order. Scoring preserves whitespace and text from all classes. Malformed output retains the captured string and a failure status. A clean empty response yields an empty block list. A completed response reporting a different prompt-token count fails validation. [Adapter parser](../../src/LeviathanText.AI/NemotronParse.cs) · [NVIDIA model card](https://huggingface.co/nvidia/Nemotron-3.5-Parse)

The benchmark ran on an Apple M5 Max with 64 GiB of memory and macOS 27.2.1. Standalone `mlx-vlm==0.8.0` served the existing geoHeil MLX conversion locally. Its language weights use 8-bit affine quantization and the vision tower uses bfloat16. Weights SHA-256 was `ce996e62d3d3e5d6ed4f347ff87bfaa4bbe2a2d9a964b754882c7f48efd3213c`, converted from NVIDIA revision `e7ea79242a87ea0ad3919b672bfedb429a683206`. The CPython 3.11.18 lock includes MLX and MLX Metal 0.32.4 and Transformers 5.24.0. A second installation matched the versions and package payloads of all 67 wheels. [Wheel lock](assets/nemotron-mlx-0.8.0-macos-arm64-py311.lock) · [Installation verification](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/runtime-pin-verification.json) · [All model file hashes](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/model-hashes.json)

Each system ran three shuffled passes with order seeds 42, 1729 and 2026. Nemotron used greedy decoding, a 512-token cap, a 1.1 repetition penalty and serial requests. Every one of the 645 adapter requests reported six prompt tokens, ended with `stop` and produced a parseable result. Every model repeated its output exactly. A separate native `mlx_vlm.generate` pass matched the adapter's raw generation byte for byte on all 215 images, including coordinates, classes and the two blank controls. The initial synthetic warmup exposed an upstream SSE convention, `tool_calls: null`. The adapter now accepts that explicit absence. All three warmups passed before manuscript inference. [Native replay](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/native-reference.py) · [Run manifest](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/adapter-run/run-manifest.json) · [Earlier LM Studio investigation](nemotron-lmstudio-serving-2026-11-30.md)

After warmup, the median adapter request took 62.3 ms, the direct MLX call 70.6 ms, P46 1.10 ms and P01 1.09 ms. Timings include the two blank controls. The adapter timer covers request encoding and HTTP streaming, the native timer covers PIL decoding and generation, and the OCR timer covers PNG decoding, digest, preprocessing and CTC recognition. These are timings at the named boundaries on this Mac. [Timing distributions](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/paired-comparison.json)

## Replay on this Mac

From the repository root, start the model from the retained benchmark environment. To recreate the environment, install CPython 3.11.18 and use `uv pip sync --python <venv>/bin/python --require-hashes docs/evaluation/assets/nemotron-mlx-0.8.0-macos-arm64-py311.lock` in an empty arm64 virtual environment.

```sh
run=.artifacts/experiments/nemotron-manuscripts-20261130T210846Z
model_dir="$HOME/.lmstudio/models/geoHeil/Nemotron-3.5-Parse-MLX-8bit"
HF_HUB_OFFLINE=1 "$run/mlx-env/bin/python" -m mlx_vlm.server \
  --host 127.0.0.1 --port 18743 --max-num-seqs 1 --vision-cache-size 0 --model "$model_dir"
```

In a second terminal at the repository root, use a fresh output directory for each replay.

```sh
run=.artifacts/experiments/nemotron-manuscripts-20261130T210846Z
model_dir="$HOME/.lmstudio/models/geoHeil/Nemotron-3.5-Parse-MLX-8bit"
replay=$(mktemp -d)
dotnet run -c Release --project src/LeviathanText.Cli -- benchmark vlm "$run/cohort/manifest.json" \
  --endpoint http://127.0.0.1:18743/v1 --model "$model_dir" --response-format nemotron-parse-v1 \
  --nemotron-runtime mlx-vlm --out "$replay/run" --max-output-tokens 512 \
  --repetitions 3 --max-requests 645 --allow-provisional
dotnet run -c Release --project src/LeviathanText.Cli -- benchmark vlm-score "$replay/run" \
  --references "$run/cohort/references.json" --out "$replay/score.json"
```

Raw receipts, model inputs, source archives and checkpoints live in the local experiment directory. The release build passed with zero warnings and errors. The repository engineering gate passed 3,941 tests, with 18 opt-in or policy-sentinel cases skipped. Offline scoring after the release build reproduced the original score file byte for byte. [Experiment files](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/) · [SHA-256 inventory](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/evidence.json) · [Engineering verification](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/engineering/) · [Comparison and integrity checks](../../.artifacts/experiments/nemotron-manuscripts-20261130T210846Z/compare-runs.py)

For future adaptation, NVIDIA publishes a supervised fine-tuning recipe that accepts image/target pairs. A Greek handwriting experiment could use reviewed line images and diplomatic targets, with complete manuscripts reserved to measure transfer. The results above measure the original weights. [NVIDIA fine-tuning recipe and worked example](https://huggingface.co/blog/nvidia/building-on-nemotron-35-parse-open-data-fine-tunin)
