#!/usr/bin/env bash
# Build a reproducible, framework-dependent release directory for one runtime identifier.
# Usage: scripts/package-release.sh [rid] [output-dir]
# Defaults: current SDK RID, .artifacts/releases/<rid>
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
RID="${1:-$(dotnet --info | awk '/^ RID:/{print $2; exit}')}"
OUT="${2:-$ROOT/.artifacts/releases/$RID}"

if [[ -z "$RID" ]]; then
  echo "could not determine a runtime identifier; pass one explicitly (e.g. osx-arm64)" >&2
  exit 2
fi
# Keep the release artifact contract aligned with the qualified native runtime.
if [[ "$RID" != "osx-arm64" ]]; then
  echo "unqualified release runtime: $RID; use osx-arm64 for a verified package" >&2
  exit 2
fi
if [[ -e "$OUT" || -L "$OUT" || -e "$OUT.tar.gz" || -L "$OUT.tar.gz" ]]; then
  echo "refusing to overwrite release directory or archive: $OUT" >&2
  exit 2
fi
COMMIT="$(git -C "$ROOT" rev-parse HEAD)"
DIRTY=false
if [[ -n "$(git -C "$ROOT" status --porcelain)" ]]; then DIRTY=true; fi

echo "== publish ($RID) =="
mkdir -p "$OUT/cli" "$OUT/api" "$OUT/worker" "$OUT/web"
BUILD_LOG="$(mktemp "${TMPDIR:-/tmp}/lt-package-build.XXXXXX")"
trap 'rm -f "$BUILD_LOG"' EXIT
for project in Cli Api Worker; do
  if ! dotnet publish "$ROOT/src/LeviathanText.$project" -c Release -r "$RID" --self-contained false \
    -m:1 -p:UseSharedCompilation=false \
    -o "$OUT/$(echo "$project" | tr '[:upper:]' '[:lower:]')" >"$BUILD_LOG" 2>&1; then
    cat "$BUILD_LOG" >&2
    exit 1
  fi
done

echo "== web =="
if ! ( cd "$ROOT/web" && npx ng build >"$BUILD_LOG" 2>&1 ); then
  cat "$BUILD_LOG" >&2
  exit 1
fi
cp -R "$ROOT/web/dist/web/browser/." "$OUT/web/"
cp "$ROOT/LICENSE" "$ROOT/NOTICE" "$OUT/"
cp -R "$ROOT/docs" "$OUT/docs"
# The root convenience copy needs links relative to the package root; the original
# remains under docs/release with its normal source-relative links.
sed 's#](\.\./#](docs/#g' "$ROOT/docs/release/known-issues.md" > "$OUT/KNOWN-ISSUES.md"

echo "== runtime third-party evidence =="
python3 "$ROOT/scripts/collect-third-party-notices.py" "$OUT" "$OUT/third-party"
cp "$ROOT/web/dist/web/3rdpartylicenses.txt" "$OUT/third-party/angular-browser-licenses.txt"

echo "== independence check =="
if grep -R -q -E --include='*.csproj' --include='*.cs' 'PackageReference Include="[^"]*Kraken|using Kraken|Python\.Runtime|python3' "$ROOT/src"; then
  echo "first-party source references Kraken/Python; refusing to label this package independent" >&2
  exit 1
fi

DOTNET_VERSION="$(dotnet --version)"
cat > "$OUT/README.txt" <<TXT
LeviathanText pilot release
runtime: $RID
commit: $COMMIT
working tree dirty: $DIRTY
dotnet: $DOTNET_VERSION
built: $(date -u +%Y-%m-%dT%H:%M:%SZ)

This is a framework-dependent pilot build. Install the matching .NET runtime first.
  cli/LeviathanText.Cli --help
  LeviathanText__WebRoot="\$PWD/web" api/LeviathanText.Api --urls http://127.0.0.1:5000
      (workspace at http://127.0.0.1:5000/ui; omit WebRoot for API-only)
  worker/LeviathanText.Worker --once
  web/  Angular assets (also usable with any static file server)

Model packages are NOT bundled; train or authorize them separately. No Python or Kraken
runtime is required. See docs/release/packaging.md for supported/untested targets.
The bounded TEI profile schema is docs/contracts/tei-bounded-profile.xsd; official
EpiDoc schemas and dataset/model licenses remain separate.
Runtime package metadata and exact available upstream notices are under third-party/,
including Angular's browser-license output. Inventory review flags remain unresolved
where upstream/native-component notice coverage needs verification.
TXT

echo "== seal manifest and archive =="
python3 -I -B "$ROOT/scripts/seal-release.py" "$OUT" "$OUT.tar.gz" "$RID" "$COMMIT" "$DOTNET_VERSION" "$DIRTY"
echo "== done =="
echo "directory: $OUT"
echo "archive:   $OUT.tar.gz"
