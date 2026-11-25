#!/usr/bin/env python3
"""Write and verify a bounded manifest and deterministic local release archive."""
import argparse
from contextlib import ExitStack
import gzip
import hashlib
import io
import json
import os
from pathlib import Path, PurePosixPath
import runpy
import stat
import tarfile
import tempfile

# Use the installer's limits and admission rules for packages we generate.
_stage = runpy.run_path(str(Path(__file__).with_name("stage-release.py")))
MANIFEST, MAX_MANIFEST, MAX_FILES, MAX_FILE, MAX_BYTES = (
    _stage[key] for key in ("MANIFEST", "MAX_MANIFEST", "MAX_FILES", "MAX_FILE", "MAX_BYTES")
)
open_regular = _stage["open_regular"]
file_inventory = _stage["file_inventory"]


def digest(stream, length):
    hasher = hashlib.sha256()
    remaining = length
    while remaining:
        chunk = stream.read(min(1024**2, remaining))
        if not chunk:
            raise ValueError("package member truncated while hashing")
        hasher.update(chunk)
        remaining -= len(chunk)
    if stream.read(1):
        raise ValueError("package member grew while hashing")
    return hasher.hexdigest()


def allowed_name(name):
    path = PurePosixPath(name)
    return (0 < len(name) <= 1024 and not path.is_absolute() and ".." not in path.parts
            and str(path) == name and "\\" not in name
            and all(32 <= ord(c) != 127 for c in name))


def write_archive(stream, root, rows, manifest_raw):
    with gzip.GzipFile(filename="", mode="wb", fileobj=stream, compresslevel=1, mtime=0) as zipped:
        with tarfile.open(fileobj=zipped, mode="w|", format=tarfile.PAX_FORMAT) as archive:
            for name, row in sorted(rows.items()):
                info = tarfile.TarInfo(name)
                info.size, info.mode = row["bytes"], row["mode"]
                if name == MANIFEST:
                    archive.addfile(info, io.BytesIO(manifest_raw))
                else:
                    with open_regular(root / name) as source:
                        current = os.fstat(source.fileno())
                        if current.st_size != info.size or stat.S_IMODE(current.st_mode) != info.mode:
                            raise ValueError("package member changed while archiving")
                        archive.addfile(info, source)


def verify_archive(stream, expected):
    stream.seek(0)
    seen = set()
    with gzip.GzipFile(fileobj=stream, mode="rb") as zipped:
        with tarfile.open(fileobj=zipped, mode="r|") as archive:
            for member in archive:
                row = expected.get(member.name)
                if (not row or member.name in seen or not member.isfile()
                        or member.size != row["bytes"] or member.mode != row["mode"]):
                    raise ValueError("archive inventory differs from manifest")
                with archive.extractfile(member) as source:
                    if digest(source, member.size) != row["sha256"]:
                        raise ValueError("archive content differs from manifest")
                seen.add(member.name)
        # Drain the generated stream so gzip also validates its footer.
        while zipped.read(1024**2):
            pass
    if seen != expected.keys():
        raise ValueError("archive inventory differs from manifest")


def seal(root, archive, metadata):
    if not root.is_dir() or root.is_symlink():
        raise ValueError("release root must be an ordinary directory")
    root = root.resolve()
    archive = archive.parent.resolve() / archive.name
    manifest = root / MANIFEST
    if os.path.lexists(manifest) or os.path.lexists(archive):
        raise ValueError("manifest or archive destination already exists")
    if archive.is_relative_to(root):
        raise ValueError("archive must be outside the release directory")
    names = file_inventory(root)
    required = {"cli/LeviathanText.Cli", "api/LeviathanText.Api", "worker/LeviathanText.Worker", "web/index.html"}
    if not required <= names or len(names) > MAX_FILES:
        raise ValueError("release inventory missing required entries or exceeds file limit")
    rows = {}
    total = 0
    for name in sorted(names):
        if not allowed_name(name):
            raise ValueError("invalid package member path")
        with open_regular(root / name) as source:
            current = os.fstat(source.fileno())
            mode = stat.S_IMODE(current.st_mode)
            total += current.st_size
            if current.st_size > MAX_FILE or total > MAX_BYTES or mode > 0o777:
                raise ValueError("package member mode or byte limit")
            rows[name] = {"path": name, "bytes": current.st_size, "mode": mode,
                          "sha256": digest(source, current.st_size)}
    raw = (json.dumps({**metadata, "product": "LeviathanText", "files": list(rows.values())},
                      indent=2, sort_keys=True, allow_nan=False) + "\n").encode()
    if len(raw) > MAX_MANIFEST:
        raise ValueError("manifest byte limit")
    rows[MANIFEST] = {"bytes": len(raw), "mode": 0o644, "sha256": hashlib.sha256(raw).hexdigest()}

    # Keep staging files beside their destinations, with exclusive final names.
    with ExitStack() as stack:
        manifest_tmp = stack.enter_context(tempfile.NamedTemporaryFile(dir=root.parent))
        archive_tmp = stack.enter_context(tempfile.NamedTemporaryFile(dir=archive.parent))
        manifest_tmp.write(raw)
        manifest_tmp.flush()
        os.fchmod(manifest_tmp.fileno(), 0o644)
        write_archive(archive_tmp, root, rows, raw)
        archive_tmp.flush()
        verify_archive(archive_tmp, rows)
        if file_inventory(root) != names:
            raise ValueError("release inventory changed while archiving")
        os.fchmod(archive_tmp.fileno(), 0o644)
        os.link(manifest_tmp.name, manifest)
        try:
            os.link(archive_tmp.name, archive)
        except OSError:
            # Only remove the manifest link this operation created.
            if os.path.samestat(os.fstat(manifest_tmp.fileno()), manifest.stat(follow_symlinks=False)):
                manifest.unlink()
            raise
    return len(names), total


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("release", type=Path)
    parser.add_argument("archive", type=Path)
    parser.add_argument("rid")
    parser.add_argument("commit")
    parser.add_argument("dotnet")
    parser.add_argument("dirty", choices=("true", "false"))
    args = parser.parse_args()
    metadata = {"releaseKind": "pilot-framework-dependent", "runtime": args.rid,
                "commit": args.commit, "workingTreeDirty": args.dirty == "true", "dotnetVersion": args.dotnet,
                "pythonRequired": False, "krakenRequired": False, "modelArtifactsBundled": False}
    try:
        count, length = seal(args.release, args.archive, metadata)
    except (EOFError, OSError, ValueError, tarfile.TarError) as error:
        parser.exit(1, f"release sealing refused: {error}\n")
    print(f"{count} files, {length} bytes")


if __name__ == "__main__":
    main()
