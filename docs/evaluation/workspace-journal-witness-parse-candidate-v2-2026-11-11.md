# Exact journal witness parse candidate v2

The separately frozen source candidate lives under `.artifacts/experiments/editor-journal-witness-parse-candidate-2026-11-11-v2/` with source freeze SHA-256 `e82f356f35640e5702a8cd3f5332b3ae77dca88abaad7a0d95c805f1cddcb724`. The first candidate is preserved.

A generated structural handle returned the current tip ID when checked and an older ID when the append selected its parent. The first candidate accepted the append and advanced its witness even though the retained history branched. The baseline returned `recovery-not-unique-current` and retained the bytes. V2 requires the newly parsed record to name the witnessed tip as parent before reusing the lineage proof. A mismatch uses the baseline lineage resolver on the captured inventory. The reproduced v2 result matches the baseline refusal and yields no advanced witness.

Ten stable and twelve refusal/race controls passed in Node. Ordered storage operations and exact retained bytes matched in all controls. The stable 511-record, 128-unrelated-key case still makes 1,023 baseline JSON parses and one candidate parse during dispatch preparation. No browser or timing workload ran. The separately registered timing packet still references the first candidate and would require a new source binding and review before applying it to v2.

Independent source review rechecked all 19 frozen files and found the
four baseline TypeScript modules byte-identical to current main. The
new mounted editor behavior sits outside the isolated store operation
fixture. The corrected candidate has a separate source-only timing
binding (`989ef4034c422a4fe3944fc79f23646c2f0a0b3e59ff1e6b755fcc0e263b5491`),
but the earlier executable packet still targets the first candidate.
A live independent quiet observation and qualified owner cleanup remain
required. The candidate is not adopted.
