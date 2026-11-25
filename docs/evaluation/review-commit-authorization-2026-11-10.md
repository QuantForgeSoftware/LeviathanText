# Review commit authorization

The line review route now binds the selected project to the existing authorized request store. Both review decisions and corrections require the current account to be a Reviewer or Admin at the fresh policy check and inside the SQLite save transaction. The transaction continues to check the admitted credential hash, enabled account, and applicable project membership. The review role requirement applies only to this route. Local mode remains available with no configured bootstrap credential or accounts, and bootstrap authorization is refreshed immediately before the save through live configuration. Configuration is outside the SQLite transaction.

Generated TestServer cases intercepted the single project save. They exercised accept and correct with Reviewer-to-Annotator downgrade, account key rotation, membership removal, bootstrap replacement, and deployment read-only activation immediately before the save. All ten baseline requests returned HTTP 200 and advanced project version 1 to 2. The remaining 36 baseline controls passed. The candidate returned HTTP 403 in all ten refusal cases, preserving the exact serialized native project and version. Accept and correct both succeeded for unchanged Reviewer, Admin, bootstrap, and local authorization.

A separate store test exercised the SQL role predicate without an API callback. The downgraded account was refused when a reviewer was required and retained the same project bytes and version. An ordinary authorized write then succeeded with the same account, key and membership.

All 235 focused API tests passed. Baseline sources and run logs are retained in `.artifacts/review-commit-auth-2026-11-10/`.
