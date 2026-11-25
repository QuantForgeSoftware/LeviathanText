# Independent review: no-image engine-config field diagnostic

November 6, 2026. Scope: prospective registration, new probe source, generated tests and frozen helper contracts. This reviewer did not access credentials, LM Studio UI/server, models, mutable server logs, inference or training. No probe/helper code was edited by the reviewer.

## Decision

No blocking finding for the registered **one-load, zero-image** diagnostic. This review does not authorize a twelve-request image study or establish that omission will be accepted by the installed server. Root still owns fresh source/input/resource admission, execution, independent final cleanup and credential-guarded log handoff.

Reviewed pins:

- Probe `scripts/probe-lmstudio-budget-config.mjs`: `ce6013fd69f7d73469c89f639049d8fdff54c56746a04f16011a618d229e7588`.
- Generated tests `scripts/tests/probe-lmstudio-budget-config.test.mjs`: `c6621b2ad8b20effb6c8e16da8be9374d12b7268f7e1811bab9deb08d924f565`.
- Frozen base driver remains `767ade19cd5fef408e3d18c10c0f80371f19353bc5a8efdfc8f3c00494430c99`.
- Frozen authentication helper remains `2c0af8e3b1dc630b48a0851a4f9b73fe1238b21a1274bc271e88093bf46a7e58`.

## Safety and evidence checks

The only load-config difference is deletion of the explicit empty `engineConfigFileContents`; the function starts from the frozen 4096-token configuration and does not mutate the original. It introduces no environment, working-directory or credential-policy field. The unchanged native gate requires `engineConfigFileEnabled:false`, preventing omission/inheritance from silently admitting engine-file mode. SDK path, identifier, vision, context, GPU, parallel count and exact argument echo are also checked. SDK public projection absence is explicitly not represented as backend-environment attestation.

The default path completes preflight only. Execution uses the existing authenticated factory after pinned preflight and explicit-file admission, with no guest/ambient-credential fallback. The new source has no chat/image request dispatch; its HTTP dependency is replaced with a refusal. Native/SDK idle checks reject foreign models before the owned load. A fresh owned identifier is admitted to a receipt before load, with local-only resolution, TTL120 and fixed controls.

The CLI fixes a 300-second overall budget and preserves the inherited 120-second cleanup reserve. Load is bounded to at most120seconds, model getters20seconds, and native/SDK listings retain the frozen helper bounds. Load cancellation has a bounded10-second settlement wait; an unresolved promise leaves `loadSettlementKnown:false` and prevents success even if immediate cleanup lists are empty. The `finally` path invokes only owned cleanup, with frozen SDK-unload/scoped-native-fallback logic, then input closure. Cancellation, receipt failure, bad readbacks, source drift and cleanup uncertainty cannot produce a positive result. Root must independently verify final model absence; TTL is not sufficient proof against an unknown late load.

The probe's positive evidence is its own `probe-result.json`, not the twelve-request driver's authenticated completion contract. Bind that result, `auth-admission.json`, probe/source hashes and guarded-log boundary receipt separately. A positive result means admitted configuration and verified cleanup only. Actual fresh load metadata and request grids are still needed to prove the vision budget changed.

## Verification

The reviewer independently ran all **27 generated probe controls**, with27passes,0failures and0skips. Coverage includes exact omission, default no-client behavior, foreign native/SDK admission refusal, sanitized permission failure, SDK/native readback failures including missing/true config-file mode, bounded rejecting and late-success settlement, unknown settlement, cancellation, scoped cleanup/fallback, zero image transport, closure/source drift and receipt failures. The fixtures exercise control flow, not an actual LM Studio daemon or real peak-resource behavior. The existing frozen helper tests and actual cleanup evidence remain separate qualification inputs.

The exact refusing field remains a hypothesis until this separately registered diagnostic is observed. A stack named `guardPrivilegedConfigOverrides` alone does not identify the argument-override field; the official schema differentiates the privileged engine-file fields. Preserve every earlier denial and do not recast it as a successful load or an OCR result.
