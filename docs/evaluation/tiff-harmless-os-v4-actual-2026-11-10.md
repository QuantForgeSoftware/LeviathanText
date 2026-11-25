# Harmless OS v4 qualification — actual seven-case result

The separately registered corrected source completes **all seven harmless OS controls** in11.214 seconds, within the unchanged180-second external envelope. Root observed controller exit0, reap and absence of every reported controller/fixture process group. All source/host checks and closed case inventory bindings pass. No decoder, resource comparison, model, provider, image or API workload ran.

The earlier [OSv2 actual failure](tiff-harmless-os-v2-actual-failure-2026-11-10.md) remains failed. V4 is a new source-bound qualification, not resumed/replaced slots from that failed campaign. [Independent source review](tiff-owned-group-v7-os-v4-independent-review-2026-11-10.md) precedes this execution.

| Control | Actual exit | Total complete case seconds | Observation |
|---|---:|---:|---|
| Normal | 0 | 0.090 | Leader reaped, group absent |
| Cooperative TERM | -15 | 0.138 | TERM only; reap before group absence |
| Ignored TERM | -9 | 5.095 | Full five-second grace then KILL/reap |
| Exited leader plus descendant | 0 | 5.109 | Remaining inherited group gets KILL after grace; no indirect-child reap claim |
| Interrupted leader | 12 | 0.102 | Pre-readiness handler gives registered explicit exit |
| Late provisional publication | 0 | 0.370 | Actual external-observation validator refuses the expired completion |
| Missing root observation | 0 | 0.135 | Actual analyzer refuses missing independent authority |

Evidence: `.artifacts/experiments/sec01-owned-os-qualification-2026-11-10-v4/`. Registration SHA256 `5f704a6319bc65df84306452fffb65dd13435d8b5f0c7a8a30fd1712465648a6`; `actual-results-v4/qualification-result.json` SHA256 `968fd97b87bd34f4787b46c1b63962be1a185e0aec18ba779bb9a2bbe0a4a02f`. `root-observation-v1/` contains the prospective exact approval, root observer source, raw controller stdout/stderr and externally captured result/time/exit/group-absence record. Every original case output remains in the closed inventory. Resource v7's actual native group methods were exercised; no published resource result is inferred from functional control timings.

Root's guardian reserved ten seconds inside180 and stopped dispatch at170 if needed; no watchdog fired or extra termination was required. The fixtures were finite, self-expiring generated Python programs with at most one inherited descendant. Actual controls support this host/source envelope; arbitrary native/OOM/unresponsive-OS behavior and other platforms remain outside the evidence.

This qualifies the described owned-process group/observation mechanics for a later separately admitted resource study. It does not approve Imaging dependency migration, change the failed dictionary/OJPEG/latency evidence, establish performance acceptance or authorize model/provider/training work. The resource analyzer's fresh external-report publication contract is undergoing a separate final source correction before any decoder/resource visit.
