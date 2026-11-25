# Backup admission for application table triggers

Backup preflight now refuses a persisted trigger attached to any of the nine application tables. It checks the attached table name case-insensitively in the SQLite catalog while the backup is open read-only. Current migrations and available repository history contain no stock trigger. A self-contained trigger on an extension table remains eligible.

Ten generated CLI `restore --force` cases replaced both the destination database and matching cache entry on the baseline. The current project table and a genuine schema-7 mixed-case project table also showed a later write effect. A normal versioned save returned version 2 and retained the submitted name in native JSON, while the trigger changed the listed name to a fixed generated marker. The other eight baseline cases establish that triggers on the remaining application tables were admitted. The unrelated extension control passed before and after.

The candidate passed all 11 controls within the 33-test focused Release CLI suite. Every application-trigger refusal preserved the exact source database, source manifest and cache, destination database and cache, and unrelated destination image. The extension control preserved the database with its trigger byte for byte. The first baseline fixture reused a pooled seed connection to the replaced destination, which obscured the two later-save observations. The fixture now clears its own seed pool before restore, and the corrected baseline and candidate use identical test source.

The check classifies persisted triggers by attached table. Cross-table extension dependencies and broader schema semantics remain outside this slice. Baseline source, logs and pins are in `.artifacts/native-backup-app-triggers-2026-11-10/`.
