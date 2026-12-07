# Collection page order qualification, December 6, 2026

An editor can select pages from one document and move them to the top, bottom or before an unselected page. The collection list, thumbnails, and selected PAGE ZIP use the saved display order. Selected pages keep their relative order. The native source order and source page labels continue to identify the original document.

The mounted comparison used the exact archived two-folio GA 053 PDF containing 237r and 238v. Chrome showed source pages 1 and 2 in their original order. Moving page 1 to the bottom showed pages 2 and 1. Reload, the thumbnail view and retrying the same PDF all preserved that display order. The retry kept both original page and capture identities at project version 3. The PDF and both raster files matched their prior SHA-256 digests.

A second mutation restored the original display order. A Chrome request submitted from the stale view received HTTP 412 and refreshed to the saved order. The native object matched its original state. The mounted trial sent two local thumbnail requests, zero external requests and zero OCR calls.

The new action covers two to 1,000 distinct codex pages within a single document. The existing IIIF publisher-order protection is visible when an editor selects those pages. A separate mounted check attempted to move a page on the exact 521-page GA 053 IIIF import. The server refused the move with HTTP 422. All 521 pages remained in publisher order and an exact manifest retry returned every original ID.

The pinned eScriptorium v26.10 source offers selected-image moves to the top, bottom and a chosen position. The corresponding LeviathanText trial verified persisted display order, source fidelity and retry behavior. The trial used zero stock runs and cost $0 in Neon credits.

The 19 affected native API tests and five focused Chrome tests passed. The full API suite passed 737 tests and skipped two optional layout-model cases. The full 1,399-test Chrome suite passed with seed 17453. [Counts and check hashes](collection-page-order-2026-12-06-counts.json) · [Native regressions](../../tests/LeviathanText.Api.Tests/ObjectPageOrderHttpTests.cs) · [Browser regressions](../../web/src/app/projects-page-order.spec.ts)
