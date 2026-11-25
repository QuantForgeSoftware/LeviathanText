# Independent bounded UTF8 digest measurement audit

The isolated microbenchmark passes all five prospectively fixed allocation/time gates. This is helper-level evidence under the observed console runtime; production integration, API latency, process RSS and the prior incomplete index campaign remain separate decisions.

I independently recomputed all60 raw visits in `.artifacts/overnight-2026-11-07/perf02-utf8-digest-source-v1/measurement-actual-v1/`, without rerunning timing or relying on the author's summary. Each workload has the exact12-arm ABBA×3 order; F1/F1000 have16,000 calls per visit and each large workload8, totaling384,288 measured calls. JSONL rows, their positive output checks and final result rows match exactly, including their distinct serialized property casing. Every counter is nonnegative/finite, and six observations per arm produce the recorded medians.

| Workload | Baseline → candidate bytes/digest | Baseline → candidate µs/digest | Both fixed gates |
| --- | ---: | ---: | --- |
| F1 | 1168 → 208 | 1.148 → 0.899 | Pass |
| F1000 | 1187.188 → 208 | 1.322 → 0.916 | Pass |
| 524288-unit ASCII | 524520 → 384 | 456.388 → 337.712 | Pass |
| 524288-unit Greek | 1049324.5 → 398 | 1368.444 → 1052.506 | Pass |
| 524288-unit astral | 1048808 → 398 | 2347.500 → 1412.650 | Pass |

The required candidate allocation is at most50% of baseline and elapsed time at most110%, independently checked for every workload. These small-screen medians are descriptive; they do not establish statistical significance, general application speed or a deployment SLO. Per-thread allocated bytes exclude native/other-thread allocation and are not live/peak memory. No forced GC occurred. Actual runtime is .NET10.0.9 Arm64, workstation GC (`serverGc:false`), Interactive latency mode and18 reported logical processors, which does not establish API server-GC parity.

All204 registered source/runtime/input pins were rehashed, including the repaired mandatory F1/F1000 before/after closure, plus source-freeze-v3. Admission and dispatch/result hashes bind, and measurement/quiet authorizations are explicitly true. The exact two/2,000 original attachment strings and their stored SHA256 values match; F1000 totals1,900,318UTF8 payload bytes per pass. No source or threshold sweep is hidden in this audit: compiled Digests/Program match the reviewed freeze. The result retains2044 semantic cases plus null parity and positive source closure before/after timing.

Owned child94463 exits0, is reaped without forced termination, and its watchdog joins without firing/events. Logs are not truncated and the wrapper reports source closure. The fixed child has no subprocess-launch API, so this is its owned-child cleanup qualification, not an arbitrary descendant guarantee. Four fitting/corpus/locked/live opt-ins are0; no provider, training or product source change is reported by this study.

Independent raw arithmetic and pin bindings: `.artifacts/overnight-2026-11-07/perf02-utf8-digest-source-v1/peer-metric-audit-v1.json`. No new measurement, C# build, heavy test or inference ran in this audit. Root must separately review any production helper/callsite integration and regression validation; no prior RSS failure is declared repaired.
