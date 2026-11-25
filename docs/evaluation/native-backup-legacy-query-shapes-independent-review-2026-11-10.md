# Independent legacy backup query-shape review

The bounded NATIVE-VERIFY-03 legacy query-shape repair passes independent source review and **32 focused compiled controls** (24 Infrastructure, eight actual CLI entry-point cases). One review finding was corrected before acceptance. This is not blanket SQLite/schema/native integrity acceptance.

## Baseline evidence independently checked

The eight actual CLI baseline cases in `.artifacts/native-legacy-shapes-2026-11-10-baseline-healthy/receipt.json` each report a successful forced restore that replaced a healthy destination with the malformed source. Independent read-only inspection confirms real schema-7 DDL: minimum `projects(id,name,contract_version,json)` plus an existing selected application table containing only `broken TEXT`. Each retained source hash matches its receipt; each retained destination hash matches the source and differs from the healthy target's recorded pre-restore hash. This confirms the declared failure on all eight non-project application tables. The independent review did not rerun or amend historical source/destination artifacts.

## Source and trust-boundary review

The helper uses fixed table/column identifiers and a parameterized case-insensitive `sqlite_master` object lookup; backup contents do not become executable SQL identifiers. Read-only connections with pooling disabled are preserved. SQLite itself prepares each `SELECT ... LIMIT 0`; no declaration-text parser guesses column identity. No source migration, normalization, repair or data mutation is introduced.

Absent optional application tables remain eligible only for schemas older than 9, where the existing migrator creates them. Projects are always required. Existing views are refused even when their projected columns match, because migration's table semantics do not repair a view. Existing compatible tables may retain extra columns and case-insensitive identifiers.

Schemas 1–8 keep the existing missing-projects-version exception: migration explicitly adds that column. Schema zero does not have this ALTER path for a preexisting projects table and must retain its version column. Current schema 9 still requires all tables and its project version's existing nonnegative-integer value check. The change does not broaden old-schema value validation or attest constraints/indexes, triggers, native graph links, geometry or arbitrary historical binaries.

## Findings and verification status

Initial review identified one current-read shape omission: `LoadJobs` orders by SQLite `rowid`, while named jobs columns alone permit a `WITHOUT ROWID` table. Root added `rowid` to the jobs projection and a permanent negative `WITHOUT ROWID` control before acceptance. The final reviewed source has no remaining actionable finding within this bounded scope.

The new test source covers genuine minimum schemas 0–8, all eight malformed optional application tables, case-insensitive names/extra columns, views, missing rowid and byte-preserving verification. The eight actual `Program.Main` forced-restore controls begin with a real healthy native destination; each verifies unchanged source DB/manifest/cache, destination DB/cache/unrelated cache, no staging residue, and readable preserved project after refusal.

Root completed a fresh Release solution build with zero warnings/errors. Independently executed `dotnet test` commands used `--no-build --no-restore`, an explicit single-class allowlist for each project and all six audited fitting-class exclusions. All fitting/corpus/locked/live environment flags were explicitly zero. Infrastructure `BackupLegacyQueryShapeTests` passes 24/24 and CLI `RestoreLegacyQueryShapeCommandTests` passes 8/8, zero failures/skips. The reviewer parsed the actual TRX counters and all discovered test names; no broad suite, ML utility or fitting operation ran.

The first fresh sandboxed Infrastructure attempt aborted before test execution because VSTest could not bind its local IPC socket (`SocketException13`). Its negative TRX remains under `.artifacts/native-legacy-shapes-independent-2026-11-10/`. Separate permitted IPC executions produced passing receipts under `.artifacts/native-legacy-shapes-independent-2026-11-10-ipc/`; `independent-review.json` binds the source, test and compiled DLL hashes, exact TRX hashes/counters/names, selections and flags. No failed evidence was overwritten.

The reviewer changed no product source or permanent tests. The broader audited engineering gate remains root-owned; these independent controls demonstrate this slice and do not substitute for that gate.
