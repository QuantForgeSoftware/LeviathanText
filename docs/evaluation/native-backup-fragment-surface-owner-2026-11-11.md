# Native backup admission for foreign fragment surfaces

November 11, 2026

Ordinary fragment creation requires the named surfaces to belong to the containing object. The previous backup verifier checked the reference type but accepted a fragment whose surface was uniquely owned by another object. Backup and restore now refuse a surface reference when the containing object has no local claim and exactly one surface occurrence exists elsewhere in the project. Object IDs can repeat in legacy data, so the check uses the containing occurrence and its actual surfaces. Local claims, unresolved or multiply claimed references, and empty historical surface lists retain existing behavior. [Restore verifier](../../src/LeviathanText.Infrastructure/LocalStore.cs)

Generated forced-restore controls used distinct SQLite databases, exact manifests, and different cache files. Both invalid cases returned exit 0 and published the exact incoming DB and cache under the unchanged verifier. One case reused the object ID across the two occurrences. The other five cases passed, including a fragment created by the ordinary application writer. The repaired verifier returned exit 1 in both invalid cases and retained the exact original destination DB and cache. All cases also verified original source DB, manifest, and cache bytes and staging cleanup.

All 48 focused tests passed, including the existing foreign annotation, retraction, frame and region cases. [Generated controls](../../tests/LeviathanText.Cli.Tests/RestoreForeignFragmentSurfaceCommandTests.cs) [Baseline and candidate receipts](../../.artifacts/native-backup-fragment-surface-owner-2026-11-11/)
