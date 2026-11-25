# Packaged cross-surface parent-cycle restore proof

November 11, 2026

After the C10 package seal, smoke, and rollback passed, three separate packaged CLI restores exercised the cross-surface parent-cycle fix. Each restore started with a fresh exact copy of one generated destination database and cache. No user installation or database was used. [C10 rollback](tester-package-checkpoint10-rollback-2026-11-11.md) [Pinned source and fixed schedule](../../.artifacts/experiments/tester-package-checkpoint10-cycle-restore-source-2026-11-11/)

The fixture reused the existing C# test's exact generated project builder and normal SQLite store writer. The isolated build against the C10 frozen source passed with zero warnings and errors in tool session 6123, chunk e78e7f. The fixture generator exited 0 in direct chunk 9c4c5d, and its owned group was absent. Read-only queries confirmed both scoped L1 parent edges and one-way history before the packaged calls. [Fixture build and runtime evidence](../../.artifacts/experiments/tester-package-checkpoint10-cycle-restore-work-2026-11-11/fixture-build-closure.json) [Fixture actual exit](../../.artifacts/experiments/tester-package-checkpoint10-cycle-restore-work-2026-11-11/fixture-exit.json)

| Exact packaged command case | Observed result |
| --- | --- |
| C9 with the cross-surface cycle | Exit 0 and exact backup database, native row and cache published |
| C10 with the same cross-surface cycle | Exit 1 with the ancestry-cycle reason and exact original destination database, native row and cache retained |
| C10 with the one-way same-scope history | Exit 0 and exact backup database, native row and cache published |

All source databases, manifests and caches stayed exact, and no restore staging remained. The three-call owner exited 0 in direct chunk 5bf819. Its terminal SHA-256 is `770616f3ad22893390a30b925a9df6b240654aca65cd1a263b241594fce0b2fd`. The detached read-only replay exited 0 in direct chunk a55303, matched exact source and destination evidence, and confirmed all three owned groups absent before and after replay. The closure SHA-256 is `152c1ef563745ddcace5740a44ff7819b9ffc5916391e7ac912a8e4e5fdf7ad6`. [Actual owner exit](../../.artifacts/experiments/tester-package-checkpoint10-cycle-restore-work-2026-11-11/actual-tool-exit.json) [Detached closure](../../.artifacts/experiments/tester-package-checkpoint10-cycle-restore-work-2026-11-11/detached-closure.json) [Detached actual exit](../../.artifacts/experiments/tester-package-checkpoint10-cycle-restore-work-2026-11-11/detached-actual-exit.json)
