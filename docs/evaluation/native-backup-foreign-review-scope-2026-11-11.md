# Native backup admission for foreign review revisions

November 11, 2026

Ordinary review binds the selected line's current local diplomatic revision. A correction creates a new L1 revision scoped to that same line on that surface. The former verifier checked review scope only when the revision was present on the review's own surface. It accepted a reviewed or corrected ID found uniquely on another surface even when the revision belonged to a different line. [Review service](../../src/LeviathanText.Application/ReviewService.cs)

Backup and restore now use the existing project-wide revision lookup for a review reference only when its local lookup is empty. They refuse a single claim with a different line scope. Local claims retain precedence. Unresolved and multiply claimed references, historical L2, same-scope foreign tokens, and existing outcome rules retain their prior admission behavior. The change does not rewrite stored history. [Restore verifier](../../src/LeviathanText.Infrastructure/LocalStore.cs)

In two generated forced restores, the unchanged verifier accepted a reviewed or corrected ID on another object's surface and published the exact incoming SQLite and cache bytes. The other 13 cases passed. The repaired verifier refused both conflicting backups and preserved the exact destination database and cache. All cases verified original backup DB, manifest, and cache hashes and staging cleanup. The candidate passed 46 focused tests covering review, parent, current revision, and scalar range controls. [Generated tests](../../tests/LeviathanText.Cli.Tests/RestoreReviewRevisionScopeCommandTests.cs) [Test receipts](../../.artifacts/native-backup-foreign-review-2026-11-11/)
