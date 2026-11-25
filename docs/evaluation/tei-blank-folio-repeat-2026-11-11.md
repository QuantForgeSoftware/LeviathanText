# Blank TEI folio selection preserves repeat import

TEI import and duplicate lookup now treat an empty or whitespace-only folio selector as omitted. Nonblank selectors retain exact matching. A blank request now records the same page-break and folio-break provenance as an omitted selector.

Two generated HTTP baselines imported both readings but reported one page break and omitted the first folio's break value. Repeating either request with duplicate skipping created a second object and advanced the project to version 3. The candidate recorded both page breaks and the first folio's break value, then returned the original object on repeat with exact native project bytes and version 2. A later explicit folio request still imported only its selected reading. The XML and PNG were preserved.

All 25 focused API and five CLI tests passed. Baseline and candidate evidence is retained under `.artifacts/tei-blank-folio-repeat-2026-11-11/`.
