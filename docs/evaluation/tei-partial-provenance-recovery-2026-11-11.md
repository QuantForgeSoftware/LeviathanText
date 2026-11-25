# TEI export recovers partial source provenance

TEI export can now recover a missing licence target or folio break independently from the retained original TEI attachment. It keeps each populated native value. Recovery uses the existing attachment role, source-hash match, and bounded parser.

Two generated baselines, one with an ordinary licence element and one with an escaped licence link, omitted the missing value whenever the other native field was present. The candidate recovered each field and preserved the other value even when it differed from the attachment. Canonical native bytes and the original markup stayed exact. All 45 focused tests passed.

Evidence is retained under `.artifacts/tei-partial-provenance-recovery-2026-11-11/`.
