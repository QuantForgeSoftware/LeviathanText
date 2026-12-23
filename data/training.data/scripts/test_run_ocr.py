#!/usr/bin/env python3
"""Model-free regressions for split selection and confidence-aware OCR caching."""
from __future__ import annotations

import contextlib
import io
import json
from pathlib import Path
import sys
import tempfile
from types import SimpleNamespace
import unittest
from unittest import mock

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import run_ocr  # noqa: E402


class SplitTests(unittest.TestCase):
    def test_physical_leaf_split_boundaries_and_twenty_leaf_cycle(self):
        for leaf, expected in ((0, "train"), (1, "train"), (13, "train"),
                               (14, "validation"), (15, "validation"), (16, "validation"),
                               (17, "test"), (18, "test"), (19, "test"),
                               (20, "train"), (33, "train"), (34, "validation"),
                               (36, "validation"), (37, "test"), (39, "test"), (40, "train")):
            for suffix in ("r", "v", "r Suppl", "v Suppl"):
                with self.subTest(leaf=leaf, suffix=suffix):
                    self.assertEqual(run_ocr.split_for_folio(f"f{leaf:03d}{suffix}"), expected)

    def test_missing_leaf_number_is_rejected(self):
        for label in ("", "cover", "front matter", "r Suppl"):
            with self.subTest(label=label), self.assertRaises(ValueError):
                run_ocr.split_for_folio(label)

    def test_confidence_flag_is_opt_in(self):
        self.assertEqual(run_ocr.confidence_flags({}), [])
        self.assertEqual(run_ocr.confidence_flags({"includeConfidence": False}), [])
        self.assertEqual(run_ocr.confidence_flags({"includeConfidence": True}), ["--include-confidence"])

    def test_leaf_parity_filter(self):
        self.assertTrue(run_ocr.leaf_parity_matches("f100r", None))
        self.assertTrue(run_ocr.leaf_parity_matches("f100r", 0))
        self.assertFalse(run_ocr.leaf_parity_matches("f100r", 1))
        self.assertTrue(run_ocr.leaf_parity_matches("f101v", 1))
        self.assertFalse(run_ocr.leaf_parity_matches("f101v", 0))
        with self.assertRaises(ValueError):
            run_ocr.leaf_parity_matches("cover", 0)


class OcrExecutionTests(unittest.TestCase):
    FLOWS = ("segment", "guarded", "reused", "project")

    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.work = self.root / "work"
        self.work.mkdir()
        self.image = self.root / "001r.jpg"
        Image.new("RGB", (60, 80), "white").save(self.image)
        self.package = self.root / "package"
        self.package.mkdir()
        self.job = dict(witness="fixture", canvasLabel="001r", folioDisplay="1r",
                        image=str(self.image), transcriptionColumns=1)
        self.commands = []
        self.run = self.enterContext(mock.patch.object(run_ocr, "run_cmd", side_effect=self.fake_command))
        self.process = self.enterContext(mock.patch.object(
            run_ocr.subprocess, "run",
            return_value=SimpleNamespace(returncode=0, stdout=run_ocr.PAGE_HEADER.format(
                name=self.image.name, width=60, height=80), stderr="")))
        self.enterContext(mock.patch.object(run_ocr, "WORK", self.work))

    def fake_command(self, command, **kwargs):
        self.commands.append(command)
        stdout = ""
        if "image" in command and "ocr" in command:
            # All four execution paths write JSON via the same CLI positional contract.
            out = Path(command[command.index("ocr") + 2])
            out.write_text(json.dumps(dict(lines=[
                dict(text="α", bbox=[0, 0, 20, 10], confidence=.75, confidenceCount=1)])))
        elif "project" in command and "new" in command:
            stdout = "Created col-fixture"
        elif "import" in command and "page" in command:
            stdout = "Imported surf-fixture"
        return dict(returncode=0, stdout=stdout, stderr="", seconds=0., timeout=False)

    def paths(self, flow):
        root = self.root / flow
        return root / "out.json", root / "record.json", root / "layout.page.xml"

    def invoke(self, flow, context, force=False):
        out, record, layout = self.paths(flow)
        if flow == "segment":
            return run_ocr.ocr_segment(self.job, self.package, out, record, force, context)
        if flow == "guarded":
            return run_ocr.ocr_segment_guarded(self.job, self.package, out, record, force, context)
        if flow == "reused":
            if not layout.exists():
                layout.parent.mkdir(parents=True, exist_ok=True)
                layout.write_text(run_ocr.PAGE_HEADER.format(name=self.image.name, width=60, height=80))
            return run_ocr.ocr_reused_layout(self.job, self.package, out, record, layout,
                                             force, "prior-run", context)
        return run_ocr.ocr_project(self.job, self.package, out, record, layout, force,
                                   ["--columns"], "project:--columns", context)

    def test_all_four_execution_flows_pass_confidence_flag_only_when_enabled(self):
        for flow in self.FLOWS:
            for context in ({}, {"includeConfidence": False}, {"includeConfidence": True}):
                with self.subTest(flow=flow, context=context):
                    self.commands.clear()
                    record = self.invoke(flow, context, force=True)
                    self.assertEqual(record["status"], "ok", record)
                    ocr_commands = [cmd for cmd in self.commands if "image" in cmd and "ocr" in cmd]
                    self.assertEqual(len(ocr_commands), 1)
                    command = ocr_commands[0]
                    self.assertEqual(command.count("--include-confidence"),
                                     int(context.get("includeConfidence", False)))
                    self.assertEqual(command[command.index("--format") + 1], "json")
                    self.assertEqual(record["cacheContext"], context)
                    if flow in ("segment", "guarded"):
                        self.assertEqual(command[command.index("--mode") + 1], "segment")
                    if flow == "guarded":
                        self.assertIn("--guarded-layout-recovery", command)
                    if flow in ("reused", "project"):
                        self.assertEqual(command[command.index("--image") + 1], str(self.image))
        self.assertTrue(self.process.called)  # PAGE export itself is mocked, not a real dotnet process.

    def test_identical_context_reuses_cache_and_changed_flag_or_split_invalidates_all_flows(self):
        for flow in self.FLOWS:
            with self.subTest(flow=flow):
                original = dict(includeConfidence=False, selectedSplits=["train", "validation", "test"])
                first = self.invoke(flow, original)
                self.assertEqual(first["status"], "ok", first)
                self.run.reset_mock()
                self.process.reset_mock()
                self.assertEqual(self.invoke(flow, original), first)
                self.run.assert_not_called()
                self.process.assert_not_called()
                for changed in (dict(original, includeConfidence=True),
                                dict(original, includeConfidence=True, selectedSplits=["train"])):
                    self.run.reset_mock()
                    record = self.invoke(flow, changed)
                    self.assertEqual(record["status"], "ok", record)
                    self.assertTrue(self.run.called, "changed cacheContext must execute OCR")
                    self.assertEqual(record["cacheContext"], changed)
                    self.assertEqual("--include-confidence" in record["command"],
                                     changed["includeConfidence"])

    def test_pre_context_cache_records_are_not_reused(self):
        for flow in self.FLOWS:
            with self.subTest(flow=flow):
                self.invoke(flow, {})
                _, path, _ = self.paths(flow)
                record = json.loads(path.read_text())
                del record["cacheContext"]
                path.write_text(json.dumps(record))
                self.run.reset_mock()
                result = self.invoke(flow, {"includeConfidence": False})
                self.assertEqual(result["status"], "ok", result)
                self.assertTrue(self.run.called)

    def test_interrupted_or_malformed_receipts_are_cache_misses_on_the_first_retry(self):
        for flow in self.FLOWS:
            for content in (b'{"status":', b"[]", b"\xff"):
                with self.subTest(flow=flow, content=content):
                    self.invoke(flow, {"includeConfidence": True}, force=True)
                    _, path, _ = self.paths(flow)
                    path.write_bytes(content)
                    self.run.reset_mock()
                    result = self.invoke(flow, {"includeConfidence": True})
                    self.assertEqual(result["status"], "ok", result)
                    self.assertTrue(self.run.called)
                    self.assertEqual(json.loads(path.read_text())["status"], "ok")

    def test_force_still_bypasses_matching_context(self):
        for flow in self.FLOWS:
            with self.subTest(flow=flow):
                context = {"includeConfidence": True}
                self.invoke(flow, context)
                self.run.reset_mock()
                self.assertEqual(self.invoke(flow, context, force=True)["status"], "ok")
                self.assertTrue(self.run.called)

    def test_missing_requested_confidence_fails_every_flow_and_is_not_cached(self):
        def missing_confidence(command, **kwargs):
            result = self.fake_command(command, **kwargs)
            if "image" in command and "ocr" in command:
                out = Path(command[command.index("ocr") + 2])
                data = json.loads(out.read_text())
                for line in data["lines"]:
                    del line["confidence"]
                    del line["confidenceCount"]
                out.write_text(json.dumps(data))
            return result

        self.run.side_effect = missing_confidence
        for flow in self.FLOWS:
            with self.subTest(flow=flow):
                result = self.invoke(flow, {"includeConfidence": True}, force=True)
                self.assertEqual(result["status"], "error", result)
                _, record, _ = self.paths(flow)
                self.assertEqual(json.loads(record.read_text())["status"], "error")
                self.run.reset_mock()
                self.run.side_effect = self.fake_command
                self.assertEqual(self.invoke(flow, {"includeConfidence": True})["status"], "ok")
                self.assertTrue(self.run.called)
                self.run.side_effect = missing_confidence


class MainSelectionTests(unittest.TestCase):
    """Use the real argument parser/job selection, with the OCR worker replaced."""

    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.work = self.root / "work"
        self.images = self.root / "images"
        self.package = self.root / "package"
        self.package.mkdir()
        self.dll = self.root / "fixture.dll"
        self.dll.write_bytes(b"fixture only, never executed")
        self.transcriptions = self.root / "fixture-transcriptions.json"
        self.labels = ("013r", "013v", "014r", "016v Suppl", "017r", "019v", "020r")
        pages = []
        for label in self.labels:
            image = self.images / "fixture" / f"{label}.jpg"
            image.parent.mkdir(parents=True, exist_ok=True)
            Image.new("RGB", (20, 30), "white").save(image)
            pages.append(dict(canvas_label=label, folio_display=label, columns=[[]]))
        self.transcriptions.write_text(json.dumps(dict(
            witnesses=[dict(witness="fixture", pages=pages)])), encoding="utf-8")
        for name, value in (("CLI_DLL", self.dll), ("WORK", self.work), ("IMAGES", self.images),
                            ("TRANSCRIPTIONS", self.transcriptions)):
            self.enterContext(mock.patch.object(run_ocr, name, value))
        self.worker = self.enterContext(mock.patch.object(run_ocr, "ocr_segment",
                                                          return_value={"status": "ok"}))
        # An unexpected flow must fail the test instead of running a model or subprocess.
        self.enterContext(mock.patch.object(run_ocr, "ocr_project",
                                            side_effect=AssertionError("unexpected project flow")))
        self.enterContext(mock.patch.object(run_ocr, "run_cmd",
                                            side_effect=AssertionError("real OCR must not run")))

    def invoke(self, *args):
        argv = ["run_ocr.py", "--run-name", "fixture", "--package", str(self.package),
                "--workers", "1", *args]
        with mock.patch.object(sys, "argv", argv), contextlib.redirect_stdout(io.StringIO()):
            self.returncode = run_ocr.main()
        meta = json.loads((self.work / "ocr/fixture/_run-meta.json").read_text())
        calls = self.worker.call_args_list
        jobs = [call.args[0] for call in calls]
        contexts = [call.args[-1] for call in calls]
        return jobs, contexts, meta

    def test_defaults_preserve_all_splits_and_single_column_flow_without_confidence(self):
        jobs, contexts, meta = self.invoke()
        self.assertEqual({job["canvasLabel"] for job in jobs}, set(self.labels))
        self.assertEqual(len(jobs), len(self.labels))
        self.assertFalse(meta["includeConfidence"])
        self.assertEqual(meta["selectedSplits"], ["train", "validation", "test"])
        self.assertEqual(meta["columnPolicy"], "single-column-flow")
        for context in contexts:
            self.assertEqual(context["flow"], "segment")
            self.assertFalse(context["includeConfidence"])
            self.assertEqual(context["selectedSplits"], ["train", "validation", "test"])

    def test_split_selection_filters_jobs_by_leaf_and_propagates_confidence_into_cache(self):
        jobs, contexts, meta = self.invoke("--split", "validation", "--include-confidence")
        self.assertEqual({job["canvasLabel"] for job in jobs}, {"014r", "016v Suppl"})
        self.assertTrue(meta["includeConfidence"])
        self.assertEqual(meta["selectedSplits"], ["validation"])
        for context in contexts:
            self.assertTrue(context["includeConfidence"])
            self.assertEqual(context["selectedSplits"], ["validation"])

    def test_repeatable_split_options_are_a_union_without_duplicate_jobs(self):
        jobs, contexts, meta = self.invoke("--split", "validation", "--split", "train",
                                           "--split", "validation")
        expected = {"013r", "013v", "014r", "016v Suppl", "020r"}
        self.assertEqual({job["canvasLabel"] for job in jobs}, expected)
        self.assertEqual(len(jobs), len(expected))
        self.assertEqual(meta["selectedSplits"], ["train", "validation"])
        self.assertTrue(all(c["selectedSplits"] == ["train", "validation"] for c in contexts))

    def test_test_split_remains_selectable(self):
        jobs, _, meta = self.invoke("--split", "test")
        self.assertEqual({job["canvasLabel"] for job in jobs}, {"017r", "019v"})
        self.assertEqual(meta["selectedSplits"], ["test"])

    def test_invalid_split_fails_argument_parsing_before_ocr(self):
        with contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit) as raised:
            self.invoke("--split", "held-out")
        self.assertEqual(raised.exception.code, 2)
        self.worker.assert_not_called()

    def test_worker_error_or_exception_cannot_leave_a_success_receipt(self):
        record = self.work / "ocr/fixture/_records/fixture/013r.json"
        record.parent.mkdir(parents=True)
        record.write_text('{"status":"ok"}')
        self.worker.side_effect = RuntimeError("fixture worker failed")
        with contextlib.redirect_stderr(io.StringIO()):
            self.invoke("--split", "train")
        self.assertEqual(self.returncode, 1)
        self.assertEqual(json.loads(record.read_text())["status"], "error")
        self.assertEqual(json.loads(record.read_text())["error"], "fixture worker failed")
        self.worker.side_effect = None
        self.worker.return_value = {"status": "error", "error": "fixture OCR failed"}
        with contextlib.redirect_stderr(io.StringIO()):
            self.invoke("--split", "train")
        self.assertEqual(self.returncode, 1)


if __name__ == "__main__":
    unittest.main()
