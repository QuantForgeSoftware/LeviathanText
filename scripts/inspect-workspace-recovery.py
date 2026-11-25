#!/usr/bin/env python3
"""Inspect a downloaded v1 workspace history without displaying its content."""
import argparse
import hashlib
import json
import math
import os
import re
import stat
from pathlib import Path
from urllib.parse import quote

PACKET_MAX = 16 * 1024 * 1024
RAW_MAX = 2 * 1024 * 1024
AGGREGATE_MAX = 4 * 1024 * 1024
COUNT_MAX = 512
PACKET_TOKEN_MAX = 3000
RECORD_NODE_MAX = 50_000
SCOPE_KEYS = ("workspaceNamespace", "accountId", "projectId", "surfaceId", "lineId", "layer")
PREFIX = "leviathan:workspace-draft:v1:"
UUID = re.compile(r"[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}")
RECORD_ID = re.compile(r"[a-zA-Z0-9_-]{1,128}")
SURROGATE = re.compile(r"[\ud800-\udfff]")
CONTROL = re.compile(r"[\x00-\x1f\x7f]")
JS_ANY = r"[^\r\n\u2028\u2029]?"
FORBIDDEN = re.compile(
    rf"^(?:__proto__|prototype|constructor)\Z|api{JS_ANY}key|credential|authorization|"
    rf"access{JS_ANY}token|refresh{JS_ANY}token|password|secret|cookie|bearer", re.I | re.ASCII)
TRIM = "\u0009\u000a\u000b\u000c\u000d\u0020\u00a0\u1680\u2000\u2001\u2002\u2003\u2004\u2005\u2006\u2007\u2008\u2009\u200a\u2028\u2029\u202f\u205f\u3000\ufeff"


class InvalidPacket(ValueError):
    pass


def need(condition, code):
    if not condition:
        raise InvalidPacket(code)


def shape(value, fields):
    return type(value) is dict and value.keys() == set(fields.split())


def utf16(value):
    return value.encode("utf-16-le", errors="surrogatepass")


def text(value, maximum=512):
    return (type(value) is str and 0 < len(value) <= maximum and len(utf16(value)) <= maximum * 2
            and value == value.strip(TRIM) and CONTROL.search(value) is None)


def digest(raw):
    return hashlib.sha256(raw).hexdigest()


def js_json(value):
    raw = json.dumps(value, ensure_ascii=False, separators=(",", ":"))
    raw = utf16(raw).decode("utf-16-le", errors="surrogatepass")
    return SURROGATE.sub(lambda match: f"\\u{ord(match[0]):04x}", raw)


def scope_prefix(scope):
    return PREFIX + quote(js_json([scope[key] for key in SCOPE_KEYS]), safe="!~*'()") + ":"


def scope_valid(scope):
    return (shape(scope, " ".join(SCOPE_KEYS)) and type(scope["workspaceNamespace"]) is str
            and UUID.fullmatch(scope["workspaceNamespace"]) is not None
            and scope["workspaceNamespace"] != "00000000-0000-0000-0000-000000000000"
            and scope["accountId"] not in ("usr-local", "usr-bootstrap")
            and all(text(scope[key], 256 if key == "accountId" else 64 if key == "layer" else 512)
                    for key in SCOPE_KEYS[1:]))


def strict_json(raw, max_depth, max_tokens):
    depth = tokens = 0
    quoted = False
    escaped = False
    primitive = False
    for char in raw:
        if quoted:
            if escaped:
                escaped = False
            elif char == "\\":
                escaped = True
            elif char == '"':
                quoted = False
            continue
        if char == '"':
            quoted = True
            primitive = False
            tokens += 1
        elif char in "{[":
            primitive = False
            tokens += 1
            depth += 1
            need(depth <= max_depth, "json-depth")
        elif char in "}]":
            primitive = False
            depth -= 1
            need(depth >= 0, "invalid-json")
        elif char in ",: \t\r\n":
            primitive = False
        elif not primitive:
            primitive = True
            tokens += 1
        need(tokens <= max_tokens, "json-token-budget")
    def object_pairs(pairs):
        result = dict(pairs)
        need(len(pairs) == len(result), "duplicate-json-key")
        return result
    def float_number(value):
        number = float(value)
        need(math.isfinite(number) and not (number == 0 and value.startswith("-")), "invalid-json-number")
        return number
    def integer_number(value):
        need(value != "-0" and len(value.lstrip("-")) <= 309, "invalid-json-number")
        number = int(value)
        try:
            finite = math.isfinite(number)
        except OverflowError:
            finite = False
        need(finite, "invalid-json-number")
        return number
    def nonfinite(_):
        raise InvalidPacket("invalid-json-number")
    try:
        return json.loads(raw, object_pairs_hook=object_pairs, parse_float=float_number,
                          parse_int=integer_number, parse_constant=nonfinite)
    except (json.JSONDecodeError, RecursionError):
        raise InvalidPacket("invalid-json") from None


def valid_record_tree(value):
    stack = [(value, 0)]
    nodes = 0
    while stack:
        item, depth = stack.pop()
        nodes += 1
        need(nodes <= RECORD_NODE_MAX, "record-node-budget")
        need(depth <= 32, "json-depth")
        if isinstance(item, dict):
            need(not any(FORBIDDEN.search(key) for key in item), "unsafe-record-property")
            stack.extend((child, depth + 1) for child in item.values())
        elif isinstance(item, list):
            stack.extend((child, depth + 1) for child in item)


def valid_opaque(value):
    return (shape(value, "version kind data") and type(value["version"]) in (int, float)
            and value["version"] == 1 and text(value["kind"], 64))


def valid_snapshot(value, prefix):
    if not (shape(value, "schemaVersion scope base draftText frame undo geometry readingOrder unconfirmedWrites")
            and type(value["schemaVersion"]) in (int, float) and value["schemaVersion"] == 1
            and scope_valid(value["scope"]) and scope_prefix(value["scope"]) == prefix
            and type(value["draftText"]) is str):
        return False
    base = value["base"]
    if not (shape(base, "revisionId text") and type(base["text"]) is str
            and (base["revisionId"] is None or text(base["revisionId"]))):
        return False
    frame = value["frame"]
    if frame is not None:
        if not (shape(frame, "captureId frameRef checksum width height") and text(frame["captureId"]) and text(frame["frameRef"])):
            return False
        for size in (frame["width"], frame["height"]):
            if size is not None and not (type(size) in (int, float) and 0 < size <= 2**53 - 1 and int(size) == size):
                return False
        checksum = frame["checksum"]
        if checksum is not None and not (shape(checksum, "algorithm digest") and text(checksum["algorithm"], 64)
                                         and text(checksum["digest"])):
            return False
    pending = value["unconfirmedWrites"]
    return (all(value[name] is None or valid_opaque(value[name]) for name in ("undo", "geometry", "readingOrder"))
            and type(pending) is list and len(pending) <= 256 and all(valid_opaque(entry) for entry in pending))


def lineage(records):
    parents = {record["recordId"]: record["parentRecordId"] for record in records}
    referenced = {parent for parent in parents.values() if parent in parents}
    complete = set()
    cycles = []
    for first in parents:
        at = first
        visited = {}
        while at in parents and at not in complete:
            if at in visited:
                cycle = list(visited)[visited[at]:]
                cycles.append(sorted(cycle))
                break
            visited[at] = len(visited)
            at = parents[at]
        complete.update(visited)
    return {
        "roots": sorted(record for record, parent in parents.items() if parent is None),
        "tips": sorted(parents.keys() - referenced),
        "missingParents": [{"recordId": record, "parentRecordId": parent}
                           for record, parent in sorted(parents.items()) if parent is not None and parent not in parents],
        "cycles": sorted(cycles),
    }


MANUAL_MARKER_BUCKETS = {
    "pending": "manual-prepared-or-unknown",
    "link-pending": "manual-prepared-or-unknown",
    "unknown": "manual-unknown",
    "partial": "manual-partial",
    "acknowledged": "manual-marked-acknowledged",
}
MARKER_BUCKETS = ("diplomatic-prepared-or-unknown", "diplomatic-marked-acknowledged",
                  "manual-prepared-or-unknown", "manual-unknown", "manual-partial",
                  "manual-marked-acknowledged", "unrecognized")


def stored_marker_bucket(marker, scope):
    data = marker["data"]
    if marker["kind"] == "line-editor-write" and shape(data, "submitted parentRevisionId acknowledged"):
        if (type(data["acknowledged"]) is bool and (data["submitted"] is None or type(data["submitted"]) is str)
                and (data["parentRevisionId"] is None or text(data["parentRevisionId"]))):
            return "diplomatic-marked-acknowledged" if data["acknowledged"] else "diplomatic-prepared-or-unknown"
    if marker["kind"] == "line-editor-manual-workflow" and shape(
            data, "token operation phase lineId surfaceId targetLayer sourceRevisionId request followup "
                  "editorialBase knownRevisionId knownResultId linkAttempted linkAcknowledged"):
        phase = data["phase"]
        if (type(phase) is str and phase in MANUAL_MARKER_BUCKETS
                and type(data["token"]) is int and 0 < data["token"] <= 2**53 - 1
                and text(data["operation"], 64) and data["targetLayer"] in ("L1Diplomatic", "L2Editorial")
                and data["lineId"] == scope["lineId"] and data["surfaceId"] == scope["surfaceId"]
                and all(data[key] is None or text(data[key])
                        for key in ("sourceRevisionId", "knownRevisionId", "knownResultId"))
                and type(data["linkAttempted"]) is bool and type(data["linkAcknowledged"]) is bool
                and (not data["linkAcknowledged"] or data["linkAttempted"])
                and (phase not in ("partial", "link-pending", "acknowledged") or data["knownRevisionId"] is not None)):
            return MANUAL_MARKER_BUCKETS[phase]
    return "unrecognized"


def validate_packet(data, *, stored_markers=False, exact_records=False):
    need(len(data) <= PACKET_MAX, "packet-byte-budget")
    try:
        decoded = data.decode("utf-8", errors="strict")
    except UnicodeDecodeError:
        raise InvalidPacket("invalid-utf8") from None
    packet = strict_json(decoded, 8, PACKET_TOKEN_MAX)
    need(shape(packet, "format version scope records") and packet["format"] == "leviathan.workspace-recovery"
         and type(packet["version"]) is int and packet["version"] == 1, "packet-schema")
    scope = packet["scope"]
    need(scope_valid(scope), "scope-schema")
    entries = packet["records"]
    need(type(entries) is list and len(entries) <= COUNT_MAX, "record-count-budget")
    prefix = scope_prefix(scope)
    records = []
    exact = {} if exact_records else None
    marker_counts = dict.fromkeys(MARKER_BUCKETS, 0) if stored_markers else None
    total = 0
    ids = set()
    for entry in entries:
        need(shape(entry, "key raw") and type(entry["key"]) is str and type(entry["raw"]) is str, "entry-schema")
        raw = entry["raw"]
        need(len(raw) <= RAW_MAX, "record-byte-budget")
        # Match browser TextEncoder's replacement of unpaired UTF-16 units for
        # its byte budget. The evidence hash below preserves those exact units.
        encoded = utf16(raw).decode("utf-16-le", errors="replace").encode("utf-8")
        need(len(encoded) <= RAW_MAX, "record-byte-budget")
        total += len(encoded)
        need(total <= AGGREGATE_MAX, "aggregate-record-budget")
        # A valid record has at most one object key token per child node.
        item = strict_json(raw, 32, 2 * RECORD_NODE_MAX)
        need(shape(item, "version recordId parentRecordId snapshot")
             and type(item["version"]) in (int, float) and item["version"] == 1, "record-schema")
        record = item["recordId"]
        parent = item["parentRecordId"]
        need(type(record) is str and RECORD_ID.fullmatch(record) and
             (parent is None or type(parent) is str and RECORD_ID.fullmatch(parent)) and parent != record, "record-identity")
        need(record not in ids and entry["key"] == prefix + record, "record-key-or-scope")
        ids.add(record)
        valid_record_tree(item)
        snap = item["snapshot"]
        need(valid_snapshot(snap, prefix), "snapshot-schema-or-scope")
        if exact is not None:
            exact[record] = utf16(raw)
            continue
        if marker_counts is not None:
            for marker in snap["unconfirmedWrites"]:
                marker_counts[stored_marker_bucket(marker, scope)] += 1
            continue
        records.append({"recordId": record, "parentRecordId": parent,
                        "rawUtf16LeSha256": digest(utf16(raw)), "rawTextEncoderBytes": len(encoded),
                        "hasBaseRevisionId": snap["base"]["revisionId"] is not None,
                        "unconfirmedWriteCount": len(snap["unconfirmedWrites"]),
                        "containsGeometry": snap["geometry"] is not None,
                        "containsReadingOrder": snap["readingOrder"] is not None})
    return prefix, records, marker_counts, exact


def inspect_packet(data, *, stored_markers=False):
    prefix, records, marker_counts, _ = validate_packet(data, stored_markers=stored_markers)
    if marker_counts is not None:
        return {"mountedEvidence": "not-observable-from-packet", "storedMarkerOccurrences": marker_counts}
    records.sort(key=lambda record: record["recordId"])
    return {"format": "leviathan.workspace-recovery-inspection", "version": 1,
            "inputSha256": digest(data), "scopeKeyPrefixSha256": digest(prefix.encode("ascii")),
            "recordCount": len(records), "records": records, "lineage": lineage(records),
            "proof": "file-structure-only", "replayAuthorized": False}


def compare_packets(original, candidate):
    original_scope, _, _, older = validate_packet(original, exact_records=True)
    candidate_scope, _, _, newer = validate_packet(candidate, exact_records=True)
    need(original_scope == candidate_scope, "comparison-scope-mismatch")
    shared = older.keys() & newer.keys()
    changed = sum(older[key] != newer[key] for key in shared)
    missing = len(older.keys() - newer.keys())
    return {"format": "leviathan.workspace-recovery-comparison", "version": 1,
            "originalSha256": digest(original), "candidateSha256": digest(candidate),
            "sameRecordCount": len(shared) - changed, "changedRecordCount": changed,
            "originalOnlyCount": missing, "candidateOnlyCount": len(newer.keys() - older.keys()),
            "allOriginalRecordsRetained": missing == changed == 0,
            "mountedEvidence": "not-observable-from-packet", "replayAuthorized": False}


def read_file(path):
    descriptor = os.open(path, os.O_RDONLY | os.O_NONBLOCK | os.O_NOFOLLOW)
    with os.fdopen(descriptor, "rb") as stream:
        before = os.fstat(stream.fileno())
        need(stat.S_ISREG(before.st_mode), "input-not-regular-file")
        need(before.st_size <= PACKET_MAX, "packet-byte-budget")
        data = stream.read(before.st_size + 1)
        after = os.fstat(stream.fileno())
        need(len(data) == before.st_size == after.st_size and before.st_mtime_ns == after.st_mtime_ns
             and before.st_ctime_ns == after.st_ctime_ns, "input-changed")
        return data


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("packet", type=Path, help="an authorized local downloaded history JSON file")
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--stored-markers", action="store_true",
                       help="print only aggregate stored marker occurrences")
    modes.add_argument("--compare-to", type=Path, metavar="CANDIDATE",
                       help="compare exact stored records with a second packet from the same scope")
    parser.add_argument("--trusted-sha256", help="compare the file with a separately recorded SHA-256 before parsing")
    parser.add_argument("--trusted-comparison-sha256", help="separately recorded SHA-256 of the comparison packet")
    args = parser.parse_args(argv)
    try:
        need(args.compare_to is not None or args.trusted_comparison_sha256 is None, "comparison-packet-required")
        data = read_checked(args.packet, args.trusted_sha256)
        if args.compare_to is not None:
            report = compare_packets(data, read_checked(args.compare_to, args.trusted_comparison_sha256))
        else:
            report = inspect_packet(data, stored_markers=args.stored_markers)
    except InvalidPacket as error:
        print(json.dumps({"status": "refused", "reason": str(error)}))
        return 1
    except OSError:
        print(json.dumps({"status": "refused", "reason": "input-unavailable"}))
        return 1
    print(json.dumps(report, sort_keys=True, indent=2))
    return 0


def read_checked(path, expected):
    need(expected is None or re.fullmatch(r"[a-fA-F0-9]{64}", expected) is not None, "trusted-sha256-format")
    data = read_file(path)
    need(expected is None or digest(data) == expected.lower(), "trusted-packet-sha256-mismatch")
    return data


if __name__ == "__main__":
    raise SystemExit(main())
