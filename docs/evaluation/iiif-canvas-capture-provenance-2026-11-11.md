# IIIF capture canvas provenance

IIIF Presentation 3 import now records each declared canvas ID in the native surface's external references, keyed by its generated capture ID. The source identity survives save and reload and appears in the bundle crosswalk. Each view still has its own capture and frame, with the existing image URL and attribution.

A generated two-canvas SQLite baseline parsed both exact IDs and lost them at persistence. The candidate preserves both associations and exact source manifest bytes. A generated manifest without a canvas ID still yields a warning and saves no object. Both focused tests passed using local manifests and inert URLs. No images were fetched.

Evidence is retained under `.artifacts/iiif-canvas-capture-provenance-2026-11-11/`.
