# Native backup admission for a known foreign abbreviation expansion

November 11, 2026

Ordinary abbreviation writes and bounded TEI imports link an expansion within the same line scope. The previous backup verifier checked locally resolved expansion scope and range. It accepted a complete nonempty abbreviation link whose target was found only on another surface, even when the unique editorial revision belonged to a different actual line.

Backup and restore now refuse the proven conflict when the anchor resolves uniquely on the annotation's surface, the anchor and the foreign L2 revision each have a unique line on their own surface, and the line scopes differ. The lookup compares surface occurrences, including when two occurrences share a legacy ID. Local behavior, empty or incomplete expansions, sparse line inventories, unresolved or ambiguous references, and same-scope history retain their existing behavior. [Restore verifier](../../src/LeviathanText.Infrastructure/LocalStore.cs)

In two generated forced restores, the unchanged verifier returned exit 0 and replaced the destination SQLite and cache with the exact incoming bytes. The fixture used matching expansion text and a valid scalar range. One case reused the surface ID across objects. The other 16 baseline controls passed. The repaired verifier returned exit 1 in the conflicting cases and preserved exact destination bytes. Every case checked the original backup database, manifest and cache hashes and staging cleanup. All 74 focused restore tests passed. [Generated controls](../../tests/LeviathanText.Cli.Tests/RestoreExpansionScalarRangeCommandTests.cs) [Baseline and candidate receipts](../../.artifacts/native-backup-foreign-expansion-scope-2026-11-11/)
