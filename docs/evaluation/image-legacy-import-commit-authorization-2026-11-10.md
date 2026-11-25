# Image and legacy import commit authorization

The ordinary image and legacy OCR host-file routes now bind their selected project to the Admin write guard. For stored accounts, the SQLite save checks the admitted key, enabled status, and current Admin role. The request refreshes bootstrap credentials and deployment policy before persistence outside the transaction. Existing local and authorized responses are preserved.

Generated TestServer controls used a local PNG and minimal ALTO. Authorization changed after the files were read and before the sole project save. Key rotation, account disabling, downgrade to Reviewer, bootstrap replacement, and read-only activation produced ten baseline HTTP 200 responses and advanced version 1 to 2. The six healthy baseline controls passed.

All ten candidate refusals returned HTTP 403 and preserved the exact SQLite project row and version. The generated source files were byte-identical. All six healthy local, bootstrap, and Admin controls retained HTTP 200 and the existing image capture or legacy ALTO data. Relative paths returned HTTP 400 and missing images returned HTTP 404 without changing the project row. The actual fixture used no network, cache, model, or provider. PDF and IIIF were outside this slice.

All 256 focused tests passed. Baseline and candidate logs and source patches are under `.artifacts/image-legacy-commit-auth-2026-11-10/`.
