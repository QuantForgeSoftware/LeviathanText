# Native restore checks linked expansion scalar bounds — November 11, 2026

A linked abbreviation expansion must fit the Unicode scalar length of
its target. Restore now checks this when both the local anchor and
the linked expansion revision resolve uniquely. It preserves missing,
ambiguous, incomplete, and unrelated legacy evidence. An empty
expansion at a valid offset stays compatible with the bounded TEI
importer's representation.

The generated baseline used a linked text containing two scalars
and three UTF-16 code units. An end of 3 returned success and replaced
the destination database and cache. The repaired refusal preserved the
exact source, manifest, destination, and both cache files. All eight
compatibility controls remained accepted, including a final-scalar
slice and an imported-style empty expansion. No source text was changed.

All 87 focused and 3,301 audited backend tests passed, with 18
intentional exclusions and zero build warnings or errors. Local
receipts: `.artifacts/native-backup-expansion-scalar-range-2026-11-11-v2/`
and `.artifacts/engineering-2026-11-11-native-expansion-range-final/`.
