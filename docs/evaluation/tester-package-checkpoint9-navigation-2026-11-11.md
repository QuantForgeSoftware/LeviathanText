# Checkpoint 9 packaged operator navigation

Read-only replay of the sealed macOS arm64 package resolved all 111
scoped local link occurrences across 66 target paths. This includes
the known issues, packaging guide, tester checklist and manual,
operations guide, tester-environment handoff and the 03:52 checkpoint 8
handoff section. Requested heading anchors resolved, and both
document paths in the generated README pointed to packaged files.
The frozen preflight and sealed navigation results agreed exactly.

The archive contained all 1,068 expected members, including its
manifest. The navigation replay matched bytes, SHA-256, sizes and
modes for 15 selected documents across the archive, unpacked package
and manifest. The selected documents included the checkpoint 8
geometry Save and region-order download reports. The separate seal
verification checked all 1,068 files and read gzip through the final
CRC. The archive and seal bytes stayed unchanged during replay.

| Evidence | SHA-256 |
| --- | --- |
| Archive, 249,258,770 bytes | `7dd2b7923e4a4028e3bdab3f08225850e1a1725c074f692e3b08be492d987329` |
| Release manifest | `00863c807c80bd3c08b22e77b3f475754903163a1f3b9451b4fdaf40bd62b6f8` |
| Independent seal | `884d74c46d8fd7e43099df602adc2cce42dd8d3cc4e8efd423cae59e31dc6385` |
| Navigation receipt | `d20623babd157cd87952c8888f02fb023b2744fddd4852aab43f0d9c69450220` |

The receipt and five preflight controls are retained in
`.artifacts/experiments/tester-package-checkpoint9-navigation-source-2026-11-11/`.
The scope covers inline local paths and heading fragments in the named
operator documents. External destinations, fenced examples and
checkout-only evidence references in code spans were outside scope.
The replay started no application or installer and made no changes to
the package.
