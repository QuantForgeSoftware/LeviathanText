# CLI line-text import layer validation

November 11, 2026

The CLI now validates an explicitly supplied `--layer VALUE` before opening the store. It rejects a missing value, an unrecognized or undefined value, duplicate options, comma-separated combinations, and the unsupported inline `--layer=VALUE` spelling. An absent option still defaults to L1 diplomatic. The CLI retains case-insensitive named values, defined numeric values, and the existing author and revision behavior. [CLI implementation](../../src/LeviathanText.Cli/Program.cs)

The unchanged CLI wrote one generated revision each for trailing `--layer` and inline `--layer=L2Editorial` (both L1), two conflicting layer options (first wins), and a compound enumeration value (L2). An undefined numeric value (99) returned exit 0 after serialization rejected the row, leaving the version and revision inventory unchanged. In a separate empty-directory case, it created a database before refusing the absent project. Unknown names and an option token in the value position already returned exit 1 without changing the generated database. The first baseline receipt also records three fixture assertion errors for enum JSON casing. After correcting those assertions with production source unchanged, the baseline recorded six failures and five passes.

The candidate passed all 11 generated cases. Invalid input returned exit 1 with exact SQLite file bytes and version preserved, or no database created when absent. Default, named and defined numeric controls persisted the expected text, author and layer, with the diplomatic pointer set only for L1. The fixtures also checked the CSV input remained exact. [Generated tests](../../tests/LeviathanText.Cli.Tests/ImportLineTextLayerCommandTests.cs) [Baseline and candidate receipts](../../.artifacts/cli-import-line-text-layer-2026-11-11/)

The combined engineering gate passed 3,462 tests, with 18
intentionally not executed and zero warnings or errors.
