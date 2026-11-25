# Generated IIIF import and overlap CLI round trip

Six actual CLI commands used a fresh generated store: create the
project, import two local IIIF manifests, audit overlap as JSON and
CSV, and export the native bundle. Each manifest declared a distinct
manifest and image ID, the same canvas ID, the same rights URI, and
its own attribution. The fixture image URLs were inert and no images
were fetched.

Native reload preserved the per-capture canvas mapping, exact manifest
IDs, the distinct attribution, and the declared rights URI as object
metadata. The JSON and CSV audits agreed on one shared canvas finding
with two exact surface/capture scopes. Neither common rights nor
unavailable image checksums generated another row. This verifies the
declared metadata only; no permission or pixel identity is established.

The SQLite versions were 1, 2, 3, 3, 3, 3. The last four snapshots and
the final store were byte-identical. The 30-file bundle matched the
native graph and did not include image payloads. The independently
replayed receipt matched all 22 retained files, six actual CLI exit
codes, and the launcher closure. A separate exact census found all
recorded process IDs and the group absent.

The proof covers the frozen macOS arm64 CLI and .NET 10.0.9 runtime,
with 164 CLI and 188 framework files pinned. It predates the separate
CLI wording update for attribution and declared rights. No real
collection, remote image retrieval, deployment, or model work ran.
Evidence:
`.artifacts/experiments/cli-iiif-overlap-proof-2026-11-11/`.
