# Searchable PDF frame placement — November 11, 2026

The searchable PDF still emits one page per surface. It omits text whose
known pixel frame differs from the page's selected capture frame and
reports it as `different-frame-lines`. That geometry cannot enlarge
the fallback page dimensions. Repeated claims of a different frame
remain different; if another frame claims the primary carrier ID, that
ambiguous token also stays out of positioned text. Unclaimed historical
carrier IDs, unresolved legacy references, and no-capture project
exports retain their prior behavior.

The generated surface, project, and bundle paths formerly included the
secondary label on the primary page and recorded no frame loss.
Missing-dimension cases inferred 46×24 points instead of 29×15.
The corrected cases retain primary text and exact native data and source
PNG bytes. The candidate passed 48 Application and 3 Imaging controls.
The full gate passed 3,229 tests with 18 intentional exclusions and no
build warnings or errors.

Local receipts: `.artifacts/searchable-pdf-frame-local-2026-11-11-v2/`
and `.artifacts/engineering-2026-11-11-searchable-pdf-frame-final/`.
The first fixture compile error and the first executable fixture with a
clipped label are retained alongside the readable-token baseline.
