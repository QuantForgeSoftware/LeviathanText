# Migration skips ambiguous stem-based image matches

The migration importer now skips TEI and legacy OCR records when its existing stem-based search finds multiple distinct local image paths. The ledger explains the ambiguity and records no new object or surface for that document. A unique path can appear in two search positions and still count as one match. The existing missing-image behavior and PAGE's separate declared-image resolution remain in place.

A generated SQLite baseline imported an ALTO record despite finding two valid PNGs with different bytes at competing same-stem paths. The candidate skipped that record and imported the separate unambiguous control with its exact image path and SHA-256. Both XML files and all three PNGs stayed byte-identical. All 29 focused tests passed.

Evidence is retained under `.artifacts/migration-ambiguous-image-pairing-2026-11-11/`.
