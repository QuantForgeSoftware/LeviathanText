# Native backup admission for a known foreign annotation retraction

November 11, 2026

Ordinary retraction resolves a globally unique annotation and appends the retraction to the annotation's own surface. Active line annotations and annotation CSV consult that local ledger. The former backup verifier checked the retraction's reference kind and required fields but accepted a ledger entry on another surface. An annotation with such a misplaced retraction remained active and appeared as `retracted=false` in CSV.

Backup admission now checks retractions that have no matching annotation on their own surface. A single project-wide claim proves the annotation is on a different stored surface and causes refusal before publication, even if both surfaces carry the same legacy surface ID. Existing local claims take precedence. Globally missing and multiply claimed targets remain eligible for restore and forensic audit. The check leaves the native payload and ledger unchanged. [Restore verifier](../../src/LeviathanText.Infrastructure/LocalStore.cs)

Seven generated CLI controls used real SQLite stores, a checksummed backup manifest, and different source and destination cache files. The unchanged baseline accepted and published the exact incoming SQLite and cache bytes for three misplaced retractions. These covered another surface on the same object, another object, and two stored surface occurrences with the same ID. CSV confirmed the wrong-surface rows had no effect. Active line reads also confirmed this for the two unambiguous surface cases. The four compatibility controls passed, including an actual service-written retraction that remained inactive in line reads and appeared as `retracted=true` in CSV. [Generated tests](../../tests/LeviathanText.Cli.Tests/RestoreForeignRetractionCommandTests.cs) [Baseline receipt](../../.artifacts/native-backup-foreign-retraction-2026-11-11/baseline.trx)

The repaired verifier returned exit 1 in all three conflicting cases and preserved the exact destination SQLite and cache bytes. Each admitted case still published the exact incoming bytes. All seven cases checked exact original backup database, manifest, and cache bytes and the absence of leftover restore staging. The focused candidate passed all 47 tests, including 40 neighboring revision and expansion controls. [Candidate receipt](../../.artifacts/native-backup-foreign-retraction-2026-11-11/candidate.trx)

The first integrated run passed 3,420, with 18 intentionally not
executed. It surfaced one assertion analyzer warning in the unrelated
editorial CSV test; the equivalent assertion was corrected before
the next integrated gate. [Integrated receipts](../../.artifacts/engineering-2026-11-11-retraction-scope/)
