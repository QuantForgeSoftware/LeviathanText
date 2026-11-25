# Checkpoint 7 generated annotation and line CSV round trip

The sealed checkpoint 7 CLI created a fresh generated project with two PAGE lines. The fixture added one annotation to each line and seeded a prior B editorial revision. The annotation and line exports preserved the SQLite bytes. The annotation CSV contained both explicit L1 anchors and active flags. The line CSV contained both exact current L1 revision IDs, and its edited copy changed only the two text cells.

A legacy CSV without a revision column advanced only A's L1. Reimporting the exact exported annotation CSV skipped A's superseded anchor and appended one active B annotation with the exact original B anchor and payload. The L2 import of the edited line CSV skipped A's stale source ID and appended only B's multiline and quoted text. The new B revision points to its prior editorial revision. Neither return changed a diplomatic pointer.

Independent immutable SQLite replay matched the exact native graph deltas and store versions 2, 4, 5, 6, 7 and 8. The final database passed integrity verification. The original PAGE attachment, PNG checksum and exact exported and edited CSV bytes matched retained evidence. No retraction or extra revision was recorded.

The nine exact CLI children exited zero and were reaped. Row-level skips were reported explicitly in both returning imports. The captured owner tool session 14962 exited zero in chunk `1ec318`. Separate read-only verification exited zero in chunk `296509`, matched all nine launch arguments and stream hashes and all 52 closed output files, and found no matching process rows for the held group or its 11 known PIDs. Terminal SHA-256 is `4c279b4402154fb3bf8c1c9e84e272c8b4868df8aa52dad52b4954fa5eca0ab3`.

The run and replay matched the exact checkpoint 7 archive, manifest, seal and external smoke pins. The earlier packaged smoke recorded actual session 82001, exit zero and chunk `32d870`. Evidence is retained under `.artifacts/experiments/csv-c7-roundtrip-source-2026-11-11/`. This was a generated local CLI rehearsal. No package edit, model, retraction API, user store or external service was involved.
