# Reject malformed CSV quote placement before applying rows

The shared parser now refuses a quote inside an unquoted field and text after a field's closing quote. Earlier valid rows cannot commit when the file contains either malformed form. Delimiters, doubled quotes, CRLF and embedded newlines in valid quoted fields retain their values; an explicitly quoted empty final field is preserved.

The previous parser accepted both malformed forms in line-text, annotation and review apply, advancing each generated store from version 1 to 3 and changing its SQLite bytes. Review preview accepted both without a write. Eight old failures and five controls are retained. The corrected CSV-focused application run passed all 32 tests and preserved exact SQLite bytes, native text and versions in all refusal paths. The logs and source hashes are in `.artifacts/experiments/csv-malformed-quote-placement-2026-11-11/`.
