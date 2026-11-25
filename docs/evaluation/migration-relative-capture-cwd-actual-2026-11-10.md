# Actual CLI proof of relative capture resolution

Four generated bundle exports completed with the same absolute SQLite store path and two explicit working directories. Independent read-only review confirmed tool exit zero, the four child reaps, absent runner group, all 375 registered pins and all 14 closed result files. Root recorded 2.678 seconds within the 60-second envelope. The original and working databases were byte-identical, and both project rows remained at version 1. Each project's two bundles contained identical native JSON, including the relative path `assets/page.png` and original checksum.

| Recorded checksum | Working directory A | Working directory B |
| --- | --- | --- |
| SHA-256 of image A | Exact image A included | Image omitted with `cap-relative: source image checksum mismatch` |
| Legacy unavailable | Exact image A included | Different image B included |

This confirms that the CLI bundle export resolves the legacy path against the process working directory. An absolute `--store` argument does not set the image base. For a migration, record the original working directory and exact relative spelling before moving the store, then verify raw image bytes independently of the CLI exit code. The known-checksum mismatch still exits zero and records the omission inside the ZIP. A successful legacy export can contain different bytes under the same native path, so operator review needs an independently recorded digest before treating it as an exact recovery copy. Remote paths and other entry points remain outside this proof.

The independent receipt is `.artifacts/experiments/relative-capture-path-cli-source-2026-11-10/independent-actual-review-v1.json` with SHA256 `fae47928ae6240161a56e708411aa73b2da39d1609ae45216af49ad674dcda0a`. It binds terminal SHA256 `15f87a39f02484cea2a7d23d0dac1abf718218b9fe25200c535e9dc06a3e0b03` and root observation SHA256 `ca5f760301ff55cebb6f5969dff98e1ba7dce89a727d1f5d3bad861990ec96bb`. No CLI ran during independent review.
