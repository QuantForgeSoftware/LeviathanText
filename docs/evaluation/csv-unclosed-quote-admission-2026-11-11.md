# Refuse an unfinished quoted CSV before applying rows

The shared parser used by text, annotation and review imports now
returns a typed CSV error if input ends inside a quoted field. The
parser reads the whole input before any write, so the refusal also
protects valid-looking earlier rows. Review preview reports the
same problem. Valid escaped quotes, commas and embedded CRLF stay
exact, including a closing quote at EOF.

The unchanged importer committed two generated rows through each of
the three mutation paths, advancing each disposable SQLite project
from version 1 to 3. Its review preview accepted the malformed file
without writing. The repaired tests matched the exact original
SQLite and native project bytes in all four cases. All 11 focused
tests and 3,482 integrated backend tests passed, with 18
intentionally not executed and zero warnings or errors.

Receipts:
`.artifacts/experiments/csv-unclosed-quote-2026-11-11/` and
`.artifacts/engineering-2026-11-11-csv-restore-ownership/`.
