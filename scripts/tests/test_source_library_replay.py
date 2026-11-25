"""Hermetic source replay controls: fake HTTP/lms only; never load real models."""
import importlib.util
import json
from pathlib import Path
import sys
import signal
from unittest import mock
import tempfile
import unittest

MODULE_PATH = Path(__file__).resolve().parents[1] / "replay-source-library-lmstudio.py"
spec = importlib.util.spec_from_file_location("source_replay", MODULE_PATH)
replay = importlib.util.module_from_spec(spec)
spec.loader.exec_module(replay)


class FakeCommands:
    def __init__(self, args, reason="stop", http=200, fail_unload=False, leave_owned=False):
        self.args, self.reason, self.http = args, reason, http
        self.fail_unload, self.leave_owned = fail_unload, leave_owned
        self.calls, self.identifier, self.is_loaded = [], None, False
        self.before_http = None
        self.timeout_http = False
        self.foreign = False

    def run(self, argv, timeout):
        self.calls.append((argv, timeout))
        result = {"argv": argv, "exitCode": 0, "stdout": "", "stderr": "", "failure": None}
        if argv[0] == str(self.args.curl):
            if self.before_http:
                self.before_http()
            if self.timeout_http:
                result["failure"] = "command-deadline"
                return result
            request = json.loads(Path(argv[argv.index("--data-binary") + 1][1:]).read_text())
            assert set(request) == {"model", "messages", "temperature", "top_p", "seed", "max_tokens", "stream"}
            assert request["messages"][0]["content"][0]["text"] == replay.PROMPT
            body = {"choices": [{"finish_reason": self.reason, "message": {"content": "generated Ω"}}]}
            Path(argv[argv.index("--output") + 1]).write_text(json.dumps(body))
            result["stdout"] = str(self.http)
        elif argv[1] == "load":
            self.identifier = argv[argv.index("--identifier") + 1]
            self.is_loaded = True
        elif argv[1] == "unload":
            assert argv[2] == self.identifier
            if self.fail_unload:
                result["exitCode"] = 1
            elif not self.leave_owned:
                self.is_loaded = False
        elif argv[1] == "ps":
            loaded = ([{"identifier": self.identifier, "path": str(self.args.model_path),
                        "vision": True, "contextLength": 32768}] if self.is_loaded else [])
            if self.foreign:
                loaded.append({"identifier": "someone-elses-model"})
            result["stdout"] = json.dumps(loaded)
        else:
            raise AssertionError(argv)
        return result


class ReplayTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.images = self.root / "images"
        self.images.mkdir()
        self.pages, receipts = [], []
        # Not real JPEG decoding: signature-only admission is deliberate and documented.
        for index in range(44):
            slug = "generated-" + str(index)
            data = b"\xff\xd8\xff" + bytes([index]) + b"generated-no-real-image"
            (self.images / (slug + ".jpg")).write_bytes(data)
            self.pages.append({"slug": slug, "script": "greek" if index < 13 else "latin"})
            receipts.append({"slug": slug, "size": len(data), "sha256": replay.digest(data),
                             "path": "/unused/untrusted-path.jpg"})
        self.pages_path = self.root / "pages.jsonl"
        self.pages_path.write_text("\n".join(map(json.dumps, self.pages)))
        self.manifest_path = self.root / "images.json"
        self.manifest_path.write_text(json.dumps(receipts))
        self.model, self.projector = self.root / "model.gguf", self.root / "projector.gguf"
        self.model.write_bytes(b"GGUFgenerated-weight-fixture")
        self.projector.write_bytes(b"GGUFgenerated-projector-fixture")
        self.lms, self.curl = self.root / "fake-lms", self.root / "fake-curl"
        self.lms.write_text("never executed")
        self.curl.write_text("never executed")
        self.args = replay.arguments([
            "--pages", str(self.pages_path), "--pages-sha256", replay.digest(self.pages_path.read_bytes()),
            "--images-manifest", str(self.manifest_path), "--images-manifest-sha256", replay.digest(self.manifest_path.read_bytes()),
            "--images-dir", str(self.images), "--model-path", str(self.model),
            "--model-sha256", replay.digest(self.model.read_bytes()), "--projector-path", str(self.projector),
            "--projector-sha256", replay.digest(self.projector.read_bytes()), "--out", str(self.root / "out"),
            "--lms", str(self.lms), "--curl", str(self.curl)])

    def execute(self, **kwargs):
        self.args.execute = True
        fake = FakeCommands(self.args, **kwargs)
        engine = replay.Replay(self.args, fake)
        return fake, engine

    def summary(self):
        return json.loads((self.args.out / "summary.json").read_text())

    def test_default_preflight_never_calls_process_or_network(self):
        fake = FakeCommands(self.args)
        self.assertEqual(0, replay.Replay(self.args, fake).run())
        self.assertEqual([], fake.calls)
        self.assertEqual({"NotAttempted": 132}, self.summary()["statusCounts"])

    def test_132_slots_payload_and_only_owned_cleanup(self):
        fake, engine = self.execute()
        self.assertEqual(0, engine.run())
        self.assertEqual({"Completed": 132}, self.summary()["statusCounts"])
        self.assertTrue(self.summary()["cleanup"]["ownedModelAbsent"])
        self.assertEqual(132, len([a for a, _ in fake.calls if a[0] == str(self.curl)]))
        self.assertEqual([[str(self.lms), "unload", engine.identifier]], [a for a, _ in fake.calls if a[1] == "unload"])
        for argv, _ in fake.calls:
            if argv[0] == str(self.curl):
                self.assertEqual("--disable", argv[1])
                self.assertNotIn("-L", argv)
                self.assertNotIn("--location", argv)
                self.assertEqual("*", argv[argv.index("--noproxy") + 1])
                self.assertEqual(replay.ENDPOINT, argv[-1])
                self.assertNotIn("Authorization", " ".join(argv))

    def test_changed_manifest_refuses_before_load(self):
        self.pages_path.write_text(self.pages_path.read_text() + "\n")
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertIn("SHA-256 mismatch", self.summary()["error"])
        self.assertEqual(132, self.summary()["plannedRequests"])
        self.assertEqual(0, self.summary()["admittedSlotRecords"])
        self.assertEqual(0, self.summary()["eligibleThisWindow"])

    def test_hash_change_between_preflight_and_slot_aborts_before_http(self):
        fake, engine = self.execute()
        original = engine.loaded
        reads = [0]
        def loaded(cleanup=False):
            result = original(cleanup)
            reads[0] += 1
            if reads[0] == 2:
                (self.images / "generated-0.jpg").write_bytes(b"changed")
            return result
        engine.loaded = loaded
        self.assertEqual(1, engine.run())
        self.assertFalse(any(a[0] == str(self.curl) for a, _ in fake.calls))
        self.assertTrue(self.summary()["cleanup"]["verified"])
        self.assertEqual(131, self.summary()["statusCounts"]["NotAttempted"])

    def test_hash_rechecked_for_each_repetition(self):
        fake, engine = self.execute()
        count = [0]
        def change_after_first():
            count[0] += 1
            if count[0] == 44:
                (self.images / "generated-0.jpg").write_bytes(b"changed")
        fake.before_http = change_after_first
        self.assertEqual(1, engine.run())
        self.assertEqual(44, count[0])
        self.assertEqual(44, self.summary()["statusCounts"]["Completed"])

    def test_redirect_and_auth_abort_no_follow_or_retry(self):
        for status in (302, 307, 401, 403):
            with self.subTest(status=status):
                self.args.out = self.root / ("http-" + str(status))
                fake, engine = self.execute(http=status)
                self.assertEqual(1, engine.run())
                self.assertEqual(1, len([a for a, _ in fake.calls if a[0] == str(self.curl)]))
                self.assertEqual({"Failed": 1, "NotAttempted": 131}, self.summary()["statusCounts"])
                self.assertTrue(self.summary()["cleanup"]["verified"])

    def test_socket_timeout_unknown_completion_stops_and_unloads(self):
        fake, engine = self.execute()
        fake.timeout_http = True
        self.assertEqual(1, engine.run())
        self.assertEqual({"Failed": 1, "NotAttempted": 131}, self.summary()["statusCounts"])
        self.assertTrue(self.summary()["cleanup"]["verified"])

    def test_attempt_receipt_failure_does_not_skip_unload(self):
        fake, engine = self.execute()
        def writer(path, value):
            if path.name == "attempts.json" and engine.load_attempted:
                raise OSError("generated full disk")
            replay.atomic_json(path, value)
        engine.writer = writer
        self.assertEqual(1, engine.run())
        self.assertTrue(any(a[1] == "unload" for a, _ in fake.calls))
        self.assertTrue(self.summary()["cleanup"]["verified"])
        self.assertTrue(self.summary()["receiptErrors"])

    def test_loaded_service_receipt_failure_blocks_all_http_and_unloads(self):
        fake, engine = self.execute()
        def writer(path, value):
            if path.name == "service-loaded.json":
                raise OSError("generated transient service receipt error")
            replay.atomic_json(path, value)
        engine.writer = writer
        self.assertEqual(1, engine.run())
        self.assertFalse(any(argv[0] == str(self.curl) for argv, _ in fake.calls))
        self.assertTrue(any(argv[1] == "unload" for argv, _ in fake.calls))
        self.assertEqual({"NotAttempted": 132}, self.summary()["statusCounts"])
        self.assertTrue(self.summary()["cleanup"]["verified"])
        self.assertIn("Loaded-service receipt failure", self.summary()["error"])

    def test_all_receipt_writes_fail_after_load_cleanup_still_runs(self):
        fake, engine = self.execute()
        def writer(path, value):
            if engine.load_attempted:
                raise OSError("generated inaccessible output")
            replay.atomic_json(path, value)
        engine.writer = writer
        self.assertEqual(1, engine.run())
        self.assertFalse(fake.is_loaded)
        self.assertTrue(any(a[1] == "unload" for a, _ in fake.calls))
        self.assertEqual("ps", fake.calls[-1][0][1])

    def test_unload_failure_or_owned_model_remaining_is_unsuccessful(self):
        for options in ({"fail_unload": True}, {"leave_owned": True}):
            with self.subTest(options=options):
                self.args.out = self.root / ("cleanup-" + next(iter(options)))
                fake, engine = self.execute(**options)
                self.assertEqual(1, engine.run())
                self.assertFalse(self.summary()["success"])
                self.assertFalse(self.summary()["cleanup"]["verified"])

    def test_foreign_model_is_not_unloaded(self):
        fake, engine = self.execute()
        fake.foreign = True
        self.assertEqual(1, engine.run())
        self.assertFalse(any(a[1] in ("load", "unload") for a, _ in fake.calls))

    def test_finish_reasons_are_explicit_not_all_completed(self):
        for reason, expected in (("length", "Truncated"), ("content_filter", "InvalidFinishReason"), (None, "InvalidFinishReason")):
            with self.subTest(reason=reason):
                self.args.out = self.root / ("finish-" + str(reason))
                fake, engine = self.execute(reason=reason)
                self.assertEqual(1, engine.run())
                self.assertEqual({expected: 132}, self.summary()["statusCounts"])
                self.assertTrue(self.summary()["cleanup"]["verified"])

    def test_work_deadline_retains_cleanup_reserve(self):
        fake, engine = self.execute()
        ticks = [0]
        engine.clock = lambda: ticks[0]
        engine.started, engine.work_end, engine.end = 0, 10, 20
        fake.before_http = lambda: ticks.__setitem__(0, 11)
        self.assertEqual(1, engine.run())
        self.assertEqual({"Completed": 1, "NotAttempted": 131}, self.summary()["statusCounts"])
        self.assertTrue(self.summary()["cleanup"]["verified"])
        self.assertTrue(all(timeout <= 9 for argv, timeout in fake.calls if argv[1] == "unload"))

    def test_reference_files_and_page_text_are_not_request_inputs(self):
        (self.root / "references.jsonl").write_bytes(b"not-json-do-not-open")
        pages = [dict(page, reference_text="SENTINEL_REFERENCE_NEVER_SEND") for page in self.pages]
        self.pages_path.write_text("\n".join(map(json.dumps, pages)))
        self.args.pages_sha256 = replay.digest(self.pages_path.read_bytes())
        fake, engine = self.execute()
        self.assertEqual(0, engine.run())
        for path in (self.args.out / "requests").glob("*.json"):
            self.assertNotIn("SENTINEL_REFERENCE_NEVER_SEND", path.read_text())

    def test_failed_load_still_attempts_only_owned_cleanup(self):
        fake, engine = self.execute()
        actual = fake.run
        def command(argv, timeout):
            result = actual(argv, timeout)
            if argv[1] == "load":
                result["exitCode"] = 1
            return result
        fake.run = command
        self.assertEqual(1, engine.run())
        self.assertTrue(self.summary()["cleanup"]["verified"])
        self.assertFalse(any(a[0] == str(self.curl) for a, _ in fake.calls))
        self.assertEqual({"NotAttempted": 132}, self.summary()["statusCounts"])

    def test_loaded_identity_mismatch_fails_before_image_request(self):
        fake, engine = self.execute()
        actual = fake.run
        def command(argv, timeout):
            result = actual(argv, timeout)
            if argv[1] == "ps" and fake.is_loaded:
                loaded = json.loads(result["stdout"])
                loaded[0]["path"] = str(self.root / "other-model.gguf")
                result["stdout"] = json.dumps(loaded)
            return result
        fake.run = command
        self.assertEqual(1, engine.run())
        self.assertFalse(any(a[0] == str(self.curl) for a, _ in fake.calls))
        self.assertTrue(self.summary()["cleanup"]["verified"])

    def test_cleanup_listing_failure_cannot_report_success(self):
        fake, engine = self.execute()
        actual = fake.run
        unloaded = [False]
        def command(argv, timeout):
            result = actual(argv, timeout)
            if argv[1] == "unload":
                unloaded[0] = True
            elif argv[1] == "ps" and unloaded[0]:
                result["exitCode"] = 1
            return result
        fake.run = command
        self.assertEqual(1, engine.run())
        self.assertFalse(self.summary()["cleanup"]["verified"])
        self.assertIn("verificationError", self.summary()["cleanup"])

    def make_resume_fixture(self, legacy=False):
        fake, engine = self.execute()
        count = [0]
        def responses():
            count[0] += 1
            fake.reason = "length" if count[0] == 2 else "stop"
            if count[0] == 3:
                fake.timeout_http = True
        fake.before_http = responses
        self.assertEqual(1, engine.run())
        prior_out = self.args.out
        plan_path, ledger_path = prior_out / "plan.json", prior_out / "attempts.json"
        if legacy:
            plan = json.loads(plan_path.read_text())
            plan["protocol"] = "SOURCE-LIBRARY-LMSTUDIO-REPLAY-1"
            plan["requestTimeoutSeconds"] = plan["requestDeadlineSeconds"]
            plan["weights"] = [{"path": str(p), "size": p.stat().st_size, "sha256": replay.digest(p.read_bytes())} for p in (self.model, self.projector)]
            for key in ("pagesSha256", "imagesManifestSha256", "modelSha256", "projectorSha256", "slotServingIdentifiers"):
                plan.pop(key, None)
            replay.atomic_json(plan_path, plan)
        prior_rows = json.loads(ledger_path.read_text())
        self.args.out = self.root / "resume-out"
        self.args.resume_plan, self.args.resume_ledger = plan_path, ledger_path
        self.repin_resume()
        if legacy:
            self.args.resume_legacy_images_sha256 = self.args.images_manifest_sha256
        return prior_rows

    def repin_resume(self):
        self.args.resume_plan_sha256 = replay.digest(self.args.resume_plan.read_bytes())
        self.args.resume_ledger_sha256 = replay.digest(self.args.resume_ledger.read_bytes())

    def test_resume_only_pristine_not_attempted_preserves_all_terminal_rows(self):
        prior = self.make_resume_fixture()
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())  # Earlier truncated/failed outcomes remain failures.
        after = json.loads((self.args.out / "attempts.json").read_text())
        self.assertEqual(prior[:3], after[:3])
        self.assertEqual(129, len([a for a, _ in fake.calls if a[0] == str(self.curl)]))
        self.assertEqual({"Completed": 130, "Failed": 1, "Truncated": 1}, self.summary()["statusCounts"])
        self.assertEqual(132, self.summary()["plannedRequests"])
        self.assertEqual(129, self.summary()["resumeChain"]["eligibleNotAttempted"])
        for index in (0, 1):
            self.assertEqual((self.args.resume_ledger.parent / "responses" / f"{index:03d}.json").read_bytes(), (self.args.out / "responses" / f"{index:03d}.json").read_bytes())

    def test_resume_multiple_windows_preserves_old_request_origin_and_no_retries(self):
        original = self.make_resume_fixture()
        fake, first = self.execute()
        fake.timeout_http = True
        self.assertEqual(1, first.run())
        first_out = self.args.out
        first_rows = json.loads((first_out / "attempts.json").read_text())
        self.args.resume_plan = first_out / "plan.json"
        self.args.resume_ledger = first_out / "attempts.json"
        self.repin_resume()
        self.args.out = self.root / "third-window"
        fake, third = self.execute()
        self.assertEqual(1, third.run())
        after = json.loads((self.args.out / "attempts.json").read_text())
        self.assertEqual(first_rows[:4], after[:4])
        self.assertEqual(original[:3], after[:3])
        self.assertEqual(128, len([a for a, _ in fake.calls if a[0] == str(self.curl)]))

    def test_resume_legacy_requires_explicit_image_binding(self):
        self.make_resume_fixture(legacy=True)
        self.args.resume_legacy_images_sha256 = None
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertIn("separately pinned image", self.summary()["error"])

    def test_resume_legacy_admits_only_unattempted_and_keeps_serving_change(self):
        prior = self.make_resume_fixture(legacy=True)
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual(129, len([a for a, _ in fake.calls if a[0] == str(self.curl)]))
        after = json.loads((self.args.out / "attempts.json").read_text())
        self.assertEqual(prior[:3], after[:3])
        chain = self.summary()["resumeChain"]
        self.assertNotEqual(chain["priorServingIdentifier"], chain["newServingIdentifier"])
        self.assertIn("not cryptographically embedded", chain["imageBinding"])

    def test_resume_not_attempted_with_attempt_evidence_refuses_all_dispatch(self):
        self.make_resume_fixture()
        rows = json.loads(self.args.resume_ledger.read_text())
        rows[3]["startedUtc"] = "generated-unknown-start"
        replay.atomic_json(self.args.resume_ledger, rows)
        self.repin_resume()
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertIn("attempt evidence", self.summary()["error"])

    def test_resume_inflight_outcome_refuses_automatic_retry(self):
        self.make_resume_fixture()
        rows = json.loads(self.args.resume_ledger.read_text())
        rows[3]["status"] = "InFlight"
        replay.atomic_json(self.args.resume_ledger, rows)
        self.repin_resume()
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertIn("in-flight", self.summary()["error"])

    def test_resume_conflicting_inference_parameter_refuses(self):
        self.make_resume_fixture()
        plan = json.loads(self.args.resume_plan.read_text())
        plan["seed"] = 43
        replay.atomic_json(self.args.resume_plan, plan)
        self.repin_resume()
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertIn("seed", self.summary()["error"])

    def test_resume_boolean_numeric_alias_is_not_exact_parameter_or_slot(self):
        self.make_resume_fixture()
        plan = json.loads(self.args.resume_plan.read_text())
        rows = json.loads(self.args.resume_ledger.read_text())
        plan["temperature"] = False  # Python False == 0, but not the frozen JSON value.
        replay.atomic_json(self.args.resume_plan, plan)
        self.repin_resume()
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertIn("temperature", self.summary()["error"])
        plan["temperature"] = 0
        replay.atomic_json(self.args.resume_plan, plan)
        rows[0]["slot"] = False
        replay.atomic_json(self.args.resume_ledger, rows)
        self.repin_resume()
        self.args.out = self.root / "boolean-slot"
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertIn("slot identity", self.summary()["error"])

    def test_resume_changed_request_deadline_refuses(self):
        self.make_resume_fixture()
        self.args.request_seconds = 120
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertIn("request deadline", self.summary()["error"])

    def test_resume_slot_identity_conflict_refuses(self):
        self.make_resume_fixture()
        rows = json.loads(self.args.resume_ledger.read_text())
        rows[5]["slug"] = rows[6]["slug"]
        replay.atomic_json(self.args.resume_ledger, rows)
        self.repin_resume()
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertIn("slot identity", self.summary()["error"])

    def test_resume_request_hash_must_match_exact_frozen_payload(self):
        self.make_resume_fixture()
        rows = json.loads(self.args.resume_ledger.read_text())
        rows[0]["requestSha256"] = "0" * 64
        replay.atomic_json(self.args.resume_ledger, rows)
        self.repin_resume()
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertIn("request hash", self.summary()["error"])

    def test_resume_corrupt_prior_raw_response_refuses(self):
        self.make_resume_fixture()
        (self.args.resume_ledger.parent / "responses" / "000.json").write_bytes(b"changed")
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertIn("SHA-256 mismatch", self.summary()["error"])

    def test_resume_plan_pin_mismatch_refuses(self):
        self.make_resume_fixture()
        self.args.resume_plan_sha256 = "0" * 64
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)

    def test_resume_no_work_does_not_load_and_preserves_full_denominator(self):
        prior = self.make_resume_fixture()
        rows = json.loads(self.args.resume_ledger.read_text())
        for row in rows[3:]:
            row["status"] = "Failed"  # Terminal refusal; never reinterpret as safe retry.
            row["error"] = "generated prior pre-dispatch failure"
        replay.atomic_json(self.args.resume_ledger, rows)
        self.repin_resume()
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertEqual(132, self.summary()["plannedRequests"])
        self.assertEqual(0, self.summary()["eligibleThisWindow"])

    def make_greek_resume_fixture(self, cancelled=True):
        fake, engine = self.execute()
        count = [0]
        def responses():
            count[0] += 1
            if count[0] == 14:
                fake.timeout_http = True
        fake.before_http = responses
        self.assertEqual(1, engine.run())
        prior_out = self.args.out
        plan_path, ledger_path = prior_out / "plan.json", prior_out / "attempts.json"
        plan = json.loads(plan_path.read_text())
        plan["protocol"] = "SOURCE-LIBRARY-LMSTUDIO-REPLAY-1"
        plan["requestTimeoutSeconds"] = plan["requestDeadlineSeconds"]
        plan["weights"] = [{"path": str(p), "size": p.stat().st_size, "sha256": replay.digest(p.read_bytes())} for p in (self.model, self.projector)]
        for key in ("pagesSha256", "imagesManifestSha256", "modelSha256", "projectorSha256", "slotServingIdentifiers", "selectedSlotIds"):
            plan.pop(key, None)
        replay.atomic_json(plan_path, plan)
        prior = json.loads(ledger_path.read_text())
        self.assertEqual(13, sum(r["status"] == "Completed" for r in prior))
        prior[13]["status"] = "Cancelled" if cancelled else "Failed"
        replay.atomic_json(ledger_path, prior)
        self.args.resume_plan, self.args.resume_ledger = plan_path, ledger_path
        self.repin_resume()
        self.args.resume_legacy_images_sha256 = self.args.images_manifest_sha256
        self.args.only_script = "greek"
        self.args.scope_reason = "Generated explicit user steering: prioritize Greek 13 pages x 3"
        self.args.out = self.root / "greek-continuation"
        return prior

    def test_scoped_resume_preserves132_and_dispatches_only26_unattempted_greek(self):
        prior = self.make_greek_resume_fixture()
        fake, engine = self.execute()
        self.assertEqual(0, engine.run())
        after = json.loads((self.args.out / "attempts.json").read_text())
        self.assertEqual(132, len(after))
        self.assertEqual(prior[:14], after[:14])
        for index, row in enumerate(prior):
            if row["script"] != "greek":
                self.assertEqual(row, after[index])
        calls = [a for a, _ in fake.calls if a[0] == str(self.curl)]
        self.assertEqual(26, len(calls))
        expected = list(range(13)) + list(range(44, 57)) + list(range(88, 101))
        self.assertEqual(expected, self.summary()["selectedSlotIds"])
        self.assertEqual(132, self.summary()["plannedRequests"])
        self.assertEqual({"Completed": 39}, self.summary()["selectedStatusCounts"])
        self.assertEqual({"Cancelled": 1, "Completed": 39, "NotAttempted": 92}, self.summary()["statusCounts"])
        self.assertTrue(self.summary()["success"])

    def test_non_greek_terminal_failure_is_never_retried_or_counted_as_greek_failure(self):
        prior = self.make_greek_resume_fixture(cancelled=False)
        fake, engine = self.execute()
        self.assertEqual(0, engine.run())
        self.assertEqual(26, len([a for a, _ in fake.calls if a[0] == str(self.curl)]))
        after = json.loads((self.args.out / "attempts.json").read_text())
        self.assertEqual(prior[13], after[13])
        self.assertEqual(1, self.summary()["statusCounts"]["Failed"])
        self.assertEqual({"Completed": 39}, self.summary()["selectedStatusCounts"])

    def test_scoped_resume_still_refuses_started_not_attempted(self):
        self.make_greek_resume_fixture()
        rows = json.loads(self.args.resume_ledger.read_text())
        rows[13]["status"] = "NotAttempted"  # Interrupted out-of-scope call remains unsafe too.
        replay.atomic_json(self.args.resume_ledger, rows)
        self.repin_resume()
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertIn("attempt evidence", self.summary()["error"])
        self.assertFalse((self.args.out / "attempts.json").exists())
        self.assertTrue((self.args.out / "resume-refusal.json").exists())

    def test_unrequested_selection_change_is_refused(self):
        self.make_greek_resume_fixture()
        self.args.scope_reason = None  # Programmatic seam must also enforce provenance.
        fake, engine = self.execute()
        self.assertEqual(1, engine.run())
        self.assertEqual([], fake.calls)
        self.assertIn("explicit scope reason", self.summary()["error"])

    def test_cli_sigterm_handler_unwinds_once_and_restores_prior_handler(self):
        previous = signal.getsignal(signal.SIGTERM)
        class GeneratedReplay:
            def __init__(self, args):
                pass
            def run(inner):
                handler = signal.getsignal(signal.SIGTERM)
                with self.assertRaisesRegex(replay.ReplayError, "Termination signal"):
                    handler(signal.SIGTERM, None)
                # A repeat cannot interrupt the cleanup reserve.
                handler(signal.SIGTERM, None)
                return 1
        with mock.patch.object(replay, "arguments", return_value=self.args), mock.patch.object(replay, "Replay", GeneratedReplay):
            self.assertEqual(1, replay.main([]))
        self.assertIs(previous, signal.getsignal(signal.SIGTERM))

    def test_real_generated_child_deadline_is_reaped_without_http(self):
        # Generated stdlib-only sleeper; no lms/curl/provider/model activity.
        result = replay.Commands().run([sys.executable, "-c", "import time; time.sleep(30)"], .1)
        self.assertEqual("command-deadline", result["failure"])
        self.assertNotEqual(0, result["exitCode"])
        self.assertLess(result["elapsedSeconds"], 3)


if __name__ == "__main__":
    unittest.main()
