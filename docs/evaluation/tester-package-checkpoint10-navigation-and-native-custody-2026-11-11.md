# Checkpoint 10 package navigation and native dependency custody

Read-only replay of the sealed macOS arm64 package resolved 121 scoped
local link occurrences across 72 target paths. All requested heading
anchors and both paths in the generated README resolved. The checked
paths included the tester and operator guides, the two latest frozen
handoff sections, and the included checkpoint 9 summary, rollback,
browser and navigation reports. The final README, manifest and payload
input digest matched the frozen preflight.

The navigation replay matched exact bytes, lengths and modes for 19
selected documents across the tar archive, unpacked package and release
manifest. It found all 1,076 expected members, including the manifest.
The separate seal verification checked every member's bytes and read
gzip to the final CRC. The navigation replay preserved the archive and
seal bytes.

The native dependency replay matched checkpoint 4's full member-level
receipt, with the manifest identity updated for checkpoint 10. All 33
shipped dynamic library copies in the CLI, API and Worker matched 11
distinct members from five cached NuGet archives. The selected
`osx-arm64` manifests declared the same members. The runtime inventory,
the supplemental catalog's 11 exact package identities and all 23
listed notice files matched. All 14 review flags remain.

| Evidence | SHA-256 |
| --- | --- |
| Archive, 249,243,325 bytes | `8ceec647fe66c9f7ef037e29c64436ecb2f76b50e180db528b44bf55459364d2` |
| Release manifest | `bf03954b4c41090b0c458210bc592c087ec14ce4c270fae72a76d9ee1eaed948` |
| Independent seal | `48b2a6e6ba7c9093ba6a3bb16bc51d5a4c72ccdad4c3b5269bd00cf94cb1665d` |
| Navigation receipt | `2e0e52970048065e795878aca3790791b132bfb7dbb7d7416fca452758a874e5` |
| Native continuity receipt | `a111e011d9e52a7641d126f7c7926d7b94d42614625d196894e1a33beb66d557` |
| Original checkpoint 4 custody receipt | `1fa9498b462117ca055ccacc162d8684504768d89ac835323264a48f08847101` |

Both replay tools exited zero. Their source, controls and receipts
are retained under
`.artifacts/experiments/tester-package-checkpoint10-navigation-source-2026-11-11/`
and
`.artifacts/experiments/tester-package-checkpoint10-native-custody-source-2026-11-11/`.
External links and checkout-only evidence references were outside the
navigation scope. The checks made no downloads and started no application,
installer or tester workflow. Native dependency enumeration, package
signature verification, advisory clearance and redistribution approval
remain open.
