# Current L1 in PDF, TEI and Edition HTML — November 11, 2026

These rendered exports use the uniquely bound current L1 in the
surface's revision inventory. An invalid explicit pointer cannot
supply diplomatic text. The exported loss reports distinguish it
from an absent pointer. Native evidence stays unchanged.

Searchable PDF retains its geometry and valid sibling readings.
TEI keeps its existing editorial-only behavior when an independent
L2 is present, and reports the absent diplomatic layer. The invalid
pointer does not supply that L2. The generated PDF/TEI baseline
failed 15 of 21 controls; all 252 focused tests passed after the fix.
The integrated gate recorded 3,349 passes.

Edition HTML retains the independently selected L2 for a placed
current reading. It no longer selects a timestamp fallback when
the current pointer is absent or invalid. Five new cases failed
on the baseline; all 20 focused controls passed after the fix.
The integrated gate recorded 3,354 passes. Both full gates recorded
18 intentionally not executed and zero build warnings or errors.

Local receipts: `.artifacts/pdf-tei-current-l1-binding-2026-11-11/`,
`.artifacts/experiments/edition-html-current-l1-source-2026-11-11/`,
and the corresponding full engineering gate directories.
