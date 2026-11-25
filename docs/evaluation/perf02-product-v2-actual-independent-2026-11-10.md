# Independent actual review of the PERF-02 product diagnostic v2

All four registered visits completed. The independent replay verified all 2,095 pins and the sealed result inventory. It checked 125 exact raw API request pairs and responses per visit, 25 warmups and 100 timed responses per visit, for totals of **500 requests, 100 warmups and 400 timed responses**. Both original verifier receipts per visit match the before and after snapshots and the actual closed version 2 SQLite row. The managed hook was bound to the owned API PID and qualified configuration. The raw RSS streams and dispositions match all 1,813 published samples.

| Visit | Timed median | Timed p95 | Timed max | Sampled max RSS |
| --- | ---: | ---: | ---: | ---: |
| Baseline 1 | 46.154 ms | 57.562 ms | 73.504 ms | 843,268,096 B |
| Shared digest 2 | 46.991 ms | 58.319 ms | 72.109 ms | 858,030,080 B |
| Shared digest 3 | 41.834 ms | 60.310 ms | 74.662 ms | 854,310,912 B |
| Baseline 4 | 46.946 ms | 55.509 ms | 70.976 ms | 858,931,200 B |

The median of visit medians was 46.550 ms for baseline and 44.413 ms for shared digest. The descriptive shared/baseline ratio is **0.9540825703284562**. The two shared-digest p95 observations were higher than both baseline p95 observations. Managed cumulative allocation deltas were about 10.065, 9.684, 9.667 and 10.031 GB in visit order. Those deltas describe their sampled process intervals. The raw interval and CPU, collection and RSS summaries remain in the replay receipt.

The pre-visit checks reported 76%, 76%, 76% and 77% free memory and no loaded native models. The root observations fit the bound quiet lease and correctly order terminal preparation, observed launcher exit and root observation. The launcher recorded 1,838 direct children reaped. Root recorded actual launcher exit zero and inherited group absence, and the separate tool receipt reports root exit zero and binds the root observation digest. Root observed closure before publication in 507.826 seconds.

The terminal hash is `e89ae86768819868bda536823e44fad51a465901f2ed3a644e195484d83d23ab`. The root observation hash is `2a502bf17c63774231e1da901a6be1072004ecd60c1a56f46189d530bdc2dba9`. The read-only replay and derived values are under `.artifacts/experiments/perf02-product-v2-independent-2026-11-10/`.

This diagnostic covers the fixed generated F1000 already-accepted workload, one serial cadence and four visits with the qualified observer enabled. It supplies descriptive sampled resource and latency evidence. Product adoption, growing histories, concurrent load, other hosts, true peak memory and service-level tail latency remain outside this result.
