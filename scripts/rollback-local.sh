#!/usr/bin/env bash
# Roll back an updated local install to its most recent pre-update/backup directory.
# Usage: scripts/rollback-local.sh [prefix] [--list | [--backup <listed-directory>] [--manifest-sha256 <digest>]]
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PREFIX=""
LIST=0
SELECTED=""
MANIFEST_SHA=""
usage() {
  echo "usage: scripts/rollback-local.sh [prefix] [--list | [--backup <listed-directory>] [--manifest-sha256 <digest>]]" >&2
  exit 2
}
while (($#)); do
  case "$1" in
    --list) LIST=1; shift ;;
    --backup)
      if [[ -n "$SELECTED" || $# -lt 2 || -z "$2" || "$2" == --* ]]; then
        usage
      fi
      SELECTED="$2"; shift 2 ;;
    --manifest-sha256)
      [[ -z "$MANIFEST_SHA" && $# -ge 2 && "$2" =~ ^[0-9a-f]{64}$ ]] || usage
      MANIFEST_SHA="$2"; shift 2 ;;
    --*|'') usage ;;
    *)
      if [[ -n "$PREFIX" ]]; then echo "only one install prefix is supported" >&2; exit 2; fi
      PREFIX="$1"; shift ;;
  esac
done
if [[ "$LIST" -eq 1 && ( -n "$SELECTED" || -n "$MANIFEST_SHA" ) ]]; then usage; fi
PREFIX="${PREFIX:-$HOME/.leviathantext/app}"
PREFIX="$(python3 -I -B -c 'import os,sys; print(os.path.abspath(sys.argv[1]))' "$PREFIX")"
PARENT="$(dirname "$PREFIX")"
if [[ -n "$SELECTED" ]]; then
  SELECTED="$(python3 -I -B -c 'import os,sys; print(os.path.abspath(sys.argv[1]))' "$SELECTED")"
fi
if [[ -L "$PREFIX" || ( -e "$PREFIX" && ! -d "$PREFIX" ) ]]; then
  echo "install prefix must be a directory or a fresh path: $PREFIX" >&2
  exit 2
fi

path_identity() {
  python3 -I -B -c 'import os,sys; s=os.stat(sys.argv[1], follow_symlinks=False); print(s.st_dev, s.st_ino)' "$1"
}
move_to_fresh() {
  python3 -I -B -c 'import os,sys; source,target=sys.argv[1:]; sys.exit(1) if os.path.lexists(target) else os.rename(source,target)' "$1" "$2"
}

BACKUPS=()
shopt -s nullglob
for candidate in "$PREFIX".backup-* "$PREFIX".pre-update-*; do
  if [[ ! -L "$candidate" && -d "$candidate" && "${candidate##*-}" =~ ^[0-9]{8}T[0-9]{6}Z$ ]]; then
    BACKUPS+=("$candidate")
  fi
done

if [[ "$LIST" -eq 1 ]]; then
  if [[ "${#BACKUPS[@]}" -eq 0 ]]; then echo "no backups for $PREFIX"; exit 0; fi
  printf '%s\n' "${BACKUPS[@]}"
  exit 0
fi
if [[ "${#BACKUPS[@]}" -eq 0 ]]; then
  echo "no backup found for $PREFIX" >&2
  exit 2
fi

BACKUP=""
LATEST_STAMP=""
AMBIGUOUS=0
for candidate in "${BACKUPS[@]}"; do
  candidate_stamp="${candidate##*-}"
  if [[ "$candidate_stamp" =~ ^[0-9]{8}T[0-9]{6}Z$ && "$candidate_stamp" > "$LATEST_STAMP" ]]; then
    BACKUP="$candidate"
    LATEST_STAMP="$candidate_stamp"
    AMBIGUOUS=0
  elif [[ "$candidate_stamp" == "$LATEST_STAMP" ]]; then
    AMBIGUOUS=1
  fi
done
if [[ -n "$SELECTED" ]]; then
  BACKUP=""
  for candidate in "${BACKUPS[@]}"; do
    if [[ "$candidate" == "$SELECTED" ]]; then BACKUP="$candidate"; break; fi
  done
  if [[ -z "$BACKUP" ]]; then
    echo "selected backup is not a listed recovery point for $PREFIX" >&2
    exit 2
  fi
elif [[ "$AMBIGUOUS" -eq 1 ]]; then
  echo "multiple backups share the latest timestamp; inspect --list before choosing a recovery point" >&2
  exit 2
fi
if [[ -z "$BACKUP" ]]; then
  echo "no timestamped backup found for $PREFIX" >&2
  exit 2
fi
python3 -I -B "$ROOT/scripts/guard-install-store.py" "$PREFIX" "$BACKUP"
ORIGINAL=""
if [[ -d "$PREFIX" ]]; then ORIGINAL="$(path_identity "$PREFIX")"; fi
BACKUP_ID="$(path_identity "$BACKUP")"
KEPT="$PREFIX.failed-$(date -u +%Y%m%dT%H%M%SZ)"
if [[ -n "$ORIGINAL" && ( -e "$KEPT" || -L "$KEPT" ) ]]; then
  echo "retention path already exists: $KEPT" >&2
  exit 2
fi
VERIFY_DIR="$(mktemp -d "${TMPDIR:-/tmp}/lt-rollback.XXXXXX")"
trap 'rm -rf "$VERIFY_DIR"' EXIT
verify_payload() {
  if [[ -n "$MANIFEST_SHA" ]]; then
    python3 -I -B "$ROOT/scripts/stage-release.py" "$BACKUP" --verify-installed --manifest-sha256 "$MANIFEST_SHA"
  fi
}
verify_payload
"$BACKUP/cli/LeviathanText.Cli" --store "$VERIFY_DIR/store.db" project list >/dev/null
verify_payload
python3 -I -B "$ROOT/scripts/guard-install-store.py" "$PREFIX" "$BACKUP"

if [[ -L "$BACKUP" || ! -d "$BACKUP" ]] || [[ "$(path_identity "$BACKUP")" != "$BACKUP_ID" ]]; then
  echo "backup changed during verification: $BACKUP" >&2
  exit 2
fi
if [[ -n "$ORIGINAL" ]]; then
  if [[ -L "$PREFIX" || ! -d "$PREFIX" ]] || [[ "$(path_identity "$PREFIX")" != "$ORIGINAL" ]]; then
    echo "install prefix changed during verification: $PREFIX" >&2
    exit 2
  fi
  if ! move_to_fresh "$PREFIX" "$KEPT"; then
    echo "could not retain current install at $KEPT" >&2
    exit 2
  fi
fi
if ! move_to_fresh "$BACKUP" "$PREFIX"; then
  if [[ -n "$ORIGINAL" ]] && ! move_to_fresh "$KEPT" "$PREFIX"; then
    echo "current install is retained at $KEPT" >&2
  fi
  echo "could not restore $PREFIX from $BACKUP" >&2
  exit 1
fi
if [[ -n "$ORIGINAL" ]]; then echo "current install kept at $KEPT"; fi
echo "PASS: restored $PREFIX from $BACKUP"
