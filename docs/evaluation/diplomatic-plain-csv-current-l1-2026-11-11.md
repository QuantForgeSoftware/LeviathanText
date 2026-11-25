# Current L1 in diplomatic plain text and line CSV — November 11, 2026

Plain-text and line CSV exports use a uniquely resolved current L1
on the same line and surface. An invalid explicit pointer produces a
separate loss and placeholder in plain text and a blank reading row
in CSV. An absent pointer retains the existing untranscribed behavior.
Neither export uses text from another line, layer, or surface. A
unique local reading remains exportable when a separate surface
contains a duplicate ID; project integrity and authoritative editor
routes apply their own broader identity checks.

Five generated baseline cases failed, including two that published
foreign text and one duplicate-target exception. The candidate passed
all 20 focused tests. An initial integrated run identified two restore
tests that had intentionally asserted the old CSV leak. The updated
checks require a blank export and still confirm the invalid text is
present in exact native evidence before the destructive restore
refusal. The corrected full gate passed 3,328 tests with 18 intended
exclusions and zero warnings or errors.

Local receipts: `.artifacts/diplomatic-plain-csv-binding-2026-11-11/`,
`.artifacts/engineering-2026-11-11-diplomatic-plain-csv-final/` (initial
failure), and `.artifacts/engineering-2026-11-11-diplomatic-plain-csv-final-v2/`.
