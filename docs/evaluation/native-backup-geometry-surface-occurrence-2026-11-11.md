# Native backup geometry ownership with duplicate surface IDs

November 11, 2026

Backup admission now identifies the owner of a uniquely claimed region or frame by its stored surface occurrence. Legacy surface IDs can repeat, so comparing those strings could equate different surfaces and allow a line or region to point at foreign geometry. The verifier uses an in-memory traversal ordinal for this comparison. Local ownership, unresolved references, and multiply claimed references retain existing admission behavior. Persisted IDs and source bytes are preserved. [Restore verifier](../../src/LeviathanText.Infrastructure/LocalStore.cs)

Nine generated forced-restore cases extend the frame and region controls. With the verifier unchanged, three invalid cases returned exit 0 and published the exact backup DB and cache bytes. They cover a line frame, a region frame, and a line's region across objects where the stored surface IDs match. The other 21 frame and region cases passed, including local, unresolved, and multiply claimed references on duplicate-ID surfaces. [Frame controls](../../tests/LeviathanText.Cli.Tests/RestoreForeignFrameCommandTests.cs) [Region controls](../../tests/LeviathanText.Cli.Tests/RestoreForeignRegionCommandTests.cs)

The repaired verifier returned exit 1 and kept the exact original destination DB and cache for all three invalid cases. Admitted cases still published the exact incoming bytes. Every case checked the original backup DB, manifest, cache and destination staging cleanup. All 38 focused geometry, parent and retraction restore tests passed. [Baseline and candidate receipts](../../.artifacts/native-backup-geometry-occurrence-2026-11-11/)
