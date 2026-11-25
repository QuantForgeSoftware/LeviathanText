# LM Studio image-budget control and runtime extraction — November 6

**Status:** a documented, released experimental LM Studio load interface is available for qualification; an applied image-budget change has **not** been demonstrated. The multiline load-metadata omission is repaired in a separate offline tool. Frozen framing sidecars, inputs and failed screen results remain unchanged. This author made no LM Studio model load, inference, daemon query, training or fitting call.

## Supported interface findings

The public [CLI load guide](https://lmstudio.ai/docs/cli/local-models/load) lists context, placement, identity and lifetime controls without an image-token-budget flag. The retained installed CLI help likewise has no direct `--image-max-tokens` option. The [REST load contract](https://lmstudio.ai/docs/developer/rest/load) exposes no image-budget property. Neither absence establishes that all LM Studio interfaces lack support.

A deeper primary-source check found the experimental `llamaCppArgumentsOverride` property in the official [load configuration source at pinned commit 4b9af903](https://github.com/lmstudio-ai/lmstudio-js/blob/4b9af903e866808013524eece1e9ceb7a7f18c68/packages/lms-shared-types/src/llm/LLMLoadModelConfig.ts#L752). It applies to GGUF models served through LM Studio's llama-server engine protocol and controls generated/custom argument tokens. The [matching config schema](https://github.com/lmstudio-ai/lmstudio-js/blob/4b9af903e866808013524eece1e9ceb7a7f18c68/packages/lms-kv-config/src/schema.ts#L560) contains the corresponding argument-override type. This is a real LM Studio interface, rather than an invented OpenAI/Transformers request field or a replacement standalone server.

The released official `@lmstudio/sdk` **2.1.0** tarball was acquired for static inspection and verified against the npm registry SHA512 integrity value. Its declarations contain this property. The installed `lms` executable also contains the corresponding input schema and conversion to `llama.argumentsOverride`. Those observations establish candidate availability, **not that the installed daemon applies a particular flag correctly**. An ancillary installed plugin's older SDK1.5.0 lacks the property; its absence was not treated as the current CLI/daemon schema. No SDK was installed into product dependencies or executed by this author.

The official [prediction configuration source](https://github.com/lmstudio-ai/lmstudio-js/blob/4b9af903e866808013524eece1e9ceb7a7f18c68/packages/lms-shared-types/src/llm/LLMPredictionConfig.ts#L315) also defines experimental maximum-image-dimension preprocessing settings. They concern image dimensions sent to the model and are distinct from a proven increase in the llama.cpp vision-token/pixel budget. The current HTTP requests already deliver approximately4,000 vision tokens. Do not label a dimension setting, evaluation batch size, decoder-batch size or context length as an8,192-image-token condition.

## Concrete next qualification

A separately registered route can use released SDK2.1.0 to create a **new owned** model instance with context32768, GPU ratio`max`, unchanged Qwen3-VL8B model/projector and an explicit experimental override. Preserve ordinary configuration with `excludeAllConfig:false`. Disable the generated exact key`--image-max-tokens` before appending the same key once with value`4096` or`8192`; leave other parameters unchanged. Both arms must use the same SDK route so a transport/configuration change is not confused with the budget effect. Pin the SDK package and dependency tree, load configuration, engine files and actual model/projector hashes before execution.

First qualify two loads and identical full-page inputs with one owned model at a time, unchanged prompt/decoding, host-memory admission, process deadlines and independent cleanup. Require the retained fresh load section to show the changed cap and **actual per-request token grids to increase**. For the observed patch16/merge2 projector,8,192tokens suggest8,388,608pixels; treat that as a prediction to check, not an observed setting. If load fails, the field is ignored or grids stay unchanged, report unavailable/inconclusive and do not launch an accuracy matrix. No unsupported environment-variable/GGUF edit or engine-config-file substitution is implied.

A subsequent full matched screen needs its own frozen manuscript, print and blank criteria. A higher token budget is not evidence of better recognition. This research does not close runtime/resource, accuracy, scholarly or deployment gates.

## Reusable multiline load extractor

`scripts/extract-lmstudio-load-metadata.py` emits supplemental `LMSTUDIO-LOAD-METADATA-1` evidence. Inputs are a SHA-pinned plan, ledger, explicit log manifest (a raw-log array or sidecar with `rawLogs`), expected absolute model/projector paths and a fresh output JSON. It binds extraction to campaign start through the first admitted request, requires a timed matching model loader and timed matching projector completion, and retains bare continuation fields with their preceding timestamp context. Duplicate fields, missing metadata, foreign/interleaved model loads and ambiguous reloads refuse attribution. Paths must match the pinned plan; all metadata/log bytes are rechecked before publication.

Nineteen generated tests reproduce the former timestamp-only omission and cover multiline/rotated logs, stale/out-of-window loads, direct timestamp bounds, interleaving, duplicates, missing/invalid settings, hashes, identity, output preservation and no copied arbitrary text. The new extractor was also run read-only on the completed framing screen. It recovers the same six manually verified values: projector`qwen3vl_merger`, image size768, patch16, merge2, minimum8192pixels and maximum4194304pixels. The original empty `loadHparams` array was not rewritten. Recovered evidence is supplemental operator-audited provenance, not a binary/tensor attestation.

Example:

```sh
python3 scripts/extract-lmstudio-load-metadata.py \
  --plan PLAN.json --plan-sha256 PLAN_SHA \
  --ledger attempts.json --ledger-sha256 LEDGER_SHA \
  --logs-manifest runtime-evidence.json --logs-manifest-sha256 LOG_MANIFEST_SHA \
  --model-path /absolute/model.gguf --projector-path /absolute/mmproj.gguf \
  --out FRESH_LOAD_METADATA.json
```

## Prompt-control per-request extractor

`scripts/extract-source-library-prompt-runtime.py` separately verifies the24-request `SL-MSS-PROMPT-1` wire contract and produces `SL-MSS-PROMPT-RUNTIME-1`. It checks the two literal prompt maps and hashes; full plan/ledger/cohort bindings; every actual request's model, arm, prompt, exact content shape, sampling, MIME and decoded image SHA; and every raw response's SHA, final string and normal stop. It then joins exactly24 unique owned log events by timestamp, requires one image/bitmap without overview/tiling, and verifies complete decoder-batch sequences and token sums. Ambiguous, missing, reused, interleaved or extra owned events refuse complete proof.

Only the contiguous raw-log range needed by owned events and fresh model-load context is copied into an immutable output directory, with source/copy hashes checked. Whole referenced files can contain unrelated earlier entries and are not redacted exports. Output metadata omits model final text and reference text. Seventeen generated tests pass, including a real prompt-driver→recording-fake-transport→extractor compatibility test, without model/provider calls. Generated timestamps explicitly model serial request admissions; they are not historical live timestamps.

Example after the owner closes the actual run and unloads its model:

```sh
python3 scripts/extract-source-library-prompt-runtime.py \
  --plan PLAN.json --plan-sha256 PLAN_SHA \
  --ledger attempts.json --ledger-sha256 LEDGER_SHA \
  --cohort MANIFEST.json --cohort-sha256 COHORT_SHA \
  --logs-dir /Users/johnbaima/.lmstudio/server-logs/2026-11 \
  --log-glob '2026-11-06.*.log' --out FRESH_RUNTIME_DIRECTORY
```

The parent owns live collection and independent review before using these tools. The output is evidence for a separate scorer; it never dispatches inference or authorizes replication.

Evidence, package/source receipts, the retained prior-screen replay and test logs are under `.artifacts/vlm/lmstudio-runtime-control-2026-11-06/`. No credentials were read, no outward message was sent, and no source reference was sent to a model by this author.
