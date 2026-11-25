# Current L1 in PAGE, ALTO, hOCR and FineReader — November 11, 2026

The positioned format writers now resolve the declared current L1
within the line's surface. They preserve the geometry of emitted
lines and count invalid explicit bindings in a fixed document
comment. They do not select a wrong-line, wrong-layer or duplicate
revision. An absent pointer remains geometry-only without an
invalid-binding comment. The existing bundle frame omission record
remains about frame placement only.

Generated tests checked all four writers, orphan-line membership,
exact geometry, valid sibling readings and the ALTO one-point
baseline case. The old candidate counted a String coordinate even
when the pointer did not bind usable L1. The repair reports only
what its renderer actually emits. Native JSON, independent TEI L2
and searchable PDF remained exact within the generated comparisons.

The baseline failed 23 of 37 focused controls; all 37 passed with
the fix. The integrated gate passed 3,398 with 18 intentionally
not executed. It surfaced one unrelated xUnit assertion warning,
removed without changing the assertion's condition. The successor
checkpoint 4 source gate independently recorded the same tests
and zero build warnings or errors.

Local receipts: `.artifacts/experiments/positioned-markup-current-l1-source-2026-11-11/`,
`.artifacts/engineering-2026-11-11-positioned-current-l1-final/`,
and `.artifacts/experiments/tester-package-checkpoint4-gates-2026-11-11-v2/`.
