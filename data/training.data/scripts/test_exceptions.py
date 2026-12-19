#!/usr/bin/env python3
"""Versioned source-exception invariants and dataset exclusion."""
import hashlib
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import prepare_dataset as prep  # noqa: E402
import score  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]


class SourceExceptionTests(unittest.TestCase):
    def test_versioned_299r_conflict_records_canvas_ids_offsets_and_matches_298v(self):
        source_path = ROOT / "sources/transcriptions-v2.json"
        doc = json.loads((ROOT / "sources/transcription-exceptions-v1.json").read_text())
        manifest = json.loads((ROOT / "images/manifest.json").read_text())
        images = {(x["witness"], x["canvasLabel"]): x for x in manifest["images"]}
        self.assertEqual(doc["schema"], "leviathan-training-transcription-exceptions-v1")
        self.assertEqual(doc["source"]["sha256"], hashlib.sha256(source_path.read_bytes()).hexdigest())
        exception = next(e for e in doc["exceptions"] if e["witness"] == "bezae")
        self.assertEqual(exception["page"]["canvasLabel"], "299r")
        self.assertEqual(exception["duplicateOf"]["canvasLabel"], "298v")
        parsed = json.loads(source_path.read_text())
        bezae = next(w for w in parsed["witnesses"] if w["witness"] == "bezae")
        pages = {p["canvas_label"]: p for p in bezae["pages"] if p["canvas_label"] in ("298v", "299r")}
        source = (ROOT / bezae["source_file"]).read_bytes().decode("utf-8")
        for label, key in (("299r", "page"), ("298v", "duplicateOf")):
            meta = exception[key]
            page = pages[label]
            image = images[("bezae", label)]
            self.assertEqual(meta["canvasId"], image["canvasId"])
            self.assertEqual(meta["resourceId"], image["resourceId"])
            self.assertEqual(meta["imageSha256"], image["sha256"])
            self.assertEqual((meta["sourceCharStart"], meta["sourceCharEnd"]),
                             (page["sourceCharStart"], page["sourceCharEnd"]))
            lines = [ln for col in page["columns"] for ln in col["lines"]]
            self.assertEqual(meta["sourceLines"], len(lines))
            self.assertEqual(meta["rawTextSha256"], hashlib.sha256(
                "\n".join(ln["raw"] for ln in lines).encode()).hexdigest())
            for ln in lines:
                self.assertEqual(source[ln["sourceCharStart"]:ln["sourceCharEnd"]], ln["source_text"])
        raw_298 = "\n".join(ln["raw"] for col in pages["298v"]["columns"] for ln in col["lines"])
        raw_299 = "\n".join(ln["raw"] for col in pages["299r"]["columns"] for ln in col["lines"])
        normalized = score.normalize(raw_298, "letters")
        self.assertEqual(normalized, score.normalize(raw_299, "letters"))
        self.assertEqual(len(normalized), exception["evidence"]["normalizedGreekLetters"])
        self.assertEqual(hashlib.sha256(normalized.encode()).hexdigest(),
                         exception["evidence"]["normalizedGreekLettersSha256"])
        self.assertTrue(exception["action"]["excludeFromPositivePairs"])
        self.assertTrue(exception["action"]["retainInDiplomaticScoring"])

    def test_dataset_builder_excludes_source_exception_page_before_alignment(self):
        original = (prep.ROOT, prep.WORK, prep.TRANSCRIPTIONS, prep.EXCEPTIONS)
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            source = root / "transcriptions-v2.json"
            line = dict(line=1, raw="ΑΒΓ", training="ΑΒΓ",
                        source_text="ΑΒΓ", sourceCharStart=0, sourceCharEnd=3)
            page = dict(folio_display="299r", canvas_label="299r",
                        columns=[dict(column=1, synthesized_header=True, lines=[line])])
            witness = dict(witness="bezae", pages=[page])
            source.write_text(json.dumps(dict(schema="test", witnesses=[witness])))
            exceptions = root / "exceptions.json"
            exceptions.write_text(json.dumps(dict(
                schema="leviathan-training-transcription-exceptions-v1",
                source=dict(sha256=hashlib.sha256(source.read_bytes()).hexdigest()),
                exceptions=[dict(id="test-299r", witness="bezae", page=dict(canvasLabel="299r"),
                                 action=dict(excludeFromPositivePairs=True))])))
            try:
                prep.ROOT = root
                prep.WORK = root / "work"
                prep.TRANSCRIPTIONS = source
                prep.EXCEPTIONS = exceptions
                dataset, rejected = prep.build_dataset("missing-run", {}, dict(
                    gapCost=.75, blockPenalty=.35, maxMatchTextCost=.65))
            finally:
                prep.ROOT, prep.WORK, prep.TRANSCRIPTIONS, prep.EXCEPTIONS = original
            self.assertEqual(dataset["records"], [])
            self.assertEqual(dataset["pages"][0]["status"], "excluded_source_exception")
            self.assertEqual(dataset["summary"]["bezae"]["sourceExceptionPages"], ["299r"])
            self.assertEqual(dataset["summary"]["bezae"]["sourceExceptionLines"], 1)
            self.assertIn("source-exception", {r["reason"] for r in rejected})


    def test_editorial_review_audit_matches_current_source_and_keeps_labels_distinct(self):
        source = json.loads((ROOT / "sources/transcriptions-v2.json").read_text())
        audit = json.loads((ROOT / "results/v6/editorial-review.json").read_text())
        self.assertEqual(audit["schema"], "leviathan-editorial-review-v1")
        self.assertEqual(audit["source"]["sha256"], hashlib.sha256(
            (ROOT / "sources/transcriptions-v2.json").read_bytes()).hexdigest())
        self.assertEqual(audit["totalRows"], source["totalRows"])
        self.assertEqual(audit["visibleLabelMismatches"], 0)
        for witness in source["witnesses"]:
            wid = witness["witness"]
            counts = audit["witnesses"][wid]["counts"]
            lines = [line for page in witness["pages"] for col in page["columns"] for line in col["lines"]]
            self.assertEqual(counts["totalRows"], len(lines))
            self.assertEqual(counts["linesWithRestorations"],
                             sum(bool(line["editorial"]["restorations"]) for line in lines))
            self.assertEqual(counts["linesWithOmTokens"],
                             sum(line["editorial"]["omTokens"] > 0 for line in lines))
            self.assertEqual(counts["linesWithUnmatchedBraces"],
                             sum(line["editorial"]["unmatchedBraces"] for line in lines))
            self.assertEqual(counts["longLines"], sum(len(line["raw"]) > 100 for line in lines))
            self.assertEqual(counts["visibleLabelMismatches"], 0)
            self.assertEqual(len(audit["witnesses"][wid]["flaggedLines"]),
                             sum(1 for line in lines if line["editorial"]["omTokens"]
                                 or line["editorial"]["unmatchedBrackets"]
                                 or line["editorial"]["unmatchedBraces"]
                                 or len(line["raw"]) > 100))


if __name__ == "__main__":
    unittest.main()
