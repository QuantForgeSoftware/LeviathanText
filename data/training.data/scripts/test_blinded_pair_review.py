"""Model-free fixtures for the independent blinded candidate-pair audit."""
import copy
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest
from unittest import mock

from PIL import Image

import blinded_pair_review as review


class PairReviewTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.dataset_path = self.root / "work/dataset-v6/rebuilt/dataset.json"
        self.rejected_path = self.dataset_path.with_name("rejected.json")
        self.dataset_path.parent.mkdir(parents=True)
        (self.root / "sources").mkdir()
        self.write(self.root / "sources/transcriptions-v2.json", {"fixture": True})
        self.exceptions = {
            "schema": "leviathan-training-transcription-exceptions-v1",
            "source": {"sha256": review.file_hash(
                self.root / "sources/transcriptions-v2.json")},
            "exceptions": []}
        self.dataset = {"schema": "leviathan-training-dataset-v2",
                        "records": [], "pages": []}
        self.rejected = []
        manifest = {"images": []}
        for witness in review.WITNESSES:
            path = self.root / "images" / witness / "3v.jpg"
            path.parent.mkdir(parents=True)
            Image.new("RGB", (240, 1200), "#bbb39c").save(path)
            manifest["images"].append({
                "witness": witness, "canvasLabel": "3v",
                "width": 240, "height": 1200, "sha256": review.file_hash(path)})
            self.dataset["pages"].append({
                "witness": witness, "page": "3v", "split": "train",
                "image": str(path)})
            for index in range(110):
                common = {
                    "witness": witness, "page": "3v", "split": "train",
                    "bbox": [10, 10 + index * 10, 220, 17 + index * 10],
                    "rawReference": "Α [Β] Γ", "trainingLabel": "Α Γ",
                    "ocrText": "SECRET_TEACHER_OUTPUT",
                    "evidenceText": "SECRET_EVIDENCE",
                    "textCost": 0.93212345678, "capacityOk": True,
                    "id": f"SECRET_RECORD_{witness}_{index}"}
                self.dataset["records"].append(common)
                refused = {**common, "bbox": [12, 10 + index * 10, 221, 17 + index * 10],
                           "reason": "suspicious" if index < 30 else "split",
                           "image": str(path)}
                del refused["trainingLabel"]
                self.rejected.append(refused)
        self.write(self.root / "images/manifest.json", manifest)
        self.flush()

    def tearDown(self):
        self.temp.cleanup()

    @staticmethod
    def write(path, value):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(review.canonical(value))

    def flush(self):
        self.write(self.dataset_path, self.dataset)
        self.write(self.rejected_path, self.rejected)
        self.write(self.root / "sources/transcription-exceptions-v1.json",
                   self.exceptions)

    def build(self, name="package", count=3, seed=42, ambiguous=2):
        destination = self.root / name
        result = review.build(self.root, destination, seed, count, ambiguous)
        return destination, result, review.read_json(destination / "private-key.json")

    def export(self, package, key, items=None, judgment="correct", name="human.json"):
        items = key["binding"]["items"] if items is None else items
        path = self.root / name
        self.write(path, {
            "schema": review.EXPORT_SCHEMA, "buildId": key["buildId"],
            "judgments": [{"id": x["id"], "pairHash": x["pairHash"],
                           "judgment": judgment, "notes": ""}
                          for x in items]})
        return path

    def test_bundle_really_excludes_sensitive_fields_and_mixes_classes(self):
        package, prep, key = self.build()
        js = (package / "reviewer/bundle.js").read_text()
        payload = json.loads(js[len("window.PAIR_REVIEW = "):-2])
        self.assertEqual(set(payload), {"schema", "buildId", "items"})
        for item in payload["items"]:
            self.assertEqual(set(item), {
                "id", "image", "bbox", "visibleText", "pairHash"})
            self.assertEqual(item["visibleText"], "Α Γ")
            self.assertEqual(item["pairHash"], review.digest(
                {k: v for k, v in item.items() if k != "pairHash"}))
            self.assertRegex(item["image"], r"^assets/[0-9a-f]{24}\.png$")
        text = "\n".join(p.read_text() for p in (package / "reviewer").rglob("*")
                         if p.suffix in (".html", ".js"))
        for forbidden in ("SECRET", "ocrText", "evidenceText", "textCost",
                          "sourceClass", "stratum", "originalId", "reason",
                          "accepted", "rejected", "0.93212345678", str(self.root)):
            self.assertNotIn(forbidden, text)
        self.assertNotIn("innerHTML", text)
        classes = [x["sourceClass"] for x in key["binding"]["items"]]
        self.assertEqual(set(classes), {"accepted", "rejected"})
        self.assertGreater(sum(a != b for a, b in zip(classes, classes[1:])), 3)
        self.assertFalse((package / "reviewer/private-key.json").exists())
        for asset in (package / "reviewer/assets").glob("*.png"):
            with Image.open(asset) as image:
                self.assertEqual(image.info, {})
        self.assertEqual(prep["humanReview"], "pending")
        self.assertEqual(prep["trainingPairsExported"], 0)
        self.assertTrue(any(x["stratum"] == "ambiguous" for x in key["binding"]["items"]))
        review.validate_package(package / "private-key.json")

    def test_selection_and_assets_are_deterministic(self):
        sources = {p: review.file_hash(p) for p in self.root.rglob("*") if p.is_file()}
        one, _, key1 = self.build()
        two, _, key2 = self.build("second")
        self.assertEqual(key1, key2)
        self.assertEqual((one / "reviewer/bundle.js").read_bytes(),
                         (two / "reviewer/bundle.js").read_bytes())
        _, _, key3 = self.build("third", seed=43)
        self.assertNotEqual(key1["buildId"], key3["buildId"])
        self.assertNotEqual([x["position"] for x in key1["binding"]["items"]],
                            [x["position"] for x in key3["binding"]["items"]])
        self.assertEqual(sources, {p: review.file_hash(p) for p in sources})

    @unittest.skipUnless(shutil.which("node"), "Node is needed for offline UI smoke test")
    def test_offline_ui_renders_persists_and_exports_without_inferred_decisions(self):
        harness = r"""
const fs = require("node:fs"), vm = require("node:vm"), assert = require("node:assert/strict");
const html = fs.readFileSync(process.argv[1], "utf8");
const code = [...html.matchAll(/<script>([\s\S]*?)<\/script>/g)][0][1];
const local = new Map();
let exported;
function open() {
  const elements = new Map();
  function element(id) {
    if (!elements.has(id)) elements.set(id, {
      value: id === "zoom" ? "75" : "", checked: false, disabled: false, textContent: "",
      listeners: {}, addEventListener(event, fn) {this.listeners[event] = fn;},
      getContext() {return {scale(){}, drawImage(){}, strokeRect(){}};},
      click(){}, remove(){}
    });
    return elements.get(id);
  }
  const radios = ["correct", "incorrect", "uncertain"].map(value => {
    const radio = element(value); radio.value = value; return radio;
  });
  const pair = {id: "0123456789abcdef01234567", pairHash: "pair-hash",
    visibleText: "<img src=x onerror=alert(1)> Α", image: "assets/opaque.png", bbox: [1,2,30,40]};
  const data = {schema: "leviathan-blinded-pairs-v1", buildId: "opaque-build", items: [pair,
    {...pair, id: "abcdef0123456789abcdef01"}]};
  const context = {
    window: {PAIR_REVIEW: data}, document: {
      getElementById: element, querySelectorAll() {return radios;},
      createElement() {return {click(){}, remove(){}};},
      body: {appendChild(){}}
    },
    localStorage: {getItem:k=>local.get(k)||null, setItem:(k,v)=>local.set(k,v)},
    Image: class {naturalWidth=100; naturalHeight=60; set src(v){this.onload();}},
    Blob, URL: {createObjectURL(blob){exported=blob;return "blob:test";},revokeObjectURL(){}},
    setTimeout(fn){fn();}
  };
  vm.runInNewContext(code, context);
  return {element, radios};
}
(async () => {
  let ui = open();
  assert.equal(ui.element("text").textContent, "<img src=x onerror=alert(1)> Α");
  assert.equal(ui.element("progress").textContent, "1 / 2 · 0 judged");
  ui.element("export").listeners.click();
  assert.equal(JSON.parse(await exported.text()).judgments.length, 0);
  ui.radios[2].checked = true;
  ui.radios[2].listeners.change();
  ui.element("notes").value = "Illegible lower edge";
  ui.element("notes").listeners.input();
  ui = open();
  assert.equal(ui.radios[2].checked, true);
  assert.equal(ui.element("notes").value, "Illegible lower edge");
  ui.element("export").listeners.click();
  const result = JSON.parse(await exported.text());
  assert.equal(result.buildId, "opaque-build");
  assert.equal(result.judgments.length, 1);
  assert.equal(result.judgments[0].judgment, "uncertain");
  assert.equal(result.judgments[0].pairHash, "pair-hash");
  ui.element("unfinished").listeners.click();
  assert.equal(ui.element("progress").textContent, "2 / 2 · 1 judged");
})().catch(error => {console.error(error); process.exitCode=1;});
"""
        result = subprocess.run(
            [shutil.which("node"), "-e", harness,
             str(Path(review.__file__).with_suffix(".html"))],
            text=True, capture_output=True, timeout=20)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_incomplete_review_never_meets_gate_and_uncertain_not_correct(self):
        package, _, key = self.build(count=100, ambiguous=0)
        accepted = [x for x in key["binding"]["items"]
                    if x["witness"] == "bezae" and x["stratum"] == "accepted"]
        export = self.export(package, key, accepted[:98])
        result = review.report(package / "private-key.json", [export])
        row = result["witnesses"]["bezae"]["accepted"]
        self.assertEqual(row["correctOutOf100"], 98)
        self.assertEqual(row["precisionGate"], "pending")
        document = review.read_json(export)
        document["judgments"] += [
            {"id": x["id"], "pairHash": x["pairHash"],
             "judgment": "uncertain", "notes": "damaged"}
            for x in accepted[98:]]
        self.write(export, document)
        row = review.report(package / "private-key.json", [export])[
            "witnesses"]["bezae"]["accepted"]
        self.assertEqual(row["uncertain"], 2)
        self.assertEqual(row["correct"], 98)
        self.assertEqual(row["precisionGate"], "met")
        document["judgments"][0]["judgment"] = "incorrect"
        self.write(export, document)
        self.assertEqual(review.report(package / "private-key.json", [export])[
            "witnesses"]["bezae"]["accepted"]["precisionGate"], "not-met")

    def test_rejected_correct_only_means_potentially_recoverable(self):
        package, _, key = self.build()
        export = self.export(package, key)
        result = review.report(package / "private-key.json", [export])
        self.assertEqual(result["humanReview"], "complete")
        self.assertEqual(result["witnesses"]["trinity_o424"]["rejected"][
            "potentiallyRecoverable"], 3)
        self.assertEqual(result["trainingPairsExported"], 0)
        self.assertEqual(result["witnesses"]["bezae"]["accepted"]["precisionGate"],
                         "pending")

    def test_export_replacement_during_read_cannot_misbind_report_provenance(self):
        package, _, key = self.build()
        export = self.export(package, key)
        replacement = review.read_json(export)
        replacement["judgments"][0]["judgment"] = "incorrect"
        original_read = review.read_json
        output = self.root / "report.json"
        output.write_text("preserve previous report", encoding="utf-8")

        def replace_after_read(path):
            document = original_read(path)
            if Path(path) == export:
                self.write(export, replacement)
            return document

        with mock.patch.object(review, "read_json", side_effect=replace_after_read):
            with self.assertRaisesRegex(ValueError, "stale or missing source"):
                review.report(package / "private-key.json", [export], output)
        self.assertEqual(output.read_text(), "preserve previous report")
        result = review.report(package / "private-key.json", [export], output)
        self.assertEqual(sum(row["incorrect"] for witness in result["witnesses"].values()
                             for row in witness.values()), 1)

    def test_duplicate_wrong_and_stale_judgments_fail_without_output(self):
        package, _, key = self.build()
        export = self.export(package, key, key["binding"]["items"][:1])
        original = review.read_json(export)
        variants = []
        wrong = copy.deepcopy(original)
        wrong["buildId"] = "wrong"
        variants.append(wrong)
        wrong = copy.deepcopy(original)
        wrong["judgments"][0]["pairHash"] = "wrong"
        variants.append(wrong)
        wrong = copy.deepcopy(original)
        wrong["judgments"][0]["id"] = "unknown"
        variants.append(wrong)
        wrong = copy.deepcopy(original)
        wrong["judgments"] *= 2
        variants.append(wrong)
        wrong = copy.deepcopy(original)
        wrong["judgments"][0]["judgment"] = "maybe"
        variants.append(wrong)
        for variant in variants:
            with self.subTest(variant=variant):
                self.write(export, variant)
                output = self.root / "report.json"
                with self.assertRaises(ValueError):
                    review.report(package / "private-key.json", [export], output)
                self.assertFalse(output.exists())
        self.write(export, original)
        with self.assertRaises(ValueError):
            review.report(package / "private-key.json", [export, export])
        export.write_text('{"schema": 1, "schema": 2}')
        with self.assertRaises(ValueError):
            review.report(package / "private-key.json", [export])

    def test_stale_sources_images_and_bundle_fail(self):
        package, _, key = self.build()
        export = self.export(package, key)
        targets = [
            self.dataset_path, self.rejected_path,
            self.root / "images/bezae/3v.jpg",
            self.root / "sources/transcriptions-v2.json",
            self.root / "sources/transcription-exceptions-v1.json",
            package / "reviewer/bundle.js",
            next((package / "reviewer/assets").glob("*.png"))]
        for target in targets:
            with self.subTest(target=target):
                original = target.read_bytes()
                target.write_bytes(original + b" ")
                with self.assertRaises(ValueError):
                    review.report(package / "private-key.json", [export])
                target.write_bytes(original)
        (package / "reviewer/extra.json").write_text("{}")
        with self.assertRaises(ValueError):
            review.report(package / "private-key.json", [export])

    def test_unlocated_no_proposal_capacity_and_shortages_are_explicit(self):
        first = self.rejected[0]
        self.rejected = [
            {**first, "bbox": None},
            {**first, "rawReference": None},
            {**first, "rawReference": "[Α]"},
            first]
        self.dataset["records"][0]["capacityOk"] = False
        self.dataset["records"][1]["trainingLabel"] = ""
        self.flush()
        _, prep, _ = self.build()
        row = prep["selection"]["bezae"]["rejected"]
        self.assertEqual(row["unlocated"], 1)
        self.assertEqual(row["noProposal"], 2)
        self.assertEqual(row["unlocatedOrNoProposal"], 3)
        self.assertEqual(row["eligible"], 1)
        self.assertEqual(row["sampled"], 1)
        self.assertEqual(row["shortfall"], 2)
        self.assertEqual(prep["selection"]["bezae"]["accepted"]["notTrainable"], 2)
        self.assertFalse(prep["completeRequestedMainSample"])

    def test_heldout_leaf_mislabeled_train_is_rejected(self):
        self.dataset["records"][0]["page"] = "17v"
        self.flush()
        with self.assertRaisesRegex(ValueError, "held-out"):
            self.build()
        self.assertFalse((self.root / "package").exists())

    def test_invalid_box_is_separately_excluded(self):
        self.rejected[0]["bbox"] = [0, 1, 500, 4]
        self.flush()
        _, prep, _ = self.build()
        row = prep["selection"]["bezae"]["rejected"]
        self.assertEqual(row["invalidBbox"], 1)
        self.assertEqual(row["eligible"], 109)

    def test_source_exception_and_stale_exception_hash(self):
        self.exceptions["exceptions"] = [{
            "witness": "bezae", "page": {"canvasLabel": "3v"},
            "action": {"excludeFromPositivePairs": True}}]
        self.flush()
        _, prep, _ = self.build()
        self.assertEqual(prep["selection"]["bezae"]["accepted"]["sampled"], 0)
        self.assertEqual(prep["selection"]["bezae"]["accepted"]["sourceException"], 110)
        self.exceptions["source"]["sha256"] = "wrong"
        self.flush()
        with self.assertRaisesRegex(ValueError, "exception binding"):
            self.build("bad")

    def test_stale_image_build_is_atomic_and_preserves_previous_package(self):
        package, _, _ = self.build()
        old = (package / "private-key.json").read_bytes()
        with self.assertRaisesRegex(ValueError, "already exists"):
            self.build()
        self.assertEqual((package / "private-key.json").read_bytes(), old)
        image = self.root / "images/bezae/3v.jpg"
        image.write_bytes(image.read_bytes() + b"changed")
        with self.assertRaisesRegex(ValueError, "stale image"):
            self.build("bad")
        self.assertFalse((self.root / "bad").exists())
        self.assertFalse(list(self.root.glob(".bad.*")))

    def test_late_source_failure_cleans_staging_and_never_publishes_receipt(self):
        receipt = self.root / "receipt.json"
        with mock.patch.object(review, "verify_bindings",
                               side_effect=ValueError("changed while building")):
            with self.assertRaisesRegex(ValueError, "changed while building"):
                review.build(self.root, self.root / "bad", count=2,
                             receipt=receipt)
        self.assertFalse((self.root / "bad").exists())
        self.assertFalse(list(self.root.glob(".bad.*")))
        self.assertFalse(receipt.exists())

    def test_wrong_image_path_dimensions_and_private_key_fail(self):
        original = self.dataset["pages"][0]["image"]
        self.dataset["pages"][0]["image"] = str(self.root / "unrelated.jpg")
        self.flush()
        with self.assertRaisesRegex(ValueError, "image path"):
            self.build("wrong-path")
        self.dataset["pages"][0]["image"] = original
        self.flush()
        manifest_path = self.root / "images/manifest.json"
        manifest = review.read_json(manifest_path)
        manifest["images"][0]["width"] += 1
        self.write(manifest_path, manifest)
        with self.assertRaisesRegex(ValueError, "dimensions"):
            self.build("wrong-dimensions")
        manifest["images"][0]["width"] -= 1
        self.write(manifest_path, manifest)
        package, _, key = self.build()
        key["binding"]["seed"] += 1
        self.write(package / "private-key.json", key)
        with self.assertRaisesRegex(ValueError, "private key binding"):
            review.validate_package(package / "private-key.json")

    def test_destinations_cannot_mutate_sources_or_reveal_private_data(self):
        package, _, key = self.build()
        export = self.export(package, key)
        for output in (self.dataset_path, export,
                       package / "reviewer/report.json",
                       package / "private-key.json"):
            with self.subTest(output=output), self.assertRaises(ValueError):
                review.report(package / "private-key.json", [export], output)
        with self.assertRaises(ValueError):
            review.build(self.root, self.root / "bad", count=2,
                         receipt=self.dataset_path)
        self.assertFalse((self.root / "bad").exists())


if __name__ == "__main__":
    unittest.main()
