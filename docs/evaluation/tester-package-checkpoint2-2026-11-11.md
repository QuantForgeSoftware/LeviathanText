# Disposable macOS arm64 package, checkpoint 2

This is a local tester candidate frozen at 3,134 backend passes,
18 intentional exclusions, and 880 frontend passes plus the production
build. The source checkpoint holds 224 compiled inputs and five
browser files. A separate freeze retains 705 packaging inputs, including
the documentation, browser license notice and sealing scripts. Later
workspace edits do not change these files.

The offline build used the installed .NET 10.0.301 SDK, the existing
package cache, an explicit empty local feed, and a temporary NuGet
configuration that clears other package sources. All six restore/publish
stages exited zero. The independent observer bound actual owner exit,
the exact 166 compiled files, stage receipts and group absence. A
second census found the owner, launcher and six recorded child IDs
absent. The SDK and complete local cache are not separately pinned as
reproducible toolchain inputs; the compiled output is pinned.

The archive contains 901 payload files plus the manifest. An independent
streamed replay matched all 902 files, each size, mode and SHA-256, with
the release directory and its manifest. The archive is 248,953,668 bytes.

- Archive SHA-256: `1ae80a46fc86bc2500157966018881bbb1a5dc0b8fc360d5a58cd29f12706f4e`
- Manifest SHA-256: `5573c2ccd050eb7a67d8dd3e3f3e06ec364eceafcb35842fd1dd11ebf699e827`
- Source checkpoint SHA-256: `607aeba3c1382f241507c3d96fefa11b36b0922e444709568350fd463378048c`

The source, archive and receipts are under
`.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint2/`.
The actual packaged smoke passed. The exact API, packaged UI index,
served JavaScript, project list, noop submission and completed-job
requests returned six HTTP 200 responses. The served index and
JavaScript matched the sealed package. Immutable SQLite replay matched
one generated project at version 1 and one completed noop with the
exact durable artifact; database bytes remained unchanged during replay.
All four packaged children exited zero and were reaped inside the held
launcher group. The independent observer and second exact census bound
actual exit and absence. The smoke terminal SHA-256 is
`7de9aba6639fc3ba28824cdf0f55281fe8b712c948866cc90854eb52758a4b6d`.

The current installer also accepted this exact manifest in a fresh
disposable prefix. All 901 payload files and the manifest matched,
the installed wrappers were executable, and the separate canary store
remained byte-identical. The owned installer exited zero and its group
was independently absent. Receipts:
`.artifacts/experiments/tester-package-checkpoint2-installed-source-2026-11-11/`.

Nothing has been installed for a tester or published. Browser acceptance,
other architectures, model qualification, and the existing advisory and
notice review remain open.
