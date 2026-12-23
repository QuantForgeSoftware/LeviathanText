#!/usr/bin/env python3
"""Contrast variation must be deterministic, bounded, and shape-preserving."""
from __future__ import annotations

from pathlib import Path
import sys
import unittest

import torch

sys.path.insert(0, str(Path(__file__).resolve().parent))
from fine_tune import apply_contrast, contrast_factor  # noqa: E402


class ContrastAugmentationTests(unittest.TestCase):
    def test_factor_deterministic_and_bounded(self):
        for record_id in ("bezae:100v:0001", "bezae:101v:0010", "x"):
            value = contrast_factor(20261217, record_id)
            self.assertEqual(value, contrast_factor(20261217, record_id))
            self.assertGreaterEqual(value, 0.55)
            self.assertLessEqual(value, 1.45)

    def test_factor_varies_by_record_and_seed(self):
        self.assertNotEqual(contrast_factor(20261217, "a"), contrast_factor(20261217, "b"))
        self.assertNotEqual(contrast_factor(20261217, "a"), contrast_factor(20261218, "a"))

    def test_identity_factor_returns_input(self):
        image = torch.randint(0, 256, (1, 8, 48, 1), dtype=torch.uint8)
        self.assertIs(apply_contrast(image, 1.0), image)

    def test_contrast_increases_spread_and_preserves_shape(self):
        image = torch.full((1, 8, 48, 1), 128, dtype=torch.uint8)
        image[:, 4:, :, :] = 200
        image[:, :4, :, :] = 56
        out = apply_contrast(image, 1.4)
        self.assertEqual(out.shape, image.shape)
        self.assertEqual(out.dtype, torch.uint8)
        self.assertGreater(float(out.float().std()), float(image.float().std()))
        self.assertLessEqual(int(out.max()), 255)
        self.assertGreaterEqual(int(out.min()), 0)

    def test_contrast_compresses_spread(self):
        image = torch.zeros((1, 8, 48, 1), dtype=torch.uint8)
        image[:, 4:, :, :] = 255
        out = apply_contrast(image, 0.55)
        self.assertGreater(float(out.float().min()), 0.0)
        self.assertLess(float(out.float().max()), 255.0)


if __name__ == "__main__":
    unittest.main()
