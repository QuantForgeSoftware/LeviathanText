# Geometry merge and restore identity checks

Merge and restore now use the existing project-wide line lookup to reject ambiguity before saving. Both retain the local presence check and return `InputMissing` when the line is absent from the selected surface. Restore first requires a unique edit ID on that surface. An identically named edit on a different surface remains compatible.

The generated SQLite baseline recorded five unexpected writes, each advancing native version 1 to 2. A merge with duplicate second lines removed every local copy. A merge with a duplicate on another surface removed only the selected copy. Restore rewrote every matching local line, rewrote the selected line when another surface contained its duplicate, and used the first of two matching source edits. Exact generated native JSON appears in the baseline log, with a compact summary in `baseline-mutations.json`.

The candidate passed all nine controls within a 69-test focused Release suite. The five ambiguity refusals preserved the raw native JSON and version. Four controls covered missing local lines, valid merge and valid restore with the same edit ID on a sibling surface. The focused suite also covered existing geometry, capture frame and structural evidence behavior with fitting, corpus, locked data and live provider flags disabled. Source pins and logs are in `.artifacts/geometry-mutation-identity-2026-11-10/`.

Root independently reviewed the exact source diff and added full SQLite file-byte equality on the five refusals. The audited gate records **2,618 passed**, 18 actual `NotExecuted`, all nine new cases, and zero build warnings/errors under `.artifacts/engineering-2026-11-10-geometry-identity/`.
