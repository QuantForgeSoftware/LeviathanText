#!/usr/bin/env python3
"""Reference parser invariants for the complete source-row extraction."""
import json
import re
import sys
import unicodedata
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import transcriptions as tr  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]


class TranscriptionTests(unittest.TestCase):
    def test_complete_row_counts_and_sequence(self):
        summary = json.loads((ROOT / "sources/transcriptions-summary-v2.json").read_text())
        by = {s["witness"]: s for s in summary}
        self.assertEqual(by["bezae"]["line_count"], 13008)
        self.assertEqual(by["bnf_grec17"]["line_count"], 2264)
        self.assertEqual(by["trinity_o424"]["line_count"], 1565)
        self.assertEqual(sum(s["line_count"] for s in summary), 16837)
        parsed = json.loads((ROOT / "sources/transcriptions-v2.json").read_text())
        self.assertEqual(parsed["schema"], "leviathan-training-transcriptions-v2")
        for witness in parsed["witnesses"]:
            source = (ROOT / witness["source_file"]).read_bytes().decode("utf-8")
            blocks = re.split(r"(?m)^Folio[ \t]+", source)[1:]
            pages = witness["pages"]
            self.assertEqual(len(blocks), len(pages))
            for block, page in zip(blocks, pages):
                lines = block.splitlines()[1:]
                expected = [ln.strip() for ln in lines if ln.strip() and not re.fullmatch(r"Col\s+\d+", ln.strip())]
                actual = [ln["raw"] for col in page["columns"] for ln in col["lines"]]
                self.assertEqual(actual, expected, page["folio_display"])
                # Offsets point back to the exact original line text.
                for col in page["columns"]:
                    for ln in col["lines"]:
                        segment = source[ln["sourceCharStart"]:ln["sourceCharEnd"]]
                        self.assertEqual(segment, ln["source_text"])
                        self.assertEqual(source.encode("utf-8")[ln["sourceByteStart"]:ln["sourceByteEnd"]].decode("utf-8"),
                                         ln["source_text"])

    def test_preamble_and_headerless_pages(self):
        parsed = json.loads((ROOT / "sources/transcriptions-v2.json").read_text())
        bezae = next(w for w in parsed["witnesses"] if w["witness"] == "bezae")
        p161 = next(p for p in bezae["pages"] if p["folio_display"] == "161v")
        self.assertEqual(p161["columns"][0]["lines"][0]["raw"], "ΜΕ Ο ΠΑΤΗΡ ΚΑΓΩ ΥΜΑΣ ΗΓΑΠΗΣΑ")
        self.assertEqual(p161["columns"][0]["preamble_lines"], 1)
        p197 = next(p for p in bezae["pages"] if p["folio_display"] == "197r")
        self.assertEqual(p197["columns"][0]["lines"][0]["raw"], "ΤΟΥ ΝΩΕ")
        p299 = next(p for p in bezae["pages"] if p["folio_display"] == "299r")
        self.assertTrue(p299["columns"][0]["synthesized_header"])
        self.assertEqual(len(p299["columns"][0]["lines"]), 33)
        self.assertEqual(p299["columns"][0]["preamble_lines"], 0)
        bnf = next(w for w in parsed["witnesses"] if w["witness"] == "bnf_grec17")
        for page in bnf["pages"]:
            self.assertGreaterEqual(len(page["columns"]), 1)
            self.assertEqual(page["columns"][0]["preamble_lines"], 0)

    def test_editorial_flags_and_greek_extended_training(self):
        self.assertEqual(tr.clean_training_label("Ἀβγ ΆΈ"), "Ἀβγ ΆΈ")
        self.assertEqual(tr.clean_training_label("Α[ΒΓ]Δ {Ε}"), "ΑΔ")
        self.assertEqual(tr.clean_training_label("ΜΝΗΜΟΝΕΥΕΤΕ ΤΗΣ ΓΥΝΑΙΚΟΣ { ΛΩΘ"), "ΜΝΗΜΟΝΕΥΕΤΕ ΤΗΣ ΓΥΝΑΙΚΟΣ ΛΩΘ")
        meta = tr.editorial_metadata("Α[ΒΓ] [---] {Ε} OM")
        self.assertEqual(meta["restorations"], ["[ΒΓ]"])
        self.assertEqual(meta["omissions"], ["[---]"])
        self.assertEqual(meta["uncertainSpans"], ["{Ε}"])
        self.assertEqual(meta["omTokens"], 1)
        self.assertFalse(meta["unmatchedBraces"])
        bad = tr.editorial_metadata("Α { Β")
        self.assertTrue(bad["unmatchedBraces"])
        parsed = json.loads((ROOT / "sources/transcriptions-v2.json").read_text())
        bezae = next(w for w in parsed["witnesses"] if w["witness"] == "bezae")
        om = next(p for p in bezae["pages"] if p["folio_display"] == "161v")
        self.assertTrue(any(ln["editorial"]["omTokens"] for ln in om["columns"][0]["lines"]))


if __name__ == "__main__":
    unittest.main()
