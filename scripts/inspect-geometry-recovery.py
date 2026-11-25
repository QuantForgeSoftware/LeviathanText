#!/usr/bin/env python3
"""Inspect a downloaded visible geometry-recovery packet without revealing its content."""
import argparse
import hashlib
import json
import math
import os
from pathlib import Path
import re
import stat
import sys

PACKET_MAX = 4 * 1024 * 1024
RECORDS_PER_KIND = 128
POINT_MAX = 1024
ORDER_ID_MAX = 2048
INVENTORY_ID_MAX = 4096
PACKET_TOKEN_MAX = 2_000_000
NODE_MAX = 2_000_000
DEPTH_MAX = 16
NOTICE = ("Read-only copy of currently visible recovery evidence. Prepared records do not prove dispatch or commit. "
          "This packet carries no replay authority.")
FULL_NOTICE = ("Read-only copy of all recovery evidence for the exact owner and source frame. Prepared records do not prove dispatch or commit. "
               "This packet carries no replay authority.")
PACKET_NOTICES = {"leviathan.geometry-recovery-evidence": NOTICE,
                  "leviathan.geometry-recovery-full-export": FULL_NOTICE}
KINDS = ("lineGeometry", "lineCreations", "lineRestructures", "regionOrders", "lineOrders")
COMMON_SCOPE = ("origin area workspaceNamespace accountId projectId surfaceId captureId frameRef sourceWidth "
                "sourceHeight recordedSourceChecksum observedSourceChecksum derivativeId displayChecksum")
SCOPE_EXTRA = {"lineGeometry": ("lineId", "regionId"), "lineCreations": ("regionId",),
               "lineRestructures": (), "regionOrders": (), "lineOrders": ("regionId",)}
OPERATION_ID = re.compile(r"[a-zA-Z0-9_-]{1,128}\Z")
LINE_ID = re.compile(r"ln-[A-Za-z0-9_.:-]{1,63}\Z")
LEGACY_LINE_ID = re.compile(r"ln[A-Za-z0-9_.:-]{1,63}\Z")
REGION_ID = re.compile(r"reg-[A-Za-z0-9_.:-]{1,63}\Z")
TEXT_CONTROL = re.compile(r"[\x00-\x1f\x7f]")
ID_CONTROL = re.compile(r"[\x00-\x1f\x7f-\x9f]")
JS_TRIM = ("\u0009\u000a\u000b\u000c\u000d\u0020\u00a0\u1680\u2000\u2001\u2002\u2003\u2004\u2005\u2006\u2007"
           "\u2008\u2009\u200a\u2028\u2029\u202f\u205f\u3000\ufeff")


class InvalidEvidence(ValueError):
    pass


def require(condition, code):
    if not condition:
        raise InvalidEvidence(code)


def shape(value, fields):
    return type(value) is dict and value.keys() == set(fields.split())


def text(value, maximum=512, strict=False):
    control = ID_CONTROL if strict else TEXT_CONTROL
    return (type(value) is str and 0 < len(value) <= maximum
            and len(value.encode("utf-16-le", errors="surrogatepass")) <= maximum * 2
            and value == value.strip(JS_TRIM) and control.search(value) is None)


def identifier(value, maximum=512):
    return text(value, maximum, True) and not any(char in JS_TRIM for char in value)


def checksum(value, sha256_only=False, strict=False):
    return (shape(value, "algorithm digest") and text(value["algorithm"], 64, strict)
            and (not sha256_only or value["algorithm"] == "sha256") and text(value["digest"], 512, strict))


def strict_json(raw, max_depth, max_tokens):
    depth = tokens = 0
    quoted = escaped = primitive = False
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
            require(depth <= max_depth, "json-depth")
        elif char in "}]":
            primitive = False
            depth -= 1
            require(depth >= 0, "invalid-json")
        elif char in ",: \t\r\n":
            primitive = False
        elif not primitive:
            primitive = True
            tokens += 1
        require(tokens <= max_tokens, "json-token-budget")

    def unique(pairs):
        result = {}
        for key, value in pairs:
            require(key not in result, "duplicate-json-key")
            result[key] = value
        return result

    def floating(value):
        number = float(value)
        require(math.isfinite(number) and not (number == 0 and value.startswith("-")), "invalid-json-number")
        return number

    def integer(value):
        require(value != "-0" and len(value.lstrip("-")) <= 309, "invalid-json-number")
        number = int(value)
        try:
            finite = math.isfinite(number)
        except OverflowError:
            finite = False
        require(finite, "invalid-json-number")
        return number

    def nonfinite(_):
        raise InvalidEvidence("invalid-json-number")

    try:
        return json.loads(raw, object_pairs_hook=unique, parse_float=floating,
                          parse_int=integer, parse_constant=nonfinite)
    except (json.JSONDecodeError, RecursionError):
        raise InvalidEvidence("invalid-json") from None


def bounded_tree(value):
    stack = [(value, 0)]
    nodes = 0
    while stack:
        item, depth = stack.pop()
        nodes += 1
        require(nodes <= NODE_MAX, "json-node-budget")
        require(depth <= DEPTH_MAX, "json-depth")
        if type(item) is dict:
            stack.extend((child, depth + 1) for child in item.values())
        elif type(item) is list:
            stack.extend((child, depth + 1) for child in item)


def scope_valid(value, kind):
    fields = COMMON_SCOPE + " " + " ".join(SCOPE_EXTRA[kind])
    if not shape(value, fields):
        return False
    strict = kind in ("lineCreations", "lineRestructures")
    check = identifier if strict else text
    if not (text(value["origin"], 1024, strict) and value["area"] == "localStorage"
            and check(value["workspaceNamespace"], 256) and check(value["accountId"], 256)
            and all(check(value[key]) for key in ("projectId", "surfaceId", "captureId", "frameRef", "derivativeId"))
            and all(type(value[key]) is int and 0 < value[key] <= 2**53 - 1 for key in ("sourceWidth", "sourceHeight"))
            and checksum(value["recordedSourceChecksum"], strict=strict)
            and checksum(value["observedSourceChecksum"], True, strict)
            and checksum(value["displayChecksum"], True, strict)):
        return False
    if kind == "lineGeometry":
        return text(value["lineId"]) and (value["regionId"] is None or text(value["regionId"]))
    if kind == "lineCreations":
        return value["regionId"] is None or identifier(value["regionId"])
    if kind == "lineOrders":
        return text(value["regionId"])
    return True


def common_scope(value):
    return tuple(json.dumps(value[key], sort_keys=True, separators=(",", ":")) for key in COMMON_SCOPE.split())


def coordinate(value):
    return (type(value) in (int, float) and math.isfinite(value)
            and not (type(value) is float and value == 0 and math.copysign(1, value) < 0))


def points(value):
    if type(value) is not list or len(value) > POINT_MAX:
        return False
    return all(shape(point, "x y") and coordinate(point["x"]) and coordinate(point["y"]) for point in value)


def geometry(value):
    return shape(value, "polygon baseline") and points(value["polygon"]) and points(value["baseline"])


def same_geometry(left, right):
    return left["polygon"] == right["polygon"] and left["baseline"] == right["baseline"]


def order_ids(value):
    return (type(value) is list and len(value) <= ORDER_ID_MAX
            and all(text(item) for item in value) and len(set(value)) == len(value))


def inventory_ids(value):
    return (type(value) is list and len(value) <= INVENTORY_ID_MAX
            and all(identifier(item) for item in value) and len(set(value)) == len(value))


def line_id(value, server=False):
    pattern = LINE_ID if server else LEGACY_LINE_ID
    return type(value) is str and value != "ln-" and pattern.fullmatch(value) is not None


def new_line_id(value):
    return line_id(value, True)


def region_id(value):
    return type(value) is str and REGION_ID.fullmatch(value) is not None


def record_keys(kind, state):
    keys = {"operationId", "state", "scope", "submitted"}
    if kind == "lineGeometry":
        keys.add("expected")
    elif kind == "lineCreations":
        keys.add("expected")
    elif kind == "lineRestructures":
        keys.add("expectedLineIds")
    else:
        keys.update(("expected", "resultFull"))
    if state == "acknowledged":
        keys.add("response")
    return keys


def validate_response(kind, record):
    response = record["response"]
    scope = record["scope"]
    submitted = record["submitted"]
    if kind == "lineGeometry":
        require(shape(response, "lineId frameRef polygon baseline") and text(response["lineId"])
                and text(response["frameRef"]) and points(response["polygon"]) and points(response["baseline"]),
                "response-schema")
        require(response["lineId"] == scope["lineId"] and response["frameRef"] == scope["frameRef"]
                and same_geometry(response, submitted), "response-mismatch")
    elif kind == "lineCreations":
        require(shape(response, "lineId regionId frameRef polygon baseline")
                and new_line_id(response["lineId"])
                and (response["regionId"] is None or region_id(response["regionId"]))
                and text(response["frameRef"]) and points(response["polygon"]) and points(response["baseline"]),
                "response-schema")
        expected = record["expected"]
        require(response["frameRef"] == scope["frameRef"] and same_geometry(response, submitted)
                and response["lineId"] not in expected["lineIds"]
                and (scope["regionId"] is not None and response["regionId"] == scope["regionId"]
                     or scope["regionId"] is None and (response["regionId"] is None
                        or response["regionId"] not in expected["regionIds"])), "response-mismatch")
    elif kind == "lineRestructures":
        if submitted["kind"] == "split":
            require(shape(response, "kind topLineId bottomLineId") and response["kind"] == "split"
                    and new_line_id(response["topLineId"]) and new_line_id(response["bottomLineId"]), "response-schema")
            require(response["topLineId"] != response["bottomLineId"]
                    and response["topLineId"] not in record["expectedLineIds"]
                    and response["bottomLineId"] not in record["expectedLineIds"], "response-mismatch")
        else:
            require(shape(response, "kind lineId") and response["kind"] == "merge"
                    and line_id(response["lineId"]) and response["lineId"] == submitted["firstLineId"], "response-mismatch")
    elif kind == "regionOrders":
        require(shape(response, "surfaceId regionIds") and text(response["surfaceId"])
                and response["surfaceId"] == scope["surfaceId"]
                and response["regionIds"] == record["resultFull"], "response-mismatch")
    else:
        require(shape(response, "regionId lineIds") and text(response["regionId"])
                and response["regionId"] == scope["regionId"]
                and response["lineIds"] == record["resultFull"], "response-mismatch")


def validate_record(kind, record):
    state = record.get("state") if type(record) is dict else None
    require(state in ("prepared", "acknowledged"), "record-state")
    require(shape(record, " ".join(sorted(record_keys(kind, state)))), "record-schema")
    require(type(record["operationId"]) is str and OPERATION_ID.fullmatch(record["operationId"]), "operation-id")
    require(scope_valid(record["scope"], kind), "scope-schema")
    point_count = inventory_count = 0
    if kind in ("lineGeometry", "lineCreations"):
        require(geometry(record["submitted"]), "submitted-geometry")
        point_count += len(record["submitted"]["polygon"]) + len(record["submitted"]["baseline"])
    if kind == "lineGeometry":
        require(geometry(record["expected"]), "expected-geometry")
        point_count += len(record["expected"]["polygon"]) + len(record["expected"]["baseline"])
    elif kind == "lineCreations":
        expected = record["expected"]
        require(shape(expected, "lineIds regionIds") and inventory_ids(expected["lineIds"])
                and inventory_ids(expected["regionIds"]), "expected-inventory")
        inventory_count += len(expected["lineIds"]) + len(expected["regionIds"])
    elif kind == "lineRestructures":
        expected = record["expectedLineIds"]
        require(type(expected) is list and len(expected) <= INVENTORY_ID_MAX
                and all(line_id(item) for item in expected) and len(set(expected)) == len(expected), "expected-inventory")
        inventory_count += len(expected)
        submitted = record["submitted"]
        require(type(submitted) is dict, "submitted-schema")
        if submitted.get("kind") == "split":
            require(shape(submitted, "kind lineId geometry splitY") and line_id(submitted["lineId"])
                    and geometry(submitted["geometry"]) and coordinate(submitted["splitY"])
                    and submitted["lineId"] in expected, "submitted-schema")
            point_count += len(submitted["geometry"]["polygon"]) + len(submitted["geometry"]["baseline"])
        else:
            require(submitted.get("kind") == "merge"
                    and shape(submitted, "kind firstLineId secondLineId firstGeometry secondGeometry")
                    and line_id(submitted["firstLineId"]) and line_id(submitted["secondLineId"])
                    and submitted["firstLineId"] != submitted["secondLineId"]
                    and geometry(submitted["firstGeometry"]) and geometry(submitted["secondGeometry"])
                    and submitted["firstLineId"] in expected and submitted["secondLineId"] in expected, "submitted-schema")
            point_count += sum(len(submitted[key]["polygon"]) + len(submitted[key]["baseline"])
                               for key in ("firstGeometry", "secondGeometry"))
    else:
        submitted, expected, result = record["submitted"], record["expected"], record["resultFull"]
        require(order_ids(submitted) and order_ids(expected) and order_ids(result), "order-schema")
        submitted_set = set(submitted)
        require(len(expected) == len(result) and submitted_set <= set(expected)
                and [item for item in result if item in submitted_set] == submitted
                and set(result) == set(expected), "order-membership")
        inventory_count += len(submitted) + len(expected) + len(result)
    if state == "acknowledged":
        validate_response(kind, record)
        if kind in ("lineGeometry", "lineCreations"):
            point_count += len(record["response"]["polygon"]) + len(record["response"]["baseline"])
    return point_count, inventory_count


def validate_packet(data):
    require(0 < len(data) <= PACKET_MAX, "packet-byte-budget")
    try:
        decoded = data.decode("utf-8", errors="strict")
    except UnicodeDecodeError:
        raise InvalidEvidence("invalid-utf8") from None
    packet = strict_json(decoded, DEPTH_MAX, PACKET_TOKEN_MAX)
    bounded_tree(packet)
    require(shape(packet, "format version exportedAt notice records")
            and type(packet["format"]) is str and packet["format"] in PACKET_NOTICES
            and type(packet["version"]) is int and packet["version"] == 1
            and text(packet["exportedAt"], 64)
            and packet["notice"] == PACKET_NOTICES[packet["format"]], "packet-schema")
    groups = packet["records"]
    require(shape(groups, " ".join(KINDS)), "records-schema")
    operation_ids = set()
    observations = {}
    common = None
    target_scopes = set()
    kind_counts = {}
    state_counts = {"prepared": 0, "acknowledged": 0}
    point_count = inventory_count = 0
    for kind in KINDS:
        records = groups[kind]
        require(type(records) is list and len(records) <= RECORDS_PER_KIND, "record-count-budget")
        kind_counts[kind] = len(records)
        for record in records:
            require(type(record) is dict, "record-schema")
            operation = record.get("operationId")
            require(type(operation) is str and operation not in operation_ids, "operation-id-collision")
            operation_ids.add(operation)
            scope = record.get("scope")
            require(scope_valid(scope, kind), "scope-schema")
            current_common = common_scope(scope)
            require(common is None or current_common == common, "owner-frame-scope-mismatch")
            common = current_common
            target_scopes.add(json.dumps(scope, sort_keys=True, separators=(",", ":")))
            points_added, ids_added = validate_record(kind, record)
            state_counts[record["state"]] += 1
            point_count += points_added
            inventory_count += ids_added
            observations[operation] = (kind, json.dumps(record, ensure_ascii=True, sort_keys=True,
                                                       separators=(",", ":")).encode("ascii"))
    report = {"format": "leviathan.geometry-recovery-inspection", "version": 1,
              "inputSha256": hashlib.sha256(data).hexdigest(),
              "recordCount": len(operation_ids), "countsByKind": kind_counts, "countsByState": state_counts,
              "ownerFrameScopeCount": 1 if common is not None else 0, "targetScopeCount": len(target_scopes),
              "geometryPointCount": point_count, "inventoryIdCount": inventory_count,
              "submissionKnown": False, "replayAuthorized": False, "proof": "file-structure-only"}
    return report, common, observations, packet["format"]


def inspect_packet(data):
    return validate_packet(data)[0]


def compare_packets(original, candidate):
    older, older_scope, older_records, older_format = validate_packet(original)
    newer, newer_scope, newer_records, newer_format = validate_packet(candidate)
    require(older_scope is not None and older_scope == newer_scope and older_format == newer_format,
            "comparison-scope-mismatch")
    shared = older_records.keys() & newer_records.keys()
    changed = sum(older_records[key] != newer_records[key] for key in shared)
    missing = len(older_records.keys() - newer_records.keys())
    added = len(newer_records.keys() - older_records.keys())
    return {"format": "leviathan.geometry-recovery-comparison", "version": 1,
            "originalSha256": older["inputSha256"], "candidateSha256": newer["inputSha256"],
            "sameRecordCount": len(shared) - changed, "changedRecordCount": changed,
            "originalOnlyCount": missing, "candidateOnlyCount": added,
            "allOriginalRecordsRetained": missing == changed == 0,
            "submissionKnown": False, "replayAuthorized": False, "proof": "file-structure-only"}


def read_checked(path, expected):
    require(expected is None or re.fullmatch(r"[a-fA-F0-9]{64}", expected) is not None, "trusted-sha256-format")
    before = path.lstat()
    require(stat.S_ISREG(before.st_mode) and 0 < before.st_size <= PACKET_MAX, "file-type-or-size")
    metadata = lambda value: (value.st_dev, value.st_ino, value.st_mode, value.st_size, value.st_mtime_ns, value.st_ctime_ns)
    with os.fdopen(os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK), "rb") as stream:
        first = os.fstat(stream.fileno())
        require(metadata(first) == metadata(before), "file-changed")
        data = stream.read(PACKET_MAX + 1)
        last = os.fstat(stream.fileno())
    require(metadata(last) == metadata(before) == metadata(path.lstat()) and len(data) == before.st_size, "file-changed")
    require(expected is None or hashlib.sha256(data).hexdigest() == expected.lower(), "trusted-packet-sha256-mismatch")
    return data


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("packet", type=Path, help="an authorized local downloaded evidence JSON file")
    parser.add_argument("--compare-to", type=Path, metavar="CANDIDATE",
                        help="compare exact observations with a second packet from the same owner/frame")
    parser.add_argument("--trusted-sha256", help="compare exact file bytes with a separately recorded SHA-256 before parsing")
    parser.add_argument("--trusted-comparison-sha256", help="separately recorded SHA-256 of the comparison packet")
    args = parser.parse_args(argv)
    try:
        require(args.compare_to is not None or args.trusted_comparison_sha256 is None, "comparison-packet-required")
        original = read_checked(args.packet, args.trusted_sha256)
        if args.compare_to is not None:
            candidate = read_checked(args.compare_to, args.trusted_comparison_sha256)
            report = compare_packets(original, candidate)
        else:
            report = inspect_packet(original)
    except InvalidEvidence as error:
        print(json.dumps({"status": "refused", "reason": str(error)}, sort_keys=True))
        return 1
    except OSError:
        print(json.dumps({"status": "refused", "reason": "input-unavailable"}, sort_keys=True))
        return 1
    print(json.dumps(report, sort_keys=True, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
