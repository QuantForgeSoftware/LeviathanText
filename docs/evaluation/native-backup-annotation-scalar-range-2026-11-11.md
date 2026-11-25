# Native backup anchored annotation scalar range

A generated checksum-valid SQLite snapshot carried an annotation with range 0–3 against `α😀`, which contains two Unicode scalars and three UTF-16 code units. The old forced restore replaced the healthy destination database. Its source hash and all prior reference checks passed.

Backup and restore now check an annotation range's end against the scalar length of its uniquely identified local anchor. The check uses the same scalar counter as the ordinary annotation write path. Exact-end ranges, zero-width end boundaries and historical L2 anchors remain compatible. Unresolved and ambiguous anchors remain within the independent audit. Expansion and confidence ranges remain outside this repair.

The candidate refuses before publication and preserves the source database, manifest and cache as well as the destination database and cache. The five new compatibility controls and the fifteen earlier reference controls still pass. All 150 focused CLI and 173 focused Infrastructure tests pass. The first candidate compile exposed an ambiguous helper name, corrected with an explicit alias. Baseline, compile-failure and final receipts are retained under `.artifacts/restore-annotation-scalar-range-2026-11-11/`.
