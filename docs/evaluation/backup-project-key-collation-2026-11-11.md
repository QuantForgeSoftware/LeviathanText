# Backup admission preserves distinct project ID spellings

Native project IDs distinguish case. SQLite admitted both a primary key with
`NOCASE` collation and a separate unique project-ID-only index with that
collation. In a generated in-memory store, the stock upsert changed the JSON
identity to `col-Test` while keeping the SQLite row key `col-test`; the one
row advanced from version 1 to 2. A nonunique search index did not merge the
two spellings.

Backup verification now reads the SQLite index inventory and refuses a
`NOCASE` unique key whose sole key column is project ID. It runs read-only.
Two legacy fixtures previously passed verification with those keys. Both now
refuse with exact backup bytes retained. The compatible nonunique search
index remains allowed; after verification and normal open, both distinct
project IDs can be saved and loaded.

The check covers the two demonstrated unique-key shapes. It does not infer
arbitrary extension expression indexes or every column comparison policy.
The audited backend gate passed **2,988 tests**, 18 intentionally not
executed and zero build warnings/errors.

Evidence: `.artifacts/experiments/backup-project-key-collation-2026-11-11/`
and `.artifacts/engineering-2026-11-11-backup-project-collation-final/`.
