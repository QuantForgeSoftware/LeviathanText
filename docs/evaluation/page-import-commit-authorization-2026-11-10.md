# PAGE import commit authorization

The ordinary PAGE host-file import now binds its explicit project to an Admin-only workspace write guard. The guard refreshes the current account or bootstrap credential and live deployment policy before persistence. For a stored account, the admitted key, enabled status, and Admin role are checked inside the same SQLite transaction as the project save. Bootstrap and deployment configuration are outside that transaction. Local mode remains available while the store has no accounts.

Generated TestServer cases read one local PAGE XML file with one line and declared dimensions, then changed authorization immediately before forwarding the project save. Key rotation, account disable, downgrade from Admin to Reviewer, bootstrap replacement, and read-only activation all returned HTTP 200 and advanced version 1 to 2 in the baseline. Three existing healthy controls passed.

The candidate returned HTTP 403 in all five cases and preserved the exact native SQLite project row, including version. The XML was byte-identical in every case. Current Admin, bootstrap, and local controls preserved HTTP 200, the object and surface IDs, the line count, and the embedded source. A direct SQLite test refused a current Reviewer for an Admin save and then allowed the same credential to save under the ordinary write policy.

All 226 focused tests passed, including API filesystem authorization, role, and contract regressions. The native save guard does not undo local source reads or image-path probes that occur before persistence. The generated fixture used no image file, network, model, or provider. Other import routes were outside this slice. Baseline sources and run logs are retained under `.artifacts/page-import-commit-auth-2026-11-10/`.
