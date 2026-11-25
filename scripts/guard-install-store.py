#!/usr/bin/env python3
"""Refuse to move an install tree containing the configured operator store."""

import os
from pathlib import Path
import sys


def spellings(path):
    return {Path(os.path.abspath(path)), Path(path).resolve()}


def identity(path):
    try:
        info = path.stat()
        return info.st_dev, info.st_ino
    except (FileNotFoundError, NotADirectoryError):
        return None


def overlaps(store, trees):
    store_paths = spellings(store)
    # Also compare existing ancestors by identity. On a case-insensitive
    # filesystem, different spellings can designate the same directory.
    ancestors = {item for path in store_paths for item in (path, *path.parents)}
    ancestor_ids = {value for item in ancestors if (value := identity(item)) is not None}
    for tree in trees:
        for root in spellings(tree):
            if any(path.is_relative_to(root) for path in store_paths):
                return True
            if (value := identity(root)) is not None and value in ancestor_ids:
                return True
    return False


def main(trees):
    try:
        store = os.environ.get("LEVIATHAN_STORE") or Path.home() / ".leviathantext" / "store.db"
        if not overlaps(store, trees):
            return 0
        print("operator store is inside an install or backup directory; use a separate LEVIATHAN_STORE",
              file=sys.stderr)
    except (OSError, ValueError, RuntimeError):
        print("cannot verify operator store path; use a separate LEVIATHAN_STORE", file=sys.stderr)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
