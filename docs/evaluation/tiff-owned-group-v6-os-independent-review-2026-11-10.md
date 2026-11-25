# Independent v6 group and harmless OS proposal review — November 10

**V6 group-cleanup source correction accepted; OS v1 proposal needs three narrow harness fixes before actual admission.** No actual OS fixture, decoder, API, provider, model or performance process was launched by this review.

Reviewed resource registration: `999621e21c26cde3bad0e002242a1533b3ba1f298baff691b2d0c3498998f835`. Its minimal `outer-v6-source-delta.diff` preserves v5 and replaces leader-only waiting with retained-group identity, complete five-second TERM group-absence grace, KILL plus two-second reap/absence checking, and sticky failed observation. Seven pure group controls pass independently; this corrects the demonstrated exited-leader/TERM-ignoring-descendant path without claiming indirect-child reaping or universal OS cleanup.

The harmless OS v1 registration is `b24866d47956dbc62f3c3ee9c47e7bcf1672a9186cbce1fe82049b6238d5c89b`. Four pure source controls pass independently. Exact resource 810-pin and OS 199-pin rehash succeeds. Receipts are in `.artifacts/experiments/sec01-fork6-resource-independent-2026-11-10/`: `v6-and-os-v1-pin-review.json`, `author-v6-group-controls.stderr`, and `author-v6-os-source-controls.stderr`. Author sources and original failures remain unchanged.

## OS v1 findings

1. **Interrupt readiness precedes its handler boundary.** `os-fixture-v1.py` publishes `fixture.json` before entering the `try/KeyboardInterrupt -> exit 12` loop. A parent SIGINT in that gap can produce an uncaught interrupt instead of the registered exit 12. Install the explicit mode-specific SIGINT handler before publishing readiness; retain the expected exit policy.
2. **Case watcher starts outside setup-write cleanup.** `run_case` starts its watchdog, then writes `command.json` before entering its `try/finally`. A failed setup write escapes without stopping/joining that case watchdog, which can later send a stray SIGINT. Move every operation after watcher start inside the unconditional cleanup path, or delay watcher creation until its cleanup is established. A generated setup-write fault should prove no spawn and joined watchdog.
3. **Case envelope ends before publication.** The case `ended` timestamp/15-second test precedes output hashing and `case-receipt.json` publication. A slow publication can cross the per-case bound without changing its qualified status. Add post-publication refusal/failure semantics and a generated clock-crossing control; do not extend 15 seconds or claim a late passing receipt as valid. Root independently found this third seam during the same review.

Root assigned a new OS v2 source revision preserving all seven cases, 15-second case/180-second campaign bounds and the original v1 evidence. The resource v6 delta need not change for these OS-controller/fixture fixes.

## Next acceptance boundary

Recheck the exact OS v2 diff, fixed recipe/pin registration and generated fault controls before any actual harmless case. Eventual actual qualification still requires root's separately bound approval and independently observed controller exit/reap/group absence within the whole envelope through final publication. Pure controls do not establish that OS proof. Decoder/resource visits require their own later headroom/quiet/admission; production dependency/adoption and all prior resource failures remain unchanged.
