import copy
import hashlib
import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

SCRIPT = Path(__file__).resolve().parents[1] / "inspect-region-order-draft.py"
spec = importlib.util.spec_from_file_location("region_order_inspector", SCRIPT)
inspector = importlib.util.module_from_spec(spec)
spec.loader.exec_module(inspector)

SCOPE = {"origin": "http://127.0.0.1:41707", "workspaceNamespace": "11111111-1111-4111-8111-111111111111",
         "accountId": "usr-private", "projectId": "col-private", "surfaceId": "surf-private"}
FRAME = {"captureId": "cap-private", "sourceFrameRef": "der-private", "derivativeId": "c" * 64,
         "sourceWidth": 400, "sourceHeight": 300, "observedSourceChecksum": {"algorithm": "sha256", "digest": "a" * 64},
         "displayChecksum": {"algorithm": "sha256", "digest": "b" * 64}}
EXPECTED = ["reg-one-private", "reg-off-frame-private", "reg-two-private"]
DRAFT = {"format": "leviathan.region-order-draft", "version": 1, "scope": SCOPE, "frame": FRAME,
         "draftOrder": [EXPECTED[2], EXPECTED[0]], "expectedSurfaceOrder": EXPECTED}
BASELINE = {"scope": SCOPE, "frame": FRAME, "surfaceOrder": EXPECTED}


def encode(value):
    return json.dumps(value, ensure_ascii=False, separators=(",", ":")).encode("utf-8")


class RegionOrderDraftInspectorTests(unittest.TestCase):
    def test_product_shape_reports_counts_exact_hash_and_no_authority(self):
        raw = encode(DRAFT)
        result = inspector.inspect(raw)
        self.assertEqual(result, {"status": "file-only", "inputSha256": hashlib.sha256(raw).hexdigest(),
            "captureRegionCount": 2, "surfaceRegionCount": 3, "offCaptureSlotCount": 1,
            "changedCaptureSlotCount": 2, "submissionKnown": False, "replayAuthorized": False})
        self.assertNotIn("private", json.dumps(result))

    def test_comparison_matches_exact_original_baseline_not_proposed_order(self):
        raw = encode(DRAFT)
        self.assertEqual(inspector.inspect(raw, encode(BASELINE))["status"], "comparison-baseline-matches")
        for order in ([EXPECTED[2], EXPECTED[1], EXPECTED[0]], [EXPECTED[0], EXPECTED[2], EXPECTED[1]]):
            result = inspector.inspect(raw, encode(dict(BASELINE, surfaceOrder=order)))
            self.assertEqual(result, {"status": "baseline-changed", "submissionKnown": False, "replayAuthorized": False})

    def test_each_identity_field_can_withhold_counts_and_digest(self):
        for location in ("scope", "frame"):
            for field, original in BASELINE[location].items():
                with self.subTest(location=location, field=field):
                    baseline = copy.deepcopy(BASELINE)
                    if isinstance(original, int):
                        replacement = original + 1
                    elif isinstance(original, dict):
                        replacement = dict(original, digest="c" * 64)
                    elif field == "origin":
                        replacement = "https://example.test"
                    elif field == "workspaceNamespace":
                        replacement = "22222222-2222-4222-8222-222222222222"
                    elif field == "derivativeId":
                        replacement = "d" * 64
                    else:
                        replacement = original + "-changed"
                    baseline[location][field] = replacement
                    self.assertEqual(inspector.inspect(encode(DRAFT), encode(baseline)),
                                     {"status": "identity-mismatch", "submissionKnown": False, "replayAuthorized": False})

    def test_rejects_invalid_copy_and_foreign_record_shapes(self):
        raw = encode(DRAFT)
        for item in (b"", b"\xff", b"[" * 1200, b" " * (64 * 1024 + 1), raw.replace(b'"version":1', b'"version":1,"version":1'),
                     encode(dict(DRAFT, version=True)), encode(dict(DRAFT, format="leviathan.geometry-order-recovery")),
                     encode(dict(DRAFT, operationId="op-private")), encode(dict(DRAFT, draftOrder=[EXPECTED[0]] * 2)),
                     encode(dict(DRAFT, draftOrder=["reg-foreign"])), encode(dict(DRAFT, expectedSurfaceOrder=[EXPECTED[0]])),
                     encode(dict(DRAFT, scope=dict(SCOPE, origin="https://user:secret@example.test"))),
                     encode(dict(DRAFT, scope=dict(SCOPE, accountId="usr-bootstrap"))),
                     encode(dict(DRAFT, frame=dict(FRAME, sourceHeight=0))),
                     encode(dict(DRAFT, frame=dict(FRAME, displayChecksum={"algorithm": "md5", "digest": "a" * 64})))):
            with self.assertRaises(inspector.InvalidCopy):
                inspector.inspect(item)

    def test_accepts_serialized_browser_origins_and_refuses_noncanonical_inputs(self):
        for origin in ("http://localhost", "http://under_score.test", "https://example.test.",
                       "http://example.test:0", "https://[2001:db8::1]:8443", "http://127.0.0.1",
                       "https://xn--bcher-kva.test"):
            with self.subTest(origin=origin):
                draft = dict(DRAFT, scope=dict(SCOPE, origin=origin))
                self.assertEqual(inspector.inspect(encode(draft))["status"], "file-only")
        for origin in ("https://bad host.test", "https://example.test\\broken", "http://example.test:",
                       "HTTP://EXAMPLE.test", "http://example.test:80", "https://example.test:0443",
                       "http://127.1", "http://0x7f.1", "http://127.0.0.1.", "http://0127.0.0.1",
                       "http://[2001:0DB8::1]", "https://bücher.test", "https://example%2etest"):
            with self.subTest(origin=origin), self.assertRaises(inspector.InvalidCopy):
                inspector.inspect(encode(dict(DRAFT, scope=dict(SCOPE, origin=origin))))

    def test_validates_typed_entity_identifiers_and_bounded_frame(self):
        for frame in (dict(FRAME, captureId="surf-wrong"), dict(FRAME, sourceFrameRef="frm-wrong"),
                      dict(FRAME, derivativeId="der-not-a-sha"), dict(FRAME, sourceWidth=12001),
                      dict(FRAME, sourceWidth=5000, sourceHeight=4000)):
            with self.subTest(frame=frame), self.assertRaises(inspector.InvalidCopy):
                inspector.inspect(encode(dict(DRAFT, frame=frame)))
        for scope in (dict(SCOPE, projectId="obj-not-a-project"), dict(SCOPE, surfaceId="col-not-a-surface"),
                      dict(SCOPE, accountId=" usr-private")):
            with self.subTest(scope=scope), self.assertRaises(inspector.InvalidCopy):
                inspector.inspect(encode(dict(DRAFT, scope=scope)))
        with self.assertRaises(inspector.InvalidCopy):
            inspector.inspect(encode(dict(DRAFT, draftOrder=["ln-not-a-region"], expectedSurfaceOrder=["ln-not-a-region"])))

    def test_cli_preserves_files_and_refuses_links_with_redacted_errors(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            draft, baseline, alias = (root / name for name in ("private-draft.json", "private-baseline.json", "private-alias.json"))
            draft_bytes, baseline_bytes = encode(DRAFT), encode(BASELINE)
            draft.write_bytes(draft_bytes); baseline.write_bytes(baseline_bytes); alias.symlink_to(draft)
            def run(*args):
                return subprocess.run([sys.executable, "-I", "-B", str(SCRIPT), *map(str, args)],
                                      text=True, capture_output=True, timeout=3)
            passed = run(draft, "--baseline", baseline)
            self.assertEqual(passed.returncode, 0, passed.stderr)
            self.assertEqual(json.loads(passed.stdout)["status"], "comparison-baseline-matches")
            refused = run(alias)
            self.assertEqual(refused.returncode, 2)
            self.assertEqual(json.loads(refused.stderr), {"status": "refused", "reason": "file-type-or-size"})
            self.assertNotIn("private", passed.stdout + refused.stderr)
            self.assertEqual((draft.read_bytes(), baseline.read_bytes()), (draft_bytes, baseline_bytes))


if __name__ == "__main__":
    unittest.main()
