# Independent review of the authenticated budget-trace attempt

November 6, 2026. This offline review used only the new twelve-slot run receipts, the operator's credential-guarded immutable log snapshots, the sealed cohort, and the independent final native-cleanup receipt. The evaluator did not read the credential file or mutable original logs, contact LM Studio, load a model, dispatch an image, or train. No frozen runner, extractor, source image, reference, or earlier study was changed.

## Outcome

The authenticated attempt is a **verified authorization failure before image inference**, not a failed OCR comparison or a proven image-budget intervention. All **12 planned outcomes remain NotAttempted**, with zero image admissions and zero normal stops. The first owned load settled with a `system.manage` refusal. The second arm was not entered. The negative `auth-completion.json` correctly reports `authenticatedRun:true` and `success:false`; its summary, diagnostic and admission hashes match the actual files, as do its wrapper and original-driver source pins. `authenticatedRun` records use of the explicit API-token route; it does not establish privileged authorization.

The guarded log `safe-017.log` identifies the matching explicit API client at local 16:59:15 (22:59:15 UTC). Its load refusal is at line 38567, its stack enters `guardPrivilegedConfigOverrides`, and that same client's unload names the registered owned instance at line 38573. This establishes a refusal of the requested privileged load configuration. It does **not** establish that ordinary model management or inference would be refused, nor that a different token would grant the experimental override.

The operator subsequently inspected the installed token-edit UI and reports that it exposes general API access and two MCP-related permissions, with no `system.manage`/model-management switch. That UI observation is operator evidence, not an additional UI inspection by this evaluator. The earlier instruction to enable a model-management token permission should therefore not be repeated. A supported route for the privileged override, or vendor clarification, is needed before registering another intervention. Do not impersonate a privileged client or broaden unrelated MCP permissions.

## Evidence checks

- The exact five frozen extractor/auth/log-guard source hashes match their qualified pins. The independent generated selections pass **53 Python controls and 32 Node controls**, with no failures or skips and no provider calls.
- The log-boundary receipt reports complete scanning of **18 immutable snapshots**, re-admission of the same explicit credential-file identity, no persisted credential value, and the admitted authentication-receipt hash. Every snapshot's byte count and SHA256 independently match its boundary record. The guard's declared literal/passkey/encoding scope is retained; this is not arbitrary secret discovery or content redaction.
- The twelve-row plan/ledger and fixed source order are preserved. No row has a started timestamp or text output. Input closure verifies the cohort, model, projector, executable and SDK-tree pins.
- Cleanup of the one attempted owned load verifies SDK and native absence, with native fallback after the SDK reported no matching model. Load settlement is known. The independent native listing at **22:59:34.537374 UTC** reports exit 0 and `loadedModels:[]` using the pinned executable.
- The frozen offline budget extractor produces `complete:false`, `normalStops:0`, `primaryRunSuccess:false`, `independentFinalCleanupVerified:true`, `inputClosureVerified:true`, and `appliedBudgetProven:false`. Its whole-study `primaryCleanupVerified:false` requires both planned arm receipts; it does not contradict verified cleanup of the single attempted load. No pixel cap, token ratio, runtime grid or transcription score can be measured from this attempt.

The machine-readable independent bindings are retained in `.artifacts/vlm/source-library-budget-auth-2026-11-06/independent-verification-v1.json`; the negative runtime receipt is under `independent-negative-runtime-v1/runtime-evidence.json`. Original collection receipts remain under `screen-v1`, and guarded inputs under `safe-logs-v1`. These private artifacts preserve the prior guest failure and fresh authenticated attempt as distinct denominators.

Debug was unchanged according to the operator's execution contract. No model, manuscript-quality, training or product adoption gate is satisfied by this authorization result.

## Subsequent diagnostic registration

The refused request supplied both `engineConfigFileContents:''` and `llamaCppArgumentsOverride`. The stack identifies the privileged-configuration guard but does not isolate either field. Subsequent source investigation identifies the explicit engine-config contents write as a privileged field; this is a hypothesis to test separately, not a revision of the failed attempt's outputs. The [new zero-image diagnostic](lmstudio-budget-config-field-probe-2026-11-06.md) omits only that write and retains the actual native engine-config-disabled admission gate. Its result must be independently audited before any new image study. This review does not claim the argument override alone is forbidden or that another token is required.
