# Native backup admission for a known cross-surface parent cycle

November 11, 2026

The prior verifier checked parent scope and layer using a local lookup first and a project-wide lookup on a local miss. Its cycle walk stayed within each surface. A pair of revisions with the same scope and layer could point at each other across surfaces, pass both parent checks, and evade the cycle walk.

Backup and restore retain the existing local cycle and scope checks. When a uniquely resolved foreign parent exists, the verifier also runs the same linear cycle walk against project-wide revision claims. The walk stops at a missing or multiply claimed ID. This detects a completely known loop without changing the admission of an acyclic foreign parent or unresolved or ambiguous history. Surface IDs and native history remain exact. [Restore verifier](../../src/LeviathanText.Infrastructure/LocalStore.cs)

Two generated forced-restore cases put opposite parent edges on separate surfaces, including a case with duplicate stored surface IDs. The unchanged verifier returned exit 0 and published the exact incoming database and cache in both cases. The other nine baseline cases passed. The repaired verifier returned exit 1 and preserved the exact destination database and cache in both conflicts. Every case checked the original backup database, manifest and cache bytes and staging cleanup. The candidate passed all 78 focused tests with isolated build outputs and cached offline restore. [Generated controls](../../tests/LeviathanText.Cli.Tests/RestoreForeignParentCommandTests.cs) [Baseline and candidate receipts](../../.artifacts/native-backup-cross-surface-cycle-2026-11-11/)
