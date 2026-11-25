import hashlib
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest import mock

SCRIPT = Path(__file__).resolve().parents[1] / "inspect-workspace-recovery.py"
spec = importlib.util.spec_from_file_location("recovery_inspector", SCRIPT)
inspector = importlib.util.module_from_spec(spec)
spec.loader.exec_module(inspector)

SCOPE = {"workspaceNamespace": "11111111-1111-4111-8111-111111111111", "accountId": "account",
         "projectId": "col-example", "surfaceId": "surf-example", "lineId": "ln-example", "layer": "L1Diplomatic"}
# The known browser storage key prefix is independent of the inspector.
PREFIX = ("leviathan:workspace-draft:v1:%5B%2211111111-1111-4111-8111-111111111111%22%2C%22account%22"
          "%2C%22col-example%22%2C%22surf-example%22%2C%22ln-example%22%2C%22L1Diplomatic%22%5D:")
PRIVATE = "α\u0313β 😀 \ud800 private transcript"


def record(name, parent=None, scope=SCOPE, **changes):
    snapshot = {"schemaVersion": 1, "scope": scope, "base": {"revisionId": "rev-base", "text": PRIVATE},
                "draftText": PRIVATE, "frame": None, "undo": None, "geometry": None, "readingOrder": None,
                "unconfirmedWrites": [{"version": 1, "kind": "unknown", "data": {"text": PRIVATE}}]}
    snapshot.update(changes)
    raw = json.dumps({"version": 1, "recordId": name, "parentRecordId": parent, "snapshot": snapshot}, indent=1)
    return {"key": PREFIX + name, "raw": " \r\n" + raw + "\n "}


def packet(rows, scope=SCOPE):
    return json.dumps({"format": "leviathan.workspace-recovery", "version": 1, "scope": scope,
                       "records": rows}, ensure_ascii=True).encode()


class InspectionTests(unittest.TestCase):
    def test_linear_and_empty_file_do_not_settle_writes(self):
        for rows, tip in (([], []), ([record("first"), record("second", "first")], ["second"])):
            with self.subTest(tip=tip):
                result = inspector.inspect_packet(packet(rows))
                self.assertEqual(result["lineage"]["tips"], tip)
                self.assertEqual(result["recordCount"], len(rows))
                self.assertFalse(result["replayAuthorized"])
                self.assertEqual(result["proof"], "file-structure-only")

    def test_branches_missing_and_cycles_remain_separate_findings(self):
        rows = [record("branch-b", "root"), record("root"), record("branch-a", "root"),
                record("partial", "absent"), record("cycle-b", "cycle-a"), record("cycle-a", "cycle-b"),
                record("from-cycle", "cycle-a")]
        result = inspector.inspect_packet(packet(rows))
        self.assertEqual(result["lineage"], {"roots": ["root"], "tips": ["branch-a", "branch-b", "from-cycle", "partial"],
            "missingParents": [{"recordId": "partial", "parentRecordId": "absent"}], "cycles": [["cycle-a", "cycle-b"]]})
        self.assertTrue(all(x["unconfirmedWriteCount"] == 1 for x in result["records"]))
        self.assertNotIn("private transcript", json.dumps(result))
        self.assertNotIn("account", json.dumps(result))

    def test_exact_original_raw_hash_covers_whitespace_and_lone_unit(self):
        row = record("test")
        row["raw"] = row["raw"].replace("\\ud800", "\ud800")
        data = packet([row])
        result = inspector.inspect_packet(data)
        self.assertEqual(result["inputSha256"], hashlib.sha256(data).hexdigest())
        self.assertEqual(result["records"][0]["rawUtf16LeSha256"],
                         hashlib.sha256(row["raw"].encode("utf-16-le", "surrogatepass")).hexdigest())
        self.assertEqual(result["records"][0]["rawTextEncoderBytes"],
                         len(row["raw"].replace("\ud800", "\ufffd").encode()))

    def test_scope_binding_refuses_foreign_or_mismatched_records(self):
        foreign = dict(SCOPE, accountId="other")
        for row in (record("a", scope=foreign), {**record("a"), "key": PREFIX + "b"}):
            with self.subTest(row=row["key"]), self.assertRaises(inspector.InvalidPacket):
                inspector.inspect_packet(packet([row]))
        for scope in (dict(SCOPE, accountId="usr-local"), dict(SCOPE, accountId="usr-bootstrap")):
            with self.subTest(scope=scope), self.assertRaisesRegex(inspector.InvalidPacket, "scope-schema"):
                inspector.inspect_packet(packet([], scope))

    def test_duplicate_keys_ids_and_self_links_refuse(self):
        row = record("a")
        duplicate_json = {**row, "raw": row["raw"].replace('"recordId":', '"recordId":"a","recordId":', 1)}
        for rows in ([row, row], [duplicate_json], [record("a", "a")]):
            with self.subTest(rows=len(rows)), self.assertRaises(inspector.InvalidPacket):
                inspector.inspect_packet(packet(rows))
        with self.assertRaisesRegex(inspector.InvalidPacket, "duplicate-json-key"):
            inspector.inspect_packet(packet([]).replace(b'"version":', b'"version":1,"version":', 1))

    def test_refuses_malformed_snapshot_without_echo(self):
        for row in (record("a", frame=[]), record("a", unconfirmedWrites=[None]),
                    record("a", unconfirmedWrites=[{"version": 1, "kind": "generated", "data": {"authorization": PRIVATE}}])):
            with self.subTest(row=row["key"]), self.assertRaises(inspector.InvalidPacket) as failure:
                inspector.inspect_packet(packet([row]))
            self.assertNotIn("private transcript", str(failure.exception))

    def test_exact_forbidden_names_match_browser_end_anchor(self):
        def with_opaque_key(key):
            return packet([record("a", undo={"version": 1, "kind": "generated", "data": {key: PRIVATE}})])

        compatible = with_opaque_key("constructor\n")
        result = inspector.compare_packets(compatible, compatible)
        self.assertEqual(result["sameRecordCount"], 1)
        self.assertTrue(result["allOriginalRecordsRetained"])
        for key in ("constructor", "__proto__", "Prototype", "authorization\n"):
            with self.subTest(key=key), self.assertRaisesRegex(inspector.InvalidPacket, "^unsafe-record-property$"):
                inspector.inspect_packet(with_opaque_key(key))

    def test_fixed_byte_count_depth_and_node_caps(self):
        with self.assertRaisesRegex(inspector.InvalidPacket, "packet-byte-budget"):
            inspector.inspect_packet(b" " * (inspector.PACKET_MAX + 1))
        with self.assertRaisesRegex(inspector.InvalidPacket, "record-count-budget"):
            inspector.inspect_packet(packet([record("a")] * (inspector.COUNT_MAX + 1)))
        with self.assertRaisesRegex(inspector.InvalidPacket, "record-byte-budget"):
            inspector.inspect_packet(packet([record("a", draftText="x" * inspector.RAW_MAX)]))
        with self.assertRaisesRegex(inspector.InvalidPacket, "aggregate-record-budget"):
            inspector.inspect_packet(packet([record(str(i), draftText="x" * 1_500_000) for i in range(3)]))
        with self.assertRaisesRegex(inspector.InvalidPacket, "json-depth"):
            inspector.inspect_packet(packet([{"key": PREFIX + "a", "raw": "[" * 33 + "]" * 33}]))
        with self.assertRaisesRegex(inspector.InvalidPacket, "record-node-budget"):
            inspector.inspect_packet(packet([record("a", undo={"version": 1, "kind": "data", "data": [0] * 50_000})]))

    def test_token_caps_refuse_before_materializing_large_json_containers(self):
        with mock.patch.object(inspector.json, "loads", side_effect=AssertionError("JSON parser ran")):
            with self.assertRaisesRegex(inspector.InvalidPacket, "json-token-budget"):
                inspector.inspect_packet(("[" + ",".join(["0"] * 5000) + "]").encode())
            with self.assertRaisesRegex(inspector.InvalidPacket, "json-token-budget"):
                inspector.strict_json("[" + ",".join(["0"] * 100_001) + "]", 32, 100_000)

    def test_rejects_nonfinite_json_and_invalid_utf8(self):
        for numeric in ("1e999", "-0", "-1e-999", "NaN"):
            row = record("a", frame={"width": 1})
            row["raw"] = row["raw"].replace('"width": 1', f'"width": {numeric}')
            with self.subTest(numeric=numeric), self.assertRaisesRegex(inspector.InvalidPacket, "invalid-json-number"):
                inspector.inspect_packet(packet([row]))
        with self.assertRaisesRegex(inspector.InvalidPacket, "invalid-utf8"):
            inspector.inspect_packet(b"\xff")

    def test_legacy_mixed_utf16_scope_matches_browser_storage_key(self):
        scope = dict(SCOPE, projectId="col-😀")
        row = record("mixed", scope=scope)
        row["key"] = PREFIX.replace("col-example", "col-%F0%9F%98%80") + "mixed"
        row["raw"] = row["raw"].replace("\\ud83d\\ude00", "\\ud83d" + "\ude00", 1)
        report = inspector.inspect_packet(packet([row], scope))
        self.assertEqual(report["lineage"]["tips"], ["mixed"])
        self.assertEqual(report["records"][0]["rawUtf16LeSha256"],
                         hashlib.sha256(row["raw"].encode("utf-16-le", "surrogatepass")).hexdigest())

    def test_finite_legacy_numbers_and_javascript_regex_line_boundaries(self):
        row = record("wide", undo={"version": 1, "kind": "generated",
                                  "data": {"api\u2028key": 0, "api\rkey": 0}})
        row["raw"] = row["raw"].replace('"api\\rkey": 0', '"api\\rkey": -1' + "0" * 308)
        report = inspector.inspect_packet(packet([row]))
        self.assertEqual(report["recordCount"], 1)

    def test_opt_in_counts_occurrences_without_values_or_record_ids(self):
        def marker(kind, data):
            return {"version": 1, "kind": kind, "data": data}

        def manual(phase, **changes):
            data = {"token": 1, "operation": "generated-operation", "phase": phase, "lineId": SCOPE["lineId"],
                    "surfaceId": SCOPE["surfaceId"], "targetLayer": "L2Editorial", "sourceRevisionId": "rev-private",
                    "request": {"text": PRIVATE}, "followup": None, "editorialBase": {"state": "unknown"},
                    "knownRevisionId": "rev-private" if phase in ("partial", "link-pending", "acknowledged") else None,
                    "knownResultId": None, "linkAttempted": phase == "link-pending", "linkAcknowledged": False}
            return marker("line-editor-manual-workflow", {**data, **changes})

        prepared = marker("line-editor-write", {"submitted": PRIVATE, "parentRevisionId": None, "acknowledged": False})
        acknowledged = marker("line-editor-write", {**prepared["data"], "acknowledged": True})
        spoofed = marker("line-editor-write", {**prepared["data"], "acknowledged": 1})
        markers = [prepared, acknowledged, spoofed, manual("pending"), manual("link-pending"), manual("unknown"),
                   manual("partial"), manual("acknowledged"), manual("partial", knownRevisionId=None),
                   manual("pending", surfaceId="other"), marker("future-kind", PRIVATE)]
        data = packet([record("generated-record-one", unconfirmedWrites=markers),
                       record("generated-record-two", "generated-record-one", unconfirmedWrites=[prepared])])
        self.assertEqual(inspector.inspect_packet(data, stored_markers=True), {
            "mountedEvidence": "not-observable-from-packet",
            "storedMarkerOccurrences": {"diplomatic-prepared-or-unknown": 2, "diplomatic-marked-acknowledged": 1,
                                        "manual-prepared-or-unknown": 2, "manual-unknown": 1, "manual-partial": 1,
                                        "manual-marked-acknowledged": 1, "unrecognized": 4},
        })
        default = inspector.inspect_packet(data)
        self.assertNotIn("storedMarkerOccurrences", default)
        self.assertEqual([r["unconfirmedWriteCount"] for r in default["records"]], [11, 1])

    def test_opt_in_cli_preserves_refusals_and_reports_empty_as_unobservable(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "packet.json"
            argv = [sys.executable, "-I", "-B", str(SCRIPT)]
            path.write_bytes(packet([]))
            result = subprocess.run([*argv, "--stored-markers", str(path)], capture_output=True, timeout=4, check=True)
            report = json.loads(result.stdout)
            self.assertEqual(report["mountedEvidence"], "not-observable-from-packet")
            self.assertEqual(sum(report["storedMarkerOccurrences"].values()), 0)
            path.write_bytes(packet([record("broken", unconfirmedWrites=[None])]))
            default = subprocess.run([*argv, str(path)], capture_output=True, timeout=4)
            opt_in = subprocess.run([*argv, "--stored-markers", str(path)], capture_output=True, timeout=4)
            self.assertEqual((default.returncode, default.stdout, default.stderr),
                             (opt_in.returncode, opt_in.stdout, opt_in.stderr))
            self.assertEqual(opt_in.returncode, 1)

    def test_cli_refuses_symlinks_and_fifos_and_leaves_bytes_exact(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            source = root / "packet.json"
            data = packet([record("first")])
            source.write_bytes(data)
            link = root / "link"
            link.symlink_to(source)
            fifo = root / "fifo"
            os.mkfifo(fifo)
            for path, expected in ((source, 0), (link, 1), (fifo, 1)):
                result = subprocess.run([sys.executable, "-I", "-B", str(SCRIPT), str(path)], capture_output=True, timeout=4)
                self.assertEqual(result.returncode, expected)
                self.assertEqual(result.stderr, b"")
                self.assertNotIn(b"private transcript", result.stdout)
            self.assertEqual(source.read_bytes(), data)

    def test_trusted_hash_checks_exact_packet_before_parse_in_both_modes(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "packet.json"
            data = packet([record("first")])
            path.write_bytes(data)
            expected = hashlib.sha256(data).hexdigest().upper()
            for flags in ([], ["--stored-markers"]):
                argv = [sys.executable, "-I", "-B", str(SCRIPT), *flags, str(path)]
                plain = subprocess.run(argv, capture_output=True, timeout=4, check=True)
                trusted = subprocess.run([*argv, "--trusted-sha256", expected],
                                         capture_output=True, timeout=4, check=True)
                self.assertEqual(trusted.stdout, plain.stdout)
                for changed in (data + b" ", b"not valid JSON"):
                    path.write_bytes(changed)
                    refusal = subprocess.run([*argv, "--trusted-sha256", expected],
                                             capture_output=True, timeout=4)
                    self.assertEqual(refusal.returncode, 1)
                    self.assertEqual(json.loads(refusal.stdout),
                                     {"status": "refused", "reason": "trusted-packet-sha256-mismatch"})
                    self.assertEqual(refusal.stderr, b"")
                    self.assertEqual(path.read_bytes(), changed)
                path.write_bytes(data)
            bad_hash = subprocess.run([*argv, "--trusted-sha256", "invalid"], capture_output=True, timeout=4)
            self.assertEqual(bad_hash.returncode, 1)
            self.assertEqual(json.loads(bad_hash.stdout),
                             {"status": "refused", "reason": "trusted-sha256-format"})

    def test_comparison_distinguishes_raw_changes_missing_and_new_records(self):
        same = record("generated-same")
        changed = record("generated-changed")
        older = packet([same, changed, record("generated-removed")])
        newer = packet([record("generated-added"), {**changed, "raw": changed["raw"] + " "}, same])
        result = inspector.compare_packets(older, newer)
        self.assertEqual((1, 1, 1, 1), tuple(result[key] for key in
                         ("sameRecordCount", "changedRecordCount", "originalOnlyCount", "candidateOnlyCount")))
        self.assertFalse(result["allOriginalRecordsRetained"])
        self.assertFalse(result["replayAuthorized"])
        self.assertEqual(result["mountedEvidence"], "not-observable-from-packet")
        self.assertNotIn("generated-", json.dumps(result))
        self.assertNotIn("private transcript", json.dumps(result))
        kept = inspector.compare_packets(older, packet([changed, same, record("generated-removed"), record("new")]))
        self.assertTrue(kept["allOriginalRecordsRetained"])
        self.assertEqual(1, kept["candidateOnlyCount"])
        with self.assertRaisesRegex(inspector.InvalidPacket, "comparison-scope-mismatch"):
            inspector.compare_packets(packet([]), packet([], dict(SCOPE, accountId="another")))

    def test_comparison_cli_uses_both_trusted_digests_and_preserves_input(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            older, newer = root / "older.json", root / "newer.json"
            a, b = packet([record("first")]), packet([record("first"), record("second", "first")])
            older.write_bytes(a)
            newer.write_bytes(b)
            argv = [sys.executable, "-I", "-B", str(SCRIPT), str(older), "--compare-to", str(newer),
                    "--trusted-sha256", hashlib.sha256(a).hexdigest(), "--trusted-comparison-sha256"]
            valid = subprocess.run([*argv, hashlib.sha256(b).hexdigest()], capture_output=True, timeout=4, check=True)
            self.assertTrue(json.loads(valid.stdout)["allOriginalRecordsRetained"])
            wrong = subprocess.run([*argv, "0" * 64], capture_output=True, timeout=4)
            self.assertEqual(wrong.returncode, 1)
            self.assertEqual(json.loads(wrong.stdout),
                             {"status": "refused", "reason": "trusted-packet-sha256-mismatch"})
            self.assertEqual((older.read_bytes(), newer.read_bytes()), (a, b))


if __name__ == "__main__":
    unittest.main()
