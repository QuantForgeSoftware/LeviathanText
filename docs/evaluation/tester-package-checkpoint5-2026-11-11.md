# Disposable tester package checkpoint 5

November 11, 2026

Checkpoint 5 passed the audited source gates, offline package build,
independent archive verification, and packaged smoke. The separate
generated rollback and mounted CSV checks also passed. The archive
is a local disposable tester candidate for macOS arm64.

## Gates and frozen inputs

The final source gate recorded **3,426 backend passes and 18 NotExecuted** across 15 suites, a zero-warning and zero-error backend build, **928 headless Angular passes**, and a successful Angular production build. The observed stage sessions were 87778, 61348, and 45389, each with exit 0. The detached replay rehashed all 15 TRX files and verified all 803 declared source rows matched between the before and after inventories. This custody covers the observed endpoints of the declared source scope. [Gate evidence](../../.artifacts/experiments/tester-package-checkpoint5-gates-2026-11-11/)

The freezer captured 232 package source files, five browser assets, and 811 payload inputs including 807 documentation files, three packaging scripts, and the Angular license. The source snapshot SHA-256 is `bdc220d4f6229c52af870e4967e56803994cf0be6d378a059b39416460be6b84`. The payload input inventory SHA-256 is `dfbf469a7931771b16bb4b4cf6a6ed8c7512d71dcbe2488a4ef348800e5c1ad1`, and the freezer receipt SHA-256 is `505a9aa0cc5ada8df47bcf969c4e693fd74d9135f30e49d6cf8d7cb0b92ab2de`. [Frozen inputs](../../.artifacts/experiments/tester-package-checkpoint5-frozen-inputs-2026-11-11/)

## Offline build and archive

The .NET 10.0.301 SDK completed six owned stages, one restore and one framework-dependent publish each for CLI, API, and Worker. Observer session 64651 exited 0 in chunk 3a9c81 and confirmed the owned process group was absent. Independent build closure SHA-256 `ac17f8d6bb778753d7a06873e896ebf19701a0638d3c59e2ab49b46b79f983ef` binds all 168 runtime files by relative path, mode, size, and SHA-256. This build used the retained local SDK and package cache. [Build evidence](../../.artifacts/experiments/tester-package-checkpoint5-build-work-2026-11-11/)

Finalizer session 83263 exited 0 in chunk adb4da. Detached staging replay matched all **1,009 payload files** (863,806,981 bytes) by path, mode, size and SHA-256. It reconciled the staged runtime with the independent build closure and its original files, and joined browser files, docs, and licenses to the frozen inputs. Two earlier detached replay attempts stopped on assertion mistakes in the replay code involving the terminal's byte field and the shape of the notice review list. Their source is retained. The corrected replay exited 0 against the same package. [Detached staging replay](../../.artifacts/experiments/tester-package-checkpoint5-detached-staging-2026-11-11/)

Independent archive verifier session 96300 exited 0 in chunk c2ad61. It matched all **1,010 archive files including the release manifest** and checked gzip CRC through EOF.

[A separate deterministic sealing check](tester-package-checkpoint5-deterministic-seal-2026-11-11.md)
copied the exact payload with different timestamps and reproduced
both the full archive and the release manifest byte for byte.

- The archive is 249,180,464 bytes with SHA-256 `fd0af5cbca60a1f0d1d6eb58536a8379b030a67b8150bff13d3d1952b9d42daf`. [Checkpoint 5 archive](../../.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint5/leviathantext-disposable-osx-arm64-checkpoint5.tar.gz)
- The release manifest SHA-256 is `f67e698921a2b4cb5c211fb21b3faeeb62dea15b2058d981b411e69f32c2ec64`. The seal receipt SHA-256 is `4b68bcbc1be48573b6c1dcd8818ba44b74484fbae9d782b91e1271a09bf9632f`. [Package and seal evidence](../../.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint5/)
- The independent archive receipt SHA-256 is `ebd0914bd335cc8d01ee70cecd0eaed877a4e2a48e0a6f55a56a6bf437e87a1f`. [Independent archive receipt](../../.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint5/independent-seal.json)

The third-party inventory binds three runtime dependency manifests, 16 NuGet packages, and six retained notice files totaling 168,239 bytes. Fourteen packages are flagged for review. The inventory SHA-256 is `9e4b458880deac979bf9c11333d9d3279af514ec0bfb1a709ea56388d493b098`. Complete native SBOM coverage, package signature verification, and dependency clearance remain open.

## Packaged smoke

The archive-bound smoke matched four owned children (CLI create, CLI list, API, and Worker), six loopback HTTP requests, and 24 closed result files. Observer session 79221 exited 0 in chunk b0e21d and the independent closure replay exited 0 in chunk 5a4972. The replay confirmed process group 27330 was absent and the generated SQLite file retained SHA-256 `517113d8491e3d2259ecd5eb4f0b8d74dda449c0face604c59eb47219ac00891`. The external exit receipt binds the same archive, release manifest and seal receipt, and has SHA-256 `70e43edb312a5d5f6923126236dd96f8d9594b22a522217b87dc86690186708d`. [Packaged smoke closure](../../.artifacts/experiments/tester-package-checkpoint5-smoke-work-2026-11-11/external-smoke-exit.json)

The [separate pinned update and rollback](tester-package-checkpoint5-rollback-independent-2026-11-11.md)
matched all seven calls. It refused the wrong manifest digest without
moving either tree, restored all 999 checkpoint 4 install files, and
retained all 1,014 checkpoint 5 install files. The generated SQLite
canary stayed byte-identical.

The [mounted CSV proof](checkpoint5-browser-partial-line-text-import-2026-11-11.md)
used the same sealed API and production browser assets. One upload
committed one revision, stopped on the denied logical record, and
left two later records unattempted. The file stayed selected and the
browser sent no retry or access reprobe. Independent replay matched
the single native change and process closure.

The [mounted expansion acknowledgement proof](checkpoint5-browser-expansion-link-acknowledgement-2026-11-11.md)
also passed. A controlled local browser fixture changed only the
delivered acknowledgement of the second legitimate write. The
client retained the exact partial form and blocked further action.
Independent native replay verified both intended commits.

The [separate first-write acknowledgement proof](checkpoint5-browser-expansion-first-acknowledgement-2026-11-11.md)
substituted only the layer in the delivery of the first write. The
browser kept the exact form locked as unknown and never sent the
annotation link; the generated native store contained one new L2
revision and no annotation.

The package requires a matching .NET 10 runtime. Evidence covers
local generated fixtures. Tester installation, other RIDs, and
release approval remain outside this completed evidence.
