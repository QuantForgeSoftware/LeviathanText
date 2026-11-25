#!/usr/bin/env bash
# Install a single-user local LeviathanText stack under a prefix, with CLI/API/worker wrappers.
# Usage: scripts/install-local.sh [prefix] [--force | --update] [--package <release-directory> [--manifest-sha256 <digest>]]
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PREFIX=""
PACKAGE=""
MANIFEST_SHA=""
FORCE=0
UPDATE=0
usage() {
  echo "usage: scripts/install-local.sh [prefix] [--force | --update] [--package <release-directory> [--manifest-sha256 <digest>]]" >&2
  exit 2
}
while (($#)); do
  case "$1" in
    --force)
      [[ "$FORCE" -eq 0 ]] || usage
      FORCE=1; shift ;;
    --update)
      [[ "$FORCE" -eq 0 ]] || usage
      FORCE=1; UPDATE=1; shift ;;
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
if [[ -L "$PREFIX" || ( -e "$PREFIX" && ! -d "$PREFIX" ) ]]; then
  echo "install prefix must be a directory or a fresh path: $PREFIX" >&2
  exit 2
fi
python3 -I -B "$ROOT/scripts/guard-install-store.py" "$PREFIX"
if [[ "$UPDATE" -eq 1 && ! -x "$PREFIX/bin/leviathan" ]]; then
  echo "no existing install at $PREFIX; use scripts/install-local.sh" >&2
  exit 2
fi
if [[ -e "$PREFIX" && "$FORCE" -ne 1 ]]; then
  echo "refusing to overwrite $PREFIX; pass --force to replace" >&2
  exit 2
fi
path_identity() {
  python3 -I -B -c 'import os,sys; s=os.stat(sys.argv[1], follow_symlinks=False); print(s.st_dev, s.st_ino)' "$1"
}
move_to_fresh() {
  python3 -I -B -c 'import os,sys; source,target=sys.argv[1:]; sys.exit(1) if os.path.lexists(target) else os.rename(source,target)' "$1" "$2"
}
ORIGINAL=""
if [[ -d "$PREFIX" ]]; then ORIGINAL="$(path_identity "$PREFIX")"; fi
if [[ "$UPDATE" -eq 1 && -z "$ORIGINAL" ]]; then
  echo "install prefix changed before staging: $PREFIX" >&2
  exit 2
fi
PARENT="$(dirname "$PREFIX")"
mkdir -p "$PARENT"
TMP="$(mktemp -d "${TMPDIR:-/tmp}/lt-install.XXXXXX")"
trap 'rm -rf -- "$TMP"' EXIT
STAGE="$(mktemp -d "$PARENT/.lt-install.XXXXXX")"
trap 'rm -rf -- "$TMP" "$STAGE"' EXIT
CANDIDATE="$STAGE/release"

if [[ -n "$PACKAGE" ]]; then
  if [[ -n "$MANIFEST_SHA" ]]; then
    python3 -I -B "$ROOT/scripts/stage-release.py" "$PACKAGE" "$CANDIDATE" --manifest-sha256 "$MANIFEST_SHA"
  else
    python3 -I -B "$ROOT/scripts/stage-release.py" "$PACKAGE" "$CANDIDATE"
  fi
else
  "$ROOT/scripts/package-release.sh" "$(dotnet --info | awk '/^ RID:/{print $2; exit}')" "$TMP/release" >/dev/null
  mkdir "$CANDIDATE"
  cp -R "$TMP/release/." "$CANDIDATE/"
fi
mkdir "$CANDIDATE/bin"

cat > "$CANDIDATE/bin/leviathan" <<'WRAP'
#!/usr/bin/env bash
set -euo pipefail
base="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
exec "$base/cli/LeviathanText.Cli" --store "${LEVIATHAN_STORE:-$HOME/.leviathantext/store.db}" "$@"
WRAP
cat > "$CANDIDATE/bin/leviathan-api" <<'WRAP'
#!/usr/bin/env bash
set -euo pipefail
base="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
export LeviathanText__StorePath="${LEVIATHAN_STORE:-$HOME/.leviathantext/store.db}"
export LeviathanText__WebRoot="$base/web"
exec "$base/api/LeviathanText.Api" "$@"
WRAP
cat > "$CANDIDATE/bin/leviathan-worker" <<'WRAP'
#!/usr/bin/env bash
set -euo pipefail
base="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
exec "$base/worker/LeviathanText.Worker" --store "${LEVIATHAN_STORE:-$HOME/.leviathantext/store.db}" "$@"
WRAP
chmod +x "$CANDIDATE/bin/leviathan" "$CANDIDATE/bin/leviathan-api" "$CANDIDATE/bin/leviathan-worker"

cat > "$CANDIDATE/INSTALL.txt" <<TXT
LeviathanText local install
prefix: $PREFIX

Add $PREFIX/bin to PATH, then:
  leviathan project new <name>
  leviathan import page <projectId> <page.xml>
  leviathan review packet <projectId> <out-dir>
  leviathan-api --urls http://127.0.0.1:5000   # workspace: /ui
  leviathan-worker --once

Store defaults to \$HOME/.leviathantext/store.db; set LEVIATHAN_STORE to override.
This is a single-user/local install; it does not configure SSO or a shared tenant.
Model packages are separate artifacts.
TXT

LEVIATHAN_STORE="$TMP/verification.db" "$CANDIDATE/bin/leviathan" project list >/dev/null
python3 -I -B "$ROOT/scripts/guard-install-store.py" "$PREFIX"
BACKUP=""
if [[ -e "$PREFIX" || -L "$PREFIX" ]]; then
  if [[ "$FORCE" -ne 1 || -L "$PREFIX" || ! -d "$PREFIX" || -z "$ORIGINAL" ]] \
     || [[ "$(path_identity "$PREFIX")" != "$ORIGINAL" ]]; then
    echo "install prefix changed during staging: $PREFIX" >&2
    exit 2
  fi
  BACKUP="$PREFIX.backup-$(date -u +%Y%m%dT%H%M%SZ)"
  if [[ -e "$BACKUP" || -L "$BACKUP" ]]; then
    echo "backup already exists: $BACKUP" >&2
    exit 2
  fi
  move_to_fresh "$PREFIX" "$BACKUP"
fi
if [[ -n "$ORIGINAL" && -z "$BACKUP" ]] || ! move_to_fresh "$CANDIDATE" "$PREFIX"; then
  if [[ -n "$BACKUP" && ! -e "$PREFIX" && ! -L "$PREFIX" ]]; then move_to_fresh "$BACKUP" "$PREFIX"; fi
  echo "could not publish staged install at $PREFIX" >&2
  exit 1
fi
if [[ -n "$BACKUP" ]]; then echo "previous install moved to $BACKUP"; fi
echo "PASS: installed $PREFIX"
