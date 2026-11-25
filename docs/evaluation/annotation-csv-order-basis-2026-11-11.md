# Optional annotation CSV order-basis validation

November 11, 2026

Annotation CSV import now skips a row with a nonblank order basis that is unrecognized, compound, or an undefined numeric value. Missing, empty, and whitespace-only cells preserve the existing default. With a sequence index, the writer still defaults an absent basis to `Explicit`. Defined case-insensitive names and numeric values remain supported. [Importer](../../src/LeviathanText.Application/AnnotationCsvImport.cs)

The unchanged CLI applied a correction-sequence annotation with `Explicit` basis for both an invalid name and the quoted compound `"Unknown,Explicit"`. The invalid name became null before the normal writer supplied the default. The compound parsed directly to the defined `Explicit` value. Undefined numeric 99 reached serialization and was skipped without a commit. Seven valid compatibility cases passed the baseline.

The repaired CLI skips all three invalid rows with an order-basis reason and exact generated SQLite bytes and version preserved. Valid cases persist the expected basis, sequence ID and index. The source CSV remained exact. All 13 generated CLI tests, including the adjacent kind controls, and seven application tests passed. [Generated controls](../../tests/LeviathanText.Cli.Tests/ImportAnnotationKindCommandTests.cs) [Test receipts](../../.artifacts/cli-annotation-csv-order-basis-2026-11-11/)
