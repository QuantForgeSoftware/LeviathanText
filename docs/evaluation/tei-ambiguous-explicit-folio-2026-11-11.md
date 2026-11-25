# TEI explicit folio ambiguity

PAGE XML binds the bounded import to its single Page element. FineReader imports geometry from its first page and reports additional pages as an explicit loss. TEI supports explicit folio selection by page-break label. That label can recur on distinct source page sections.

The generated TEI used two populated page breaks with the same label and distinct facsimile references. Before the fix, `--page 1` imported both readings onto the supplied single image and advanced the database to version 2 without a warning. The source attachment remained exact.

An explicit label now fails with StageContractViolation if its selected lines span multiple source page indices. Supply a source with an unambiguous folio and its matching image. Unique selection and no-selector imports retain their existing behavior. No-selector imports still use the existing one-capture representation, and the duplicate-detection policy is unchanged.

The candidate CLI refused the exact ambiguous source at version 1, preserving database, TEI and PNG bytes. Unique selection still imported only its selected reading. The no-selector control still imported both readings, and both successful controls retained the exact source attachment. Thirty-two focused Application tests passed and the CLI built with zero warnings and errors. The generated drivers and before/after receipts are under `.artifacts/tei-ambiguous-explicit-folio-2026-11-11/`.
