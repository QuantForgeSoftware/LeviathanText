# Detect repeated declared IIIF canvases across captures

`data audit-overlap` now reports an `iiif-canvas-id` when captures on
multiple surfaces retain the same exact declared canvas ID. The storage
key contains the local capture ID, so comparing the whole key could
miss the shared source. The audit resolves only keys that name an
actual capture on that surface, then compares the declaration exactly.
It reports the participating surface/capture IDs for review.

A generated native fixture and two local IIIF manifests with distinct
manifest IDs both reproduced missing overlap rows. The repaired audit
found the shared declarations after SQLite reload, while differently
cased IDs and unbound keys remained distinct. No equal-image claim was
made for captures with unavailable checksums. Exact native bytes and
both source files remained unchanged, and no URL was fetched.

All nine focused tests passed. The retained baseline had two expected
assertion failures and a test-only analyzer warning; the candidate used
the analyzer's filtered assertion and passed without that warning.
Evidence:
`.artifacts/experiments/corpus-overlap-iiif-canvas-2026-11-11/`.
A shared declaration is a lineage review hint; it does not merge
objects, establish rights, or prove identical image bytes.
