# Read-only geometry history diagnostics

The native integrity audit reports null history lists and entries, duplicate nonempty edit IDs within a surface, and malformed before or after snapshots on line-geometry records. Findings use the surface as their scope. Snapshot messages identify the edit and which side failed. The audit continues past null entries and uses the same shape parser as restore. Restore retains its existing error and lookup order.

The generated NativeJson baseline passed both compatibility controls and missed all nine expected findings. The candidate passed all 11 controls within a 70-test focused Release suite. The tests round-tripped malformed evidence, audited loaded projects, and compared exact serialized native bytes. Compatibility controls cover omitted history, absent optional snapshots, deleted lines, case-insensitive and sparse coordinates, and composite merge records. An identically named edit on a sibling surface produces no duplicate finding.

The suite also exercised existing integrity and restore behavior with fitting, corpus, locked data and live provider flags disabled. Baseline sources, test logs and source pins are in `.artifacts/geometry-history-audit-2026-11-10/`.
