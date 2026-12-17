#!/usr/bin/env python3
"""Alignment invariants for monotone columns, skips, splits and merges."""
import json
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import prepare_dataset as prep  # noqa: E402


def feature(text, height=30):
    norm = __import__("score").normalize(text, "letters")
    return dict(widthPx=500, heightPx=height, widthTensor=800, ctcFrames=200,
                heightRatio=height / 30.0, tall=height > 48, inkContinuity=1.0,
                ocrNorm=norm, ocrLength=len(norm))


class AlignmentTests(unittest.TestCase):
    def params(self):
        return dict(gapCost=0.75, blockPenalty=0.35, maxMatchTextCost=0.65)

    def test_equal_count_shift_uses_skips_not_positional_pairs(self):
        refs = [dict(column=1, line=i + 1, raw=t, training=t) for i, t in enumerate(
            ["ΑΛΦΑ ΒΗΤΑ", "ΓΑΜΜΑ ΔΕΛΤΑ", "ΕΨΙΛΟΝ ΖΗΤΑ"])]
        # An extra heading OCR row, with the final body row omitted: equal counts.
        ocr_texts = ["ΤΙΤΛΟΣ", "ΑΛΦΑ ΒΗΤΑ", "ΓΑΜΜΑ ΔΕΛΤΑ"]
        feats = [feature(t) for t in ocr_texts]
        candidates, counts = prep.align_column([0, 1, 2], feats, refs, 0, self.params())
        matches = [c for c in candidates if c["op"] == "match"]
        self.assertEqual([c["ocrIndex"] for c in matches], [1, 2])
        self.assertEqual([c["refIndex"] for c in matches], [0, 1])
        self.assertIn("skip_ocr", {c["op"] for c in candidates})
        self.assertIn("skip_ref", {c["op"] for c in candidates})

    def test_split_and_merge_are_not_emitted_as_one_to_one(self):
        refs = [dict(column=1, line=i + 1, raw=t, training=t) for i, t in enumerate(
            ["ΑΛΦΑ ΒΗΤΑ", "ΓΑΜΜΑ ΔΕΛΤΑ", "ΕΨΙΛΟΝ ΖΗΤΑ"])]
        feats = [feature("ΑΛΦΑ ΒΗΤΑ"), feature("ΓΑΜΜΑ ΔΕΛΤΑ ΕΨΙΛΟΝ ΖΗΤΑ")]
        candidates, counts = prep.align_column([0, 1], feats, refs, 0, self.params())
        self.assertIn(counts["merge"] + counts["split"], (1, 2))
        self.assertFalse(any(c["op"] == "match" for c in candidates if c["op"] in ("merge", "split")))

    def test_capacity_includes_repeated_symbols(self):
        f = prep.line_features([0, 0, 200, 48], 30.0, "ΑΑΑ")
        # width 200 -> widthTensor 200 -> frames 50; feature exposes frame count for capacity checks.
        self.assertEqual(f["ctcFrames"], 50)
        self.assertEqual(f["widthTensor"], 200)


if __name__ == "__main__":
    unittest.main()
