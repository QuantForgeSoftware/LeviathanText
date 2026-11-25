#!/usr/bin/env python3
"""Check a local region-order draft copy; never apply it or infer submission."""
import argparse
import hashlib
import ipaddress
import json
import os
from pathlib import Path
import re
import stat
import sys
from urllib.parse import urlsplit

MAX_BYTES = 64 * 1024
MAX_ITEMS = 2048
MAX_SOURCE_DIMENSION = 12_000
MAX_SOURCE_PIXELS = 16_000_000
SCOPE = "origin workspaceNamespace accountId projectId surfaceId"
FRAME = ("captureId sourceFrameRef derivativeId sourceWidth sourceHeight "
         "observedSourceChecksum displayChecksum")
SHA256 = re.compile(r"[a-f0-9]{64}")
NAMESPACE = re.compile(r"[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}")
UNSAFE_TEXT = re.compile(r"[\x00-\x1f\x7f\ud800-\udfff]")
UNSAFE_HOST = re.compile(r"[\x00-\x20\x7f#%/:<>?@\[\\\]\^|]")
NUMBER_LABEL = re.compile(r"(?:[0-9]+|0x[0-9a-f]*)")
SUFFIX = re.compile(r"[A-Za-z0-9_.:-]{1,63}")
JS_TRIM = "\u0009\u000a\u000b\u000c\u000d\u0020\u00a0\u1680\u2000\u2001\u2002\u2003\u2004\u2005\u2006\u2007\u2008\u2009\u200a\u2028\u2029\u202f\u205f\u3000\ufeff"


class InvalidCopy(ValueError):
    pass


def require(ok, code):
    if not ok:
        raise InvalidCopy(code)


def shape(value, fields):
    return type(value) is dict and value.keys() == set(fields.split())


def text(value):
    return (type(value) is str and 0 < len(value) <= 512
            and UNSAFE_TEXT.search(value) is None
            and value == value.strip(JS_TRIM)
            and len(value.encode("utf-16-le")) <= 1024)


def entity(value, *kinds):
    if type(value) is not str:
        return False
    kind, _, suffix = value.partition("-")
    return kind in kinds and SUFFIX.fullmatch(suffix) is not None


def unique(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, "duplicate-json-field")
        result[key] = value
    return result


def invalid_number(_):
    raise InvalidCopy("invalid-number")


def parse(raw):
    require(0 < len(raw) <= MAX_BYTES, "byte-budget")
    try:
        return json.loads(raw.decode("utf-8"), object_pairs_hook=unique,
                          parse_constant=invalid_number, parse_float=invalid_number)
    except (UnicodeDecodeError, json.JSONDecodeError, RecursionError):
        raise InvalidCopy("invalid-utf8-json") from None
    except ValueError as error:
        if isinstance(error, InvalidCopy):
            raise
        raise InvalidCopy("invalid-number") from None


def origin_valid(origin):
    try:
        parsed = urlsplit(origin)
        host = parsed.hostname
        if parsed.scheme not in ("http", "https") or not host or parsed.username is not None or not host.isascii():
            return False
        if ":" in host:
            if "%" in host:
                return False
            authority = f"[{ipaddress.IPv6Address(host).compressed}]"
        else:
            if UNSAFE_HOST.search(host):
                return False
            # A numeric-ending special URL host must already be serialized IPv4.
            last_label = host.removesuffix(".").rsplit(".", 1)[-1]
            authority = str(ipaddress.IPv4Address(host)) if NUMBER_LABEL.fullmatch(last_label) else host
        port = parsed.port
        if port is not None and port != (80 if parsed.scheme == "http" else 443):
            authority += f":{port}"
        return origin == f"{parsed.scheme}://{authority}"
    except ValueError:
        return False


def identity(value):
    scope, frame = value["scope"], value["frame"]
    require(shape(scope, SCOPE) and all(text(item) for item in scope.values()), "scope-shape")
    require(origin_valid(scope["origin"]) and NAMESPACE.fullmatch(scope["workspaceNamespace"])
            and scope["workspaceNamespace"] != "00000000-0000-0000-0000-000000000000"
            and entity(scope["projectId"], "col") and entity(scope["surfaceId"], "surf")
            and scope["accountId"] not in ("usr-local", "usr-bootstrap"), "scope-identity")
    require(shape(frame, FRAME)
            and entity(frame["captureId"], "cap") and entity(frame["sourceFrameRef"], "cap", "der")
            and type(frame["derivativeId"]) is str and SHA256.fullmatch(frame["derivativeId"])
            and all(type(frame[k]) is int and 0 < frame[k] <= MAX_SOURCE_DIMENSION
                    for k in ("sourceWidth", "sourceHeight"))
            and frame["sourceWidth"] * frame["sourceHeight"] <= MAX_SOURCE_PIXELS, "frame-shape")
    for key in ("observedSourceChecksum", "displayChecksum"):
        check = frame[key]
        require(shape(check, "algorithm digest") and check["algorithm"] == "sha256"
                and type(check["digest"]) is str and SHA256.fullmatch(check["digest"]), "frame-checksum")
    return scope, frame


def order(value, label):
    require(type(value) is list and len(value) <= MAX_ITEMS
            and all(entity(item, "reg") for item in value) and len(set(value)) == len(value), label)
    return value


def inspect(draft_raw, baseline_raw=None):
    draft = parse(draft_raw)
    require(shape(draft, "format version scope frame draftOrder expectedSurfaceOrder")
            and draft["format"] == "leviathan.region-order-draft"
            and type(draft["version"]) is int and draft["version"] == 1, "draft-schema")
    owner, frame = identity(draft)
    proposed = order(draft["draftOrder"], "draft-order")
    expected = order(draft["expectedSurfaceOrder"], "expected-order")
    subset = set(proposed)
    require(subset <= set(expected), "draft-outside-expected-order")
    old_subset = [item for item in expected if item in subset]
    status = "file-only"
    if baseline_raw is not None:
        baseline = parse(baseline_raw)
        require(shape(baseline, "scope frame surfaceOrder"), "baseline-schema")
        current_owner, current_frame = identity(baseline)
        current_order = order(baseline["surfaceOrder"], "baseline-order")
        if owner != current_owner or frame != current_frame:
            return {"status": "identity-mismatch", "submissionKnown": False, "replayAuthorized": False}
        if expected != current_order:
            return {"status": "baseline-changed", "submissionKnown": False, "replayAuthorized": False}
        status = "comparison-baseline-matches"
    return {"status": status, "inputSha256": hashlib.sha256(draft_raw).hexdigest(),
            "captureRegionCount": len(proposed), "surfaceRegionCount": len(expected),
            "offCaptureSlotCount": len(expected) - len(proposed),
            "changedCaptureSlotCount": sum(a != b for a, b in zip(old_subset, proposed, strict=True)),
            "submissionKnown": False, "replayAuthorized": False}


def read_copy(path):
    before = path.lstat()
    require(stat.S_ISREG(before.st_mode) and 0 < before.st_size <= MAX_BYTES, "file-type-or-size")
    metadata = lambda s: (s.st_dev, s.st_ino, s.st_mode, s.st_size, s.st_mtime_ns, s.st_ctime_ns)
    with os.fdopen(os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK), "rb") as stream:
        first = os.fstat(stream.fileno())
        require(metadata(first) == metadata(before), "file-changed")
        raw = stream.read(MAX_BYTES + 1)
        last = os.fstat(stream.fileno())
    require(metadata(last) == metadata(before) == metadata(path.lstat())
            and len(raw) == before.st_size, "file-changed")
    return raw


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("draft", type=Path)
    parser.add_argument("--baseline", type=Path, help="Separately recorded scope, frame and current surfaceOrder JSON.")
    args = parser.parse_args(argv)
    try:
        draft = read_copy(args.draft)
        baseline = read_copy(args.baseline) if args.baseline is not None else None
        result = inspect(draft, baseline)
    except (InvalidCopy, OSError) as error:
        code = str(error) if isinstance(error, InvalidCopy) else "file-read-refused"
        print(json.dumps({"status": "refused", "reason": code}), file=sys.stderr)
        return 2
    print(json.dumps(result, sort_keys=True))
    return 0 if result["status"] in ("file-only", "comparison-baseline-matches") else 1


if __name__ == "__main__":
    raise SystemExit(main())
