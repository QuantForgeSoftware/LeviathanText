# Required annotation CSV kind validation

November 11, 2026

Annotation CSV import now requires one defined kind. It rejects comma-separated combinations and undefined numeric values before saving. Case-insensitive names, defined numeric values, and ordinary row continuation remain supported. Optional extent and order-basis parsing are unchanged. [Importer](../../src/LeviathanText.Application/AnnotationCsvImport.cs)

In generated CLI SQLite tests, the unchanged importer interpreted the quoted cell `"Unclear,Illegible"` as `Lost` and saved it with `GapExtent.Unknown`. A file containing only that row advanced the database version once. The mixed file saved that unintended annotation as well as its two valid siblings. An undefined value of 99 was caught during serialization with no commit and an indirect error.

The candidate skips the invalid rows with the existing unknown-kind reason. A rejected-only file preserves the exact SQLite bytes and version. The mixed file applies exactly the valid case-insensitive name and numeric kind and skips both invalid rows. All cases preserve the CSV source. Three generated CLI tests and seven existing application tests passed. [Generated controls](../../tests/LeviathanText.Cli.Tests/ImportAnnotationKindCommandTests.cs) [Baseline and candidate receipts](../../.artifacts/cli-annotation-csv-kind-2026-11-11/)
