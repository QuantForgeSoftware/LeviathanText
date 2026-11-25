# Bulk CSV line text commit authorization

November 11, 2026

The line-text API now binds the existing workspace write guard to its project for the entire import. Every writable row still creates a normal revision in a separate save. The request store refreshes write access before each save and the existing SQLite transaction checks current account key, role, and project membership where required. Bootstrap and local configuration refresh stays outside the transaction. The importer stops immediately on either of the two typed authorization denials. Ordinary per-row errors remain skips, and CLI imports retain their existing caller behavior. [API route](../../src/LeviathanText.Api/Program.cs) [CSV importer](../../src/LeviathanText.Application/LineTextImport.cs)

Access loss before any commit returns HTTP 403 with the existing forbidden response. Access loss after a commit returns HTTP 200 with `stopped: true`, `stopReason: "write_access_lost"`, `stoppedAtRow`, and `unattempted` in addition to `applied`, `skipped`, and `rows`. The stopped row uses one-based logical CSV record numbering with the header at row 1. The denied row is excluded from skipped and unattempted counts. The unattempted count covers subsequent nonblank records, including records that would have been skipped if reached. Row details remain capped at 50. The earlier commits remain in the database. Completed imports retain the existing response and author labels.

The unchanged endpoint returned HTTP 200 and committed all three eligible rows after key rotation at the first save and after membership removal or role downgrade at the second save. The corrected candidate returned HTTP 403 with the exact original stored row after first-save denial, and HTTP 200 with one committed row, one earlier skip, and two unattempted records after second-save denial. The generated tests compared the exact stored JSON and version at the denial boundary and verified no further save attempts. The account, bootstrap and local controls retained their complete responses. Existing tests also verified ordinary skips and L2 revision chaining. [Generated tests](../../tests/LeviathanText.Api.Tests/WorkspaceWriteCommitAuthorizationTests.cs)

The first baseline fixture failed at setup by resolving a scoped service from the root provider. The corrected fixture, with production source still unchanged, recorded three expected failures and three compatibility passes. The repaired source passed eight API and three application tests. [Test receipts and source hashes](../../.artifacts/bulk-line-text-authorization-2026-11-11/)

The integrated backend passed 3,426 tests with 18 intentionally not
executed and zero build warnings or errors. The [project page proof](bulk-line-text-partial-ui-2026-11-11.md)
checks how the partial response is shown without resubmitting records.
