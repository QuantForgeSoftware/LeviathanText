# Broker runtime v3 source and complete protocol controls — November 10

**Source-only runtime packet: 89 source controls plus 47 preserved harness controls pass; the full broker path completes exactly 100 generated observer and 500 generated product requests. Native PERF dispatch remains hard-disabled.** No native child, OS qualification, socketpair, listener, product API, provider, model, inference or fitting workload was launched by this packet.

New scope: `.artifacts/experiments/perf02-external-supervisor-source-2026-11-10-v3/` (called `S3/`). S2 source/freeze and independent negative evidence remain unchanged. This implements root's explicitly assigned next source slice after the [v2 mechanics packet](perf02-external-supervisor-v2-source-2026-11-10.md).

## Independent S2 findings corrected

The independent reproducers are preserved under `.artifacts/experiments/perf02-supervisor-independent-review-2026-11-10/`.

1. **Late native creation after an empty teardown.** Dispatch now reserves an in-flight creation epoch, rechecks admission/deadline after output binding, retains system-owned handles before PID/entry/event work and refuses any late creation/record return. Cleanup refreshes native ownership instead of trusting a cached zero-handle result. In-flight creation prevents a stable absence/cleanup claim; late finalization performs a fresh sweep and closes preopened outputs. Deterministic bind/pre-native/post-native/pre-entry/late-handle controls pass.
2. **An exited leader hiding its surviving owned group.** Native signal authority remains tied to the retained factory result, polls/reaps before group observation and can TERM/KILL that retained surviving group after leader exit. Normal and priority cleanup wait for the whole owned group through the unchanged grace/escalation limits. No arbitrary supplied PID gains signal authority; groups already observed absent are not signaled again. Reaped-leader/descendant and zombie-ordering controls pass.
3. **Stale model flags authorizing RSS after native API exit.** RSS admission checks the native living handle, then checks it again before publishing a sample. A stale model `reaped` flag or API exit during the probe cannot publish a positive sample. Existing observations and raw probe evidence are retained; no successful sample or missing-output success is invented.

The registry remains independent of transition locks, event serialization, fsync and publication. Post-spawn/PID/entry/event/write failures still force physical ownership cleanup even if model stop/event code also throws.

## Concrete runtime source

- `bootstrap.py` captures and authenticates registration/approval/freeze/helper buffers before helper execution. Private pinned-module imports execute those same buffers; source paths are not reread to select executable code. Native controller launch uses the already captured bounded Python source through `-I -B -c`, not a mutable script path, plus the private inherited control FD.
- `broker_native_ops.py` replaces every original NativeOps process/listener/sampler boundary with fixed broker recipes. Original project snapshots, source/runtime/fixture checks, exact HTTP response handling, one-second request scheduling, source/DB parity and hook/GC validation remain inherited or preserved. A local-process fence makes accidental original guard dispatch fail.
- `native_ops_port.py`, `controller_bridge.py`, `transport.py` and `broker_services.py` map only fixed recipe IDs/slots/opaque owned children to commands and shared bounded output files. No generic argv/env/path/PID/FD process message exists. The supervisor owns denial/RSS/watchdog services; controllers create none locally.
- `runtime_coordinator.py` owns bootstrap, listener, socketpair, initial controller, published events, normal/early EOF, real controller exit/reap, owned stdout, terminal-tree verification and externally located completion/failure publication. A terminal hash or EOF alone is insufficient. `controller_entrypoint.py` authenticates the private parent's binding and exact captured buffers before loading helpers.
- Registered HTTP/output aborts stop the API and permit only its fixed read-only after-verifier and absence recipe. They remain failed, block another API slot and cannot become a passing phase after graceful zero exit. Unexpected transition/publisher/registry faults still invoke unconditional global physical teardown.

The same broker serves OFF/ON and baseline/shared arms. Original 480/900-second whole caps, cleanup reserve, child/output/RSS limits, request populations, cadence, no retries and no forced GC remain. `source-policy-v3.json` freezes the concrete policy. No broker cost is subtracted.

## Complete generated protocol evidence

`combined-controls-final-v2.log` records **89 passing source tests**, zero failures, including the original 65 mechanics controls. `legacy-47-controls.log` records **47/47** preserved harness controls. The legacy copy-process boundary is deliberately doubled by `run_legacy_controls.py`; the historical actual tiny APFS proof is retained separately and was not rerun. The legacy timer control still exercises its real Python timer thread with process/network boundaries doubled; no native child or actual API is involved.

The complete generated test traverses captured-buffer imports, the fixed broker frame/client/server, original Campaign serializer, broker-backed NativeOps, original HTTP code with a generated connection, real owned temporary SQLite snapshots and the full terminal analyzer:

| Generated phase | Fresh visits | Requests | Warmups | Timed requests | Verifier recipes |
|---|---:|---:|---:|---:|---:|
| OFF/ON/ON/OFF observer | 4 | 100 | 20 | 80 | 8 |
| Baseline/shared/shared/baseline product | 4 | 500 | 100 | 400 | 8 |

The generated observer report feeds the product precondition. Every response, original sealed SQLite prefix and before/after raw project bytes remain exact; all generated native handles reap, the owned stdout hash equals its retained bytes, zero denial connections remain and the external supervisor completion binds the actual terminal-tree hash. Repeating the analyzer after external report publication preserves the sealed tree.

The timing/RSS/GC/native/HTTP boundaries in that test are doubles. Its fixture DLL bytes and verifier/compiled-proof declarations are explicitly generated placeholders, not new actual C# method/runtime/overhead evidence. The earlier real 3,004-method paired-runtime and original-verifier qualifications retain their original scope. Full-source generated success cannot authorize a native run.

Additional controls cover authenticated-buffer changes, failed pre-admission reads, early EOF, nonzero/unobserved controller exit, forged terminal/no tree, immutable owned stdout, diagnostic-only post-abort admission and the three independent ownership/RSS findings. One intermediate 87-test run had a generated native-loop fixture emitting pretty/multiline stdout where the real controller emits one JSON line; its failed receipt remains `combined-controls-v3.log`. The fixture was corrected, without relaxing the single-line contract. No actual campaign was relabeled.

## Remaining admission

`entrypoint.py` refuses execution, and `admitted_runtime.py` has **`NATIVE_PERF_DISPATCH_ENABLED=False`** before any activation. `NativeFactories`/controller-loop source is implemented but has not executed against the OS. There is no execution-authorized actual runtime registration in this packet.

Root must independently review this exact source/control freeze, then separately register and admit finite harmless OS qualification of the new native/FD/thread/publication mechanics. That is distinct from the earlier SEC method proof. Actual server-GC/configuration, original verifier/current response qualification in this exact broker graph, fresh broker-identical observer overhead, quiet/headroom and whole-request performance remain open. No source pass closes prior RSS failures, changes product GC/index/history, approves a model or adopts a performance/imaging backend.
