# Checkpoint 4 native package and notice custody

An independent offline pass matched all 33 shipped dynamic library
copies in the sealed checkpoint 4 CLI, API and Worker to their exact
NuGet archive members. The 11 distinct members came from five pinned
NuGet archives: PDFium macOS, LibTorch CPU macOS arm64, SkiaSharp
NativeAssets macOS, SQLitePCLRaw native SQLite and TorchSharp.
The selected `osx-arm64` dependency manifests declared the same
members for all three components. File lengths, modes and SHA-256
also matched the sealed release manifest. The verifier found no
additional `.dylib` files in those component trees.

The same pass matched the sealed supplemental notice catalog's
11 exact package identities to the runtime inventory by NuGet archive
length, SHA-256 and nuspec SHA-256. It rehashed all 23 listed
supplemental files against both the catalog and release manifest.
The runtime inventory's 14 review flags remain in force.

The read-only verifier exited zero in chunk `bb784a`. Its source
SHA-256 is `0df1f4ccdf51443793740c66058799059addfd46d8053b0c414fb69e25eaa568`;
the full member-level receipt is
`1fa9498b462117ca055ccacc162d8684504768d89ac835323264a48f08847101`.
Both are retained under
`.artifacts/experiments/checkpoint4-native-package-custody-2026-11-11/`.

This is byte custody for the named package. It does not enumerate
dependencies embedded inside those native libraries, verify package
signatures, clear advisories or establish redistribution approval.

A separate read-only continuity check matched all 33 library copies,
the same runtime inventory and all 23 supplemental notice files in
sealed checkpoint 5. Its receipt SHA-256 is
`bac02c8c7e04694c0ba2f144a0cdb2090ee5cd9d3b6bff1e4f99137c9ce93758`.
