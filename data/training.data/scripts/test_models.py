#!/usr/bin/env python3
"""Versioned package and training-only spacing model checks."""
import hashlib
import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


class VersionedModelTests(unittest.TestCase):
    def test_package_and_spacing_manifest_hashes(self):
        manifest = json.loads((ROOT / "models/versions.json").read_text())
        self.assertEqual(manifest["baseWeightsSha256"],
                         "ad92239e4c66096c833ae70c756529212adf10472fbe3ce1b558baa18a24006b")
        self.assertEqual(manifest["referenceSha256"], sha(ROOT / "sources/transcriptions-v2.json"))
        self.assertIn("v3", manifest["packages"])
        self.assertEqual(set(manifest["packages"]["v3"]), {"bezae"})
        for version, packages in manifest["packages"].items():
            self.assertIn(version, ("v1", "v2", "v3", "v4", "v6-experiments"))
            self.assertEqual(set(packages),
                             {"bezae", "bnf_grec17", "trinity_o424"} if version in ("v1", "v2", "v4") else
                             {"bezae-teacher-on-fold0", "bezae-teacher-on-fold1", "bezae-independent-600",
                              "bezae-combined-600-control", "bezae-combined-2000-control",
                              "bezae-combined-2000-contrast"} if version == "v6-experiments" else {"bezae"})
            for witness, entry in packages.items():
                descriptor = json.loads((ROOT / entry["descriptor"]).read_text())
                self.assertEqual(descriptor["modelId"], entry["modelId"])
                self.assertEqual(descriptor["weightsSha256"], entry["weightsSha256"])
                self.assertEqual(descriptor["trainingReceiptSha256"], entry["trainingReceiptSha256"])
                self.assertEqual(sha(ROOT / entry["receipt"]), entry["trainingReceiptSha256"])
                weights = ROOT / entry["path"] / "adapted-nomikos.onnx"
                if weights.exists():
                    self.assertEqual(sha(weights), entry["weightsSha256"])
        self.assertNotEqual(manifest["packages"]["v1"]["bezae"]["modelId"],
                            manifest["packages"]["v2"]["bezae"]["modelId"])
        model_ids = [entry["modelId"] for packages in manifest["packages"].values()
                     for entry in packages.values()]
        self.assertEqual(len(model_ids), len(set(model_ids)), "modelIds must be unique")
        for witness, entry in manifest["packages"]["v4"].items():
            self.assertEqual(entry["seed"], 20261217)
            self.assertTrue((ROOT / entry["fitRun"] / "fit-frozen.json").exists())
            self.assertEqual(len(entry["datasetSha256"]), 64)

    def test_two_training_only_spacing_models(self):
        manifest = json.loads((ROOT / "models/versions.json").read_text())
        self.assertEqual(set(manifest["wordSpacing"]), {"bezae", "bnf_grec17"})
        for witness, entry in manifest["wordSpacing"].items():
            path = ROOT / entry["path"]
            self.assertEqual(sha(path), entry["sha256"])
            model = json.loads(path.read_text())
            self.assertEqual(model["formatVersion"], 1)
            self.assertEqual(model["additionThreshold"], 0.70)
            self.assertEqual(model["removalThreshold"], 0.15)
            self.assertEqual(model["lexicon"], {})
            self.assertEqual(len(model["features"]), entry["features"])
            self.assertEqual(len(model["weights"]), entry["weights"])
            self.assertEqual(len(set(model["features"].values())), len(model["weights"]))
            self.assertEqual(set(model["features"].values()), set(range(len(model["weights"]))))
        self.assertTrue(manifest["fittingRecipe"]["trainingOnly"])
        self.assertTrue((ROOT / manifest["fittingRecipe"]["script"]).exists())


if __name__ == "__main__":
    unittest.main()
