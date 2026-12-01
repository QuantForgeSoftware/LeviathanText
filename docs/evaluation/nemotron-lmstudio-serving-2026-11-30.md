# Nemotron: LM Studio serving correction — November 30, 2026

The main LM Studio/direct-MLX discrepancy was a prompt-template defect. LM Studio appended the literal string `<image-1>` to Nemotron's six-token task prompt. Those five additional text tokens caused missing leading box coordinates and runaway output on the original white blank. A supported, model-specific template override removes the marker while the image still travels separately. The correction is installed and survives unloading/reloading Nemotron.

This fixes the demonstrated serving defect. It does **not** establish exact cross-runtime output parity or manuscript recognition quality. The expanded blank test fails in both runtimes, and two box coordinates still differ. No manuscript images were submitted and no training ran.

## Reproduction and causal evidence

Repository baseline: `11d22e61beb97a0fd585a468777d01f940827c3f`. Original generated-image assessment: [baseline receipts](../../.artifacts/experiments/nemotron-assessment-20261130T202008Z/). Investigation and final controls: [serving-fix receipts](../../.artifacts/experiments/nemotron-serving-fix-20261130T202734Z/). These are local, ignored artifacts, not committed datasets. The latter directory contains registration, scripts, frozen protocols, raw requests/responses, input logs and summaries; preserve it with this report.

The exact intended input is:

```text
</s><s><predict_bbox><predict_classes><output_markdown><predict_text_in_pic>
```

- Direct token IDs: `[2, 0, 50004, 50008, 50001, 50009]`.
- Original LM Studio input log: the same string followed by `<image-1>`; this contributes `[50, 8874, 35, 39, 52]`, for 11 text tokens.
- Eight native isolation runs crossed English/white-blank images, clean/polluted prompts, and repetition penalty 1.0/1.1. Adding the marker reproduced incomplete boxes and blank output running to the 768-token limit. Removing it restored complete English boxes and empty white-blank output at both penalties.
- Changing the HTTP field from `repetition_penalty` to LM Studio's documented `repeat_penalty` did not fix the defect. Final HTTP requests use `repeat_penalty: 1.1` and omit the undocumented `skip_special_tokens` field. Raw coordinate/class tokens remain in responses.

Evidence: `model-input.ndjson`, `prompt-isolation-plan.json`, `prompt-isolation.py`, all eight `isolation-*.json` records, and `original-*`/`repeat_penalty-*` request/response pairs. This is a controlled input intervention, not an inference from coincidentally different OCR output.

## Installed correction and rollback

In LM Studio's model library, the Nemotron model's gear → Inference → Prompt Template now uses [this Jinja template](assets/nemotron-3.5-parse-lmstudio.jinja). It strips the observed image marker from string content and retains text parts when content is a multimodal array. It changes only this model's default template. Weights, tokenizer, processor and the downloaded template are untouched: all 17 previously hashed model artifacts match the baseline in `model-unchanged.json`.

Persistent setting:

```text
~/.lmstudio/.internal/user-concrete-model-default-config/geoHeil/Nemotron-3.5-Parse-MLX-8bit.json
```

`corrected-model-defaults.json` retains the installed setting. There was no preceding Nemotron override file. To roll back, reset **only Prompt Template** in this model's defaults. Use the supported UI, not edits to the downloaded model or vendor runtime.

The qualified request shape is **one image per request**, one fresh user message containing the exact task string and an `image_url` data URI, with no conversational system prompt or previous chat history. Text-first and image-first content were exercised. This is not a generic template repair for other VLMs or multiple images.

Parameters: `temperature: 0`, `top_p: 1`, `top_k: 1`, `repeat_penalty: 1.1`, `max_tokens: 768`, with both JSON and SSE transport. For native `mlx_vlm.generate`, the parameter name is `repetition_penalty`. The 768-token cap bounds these small controls; it is not a proposed manuscript-page limit. Always record truncation as partial output.

## Post-reload verification

Seven generated images were frozen before testing. Each ran twice in native MLX, twice through HTTP JSON, and once through HTTP SSE: **14 native + 21 HTTP generations**. The four original images were reused byte-for-byte; new controls were a tinted blank, an odd-sized mixed English/Greek image, and a two-column image. See `verification/protocol.json`, `verify-serving.py` and `verification-summary.json`.

| Check | Observed result |
| --- | --- |
| Actual rendered HTTP input | All 21 logged prompts equal the six-token task string; all 14 JSON usage records report six prompt tokens |
| Completion and structure | All 35 generations stop normally; every nonempty result consists of complete box/class blocks |
| Text parity, preserving Unicode and whitespace | 21/21 HTTP outputs match native text after removing only structural tokens |
| Repeat and streaming stability | Native repetitions match; HTTP repetitions and SSE match, on all seven fixtures |
| Exact raw output parity | 15/21 HTTP outputs match native; two fixtures differ only in one coordinate each |
| Original white blank | Empty in both routes, including after reload |
| New tinted blank | **Fails:** both routes invent `la cane to` in a page-sized `Picture` block |

The preregistered combined gate therefore **fails its blank-empty criterion**. Do not reclassify matching hallucinations as correct recognition. The serving regression itself is corrected; a universal blank-safety claim is not supported.

Residual coordinate differences are reproducible: polytonic `y2` is 0.5188 native / 0.5227 HTTP (1.95 pixels at height 500); the second odd-sized box is 0.5289 / 0.5312 (about 1.05 pixels at height 457). Reducing LM Studio parallel slots from four to one did not eliminate the original coordinate difference. Its precise numerical cause remains unisolated; batch/prefill arithmetic is a hypothesis, not a proven diagnosis. Freeze one runtime for benchmark scoring instead of mixing its outputs with another.

Both routes also change the standalone lunate sigma `Ϲ` into `Σ`. The smaller two-column fixture produces Latin-looking substitutions in the last Greek line. These are retained model/conversion limitations, not corrected by the template or silently normalized away. Generated font controls establish neither palaeographic accuracy nor reading-order quality.

## Runtime and model identity

| Component | Tested value |
| --- | --- |
| Hardware | Apple M5 Max, 64 GiB unified memory |
| LM Studio | 0.4.26+4; selected MLX backend 1.15.2 |
| Vendor runtime | `app-mlx-generate-mac26-arm64@44`; mlx-engine `8142de9` |
| Libraries | MLX 0.32.4; mlx-vlm 0.8.0; mlx-lm 0.31.4.dev132; Transformers 5.24.0 |
| Actual model directory | `~/.lmstudio/models/geoHeil/Nemotron-3.5-Parse-MLX-8bit` |
| LM Studio model key and loaded identifier | `nemotron-3.5-parse-mlx` |
| Architecture | `nemotron_parse_v3_5` |
| Conversion | 8-bit affine language-model weights/embeddings, group 64; vision tower bfloat16; autoregressive generation, no MTP |
| NVIDIA source revision | `e7ea79242a87ea0ad3919b672bfedb429a683206` |
| Model safetensors SHA-256 | `ce996e62d3d3e5d6ed4f347ff87bfaa4bbe2a2d9a964b754882c7f48efd3213c` |
| Final loaded state | Correct model, idle, context 16384, parallel slots 1; no other loaded model |

Direct tests used the Python interpreter bundled with that same selected LM Studio runtime, so they do not compare unrelated installed MLX versions. No package upgrades were made. For a long-lived benchmark, freeze an independent environment plus package/source hashes; an application-managed runtime can change during an update.

Reload command, using the exact model key returned by `lms ls --json`:

```sh
lms load nemotron-3.5-parse-mlx --context-length 16384 --parallel 1 --identifier nemotron-3.5-parse-mlx --yes
lms ps --json
```

Validate physical `path` and `architecture`, not merely the requested alias, before dispatch. An earlier attempt using the repository path as a model key triggered fuzzy selection and began loading Qwen3-VL under that alias. The owned load was stopped, the wrong model unloaded, and an exploratory 30-second HTTP timeout excluded. No accepted result comes from that model. `reload-incident.json` preserves this failure; subsequent records validate the exact Nemotron identity. The template is persistent; the one-slot load setting applies to the current instance, not a newly saved load default.

To repeat the diagnostic, copy `verify-serving.py` into a new sibling experiment directory, then run its `prepare`, `native` and `http` stages sequentially. Use the pinned runtime's Python for `prepare`/`native`, keep the baseline directory available, and retain the new raw outputs separately. The script asserts the model's physical identity before HTTP calls. These artifact-only Python probes are diagnostics, not a new first-party product service. Timings are retained but are not a throughput comparison: repeated HTTP requests can benefit from caches.

## Inference software recommendation

1. **On this Mac, use pinned native `mlx-vlm` as the benchmark reference.** It exposes the raw task prompt, tokens and generation results directly. Keep serial requests and one environment/model revision while comparing Greek results. The existing 8-bit conversion is a useful initial candidate; evaluate a higher-precision/source-weight control separately before attributing its limitations to NVIDIA's original model.
2. **Use corrected LM Studio for interactive testing and local HTTP integration.** It now transports this protocol correctly on the tested controls and offers convenient model management. Record its rendered prompt, backend build, template and model hash with every benchmark; do not assume an OpenAI-shaped endpoint guarantees identical model input or output.
3. **For a Linux/NVIDIA GPU deployment, prefer vLLM with native Nemotron Parse support.** NVIDIA documents a base serving path and optional DFlash2 acceleration. Establish base quality first, then qualify speculative decoding and concurrency separately. This is a deployment recommendation, not a measured speed comparison or a reason to move the present Mac experiment.

Before using LeviathanText's existing benchmark command, add a Nemotron-specific request/output adapter. `VlmBenchmarkCommand` currently hardcodes conversational diplomatic instructions, and `VisionHttpProvider` requires and sends a system prompt. Changing only the model ID would recreate a protocol mismatch. Preserve raw output and map text/boxes explicitly; keep model output separate from human-approved diplomatic text. No product provider code or scholarly scoring rules changed in this serving correction.

Relevant primary documentation: [NVIDIA serving and task prompt](https://huggingface.co/nvidia/Nemotron-3.5-Parse/blob/main/docs/serving.md), [LM Studio per-model templates](https://lmstudio.ai/docs/app/advanced/prompt-template), [LM Studio chat parameters and input logging](https://lmstudio.ai/docs/developer/openai-compat/chat-completions), [mlx-vlm](https://github.com/Neywa-Labs/mlx-vlm). The conversion's local `PARITY.md` independently disclaims universal output parity; it is provenance context, not a replacement for these controls.

## Scope of validation

Live before/after inference, native prompt isolation, reload persistence, JSON/SSE comparison, template rendering, model-artifact hashes and document/diff checks cover this configuration/documentation change. No application binaries or product tests changed, so the full .NET/Angular suites were not rerun. The local input logger was stopped. Manuscript benchmarking, fine-tuning, quantified speed claims and release acceptance remain outside these results.
