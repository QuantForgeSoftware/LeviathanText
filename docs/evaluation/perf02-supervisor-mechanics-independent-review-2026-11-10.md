# Independent PERF supervisor mechanics v2 review

All **19 frozen pins match** and **65 existing generated controls pass afresh**. Independent generated counterexamples identify three remaining ownership/authority defects. The v2 mechanics are not admitted for native execution; root routed these findings to the author preparing the next integrated packet. The command entry point remains correctly hard-disabled and full NativeOps/coordinator integration remains explicitly open.

Review evidence is isolated in `.artifacts/experiments/perf02-supervisor-independent-review-2026-11-10/`. No author files changed. No real supervised native child, socket, listener, thread, API, provider or model boundary was activated; every new interleaving, signal and native state is generated.

## New reproducible findings

### 1. Spawn can escape an already-completed teardown

`OwnedProcessAdapter.spawn` checks admission before output binding, then proceeds to native spawn without serializing admission closure/in-flight work. The independent control injects a watchdog stop inside that binding boundary. Priority teardown closes admission and records a successful empty snapshot. After binding returns, spawn still creates and returns a live child. Repeating teardown returns the cached zero-handle result and leaves the new child alive.

`ownership-gaps.json` records closed admission, one live native handle, a cached zero-handle/all-reaped closure and continued liveness after the second stop. This is a deterministic model of a real watchdog/main-thread interleaving; no real thread is required to reproduce it. Native-system retention before PID/event allocation alone does not close the earlier admission-to-spawn race.

The next source must coordinate admission with in-flight binding/spawn/retention, and drain or independently close any handle admitted across a stop. A cached teardown result cannot stand for handles created after its snapshot.

### 2. Reaped leader makes a surviving owned group unsignalable

`NativeSystem.signal` sends TERM/KILL only when its direct leader's `poll()` remains `None`. A retained group that survives a reaped leader therefore receives neither signal. The generated native-system control calls both operations on an exactly retained handle while its group remains present: only the read-only signal-zero observation occurs, with no TERM/KILL.

The adapter's normal/priority cleanup likewise predicates escalation on leader liveness rather than surviving group state. It can report failed absence, but cannot physically finish the group using this mechanism. The next source needs a bounded retained-group identity/cleanup policy that addresses this case without granting arbitrary-PID signaling. The review does not request or claim universal arbitrary-descendant cleanup.

### 3. RSS authority can use stale model liveness

The actual independent adapter watchdog can reap an exited API entry without changing the model's separate `reaped` flag. `RssObserver.sample_once` then admits an RSS recipe using that stale model flag and accepts a positive sample for the already-closed API PID, with no adapter failure.

`stale-rss-finding.json` records `apiAlreadyClosedInNativeAdapter:true`, `apiMarkedReapedByModel:false` and an accepted new sample. RSS authorization needs authoritative native handle liveness, not only delayed model bookkeeping. Exit during observation also needs an explicit policy rather than attributing a potentially reused PID's counters to the closed API.

## Supported source properties and limits

The retained controls substantiate native handle retention before PID/entry/event allocation, teardown when model/event/serializer/file/fsync operations fail, sticky resource failures, fixed recipe shapes and externally bounded publication. Ordinary stdout/stderr, managed telemetry, event count/bytes and global/per-child caps remain fixed. Generated TERM/pause-failure paths reach retained handle cleanup; none of those existing controls exercises the three newly demonstrated states.

IPC source enforces bounded frames, preserves idle/partial buffers and turns malformed/EOF/send failures into teardown. Inherited parent FD release closes its duplicate without shutting down the child's endpoint; arbitrary argv/env/path/PID/FD fields are refused. The normal terminal/EOF coordinator and final inherited-descriptor bootstrap remain integration work, not qualified actual behavior.

The denial listener is loopback-only, zero-budget and stops on a connection before reading/logging headers or body. RSS probes use fixed broker recipes and positive bounded counters, but the liveness finding above remains. Publisher setup/serialization/write/fsync/chmod failures invoke adapter-owned teardown independently of cooperative model progress. Real OS/FD/filesystem-race behavior, exact runtime registration, final supervisor exit observation and workload integration remain unqualified.

No gate, timeout, process count, workload, retry, environment or recipe was changed by this review. Source-only readiness is not observer overhead, API/server-GC qualification, product performance acceptance or an RSS/index-failure repair. Actual decoder/resource quiet release was neither requested nor used here.
