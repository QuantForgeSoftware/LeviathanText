# Isolating the privileged engine-config field — November 6

## Prospective diagnostic

The owner asked to establish a supported image-budget route. The earlier authenticated SDK call included both `engineConfigFileContents: ''` and the experimental argument override. The refusing stack names `guardPrivilegedConfigOverrides` but does not identify which supplied field triggered it. It therefore does not prove `llamaCppArgumentsOverride` itself requires `system.manage`.

Both the pinned official schema and the installed released SDK mark `engineConfigFileContents` and `engineCwd` as `requiresPrivilegedWrite:true`, while the llama argument-override field has ordinary empty metadata. The public optional config field may be omitted to inherit saved state. This suggests a narrower diagnostic: omit only the explicit empty engine-config field, preserving all other registered load controls, and refuse unless actual native `engineConfigFileEnabled:false`. This is an omission of an unnecessary privileged write, not credential broadening or bypass. The daemon remains authoritative.

Primary sources: [pinned schema](https://github.com/lmstudio-ai/lmstudio-js/blob/4b9af903e866808013524eece1e9ceb7a7f18c68/packages/lms-kv-config/src/schema.ts#L317), [argument field](https://github.com/lmstudio-ai/lmstudio-js/blob/4b9af903e866808013524eece1e9ceb7a7f18c68/packages/lms-kv-config/src/schema.ts#L553), [optional engine contents contract](https://github.com/lmstudio-ai/lmstudio-js/blob/4b9af903e866808013524eece1e9ceb7a7f18c68/packages/lms-shared-types/src/llm/LLMLoadModelConfig.ts#L477). Schema metadata is a testable hypothesis, not applied runtime evidence.

## Scope and gates

Use a new diagnostic source and fresh output directory; all old frozen sources/studies remain unchanged. Complete the pinned model/projector/cohort/full SDK-tree preflight before explicit credential access. Use only the already owner-supplied token file and fixed loopback endpoints; no ambient lookup, policy changes, internal-client identity or foreign model unload.

One owned 4,096-image-token model load, zero image/chat requests, context32768, GPUmax, parallel1, original explicit override and all other options unchanged. Overall300seconds, load120seconds, bounded settlement10seconds, cleanup reserve120seconds, TTL120seconds. Require idle native/SDK lists and refreshed64GiB/atleast50%-free admission. Save the exact sent configuration before calling load. Getters/metadata calls must be bounded; native and SDK identity/path/vision/context/parallel/override echo and native engine-config-disabled mode must agree. SDK public projection absence does not attest backend environment absence.

Always settle/cancel and clean up the single owned identifier, using SDK then scoped native fallback and two listing checks; perform another independent final native listing. Unknown settlement prevents further calls, even if immediate listing is empty. Verify all input/source pins after cleanup. Use the existing explicit-file log guard before independent evaluator handoff. No token/value/digest or arbitrary provider errors in receipts.

A successful load is only config admission, not image-budget application or OCR improvement. No 8k load or image is admitted by this diagnostic. After positive independent closure, prospectively amend/register the twelve-request runner with the omitted field and native mode guard, regression tests and exact pins; actual two-arm load metadata and all twelve grids/token ratios remain mandatory. If refused, preserve the result and stop without repeating the load or switching route automatically.

## Incidental UI observation

During root's load-dialog inspection, a modified model click started the ordinary default load rather than showing manual parameters. Root immediately cancelled; UI reports startup aborted and a separate native listing returned `[]`. Zero images/inference/training. This is not a registered diagnostic or budget-arm result and does not qualify any load setting. Avoid modifier-based parameter inspection; use Library configuration panes or the explicit manual-parameters switch when needed. Debug and security settings unchanged.

Result pending new probe source review and preflight.

Execution admission: new source SHA256 `ce6013fd69f7d73469c89f639049d8fdff54c56746a04f16011a618d229e7588`; 27 generated controls and actual default preflight pass. Fresh native listing empty; host64GiB/reported55% free. Timestamped private registration-v1 pins these observations and the fresh screen-v1 directory before the single live load. Independent source review required before dispatch.

## Actual single-load result

The new authenticated one-load probe succeeded at23:18:00–23:18:12UTC with zero image/chat requests. The only config difference was omission of `engineConfigFileContents`. Actual SDK/native readbacks verify model/path/vision, context32768, GPUmax, parallel1, unchanged4096-token argument override and native engine-config modefalse. Load settlement known, SDK unload succeeded, owned absence in both lists, input/source closure and no receipt errors. Independent final native listing at23:18:29.368142UTC returns exit0 and `[]`. The credential guard exported18 immutable checked log snapshots.

This establishes an admitted load route and strongly isolates the unnecessary explicit engine-file write as the cause of the earlier refusal on the same token/build; it does not prove8k cap application or OCR improvement. Earlier claims that the argument override itself was unavailable were premature. No permission/security/default mutation, no images or training. A versioned fulltrace amendment and independent actual review are next; old frozen studies remain untouched.
