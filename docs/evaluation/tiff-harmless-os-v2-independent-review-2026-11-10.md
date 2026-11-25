# Independent harmless OS v2 source recheck — November 10

**The three OS v1 harness findings are corrected in the reviewed v2 source.** This is a source/generated-control review; no actual OS fixture, decoder, API, model or performance visit ran.

Reviewed registration SHA256: `eb2fead50a393480ff142ddaa176898cdfc2c310c3e5c116dc429831fca5b375`, in `.artifacts/experiments/sec01-owned-os-qualification-2026-11-10-v2/`. V1 and the resource v6 delta remain untouched. The original findings are in [the v6/OS v1 independent review](tiff-owned-group-v6-os-independent-review-2026-11-10.md).

All **200 pins** independently match, and all **seven pure source controls** independently pass, zero failures. Evidence: `.artifacts/experiments/sec01-fork6-resource-independent-2026-11-10/os-v2-pin-review.json` and `os-v2-source-controls.stderr`.

The minimal diffs install the interrupt-mode exit-12 handler before readiness, put directory/watcher/setup writes inside the guarded cleanup path, and keep the watcher active through output hashing and provisional receipt publication. A post-publication observation, joined watcher, final elapsed test, retained failure marker and independent caller measurement cover the complete case through return. The source controls exercise handler-before-publication, failed setup write with zero spawns/joined watcher, and a doubled receipt write crossing 16 seconds that remains Failed with a failure marker. Provisional receipt bytes are explicitly not final qualification authority.

The seven fixed cases and original **15-second per-case / 180-second campaign** bounds are unchanged; no cap or expected exit was relaxed. Primary cleanup failure remains failed after successful supervisor cleanup. Exact root approval/source/host binding, stop-on-first-failure, fresh output directory and no decoder visits remain enforced.

No new source blocker was found in this minimal repair. Actual harmless-process admission still belongs to root, bound to this exact registration and a fresh ≤180-second deadline. Root must independently observe the qualification controller's real exit/reap/group absence and total lifetime through final publication before accepting its provisional result. Successful source controls do not establish real TERM/KILL/descendant or OS cleanup behavior, and no decoder/resource campaign follows automatically.
