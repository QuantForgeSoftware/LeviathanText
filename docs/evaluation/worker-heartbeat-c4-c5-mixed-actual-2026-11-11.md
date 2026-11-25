# Generated mixed C4/C5 worker coexistence

One disposable SQLite store was created by the exact checkpoint 5 CLI. Both checkpoint archives, independent seals and packaged smoke receipts matched their pins before and after the proof. The captured driver used 55 exact files from each Worker runtime, 55 from the seeding CLI runtime, and the pinned .NET 10.0.9 framework and host files. The only work was one generated PAGE import and one noop. No model or external service was used.

The observation-only SQLite trigger retained six exact old/new job row transitions. It appended into its own table for the two fixed IDs and made no job writes.

1. C5 opt-in claimed the PAGE import as worker `job-wcbac0ed29b` with claim `f2db71eb169d4171a9eb39ad24771618`.
2. C5 renewed the same claim while its owned PAGE FIFO remained empty.
3. C4 default-off claimed the separate noop as worker `job-wa22dc953ad` with claim `3685b40cbaf848f79f37686faf6a164a`.
4. C4 completed the noop with no renewal and exited zero.
5. C5 renewed its original claim again after the C4 noop and while PAGE remained held.
6. Releasing the fixed generated PAGE bytes allowed C5 to finish the import and exit zero.

Independent immutable SQLite replay verified the exact six-row order and raw JSON chain, distinct worker/claim pairs, both C5 heartbeat/expiry advances under the same nonce, and exact 30-second lease envelopes. Both jobs reached Succeeded with zero retries and cleared leases. The final noop and import outputs matched exactly. The generated project advanced from version 1 to 2 with one imported object and exact PAGE attachment. All other project values, unrelated job fields and unaffected table rows were preserved. The FIFO was removed after reap. Database SHA-256 is `8294979cf9f5a02a035d22b0256b7e5545b4ded4747a2f615e8481e30fa43605`.

Actual captured owner session 95185 exited zero in chunk `9509fb`. Separate read-only verification exited zero in chunk `fb0a56`, matched all 16 closed files, and found no matching rows for held group 36786 or the five known PIDs. All three exact child launches, zero exits and stream hashes matched. Terminal SHA-256 is `c1b03ac4018133aed9088eac8e402863029812c5cad85f2416bedc314de5adc4`. The exact source, activation, raw rows and closure receipts are under `.artifacts/experiments/worker-heartbeat-c4-c5-mixed-source-2026-11-11/`.

This qualifies the functional schedule for these two ClaimId-aware packages on the selected macOS arm64 host with a generated observation table. The trigger changes the fixture's write workload. The result leaves legacy compatibility, live rollout, expiry reclaim, native model waits, performance and other hosts open. Renewal remains explicit opt-in.
