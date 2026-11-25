# Optional annotation CSV gap-extent validation

November 11, 2026

Annotation CSV import now skips rows with a nonblank gap extent that is unrecognized, compound, or an undefined numeric value. Missing, empty, and whitespace-only cells preserve the ordinary writer's `Unknown` default for a lost span. Defined case-insensitive names and numeric values continue through ordinary writer validation. The parser shares the same single-defined-enum check with annotation kind and order basis. [Importer](../../src/LeviathanText.Application/AnnotationCsvImport.cs)

The unchanged CLI applied a `Lost` annotation with `GapExtent.Unknown` for both an invalid name and the quoted compound `"Known,Unknown"`. The invalid name fell through to the normal default, while the compound parsed directly as `Unknown`. Undefined numeric 99 was skipped during serialization without a commit. The other seven generated cases passed.

The repaired CLI skips all three invalid cells with a gap-extent reason and preserves the exact generated SQLite bytes and version. Valid controls persisted the expected extent, and the input CSV remained exact. All 23 generated CLI tests and seven application tests passed, including the prior kind and order-basis controls. [Generated controls](../../tests/LeviathanText.Cli.Tests/ImportAnnotationKindCommandTests.cs) [Test receipts](../../.artifacts/cli-annotation-csv-gap-extent-2026-11-11/)
