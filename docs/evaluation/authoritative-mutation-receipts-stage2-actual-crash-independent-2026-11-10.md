# Independent review of the Stage 2 process-death proof

The generated process-death proof passed read-only verification. The root tool exit receipt records exit zero and binds terminal SHA256 `7b34b3a2a5d9c03e27e90c3ec59dd03fbba3eeb66a0466b29da7f441118bae3d`. All 14 closed file hashes and 12 registration pins matched. The three child receipts bind their exact streams and record reaps and group absence. Seed and verify exited zero. Hold exited with signal 9 at the recorded barrier after the reservation commit and before primary publication. Hold stdout and all three stderr streams were empty.

Independent read-only SQLite queries confirmed the primary database was byte-identical to its pre-run copy. The project remained at version 1 with zero revisions and receipts. The independently retained ledger went from zero to one reservation, with the exact generated workspace, account, operation ID and independently recomputed fingerprint. The verification stream recorded a matching reservation, unknown lookup and an `OutcomeUnknown` repeated append. No database or stream changed during review.

The result applies when the external reservation ledger survives the primary failure. It intentionally leaves this operation blocked without proof of a primary commit. The separate both-store rollback control remains a limitation. Restoring or losing both databases can erase the reservation, and the installation ID does not establish rollback continuity.

The independent receipt is `.artifacts/experiments/receipt-continuity-stage2-2026-11-10/independent-actual-crash-review-v1.json`, SHA256 `99c379757b3eb10fc36a1f0a84e7757bd756c93339c97ae846aff98a0b3a68a5`. The review launched no proof processes.
