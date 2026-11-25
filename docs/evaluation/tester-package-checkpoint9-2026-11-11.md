# Disposable macOS arm64 package: checkpoint 9

Checkpoint 9 is sealed and independently smoke tested. It includes the unknown bulk CSV transport result, explicit sequence-index validation, and the exact foreign abbreviation expansion restore guard. The newer cross-surface parent cycle and stricter CSV quote and surface checks postdate this frozen package.

| Artifact | Exact result |
| --- | --- |
| Archive | `leviathantext-disposable-osx-arm64-checkpoint9.tar.gz`, 249,258,770 bytes |
| Archive SHA-256 | `7dd2b7923e4a4028e3bdab3f08225850e1a1725c074f692e3b08be492d987329` |
| Manifest SHA-256 | `00863c807c80bd3c08b22e77b3f475754903163a1f3b9451b4fdaf40bd62b6f8` |
| Inventory | 1,067 payload files; 1,068 files including manifest |
| Engineering gate | 3,578 backend passes, 18 declared NotExecuted; 1,025 ChromeHeadless passes |
| Production build | 501.00 kB initial, 124.35 kB estimated transfer, existing 500 kB warning exceeded by 1.00 kB |
| Offline build | Six restore/publish stages, 168 runtime files, eight known processes and owned group absent |
| Smoke | Four packaged child calls, six loopback HTTP checks, 24 closed files, unchanged generated SQLite, owned group absent |

The exact source gate matched 811 declared files. The first browser gate retained one native deep-link test failure (missing expected identity read) and 1,024 passes. A focused diagnostic passed 44; the separate full run on unchanged source passed 1,025. The first failure remains under `.artifacts/experiments/tester-package-checkpoint9-gates-2026-11-11/failed-web-deeplink/`. Independent freezing matched 232 build inputs, five browser assets and 869 packaging inputs.

Offline build closed at `9230` / `b9e7cf`; sealer at `94754` / `aa87e8`. Independent archive replay `79641` / `89cb97` verified all contents through gzip EOF. Seal SHA-256: `fdb2cee4d11994ead4246d02d721dedee69a1ac98f52ba7064762c58ff61c979`. Independent seal: `884d74c46d8fd7e43099df602adc2cce42dd8d3cc4e8efd423cae59e31dc6385`. Smoke closed at `75792` / `e3b859`, external receipt `e9b6ae5a96168bfff6ae6f418968fcb8f78d19c0b05eaeb0a9c7304b7d8d3b73`. The package and archive are in `.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint9/`.

Independent exact-package evidence:

- [C8 → C9 → C8 rollback](tester-package-checkpoint9-rollback-2026-11-11.md) restored all 1,062 C8 files, retained all 1,072 C9 files and preserved the SQLite canary.
- [Sequence-index import](annotation-csv-sequence-index-c9-packaged-2026-11-11.md) preserved exact database bytes after malformed and overflow rows, and verified valid zero and blank controls.
- [Lost CSV acknowledgement in Chrome](checkpoint9-browser-lost-csv-reply-2026-11-11.md) verified one real L1 commit, the exact selected file and an unknown outcome after delivery failed.
- [Packaged handbook navigation](tester-package-checkpoint9-navigation-2026-11-11.md) resolved all 111 scoped local links and 66 distinct targets.

Use the [tester manual](../handbook/user-tester-manual.md) and [frozen package instructions](../release/packaging.md#install-a-frozen-local-package). This generated evidence is not tester sign-off, hosted deployment acceptance, approval of dependency risk, or a grant of corpus or redistribution rights.
