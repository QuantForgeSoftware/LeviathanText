# Existing local capture checksum admission

Layout and recognition now check a local capture's declared SHA-256 before they decode or initialize recognition. Both entry points use the resolver's existing comparison. A malformed or mismatching SHA-256 produces `ChecksumMismatch` with the image path as scope. Matching uppercase SHA-256, opaque legacy checksums and unavailable checksums retain their existing behavior.

A generated 120 × 80 PNG and disposable SQLite project exercised each entry point with and without an injected resolver. Before the change, all eight refusal cases failed. Layout published a result and recognition reached the label factory. All 12 compatibility cases passed. After the change, all 20 cases passed within a 63-test focused capture, layout and resolver suite. The tests checked the exact native JSON and version on refusal, unchanged image bytes and absence of cache creation. The layout compatibility cases published one native version. The recognition sentinel established factory ordering without constructing a model.

The focused suite ran in Release with fitting, corpus, locked-data and live-provider flags disabled and the engineering gate's fitting exclusions. The first test invocation hit a sandbox restriction on MSBuild sockets. The first fixture compilation also identified two required empty collections, which were set before the recorded baseline and kept identical for the candidate. Source pins and test logs are in `.artifacts/local-capture-checksum-2026-11-10/`. The resolver's remote resolution and checksum primitives were byte-compared with the baseline. The target selector matched its original source pin.

The check describes the bytes read at admission. Decoding later opens the path again, so a subsequent file replacement can change what the decoder sees.

Root reviewed both stage orderings and the shared resolver helper. The audited gate records **2,609 passed**, 18 actual `NotExecuted`, all 20 new cases, and zero build warnings/errors under `.artifacts/engineering-2026-11-10-local-capture-checksum/`.
