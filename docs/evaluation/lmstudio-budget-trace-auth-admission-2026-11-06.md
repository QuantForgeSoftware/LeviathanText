# Explicit SDK authentication for the budget trace — November 6

**Current state:** the owner supplied an explicit token file and authorized a separate run. That authenticated API client was refused by `guardPrivilegedConfigOverrides` before inference: zero images, twelve untouched slots, settled load and independently verified empty cleanup. The installed token editor has no `system.manage` switch. Do not request another token as a presumed fix; qualify a documented supported override route/vendor clarification. [Actual result and limitation](lmstudio-budget-auth-results-2026-11-06.md). The preparation below and prior failed records remain historical; no policy change or internal-client impersonation is authorized.

## Observed refusal

The server's retained November6 log18 records the SDK guest's `loadModel` denial at line38128: the client lacks`system.manage`. The following unload reports no matching model. This is an authorization refusal, not evidence that the image-budget field is unsupported or ignored by an authorized runtime. The read-only diagnosis is retained in `.artifacts/vlm/lmstudio-runtime-control-2026-11-06/budget-v1-authorization-diagnosis.json`. The failed attempt's12planned/0admitted-image/12untouched denominator must not disappear when a later authorized condition is prepared.

## New explicit-file wrapper

`scripts/run-lmstudio-budget-trace-auth.mjs` imports the frozen one-slot driver only after its SHA256`767ade19cd5fef408e3d18c10c0f80371f19353bc5a8efdfc8f3c00494430c99` matches. It adds an explicitly selected owner-token file and uses the public SDK's API-token identity branch. This is a new admission, with a fresh output directory and identifiers, not an automatic retry or resume of uncertain work.

Default preflight does not access the token-file path, import executable SDK code, construct a client, query LM Studio or dispatch inference. Execution requires`--token-file` with an absolute path to a bounded regular raw UTF8 one-line file. The reader rejects symlinks, directories, oversize/empty/changed files, malformed UTF8, BOM, multiple lines, JSON wrappers and whitespace. It admits only the published SDK2.1 API-token syntax. Nonblocking/no-follow file opening and bounded reads avoid a blocking special-file or oversized allocation. Device/inode/size/mtime/ctime identity is recorded for later same-file checks; no credential digest is computed or retained.

The wrapper first completes the original model/image/full-SDK-tree preflight. Only then may it read the explicitly supplied file, write authentication admission, import the verified SDK and install a synchronous authenticated factory. The SDK receives`apiToken` without the legacy guest identity/passkey fields; this deliberately suppresses ambient`LM_API_TOKEN` lookup. The same explicit key authenticates one fixed loopback HTTP endpoint. There are no redirects, alternative hosts, alternate credentials or auth retries. Original payload bodies, caps, one-slot settings, deadlines and owned cleanup remain unchanged.

Tokens, Authorization values, derived passkeys and credential digests are never printed or stored by these tools. API-token/passkey echoes in SDK metadata or raw HTTP responses, including ordinary escaped JSON values, are refused before persistence. Opaque SDK model handles are projected only to identifiers when listing models. Provider errors are classified into fixed diagnostic codes and messages; arbitrary error text or custom error names are not copied. A denial can therefore say`SDK_SYSTEM_MANAGE_DENIED` without exporting credentials.

## Completion and export gates

An authenticated result requires `auth-completion.json` to report both `success:true` and `authenticatedRun:true`, with exact current summary, diagnostic, admission and source pins. The base driver's earlier summary alone is insufficient. Authentication-diagnostic write failure still forces a negative final summary; final-completion write failure prevents a positive auth result while retaining physical cleanup. A later authenticated evaluator must verify this completion before considering the original budget-grid proof. Preflight completion is explicitly not authenticated execution.

`scripts/guard-lmstudio-auth-logs.mjs` accepts the same explicit token file plus the SHA-pinned authentication admission. It checks the nonsecret file identity, captures a bounded selected set of regular local logs, and scans the actual bytes for the full token and SDK passkey, including supported Base64, percent and ASCII Unicode-escape representations. It holds checked bytes in memory and creates **no output directory until every selected file passes**. On an echo or changed input, it refuses with a fixed message and emits no excerpts or exported files. It does not change LM Studio Debug.

After a successful scan, it writes restricted-permission immutable safe snapshots and a hash-boundary receipt containing only log/source metadata and public source hashes. Use **those snapshots** as the budget extractor's input; do not rescan/copy mutable original server logs after the guard. Credential-free does not mean content-redacted: files can still contain unrelated model text. The guard is not a universal detector for arbitrary covert encodings. An observed echo requires stopping the export, not silently redacting evidence into a passing original experiment.

## Qualification and operator sequence

The wrapper's21 generated controls and the log guard's11 controls pass independently (32total). They cover explicit-file trust/bounds, preflight ordering, SDK identity options, local HTTP Bearer confinement, no retry, metadata/response leakage refusals, caller-option forwarding, mandatory negative summary/completion behavior, same-file identity, encoded echoes, whole-set no-export refusal and preserved source/output bytes. Only generated dummy credentials were used; no actual owner token, model or provider was accessed by this author.

Root must separately register the new authenticated admission after the owner supplies a path, confirm resource/time headroom, and verify the source pins before execution. If no path arrives, leave the image-budget experiment blocked by authorization and continue independent work. Never create or broaden API permissions as a fallback.

```sh
# Default preflight: no token file is read.
node scripts/run-lmstudio-budget-trace-auth.mjs \
  --config BUDGET_CONFIG.json --config-sha256 CONFIG_SHA \
  --out FRESH_PREFLIGHT_DIRECTORY --wall-seconds REGISTERED_SECONDS

# Only after an explicit owner-file handoff and a new frozen admission:
node scripts/run-lmstudio-budget-trace-auth.mjs \
  --config BUDGET_CONFIG.json --config-sha256 CONFIG_SHA \
  --out FRESH_AUTH_RUN_DIRECTORY --wall-seconds REGISTERED_SECONDS \
  --token-file /absolute/owner-issued-token-file --execute

# After known completion and independently verified unload:
node scripts/guard-lmstudio-auth-logs.mjs \
  --token-file /absolute/owner-issued-token-file \
  --auth-admission RUN/auth-admission.json --auth-admission-sha256 ADMISSION_SHA \
  --logs-dir /absolute/lmstudio/server-logs/2026-11 \
  --log-glob '2026-11-06.*.log' --out FRESH_SAFE_LOG_DIRECTORY
```

The key value is never an argument. No training, scholarly label acceptance, larger-model acquisition or default product-model change follows from this preparation.

## Subsequent supported-route finding

The refusal did not isolate the argument-override field: the request also explicitly wrote the privileged engine-config field with an empty value. A separately registered [zero-image diagnostic](../evaluation/lmstudio-budget-config-field-probe-2026-11-06.md) now succeeds with only that field omitted, while native configuration-file mode remains verified false. No token permission change was needed. Preserve this earlier refusal; the [v2 prospective amendment](../evaluation/lmstudio-budget-trace-v2-registration-2026-11-06.md) uses separately pinned sources and still requires all twelve actual grids and cleanup/closure proof.
