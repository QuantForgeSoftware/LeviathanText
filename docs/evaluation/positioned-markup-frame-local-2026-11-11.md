# Frame-local positioned markup — November 11, 2026

PAGE, ALTO, hOCR and FineReader place geometry under a single primary
capture. Direct exports now refuse when that output would place
geometry from a known different frame there. The check follows the
geometry each format writes. For example, a foreign region polygon
blocks ALTO but does not block hOCR or FineReader if their line
geometry is compatible. Legacy unresolved references keep their
existing behavior.

A generated baseline reimported the exact secondary label and polygon
as primary in all four formats. In two bundle cases, the old source
published unsafe members with no omission record. Ordinary bundles now
omit only the affected members and record their typed reasons and
evidence IDs in each surface's `positioned-exports-omitted.json`.
Native JSON and TEI remained byte-exact, and searchable PDF retained
the same page dimensions, text, glyph positions and loss report.
Clean sibling surfaces retained their outputs.

All 74 focused tests and 3,243 audited backend tests passed. The full
gate intentionally excluded 18 tests and had zero build warnings or
errors. Local evidence:
`.artifacts/positioned-markup-frame-local-2026-11-11-v2/` and
`.artifacts/engineering-2026-11-11-positioned-markup-frame-final/`.
