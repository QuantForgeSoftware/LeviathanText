# Append-revision commit authorization

The ordinary append-revision endpoint now binds its selected project to the existing authorized request store before either direct append or merge append. The request store runs the shared live write-policy check immediately before each save attempt. For an account, the SQLite save transaction also checks the original credential hash, current enabled write role, and project membership when required. In local mode, the transaction checks that no account has appeared. The bootstrap key and deployment policy are live configuration checks immediately before the save. SQLite does not synchronize configuration changes with its transaction.

A generated TestServer decorator changed authorization immediately before forwarding the project save. On the baseline, all eight refusal cases returned HTTP 200 and moved project version 1 to 2. The cases crossed direct and merge append with account key rotation, membership removal, bootstrap key replacement, and read-only configuration. Six unchanged account, bootstrap, and local controls passed.

The candidate returned HTTP 403 in all eight refusal cases and preserved the exact serialized native project and project version. The six unchanged controls still saved. The focused candidate run passed 132 tests, including the 14 new cases, API attribution, and capture-named regressions. No full engineering gate was run for this slice. The first sandboxed baseline attempt could not open the test runner's loopback channel. The retained loopback rerun contains the actual baseline results.

Baseline sources and run logs are retained under `.artifacts/append-revision-commit-auth-2026-11-11/`.
