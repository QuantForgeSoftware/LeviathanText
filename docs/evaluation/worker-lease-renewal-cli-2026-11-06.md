# Explicit worker CLI lease renewal — November 6

The worker entry point now exposes the already-qualified automatic renewal engine through an explicit opt-in. Defaults remain disabled. The change does not reclaim expired Running jobs, alter completed-attempt budgets, interrupt a publishing handler on shutdown, or supply exactly-once side effects.

```text
leviathan-worker [--store <path>] [--once | --max-jobs <positive integer>]
                 [--lease-renewal [--lease-renewal-interval-ms <1..29999>]]
```

`--lease-renewal` enables a separately owned LocalStore renewal connection for each captured attempt. Its default interval is 10 seconds against the entry point's existing 30 second lease. An optional integer millisecond interval must be positive and strictly below 30000; it may precede or follow the enable flag. Supplying the interval without the explicit enable flag, duplicates, missing values, invalid integers, unknown flags and conflicts returns exit 2 before opening the store, resolving captures or loading layout models. The CLI now passes the same 30 second lease explicitly to WorkerHost, so argument validation and dispatch use the same duration.

Program wires the existing `LocalStoreLeaseRenewalSession` factory only when enabled. WorkerHost still captures `(jobId, workerId, ClaimId)`, uses the independent one-attempt durable renewal operation, joins the renewal task/connection before finalization, and preserves cancellation/ownership comparisons. No engine, lease schema, claim identity or finalization behavior changed. Fault/ownership-loss messages contain bounded categories, exception type and captured attempt identity; a joined count/fault summary is written once per completed attempt. Successful ticks do not flood logs, and idle polls do not repeat the previous attempt's summary. Disabled workers retain the prior stderr behavior.

## Meaningful verification

The old entry point rejects the new opt-in. The first generated 17-case CLI run records four feature-positive failures and 13 passing refusal/default controls. One old enabled FIFO case waits for its bounded 20 second observation deadline because argument parsing exits before the job can become Running; this is an unsupported-option reproduction, not a lease-expiry or handler-write failure.

The final focused selection passes **77/77**: 19 new CLI controls plus 58 existing WorkerHost, automatic lifetime, invalid engine-option, completed-attempt and worker-budget controls. No warnings/errors/skips. New invalid-option tests verify no DB/cache/model-directory entries are created. Positive interval boundaries 1/29999ms and both argument orders are accepted. Empty `--once` still performs one poll; a populated `--once` finishes only the first job and leaves the second Pending.

Two actual worker entry-point child processes execute a generated PAGE-directory import blocked on an owned FIFO. The parent observes durable SQLite state over a separate connection. With defaults, initial and later heartbeat/expiry are identical. With explicit 500ms renewal, heartbeat and expiry advance while status remains Running and worker/ClaimId remain exactly the captured attempt. SIGTERM leaves the blocked publisher alive; releasing the generated PAGE content lets it drain successfully. Both processes then exit 0, release the lease, retain retries 0, preserve the second job Pending, and import one object. All owned worker/writer processes are stopped and joined in bounded test cleanup. Exact initial/during/final observations are retained in `actual-cli-lease-observations.json`.

These FIFO/signal demonstrations ran on the current POSIX host; Windows skips that particular demonstration in source and is not qualified by this result. They establish CLI wiring and functional sequence, not a 30 second lease-expiry experiment, overhead SLO, native wait/memory bound, arbitrary noncooperative-handler safety or all-platform acceptance. Prior independent engine expired/fresh observations remain separate historical evidence.

## Scope, rollout and evidence

Before enabling this option in a deployment, drain binaries that do not preserve the captured ClaimId; mixed-version JSON rewrites may remove the nonce. No release version was published in this task. The tested source hashes identify this implementation; named minimum-version/rollout qualification, representative renewal overhead and provider/native wait behavior remain open under WORKER-HEARTBEAT-01. The feature remains explicit per-process opt-in.

All tests use generated disposable stores and PAGE content. The child environment forces an empty layout-model directory and all four fitting/corpus/locked/live-provider opt-ins to 0. Invocations use exact inspected class selections plus the audited six-class exclusion filter from `scripts/verify-engineering.sh`; no full Application/API/ML/Pilot suite, training, fitting, model, real image/corpus, LM Studio or provider call was made. Child-process/model-directory construction is distinct from loading a model; only noop/import handlers execute.

Owned changes: `src/LeviathanText.Worker/Program.cs`, `tests/LeviathanText.Worker.Tests/WorkerLeaseRenewalOptionsTests.cs`, and this report. Before source, before/after TRX, generated observation records, exact flags/filter and source hashes are retained under `.artifacts/experiments/worker-lease-cli-v1/`. Root owns the subsequent independent review, integrated engineering gate and global checklist update. No commit, push, release notes or default deployment change occurred.
