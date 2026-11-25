# ALTO import preserves text when optional tag IDs repeat

ALTO import now compares the type and label for repeated optional tag IDs. Equivalent definitions supply one tag. Conflicting definitions are omitted and reported with their ID. Unique tags, text, geometry, and original markup remain available.

Both generated SQLite import baselines threw before saving when an optional tag ID repeated. The candidate saved both documents, preserved equivalent language tags and the unique heading tag, and reported one scoped loss for the conflicting language. The source XML and PNG stayed byte-identical. All 11 focused application tests and 17 ALTO format tests passed.

The first baseline build caught an incorrect test accessor for the import issue description. The corrected run captured both baseline exceptions. Evidence is retained under `.artifacts/alto-ambiguous-optional-tags-2026-11-11/`.
