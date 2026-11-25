# Authenticated twelve-request image-budget trace — November 6

Prospective admission: the owner explicitly supplied a token-file path and authorized the twelve-request trace, benchmark-model unload afterward and Debug unchanged. This is a new authenticated run; the settled zero-image guest failures remain preserved. No training or quality/model adoption.

Follow SL-MSS-BUDGET-TRACE-1 and the explicit-file authentication contract. The expired two-hour session deadline is superseded for this separately authorized run by a fresh 5,400-second whole-run limit, including a 120-second cleanup reserve; request limit remains 240 seconds. All twelve slots remain in the denominator, with no automatic retry. Both arms use one prediction slot, 32k context, identical original prompt/decoding and the six sealed full frames, reversed for the 8,192-token arm.

Before execution: native model listing empty, host RAM 64 GiB, system-reported free memory 75%, disk available about 306 GiB. These are sampled admission indicators, not peak-memory guarantees. Source/config/model/projector/cohort/full SDK-tree pins must pass default preflight and final closure. The frozen runner/auth/guard regression suite passes 61 generated tests. The initial default-preflight invocation found the parent output directory absent before token access or any provider call; creating that parent resolves this filesystem prerequisite without changing study inputs.

The timestamped admission and exact source pins are retained privately in `.artifacts/vlm/source-library-budget-auth-2026-11-06/registration-v1.json`. Execution target is its fresh `screen-v1` directory. Root owns model calls and credential handling; the independent evaluator receives only guarded immutable logs and public run receipts. Auth completion, actual cap/grid/token evidence and independent cleanup are required separately. Results are recorded below.

## Observed result

The explicit owner file passed bounded token-file admission. At 2026-11-06T22:59:15.165Z, the first 4,096-token SDK load was refused with `SDK_SYSTEM_MANAGE_DENIED`. The guarded server log independently attributes the refusal to the explicit API client lacking `system.manage`; this was not another guest attempt. The runner ended in 7.54 seconds with **0 image requests and all 12 slots NotAttempted**. No automatic retry or second-arm load occurred.

`auth-completion.json` reports `authenticatedRun:true` and `success:false`; that records the selected authenticated route, not successful model management or inference. Input closure verified, receipt errors were empty and pending-load uncertainty was false. The attempted owned identifier was absent in SDK and native listings; the native fallback succeeded. An independent final native listing returned exit code 0 and `[]` at 2026-11-06T22:59:34.537374Z. No training or log-level mutation occurred.

The same-file credential guard scanned all 18 selected daily logs before creating the private immutable `safe-logs-v1` export; its receipt reports complete and no credential value persisted. The independent evaluator receives only that export and nonsecret run receipts. No image-budget application, grid increase, quality improvement or accuracy failure can be inferred from an authorization refusal.

## Refined cause and next steps

The safe server stack places the refusal in `guardPrivilegedConfigOverrides`, so this result concerns privileged runtime configuration, not proof ordinary model loading is forbidden. Read-only inspection of the installed LM Studio token-edit pane shows baseline general API access and only two selectable MCP permissions. It exposes no `system.manage` or model-management switch. No permission changes were made. The earlier instruction to obtain such a scoped token through this UI was incorrect; do not ask the owner to recreate tokens or enable nonexistent permissions.

The prepared experimental SDK override therefore remains authorization-blocked on this installed route. Next engineering action is to establish a documented owner-controlled way to apply the image-budget override in LM Studio, or obtain vendor clarification that this capability is available to external API clients. If a UI-configured load is supported, prospectively register that distinct route, pin its source/configuration and verify the actual cap/grids before requests; do not silently substitute it into this study. Do not impersonate internal clients, edit credential stores, broaden global policy, invent request fields or retry the same denied operation. No additional owner token is currently requested. Any later admitted execution requires a fresh output directory and idle/resource check; this failed twelve-slot record stays intact.

## Independent closure

[Independent actual-run review](lmstudio-budget-auth-actual-independent-review-2026-11-06.md) verifies the negative authenticated hash bindings, all 18 guarded snapshot hashes, the complete untouched twelve-slot denominator and final cleanup. Its frozen extractor returns `complete:false`, `normalStops:0`, `primaryRunSuccess:false`, `independentFinalCleanupVerified:true`, `inputClosureVerified:true`, `appliedBudgetProven:false`. Whole-study primary cleanup is false because no second arm was entered; the single attempted owned load was independently absent. Independent generated controls pass 53 Python and 32 Node. `git diff --check` passes. No trace-runner or production code changed for this attempt.

## Subsequent supported-route finding

The refusal did not isolate the argument-override field: the request also explicitly wrote the privileged engine-config field with an empty value. A separately registered [zero-image diagnostic](../evaluation/lmstudio-budget-config-field-probe-2026-11-06.md) now succeeds with only that field omitted, while native configuration-file mode remains verified false. No token permission change was needed. Preserve this earlier refusal; the [v2 prospective amendment](../evaluation/lmstudio-budget-trace-v2-registration-2026-11-06.md) uses separately pinned sources and still requires all twelve actual grids and cleanup/closure proof.
