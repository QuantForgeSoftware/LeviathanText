#!/usr/bin/env python3
"""Stage an exact local release manifest into a fresh owned directory."""
import argparse
from contextlib import nullcontext
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import stat

MANIFEST = "release-manifest.json"
INSTALL_FILES = {"INSTALL.txt", "bin/leviathan", "bin/leviathan-api", "bin/leviathan-worker"}
MAX_MANIFEST = 2 * 1024**2
MAX_FILES = 8192
MAX_FILE = 1024**3
MAX_BYTES = 4 * 1024**3
SHA = re.compile(r"[0-9a-f]{64}")


class InvalidRelease(ValueError):
    pass


def require(test, reason):
    if not test:
        raise InvalidRelease(reason)


def no_duplicates(pairs):
    result = dict(pairs)
    require(len(result) == len(pairs), "duplicate manifest property")
    return result


def open_regular(path):
    fd = os.open(path, os.O_RDONLY | os.O_NONBLOCK | os.O_NOFOLLOW)
    stream = os.fdopen(fd, "rb")
    if not stat.S_ISREG(os.fstat(stream.fileno()).st_mode):
        stream.close()
        raise InvalidRelease("non-regular package member")
    return stream


def manifest(source, expected_sha256=None):
    with open_regular(source / MANIFEST) as stream:
        raw = stream.read(MAX_MANIFEST + 1)
    require(len(raw) <= MAX_MANIFEST, "manifest byte limit")
    if expected_sha256 is not None:
        require(SHA.fullmatch(expected_sha256), "expected manifest digest must be 64 lowercase hex digits")
        require(hashlib.sha256(raw).hexdigest() == expected_sha256, "manifest digest differs from expected package")
    document = json.loads(raw, object_pairs_hook=no_duplicates)
    require(type(document) is dict and document.get("product") == "LeviathanText"
            and type(document.get("files")) is list
            and 0 < len(document["files"]) <= MAX_FILES, "manifest schema")
    rows = {}
    total = 0
    for row in document["files"]:
        require(type(row) is dict and {"path", "bytes", "sha256"} <= row.keys(), "manifest member schema")
        name = row["path"]
        require(type(name) is str and 0 < len(name) <= 1024 and "\\" not in name
                and all(ord(c) >= 32 and ord(c) != 127 for c in name), "manifest member path")
        path = PurePosixPath(name)
        require(not path.is_absolute() and path.parts and ".." not in path.parts
                and str(path) == name and name != MANIFEST and name not in rows, "unsafe or duplicate member path")
        size, digest = row["bytes"], row["sha256"]
        require(type(size) is int and 0 <= size <= MAX_FILE and type(digest) is str and SHA.fullmatch(digest),
                "manifest member size or digest")
        mode = row.get("mode")
        require("mode" not in row or type(mode) is int and 0 <= mode <= 0o777, "manifest member mode")
        total += size
        require(total <= MAX_BYTES, "package byte limit")
        rows[name] = (size, digest, mode)
    for entry in ("cli/LeviathanText.Cli", "api/LeviathanText.Api", "worker/LeviathanText.Worker", "web/index.html"):
        require(entry in rows, "missing required packaged executable or web entry")
    return raw, rows


def file_inventory(source):
    directories = [source]
    files = set()
    count = 0
    while directories:
        directory = directories.pop()
        with os.scandir(directory) as entries:
            for entry in entries:
                count += 1
                require(count <= MAX_FILES * 2, "package inventory limit")
                path = Path(entry.path)
                kind = entry.stat(follow_symlinks=False).st_mode
                if stat.S_ISDIR(kind):
                    directories.append(path)
                else:
                    require(stat.S_ISREG(kind), "package contains a link or special file")
                    files.add(path.relative_to(source).as_posix())
    return files


def check_members(source, rows, destination=None):
    for name, (size, expected, mode) in sorted(rows.items()):
        target = destination / name if destination is not None else None
        if target is not None:
            target.parent.mkdir(parents=True, exist_ok=True)
        with open_regular(source / name) as incoming:
            metadata = os.fstat(incoming.fileno())
            actual_mode = stat.S_IMODE(metadata.st_mode)
            require(metadata.st_size == size and (mode is None or mode == actual_mode), "package member metadata differs")
            digest = hashlib.sha256()
            remaining = size
            with (target.open("xb") if target is not None else nullcontext()) as outgoing:
                while remaining:
                    chunk = incoming.read(min(1024**2, remaining))
                    require(chunk, "package member truncated during staging")
                    if outgoing is not None:
                        outgoing.write(chunk)
                    digest.update(chunk)
                    remaining -= len(chunk)
                require(not incoming.read(1) and digest.hexdigest() == expected, "package member bytes differ from manifest")
        if target is not None:
            target.chmod(actual_mode & 0o777)


def check_inventory(source, names):
    require(file_inventory(source) == names, "package inventory differs from manifest")


def check_manifest_unchanged(source, raw):
    with open_regular(source / MANIFEST) as stream:
        require(stream.read(MAX_MANIFEST + 1) == raw, "manifest changed during staging")


def stage(source, destination, expected_sha256=None):
    require(source.is_dir() and not source.is_symlink(), "package root must be a regular directory")
    raw, rows = manifest(source, expected_sha256)
    names = set(rows) | {MANIFEST}
    check_inventory(source, names)
    destination.mkdir()
    check_members(source, rows, destination)
    with (destination / MANIFEST).open("xb") as target:
        target.write(raw)
    check_inventory(source, names)
    check_manifest_unchanged(source, raw)


def verify_installed(source, expected_sha256):
    require(expected_sha256 is not None, "installed verification requires a trusted manifest digest")
    require(source.is_dir() and not source.is_symlink(), "package root must be a regular directory")
    raw, rows = manifest(source, expected_sha256)
    require(not (set(rows) & INSTALL_FILES), "installer file overlaps manifest payload")
    names = set(rows) | {MANIFEST} | INSTALL_FILES
    check_inventory(source, names)
    check_members(source, rows)
    check_inventory(source, names)
    check_manifest_unchanged(source, raw)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("package", type=Path)
    parser.add_argument("destination", type=Path, nargs="?")
    parser.add_argument("--manifest-sha256")
    parser.add_argument("--verify-installed", action="store_true")
    args = parser.parse_args()
    if args.verify_installed == (args.destination is not None):
        parser.error("choose a staging destination or --verify-installed")
    try:
        if args.verify_installed:
            verify_installed(args.package, args.manifest_sha256)
        else:
            stage(args.package, args.destination, args.manifest_sha256)
    except InvalidRelease as error:
        parser.exit(1, f"release staging refused: {error}\n")
    except (OSError, ValueError, RecursionError):
        parser.exit(1, "release staging refused: unreadable package, manifest or staging destination\n")


if __name__ == "__main__":
    main()
