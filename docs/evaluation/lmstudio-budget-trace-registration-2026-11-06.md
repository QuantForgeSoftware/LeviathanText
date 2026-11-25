# SL-MSS-BUDGET-TRACE-1 — prospective engineering registration

Status: prepared before any budget-trace model load or inference. The user authorized two hours of actionable todo work; root owns execution admission and cleanup. This is a separately identified engineering qualification of an experimentally documented LM Studio interface. It does not repeat the rejected framing replication, train, accept manuscript quality or promote a model.

## Inputs, arms and order

Use only the independently decoded and reviewed sealed framing cohort with SHA256 `ba7f9f830aa376b2e5376a3f89987fc12b9d22fcf06d25325416b1c2deac1ed5`. Select its six **unchanged full frames**: IliadI, IliadXIII, Hero178, Simplicius150, uniform blank and textured blank. The main trace program deliberately does not provide a generic decoded-dimension guarantee for arbitrary manifests. The exact sealed manifest and selected encoded bytes/signatures are rechecked, with positive integer metadata/resource checks and existing independent pixel qualification.

Two owned model loads each collect the six frames once: explicit4,096-image-token cap in the order above, followed by verified unload, then explicit8,192 cap in reverse image order. **12 planned requests total.** No quality-based retries, extra repetitions, adaptive frame changes, superseded prompt or reference text. Preserve the complete twelve-row ledger if collection stops early. Unknown completion is not retried. A failed first load or its admission prevents the second arm.

Both arms use the same released SDK2.1.0 lifecycle route, Qwen3-VL8B Q4_K_M model and matching F16 projector. The original raw-text prompt, context32768, GPU`max`, temperature0, top-p1, seed42, max output16000, whole-campaign deadline,120-second cleanup reserve and240-second request limit remain fixed. Root must cap `--wall-seconds` at the time remaining before21:58:35UTC, rather than granting a new90minutes beyond the user's stop. Within an arm, one image request runs at a time.

## Documented control and boundaries

[Official source at commit4b9af903](https://github.com/lmstudio-ai/lmstudio-js/blob/4b9af903e866808013524eece1e9ceb7a7f18c68/packages/lms-shared-types/src/llm/LLMLoadModelConfig.ts#L752) defines the public experimental `llamaCppArgumentsOverride` load property for LM Studio's llama-server engine protocol. Use `enabled:true`, `disabledParameters:['--image-max-tokens']`, one appended `--image-max-tokens` value, and `excludeAllConfig:false`. Exact-key removal prevents a duplicate generated flag; the trace changes no other generated arguments. Engine-config-file mode is explicitly disabled, rather than importing a replacement native configuration. Actual echo equality and traced settings remain mandatory; interface/schema presence alone does not prove application.

The client is fixed to`ws://127.0.0.1:1234`, and image requests use the original fixed loopback HTTP endpoint. Load/unload use local-only device resolution. Explicit newly generated guest identity/passkey values prevent the SDK from automatically consulting`LM_API_TOKEN`; they are not written to trace receipts. No credential fallback, authentication-header discovery, remote host, redirect following, global setting mutation or alternate standalone server is permitted. Nonempty environment settings or engine-config contents, if exposed by the SDK projection, refuse before inference and are not dumped to receipts. The current public getter omits these fields; its absence does not prove backend-environment absence. Native model information must explicitly report `engineConfigFileEnabled:false` before inference; missing/true refuses. The retained actual load configuration is the SDK public projection, not raw KV or environment attestation.

SDK dependencies are installed only under the ignored isolated artifact directory, with lifecycle scripts disabled. The package lock and **complete**895-file inventory are pinned, including the actual SDK entry and dependencies; symlinks and unlisted files refuse. Both GGUF files and the installed `lms` binary are hashed. After physical cleanup, closure rehashes configuration, manifest, all six selected images, both GGUF files, complete SDK inventory/content, `lms` executable and runner source. Changed inputs produce failed/inconclusive evidence even if HTTP requests completed.

## Preflight and physical cleanup

Root must verify the current server is idle after the preceding prompt experiment, inspect fresh native memory/pressure and current host headroom, and record admission before using the larger vision budget. Prior successful8B loading and a generic weight estimate do not establish the8k vision peak. If adequate margin cannot be justified, stop at preparation or report resource-inconclusive; do not force the larger arm.

The source's default mode is preflight only. `--execute` is explicit. A timed preload receipt, including owned identifier and requested configuration, is persisted **before** each SDK load. Native and SDK identities, exact model path, vision, actual context/GPU and override echo must agree before images are dispatched. Actual model info/load config/native listing and load completion time are retained after strict checks. Whole-second log lower bounds are recorded separately from exact load-admission timestamps.

Cleanup runs in a `finally` path for each attempted owned load, including load/transport/receipt failures. It first asks the SDK to unload that identifier; if needed, a bounded native unload targets the same identifier, then native `lms ps --json` verifies absence. Foreign models are never unloaded. An aborted load receives a bounded settlement wait before cleanup. Unknown late-load settlement blocks the second arm and marks `pendingLoadUnknown`; immediate absence is not a durable proof that a late load can never appear. Root must independently watch/verify that case and unload only the owned identifier if it appears. Idle TTL900 is an additional bounded safeguard, not a replacement for cleanup verification. Keep Debug unchanged.

## Primary engineering criteria and reporting

A successful program return is transport/lifecycle evidence only: its `appliedBudgetProven` and `qualityAcceptanceAsserted` remain false. Root independently audits all raw requests/responses, two load sections, twelve unique owned image events, one image/bitmap per request, absence of overview/tiling, decoder-batch sums and paired image hashes. Bind this proof to the final plan, ledger and both owned identifiers.

Before claiming an applied cap change, require:

1. All12 requests complete HTTP200/`stop`, with no truncated, failed, missing or silently retried outcomes; each arm's load, echo, deadlines, input closure and cleanup verify.
2. Fresh per-arm load metadata preserves projector/patch/merge/minimum settings while the image maximum changes from4,194,304 to8,388,608 pixels for the observed patch16/merge2 Qwen projector.
3. Each of the six matched full frames has more logged image tokens in the8k arm. The two manuscript and two page-sized blank frames each reach at least1.8times their4k token count; printed frames need not fill8k because their original source area is smaller, but their grids must increase.
4. Both owned model instances are independently verified absent after collection. Any unknown load/cleanup state or unexplained input/runtime drift makes qualification inconclusive.

These thresholds qualify the intended resolution intervention, not OCR accuracy. Blank explanatory prose remains visible and is not reclassified as empty, but empty output is not the primary engineering gate here. Original and changed-budget text may be scored offline as explicitly exploratory diagnostics, preserving every failure and all strict scholarly/reference limitations. A subsequent accuracy study requires its own registration and reviewed targets. Stop/report unsupported or inconclusive if controls are ignored, echoes missing, cap unchanged, grids fail to change, resources inadequate or transport fails; do not switch routes or modify settings to rescue the result.

## Prepared tooling and evidence

`scripts/run-lmstudio-budget-trace.mjs` and29 generated Node controls cover exact override construction, guest-auth isolation,12-payload identity/order, load/admission/cleanup failure paths, late-load cancellation, physical fallback, fixed input trust, full dependency inventory, post-run drift, credentials preservation and whole-deadline admission. No real SDK/model is called in those tests. Final one-slot actual-input preflightv5 passed in4.861seconds with12`NotAttempted`, zero cleanup/model calls and verified input closure.

Isolated evidence/configuration lives under `.artifacts/vlm/lmstudio-runtime-control-2026-11-06/`: `budget-trace-config-v2.json` (SHA256`80dda523ec4c0b074e86f1456444ca5aca989aea6599b2af2939ba9b91388e0b`), `sdk-tree-v1.json`, SDK/source acquisition receipts, generated test logs and `budget-preflight-v5/`. Root separately freezes source/config/report hashes and actual resource admission before dispatch.


## Prospective amendment: one prediction slot in both arms

Before any budget-trace model load or request, root observed64GiB host RAM and71% system memory free after unloading the preceding experiment, compared with20% while its four-slot8B instance was loaded. Those observations motivate a smaller fixed reservation; they do not prove the8k vision peak.

Set the public SDK2.1.0 `maxParallelPredictions:1` in **both** the4,096 and8,192 arms, preserving context32768 and all other registered settings. The [pinned official interface/schema](https://github.com/lmstudio-ai/lmstudio-js/blob/4b9af903e866808013524eece1e9ceb7a7f18c68/packages/lms-shared-types/src/llm/LLMLoadModelConfig.ts#L543) defines this property; the installed released package maps it to`numParallelSessions` and reads the value back for GGUF models. Require actual SDK echo1 **and** native `parallel:1` before any request;4 or missing refuses and unloads. Two generated regressions add this admission check, bringing the client suite to29.

This new SDK baseline pair uses one prediction slot. It is not a replication of the earlier four-slot CLI experiments, and no memory saving or performance superiority is inferred from the requested setting alone. Root still owns fresh resource admission/watch and independently verified cleanup. The experimental image-budget comparison remains4k versus8k within the same new one-slot route.

The new offline `scripts/extract-source-library-budget-runtime.py` binds the12-row/two-instance ledger, actual wire bytes, six per-arm grids, fresh timed load sections, exact pixel caps/patch/merge/minimum values, all pair-token criteria, primary input/cleanup receipts and an independently timestamped final native check. `primaryRunSuccess` additionally requires the primary summary to report success with an empty receipt-error list; complete grid data alone cannot bypass a failed run. Failed/untouched outcomes remain visible. Missing independent final verification prevents `appliedBudgetProven`; no quality acceptance is asserted.
