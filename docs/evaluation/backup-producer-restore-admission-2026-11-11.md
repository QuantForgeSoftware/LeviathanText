# Backup verifies restore admission before publication

The CLI now runs the existing restore database checks on the staged SQLite snapshot before copying cache files or publishing the backup directory. A refusal leaves the source and prior recovery points available. Native rescue bundles and retained source stores serve separate forensic review purposes.

Two generated CLI baselines returned successful backup after snapshotting a null revision text or exhausted project version. The same CLI then refused both restores. The candidate refused both backups before publication, preserved the exact source database and cache bytes, and removed the staging directory. Valid backup and restore controls still recover exact database bytes. All 113 focused CLI tests passed.

Evidence is retained under `.artifacts/backup-producer-restore-admission-2026-11-11/`.
