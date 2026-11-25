# ALTO page and capture binding

The local CLI accepts one ALTO file and one image for a layout import. A generated two-page document previously imported without warning. Both pages' text and polygons were assigned to the supplied first-page 12 × 9 capture. The second page's polygon reached (22, 15). The native source attachment remained exact, but the derived ALTO collapsed both pages into one.

The importer now refuses multiple ALTO Page elements before saving the project. Supply a single-page ALTO document and its matching image. In-app page selection and multi-image import remain separate work. Existing one-page and empty-document behavior is covered by the Formats regression.

The disposable CLI candidate refused the exact same source and image at project version 1 with identical database, XML and PNG bytes. The one-page control still imported at version 2 and kept its exact source attachment, reading and polygon. Its bundle ALTO matched the corresponding standalone export exactly, its bundle native object matched SQLite, and exports preserved the store bytes. Each independent run generated its own native IDs. All 331 Formats tests passed. The CLI built with zero warnings and errors.

The generated scripts and receipts are in `.artifacts/alto-multipage-capture-binding-2026-11-11/`.
