# Native rescue for geometry, language, and tag containers

The integrity audit reports missing region polygons, missing line polygons or baselines, missing language lists, and missing tag dictionaries or tag-value lists. It still compares source IDs on valid sibling lines. Empty collections remain valid. Point validity and individual string values are outside this check.

These findings trigger the native rescue ZIP. It preserves the exact canonical NativeJson serialization, including explicit nulls. The rescue manifest marks field containers complete only when the object, surface, region, and line inventories are complete and their field containers are present. A missing capture inventory affects traversal completeness independently. Existing counts for valid entity inventories remain available.

The baseline failed all nine malformed cases and the mixed-sibling case. The known-empty full export passed. All 94 candidate tests passed, including exact native bytes, complete staged replacement of an existing destination, valid sibling duplicate findings, and the earlier native rescue cases. Source, fixtures, and logs are retained under `.artifacts/native-field-container-rescue-2026-11-10/`.
