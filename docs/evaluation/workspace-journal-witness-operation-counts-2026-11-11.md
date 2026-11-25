# Generated journal witness operation counts

The current journal store was compiled to standalone CommonJS and exercised
against an in-memory Storage interface that counted reads, enumeration, and
writes. Five valid owned linear histories (0, 16, 64, 256, 511 records) each ran
with zero or 128 unrelated keys. Each pair started with identical raw bytes
and wrote the same Unicode draft and deterministic record ID. The compared
preparations were legacy store save and the editor's witnessed sequence:
precheck, witnessed save, postcheck. Mount was counted separately.

All ten pairs preserved every prior key and exact raw string and made one
byte-identical append. At 511 owned records and 128 unrelated keys, legacy
preparation called `key()` 3,836 times and `getItem()` 3,070 times. Witnessed
preparation called them 6,394 and 5,116 times. The first mount observations
had identical operation counts. The occupancy indicator reads the size of the
witness inventory already in memory, and adds no storage calls.

This is a deterministic operation count, not browser latency, memory,
responsiveness, or an adoption result. The exact checks fence observed raw
changes, and neither comparison provides atomic cross-tab storage. No browser
was started and no earlier failed performance study was rerun. A future
source candidate may reuse validated lineage only after byte-identical
inventory matches, retaining the same observations and failure precedence.

Evidence: `.artifacts/experiments/editor-journal-witness-operation-counts-2026-11-11/`.
The store source SHA-256 is
`3fa61e0ad7070b4e2db755dd86e9b2b5181020cc8a22fbef76e850d30a04812f`;
the result digest is
`be8eaf0635b06ee102df517a01cc9c9b329e7a88c299bde463710e126744470c`.
