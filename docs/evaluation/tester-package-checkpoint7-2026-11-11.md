# Disposable macOS arm64 package: checkpoint 7

Checkpoint 7 is sealed and independently smoke tested. It includes the mounted L1 Save and proposal acknowledgement checks, strict annotation CSV values, and the source revision checks for exported line and annotation CSVs. The package is for disposable local testing with generated or separately authorized input. Its documentation reflects the frozen source interval.

| Artifact | Exact result |
| --- | --- |
| Archive | `leviathantext-disposable-osx-arm64-checkpoint7.tar.gz`, 249,232,721 bytes |
| Archive SHA-256 | `aed950dd41702f8dfc42a500e0c6753bacd9e69ebd16b663da3783cbed3fb104` |
| Manifest SHA-256 | `edeeabfe51928223591279e550eefca385753079a97216897a6ebc85055c1a56` |
| Archive inventory | 1,045 payload files; 1,046 files including manifest |
| Audited engineering gate | 3,536 backend passed, 18 declared NotExecuted; 981 ChromeHeadless passed; production bundle 498.73 kB |
| Offline build | Six CLI/API/Worker restore and publish stages; 168 runtime files; zero known processes or owned process group remaining |
| Smoke | Four packaged child calls, six loopback HTTP checks, 24 closed files, byte-identical generated SQLite store, owned group absent |

The archive and receipts are in checkout-local `.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint7/`. The matching backend, Chrome and Angular production build gates joined the same 809 declared source files before and after execution. Independent freezer verification hashed 232 build inputs, five browser files and 847 packaging inputs. The first production build's successful logs and output were kept separately because its tool exit receipt could not be recovered. A sandboxed rerun stopped during the build and is also retained. The joined gate uses the subsequent exact registered build with an observed zero exit.

The offline build used the retained local .NET 10.0.301 SDK/cache and an empty feed, then closed at actual tool session `66407`, chunk `c4ebc7`. The archive sealer closed at `29006` / `ebb461`; a separate reader matched paths, hashes, modes, lengths and tar contents through gzip EOF. Its receipt SHA-256 is `dfb3f85aceae46d969897f05f7bd7af10efedfce1283c4cc8828c423d66afbfe`; the seal receipt SHA-256 is `53100b976235738570314824ef5d9ed0cc71f858363bc7463a5579ccd9c93c3c`. The generated smoke run closed at `82001` / `32d870`, with external receipt SHA-256 `3b24fc688c487c1895333398733e724e9eca86fe0871baa6f3a84614ffb4bac6` in `.artifacts/experiments/tester-package-checkpoint7-smoke-work-2026-11-11/`.

Three independent generated workflows also passed on this exact package:

- [C6 → C7 → C6 rollback](tester-package-checkpoint7-rollback-2026-11-11.md) restored the exact earlier tree and left the disposable SQLite canary unchanged.
- [CSV export and return](csv-c7-packaged-roundtrip-2026-11-11.md) skipped stale line A in both imports, appended one annotation and one editorial revision to B, and preserved both L1 pointers.
- [Malformed L1 Save response in Chrome](checkpoint7-packaged-l1-save-acknowledgement-2026-11-11.md) retained the exact draft and unknown outcome after a genuine commit and a changed delivery, with no refresh or retry.

See the [tester manual](../handbook/user-tester-manual.md) and [frozen package instructions](../release/packaging.md#install-a-frozen-local-package). This evidence does not establish tester sign-off, hosted deployment readiness, approval of dependency risk, or corpus or redistribution rights. See the [authorized dependency audit](dependency-audit-2026-11-10.md) for the open ImageSharp advisories.
