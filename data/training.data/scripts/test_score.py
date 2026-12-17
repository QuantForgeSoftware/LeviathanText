#!/usr/bin/env python3
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import score  # noqa: E402


class ScoreTests(unittest.TestCase):
    def test_profiles(self):
        self.assertEqual(score.normalize("ἈΒΓ ς", "letters"), "αβγσ")
        self.assertEqual(score.normalize("ΑΒΓ ς", "letters_and_spaces"), "αβγ σ")
        self.assertEqual(score.normalize("Α  Β", "letters_and_spaces"), "α β")
        self.assertEqual(score.normalize("Α  Β", "letters"), "αβ")
        self.assertEqual(score.normalize("[ΑΒ]", "letters"), "αβ")
        self.assertEqual(score.normalize("e\u0301", "strict"), "\u00e9")

    def test_full_text_unicode_casefold_recipe(self):
        # Matches TextComparison: NFC -> Unicode default full case fold -> NFC; keeps marks/spaces/punctuation/newlines.
        self.assertEqual(score.normalize("Straße ΟΣ\n[ΑΒ]!", "full_text"), "strasse οσ\n[αβ]!")
        self.assertEqual(score.normalize("ΟΣ", "full_text"), "οσ")
        self.assertEqual(score.normalize("ᾈ", "full_text"), "ἀι")
        self.assertEqual(score.normalize("A  B", "full_text"), "a  b")
        self.assertEqual(score.normalize("A\nB", "full_text"), "a\nb")

    def test_distance(self):
        self.assertEqual(score.distance("", "abc"), 3)
        self.assertEqual(score.distance("abc", "abc"), 0)
        self.assertEqual(score.distance("kitten", "sitting"), 3)
        self.assertEqual(score.distance("αβγ", "αβγ"), 0)

    def test_score_cer(self):
        row = score.score("ΑΒΓ Δ", "αβγδ")["letters"]
        self.assertEqual(row["edits"], 0)
        self.assertEqual(row["reference"], 4)
        self.assertEqual(row["cer"], 0.0)
        strict = score.score("ΑΒΓ", "αβγ")["strict"]
        self.assertEqual(strict["edits"], 3)

    def test_pool(self):
        rows = [score.score("αβ", "αβ"), score.score("γδ", "γε")]
        pooled = score.pool(rows)
        self.assertEqual(pooled["letters"]["edits"], 1)
        self.assertEqual(pooled["letters"]["reference"], 4)
        self.assertEqual(pooled["letters"]["cer"], 0.25)


if __name__ == "__main__":
    unittest.main()
