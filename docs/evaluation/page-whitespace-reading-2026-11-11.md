# PAGE whitespace-only diplomatic readings

A generated PAGE line contained an explicit three-space Unicode reading and a distinct word reading. The previous importer removed the spaces while loading XML and used the word text instead. A second line with an empty Unicode element exercises the existing word fallback.

PAGE import now preserves XML whitespace so an explicit space-only reading enters native L1 exactly. The regression verifies the line's original import provenance, exact spaces on export and reimport, and preservation of the line polygon. Empty Unicode still falls back to word text with its established provenance. The bounded parser and PAGE element/namespace policy are unchanged.

The baseline recorded one failure. All 327 Formats tests passed after the fix. The source snapshot, generated fixture and logs are retained under `.artifacts/page-whitespace-reading-2026-11-11/`.
