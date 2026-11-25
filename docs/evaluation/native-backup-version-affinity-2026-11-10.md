# Stored version affinity in backup admission

Backup verification now checks the declared SQLite affinity of a present project version column before scanning its values. TEXT and REAL affinity are refused even when the projects table is empty. The rule preserves INTEGER, NUMERIC and BLOB affinity, including an undeclared type, and still permits a genuinely absent legacy version column for the existing migration. The existing generated-column, stored value and exhaustion checks continue to apply.

Six generated `restore --force` baseline cases replaced the destination database and matching cache entry. Two normal saves then reported versions 1 and 2 while SQLite stored the value as TEXT or REAL. The candidate refused all six and preserved the source database, source manifest and cache, destination database and cache, and unrelated destination file byte for byte.

Eight compatibility cases restored the source database byte for byte and stored integers after the first two saves. They included INTEGER, NUMERIC, BLOB, no declared type, absent schema-7 version, and declarations where SQLite's rule order matters. `FLOATING POINT` and `INT TEXT` matched INTEGER first, `BLOB REAL` matched BLOB first, and the refused `CLOB BLOB` matched TEXT first. The focused Release suites passed 47 CLI and 50 Infrastructure tests.

Baseline source, logs and pins are in `.artifacts/native-backup-version-affinity-2026-11-10/`.
