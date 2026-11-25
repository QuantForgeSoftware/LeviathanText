# Native backup grapheme confidence scalar range

A generated checksum-valid SQLite snapshot contained an L0 reading `α😀` with a grapheme confidence span ending at 3. The reading has two Unicode scalars and three UTF-16 code units. The old forced restore replaced the healthy destination database.

Backup and restore now compare each stored confidence span end with the scalar length of the owning revision's Text. Exact-end spans and a zero-width span on empty text retain their previous admission behavior. The check reads the owning revision directly and does not resolve or reinterpret confidence scales, layers or values.

The generated baseline recorded one destructive replacement and 23 passing controls. The candidate refuses while preserving exact source database, manifest and cache bytes and exact destination database and cache bytes. All 153 focused CLI and 173 focused Infrastructure tests passed. The test and logs are retained under `.artifacts/restore-confidence-scalar-range-2026-11-11/`.
