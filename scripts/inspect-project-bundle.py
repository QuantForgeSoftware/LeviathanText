#!/usr/bin/env python3
"""Inspect one selected project bundle without extraction or import."""
import argparse
from collections import Counter
import hashlib
import json
import os
import re
import stat
import struct
import zipfile
import zlib
from pathlib import Path

ARCHIVE_MAX = 64 * 1024 * 1024
MEMBER_MAX = 32 * 1024 * 1024
TOTAL_MAX = 128 * 1024 * 1024
MEMBERS_MAX = 2048
CENTRAL_MAX = 2 * 1024 * 1024
JSON_TOKENS_MAX = 500000
POSITIONED_SIDECAR = "positioned-exports-omitted.json"
POSITIONED_MEMBERS = {"alto": "alto.xml", "hocr": "hocr.html", "abbyy": "abbyy.xml"}


class InvalidBundle(ValueError):
    pass


def need(ok, code):
    if not ok:
        raise InvalidBundle(code)


def digest(stream, expected_length):
    stream.seek(0)
    remaining = expected_length
    checksum = hashlib.sha256()
    while remaining:
        block = stream.read(min(65536, remaining))
        need(block, "archive-changed")
        checksum.update(block)
        remaining -= len(block)
    need(not stream.read(1), "archive-changed")
    return checksum.hexdigest()


def directory_limits(stream, length):
    need(22 <= length <= ARCHIVE_MAX, "archive-byte-budget")
    stream.seek(max(0, length - 65557))
    tail = stream.read(65557)
    index = tail.rfind(b"PK\x05\x06")
    need(index >= 0 and len(tail) - index >= 22, "zip-directory")
    _, disk, central_disk, local_count, count, size, offset, comment = struct.unpack_from("<4s4H2LH", tail, index)
    need(index + 22 + comment == len(tail) and disk == central_disk == 0 and local_count == count,
         "single-disk-zip-directory")
    need(0 < count <= MEMBERS_MAX and 0 < size <= CENTRAL_MAX and
         offset + size == length - len(tail) + index, "zip-directory-budget")
    return count


def json_document(raw):
    need(len(raw) <= MEMBER_MAX, "json-byte-budget")
    # Count value starts and object keys before allocating parsed containers.
    quoted = escaped = primitive = False
    depth = tokens = 0
    for character in raw.decode("utf-8", errors="strict"):
        if quoted:
            if escaped:
                escaped = False
            elif character == "\\":
                escaped = True
            elif character == '"':
                quoted = False
        elif character == '"':
            tokens += 1
            quoted = True
            primitive = False
        elif character in "[{":
            tokens += 1
            primitive = False
            depth += 1
            need(depth <= 64, "json-depth-budget")
        elif character in "]}":
            primitive = False
            depth -= 1
        elif character in ",:" or character in " \t\r\n":
            primitive = False
        elif not primitive:
            tokens += 1
            primitive = True
        need(tokens <= JSON_TOKENS_MAX, "json-token-budget")
    def unique(pairs):
        result = {}
        for key, value in pairs:
            need(key not in result, "duplicate-json-key")
            result[key] = value
        return result
    def constant(_):
        raise InvalidBundle("nonfinite-json")
    value = json.loads(raw, object_pairs_hook=unique, parse_constant=constant)
    stack = [value]
    count = 0
    while stack:
        item = stack.pop()
        count += 1
        need(count <= JSON_TOKENS_MAX, "json-node-budget")
        if isinstance(item, dict):
            stack.extend(item.values())
        elif isinstance(item, list):
            stack.extend(item)
        elif isinstance(item, float):
            need(item == item and abs(item) != float("inf"), "nonfinite-json")
    need(type(value) is dict, "json-object")
    return value


def safe_name(name):
    need(type(name) is str and 0 < len(name) <= 1024 and
         not any(ord(char) < 32 or ord(char) == 127 for char in name) and
         "\\" not in name and not name.startswith("/") and ":" not in name and
         all(part not in ("", ".", "..") for part in name.split("/")), "unsafe-member-path")


def positioned_omissions(name, document):
    reason = "positioned-omission-record"
    parts = name.split("/")
    need(len(parts) == 3 and parts[0] == "surfaces" and parts[2] == POSITIONED_SIDECAR, reason)
    _, surface, _ = parts

    def identifier(value, kinds):
        return type(value) is str and re.fullmatch(kinds + r"-[A-Za-z0-9_.:-]{1,63}", value) is not None

    need(set(document) == {"schema", "surfaceId", "captureId", "sourceFrameRef", "omissions"} and
         document["schema"] == "leviathan.bundle-positioned-omissions.v1" and
         document["surfaceId"] == surface and identifier(surface, "surf") and
         identifier(document["captureId"], "cap") and identifier(document["sourceFrameRef"], "(?:cap|der)"), reason)
    rows = document["omissions"]
    need(type(rows) is list and 0 < len(rows) <= len(POSITIONED_MEMBERS), reason)
    prefix = f"surfaces/{surface}/"
    omitted = set()
    claims = []
    for row in rows:
        need(type(row) is dict and set(row) == {"format", "member", "code", "lineIds", "regionIds"} and
             type(row["format"]) is str and row["format"] in POSITIONED_MEMBERS and
             row["code"] == "frameUnregistered", reason)
        member = prefix + POSITIONED_MEMBERS[row["format"]]
        need(row["member"] == member and member not in omitted, reason)
        lines, regions = row["lineIds"], row["regionIds"]
        need(type(lines) is list and type(regions) is list and (lines or regions) and
             all(identifier(value, "ln") for value in lines) and
             all(identifier(value, "reg") for value in regions), reason)
        claims.append((lines, regions))
        omitted.add(member)
    binding = (surface, document["captureId"], document["sourceFrameRef"], claims)
    return binding, omitted, {prefix + member for member in POSITIONED_MEMBERS.values()} - omitted


def verify_positioned_bindings(project, bindings):
    reason = "positioned-omission-native-binding"
    surfaces = {surface: None for surface, _, _, _ in bindings}
    objects = project.get("objects")
    need(type(objects) is list, reason)
    for obj in objects:
        need(type(obj) is dict and type(obj.get("surfaces")) is list, reason)
        for surface in obj["surfaces"]:
            need(type(surface) is dict, reason)
            identity = surface.get("id")
            if type(identity) is str and identity in surfaces:
                need(surfaces[identity] is None, reason)
                surfaces[identity] = surface

    for surface, capture_id, frame_id, claims in bindings:
        native = surfaces[surface]
        need(native is not None, reason)
        captures = native.get("captures")
        need(type(captures) is list and captures and type(captures[0]) is dict, reason)
        primary = captures[0]
        frame = primary.get("frame")
        need(primary.get("id") == capture_id and type(frame) is dict and frame.get("imageRef") == frame_id, reason)
        for field, index in (("lines", 0), ("regions", 1)):
            claimed = [claim[index] for claim in claims if claim[index]]
            if not claimed:
                continue
            rows = native.get(field)
            need(type(rows) is list, "positioned-omission-native-claims")
            counts = Counter(row["id"] for row in rows if type(row) is dict and type(row.get("id")) is str)
            need(all(not (Counter(values) - counts) for values in claimed), "positioned-omission-native-claims")


def inspect(path, trusted_sha=None):
    if trusted_sha is not None:
        need(re.fullmatch(r"[a-fA-F0-9]{64}", trusted_sha) is not None, "trusted-sha256-format")
    fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK)
    with os.fdopen(fd, "rb") as stream:
        before = os.fstat(stream.fileno())
        need(stat.S_ISREG(before.st_mode), "regular-archive-required")
        declared_count = directory_limits(stream, before.st_size)
        archive_sha = digest(stream, before.st_size)
        need(trusted_sha is None or archive_sha == trusted_sha.lower(), "trusted-archive-sha256-mismatch")
        members = []
        documents = {}
        positioned = []
        names = set()
        expanded = 0
        with zipfile.ZipFile(stream, "r") as archive:
            entries = archive.infolist()
            need(len(entries) == declared_count and 0 < len(entries) <= MEMBERS_MAX, "member-count-budget")
            for entry in entries:
                safe_name(entry.orig_filename)
                need(entry.orig_filename == entry.filename, "exact-member-path")
                safe_name(entry.filename)
                need(entry.extract_version < 45, "unsupported-zip-version")
                extra_offset = 0
                while extra_offset < len(entry.extra):
                    need(extra_offset + 4 <= len(entry.extra), "invalid-zip-extra")
                    kind, size = struct.unpack_from("<HH", entry.extra, extra_offset)
                    extra_offset += 4
                    need(extra_offset + size <= len(entry.extra), "invalid-zip-extra")
                    need(kind != 1, "unsupported-zip64-extra")
                    extra_offset += size
                mode = entry.external_attr >> 16
                need(entry.filename not in names and not entry.is_dir() and
                     (stat.S_IFMT(mode) in (0, stat.S_IFREG)) and not entry.flag_bits & 1 and
                     entry.compress_type in (zipfile.ZIP_STORED, zipfile.ZIP_DEFLATED), "regular-unique-supported-member")
                need(0 <= entry.file_size <= MEMBER_MAX and entry.compress_size <= ARCHIVE_MAX, "member-byte-budget")
                expanded += entry.file_size
                need(expanded <= TOTAL_MAX, "expanded-byte-budget")
                names.add(entry.filename)
                count, checksum = 0, hashlib.sha256()
                is_positioned_sidecar = (entry.filename.startswith("surfaces/") and
                    entry.filename.endswith("/" + POSITIONED_SIDECAR))
                saved = bytearray() if entry.filename in ("manifest.json", "project.json") or is_positioned_sidecar else None
                with archive.open(entry) as member:
                    while block := member.read(65536):
                        count += len(block)
                        need(count <= entry.file_size and count <= MEMBER_MAX, "expanded-member-byte-budget")
                        checksum.update(block)
                        if saved is not None:
                            saved.extend(block)
                need(count == entry.file_size, "member-length")
                if saved is not None:
                    document = json_document(bytes(saved))
                    if is_positioned_sidecar:
                        positioned.append(positioned_omissions(entry.filename, document))
                    else:
                        documents[entry.filename] = document
                members.append({"path": entry.filename, "bytes": count, "crc32": f"{entry.CRC:08x}",
                                "sha256": checksum.hexdigest()})
        need(set(documents) == {"manifest.json", "project.json"}, "required-native-and-manifest")
        manifest, native = documents["manifest.json"], documents["project.json"]
        listed = manifest.get("files")
        need(manifest.get("format") == "leviathantext-bundle" and type(listed) is list and
             all(type(item) is str for item in listed) and len(listed) == len(set(listed)) and
             set(listed) == names - {"manifest.json"}, "exact-manifest-inventory")
        need(type(manifest.get("project")) is dict and type(native.get("project")) is dict and
             type(native["project"].get("id")) is str and native["project"]["id"] and
             manifest["project"].get("id") == native["project"]["id"], "native-manifest-project-id")
        need(type(native.get("contractVersion")) is str and native["contractVersion"] and
             manifest.get("contractVersion") == native["contractVersion"], "native-manifest-contract")
        for _, omitted, retained in positioned:
            need(not omitted & names and retained <= names, "positioned-omission-inventory")
        if positioned:
            verify_positioned_bindings(native["project"], [binding for binding, _, _ in positioned])
        image_payload_members = sum(name.startswith("images/") for name in names)
        declared_images = manifest.get("imageFilesIncluded")
        if "imageFilesIncluded" in manifest:
            need(type(declared_images) is int and declared_images == image_payload_members, "manifest-image-member-count")
        image_requested = manifest.get("imageFilesRequested")
        if "imageFilesRequested" in manifest:
            need(type(image_requested) is bool, "manifest-image-request-flag")
            need(image_requested or (image_payload_members == 0 and "images-omitted.txt" not in names),
                 "manifest-unrequested-image-output")
        if "exports-omitted.json" in names:
            need(names == {"project.json", "integrity.json", "exports-omitted.json", "manifest.json"},
                 "native-rescue-inventory")
        need(digest(stream, before.st_size) == archive_sha, "archive-changed")
        after = os.fstat(stream.fileno())
        need(before.st_size == after.st_size and before.st_mtime_ns == after.st_mtime_ns and
             before.st_ctime_ns == after.st_ctime_ns, "archive-changed")
    return {"format": "leviathan.bundle-inspection", "version": 1, "archiveSha256": archive_sha,
            "trustedArchiveSha256Matched": trusted_sha is not None, "crcVerified": True,
            "manifestInventoryMatched": True, "nativeProjectIdMatched": True, "nativeContractMatched": True,
            "bundleKind": "native-rescue" if "exports-omitted.json" in names else "ordinary",
            "imagePayloadMembers": image_payload_members,
            "positionedOmissionRecords": len(positioned),
            "positionedOmittedMembers": sum(len(omitted) for _, omitted, _ in positioned),
            "declaredImageCountMatched": True if declared_images is not None else None,
            "imageFilesRequested": image_requested,
            "imageOmissionRecordPresent": "images-omitted.txt" in names or "exports-omitted.json" in names,
            "members": sorted(members, key=lambda item: item["path"]),
            "proof": "archive-structure-and-computed-digests", "importAuthorized": False}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("bundle", type=Path)
    parser.add_argument("--trusted-sha256")
    args = parser.parse_args()
    try:
        report = inspect(args.bundle, args.trusted_sha256)
    except (ValueError, OSError, UnicodeError, zipfile.BadZipFile, RuntimeError,
            NotImplementedError, OverflowError, RecursionError, zlib.error, struct.error) as error:
        reason = str(error) if isinstance(error, InvalidBundle) else "unreadable-or-invalid-bundle"
        print(json.dumps({"status": "refused", "reason": reason}, sort_keys=True))
        return 1
    print(json.dumps(report, sort_keys=True, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
