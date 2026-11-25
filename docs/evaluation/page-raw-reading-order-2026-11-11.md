# PAGE import resolves reading order against source IDs

PAGE import now looks up the declared region index using the exact source ID before assigning the sanitized native ID. Native identity, line association, and the separate reading-order groups retain their established representation.

Generated Unicode and long region IDs both fell back to custom index 4 in the baseline despite a declared index of 9. The candidate imported the declared index for both shapes and retained the simple sibling's index, sanitized IDs, reading-order group, and text. All 11 focused tests passed.

Evidence is retained under `.artifacts/page-raw-reading-order-2026-11-11/`.
