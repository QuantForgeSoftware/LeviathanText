# Disposable macOS arm64 package: checkpoint 8

Checkpoint 8 is sealed and independently smoke tested. It includes exact geometry, reading order, structural and orientation acknowledgement checks, the bulk CSV response check, estimated annotation counts, and narrower native restore safeguards for provably foreign fragment surfaces and annotation anchors.

| Artifact | Exact result |
| --- | --- |
| Archive | `leviathantext-disposable-osx-arm64-checkpoint8.tar.gz`, 249,230,539 bytes |
| Archive SHA-256 | `9e5f2e32449d2055b0c04b2fcc874c84fcddbcb3f03e1e50d29bce47e84afa59` |
| Manifest SHA-256 | `a33549c5bc8a62d96da7cc8dc503a2849646e5fd1a932f943e0ab2f137b76ead` |
| Inventory | 1,057 payload files; 1,058 files including manifest |
| Audited source gate | 3,562 backend passed, 18 declared NotExecuted; 1,020 ChromeHeadless passed |
| Production build | 500.82 kB initial, 124.26 kB estimated transfer; one 816-byte overage against the 500 kB warning budget |
| Offline build | Six restore/publish stages, 168 runtime files, all eight known processes and the owned group absent |
| Smoke | Four packaged calls, six loopback HTTP checks, 24 closed files, exact unchanged generated SQLite, owned group absent |

The archive and receipts are under checkout-local `.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint8/`. The exact final gate matched 811 declared source files before and after execution. An independent freezer check matched 232 build inputs, five browser files and 859 packaging inputs. The final gate and freezer roots carry the `-final` suffix to distinguish them from a preserved earlier browser candidate.

The registry-only lazy candidate increased the initial build to 506.13 kB. The three-panel admin version was 497.92 kB but failed four ordinary session tests because those sessions must remain visible to ordinary accounts. Keeping sessions eager while splitting only the admin panels produced 500.37 kB with a 127.38 kB estimated initial transfer. The final package keeps the established panels and behavior with the smaller estimated transfer. The production warning remains; the budget was not changed.

The offline build closed at actual tool `97194` / `4b51e4`. The sealer closed at `4130` / `1095bb`; independent verification matched all archive files through gzip EOF. Seal receipt SHA-256: `45ca497d6f9110c009dea8089e28e68bf96bbb7f0752a0185b8dc11718d12390`. Independent seal SHA-256: `d4624d14b31a94d3c4d28031633c500caa19062592e06af71529a912ad418cf0`. Smoke closed at `91667` / `6484e4`; external smoke receipt SHA-256: `189ff56dc013890d1cbdd28c8dcff7032139e92fd1b648f9b6cb507b28206bd8`.

Independent generated workflows passed on this exact package:

- [C7 → C8 → C7 rollback](tester-package-checkpoint8-rollback-2026-11-11.md) restored all 1,050 C7 files, retained all 1,062 C8 files and preserved the SQLite canary.
- [Estimated count CSV export and return](annotation-csv-estimated-count-c8-packaged-2026-11-11.md) retained count 2 and the exact active anchor; the overflow refusal left SQLite byte-identical.
- [Malformed geometry Save response in Chrome](checkpoint8-packaged-geometry-save-acknowledgement-2026-11-11.md) retained the exact mounted draft after one real geometry and history commit; no read or retry followed.
- [Genuine partial line CSV acknowledgement in Chrome](checkpoint8-browser-partial-line-text-import-2026-11-11.md) preserved the same selected file and showed separate counts after one committed revision.

See the [tester manual](../handbook/user-tester-manual.md) and [frozen package instructions](../release/packaging.md#install-a-frozen-local-package). The archived docs reflect the frozen interval. This is disposable generated verification; tester sign-off, hosted deployment, dependency risk approval, and corpus and redistribution permissions remain separate.
