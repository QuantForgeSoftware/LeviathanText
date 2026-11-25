# Backup admission checks writable auxiliary table fields

A generated field can satisfy a SELECT and the existing key-only conflict
check while still rejecting a stock application write. Eight generated legacy
schemas demonstrated this for jobs, users, authentication audit, membership,
runs, presence, invitations and edit sessions. The former verifier admitted
all eight. The other 43 focused cases passed.

The verifier now prepares an INSERT over the known writable application
fields using EXPLAIN on its read-only connection. It does not execute the
statement. The preparation excludes the implicit job rowid and the audit ID
that SQLite supplies. Fields written later by an UPDATE must still be
ordinary writable fields. Missing migratable legacy tables and unrelated
extension columns keep their existing treatment.

All eight malformed schemas now refuse without changing any backup bytes.
The audited combined gate passed **3,017 tests**, 18 intentionally not
executed and zero build warnings or errors. The earlier
[project payload check](backup-project-writable-columns-2026-11-11.md) is
separate.

Evidence: `.artifacts/experiments/backup-aux-writable-columns-2026-11-11/`
and `.artifacts/engineering-2026-11-11-backup-aux-enqueue-locale-final/`.
