# Current L1 binding in training export — November 11, 2026

A visible label must resolve to one current L1 revision on the same
line. An explicit pointer that is missing, ambiguous, on another line,
or on another layer is now excluded with `invalid-current-l1-binding`.
The export includes no text, revision ID, annotation kinds, or spans
from the invalid binding. A line with no pointer keeps its existing
`not-yet-transcribed` reason.

The generated baseline published both wrong-layer and wrong-line
labels as clean, failed on a duplicate revision, and conflated an
explicit missing pointer with no pointer. Valid and no-pointer controls
passed. The repaired export keeps valid sibling labels and exact
native evidence. All 46 focused tests and 3,262 audited backend tests
passed; 18 were intentionally excluded and the build recorded zero
warnings or errors. No training or external provider ran.

Local receipts: `.artifacts/training-export-current-l1-binding-2026-11-11/`
and `.artifacts/engineering-2026-11-11-training-current-l1-final/`.
