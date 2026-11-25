# PERF-02 external controller ownership proposal

**Source design only. No controller, API, process broker, decoder, model or provider is dispatched.** This proposal follows the [terminal-closure correction](../evaluation/perf02-product-terminal-closure-2026-11-10.md). The immutable paired runtime, workload, 480/900-second observer/product limits, request populations, one-second cadence, no retries and 1 GiB sampled-RSS abort remain unchanged. Root must review a concrete implementation/control freeze before finite process qualification, then separately admit any API work.

## Why a simple outer timeout is insufficient

The existing controller's owned factory launches each API/verifier/probe in a **new session/process group**. Killing only the controller's group does not prove those child groups stopped. Parsing stale PID files after the controller dies also cannot safely establish current ownership: a PID can be reused. An outer wrapper must not claim cleanup merely because its direct controller child exited.

The smallest strong ownership boundary is one external supervisor that directly creates and retains the process handles for **all** campaign children, including the controller. The controller requests process operations through a local broker; it never supplies an arbitrary PID to a kill API. This changes harness process plumbing, not product behavior or the experiment.

## Concrete supervisor contract

1. The supervisor verifies exact captured bytes of its own helpers, registration, root authority and controller sources **before importing/executing** those bytes. Bind an absolute dotnet executable, exact framework selection, Python interpreter, source/runtime/input graph and command/environment recipes. Capture and parse each authenticated document from the same buffer.
2. A fresh owned local IPC endpoint admits only the supervisor-created controller and its run identity. The endpoint is private to the same owner and run; it offers no network listener, arbitrary-PID operation, shell or free-form command dispatch. Command IDs select frozen recipes for API, original verifier, native model listing, memory observation and RSS/absence probes.
3. The supervisor directly spawns each recipe in its own owned session, retains the native `Popen` handle until reaped, and returns an opaque child ID plus observed PID for reporting. Only that opaque ID can poll/wait/signal the corresponding retained handle. A child cannot acquire ownership by submitting a PID or a file claiming ownership.
4. The controller uses a broker-backed adapter for the existing owned-process operations. Output descriptors or fresh confined output paths are bound at creation; user/provider credential files and arbitrary environment capture are unavailable. Existing allowlisted generated-request credentials remain in their existing controlled path, never command/authorization logs.
5. One supervisor deadline starts **before controller creation** and covers import/startup, all API/verifier/observation work, source/output hashing, terminal publication, controller exit and final cleanup. Use the existing 480/900-second absolute campaign envelope; reserve cleanup inside it. Controller dispatch stops early enough for that reserve. The supervisor's watchdog is independent of the controller's threads/signals.
6. Normal controller completion does not stop the supervisor watchdog. On controller error, IPC loss, cap, interruption or stale source, stop admission, TERM then KILL/reap every retained owned handle within the fixed cleanup reserve, including the controller. Any missing reap/join/absence proof or fired watchdog is failure even if a child later exits zero. Never signal an unknown/recycled PID.
7. Supervisor completion records are exclusive, fsynced, read-only files **outside** the child-sealed output tree. They bind source/registration/runtime hashes, dispatch/terminal times, every opaque child identity/PID/recipe/exit/guard action, controller stdout/exit and the externally captured terminal-closure hash. They record all requested/started/unattempted original slots and never retry a failed slot.
8. Analysis is admitted only if supervisor completion is externally sealed and positive, all owned children/guards close, actual API/output/integrity gates pass, and the externally captured terminal hash still verifies the entire output tree. A terminal file printed by an interrupted/failed controller is retained evidence, not authority for a passing analysis.

A cooperative quiet lease, native models exactly `[]` and fresh ≥50% reported free memory remain separate per-visit checks. The broker must not load/unload models or change permissions. Actual server-GC/configuration and observer overhead require their existing independent qualification; a supervisor cannot manufacture those observations.

## Bounded implementation slices

First implement the pure command/ownership/deadline state machine and generated transport adapters. Next freeze the source and qualify harmless framework/Python child processes in a separate fresh scope; no actual API/provider/resource workload belongs in that qualification. Only after root review integrate the broker adapter with the existing controller and repeat all generated protocol/terminal/integrity controls.

Required negative controls include unregistered command/PID/child ID; wrong controller identity; source/registration changes between read and use; inherited runtime overrides; late admission; controller exit while an owned fake child remains; ignored TERM; graceful zero after watchdog; IPC loss; output overflow; result publication crossing the deadline; missing exit/reap/join/absence evidence; and changed/extra terminal artifacts. Generated controls must traverse the same serializer/finalizer used by actual qualification.

Finite OS controls must separately demonstrate TERM handling, TERM refusal followed by KILL/reap, simultaneous controller/child exit and total-envelope cleanup, with before/after owned process/group absence. All commands/caps/output locations must be prospective and bounded; no intentional fork bomb or uncontrolled descendants. Record failures and unperformed slots without extending caps or declaring universal OS cleanup guarantees.

## Open review decisions

The IPC/descriptor transport and concrete process-count/output bounds need source review before implementation is called ready. Broker forwarding adds observation work, so old overhead evidence cannot automatically cover it. Either freeze the broker for both observer OFF/ON and product arms, or register and qualify its exact unchanged transport separately; never subtract an invented broker cost. This proposal does not qualify that overhead, start a run or authorize a new experiment.
