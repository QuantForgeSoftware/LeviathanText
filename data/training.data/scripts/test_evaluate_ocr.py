#!/usr/bin/env python3
"""Model-free regressions for split-scoped evaluation and run verification."""
from __future__ import annotations

import hashlib
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parent))
import evaluate_ocr  # noqa: E402


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


class EvaluateOcrTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        root = Path(self.tmp.name)
        self.root = root
        self.transcriptions = root / "sources" / "transcriptions-v2.json"
        self.transcriptions.parent.mkdir(parents=True)
        # Folio 14 = validation, folio 1 = train, folio 17 = test.
        self.transcriptions.write_text(json.dumps({
            "schema": "fixture", "witnesses": [{
                "witness": "fixture", "pages": [
                    {"canvas_label": "014v", "folio_display": "14v",
                     "columns": [{"lines": [{"raw": "alpha", "training": "alpha"}]}]},
                    {"canvas_label": "001r", "folio_display": "1r",
                     "columns": [{"lines": [{"raw": "beta", "training": "beta"}]}]},
                    {"canvas_label": "017r", "folio_display": "17r",
                     "columns": [{"lines": [{"raw": "gamma", "training": "gamma"}]}]},
                ]}]}), encoding="utf-8")
        self.package = root / "package"
        self.package.mkdir()
        (self.package / "adapted-nomikos.onnx").write_bytes(b"weights")
        (self.package / "nomikos-adaptation.json").write_text("{}")
        (self.package / "training-receipt.json").write_text("{}")
        self.run_root = root / "work" / "ocr" / "fixture-run"
        (self.run_root / "fixture").mkdir(parents=True)
        (self.run_root / "_records" / "fixture").mkdir(parents=True)
        self._patch = mock.patch.multiple(
            evaluate_ocr, ROOT=root, WORK=root / "work", RESULTS=root / "results",
            TRANSCRIPTIONS=self.transcriptions, CLI_DLL=root / "missing-cli.dll")
        self._patch.start()
        self.addCleanup(self._patch.stop)
        self.out = root / "scores.json"

    def _write_page(self, label: str, text: str, status: str = "ok") -> None:
        out = self.run_root / "fixture" / f"{label}.json"
        out.write_text(json.dumps({"lines": [{"text": text}]}))
        (self.run_root / "_records" / "fixture" / f"{label}.json").write_text(json.dumps({
            "status": status, "outputSha256": sha(out), "imageSha256": "ab" * 32,
            "command": ["dotnet", "cli.dll", "image", "ocr", str(self.root / "absent.jpg"),
                        str(out), "--package", str(self.package)]}))

    def _write_meta(self, package: Path | None = None, selected=None) -> None:
        pkg = self.package if package is None else package
        (self.run_root / "_run-meta.json").write_text(json.dumps({
            "run": "fixture-run", "referenceSha256": sha(self.transcriptions),
            "cliDllSha256": "cd" * 32, "package": str(pkg),
            "packageFiles": {p.name: sha(p) for p in
                             (pkg / "nomikos-adaptation.json", pkg / "training-receipt.json")
                             if p.exists()},
            "packageOnnx": {p.name: sha(p) for p in pkg.glob("*.onnx")},
            "selectedSplits": selected or ["train", "validation", "test"]}))

    def _score(self, *extra: str) -> dict:
        evaluate_ocr.main(["fixture-run", "--out", str(self.out), *extra])
        return json.loads(self.out.read_text())

    def test_validation_split_scores_only_validation_pages(self):
        for label, text in (("014v", "alpha"), ("001r", "beta"), ("017r", "gamma")):
            self._write_page(label, text)
        self._write_meta()
        result = self._score("--split", "validation")
        self.assertEqual(result["expectedPages"], 1)
        self.assertEqual(result["scoredPages"], 1)
        self.assertEqual(list(result["witnesses"]["fixture"]["pages"]), ["014v"])
        self.assertTrue(result["complete"])
        self.assertTrue(result["meta"]["verified"], result["meta"]["problems"])
        self.assertEqual(result["selectedSplits"], ["validation"])

    def test_missing_in_split_page_counts_as_empty_and_flagged(self):
        self._write_page("001r", "beta")
        self._write_meta()
        result = self._score("--split", "validation")
        self.assertEqual(result["expectedPages"], 1)
        self.assertFalse(result["complete"])
        self.assertEqual(len(result["failures"]), 1)
        self.assertEqual(result["failures"][0]["page"], "014v")
        self.assertEqual(result["failures"][0]["reason"], "missing output")
        self.assertEqual(result["witnesses"]["fixture"]["pages"]["014v"]["recognizedLines"], 0)

    def test_unexpected_output_is_rejected(self):
        self._write_page("014v", "alpha")
        (self.run_root / "fixture" / "999r.json").write_text('{"lines": []}')
        self._write_meta()
        with self.assertRaises(ValueError):
            self._score("--split", "validation")

    def test_duplicate_reference_page_is_rejected(self):
        parsed = json.loads(self.transcriptions.read_text())
        parsed["witnesses"][0]["pages"].append(parsed["witnesses"][0]["pages"][0])
        self.transcriptions.write_text(json.dumps(parsed))
        with self.assertRaises(ValueError):
            self._score("--split", "validation")

    def test_tampered_package_weight_fails_meta_verification(self):
        self._write_page("014v", "alpha")
        self._write_meta()
        (self.package / "adapted-nomikos.onnx").write_bytes(b"tampered")
        result = self._score("--split", "validation")
        self.assertFalse(result["meta"]["verified"])
        self.assertTrue(any("weight" in p for p in result["meta"]["problems"]))

    def test_requested_split_outside_run_meta_is_flagged(self):
        self._write_page("014v", "alpha")
        self._write_meta(selected=["train"])
        result = self._score("--split", "validation")
        self.assertFalse(result["meta"]["verified"])
        self.assertTrue(any("selectedSplits" in p for p in result["meta"]["problems"]))

    def test_default_scores_all_splits(self):
        for label, text in (("014v", "alpha"), ("001r", "beta"), ("017r", "gamma")):
            self._write_page(label, text)
        self._write_meta()
        result = self._score()
        self.assertEqual(result["expectedPages"], 3)
        self.assertTrue(result["complete"])


if __name__ == "__main__":
    unittest.main()
