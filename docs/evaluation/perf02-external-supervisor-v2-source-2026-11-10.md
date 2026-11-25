# External PERF supervisor mechanics v2 — November 10

**Source-only mechanics packet: 65 generated controls pass. No actual process, socketpair, listener, API, provider or model was launched.** The command entry point remains hard-disabled; this is not real OS cleanup qualification or actual campaign readiness.

Root explicitly approved the next source slice after reviewing the [27-control model](perf02-external-supervisor-source-2026-11-10.md). That original source/freeze remains unchanged. New source lives under `.artifacts/experiments/perf02-external-supervisor-source-2026-11-10-v2/` (called `S2/` below).

## Implemented source boundaries

- `owned_adapter.py`: direct-native-handle ownership, retained before PID lookup/entry/event/receipt work; independent per-child wall/output/closed-exit/managed-telemetry checks; sticky RSS failure; source watchdog; priority TERM/KILL/reap and absence evidence; model-transition serialization and unconditional adapter teardown when transition/event/stop code fails. Native process creation requires explicit admission and is not called by the dispatcher or tests.
- `transport.py`: anonymous local socketpair/control-FD source, bounded framing, idle/partial-frame preservation, EOF/send/setup failure teardown, fixed spawn/poll/finish/terminal/stop operations and opaque ownership IDs. Parent duplicate-FD release closes without shutting down the inherited endpoint. Requests cannot supply argv, environment, path, PID or FD.
- `publisher.py`: exclusive bounded serialization/write/fsync/read-only publication outside the child tree, attempted-name preservation, late-publication failure marker, fixed child-output binding, and bounded individual event publication. Filesystem errors cannot be prerequisites to native cleanup.
- `denial_listener.py`: supervisor-owned loopback-only ephemeral listener, backlog one, quarter-second socket bounds, zero connection budget. The first connection fails the run before reading/logging any headers or body, stops admission and requests teardown. It never loads a provider or model.
- `rss_observer.py`: fixed quarter-second observer requests only a broker-owned RSS recipe against an owned API child. It validates bounded output, positive RSS, CPU fields, the unchanged 1 GiB sampled-RSS abort and 32 MiB telemetry bound; sample/parse/fsync failures tear down ownership independently of controller progress.
- `controller_bridge.py` / `completion.py`: fixed recipe ports and remote opaque process handles, exact captured registration/approval/helper-buffer checks, and externally published completion plumbing. Native/listener/watchdog/IPC/pin failures cannot become success after graceful zero exits. A failed model result triggers physical teardown and retains its failed status.

The original experiment populations/cadence, observer OFF/ON mapping, paired runtime, no retries, 480/900-second whole envelopes and final ten-second cleanup reserve remain unchanged. Existing source policy caps are carried forward in `S2/source-policy-v2.json`; telemetry is 32 MiB, socket timeout 0.25 seconds, listener join one second and RSS join two seconds. Those joins must fit the whole deadline; a missed bound is failure, never an extension or hidden larger budget. The same broker remains required in every arm; no cost subtraction is introduced.

## Fault and ordering evidence

`S2/generated-controls-final.log` records **65 tests, zero failures**. All native processes, files, sockets, threads and clocks used by the new controls are generated boundary doubles; imports and source parsing do not start those resources. Earlier passing intermediate receipts remain separate.

Controls demonstrate:

- Native retention survives PID failure, entry allocation failure and failure returned after a system-owned spawn but before the adapter's own entry record.
- Model event failure followed by a throwing model stop still cleans every native handle. Serialization/create/write/fsync/chmod/setup/partial-publication faults cannot skip teardown or overwrite the first retained bytes.
- Cleanup grace/pause failure still reaches KILL/reap. TERM refusal, late completion, wall/output/RSS/managed-telemetry overflow, exit-time final output overflow and output-stat failure remain failures even if children later exit zero.
- Socket-factory and descriptor-close failures cannot bypass cleanup; malformed/oversized/EOF/send failures close owned resources. Idle and split frames remain buffered without inventing an IPC failure.
- Fixed recipe round trips use broker-owned handles and no local client process creation. Unknown argv/env/path/PID/FD fields fail before another native fake spawn.
- Denial-listener evidence counts the attempt without reading/logging request bytes. Event fsync and RSS telemetry fsync faults clean children independently of cooperative client behavior.
- The direct-owner adapter **polls/reaps before group-absence checks**. An explicit generated cooperative/zombie control observes reap before absence and sends TERM only, without the unnecessary grace/KILL sequence found in the unrelated actual SEC OS-v2 failure. No actual SEC failure record was modified.

## Remaining integration and admission

The mechanics and fixed process ports are source implementations, not a fully assembled actual campaign runner. The existing `NativeOps` implementation has **not yet been replaced end-to-end** by the broker ports. Full source-bound controller bootstrap/coordinator, shared output-reader mapping, normal EOF/terminal lifecycle, all NativeOps process-boundary replacement, exact runtime registration, actual permission manifests and external root-observed supervisor exit are still required. `entrypoint.py --execute` always refuses `SOURCE_ONLY`; default preflight only prints metadata.

Native output confinement presently depends on fresh owned roots and fixed catalog paths; actual root/descriptor setup and filesystem-race qualification belong to that integration. No universal native/OOM/unresponsive-OS cleanup claim is made. Source classes accepting an explicit native admission are never invoked against the operating system in this packet.

Root should independently review this exact source/control freeze before authorizing a separate finite harmless-OS qualification of the mechanics. That finite qualification must not itself admit API/observer/performance work. Actual server-GC/configuration, provider-denial ownership proof, fresh observer overhead, exact full workload/output integrity and the product comparison remain open. Old performance failures remain failed; no RSS repair or production adoption is claimed.
