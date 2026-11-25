# Annotation commit authorization

The annotation creation and retraction routes now use the same commit-time write authorization as ordinary revision append. The routes bind the project selected by the existing lookup and return HTTP 403 when access is lost. Account key, current write role, and required membership are checked in the SQLite save transaction. Bootstrap and deployment configuration are refreshed before the save outside that transaction. The route role requirements and attribution rules are unchanged.

Generated TestServer cases changed authorization in a decorator immediately before the save. Baseline annotation creation and retraction each returned HTTP 200 and advanced the project from version 1 to 2 after account key rotation, membership removal, bootstrap key replacement, or activation of deployment read-only mode. Eight baseline cases failed and 20 passed, including the retained revision cases and six healthy annotation controls.

All eight candidate refusal cases returned HTTP 403 with the exact native project serialization and project version unchanged. The six healthy annotation cases recorded their expected creation or retraction in account, bootstrap, and local modes. The candidate passed all 131 focused tests, including revision authorization, API attribution, contract, identity, and estimated-gap regressions.

Baseline sources, generated test source, and run logs are retained in `.artifacts/annotation-commit-auth-2026-11-10/`. The first baseline build caught an incorrect test fixture range type; the corrected fixture is the one used for the recorded baseline and candidate results.
