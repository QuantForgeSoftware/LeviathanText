# Native backup admission for abbreviation expansion scope

November 11, 2026

Ordinary abbreviation annotation writes link an L2 expansion of the same line. Bounded TEI import also constructs the diplomatic and editorial revisions in the same segment scope. The former backup verifier accepted an abbreviation with a uniquely resolved local expansion in another line's scope when the scalar range fit the target. The generated example used exact expansion text and an in-range scalar slice, so scope was the only conflict.

Backup and restore now refuse an abbreviation whose fully specified expansion link and anchor both resolve uniquely on the annotation's own surface and whose scopes differ. Existing scalar checks remain. Same-scope empty expansions, incomplete links, missing and ambiguous local claims, and other annotation kinds retain existing behavior. The check leaves layer and project-wide binding policy unchanged. [Restore verifier](../../src/LeviathanText.Infrastructure/LocalStore.cs)

The unchanged forced restore returned exit 0 and published the exact incoming DB and cache in the new conflicting case. The other nine controls passed. The candidate returned exit 1 and preserved the exact destination DB and cache in the conflicting case. All cases checked original backup DB, manifest, and cache hashes and staging cleanup. The candidate passed 49 focused expansion, review, and revision-reference tests. [Generated tests](../../tests/LeviathanText.Cli.Tests/RestoreExpansionScalarRangeCommandTests.cs) [Baseline and candidate receipts](../../.artifacts/native-backup-expansion-scope-2026-11-11/)
