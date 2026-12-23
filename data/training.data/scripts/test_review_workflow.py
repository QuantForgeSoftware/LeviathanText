#!/usr/bin/env python3
"""Confidence-only rerun checks use source images and OCR, never reference text."""
import copy
import contextlib
import io
import json
from pathlib import Path
import sys
import tempfile
import unittest
from types import SimpleNamespace
from unittest import mock

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import review_queue as review
import run_ocr
import verify_review_workflow as workflow


class WorkflowVerificationTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.images = self.root / "images" / "example"
        self.baseline = self.root / "baseline"
        self.enriched = self.root / "enriched"
        for folder in (self.images, self.baseline / "example", self.enriched / "example"):
            folder.mkdir(parents=True)
        for label in ("1r", "2v"):
            image = self.images / f"{label}.jpg"
            Image.new("RGB", (20, 40), "white").save(image)
            baseline = dict(type="ocr", mode="segment", imageSha256=review.file_hash(image),
                            recognition=dict(model="test", weightsSha256="fixed-weights"),
                            lines=[dict(bbox=[0, 0, 20, 10], text="ΑΒΓ"),
                                   dict(bbox=[0, 20, 20, 30], text="")])
            enriched = copy.deepcopy(baseline)
            enriched["lines"][0].update(confidence=.75, confidenceCount=3)
            enriched["lines"][1].update(confidence=None, confidenceCount=0)
            for root, value in ((self.baseline, baseline), (self.enriched, enriched)):
                (root / "example" / f"{label}.json").write_text(json.dumps(value), encoding="utf-8")
        self.bundle = self.build()

    def build(self):
        return review.build_bundle(self.enriched, self.root / "images", None, ["train"],
                                   None, "workflow-test", 60, self.root / "review")

    def change_baseline(self, transform):
        path = self.baseline / "example" / "1r.json"
        value = review.read_json(path)
        transform(value)
        path.write_text(json.dumps(value), encoding="utf-8")

    def test_exact_readings_and_geometry_with_explicit_unknown_confidence(self):
        receipt = workflow.verify(self.bundle, self.baseline)
        self.assertEqual(receipt["counts"], dict(pages=2, lines=4, knownConfidenceLines=2,
                                                unknownConfidenceLines=2, blankLines=2))
        self.assertTrue(receipt["checks"]["identicalBoxesOrderAndReadings"])
        self.assertFalse(receipt["checks"]["referenceTextRead"])
        self.assertEqual(len(receipt["sources"]), 2)
        self.assertIn("pending", receipt["humanReview"])

    def test_changed_reading_is_not_confidence_only(self):
        self.change_baseline(lambda doc: doc["lines"][0].update(text="ΑΔΓ"))
        with self.assertRaisesRegex(ValueError, "geometry, order or text"):
            workflow.verify(self.bundle, self.baseline)

    def test_changed_box_is_not_confidence_only(self):
        self.change_baseline(lambda doc: doc["lines"][0].update(bbox=[1, 0, 20, 10]))
        with self.assertRaisesRegex(ValueError, "geometry, order or text"):
            workflow.verify(self.bundle, self.baseline)

    def test_changed_line_order_is_not_confidence_only(self):
        self.change_baseline(lambda doc: doc["lines"].reverse())
        with self.assertRaisesRegex(ValueError, "geometry, order or text"):
            workflow.verify(self.bundle, self.baseline)

    def test_changed_recognition_package_is_rejected(self):
        self.change_baseline(lambda doc: doc["recognition"].update(weightsSha256="different"))
        with self.assertRaisesRegex(ValueError, "package or receipt changed"):
            workflow.verify(self.bundle, self.baseline)

    def test_an_unrerun_baseline_training_page_cannot_silently_disappear(self):
        content = (self.baseline / "example/1r.json").read_text(encoding="utf-8")
        (self.baseline / "example/3r.json").write_text(content, encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "incomplete or extra rerun pages"):
            workflow.verify(self.bundle, self.baseline)

    def test_an_entire_unrerun_witness_cannot_silently_disappear(self):
        other = self.baseline / "other"
        other.mkdir()
        (other / "1r.json").write_text("{}", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "incomplete or extra rerun pages"):
            workflow.verify(self.bundle, self.baseline)

    def test_explicit_witness_filter_allows_unselected_baseline_witnesses(self):
        other = self.baseline / "other"
        other.mkdir()
        (other / "1r.json").write_text("{}", encoding="utf-8")
        bundle = review.build_bundle(self.enriched, self.root / "images", None, ["train"],
                                     ["example"], "workflow-test", 60, self.root / "review")
        self.assertTrue(workflow.verify(bundle, self.baseline)["checks"]["completeSelectedPageSet"])

    def test_changed_image_binding_is_rejected(self):
        self.change_baseline(lambda doc: doc.update(imageSha256="wrong-image"))
        with self.assertRaisesRegex(ValueError, "image binding changed"):
            workflow.verify(self.bundle, self.baseline)

    def test_two_missing_bindings_cannot_establish_identical_sources(self):
        for field, message in (("imageSha256", "image binding"),
                               ("recognition", "recognition package")):
            paths = [root / "example/1r.json" for root in (self.baseline, self.enriched)]
            originals = [path.read_text(encoding="utf-8") for path in paths]
            try:
                for path in paths:
                    doc = review.read_json(path)
                    doc.pop(field)
                    path.write_text(json.dumps(doc), encoding="utf-8")
                with self.subTest(field=field), self.assertRaisesRegex(ValueError, message):
                    workflow.verify(self.build(), self.baseline)
            finally:
                for path, content in zip(paths, originals):
                    path.write_text(content, encoding="utf-8")

    def stock_receipts(self):
        for label in ("1r", "2v"):
            for root in (self.baseline, self.enriched):
                path = root / "example" / f"{label}.json"
                doc = review.read_json(path)
                doc.pop("recognition")
                path.write_text(json.dumps(doc), encoding="utf-8")
                context = (dict(packageFiles={"stock.onnx": "fixed-weights", "LICENSE": "license"})
                           if root == self.baseline else
                           dict(packageFiles={}, packageOnnx={"stock.onnx": "fixed-weights"},
                                cliDllSha256="fixture-cli"))
                receipt = root / "_records/example" / f"{label}.json"
                review.write_json(receipt, dict(status="ok", outputSha256=review.file_hash(path),
                                                imageSha256=doc["imageSha256"], cacheContext=context))

    def test_stock_packages_bind_through_legacy_and_current_run_receipts(self):
        self.stock_receipts()
        receipt = workflow.verify(self.build(), self.baseline)
        self.assertTrue(receipt["checks"]["identicalRecognitionPackages"])
        self.assertTrue(all("baselineRunReceiptSha256" in source for source in receipt["sources"]))

    def test_changed_or_unbound_stock_package_receipt_is_rejected(self):
        self.stock_receipts()
        path = self.baseline / "_records/example/1r.json"
        original = review.read_json(path)
        for override in (dict(outputSha256="changed"), dict(imageSha256="changed"),
                         dict(cacheContext=dict(packageFiles={"stock.onnx": "other-weights"})),
                         dict(cacheContext=dict(packageFiles={})), dict(status="error")):
            review.write_json(path, dict(original, **override))
            with self.subTest(override=override), self.assertRaises(ValueError):
                workflow.verify(self.build(), self.baseline)

    def test_legacy_missing_fields_do_not_pass_confidence_export_check(self):
        path = self.enriched / "example" / "1r.json"
        value = review.read_json(path)
        value["lines"][1].pop("confidence")
        path.write_text(json.dumps(value), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "explicit confidence export fields"):
            workflow.verify(self.build(), self.baseline)

    def test_changed_enriched_source_is_detected_before_comparison(self):
        path = self.enriched / "example" / "1r.json"
        path.write_text(path.read_text(encoding="utf-8") + "\n", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "changed ocr source"):
            workflow.verify(self.bundle, self.baseline)

    def test_failed_html_export_leaves_no_partial_review_directory(self):
        output = self.root / "failed-review"
        argv = ["build", "--ocr-root", str(self.enriched), "--images-root", str(self.root / "images"),
                "--output", str(output), "--require-confidence"]
        with mock.patch.object(review, "export_html", side_effect=OSError("fixture write failure")):
            with contextlib.redirect_stderr(io.StringIO()):
                self.assertEqual(review.main(argv), 1)
        self.assertFalse(output.exists())
        self.assertEqual(list(self.root.glob("failed-review.*")), [])
        self.assertTrue((self.enriched / "example/1r.json").exists())

    def test_report_command_cannot_overwrite_any_original_source(self):
        bundle = self.root / "bundle.json"
        review.write_json(bundle, self.bundle)
        session = self.root / "session.json"
        session.write_text("{}", encoding="utf-8")
        protected = [bundle, session, self.images / "1r.jpg", self.enriched / "example/1r.json"]
        for output in protected:
            before = output.read_bytes()
            with self.subTest(output=output), contextlib.redirect_stderr(io.StringIO()):
                self.assertEqual(review.main(["report", str(bundle), str(session),
                                              "--output", str(output)]), 1)
            self.assertEqual(output.read_bytes(), before)


class OcrFailureAndIsolationTests(unittest.TestCase):
    def test_requested_confidence_must_be_explicit_and_well_formed(self):
        valid = [
            dict(confidence=None, confidenceCount=0),
            dict(confidence=0.0, confidenceCount=1),
            dict(confidence=1.0, confidenceCount=5),
        ]
        invalid = [
            {}, dict(confidence=.5), dict(confidenceCount=1),
            dict(confidence=None, confidenceCount=1),
            dict(confidence=.5, confidenceCount=0),
            dict(confidence=float("nan"), confidenceCount=1),
            dict(confidence=float("inf"), confidenceCount=1),
            dict(confidence=-.1, confidenceCount=1),
            dict(confidence=1.1, confidenceCount=1),
            dict(confidence=True, confidenceCount=1),
            dict(confidence=.5, confidenceCount=True),
        ]
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "output.json"
            for line in valid + invalid:
                path.write_text(json.dumps(dict(lines=[dict(text="α", bbox=[0, 0, 10, 10], **line)])),
                                encoding="utf-8")
                with self.subTest(line=line):
                    self.assertIn("lines", run_ocr.read_ocr_output(path, {}))
                    if line in valid:
                        self.assertIn("lines", run_ocr.read_ocr_output(path, dict(includeConfidence=True)))
                    else:
                        with self.assertRaises(ValueError):
                            run_ocr.read_ocr_output(path, dict(includeConfidence=True))

    def test_standalone_commands_use_memory_store_without_mutating_parent_environment(self):
        with mock.patch.dict(run_ocr.os.environ, {"LEVIATHAN_STORE": "/personal/project.db"}):
            with mock.patch.object(run_ocr.subprocess, "run", return_value=SimpleNamespace(
                    returncode=0, stdout="", stderr="")) as execute:
                run_ocr.run_cmd(["dotnet", "fixture.dll", "--store", "/disposable/project.db",
                                 "project", "list"])
            self.assertEqual(execute.call_args.kwargs["env"]["LEVIATHAN_STORE"], ":memory:")
            self.assertEqual(run_ocr.os.environ["LEVIATHAN_STORE"], "/personal/project.db")
            self.assertIn("/disposable/project.db", execute.call_args.args[0])

    def invoke(self, directory, worker, missing=False, witness="fixture"):
        root = Path(directory)
        images, work, package = root / "images", root / "work", root / "package"
        package.mkdir(exist_ok=True)
        (images / "fixture").mkdir(parents=True, exist_ok=True)
        if not missing:
            Image.new("RGB", (20, 40), "white").save(images / "fixture/1r.jpg")
        dll, transcriptions = root / "cli.dll", root / "transcriptions.json"
        dll.write_bytes(b"fixture; not executed")
        transcriptions.write_text(json.dumps(dict(witnesses=[dict(witness="fixture", pages=[
            dict(canvas_label="1r", folio_display="1r", columns=[])])])), encoding="utf-8")
        with contextlib.ExitStack() as stack:
            for name, value in (("CLI_DLL", dll), ("WORK", work), ("IMAGES", images),
                                ("TRANSCRIPTIONS", transcriptions)):
                stack.enter_context(mock.patch.object(run_ocr, name, value))
            stack.enter_context(mock.patch.object(sys, "argv", [
                "run_ocr.py", "--run-name", "failure-check", "--package", str(package),
                "--witness", witness, "--split", "train", "--workers", "1"]))
            execute = stack.enter_context(mock.patch.object(
                run_ocr, "ocr_segment", side_effect=worker if isinstance(worker, Exception) else None,
                return_value=worker if not isinstance(worker, Exception) else None))
            stack.enter_context(contextlib.redirect_stdout(io.StringIO()))
            stack.enter_context(contextlib.redirect_stderr(io.StringIO()))
            code = run_ocr.main()
        return code, execute, work

    def test_missing_images_fail_and_leave_an_explicit_page_receipt(self):
        with tempfile.TemporaryDirectory() as directory:
            code, execute, work = self.invoke(directory, {"status": "ok"}, missing=True)
            self.assertEqual(code, 1)
            execute.assert_not_called()
            receipt = review.read_json(work / "ocr/failure-check/_records/fixture/1r.json")
            self.assertEqual(receipt["status"], "error")
            self.assertEqual(receipt["error"], "missing image")

    def test_failed_or_raising_ocr_returns_nonzero_and_success_is_zero(self):
        for worker, expected in (({"status": "error", "error": "fixture"}, 1),
                                 (RuntimeError("fixture"), 1), ({"status": "ok"}, 0)):
            with self.subTest(worker=worker), tempfile.TemporaryDirectory() as directory:
                code, execute, _ = self.invoke(directory, worker)
                self.assertEqual(code, expected)
                execute.assert_called_once()

    def test_empty_selection_is_not_successful_ocr(self):
        with tempfile.TemporaryDirectory() as directory:
            code, execute, _ = self.invoke(directory, {"status": "ok"}, witness="not-present")
            self.assertEqual(code, 1)
            execute.assert_not_called()


if __name__ == "__main__":
    unittest.main()
