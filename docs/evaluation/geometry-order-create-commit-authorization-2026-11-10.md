# Line creation and ordering commit authorization

Ordinary line creation, surface reading order, and region line order now use the existing workspace write guard. The guard refreshes live policy before save and checks the admitted account key, enabled write role, and required membership inside the SQLite transaction. Bootstrap credentials and deployment configuration are checked outside that transaction. Line creation retains its HTTP 201 and Location header, both ordering routes retain HTTP 200, and the existing geometry and expected-order checks still apply.

Generated TestServer controls rotated the account key, removed project membership, or downgraded the account from Annotator to Reader immediately before each route's sole project save. The nine baseline requests returned success and advanced the project from version 1 to 2. The other 104 baseline controls passed. All nine candidate refusal cases returned HTTP 403 and preserved the raw SQLite project row, serialized native project, and version exactly. Nine unchanged account, bootstrap, and local controls produced the expected created line or reordered sequence and the matching history record.

All 200 focused tests passed. Baseline source, generated tests, and run logs are under `.artifacts/geometry-order-create-commit-auth-2026-11-10/`.
