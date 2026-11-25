# Split, merge, delete, and restore commit authorization

The four ordinary structural geometry routes now use the existing workspace write guard. It refreshes live policy before saving and checks the admitted account key, enabled write role, and required membership inside the SQLite transaction. Bootstrap and deployment configuration are refreshed outside the transaction. The route roles, successful HTTP 200 or 204 responses, and geometry, identity, history, and evidence rules are preserved.

Generated TestServer controls intercepted each route immediately before its one project save and rotated the account key, removed membership, or downgraded the account from Annotator to Reader. All 12 baseline stale requests returned success and advanced project version 1 to 2. The other 83 baseline controls passed.

All 12 candidate refusals returned HTTP 403. Exact serialized native JSON, project version, and the raw SQLite project row were preserved. Unchanged account, bootstrap, and local controls produced the expected split, merge, deletion, or restore and corresponding history entry.

All 182 focused tests passed. Ordinary line creation and the two ordinary ordering routes remain outside this slice. Capture-bound geometry already uses the authorized save guard. Baseline sources, generated tests, and run logs are retained under `.artifacts/geometry-destructive-commit-auth-2026-11-10/`.
