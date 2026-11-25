import hashlib
import io
import importlib.util
import json
import os
from pathlib import Path
import stat
import struct
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch
import zipfile

SCRIPT = Path(__file__).resolve().parents[1] / "inspect-project-bundle.py"
spec = importlib.util.spec_from_file_location("bundle_inspector", SCRIPT)
inspector = importlib.util.module_from_spec(spec)
spec.loader.exec_module(inspector)
PRIVATE = "private generated transcription ἀ"


class Controls(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.path = self.root / "bundle.zip"

    def bundle(self, rescue=False, mutate=None, extras=None, compression=zipfile.ZIP_DEFLATED):
        names = ["project.json", "integrity.json", "exports-omitted.json"] if rescue else ["project.json", "surfaces/surf/alto.xml"]
        native = {"contractVersion": "C0-0.4-draft", "project": {"id": "col-generated", "name": PRIVATE, "objects": []}}
        manifest = {"format": "leviathantext-bundle", "contractVersion": "C0-0.4-draft",
                    "project": {"id": "col-generated", "name": PRIVATE}, "files": names}
        content = {"project.json": json.dumps(native).encode(), "manifest.json": json.dumps(manifest).encode()}
        content.update({name: b"generated bounded content" for name in names if name != "project.json"})
        if mutate:
            mutate(content)
        with zipfile.ZipFile(self.path, "w", compression=compression) as archive:
            for name, raw in content.items():
                archive.writestr(name, raw)
            for name, raw in extras or []:
                archive.writestr(name, raw)
        return self.path.read_bytes()

    def test_ordinary_and_native_rescue_exact_inventory_crc_and_computed_digests(self):
        for rescue in (False, True):
            with self.subTest(rescue=rescue):
                data = self.bundle(rescue)
                original = hashlib.sha256(data).hexdigest()
                report = inspector.inspect(self.path, original.upper())
                self.assertEqual(report["archiveSha256"], original)
                self.assertTrue(report["trustedArchiveSha256Matched"])
                self.assertEqual(report["bundleKind"], "native-rescue" if rescue else "ordinary")
                self.assertTrue(all(report[key] for key in ("crcVerified", "manifestInventoryMatched",
                    "nativeProjectIdMatched", "nativeContractMatched")))
                self.assertFalse(report["importAuthorized"])
                self.assertNotIn(PRIVATE, json.dumps(report))
                with zipfile.ZipFile(self.path) as archive:
                    for member in report["members"]:
                        raw = archive.read(member["path"])
                        self.assertEqual(member["sha256"], hashlib.sha256(raw).hexdigest())
                        self.assertEqual(member["bytes"], len(raw))
                self.assertEqual(self.path.read_bytes(), data)
                self.assertEqual(sorted(p.name for p in self.root.iterdir()), ["bundle.zip"])

    def test_reports_image_members_and_refuses_inconsistent_declared_count(self):
        def change(count, requested=True, include_image=True):
            def mutate(content):
                manifest = json.loads(content["manifest.json"])
                manifest["files"] += ["images-omitted.txt"]
                manifest["imageFilesIncluded"] = count
                if requested is not None:
                    manifest["imageFilesRequested"] = requested
                if include_image:
                    manifest["files"].append("images/cap-generated.png")
                    content["images/cap-generated.png"] = b"generated member, not decoded"
                content["manifest.json"] = json.dumps(manifest).encode()
                content["images-omitted.txt"] = b"generated omission record"
            return mutate

        self.bundle(mutate=change(1))
        report = inspector.inspect(self.path)
        self.assertEqual(report["imagePayloadMembers"], 1)
        self.assertTrue(report["declaredImageCountMatched"])
        self.assertTrue(report["imageFilesRequested"])
        self.assertTrue(report["imageOmissionRecordPresent"])
        self.bundle(mutate=change(2))
        with self.assertRaisesRegex(inspector.InvalidBundle, "manifest-image-member-count"):
            inspector.inspect(self.path)
        self.bundle(mutate=change(1, requested=None))
        self.assertIsNone(inspector.inspect(self.path)["imageFilesRequested"])
        for count, included in ((1, True), (0, False)):
            with self.subTest(included=included):
                before = self.bundle(mutate=change(count, requested=False, include_image=included))
                with self.assertRaisesRegex(inspector.InvalidBundle, "manifest-unrequested-image-output"):
                    inspector.inspect(self.path)
                self.assertEqual(self.path.read_bytes(), before)

    def test_positioned_omission_sidecar_reports_absent_members_without_exporting_evidence_ids(self):
        before = self.bundle(mutate=self.positioned_bundle())
        report = inspector.inspect(self.path)
        self.assertEqual(report["positionedOmissionRecords"], 1)
        self.assertEqual(report["positionedOmittedMembers"], 1)
        self.assertNotIn("ln-private-positioned", json.dumps(report))
        self.assertEqual(self.path.read_bytes(), before)
        self.bundle()
        self.assertEqual(inspector.inspect(self.path)["positionedOmittedMembers"], 0)

    def test_positioned_omission_sidecar_refuses_contradictory_or_malformed_claims(self):
        for problem in ("present", "unknown-format", "wrong-member", "wrong-surface", "duplicate",
                        "empty-identities", "bad-code", "missing-unreported-member"):
            with self.subTest(problem=problem):
                before = self.bundle(mutate=self.positioned_bundle(problem))
                with self.assertRaisesRegex(inspector.InvalidBundle, "positioned-omission"):
                    inspector.inspect(self.path)
                self.assertEqual(self.path.read_bytes(), before)

    def test_positioned_omission_sidecar_requires_exact_native_primary_capture_and_frame(self):
        for problem in ("wrong-capture", "wrong-frame", "secondary-capture", "missing-native-surface",
                        "duplicate-native-surface"):
            with self.subTest(problem=problem):
                before = self.bundle(mutate=self.positioned_bundle(problem))
                with self.assertRaisesRegex(inspector.InvalidBundle, "positioned-omission-native-binding"):
                    inspector.inspect(self.path)
                self.assertEqual(self.path.read_bytes(), before)

    def test_positioned_omission_sidecar_refuses_unbacked_surface_claims(self):
        for problem in ("unknown-line", "wrong-surface-line", "unknown-region", "wrong-surface-region",
                        "excess-line", "excess-region"):
            with self.subTest(problem=problem):
                before = self.bundle(mutate=self.positioned_bundle(problem))
                with self.assertRaisesRegex(inspector.InvalidBundle, "positioned-omission-native-claims"):
                    inspector.inspect(self.path)
                self.assertEqual(self.path.read_bytes(), before)

    def test_positioned_omission_sidecar_preserves_native_and_cross_format_repetition(self):
        before = self.bundle(mutate=self.positioned_bundle("compatible-repetition"))
        report = inspector.inspect(self.path)
        self.assertEqual((report["positionedOmissionRecords"], report["positionedOmittedMembers"]), (1, 2))
        self.assertNotIn("reg-private-positioned", json.dumps(report))
        self.assertEqual(self.path.read_bytes(), before)

    @staticmethod
    def positioned_bundle(problem=None):
        def mutate(content):
            prefix = "surfaces/surf-scope"
            sidecar = prefix + "/positioned-exports-omitted.json"
            row = {"format": "alto", "member": prefix + "/alto.xml", "code": "frameUnregistered",
                   "lineIds": ["ln-private-positioned"], "regionIds": []}
            document = {"schema": "leviathan.bundle-positioned-omissions.v1", "surfaceId": "surf-scope",
                        "captureId": "cap-main", "sourceFrameRef": "der-main", "omissions": [row]}
            surface = {"id": "surf-scope", "captures": [
                {"id": "cap-main", "frame": {"imageRef": "der-main"}},
                {"id": "cap-second", "frame": {"imageRef": "cap-second"}},
            ], "lines": [{"id": "ln-private-positioned"}], "regions": [{"id": "reg-private-positioned"}]}
            surfaces = [surface]
            del content["surfaces/surf/alto.xml"]
            content[prefix + "/hocr.html"] = b"generated intact"
            content[prefix + "/abbyy.xml"] = b"generated intact"
            if problem == "present":
                content[row["member"]] = b"contradicts omission"
            elif problem == "unknown-format":
                row["format"] = "pdf"
            elif problem == "wrong-member":
                row["member"] = "surfaces/surf-other/alto.xml"
            elif problem == "wrong-surface":
                document["surfaceId"] = "surf-other"
            elif problem == "duplicate":
                document["omissions"].append(row.copy())
            elif problem == "empty-identities":
                row["lineIds"] = []
            elif problem == "bad-code":
                row["code"] = "inputMissing"
            elif problem == "missing-unreported-member":
                del content[prefix + "/abbyy.xml"]
            elif problem == "wrong-capture":
                document["captureId"] = "cap-unrelated"
            elif problem == "wrong-frame":
                document["sourceFrameRef"] = "der-unrelated"
            elif problem == "secondary-capture":
                document.update(captureId="cap-second", sourceFrameRef="cap-second")
            elif problem == "missing-native-surface":
                surface["id"] = "surf-other"
            elif problem == "duplicate-native-surface":
                surfaces.append(surface.copy())
            elif problem == "unknown-line":
                row["lineIds"] = ["ln-absent"]
            elif problem == "wrong-surface-line":
                row["lineIds"] = ["ln-other"]
                surfaces.append({"id": "surf-other", "lines": [{"id": "ln-other"}], "regions": []})
            elif problem == "unknown-region":
                row["regionIds"] = ["reg-absent"]
            elif problem == "wrong-surface-region":
                row["regionIds"] = ["reg-other"]
                surfaces.append({"id": "surf-other", "lines": [], "regions": [{"id": "reg-other"}]})
            elif problem == "excess-line":
                row["lineIds"] *= 2
            elif problem == "excess-region":
                row["regionIds"] = ["reg-private-positioned"] * 2
            elif problem == "compatible-repetition":
                surface["regions"] *= 2
                row["regionIds"] = ["reg-private-positioned"] * 2
                document["omissions"].append(dict(row, format="hocr", member=prefix + "/hocr.html", regionIds=[]))
                del content[prefix + "/hocr.html"]
            native = json.loads(content["project.json"])
            native["project"]["objects"] = [{"surfaces": surfaces}]
            content["project.json"] = json.dumps(native).encode()
            content[sidecar] = json.dumps(document).encode()
            manifest = json.loads(content["manifest.json"])
            manifest["files"] = [name for name in content if name != "manifest.json"]
            content["manifest.json"] = json.dumps(manifest).encode()
        return mutate

    def test_manifest_inventory_native_id_and_contract_mismatch(self):
        for field in ("files", "id", "contractVersion"):
            def change(content):
                manifest = json.loads(content["manifest.json"])
                if field == "id":
                    manifest["project"]["id"] = "col-other"
                else:
                    manifest[field] = [] if field == "files" else "foreign-version"
                content["manifest.json"] = json.dumps(manifest).encode()
            self.bundle(mutate=change)
            with self.subTest(field=field), self.assertRaises(inspector.InvalidBundle):
                inspector.inspect(self.path)

    def test_rejects_crc_corruption_trusted_hash_and_duplicate_members(self):
        self.bundle(compression=zipfile.ZIP_STORED)
        data = bytearray(self.path.read_bytes())
        offset = data.index(b"generated bounded content")
        data[offset] ^= 1
        self.path.write_bytes(data)
        with self.assertRaises(zipfile.BadZipFile):
            inspector.inspect(self.path)
        self.bundle()
        with self.assertRaisesRegex(inspector.InvalidBundle, "trusted-archive"):
            inspector.inspect(self.path, "0" * 64)
        self.bundle(extras=[("project.json", b"{}")])
        with self.assertRaisesRegex(inspector.InvalidBundle, "regular-unique"):
            inspector.inspect(self.path)

    def test_unsafe_names_symlink_and_directory_members(self):
        for name in ("../escape", "/absolute", "a//b", "a/./b", "a\\b", "C:drive", "dir/"):
            self.bundle(extras=[(name, b"x")])
            with self.subTest(name=name), self.assertRaises(inspector.InvalidBundle):
                inspector.inspect(self.path)
        self.bundle()
        with zipfile.ZipFile(self.path, "a") as archive:
            entry = zipfile.ZipInfo("link")
            entry.create_system = 3
            entry.external_attr = (stat.S_IFLNK | 0o777) << 16
            archive.writestr(entry, b"project.json")
        with self.assertRaises(inspector.InvalidBundle):
            inspector.inspect(self.path)

    def test_json_duplicate_depth_node_and_archive_member_caps(self):
        self.bundle(mutate=lambda content: content.update({"project.json": b'{"project":{},"project":{}}'}))
        with self.assertRaisesRegex(inspector.InvalidBundle, "duplicate-json"):
            inspector.inspect(self.path)
        self.bundle(mutate=lambda content: content.update({"project.json": b'{"a":' + b"[" * 65 + b"0" + b"]" * 65 + b"}"}))
        with self.assertRaisesRegex(inspector.InvalidBundle, "json-depth"):
            inspector.inspect(self.path)
        self.bundle(mutate=lambda content: content.update({"project.json": b"x" * (inspector.MEMBER_MAX + 1)}))
        with self.assertRaisesRegex(inspector.InvalidBundle, "member-byte"):
            inspector.inspect(self.path)
        self.bundle()
        raw = bytearray(self.path.read_bytes())
        pos = raw.rfind(b"PK\x05\x06")
        struct.pack_into("<H", raw, pos + 10, inspector.MEMBERS_MAX + 1)
        struct.pack_into("<H", raw, pos + 8, inspector.MEMBERS_MAX + 1)
        self.path.write_bytes(raw)
        with self.assertRaisesRegex(inspector.InvalidBundle, "zip-directory-budget"):
            inspector.inspect(self.path)

    def test_original_central_name_nul_cannot_hide_behind_zipfile_truncation(self):
        self.bundle(extras=[("hidden-member", b"bounded generated bytes")], compression=zipfile.ZIP_STORED)
        raw = self.path.read_bytes()
        self.assertEqual(raw.count(b"hidden-member"), 2)
        raw = raw.replace(b"hidden-member", b"hidden\x00member")
        self.path.write_bytes(raw)
        with zipfile.ZipFile(self.path) as archive:
            entry = next(item for item in archive.infolist() if item.orig_filename.startswith("hidden"))
            self.assertEqual(entry.filename, "hidden")
            self.assertEqual(entry.orig_filename, "hidden\x00member")
        with self.assertRaisesRegex(inspector.InvalidBundle, "unsafe-member-path"):
            inspector.inspect(self.path)

    def test_conservative_version_and_zip64_extra_are_refused(self):
        self.bundle()
        raw = bytearray(self.path.read_bytes())
        central = raw.index(b"PK\x01\x02")
        struct.pack_into("<H", raw, central + 6, 45)
        self.path.write_bytes(raw)
        with self.assertRaisesRegex(inspector.InvalidBundle, "unsupported-zip-version"):
            inspector.inspect(self.path)
        self.bundle()
        with zipfile.ZipFile(self.path, "a") as archive:
            entry = zipfile.ZipInfo("future-extra")
            entry.extra = struct.pack("<HHQQ", 1, 16, 1, 1)
            archive.writestr(entry, b"x")
        with self.assertRaisesRegex(inspector.InvalidBundle, "unsupported-zip64-extra"):
            inspector.inspect(self.path)

    def test_archive_hash_stops_at_observed_length_plus_one(self):
        class GrowingStream(io.BytesIO):
            def __init__(self, data):
                super().__init__(data)
                self.requested = []
            def read(self, size=-1):
                self.assert_bound(size)
                self.requested.append(size)
                return super().read(size)
            @staticmethod
            def assert_bound(size):
                if size < 0 or size > 65536:
                    raise AssertionError("unbounded hash read")
        stream = GrowingStream(b"original" + b"x" * 100000)
        with self.assertRaisesRegex(inspector.InvalidBundle, "archive-changed"):
            inspector.digest(stream, 8)
        self.assertEqual(stream.tell(), 9)
        self.assertEqual(stream.requested, [8, 1])
        exact = GrowingStream(b"original")
        self.assertEqual(inspector.digest(exact, 8), hashlib.sha256(b"original").hexdigest())

    def test_json_tokens_refuse_before_parser_allocation(self):
        raw = b'{"values":[' + b'0,' * inspector.JSON_TOKENS_MAX + b'0]}'
        with patch.object(inspector.json, "loads") as parse, self.assertRaisesRegex(
                inspector.InvalidBundle, "json-token-budget"):
            inspector.json_document(raw)
        parse.assert_not_called()
        with patch.object(inspector, "JSON_TOKENS_MAX", 3):
            with patch.object(inspector.json, "loads") as parse, self.assertRaisesRegex(
                    inspector.InvalidBundle, "json-token-budget"):
                inspector.json_document(b'{"a":0,"b":0}')
            parse.assert_not_called()
        self.assertEqual(inspector.json_document(b'{"a":"commas, quotes\\" and [brackets]","b":123}'),
                         {"a": 'commas, quotes" and [brackets]', "b": 123})

    def test_cli_overlong_integer_has_controlled_confidential_refusal(self):
        raw = b'{"private":"' + PRIVATE.encode() + b'","huge":' + b'9' * 10000 + b'}'
        self.bundle(mutate=lambda content: content.update({"project.json": raw}))
        reply = subprocess.run([sys.executable, "-I", "-B", str(SCRIPT), str(self.path)],
                               capture_output=True, timeout=4)
        self.assertEqual(reply.returncode, 1)
        self.assertEqual(reply.stderr, b"")
        self.assertEqual(json.loads(reply.stdout), {"status": "refused", "reason": "unreadable-or-invalid-bundle"})
        self.assertNotIn(PRIVATE.encode(), reply.stdout)

    def test_cli_selected_file_only_no_follow_no_content_errors(self):
        data = self.bundle()
        link = self.root / "link.zip"
        link.symlink_to(self.path)
        fifo = self.root / "fifo"
        os.mkfifo(fifo)
        for path, code in ((self.path, 0), (link, 1), (fifo, 1)):
            reply = subprocess.run([sys.executable, "-I", "-B", str(SCRIPT), str(path)],
                                   capture_output=True, timeout=4)
            self.assertEqual(reply.returncode, code)
            self.assertEqual(reply.stderr, b"")
            self.assertNotIn(PRIVATE.encode(), reply.stdout)
        self.assertEqual(self.path.read_bytes(), data)


if __name__ == "__main__":
    unittest.main()
