# Generated Worker heartbeat diagnostic

The fresh fixed diagnostic completed 28 closed visits and all 3,500
generated attempts on the sealed macOS arm64 checkpoint 2 Worker and
.NET 10.0.9. It used the original two warmups and twelve measured visits
per family, with six OFF and six ON measured visits. It ran only the
generated noop and PAGE jobs, with an empty model directory and exact
negative image lookups. The earlier v2 attempt remains failed.

The independent observer exited 0 after re-reading raw SQLite, Worker
streams, sampling, deadline and custody evidence. A second host check
found no process in the 29 recorded groups and none of the 127 recorded
PIDs, including 42 returned sampler attempts. All 28 visits qualified;
there were no partial or unattempted slots. The observation SHA-256 is
`3b756efd1ab073157dc85ab5300db316af7b34eccc69a5bf944bbf8852a0e462`.
Exact source, registration, actual exit and raw files are in
`.artifacts/experiments/worker-heartbeat-held-campaign-composed-source-2026-11-11/`.
The [separate replay](worker-heartbeat-fixed-28-actual-independent-2026-11-11.md)
also reproduced all visit results and each median and adjacent difference
from retained raw files without starting a Worker or sampler.

| Family | Median wall time OFF / ON | Median direct CPU OFF / ON | Adjacent ON-minus-OFF pairs |
| --- | ---: | ---: | --- |
| 200 noop jobs | 312.3 / 315.2 ms | 263.8 / 304.8 ms | Wall higher in 4/6, CPU higher in 6/6 |
| 50 PAGE jobs | 184.4 / 199.2 ms | 161.7 / 180.6 ms | Wall and CPU higher in 6/6 |

These results describe short, fresh-process generated visits on one host.
No renewals or contentions occurred, including in warmups. The comparison
therefore observes the opt-in path and its bookkeeping on these jobs; it
does not estimate the cost of a renewal write or prove long-job behavior.
PAGE visits were shorter than the 250 ms sample cadence; the early RSS
samples cannot establish peak process memory. Final database sizes matched
within each family and no final WAL remained. There is no rollout decision.
