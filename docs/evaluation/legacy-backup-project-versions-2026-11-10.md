# Verify persisted project versions before backup restore

The previous verifier checked persisted version values only for current stores. Four checksum-valid generated legacy backups with negative, real, text or blob versions replaced healthy target databases and their listed cache file in an actual CLI command path. Two additional generated columns passed preflight even though they could not support normal writes. The pre-fix receipts are retained.

Restore preflight now checks the existing version column in every supported schema. A present column must be stored, and every value must be a nonnegative SQLite integer. Zero is still eligible for the existing normal-open repair. Genuine schemas 1–8 that omit the column remain admissible because migration adds it. Case-insensitive column names, valid positive versions and exact backup bytes are preserved.

All 12 CLI and 30 infrastructure focused controls passed. In the four formerly destructive cases, the command now refuses with exact source DB, manifest, source image, target DB and target image hashes unchanged. Tests also preserve positive/zero migration behavior and require read-only verification of generated columns. Receipts are under `.artifacts/experiments/backup-project-version-2026-11-10/`. This does not attest other columns, uniqueness, triggers or arbitrary older binaries.
