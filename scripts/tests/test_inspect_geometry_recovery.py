import copy
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

SCRIPT = Path(__file__).resolve().parents[1] / "inspect-geometry-recovery.py"
FIXTURES = Path(__file__).resolve().parents[2] / "web/src/app/fixtures"
spec = importlib.util.spec_from_file_location("geometry_recovery_inspector", SCRIPT)
inspector = importlib.util.module_from_spec(spec)
spec.loader.exec_module(inspector)

SCOPE = {"origin": "https://leviathan.example", "area": "localStorage",
         "workspaceNamespace": "11111111-1111-4111-8111-111111111111", "accountId": "usr-private",
         "projectId": "col-private", "surfaceId": "surf-private", "captureId": "cap-private",
         "frameRef": "der-private", "sourceWidth": 400, "sourceHeight": 300,
         "recordedSourceChecksum": {"algorithm": "sha256", "digest": "d" * 64},
         "observedSourceChecksum": {"algorithm": "sha256", "digest": "a" * 64},
         "derivativeId": "c" * 64, "displayChecksum": {"algorithm": "sha256", "digest": "b" * 64}}
GEOMETRY = {"polygon": [{"x": 10, "y": 20}, {"x": 40, "y": 20}],
            "baseline": [{"x": 10, "y": 18}, {"x": 40, "y": 18}]}
EXPECTED_GEOMETRY = {"polygon": [{"x": 1, "y": 2}, {"x": 3, "y": 2}],
                     "baseline": [{"x": 1, "y": 1}, {"x": 3, "y": 1}]}
NOTICE = ("Read-only copy of currently visible recovery evidence. Prepared records do not prove dispatch or commit. "
          "This packet carries no replay authority.")


def records():
    return copy.deepcopy({
        "lineGeometry": [{"operationId": "op-private-geometry", "state": "acknowledged",
            "scope": {**SCOPE, "lineId": "ln-one-private", "regionId": "reg-one-private"},
            "submitted": GEOMETRY, "expected": EXPECTED_GEOMETRY,
            "response": {"lineId": "ln-one-private", "frameRef": "der-private", **GEOMETRY}}],
        "lineCreations": [{"operationId": "op-private-creation", "state": "acknowledged",
            "scope": {**SCOPE, "regionId": "reg-one-private"}, "submitted": GEOMETRY,
            "expected": {"lineIds": ["ln-one-private"], "regionIds": ["reg-one-private"]},
            "response": {"lineId": "ln-new-private", "regionId": "reg-one-private", "frameRef": "der-private", **GEOMETRY}}],
        "lineRestructures": [{"operationId": "op-private-split", "state": "acknowledged", "scope": SCOPE,
            "submitted": {"kind": "split", "lineId": "ln-one-private", "geometry": GEOMETRY, "splitY": 30},
            "expectedLineIds": ["ln-one-private", "ln-two-private"],
            "response": {"kind": "split", "topLineId": "ln-top-private", "bottomLineId": "ln-bottom-private"}}],
        "regionOrders": [{"operationId": "op-private-regions", "state": "acknowledged", "scope": SCOPE,
            "submitted": ["reg-two-private", "reg-one-private"],
            "expected": ["reg-one-private", "reg-two-private"],
            "resultFull": ["reg-two-private", "reg-one-private"],
            "response": {"surfaceId": "surf-private", "regionIds": ["reg-two-private", "reg-one-private"]}}],
        "lineOrders": [{"operationId": "op-private-lines", "state": "acknowledged",
            "scope": {**SCOPE, "regionId": "reg-one-private"},
            "submitted": ["ln-two-private", "ln-one-private"], "expected": ["ln-one-private", "ln-two-private"],
            "resultFull": ["ln-two-private", "ln-one-private"],
            "response": {"regionId": "reg-one-private", "lineIds": ["ln-two-private", "ln-one-private"]}}],
    })


def packet(groups=None, **changes):
    value = {"format": "leviathan.geometry-recovery-evidence", "version": 1,
             "exportedAt": "2026-11-24T20:00:00.000Z", "notice": NOTICE,
             "records": records() if groups is None else groups}
    value.update(changes)
    return json.dumps(value, ensure_ascii=False, separators=(",", ":")).encode("utf-8")


def empty_groups():
    return {kind: [] for kind in inspector.KINDS}


class GeometryRecoveryInspectorTests(unittest.TestCase):
    def test_committed_browser_exporter_golden_validates_with_expected_aggregates(self):
        raw = (FIXTURES / "geometry-recovery-evidence-v1.json").read_bytes()
        result = inspector.inspect_packet(raw)
        self.assertEqual(result["recordCount"], 5)
        self.assertEqual(result["countsByKind"], dict.fromkeys(inspector.KINDS, 1))
        self.assertEqual(result["countsByState"], {"prepared": 0, "acknowledged": 5})
        self.assertEqual(result["ownerFrameScopeCount"], 1)
        self.assertEqual(result["targetScopeCount"], 4)
        self.assertEqual(result["geometryPointCount"], 24)
        self.assertEqual(result["inventoryIdCount"], 16)
        self.assertFalse(result["submissionKnown"]); self.assertFalse(result["replayAuthorized"])
        self.assertNotIn("parity", json.dumps(result))

    def test_committed_browser_exporter_candidate_compares_without_content_disclosure(self):
        original = (FIXTURES / "geometry-recovery-evidence-v1.json").read_bytes()
        candidate = (FIXTURES / "geometry-recovery-evidence-v1-candidate.json").read_bytes()
        result = inspector.compare_packets(original, candidate)
        self.assertEqual((result["sameRecordCount"], result["changedRecordCount"],
                          result["originalOnlyCount"], result["candidateOnlyCount"]), (3, 1, 1, 1))
        self.assertFalse(result["allOriginalRecordsRetained"])
        self.assertFalse(result["submissionKnown"]); self.assertFalse(result["replayAuthorized"])
        self.assertNotIn("parity", json.dumps(result))

    def test_full_exact_scope_packet_validates_with_the_same_record_schema(self):
        value = json.loads(packet())
        value["format"] = "leviathan.geometry-recovery-full-export"
        value["notice"] = inspector.FULL_NOTICE
        raw = json.dumps(value, ensure_ascii=False, separators=(",", ":")).encode()
        result = inspector.inspect_packet(raw)
        self.assertEqual(result["recordCount"], 5)
        self.assertEqual(result["countsByKind"], dict.fromkeys(inspector.KINDS, 1))
        self.assertFalse(result["submissionKnown"]); self.assertFalse(result["replayAuthorized"])

    def test_comparison_refuses_mixed_visible_and_full_packet_formats(self):
        value = json.loads(packet())
        value["format"] = "leviathan.geometry-recovery-full-export"
        value["notice"] = inspector.FULL_NOTICE
        full = json.dumps(value, ensure_ascii=False, separators=(",", ":")).encode()
        with self.assertRaisesRegex(inspector.InvalidEvidence, "comparison-scope-mismatch"):
            inspector.compare_packets(packet(), full)
        self.assertTrue(inspector.compare_packets(full, full)["allOriginalRecordsRetained"])

    def test_product_shape_reports_aggregate_counts_without_content_or_identity(self):
        raw = packet()
        result = inspector.inspect_packet(raw)
        self.assertEqual(result, {"format": "leviathan.geometry-recovery-inspection", "version": 1,
            "inputSha256": hashlib.sha256(raw).hexdigest(),
            "recordCount": 5, "countsByKind": dict.fromkeys(inspector.KINDS, 1),
            "countsByState": {"prepared": 0, "acknowledged": 5}, "ownerFrameScopeCount": 1,
            "targetScopeCount": 3, "geometryPointCount": 24, "inventoryIdCount": 16,
            "submissionKnown": False, "replayAuthorized": False, "proof": "file-structure-only"})
        self.assertNotIn("private", json.dumps(result))
        self.assertNotIn("op-private", json.dumps(result))

    def test_empty_visible_snapshot_is_valid_but_proves_nothing(self):
        result = inspector.inspect_packet(packet(empty_groups()))
        self.assertEqual(result["recordCount"], 0)
        self.assertEqual(result["ownerFrameScopeCount"], 0)
        self.assertFalse(result["submissionKnown"])
        self.assertFalse(result["replayAuthorized"])

    def test_prepared_records_need_no_response_and_remain_unresolved(self):
        groups = records()
        for kind in inspector.KINDS:
            groups[kind][0]["state"] = "prepared"
            groups[kind][0].pop("response", None)
        result = inspector.inspect_packet(packet(groups))
        self.assertEqual(result["countsByState"], {"prepared": 5, "acknowledged": 0})
        self.assertFalse(result["submissionKnown"])

    def test_envelope_schema_and_exact_notice_are_required(self):
        for changes in ({"format": "leviathan.region-order-draft"}, {"version": True}, {"version": 2},
                        {"exportedAt": ""}, {"notice": "replay authorized"}, {"extra": "private"},
                        {"records": []}):
            with self.subTest(changes=changes), self.assertRaises(inspector.InvalidEvidence):
                inspector.inspect_packet(packet(**changes))
        groups = empty_groups(); groups["extra"] = []
        with self.assertRaisesRegex(inspector.InvalidEvidence, "records-schema"):
            inspector.inspect_packet(packet(groups))

    def test_duplicate_keys_nonfinite_numbers_and_invalid_utf8_refuse(self):
        raw = packet(empty_groups())
        for changed in (raw.replace(b'"version":1', b'"version":1,"version":1', 1),
                        raw.replace(b'"version":1', b'"version":NaN', 1), b"\xff"):
            with self.subTest(changed=changed[:40]), self.assertRaises(inspector.InvalidEvidence):
                inspector.inspect_packet(changed)
        groups = records()
        groups["lineRestructures"][0]["submitted"]["splitY"] = 0.0
        negative_zero = packet(groups).replace(b'"splitY":0.0', b'"splitY":-0.0')
        with self.assertRaisesRegex(inspector.InvalidEvidence, "invalid-json-number"):
            inspector.inspect_packet(negative_zero)

    def test_fixed_packet_record_point_and_depth_budgets(self):
        with self.assertRaisesRegex(inspector.InvalidEvidence, "packet-byte-budget"):
            inspector.inspect_packet(b" " * (inspector.PACKET_MAX + 1))
        groups = empty_groups(); groups["lineGeometry"] = [records()["lineGeometry"][0]] * 129
        with self.assertRaisesRegex(inspector.InvalidEvidence, "record-count-budget"):
            inspector.inspect_packet(packet(groups))
        groups = records(); groups["lineGeometry"][0]["submitted"]["polygon"] = [{"x": 0, "y": 0}] * 1025
        with self.assertRaisesRegex(inspector.InvalidEvidence, "submitted-geometry"):
            inspector.inspect_packet(packet(groups))
        with self.assertRaisesRegex(inspector.InvalidEvidence, "json-depth"):
            inspector.inspect_packet(b"[" * 17 + b"0" + b"]" * 17)

    def test_invalid_state_and_record_shape_fail_closed_without_key_error(self):
        for state in ("unknown", None, 1):
            groups = records(); groups["lineGeometry"][0]["state"] = state
            with self.subTest(state=state), self.assertRaisesRegex(inspector.InvalidEvidence, "record-state"):
                inspector.inspect_packet(packet(groups))
        groups = records(); groups["lineGeometry"][0]["credential"] = "private"
        with self.assertRaisesRegex(inspector.InvalidEvidence, "record-schema"):
            inspector.inspect_packet(packet(groups))

    def test_owner_frame_scope_must_be_identical_across_all_records(self):
        groups = records(); groups["lineOrders"][0]["scope"]["accountId"] = "usr-other-private"
        with self.assertRaisesRegex(inspector.InvalidEvidence, "owner-frame-scope-mismatch"):
            inspector.inspect_packet(packet(groups))

    def test_each_scope_field_is_validated_and_target_scope_rules_differ(self):
        groups = records(); groups["lineGeometry"][0]["scope"]["origin"] = ""
        with self.assertRaisesRegex(inspector.InvalidEvidence, "scope-schema"):
            inspector.inspect_packet(packet(groups))
        groups = records(); groups["lineOrders"][0]["scope"]["regionId"] = None
        with self.assertRaisesRegex(inspector.InvalidEvidence, "scope-schema"):
            inspector.inspect_packet(packet(groups))
        groups = records(); groups["lineCreations"][0]["scope"]["regionId"] = None
        groups["lineCreations"][0]["response"]["regionId"] = "reg-new-private"
        self.assertEqual(inspector.inspect_packet(packet(groups))["recordCount"], 5)
        groups = empty_groups(); row = records()["lineGeometry"][0]
        row["scope"]["projectId"] = "project one private"; groups["lineGeometry"] = [row]
        self.assertEqual(inspector.inspect_packet(packet(groups))["recordCount"], 1)
        groups = records(); row = groups["lineCreations"][0]
        row["scope"]["regionId"] = "reg-not-in-expected"; row["state"] = "prepared"; row.pop("response")
        self.assertEqual(inspector.inspect_packet(packet(groups))["recordCount"], 5)
        groups = empty_groups(); row = records()["lineCreations"][0]
        row["scope"]["origin"] = "https://example.test/path with space"; groups["lineCreations"] = [row]
        self.assertEqual(inspector.inspect_packet(packet(groups))["recordCount"], 1)
        groups = records(); groups["lineCreations"][0]["scope"]["projectId"] = "col-internal\ufeffprivate"
        with self.assertRaisesRegex(inspector.InvalidEvidence, "scope-schema"):
            inspector.inspect_packet(packet(groups))

    def test_geometry_rejects_boolean_nonfinite_and_negative_zero_coordinates(self):
        for value in (True, "1", None):
            groups = records(); groups["lineGeometry"][0]["submitted"]["polygon"][0]["x"] = value
            with self.subTest(value=value), self.assertRaisesRegex(inspector.InvalidEvidence, "submitted-geometry"):
                inspector.inspect_packet(packet(groups))
        groups = records(); groups["lineGeometry"][0]["submitted"]["polygon"][0]["x"] = -0.0
        with self.assertRaisesRegex(inspector.InvalidEvidence, "invalid-json-number"):
            inspector.inspect_packet(packet(groups))

    def test_inventories_are_unique_and_submitted_orders_are_expected_subsets(self):
        groups = records(); groups["lineCreations"][0]["expected"]["lineIds"].append("ln-one-private")
        with self.assertRaisesRegex(inspector.InvalidEvidence, "expected-inventory"):
            inspector.inspect_packet(packet(groups))
        groups = records(); groups["regionOrders"][0]["submitted"] = ["reg-foreign-private"]
        with self.assertRaisesRegex(inspector.InvalidEvidence, "order-membership"):
            inspector.inspect_packet(packet(groups))
        groups = records(); groups["lineOrders"][0]["resultFull"] = ["ln-one-private", "ln-foreign-private"]
        with self.assertRaisesRegex(inspector.InvalidEvidence, "order-membership"):
            inspector.inspect_packet(packet(groups))

    def test_acknowledged_response_is_required_and_prepared_response_is_refused(self):
        groups = records(); groups["lineGeometry"][0].pop("response")
        with self.assertRaisesRegex(inspector.InvalidEvidence, "record-schema"):
            inspector.inspect_packet(packet(groups))
        groups = records(); groups["lineGeometry"][0]["state"] = "prepared"
        with self.assertRaisesRegex(inspector.InvalidEvidence, "record-schema"):
            inspector.inspect_packet(packet(groups))

    def test_each_acknowledgement_must_match_its_exact_target_and_payload(self):
        mutations = (
            ("lineGeometry", lambda r: r["response"].update(lineId="ln-other-private")),
            ("lineGeometry", lambda r: r["response"].update(frameRef="der-other-private")),
            ("lineCreations", lambda r: r["response"].update(regionId="reg-other-private")),
            ("lineCreations", lambda r: r["response"].update(polygon=EXPECTED_GEOMETRY["polygon"])),
            ("lineRestructures", lambda r: r["response"].update(topLineId="ln-one-private")),
            ("regionOrders", lambda r: r["response"].update(surfaceId="surf-other-private")),
            ("lineOrders", lambda r: r["response"].update(lineIds=["ln-one-private", "ln-two-private"])),
        )
        for kind, mutate in mutations:
            groups = records(); mutate(groups[kind][0])
            with self.subTest(kind=kind, record=groups[kind][0]), self.assertRaises(inspector.InvalidEvidence):
                inspector.inspect_packet(packet(groups))

    def test_split_and_merge_submissions_require_distinct_expected_targets(self):
        groups = records(); groups["lineRestructures"][0]["submitted"]["lineId"] = "ln-foreign-private"
        with self.assertRaisesRegex(inspector.InvalidEvidence, "submitted-schema"):
            inspector.inspect_packet(packet(groups))
        groups = records(); row = groups["lineRestructures"][0]
        row["submitted"] = {"kind": "merge", "firstLineId": "ln-one-private", "secondLineId": "ln-one-private",
                            "firstGeometry": GEOMETRY, "secondGeometry": GEOMETRY}
        row["response"] = {"kind": "merge", "lineId": "ln-one-private"}
        with self.assertRaisesRegex(inspector.InvalidEvidence, "submitted-schema"):
            inspector.inspect_packet(packet(groups))

    def test_operation_ids_must_be_unique_across_the_visible_packet(self):
        groups = records(); groups["lineOrders"][0]["operationId"] = groups["lineGeometry"][0]["operationId"]
        with self.assertRaisesRegex(inspector.InvalidEvidence, "operation-id-collision"):
            inspector.inspect_packet(packet(groups))

    def test_non_ascii_identity_is_preserved_in_validation_but_not_output(self):
        groups = records()
        for kind in inspector.KINDS:
            groups[kind][0]["scope"]["projectId"] = "col-项目-private"
        result = inspector.inspect_packet(packet(groups))
        self.assertEqual(result["recordCount"], 5)
        self.assertNotIn("项目", json.dumps(result, ensure_ascii=False))

    def test_malformed_restructure_submission_refuses_instead_of_crashing(self):
        for submitted in (None, [], "private"):
            groups = records(); groups["lineRestructures"][0]["submitted"] = submitted
            with self.subTest(submitted=submitted), self.assertRaisesRegex(inspector.InvalidEvidence, "submitted-schema"):
                inspector.inspect_packet(packet(groups))

    def test_orders_preserve_submitted_slots_and_allow_store_valid_whitespace_ids(self):
        groups = records(); row = groups["regionOrders"][0]
        row["resultFull"] = list(row["expected"]); row["response"]["regionIds"] = list(row["resultFull"])
        with self.assertRaisesRegex(inspector.InvalidEvidence, "order-membership"):
            inspector.inspect_packet(packet(groups))
        groups = records(); row = groups["regionOrders"][0]
        row["submitted"] = ["reg two private", "reg one private"]
        row["expected"] = ["reg one private", "reg two private"]
        row["resultFull"] = list(row["submitted"]); row["response"]["regionIds"] = list(row["submitted"])
        self.assertEqual(inspector.inspect_packet(packet(groups))["recordCount"], 5)

    def test_creation_acknowledgement_cannot_reuse_expected_line_or_region_ids(self):
        groups = records(); groups["lineCreations"][0]["response"]["lineId"] = "ln-one-private"
        with self.assertRaisesRegex(inspector.InvalidEvidence, "response-mismatch"):
            inspector.inspect_packet(packet(groups))
        groups = records(); row = groups["lineCreations"][0]
        row["scope"]["regionId"] = None; row["response"]["regionId"] = "reg-one-private"
        with self.assertRaisesRegex(inspector.InvalidEvidence, "response-mismatch"):
            inspector.inspect_packet(packet(groups))

    def test_inventory_limits_and_restructure_line_id_grammar_match_the_stores(self):
        groups = records(); groups["regionOrders"][0]["submitted"] = [f"reg-{i}" for i in range(2049)]
        with self.assertRaisesRegex(inspector.InvalidEvidence, "order-schema"):
            inspector.inspect_packet(packet(groups))
        groups = records(); row = groups["lineRestructures"][0]
        row["expectedLineIds"] = ["not-a-line"]
        with self.assertRaisesRegex(inspector.InvalidEvidence, "expected-inventory"):
            inspector.inspect_packet(packet(groups))
        groups = records(); row = groups["lineRestructures"][0]
        row["expectedLineIds"] = ["ln1"]; row["submitted"]["lineId"] = "ln1"
        self.assertEqual(inspector.inspect_packet(packet(groups))["recordCount"], 5)
        groups = records(); groups["lineCreations"][0]["scope"]["projectId"] = "project one private"
        with self.assertRaisesRegex(inspector.InvalidEvidence, "scope-schema"):
            inspector.inspect_packet(packet(groups))
        groups = records(); groups["lineCreations"][0]["expected"]["lineIds"] = ["ln-internal\ufeffprivate"]
        with self.assertRaisesRegex(inspector.InvalidEvidence, "expected-inventory"):
            inspector.inspect_packet(packet(groups))

    def test_comparison_reports_identical_changed_missing_and_new_observations_without_content(self):
        original = packet()
        identical = inspector.compare_packets(original, original)
        self.assertEqual((identical["sameRecordCount"], identical["changedRecordCount"],
                          identical["originalOnlyCount"], identical["candidateOnlyCount"]), (5, 0, 0, 0))
        self.assertTrue(identical["allOriginalRecordsRetained"])
        candidate = records(); row = candidate["lineGeometry"][0]
        row["state"] = "prepared"; row.pop("response")
        row["submitted"] = copy.deepcopy(row["submitted"]); row["submitted"]["polygon"][0]["x"] = 11
        candidate["lineOrders"].pop()
        candidate["regionOrders"].append({**copy.deepcopy(candidate["regionOrders"][0]), "operationId": "op-private-new"})
        result = inspector.compare_packets(original, packet(candidate))
        self.assertEqual((result["sameRecordCount"], result["changedRecordCount"],
                          result["originalOnlyCount"], result["candidateOnlyCount"]), (3, 1, 1, 1))
        self.assertFalse(result["allOriginalRecordsRetained"])
        self.assertNotIn("private", json.dumps(result))
        self.assertFalse(result["submissionKnown"]); self.assertFalse(result["replayAuthorized"])

    def test_comparison_requires_the_same_nonempty_owner_frame_scope(self):
        candidate = records()
        for kind in inspector.KINDS:
            candidate[kind][0]["scope"]["accountId"] = "usr-other-private"
        with self.assertRaisesRegex(inspector.InvalidEvidence, "comparison-scope-mismatch"):
            inspector.compare_packets(packet(), packet(candidate))
        with self.assertRaisesRegex(inspector.InvalidEvidence, "comparison-scope-mismatch"):
            inspector.compare_packets(packet(empty_groups()), packet(empty_groups()))

    def test_comparison_cli_uses_both_trusted_digests_and_preserves_inputs(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder); older, newer = root / "private-older.json", root / "private-newer.json"
            original, candidate = packet(), packet()
            older.write_bytes(original); newer.write_bytes(candidate)
            argv = [sys.executable, "-I", "-B", str(SCRIPT), str(older), "--compare-to", str(newer),
                    "--trusted-sha256", hashlib.sha256(original).hexdigest(),
                    "--trusted-comparison-sha256", hashlib.sha256(candidate).hexdigest()]
            valid = subprocess.run(argv, text=True, capture_output=True, timeout=4)
            self.assertEqual(valid.returncode, 0, valid.stderr)
            self.assertTrue(json.loads(valid.stdout)["allOriginalRecordsRetained"])
            self.assertNotIn("private", valid.stdout)
            wrong = subprocess.run([*argv[:-1], "0" * 64], text=True, capture_output=True, timeout=4)
            self.assertEqual(wrong.returncode, 1)
            self.assertEqual(json.loads(wrong.stdout), {"status": "refused", "reason": "trusted-packet-sha256-mismatch"})
            self.assertEqual((older.read_bytes(), newer.read_bytes()), (original, candidate))

    def test_packet_timestamp_is_validated_but_never_echoed(self):
        result = inspector.inspect_packet(packet(empty_groups(), exportedAt="usr-private x=10,y=20"))
        self.assertNotIn("usr-private", json.dumps(result))
        self.assertNotIn("exportedAt", result)

    def test_trusted_digest_checks_exact_bytes_before_parse(self):
        raw = packet(empty_groups())
        self.assertEqual(inspector.inspect_packet(raw)["recordCount"], 0)
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "private-packet.json"; path.write_bytes(raw)
            expected = hashlib.sha256(raw).hexdigest().upper()
            self.assertEqual(inspector.read_checked(path, expected), raw)
            for changed, code in ((raw + b" ", "trusted-packet-sha256-mismatch"),
                                  (b"not json", "trusted-packet-sha256-mismatch")):
                path.write_bytes(changed)
                with self.assertRaisesRegex(inspector.InvalidEvidence, code):
                    inspector.read_checked(path, expected)
            with self.assertRaisesRegex(inspector.InvalidEvidence, "trusted-sha256-format"):
                inspector.read_checked(path, "invalid")

    def test_cli_preserves_files_refuses_links_and_redacts_refusals(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            source, alias, fifo = root / "private-packet.json", root / "private-alias.json", root / "private-fifo"
            data = packet(); source.write_bytes(data); alias.symlink_to(source); os.mkfifo(fifo)
            argv = [sys.executable, "-I", "-B", str(SCRIPT)]
            passed = subprocess.run([*argv, str(source)], text=True, capture_output=True, timeout=4)
            self.assertEqual(passed.returncode, 0, passed.stderr)
            self.assertEqual(json.loads(passed.stdout)["recordCount"], 5)
            self.assertNotIn("private", passed.stdout)
            for path in (alias, fifo):
                refused = subprocess.run([*argv, str(path)], text=True, capture_output=True, timeout=4)
                self.assertEqual(refused.returncode, 1)
                self.assertEqual(json.loads(refused.stdout)["status"], "refused")
                self.assertNotIn("private", refused.stdout + refused.stderr)
            self.assertEqual(source.read_bytes(), data)


if __name__ == "__main__":
    unittest.main()
