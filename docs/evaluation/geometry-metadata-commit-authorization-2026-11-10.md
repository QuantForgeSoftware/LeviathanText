# Geometry and orientation commit authorization

The ordinary line geometry, line orientation, and region orientation PUT routes now use the existing workspace write guard. It refreshes deployment and credential policy before saving and checks an account's admitted key, enabled write role, and required project membership inside the SQLite transaction. Bootstrap authorization is refreshed outside the transaction. The routes retain their ordinary Annotator, Reviewer, and Admin roles, request shapes, and geometry or orientation validation. Capture-bound routes keep their existing guard.

The generated TestServer decorator intercepted each route immediately before its project save and changed the account role from Annotator to Reader, rotated the account key, removed membership, replaced the bootstrap key, or enabled read-only mode. All 15 baseline stale writes returned HTTP 200 and advanced project version 1 to 2. The other 56 baseline controls passed.

The candidate refused all 15 stale requests with HTTP 403 and retained the exact native project and version. Read-only SQLite inspection also confirmed the stored project name, contract version, JSON, and integer version remained identical. This comparison permits the separate account and audit records to reflect the generated authorization changes. All nine unchanged account, bootstrap, and local controls wrote the requested geometry or orientation and one corresponding native history entry.

All 158 focused tests passed, including API contract, attribution, indirect identity, and capture geometry controls. Baseline source, generated test source, and receipts are under `.artifacts/geometry-metadata-commit-auth-2026-11-10/`.
