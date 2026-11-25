# Disposable tester package checkpoint 6

November 11, 2026

Checkpoint 6 passed the source gates, offline build, independent
archive check and packaged smoke. It is a local macOS arm64
disposable candidate. Separate generated rehearsals have their
own execution evidence.

The source gates recorded **3,488 backend passes**, 18 intentionally
not executed, zero build warnings or errors, **946 frontend passes**,
and a 497.48 kB production bundle. The before and after inventories
matched all 807 declared files. The backend, browser test and build
tool sessions were 1663, 72768 and 61742. The freezer copied 232
build source files, five browser assets and 834 payload inputs;
independent replay matched the paths, modes, lengths and SHA-256
of every copy.

The pinned .NET 10.0.301 host completed six restore and publish
stages with the local package cache and an empty feed. Observer
session 8591 exited zero. The independent replay matched all 168
published runtime files and the recorded owner, launcher and build
processes were absent. The runtime closure SHA-256 is
`3fc9352ef404870eec37ed1c6250871e92c719a9650a713ac40c98370ae0f471`.
The gate covers the declared source and selected local SDK and cache.

The finalizer exited zero in session 53093. The package has 1,032
manifest-listed payload files (863,886,952 bytes). A separate
archive replay matched all **1,033 files including the manifest**
by path, length, mode and digest, and checked gzip through EOF.

- Archive: [leviathantext-disposable-osx-arm64-checkpoint6.tar.gz](../../.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint6/leviathantext-disposable-osx-arm64-checkpoint6.tar.gz), 249,211,567 bytes, SHA-256 `81b679c289d29dff7f653ff192f4dafce33d6be631c720f80be061d65f744a3f`.
- Release manifest SHA-256: `459901cee330f13184e3c8b15fb6b7981bda72987aefde21c45db4e63eee98fd`.
- Seal receipt SHA-256: `3837d15a9810b454ae7bc7aa21b08f12bb1aa6dfbeab9cb6c97e5910291909dc`.
- Independent archive receipt SHA-256: `d0af93150022650283171b2dbb1a64ef107a11b7c20401971df5fee1dd431657`.

The offline inventory retained six notice files for the
declared 16-package inventory, with 14 packages flagged for review.
This evidence does not clear dependency advisories, verify package
signatures or provide a complete native SBOM. A matching .NET 10
runtime is required.

The packaged CLI, API and Worker smoke matched four owned child
calls, six loopback requests and 24 closed result files. Observer
session 72892 exited zero and a separate replay confirmed the
generated noop, unchanged closed SQLite digest, and group 50393
absent. The external receipt SHA-256 is
`1c357f5f89c655a38b8466a98a8625d7edb6c4e29ee9a06c0894a12b78c21432`.

The [mounted retraction proof](checkpoint6-browser-retraction-acknowledgement-2026-11-11.md)
passed against the sealed API and frontend. A wrong target in the
delivered response kept the original editor and journal unknown
with no retry. The exact native ledger recorded the one genuine
retraction against its original target.

The [generated review packet round trip](review-packet-c6-roundtrip-2026-11-11.md)
verified real CSV record separators, exact displayed revision IDs,
and a multiline note. Preview and apply both refused the row whose
reading had changed. Apply recorded exactly one decision on the
still-current row.

The [pinned update and rollback rehearsal](tester-package-checkpoint6-rollback-independent-2026-11-11.md)
refused the wrong digest before any move, restored all 1,014 C5
install files, retained all 1,037 C6 install files, and preserved
the separate generated SQLite canary byte for byte.

The [exact gate and source receipts](../../.artifacts/experiments/tester-package-checkpoint6-gates-2026-11-11/)
and [sealed package evidence](../../.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint6/)
are retained locally. This package was not installed on a tester
machine or deployed.
