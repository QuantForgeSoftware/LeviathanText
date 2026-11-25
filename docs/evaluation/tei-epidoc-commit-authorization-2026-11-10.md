# TEI and EpiDoc import commit authorization

The explicit TEI and EpiDoc host-file routes now bind the selected project to the existing Admin write guard. For stored accounts, the project save transaction checks the admitted key, enabled account, and current Admin role. Bootstrap and deployment configuration are refreshed before the save outside SQLite. Valid local, bootstrap, and Admin requests retain their responses and native data. The guard covers native publication. Local file reads and decode happen before persistence.

The generated fixture used local XML and PNG files, plus a graphic URL in the XML as provenance. Neither import fetches that URL. The TestServer decorator changed authorization just before the sole save. Across both routes, key rotation, account disabling, downgrade to Reviewer, bootstrap replacement, and read-only activation produced ten baseline HTTP 200 responses and advanced version 1 to 2. The six baseline positive controls passed.

All ten candidate stale requests returned HTTP 403 and preserved the exact selected SQLite project row, native JSON, and version. The generated source XML and PNG were byte-identical. The six candidate positive controls retained native source attachments, local image location, graphic provenance, and imported line content. The three TEI positive cases then requested duplicate skipping with an absent image. Each returned the original object and surface with `skipped: true`, did not reach the save decorator, and retained the exact project row and source files.

All 247 focused tests passed. Baseline and candidate logs and source patches are retained under `.artifacts/tei-epidoc-commit-auth-2026-11-10/`.
