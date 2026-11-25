# Native backup geometry frame ownership

A line and a region could each point to a frame claimed uniquely by a capture on another surface and still pass forced restore. The two generated checksum-valid SQLite snapshots replaced a healthy database in the baseline. Both foreign frames were declared through a capture's frame image reference.

Backup and restore now compare line and region frame references with the project capture inventory. A uniquely claimed frame whose recorded surface identity differs from the geometry's surface causes refusal before publication. Local secondary and derivative frames, unplaced geometry, unresolved references, and multiple claims remain compatible. A capture identifier alone establishes no claim when its coordinate frame declares a different image reference.

Both refusals preserve exact source database, manifest and cache bytes, and exact destination database and cache bytes. The six compatible fixtures restore exact snapshot bytes. The existing line crop behavior is outside this repair. Focused CLI and Infrastructure receipts are retained under `.artifacts/restore-foreign-frame-2026-11-11/`.
