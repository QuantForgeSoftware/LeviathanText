# Line CSV source-revision precondition

November 11, 2026

Line-text CSV import now uses a present `revision_id` column as a precondition on the line's current diplomatic state for both L1 and L2 writes. An explicit ID must resolve to the exact current L1 through the ordinary transcription service. A blank cell requires no current pointer and no retained L1 history for that line on its surface. A missing or malformed cell skips the row. A duplicate `revision_id` header refuses the file before processing any row. Hand-authored files without the column retain their current behavior.

The precondition checks the same project snapshot used to prepare the save. Existing optimistic version and API write authorization checks still apply. L2 keeps its own editorial parent chain and does not change the diplomatic pointer. [Importer](../../src/LeviathanText.Application/LineTextImport.cs) [Transcription service](../../src/LeviathanText.Application/TranscriptionService.cs)

Generated tests used the actual CLI to export a SQLite project, edit the spreadsheet text, then import it. The unchanged importer wrote one revision in each of ten conflicting cases. These included stale explicit IDs and stale blank claims for both requested layers, blank output from missing or inconsistent current bindings, and duplicate, missing, wrong-kind and malformed column evidence. Six compatibility controls passed.

The repaired importer preserved the exact SQLite file, native JSON and version in all ten rejected cases. The admitted cases verified the appended text, its layer and parent, and the exact resulting diplomatic pointer. The CSV input remained exact. All 27 focused CLI, eight application and eight API tests passed, including the existing partial-commit authorization and L2 chaining controls. [Generated tests](../../tests/LeviathanText.Cli.Tests/ImportLineTextSourceRevisionCommandTests.cs) [Baseline and candidate receipts](../../.artifacts/cli-line-csv-source-revision-2026-11-11/)
