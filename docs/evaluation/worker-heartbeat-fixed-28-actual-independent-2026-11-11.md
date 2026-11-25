# Independent replay of the fixed 28-visit heartbeat diagnostic

The retained observation for tool session 32281, chunk `4dfd48`, reports exit 0. I rehashed the exact source freeze, registration, approval, quiet lease, outer invocation and campaign bytes, reconstructed the captured outer argv, and matched the observation's 28 retained launcher identities. I replayed all 28 slots from their closed raw evidence using the frozen SQLite and audit oracle. Every regenerated result matched its saved slot replay. This review read retained census rows only. The root's separate actual process observation provides independent host closure.

- Source freeze SHA-256 `7d714a4c5fa3c56935b80eda7c1c03d11ef2babb9f5635124eae1c41941b0d67`
- Registration SHA-256 `61a83d7350b830f671ab005fa5d7a4592b5ea62a09cfbedaac58019eaa52d321`
- Campaign SHA-256 `398b8d662ad55df086cfe46ad916757bc5dbcfb8a88032740f413008558df62f`
- Observation SHA-256 `3b756efd1ab073157dc85ab5300db316af7b34eccc69a5bf944bbf8852a0e462`

All 3,500 generated jobs succeeded across 14 noop visits of 200 jobs and 14 PAGE visits of 50 jobs. The replay checked the exact per-slot seed and release preflight, native outputs and ordered claim and terminal audit rows, worker streams, direct exit and deadline, exact bounded probe streams, and custody ledger. The 42 retained probe attempts included 41 accepted live samples and one discarded sample from an already reaped worker. There were zero renewals, zero reported contentions, and zero durable claim advancements across both arms. The retained outer exited after 11.890 seconds, with 28 absent visit groups, the outer group absent, and no unresolved launch or census-helper identities.

The descriptive denominator is six OFF and six ON visits per family after the two warmups per family. I recomputed the six metric medians and all adjacent ON-minus-OFF differences from the fresh slot results. The recomputation exactly matched the retained observation.

| Metric | Noop OFF | Noop ON | PAGE OFF | PAGE ON |
|---|---:|---:|---:|---:|
| Worker wall, ms | 312.283 | 315.221 | 184.377 | 199.230 |
| Completed attempts per second | 640.532 | 634.475 | 271.319 | 250.974 |
| Worker CPU, ms | 263.828 | 304.844 | 161.673 | 180.625 |
| Maximum sampled RSS per visit, median bytes | 77,299,712 | 79,773,696 | 3,366,912 | 3,375,104 |
| Final database bytes | 610,304 | 610,304 | 348,160 | 348,160 |
| Final WAL bytes | 0 | 0 | 0 | 0 |

ON wall time was higher in four of six adjacent noop pairs and all six PAGE pairs. ON CPU time was higher in all six pairs for each family. The measured PAGE slots each had one live RSS sample. These sparse process samples cannot establish peak memory. The generated visits ended before a successful renewal occurred, so the results describe enabling the feature on these short workloads. The cost of actual renewal, contention, and representative longer jobs remains unknown. The comparison uses the sealed macOS arm64 runtime, with identical ownership instrumentation in both arms and a cooperative quiet window for owned engineering jobs. These descriptive results establish no rollout decision or broader performance threshold. The prior failed v2 campaign remains preserved. No Worker, sampler, or live process census was invoked for this replay.
