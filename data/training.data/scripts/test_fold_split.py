#!/usr/bin/env python3
"""Fold datasets must be disjoint by physical leaf and leave validation/test alone."""
from __future__ import annotations

from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
from fold_split import assemble_independent_dataset, fold_of, make_fold_dataset  # noqa: E402


def fixture():
    records = []
    for page, leaf in (("2r", 2), ("3r", 3), ("4r", 4), ("5r", 5), ("6r", 6), ("7r", 7)):
        for split in ("train", "validation", "test"):
            records.append({"id": f"bezae:{page}:{split}", "witness": "bezae",
                            "page": page, "split": split, "ocrLineIndex": 0, "trainingLabel": "alpha"})
    return {"records": records, "summary": {"bezae": {"pages": 6}}}


class FoldSplitTests(unittest.TestCase):
    def test_parity(self):
        self.assertEqual(fold_of("100v"), 0)
        self.assertEqual(fold_of("101v"), 1)
        self.assertEqual(fold_of("1r"), 1)

    def test_fold_datasets_disjoint_and_cover_train(self):
        base = fixture()
        fold0 = make_fold_dataset(base, 0)
        fold1 = make_fold_dataset(base, 1)
        train0 = {r["page"] for r in fold0["records"] if r["split"] == "train"}
        train1 = {r["page"] for r in fold1["records"] if r["split"] == "train"}
        self.assertEqual(train0, {"2r", "4r", "6r"})
        self.assertEqual(train1, {"3r", "5r", "7r"})
        self.assertTrue(train0.isdisjoint(train1))

    def test_validation_and_test_untouched(self):
        base = fixture()
        for fold in (0, 1):
            out = make_fold_dataset(base, fold)
            for split in ("validation", "test"):
                self.assertEqual(
                    sorted(r["id"] for r in out["records"] if r["split"] == split),
                    sorted(r["id"] for r in base["records"] if r["split"] == split))

    def test_rejects_bad_fold(self):
        with self.assertRaises(ValueError):
            make_fold_dataset(fixture(), 2)

    def test_assemble_keeps_only_own_fold(self):
        base = fixture()
        aligned0 = make_fold_dataset(base, 0)
        aligned1 = make_fold_dataset(base, 1)
        out = assemble_independent_dataset(base, [(0, aligned0), (1, aligned1)])
        self.assertEqual({r["page"] for r in out["records"] if r["split"] == "train"},
                         {"2r", "3r", "4r", "5r", "6r", "7r"})
        self.assertEqual(out["independentPool"]["trainLines"], 6)

    def test_assemble_rejects_stray_fold_record(self):
        base = fixture()
        aligned0 = make_fold_dataset(base, 0)
        aligned0["records"].append({"id": "stray", "witness": "bezae", "page": "3r",
                                    "split": "train", "ocrLineIndex": 0, "trainingLabel": "alpha"})
        with self.assertRaises(ValueError):
            assemble_independent_dataset(base, [(0, aligned0), (1, make_fold_dataset(base, 1))])

    def test_assemble_requires_both_folds(self):
        with self.assertRaises(ValueError):
            assemble_independent_dataset(fixture(), [(0, make_fold_dataset(fixture(), 0))])


if __name__ == "__main__":
    unittest.main()
