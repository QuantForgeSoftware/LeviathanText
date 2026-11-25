# Annotation CSV admission for exported anchor and retraction evidence

November 11, 2026

Annotation export includes each row's original revision and whether the annotation was retracted. Import now uses a present `anchored_revision` column as an exact current-L1 precondition through the ordinary annotation writer. A present `retracted` column must contain a Boolean, and a row marked true is skipped. Blank or malformed cells in those columns are reported and skipped. Hand-authored files without the columns retain ordinary current-L1 binding. A valid current active row still appends a new annotation when explicitly imported. It receives a fresh ID and leaves the existing annotation and ledger intact. [Importer](../../src/LeviathanText.Application/AnnotationCsvImport.cs)

Generated SQLite controls created an ordinary annotation, then either superseded its reading or retracted it before actual CLI export and re-import. The unchanged importer appended a new annotation on the new reading in the stale case and an active annotation on the still-current reading in the retracted case. Six additional malformed evidence cases also committed. The valid current active export continued to apply.

The repaired importer skips all eight conflicting or malformed rows, preserving the exact generated SQLite file, stored native JSON, and version. Both export-to-import conflict cases also preserve the original records and exact exported CSV bytes. The valid current active row and hand-authored cases still apply. All 32 generated CLI tests and eight neighboring application tests passed. [Generated controls](../../tests/LeviathanText.Cli.Tests/ImportAnnotationKindCommandTests.cs) [Baseline and candidate receipts](../../.artifacts/cli-annotation-csv-export-evidence-2026-11-11/)
