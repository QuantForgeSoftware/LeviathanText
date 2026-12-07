# Registered region outline editing, December 6, 2026

In **Edit geometry / reading order**, choose **Edit region outline**, select a region, then drag an existing vertex or nudge it with the arrow keys. **Save region outline** checks the observed image display, the loaded project version and the prior outline. The native audit records the original and submitted vertices and the observed source checksum.

On one disposable copy of Vaticanus, GA 03 folio 1352, an editor moved the first vertex of the first region from `(0, 0)` to `(0, 10)` on the original 1,212 × 1,673 capture. With Chrome withholding the successful write response, **Check saved outline** confirmed the persisted coordinates with an authorized read. The browser sent one outline write. Browser reload and an independent API restart both opened the edited outline. The project advanced one version and recorded one audit entry.

| Property | Native after reopening | Standard PAGE export and reimport |
| --- | --- | --- |
| Region outlines | Three regions, one vertex changed | Three outlines, exact coordinates and region order |
| Line masks and baselines | All 133 line records unchanged | All 133 masks and 133 baselines exact and in order |
| Diplomatic readings | Four current L1 readings, five total native revision records unchanged | Four current L1 readings preserved |
| Original image | Exact source bytes and capture registration | Same PNG bytes on the receiving capture |

Both exported PAGE files passed the cached PAGE 2019 schema. The receiving project assigned its own native identifiers during import. The edited page and the receiving export matched in ordered content, geometry and current readings. This run measures one native outline edit and interchange case.

Focused HTTP controls rejected self-crossing and rounded-collapse shapes, edits outside the source frame, incursions into a neighboring region, cuts through line geometry, stale versions and polygons, and an outline from a different capture. A reader and an editor revoked during rendering each received HTTP 403. A competing authorized project save was preserved. The full API run passed 756 tests with three optional model tests skipped. Chrome passed 1,408 tests. The stock eScriptorium + Kraken workflow stayed unchanged. The tests made zero hosted calls and spent $0 on Neon. [Counts and verification hashes](region-outline-2026-12-06-counts.json) · [HTTP controls](../../tests/LeviathanText.Api.Tests/RegionOutlineHttpTests.cs) · [Browser controls](../../web/src/app/geometry-display-frame.spec.ts)
