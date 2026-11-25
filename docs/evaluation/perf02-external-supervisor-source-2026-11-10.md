# External PERF supervisor state-machine source — November 10

**Source-only prototype: 27 generated controls pass; actual transport/process/publication adapters are disabled.** This is not an externally qualified guard and permits no OS/API/performance dispatch. It implements the first slice of the [reviewed ownership proposal](../tasks/perf02-external-controller-guard-proposal-2026-11-10.md), following root's explicit source-only assignment.

New isolated scope: `.artifacts/experiments/perf02-external-supervisor-source-2026-11-10/` (called `S/` below). No product or earlier experiment source changed.

## Frozen behavior and limits

`S/source/protocol.py` models one external direct owner for every native handle. RPC clients provide only a fixed recipe name, visit slot and optional supervisor-issued opaque child ID. They cannot supply argv, environment, output paths, shell, PID or a kill operation. Unknown identity/recipe/field/child refuses before a generated spawn. Known PID values are observations, never ownership credentials.

The immutable recipe compiler `S/source/recipes.py` constructs controller/API/verifier/model-list/headroom/RSS/absence commands from a trusted frozen specification. It selects baseline/shared and observer OFF/ON from phase/slot, pins framework selection to 10.0.9, fixes source-owned output paths, clears environment to an explicit allowlist, uses no shell/stdin and leaves all fitting/corpus/locked/live flags zero. The same compiler/broker model serves both phases and every arm.

| Policy | Observer | Product |
|---|---:|---:|
| Complete outer envelope | 480 s | 900 s |
| Final cleanup reserve inside envelope | 10 s | 10 s |
| TERM then KILL/reap allocation | 5 s + 5 s | 5 s + 5 s |
| API child work cap | 75 s | 180 s |
| Maximum RSS-probe children per visit | 301 | 721 |
| Total child cap | 1,226 | 2,906 |

The count includes one controller, four APIs, eight original verifiers, four native model listings, four memory observations, one absence observation, and the listed per-visit RSS maxima. RSS maxima are the fixed quarter-second sampler capacity plus one boundary allowance; they are admission ceilings, not permission to change cadence or request more work. No provider/model load is added.

Fixed byte caps: IPC frame 8 KiB; authenticated registration/helper buffer 1 MiB; each controller/supervisor stream 1 MiB; each API stream 8 MiB; ordinary probe/verifier stream 64 KiB; absence observation 4 MiB; event count 50,000, each event 8 KiB, total retained event stream 16 MiB. `S/source-policy.json` freezes these concrete prospective limits and explicitly sets execution/readiness false.

## Ownership and completion controls

The fake adapter retains unique handle objects. TERM/KILL only receives those objects; omitted/foreign handles prevent absence attestation. Work cutoff closes admission, TERM is followed by KILL at the fixed reserve boundary, and any fired deadline remains failure despite a later zero exit. Controller exit with an owned child still alive immediately signals the survivor and cannot pass completion. Nonzero helper/controller exit and IPC loss close admission without retry.

Success requires reaped owned handles, actual-adapter absence evidence, joined watchdog, closed IPC, unchanged pins, a controller stdout hash and independently captured terminal-closure hash. The produced model completion is a supervisor/cleanup result and explicitly supplies **no API/performance acceptance**. The existing full-output analyzer still owns the fixed-workload/quality gates. The completion must eventually be published outside the child-sealed tree and externally sealed by root.

`verified_json`/`verified_helper` authenticate and return the same captured bounded buffer. The frame codec accepts a bounded complete frame, not a path or implicit discovery. Actual bootstrap/import/IPC/Fd transport/publication remains unimplemented, so these pure helpers do not claim a runtime verified-import boundary by themselves.

## Generated verification and remaining implementation

`S/generated-controls-v5.log` records **27 tests, zero failures**, using no subprocess, socket, network, native model or user-store access. Controls cover unknown actor/argv/env/PID/shell, fixed recipes/counts/order, unique RSS output paths, reaped/foreign child targets, cutoff/TERM refusal/KILL, zero controller with live child, nonzero helpers, missing pin/IPC/join/absence/terminal evidence, omitted native handle, total deadline, immutable single completion, exact authenticated buffers, bounded frames, disabled real adapter and identical broker rules across OFF/ON/product.

The first run had 23 fixture-admission errors because the numeric denial-port field was accidentally included in the absolute-path list. Its exact source snapshot and receipt remain `recipes-first-failed.py.txt` and `generated-controls-v1.log`; subsequent passing receipts are separate. No failed actual run was reclassified.

`S/source/adapters.py:ActualAdapter` always raises `SOURCE_ONLY`, even if passed an execution flag. Generated paths/port values are examples, **not actual reserved resources or a complete runtime registration**. No anonymous socketpair was created. The source stage is ready for independent review only.

Next implement and independently review anonymous socketpair/control-FD identity/descriptor forwarding, actual direct-owned process handles, source-bound fixed recipes, provider-denial listener ownership, confined exclusive outputs, original API/controller adapter integration, independent total watchdog and exclusive fsynced read-only event/completion publisher. Freeze those sources and a complete run-bound registration before separately admitted harmless OS cleanup qualification. Actual TERM/KILL/reap/survivor/time/absence proof, current server-GC/configuration, observer overhead and the real product comparison remain open. Broker costs must be retained identically across arms; no invented subtraction is authorized.
