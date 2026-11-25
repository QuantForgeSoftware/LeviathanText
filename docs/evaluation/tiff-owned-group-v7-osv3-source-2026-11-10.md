# Fork6 owned-group v7 and OS v3 source qualification

**New sources only; no OS v3 rerun, decoder or resource visit has launched.** Seven inherited group controls, two new zombie controls and nine qualification-source controls pass. Root/peer review and a new exact admission remain required.

## Preserved actual OS v2 failure

Root's admitted OS v2 campaign stopped after normal and cooperative-TERM cases. Normal completed; TERM failed after approximately five seconds with `PermissionError`, no final verified cleanup and five untouched later slots. The root-observed controller lifetime is 5.316526125 seconds, exit 1; the campaign remains failed. Source/runtime/result/root-observation bytes are retained under the v2 scope.

A later read-only known-ID/group observation reports no matches for controller 44714 and fixtures 44718/44723, with unchanged source/host pins and no signals sent. That observation establishes later absence of those reported groups, not retroactive qualification success or universal cleanup. It remains separately pinned in the new proposal.

The original failure lacks a precise stack for its PermissionError. This report does **not** attribute that error to a particular syscall or platform restriction.

## Reproduced ordering defect and minimal v7 repair

Root identified a separate concrete source defect: the v6 TERM loop evaluates `absent(term_end) and child.poll() is not None`. If an exited-but-unreaped leader remains visible as a zombie, the absence test is false, so Python short-circuits before `poll()` can reap it. The loop can wait the full grace and attempt KILL unnecessarily.

The permanent pure control models that actual process/reap dependency through the unchanged v6 method. It reproduces no poll before the five-second KILL path. The v7 method unconditionally polls/reaps the retained owned leader before checking group absence; the cooperative control closes without KILL or artificial grace delay. All seven prior group controls also pass against v7, including a genuine surviving inherited child that still requires the full TERM grace and KILL.

Only this ordering changes from v6. Existing retained spawn identity, five-second group TERM grace, two-second KILL/reap/absence allowance and sticky observation failures remain. V5 driver/library/analyzer and resource counts/thresholds are unchanged.

Resource v7 registration SHA256: `978645025a2fb381549714aec5535e226847040e415cb3f47ae0c70e3ba35544`; all 814 resource input/source/runtime pins verify. New source/delta/tests/freeze are in `.artifacts/experiments/sec01-fork6-resource-qualification-2026-11-10/`.

## Separate OS v3 proposal

The new scope `.artifacts/experiments/sec01-owned-os-qualification-2026-11-10-v3/` contains unchanged finite fixture behavior, the v7 outer selection and bounded actual exception evidence. Original OS v1/v2 sources, freezes and actual failure evidence remain unchanged. Seven cases, 15 seconds per case and 180 seconds total remain fixed.

OS v3 registration SHA256: `e5c195491dd749101ceea4c2e4cc9070e4ddae4c304e9c9cf879decad7244a94`; all 204 source/host/evidence pins verify. New diagnostics retain the actual exception type, ≤256 UTF8-byte message, ≤4096 UTF8-byte stack, at most eight frames and at most three supervisor observation failures. Primary, supervisor, publication and campaign failure paths retain this bounded evidence rather than inferring a cause.

Nine pure controls pass, including a failed campaign's actual bounded PermissionError stack and final failed result, in addition to setup/readiness/publication/primary-failure controls. An earlier eight-control development snapshot is retained. No actual child process was launched by these generated controls.

**Outstanding review:** root was notified that the independent qualification supervisor also probes absence before its own reap call. Although the repaired primary path reaps first, failure cleanup should receive the same ordering scrutiny before OS v3 admission. The packet remains frozen and unadmitted pending root/peer disposition. No passing qualification or performance claim is made.
