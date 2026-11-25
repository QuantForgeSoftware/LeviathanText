# Actual streaming study: offline evaluator handoff

Prepared while root owns the actual LM Studio study. **No execution during the quiet window.** Root alone owns requests, credentials, mutable original logs, log guarding and native model cleanup. This evaluator procedure reads only the finalized immutable packet supplied after cleanup; it makes no provider/native/model request and never reads a token or follows an original log path.

Frozen evaluator: `scripts/extract-source-library-stream-runtime.py`, SHA256 `99f9de91c4be85d62901d98e94ca0cca61b2002808f70aa3e6af84595dcaf134`. Qualification and independent source reviews are already retained; no new tests or source amendment are implied. Exact collector/base/auth source pins remain `ffe06391`/`f2a46300`/`6d2e270f` in the evaluator's full pin table.

## Immutable packet root must supply

Paths are absolute and hashes are lower-case SHA256 of the exact supplied bytes. Supply a fresh audit output path separately. Do not substitute the generated recording-transport fixture or old nonstreaming protocol.

```json
{
  "protocol": "SL-MSS-BUDGET-STREAM-OFFLINE-HANDOFF-1",
  "studyProtocol": "SL-MSS-BUDGET-STREAM-1",
  "plan": {"path": "ABSOLUTE_IMMUTABLE_RUN/plan.json", "sha256": "ACTUAL_SHA"},
  "ledger": {"path": "ABSOLUTE_IMMUTABLE_RUN/attempts.json", "sha256": "ACTUAL_SHA"},
  "cohort": {"path": "ABSOLUTE_SEALED_COHORT", "sha256": "ba7f9f830aa376b2e5376a3f89987fc12b9d22fcf06d25325416b1c2deac1ed5"},
  "config": {"path": "ABSOLUTE_REGISTERED_CONFIG", "sha256": "80dda523ec4c0b074e86f1456444ca5aca989aea6599b2af2939ba9b91388e0b"},
  "guardReceipt": {"path": "ABSOLUTE_SAFE_SNAPSHOTS/auth-log-boundary.json", "sha256": "ACTUAL_SHA"},
  "independentCleanup": {"path": "ABSOLUTE_FROZEN_FINAL_ABSENCE.json", "sha256": "ACTUAL_SHA"}
}
```

The plan/ledger parent directory must retain all collector-generated requests, SSE files/sidecars, reconstructed responses, load admissions/readbacks, summaries, parent auth and new stream completions, input closure and cleanup. Preserve every failed/truncated/untouched slot and all original bytes. The evaluator binds these files through source, completion and artifact hashes; do not create missing positive receipts or amend an old artifact to make it pass.

The guard receipt must bind the exact same explicit-file auth admission, final guard source and bounded `safe-NNN.log` snapshots in its own directory, with matching bytes/hashes and complete/same-file/credential-not-persisted evidence. Original source-log locators are metadata only and must never be opened by this task. Guarding is credential checking within the declared scope, not general content-redacted publication clearance.

The independent cleanup receipt must contain the registered exact native CLI command/path, exit0, an empty loaded-model list and a verification timestamp after the last attempted request's settlement. Root obtains this independently; offline evaluation does not fetch or repair it. Unknown settlement stays unknown.

## Command after root releases quiet and hands off finalized artifacts

Substitute only the supplied absolute paths and checksums; no shell interpolation from provider text or arbitrary log discovery. `FRESH_AUDIT_DIRECTORY` must not exist.

```text
python3 /Users/johnbaima/Code/LeviathanText/scripts/extract-source-library-stream-runtime.py \
  --plan IMMUTABLE_PLAN --plan-sha256 ACTUAL_PLAN_SHA \
  --ledger IMMUTABLE_ATTEMPTS --ledger-sha256 ACTUAL_LEDGER_SHA \
  --cohort SEALED_COHORT --cohort-sha256 ba7f9f830aa376b2e5376a3f89987fc12b9d22fcf06d25325416b1c2deac1ed5 \
  --config REGISTERED_CONFIG --config-sha256 80dda523ec4c0b074e86f1456444ca5aca989aea6599b2af2939ba9b91388e0b \
  --guard-receipt SAFE_GUARD_RECEIPT --guard-receipt-sha256 ACTUAL_GUARD_SHA \
  --independent-cleanup FINAL_ABSENCE_RECEIPT --independent-cleanup-sha256 ACTUAL_ABSENCE_SHA \
  --out FRESH_AUDIT_DIRECTORY
```

Check the evaluator source/hash and pinned helpers before dispatch, then preserve its stdout/exit status and output hash. A source/protocol/identity/guard rejection may refuse before creating an output directory. A well-formed failed study yields a negative audit retaining the full twelve-slot denominator; a successful process exit by itself does not prove the study or intervention passed.

## Evaluation and reporting gates

1. Require exact protocol/source/cohort/config/plan/ledger and both parent-auth/new-stream completion bindings. Fixed request600seconds, whole study9000seconds and cleanup120seconds remain unchanged. Require both arms' source order Iliad I, Iliad XIII, uniform blank, textured blank, Hero, Simplicius; original prompt/temperature/topP/seed/max tokens and only `stream:true` wire change.
2. Replay each retained raw SSE byte stream independently: fatal UTF8, strict JSON, one choice, stable bounded response ID/model, exact owned model, finish/DONE/HTTP end and known settlement. Bind reconstructed JSON, sidecar and ledger. A late server stop or source-transport-terminal flag cannot rescue an outer-gate failure, missing identity, truncation or untouched slot.
3. Join actual admitted requests to their unique owned grid/batch events. Verify actual fresh low/high cap4194304→8388608 readbacks, patch16/merge2/min8192/context32768/parallel1/native engine-modefalse. Failed request grids remain supplemental. Full applied-budget proof needs all12 normal completions/joins and all six paired increases; manuscript/blank ratios must be at least1.8, print pairs strictly greater than1.
4. Distinguish `complete` registered client/grid dataset from the stronger `appliedBudgetProven`, which additionally requires all paired criteria and physical/known-settlement/source closure. Report status counts, admissions, normal stops, missing artifacts and fixed diagnostic reasons without relabeling partial evidence.
5. Client header/data/content/finish/DONE/end clocks are observations and may include buffering. Content delta count is not generated token count; Node sampled RSS is not backend/GPU/true-peak memory. No quality/adoption/Greek-label, throughput or prior OOM diagnosis follows from this route.
6. Recheck source/input hashes, preserve the fresh audit and leave collector/log snapshots unchanged. Root owns later plan updates and any separately registered next experiment. Do not retry requests, tune thresholds after seeing results, train or read specialist-pending data.
