# Project deletion commit authorization

Project DELETE now binds its explicit project ID and refreshes current administrator authorization before deletion. For stored accounts, the SQLite write transaction checks the admitted credential, enabled status, and Admin role before deleting the row. Admin membership is unnecessary. The local account-free condition is checked within the same transaction. Bootstrap and deployment configuration are refreshed before the transaction. The existing raw store deletion remains available to its established callers.

Generated TestServer controls changed authorization immediately before forwarding deletion. Account key rotation, account disabling, downgrade from Admin to Reviewer, bootstrap key replacement, and read-only activation all returned HTTP 204 and deleted the project in the baseline. The three healthy Admin, bootstrap, and local controls passed. Candidate refusals returned HTTP 403 and preserved the exact selected project row and version. The decoy project, membership, and invitation were preserved in every case. Healthy deletion still returns HTTP 204 and subsequent deletion returns HTTP 404. Related membership and invitation rows retain the existing no-cascade behavior.

A direct store test exercised the SQLite guard without the API callback. A current Reviewer, a rotated-away key, and an absent expected account key were refused with the exact project row preserved. The current Admin and current key then deleted the project without membership.

All 205 focused API tests passed. Baseline sources and logs are retained under `.artifacts/project-delete-commit-auth-2026-11-10/`. The first baseline build caught a fixture accessor typo, corrected before the recorded run.
