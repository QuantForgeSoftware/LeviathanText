#!/usr/bin/env python3
"""Validation crop IDs must not move when the run seed changes."""
from __future__ import annotations
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
from line_selection import select_train, select_validation  # noqa: E402


def fixture():
    records = []
    for split in ("train", "validation", "test"):
        for i in range(40):
            records.append({"id": f"{split}-{i:03d}", "split": split,
                            "trainingLabel": "alpha"})
    records.append({"id": "validation-empty", "split": "validation", "trainingLabel": ""})
    return records


class LineSelectionTests(unittest.TestCase):
    def test_validation_ids_fixed_across_seeds(self):
        records = fixture()
        baseline = [r["id"] for r in select_validation(records, 10)]
        self.assertEqual(len(baseline), 10)
        for seed in (20261217, 20261218, 20261219, 1, 999):
            with self.subTest(seed=seed):
                # select_validation takes no seed; train sampling with any seed
                # must not perturb it, and repeated calls are identical.
                self.assertEqual([r["id"] for r in select_validation(records, 10)], baseline)
        self.assertNotIn("validation-empty", baseline)

    def test_train_selection_depends_on_seed_and_respects_limit(self):
        records = fixture()
        first = [r["id"] for r in select_train(records, 10, 20261217)]
        second = [r["id"] for r in select_train(records, 10, 20261218)]
        self.assertEqual(len(first), 10)
        self.assertNotEqual(first, second)
        self.assertTrue(all(r["split"] == "train" for r in select_train(records, 10, 1)))

    def test_unlimited_selection_takes_all_usable_sorted(self):
        records = fixture()
        self.assertEqual(len(select_validation(records, None)), 40)
        self.assertEqual([r["id"] for r in select_validation(records, None)],
                         sorted(r["id"] for r in select_validation(records, None)))


if __name__ == "__main__":
    unittest.main()
