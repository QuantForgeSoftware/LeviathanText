# Independent final-v4 fork6 resource review — November 10

**Execution admission withheld for two reproduced source defects.** This independently reviews the author's final v4 registration `8f19e6bd6afc3b135d61def9a4559f8154a856b77ad0caa4fbc4645630e50e4f`, not the preserved first v4 snapshot. No decoder, resource, API, model, provider or training visit ran. The author packet and original v1–v3 artifacts were not changed.

Reviewed packet: `.artifacts/experiments/sec01-fork6-resource-qualification-2026-11-10/`. Independent receipts/reproducers are under `.artifacts/experiments/sec01-fork6-resource-independent-2026-11-10/` (called `I/` below). The author's [source-review report](tiff-fork6-resource-source-review-2026-11-10.md) describes the earlier fixes; the original [resource registration](tiff-fork6-matched-resource-registration-2026-11-07.md) remains the study specification.

## Positive independent checks

- Final freeze, registration and all final declared source pins match. Independently rehashing **609 normalized source/runtime/fixture/input pins** succeeds, as do all three exact 60-file runtime inventories (`I/pin-review.json`). This is the application/native graph, not a separately frozen dotnet host/framework closure.
- The author's **24 pure generated controls** pass afresh, zero failures (`I/author-controls.stderr`). Every decoder/OS boundary in these controls is doubled; the real guard-thread control mocks signal delivery.
- Source fixes preserve 12 visits, 96 calls, 72 measured calls, three exact arms, two tiled sources, original order and cold/warmup populations. Ratios with a zero reference denominator remain unavailable rather than creating a success flag or nonfinite JSON.
- Exact source/oracle/result/vendor path/hash/process/default-load-context bindings are required. Output size checks include files written at exit. A successful finalizer requires exited/reaped children, closed streams and joined visit/global guards; analyzer requires an externally sealed finalizer hash and refuses changed/missing/extra output bytes.
- No automatic production/performance adoption is asserted. The original A21 regression remains failed; RID, broader imaging/native/OOM/maintenance/rights/model gates remain separate.

## Finding 1: registration is reread after authentication

Final `resource-driver-v4.py` hashes `rp` then separately parses `rp.read_text()` at line 7. Helpers are correctly hashed and executed from the same captured helper bytes, but the registration selecting those helper paths/hashes is not captured once.

`I/reproduce-registration-reread.py` uses the actual final driver and the author's generated fixture. It changes only an owned generated registration between the first hash and the later read, substituting a generated helper path/hash. That helper writes a harmless generated marker and raises a sentinel **before** input-pin verification. The driver reaches the helper; decoder-child and OS-call counts are both zero. Exact results: `I/registration-reread-finding.json`.

This is not a hypothetical import concern: the final driver's admitted registration hash can authenticate different bytes from those used to select executable helper code. Correct by reading registration bytes once, verifying that buffer against the externally supplied SHA, then parsing that same buffer (the analyzer already follows this pattern). Add a generated boundary control proving later path changes cannot select another helper.

## Finding 2: global envelope excludes final publication work

The driver joins/stops its global guard, checks the current deadline, then hashes the process receipt and writes/chmods/hashes/prints the success finalizer. There is no subsequent deadline refusal or failure marker if that publication work crosses the deadline.

`I/reproduce-finalizer-envelope.py` runs the actual final driver through the generated fixture and advances only its doubled wall clock past the approved absolute deadline when the finalizer opens. The driver returns normally with `complete:true`, no failure marker, and the actual analyzer accepts the externally sealed result. Exact results: `I/finalizer-envelope-finding.json`. No real time-consuming operation or decoder ran.

The original registration explicitly includes result work in the 1,200-second campaign envelope. A pre-publication check alone does not establish this. Correct the completion protocol so deadline crossing during final publication retains refusal/failure and cannot yield an accepted result. A separately reviewed external owned-controller guard must cover publication through process exit and cleanup; the internal guard's joined state is not that external proof. Retain the demonstrated final-v4 failure rather than replacing its evidence.

## Additional admission qualification

The driver launches the string `dotnet` through inherited PATH, with no registered dotnet executable hash, exact framework-version field/selection or actual loaded-framework receipt. The 609 pins do not supply those missing identities. Freeze/qualify the actual host/framework and environment before interpreting a matched study as having that closure. The fixed boolean tuning allowlist is present and must remain unchanged; this finding does not authorize adding GC tuning.

Actual OS TERM/KILL/reap behavior, headroom, loaded-vendor observation in every resource child and the external controller envelope are still unexecuted. Author-generated successes establish source-path behavior only. Root must review corrected source/controls, exact registration/approval/deadline and quiet/headroom admission before any actual resource visit. No approval file or performance result was created by this independent review.
