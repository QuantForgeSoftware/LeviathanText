# Geometry restore snapshot admission

Restore now returns `StageContractViolation` scoped to the source edit when its snapshot cannot deserialize, either point list is missing or null, or a coordinate is nonfinite. The parser runs after the existing edit checks and before target-line lookup. Empty arrays, case-insensitive property names, missing coordinate defaults and finite geometry outside current placement rules still restore.

The generated SQLite baseline ran 17 controls. Five missing or null list cases wrote malformed geometry and advanced native version 1 to 2. Six cases threw untyped JSON errors. Both exponent overflow cases threw untyped argument errors during serialization. Four controls already passed, including a null root refusal, two historical snapshot shapes and a valid snapshot whose target line was missing.

The candidate passed all 17 controls within an 86-test focused Release suite. Each refusal preserved the exact SQLite file bytes, raw native JSON and version. The compatibility cases checked append-only audit and the restored geometry after reloading from SQLite. The focused suite also covered geometry identity, structural evidence and capture frames with fitting, corpus, locked data and live provider flags disabled. The baseline includes the previous identity changes. Source pins and logs are in `.artifacts/geometry-restore-snapshot-2026-11-10/`.

Root independently reviewed the parser and preserved edit/line lookup order. The audited gate records **2,635 passed**, 18 actual `NotExecuted`, all 17 new cases, and zero build warnings/errors under `.artifacts/engineering-2026-11-10-geometry-snapshot/`.
