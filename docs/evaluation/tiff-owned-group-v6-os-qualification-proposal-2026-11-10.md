# Fork6 owned-group v6 repair and harmless OS qualification proposal

**Source-only packet; no OS fixture, decoder or resource visit has launched.** V6 passes seven pure group controls and the harmless qualification controller passes four pure source controls. Root review and separate exact admission are required before the proposed seven-case operating-system qualification.

## New concrete v5 cleanup defect

While preparing real-OS controls, source review found that v5 `NativeOps.finish(force=True)` sent TERM to its owned process group but waited only for the group leader. If that leader had already exited, `wait()` returned immediately and KILL was never sent, even when an inherited child ignored TERM. Outer v5 detected the remaining group, then repeated the same incomplete cleanup path. A finite descendant could remain after failure.

The permanent pure old-control uses the actual frozen v5 method with generated clock/children/signals. It returns success after TERM at time zero while the simulated owned group remains present. The v6 control waits the complete five-second TERM grace for **group absence**, then KILLs and waits/rechecks absence within the existing two-second cleanup allowance. The leader's exit alone never satisfies that group condition.

V6 retains the exact child objects/group IDs returned by its own spawn operation. It refuses unretained identities before any signal. Missing/failed group observations remain a failure even if later cleanup succeeds. Qualification supervisor cleanup cannot upgrade a failed primary result. No indirect-child `wait()` or universal OS cleanup guarantee is claimed.

## Frozen resource source

New `outer-v6.py`, its minimal `outer-v6-source-delta.diff`, seven pure controls and `resource-registration-v6.json` reside in `.artifacts/experiments/sec01-fork6-resource-qualification-2026-11-10/`. V5 source, registration, freezes, independent findings and reports remain unchanged. V5 driver/library/analyzer behavior and all original resource counts, limits and gates are retained; v6 changes the outer native group-finishing method and ownership record only.

- Resource registration SHA256: `999621e21c26cde3bad0e002242a1533b3ba1f298baff691b2d0c3498998f835`.
- Complete resource input/source/runtime pins rechecked: **810**, zero mismatches.
- `test-outer-owned-group-v6.py`: **7/7** pure controls pass; `generated-v6-group.stderr` retains results.
- `source-qualification-freeze-v6.json` binds the source/delta/tests and separate OS proposal.

Those controls cover the reproduced v5 defect, v6 reaped-leader descendant, cooperative TERM, ignored TERM, unavailable group observation, persistent survivor and unretained identity. Clock/probes/signals/children are doubles; no process or real OS fixture was created by them.

## Proposed harmless actual-OS qualification

All new qualification sources are isolated under `.artifacts/experiments/sec01-owned-os-qualification-2026-11-10/`. Registration `os-qualification-registration-v1.json` SHA256 is `b24866d47956dbc62f3c3ee9c47e7bcf1672a9186cbce1fe82049b6238d5c89b`; its execution flags remain false. All **199 source/host/framework/tool pins** verify. These include the exact Python executable, `/bin/ps`, actual v6 outer methods, actual v5 validation library, resource registration and finite fixture/controller sources. Generated command receipts fit the existing 64KiB file bound (prospective sample is 33,069 bytes).

The fixed seven cases are:

| Case | Expected actual observation |
| --- | --- |
| Normal exit | Owned leader exits zero, reaped, group absence observed |
| TERM cooperative | TERM exits the owned leader; no KILL needed; group absent |
| TERM ignored | Complete five-second TERM grace, then KILL/reap/group absence |
| Leader exited with descendant | One inherited-group child ignores TERM; actual v6 group grace/KILL closes it; no indirect reap claim |
| Interrupted driver | SIGINT to the retained owned leader yields explicit exit 12; cleanup closes group; no completion replay |
| Late publication | Harmless child publishes a provisional generated receipt after its 0.05s control deadline; actual external-observation validator refuses it |
| Missing root observation | Provisional generated receipt cannot authorize analysis; actual validator refuses the absent independent observation |

`qualify-os-v1.py` uses the actual hash-verified `outer-v6.NativeOps.spawn/finish/group_absent`; it does not invent a passing cleanup receipt. Each primary fixture group is created by the controller, with at most one inherited descendant. Fixture processes self-expire within eight seconds. A descendant installs its ignore handler and publishes readiness before the leader returns, preventing a misleading TERM race. The independent qualification supervisor may send KILL only to the retained spawned group when cleanup is unverified, then observes leader reap/group absence within its remaining budget. It never targets an arbitrary supplied PID.

Bounds are registered prospectively: **15 seconds total per case**, including ten-second work allowance and five-second cleanup reserve; **180 seconds total campaign**, including finalization. The campaign retains a separate finalization reserve, stops at the first failed case and preserves all partial evidence. Source/host drift, unexpected exit, missing/oversized output, unavailable group evidence, watchdog firing, cleanup failure or deadline crossing leaves qualification failed even if later cleanup removes the processes. Source does not claim these bounds cover arbitrary unresponsive OS behavior.

Actual external start/exit clocks, command/source pins, raw exit codes, group observations, signals, cleanup status and output hashes are retained per case. The complete qualification process also requires root's independent observation of its eventual zero exit/reap/group absence and ≤180-second whole lifetime through final publication. An internal provisional `allSevenQualified` is insufficient by itself. No actual approval or root-observation file has been created.

`test-source-controls-v1.py` passes **4/4** pure controls: no-argument preflight launches nothing, unapproved registration refuses before helper/spawn, mismatched helper cannot execute, and primary failure remains failed after successful supervisor cleanup. These do not substitute for the proposed real-OS cases.

## Next admission

Root and the independent reviewer should inspect the minimal v6 delta and this exact OS controller/fixture packet. Only a separate approval binding the exact OS registration hash, fresh ≤180-second deadline, `executionAuthorized:true` and `decoderVisitsAllowed:0` permits the harmless run. Decoder/resource visits, model/API access and production dependency changes remain outside this proposal. The resource comparison still needs its own later quiet/headroom and externally observed outer-exit admission after controller qualification.
