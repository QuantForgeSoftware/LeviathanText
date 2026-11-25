# Disposable tester package checkpoint 4

November 11, 2026

Checkpoint 4 passed the audited source gates, the offline package build, independent archive verification, and a smoke run of the packaged binaries. A separate generated update and rollback rehearsal also passed. The archive is a local disposable tester candidate for `osx-arm64`.

## Gates and frozen inputs

The final source gate recorded **3,398 backend passes and 18 NotExecuted** across 15 suites, a zero-warning and zero-error backend build, **909 headless Angular passes**, and a successful Angular production build. The retained tool sessions were 51717, 78449, and 9077. Independent replay matched all 15 backend TRX hashes and all 800 entries in the declared before and after source inventories. Those inventories bind the two observed states. [Gate evidence](../../.artifacts/experiments/tester-package-checkpoint4-gates-2026-11-11-v2/)

The freezer captured 232 package source files, five browser assets, and 796 release payload inputs. The payload inputs comprised 792 documentation files, three packaging scripts, and the Angular license. The manifest identifies the checkpoint as a dirty working tree based on HEAD `f6f49ffb06c34e889f4f66b0e97f91882d3d4205`. The source inventory SHA-256 is `c02e411a8e652bf54b0082eb9fb6b4665294ab23e79b77a351041bd1c5556f25` and the payload manifest SHA-256 is `f7646296db5f94b351564d00135fe34cf61baac7a2a2ca3837e2ac15c8e175cd`. [Frozen inputs and custody evidence](../../.artifacts/experiments/tester-package-checkpoint4-frozen-inputs-2026-11-11/)

## Offline build and archive

The .NET 10.0.301 SDK completed six owned stages, one restore and one framework-dependent publish each for CLI, API, and Worker. The independent build closure matched all 168 runtime files by relative path, mode, size, and SHA-256. Observer session 58767 exited 0 with the owned process group absent. The closure SHA-256 is `bafc030c3ba761bda3d819a591aec7e79f0f997d0e615830aa93fc7e67493ffd`. The offline qualification covers the selected host SDK, local package cache, and SDK library packs. [Build evidence](../../.artifacts/experiments/tester-package-checkpoint4-build-work-2026-11-11/)

Finalizer session 64092 exited 0. A separate staging replay rehashed all **994 manifest-listed payload files** (863,755,059 bytes), including the runtime, browser, documentation, license, and notice files. Independent archive verifier session 23675 also exited 0 and matched all **995 archive files including the release manifest**, with gzip CRC verification through EOF.

- The archive is 249,162,806 bytes with SHA-256 `400fad86ca7b393298f8ee64c64e88bed72516c503869078ca90a14874b8a6a8`. [Checkpoint 4 archive](../../.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint4/leviathantext-disposable-osx-arm64-checkpoint4.tar.gz)
- The release manifest SHA-256 is `d118d5ecc5b44a657986f7920d46d8d235744c3749d43cdc4f162f6b7eb55a66` and the seal receipt SHA-256 is `f34b9f1d598d23e216a8b5433b3e01ae249a462749ecdf92bf05c27c475f071c`. [Package and seal evidence](../../.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint4/)
- The independent archive receipt SHA-256 is `68889726fcbc90e23405da902496dbcf2fa1b0de5b1f5b45b41fd0348cb637c6`. [Independent archive receipt](../../.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint4/independent-seal.json)

The third-party inventory binds three packaged runtime dependency manifests, 16 NuGet packages, and six retained notice files totaling 168,239 bytes. Fourteen packages are flagged for review. The inventory SHA-256 is `9e4b458880deac979bf9c11333d9d3279af514ec0bfb1a709ea56388d493b098`. This inventory records dependency and notice evidence. Complete native SBOM coverage, package signature verification, and dependency clearance remain open.

[Independent native byte custody](checkpoint4-native-package-custody-2026-11-11.md)
matched all 33 shipped copies of 11 dynamic libraries to their exact
members in five local NuGet archives and verified all 23 sealed
supplemental notice files. The 14 review flags were unchanged.

## Packaged smoke

The archive-bound smoke matched four owned children (CLI create, CLI list, API, and Worker), six loopback HTTP requests, and 24 closed result files. Observer session 7752 and the independent closure replay both exited 0. The replay confirmed process group 8831 was absent and the generated SQLite file retained SHA-256 `1fa5d2a9c0f66095afd4e93285a26da13b5fec662a6d0be4bfdf81360ef27bd4`. The external exit receipt binds the same archive, release manifest, and seal receipt, and has SHA-256 `a554155f7aa40455047f01a864391c089f62b7f4ac148aaf83d8fe17fb2eb4d5`. [Packaged smoke closure](../../.artifacts/experiments/tester-package-checkpoint4-smoke-work-2026-11-11/external-smoke-exit.json)

The [separate pinned update and rollback rehearsal](tester-package-checkpoint4-rollback-independent-2026-11-11.md) installed C3, updated to C4, refused a wrong digest, and restored the exact C3 tree while retaining the exact C4 tree. All seven child receipts matched, and the generated SQLite canary in its separate path stayed byte-identical.

The [packaged editor ancestry proof](checkpoint4-browser-current-diplomatic-revision-2026-11-11.md) used the same sealed API and frontend with private headless Chrome. One Save used the declared current revision as its parent despite a newer historical sibling. Independent replay matched the closed native state and confirmed one version increment.

The package requires a matching .NET 10 runtime. This checkpoint covers local generated fixtures. Tester installation, other RIDs, and release approval remain outside the completed evidence.
