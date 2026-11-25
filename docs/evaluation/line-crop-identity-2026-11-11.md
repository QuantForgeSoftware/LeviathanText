# Typed refusal for ambiguous line crops — November 11, 2026

Line crop requests now refuse a duplicate line ID before resolving image
bytes. The guard checks occurrences both within the selected surface
and across its project. The existing duplicate-surface refusal and
exact frame resolution remain in place.

Both generated duplicate-line cases returned HTTP 500 on the old
endpoint. They now return typed HTTP 422 with no remote request, cache
write or changes to the generated native data and source images. All
85 focused tests and 3,367 full backend tests passed. The full gate had
18 intentionally not executed and zero build warnings or errors.

Local receipts: `.artifacts/line-crop-identity-2026-11-11/`
and `.artifacts/engineering-2026-11-11-line-crop-identity-final/`.
