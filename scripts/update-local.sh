#!/usr/bin/env bash
# Update an existing single-user local install with an atomic backup/rollback point.
# Usage: scripts/update-local.sh [prefix] [--package <release-directory> [--manifest-sha256 <digest>]]
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PREFIX=""
PACKAGE=""
MANIFEST_SHA=""
usage() {
  echo "usage: scripts/update-local.sh [prefix] [--package <release-directory> [--manifest-sha256 <digest>]]" >&2
  exit 2
}
while (($#)); do
  case "$1" in
    --package)
      [[ -z "$PACKAGE" && $# -ge 2 && -n "$2" && "$2" != --* ]] || usage
      PACKAGE="$2"; shift 2 ;;
    --manifest-sha256)
      [[ -z "$MANIFEST_SHA" && $# -ge 2 && "$2" =~ ^[0-9a-f]{64}$ ]] || usage
      MANIFEST_SHA="$2"; shift 2 ;;
    --*) usage ;;
    *)
      [[ -z "$PREFIX" && -n "$1" ]] || usage
      PREFIX="$1"; shift ;;
  esac
done
[[ -z "$MANIFEST_SHA" || -n "$PACKAGE" ]] || usage
PREFIX="${PREFIX:-$HOME/.leviathantext/app}"
ARGS=("$PREFIX" --update)
if [[ -n "$PACKAGE" ]]; then
  ARGS+=(--package "$PACKAGE")
  if [[ -n "$MANIFEST_SHA" ]]; then
    ARGS+=(--manifest-sha256 "$MANIFEST_SHA")
  fi
fi
# The shared installer verifies the staged candidate before moving the current install.
"$ROOT/scripts/install-local.sh" "${ARGS[@]}"
echo "PASS: updated $PREFIX (rollback: scripts/rollback-local.sh $PREFIX)"
