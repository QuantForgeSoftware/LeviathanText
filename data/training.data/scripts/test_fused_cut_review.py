"""Synthetic approvals here are test fixtures only, never real review receipts."""
import copy
import json
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import unittest
from unittest.mock import patch

from PIL import Image

import fused_cut_review as review


class FusedCutReviewTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        for name in ("sources", "results/v6", "images/test", "work/sheets"):
            (self.root / name).mkdir(parents=True)
        self.original = self.root / "original.txt"
        self.original.write_text("synthetic transcription\n", encoding="utf-8")
        self.transcription = self.root / "sources/transcriptions-v2.json"
        rows = [{"raw": "[TOP]", "training": "TOP", "visible_training": "T",
                 "sourceByteStart": 0, "sourceByteEnd": 5},
                {"raw": "BOTTOM", "training": "BOTTOM", "visible_training": "BOTTOM"}]
        review.write_json(self.transcription, {"witnesses": [{
            "witness": "test", "source_file": "original.txt",
            "source_sha256": review.file_hash(self.original), "pages": [{
                "folio_key": "1r", "columns": [{"column": 1, "lines": rows}]}]}]})
        self.scan = self.root / "images/test/1r.png"
        image = Image.new("RGB", (20, 30), "white")
        image.putpixel((3, 4), (20, 30, 40))
        image.save(self.scan)
        self.sheet = self.root / "work/sheets/card.png"
        image.save(self.sheet)
        self.evidence = self.root / "results/v6/fused-cut-review.json"
        self.row = dict(witness="test", page="1r", split="train", reason="split",
                        ocrLineIndex=0, refLineIndex=0, bbox=[2, 3, 18, 25],
                        image=str(self.scan), refRows=[
                            {"column": 1, "raw": r["raw"], "training": r["training"]} for r in rows],
                        proposedCuts=[10], cutBoxes=[[0, 1, [2, 3, 18, 13], [2, 13, 18, 25], 10]],
                        cutResults=[dict(cutY=13, offset=10, topBox=[2, 3, 18, 13],
                                         bottomBox=[2, 13, 18, 25])],
                        sheetPath="work/sheets/card.png", sheetSha256=review.file_hash(self.sheet))
        self.evidence_data = dict(schema="fused-cut-review-v1", candidates=1,
                                  sourceSha256=review.file_hash(self.transcription), rows=[self.row])
        review.write_json(self.evidence, self.evidence_data)
        self.bundle = self.root / "work/bundle"
        self.output = self.root / "work/export"
        self.receipt = self.root / "work/receipt.json"

    def prepare(self):
        return review.prepare(self.root, self.bundle)

    def approval(self):
        body, _ = review.verify(self.bundle)
        decision = dict(proposalId=body["proposals"][0]["proposalId"], decision="approve", cutY=13,
                        topLabel="HUMAN CORRECTION", bottomLabel="BOTTOM",
                        scanVerified=True, topLabelVerified=True, bottomLabelVerified=True)
        receipt = dict(schema=review.SCHEMA, bundleId=body["bundleId"],
                       reviewer="synthetic test only", decisions=[decision])
        review.write_json(self.receipt, receipt)
        return receipt

    def test_prepare_deterministic_and_no_approvals(self):
        first = self.prepare()
        second = review.prepare(self.root, self.root / "work/second")
        self.assertEqual(first, second)
        body, approvals = review.verify(self.bundle)
        self.assertEqual(approvals, [])
        self.assertEqual(body["proposals"][0]["suggestedLabels"], ["T", "BOTTOM"])
        self.assertIn("Full source scan", (self.bundle / "review.html").read_text())
        self.assertNotIn("__BUNDLE__", (self.bundle / "review.html").read_text())

    @unittest.skipUnless(shutil.which("node"), "Node.js unavailable for offline form logic test")
    def test_offline_form_explicit_approval_and_invalidation(self):
        self.prepare()
        html = (self.bundle / "review.html").read_text()
        script = re.search(r"<script>(.*?)</script>", html, re.S)[1]
        harness = r"""
const vm=require("node:vm"),fs=require("node:fs"),assert=require("node:assert/strict");
class Element {
  constructor(){this.value="";this.checked=false;this.children=[];this.textContent="";}
  append(...items){this.children.push(...items);}
  replaceChildren(){this.children=[];}
  getContext(){return {clearRect(){},drawImage(){},strokeRect(){},beginPath(){},moveTo(){},lineTo(){},stroke(){}};}
  click(){}
}
const elements=new Map(),get=id=>{if(!elements.has(id))elements.set(id,new Element());return elements.get(id);};
const sandbox={
  document:{getElementById:get,createElement:()=>new Element(),createTextNode:s=>s,
    querySelector:()=>get("cuts").children.flatMap(e=>e.children).find(e=>e.checked)||null},
  window:{addEventListener(){}},
  Image:class{set src(value){this.onload();}},
  Blob:class{constructor(parts){sandbox.download=parts.join("");}},
  URL:{createObjectURL:()=>"blob:test",revokeObjectURL(){}},
  setTimeout:fn=>fn()
};
vm.createContext(sandbox);vm.runInContext(fs.readFileSync(0,"utf8"),sandbox);
const evaluate=code=>vm.runInContext(code,sandbox);
assert.equal(evaluate("decisions.size"),0);
get("approve").onclick();assert.equal(evaluate("decisions.size"),0);
const cut=get("cuts").children[0].children[0];cut.checked=true;cut.onchange();
for(const id of ["scanVerified","topVerified","bottomVerified"])get(id).checked=true;
get("approve").onclick();assert.equal(evaluate("decisions.size"),1);
get("topLabel").value="CORRECTED";get("topLabel").oninput();
assert.equal(evaluate("decisions.size"),0);assert.equal(get("topVerified").checked,false);
for(const id of ["scanVerified","topVerified","bottomVerified"])get(id).checked=true;
get("approve").onclick();assert.equal(evaluate("decisions.size"),1);
cut.onchange();
assert.equal(evaluate("decisions.size"),0);
for(const id of ["scanVerified","topVerified","bottomVerified"])assert.equal(get(id).checked,false);
for(const id of ["scanVerified","topVerified","bottomVerified"])get(id).checked=true;
get("approve").onclick();get("reviewer").value="Synthetic test only";get("download").onclick();
const receipt=JSON.parse(sandbox.download);
assert.equal(receipt.decisions.length,1);
assert.equal(receipt.decisions[0].topLabel,"CORRECTED");
assert.equal(receipt.decisions[0].scanVerified,true);
for(const invalid of ["two\nrows","two\u0085rows","hidden\u0080control","two\u2028rows"]){
  get("topLabel").value=invalid;get("topLabel").oninput();
  for(const id of ["scanVerified","topVerified","bottomVerified"])get(id).checked=true;
  get("approve").onclick();assert.equal(evaluate("decisions.size"),0);
  assert.match(get("message").textContent,/one line without control characters/);
}
get("reject").onclick();assert.equal(evaluate("[...decisions.values()][0].decision"),"reject");
assert.equal(evaluate("'cutY' in [...decisions.values()][0]"),false);
get("clear").onclick();assert.equal(evaluate("decisions.size"),0);
"""
        result = subprocess.run(["node", "-e", harness], input=script, text=True,
                                capture_output=True)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_verified_correction_exports_exact_pixels_and_labels(self):
        self.prepare()
        receipt = self.approval()
        # Both composed and decomposed Greek must survive without normalization.
        receipt["decisions"][0]["topLabel"] = "ἄνθρωπος α\u0301"
        # A human download's exact bytes, including formatting, are provenance.
        receipt_bytes = json.dumps(receipt, ensure_ascii=False, separators=(",", ":")).encode()
        self.receipt.write_bytes(receipt_bytes)
        self.assertEqual(review.export(self.bundle, self.receipt, self.output)["pairs"], 2)
        manifest = review.load(self.output / "manifest.json")
        self.assertEqual(len(list(self.output.glob("*"))), 6)
        self.assertEqual((self.output / "receipt.json").read_bytes(), receipt_bytes)
        self.assertEqual(review.file_hash(self.output / "receipt.json"), manifest["receiptSha256"])
        for pair in manifest["pairs"]:
            with Image.open(self.scan) as original, Image.open(self.output / pair["image"]) as crop:
                self.assertEqual(crop.tobytes(), original.crop(pair["bbox"]).tobytes())
            self.assertEqual((self.output / pair["text"]).read_text(), pair["label"] + "\n")
            self.assertEqual(review.file_hash(self.output / pair["image"]), pair["imageSha256"])
            self.assertEqual(review.file_hash(self.output / pair["text"]), pair["textSha256"])
        self.assertTrue(manifest["pairs"][0]["labelChanged"])
        self.assertFalse(manifest["pairs"][1]["labelChanged"])
        with self.assertRaises(ValueError):
            review.export(self.bundle, self.receipt, self.output)

    def test_receipt_change_during_initial_validation_never_mixes_labels_and_receipt(self):
        self.prepare()
        receipt = self.approval()
        original_verify = review.verify
        calls = []

        def change_after_validation(*args, **kwargs):
            result = original_verify(*args, **kwargs)
            calls.append(1)
            if len(calls) == 1:
                receipt["decisions"][0]["topLabel"] = "NEW HUMAN LABEL"
                review.write_json(self.receipt, receipt)
            return result

        with patch.object(review, "verify", side_effect=change_after_validation):
            with self.assertRaisesRegex(ValueError, "receipt changed"):
                review.export(self.bundle, self.receipt, self.output)
        self.assertFalse(self.output.exists())
        self.assertEqual(list((self.root / "work").glob(".*partial-*")), [])
        review.export(self.bundle, self.receipt, self.output)  # fresh retry is consistent
        manifest = review.load(self.output / "manifest.json")
        self.assertEqual(manifest["pairs"][0]["label"], "NEW HUMAN LABEL")

    def test_invalid_receipts(self):
        self.prepare()
        base = self.approval()

        def set_manual_split(receipt, endpoints):
            decision = receipt["decisions"][0]
            decision.pop("cutY")
            decision["splitY"] = endpoints

        changes = [
            lambda r: r.update(bundleId="stale"),
            lambda r: r.update(reviewer=" "),
            lambda r: r["decisions"].append(copy.deepcopy(r["decisions"][0])),
            lambda r: r["decisions"][0].update(proposalId="unknown"),
            lambda r: r["decisions"][0].update(cutY=14),
            lambda r: r["decisions"][0].update(cutY=13.0),
            lambda r: r["decisions"][0].update(splitY=[13, 14]),
            lambda r: set_manual_split(r, [-1, 14]),
            lambda r: set_manual_split(r, [13, True]),
            lambda r: r["decisions"][0].update(topLabel=" "),
            lambda r: r["decisions"][0].update(bottomLabel="two\nrows"),
            lambda r: r["decisions"][0].update(bottomLabel="two\u0085rows"),
            lambda r: r["decisions"][0].update(topLabel="hidden\u0080control"),
            lambda r: r["decisions"][0].update(bottomLabel="two\u2028rows"),
            lambda r: r["decisions"][0].update(scanVerified=False),
            lambda r: r["decisions"][0].update(topLabelVerified=1),
            lambda r: r["decisions"][0].update(bottomLabelVerified=False),
            lambda r: r["decisions"][0].update(decision="reject"),
        ]
        for change in changes:
            receipt = copy.deepcopy(base)
            change(receipt)
            review.write_json(self.receipt, receipt)
            with self.subTest(receipt=receipt), self.assertRaises(ValueError):
                review.export(self.bundle, self.receipt, self.output)
            self.assertFalse(self.output.exists())

    def test_manual_sloped_split_exports_both_halves(self):
        self.prepare()
        receipt = self.approval()
        decision = receipt["decisions"][0]
        decision.pop("cutY")
        decision["splitY"] = [12, 15]
        review.write_json(self.receipt, receipt)
        self.assertEqual(review.export(self.bundle, self.receipt, self.output)["pairs"], 2)
        manifest = review.load(self.output / "manifest.json")
        with Image.open(self.scan) as scan:
            for pair in manifest["pairs"]:
                self.assertEqual(pair["splitY"], [12, 15])
                self.assertNotIn("cutY", pair)
                left, top, right, bottom = pair["sourceBox"]
                upper = pair["half"] == "top"
                with Image.open(self.output / pair["image"]) as crop:
                    self.assertEqual(crop.size, (right-left, 15-top if upper else bottom-12))
                    self.assertEqual(crop.getpixel((0, 0)),
                                     (255, 255, 255) if upper else scan.convert("RGB").getpixel((left, 12)))
                    self.assertEqual(crop.getpixel((right-left-1, 0)),
                                     scan.convert("RGB").getpixel((right-1, top if upper else 15)))

    def test_tilted_outer_edges_export_constant_height_crops(self):
        self.prepare()
        receipt = self.approval()
        decision = receipt["decisions"][0]
        decision.pop("cutY")
        decision.update(splitY=[12, 15], cropPadding=[5, 4])
        review.write_json(self.receipt, receipt)
        self.assertEqual(review.export(self.bundle, self.receipt, self.output)["pairs"], 2)
        manifest = review.load(self.output / "manifest.json")
        with Image.open(self.scan) as scan:
            source = scan.convert("RGB")
            for pair in manifest["pairs"]:
                self.assertEqual(pair["cropPadding"], [5, 4])
                left, _, right, _ = pair["sourceBox"]
                upper = pair["half"] == "top"
                height = 5 if upper else 4
                with Image.open(self.output / pair["image"]) as crop:
                    self.assertEqual(crop.size, (right - left, height))
                    for x, split in [(left, 12), (right - 1, 15)]:
                        source_y = split - height if upper else split
                        self.assertEqual(crop.getpixel((x-left, 0)), source.getpixel((x, source_y)))
        decision["cropPadding"][0] = 13
        review.write_json(self.receipt, receipt)
        with self.assertRaisesRegex(ValueError, "outside the source image"):
            review.verify(self.bundle, self.receipt)

    def test_three_point_crop_follows_noncollinear_middle(self):
        from PIL import Image
        scan = Image.new("RGB", (11, 20))
        for y in range(scan.height):
            for x in range(scan.width):
                scan.putpixel((x, y), (y, x, 0))
        crop = review.split_crop(scan, [0, 0, 11, 20], [7, 11, 8], "bottom", [3, 3])
        self.assertEqual(crop.size, (11, 3))
        self.assertEqual([crop.getpixel((x, 0))[0] for x in [0, 5, 10]], [7, 11, 8])

    def test_reject_defer_and_empty_receipt_do_not_export(self):
        self.prepare()
        receipt = self.approval()
        pid = receipt["decisions"][0]["proposalId"]
        for kind in ("reject", "defer", None):
            receipt["decisions"] = [] if kind is None else [dict(proposalId=pid, decision=kind)]
            review.write_json(self.receipt, receipt)
            self.assertEqual(review.verify(self.bundle, self.receipt)[1], [])
            with self.assertRaises(ValueError):
                review.export(self.bundle, self.receipt, self.output)

    def test_stale_every_source_and_asset(self):
        self.prepare()
        body, _ = review.verify(self.bundle)
        paths = [Path(s["path"]) for s in body["sources"]]
        paths += [self.bundle / body["proposals"][0]["scan"]["asset"]]
        for path in paths:
            old = path.read_bytes()
            try:
                path.write_bytes(old + b"stale")
                with self.subTest(path=path), self.assertRaises((ValueError, json.JSONDecodeError)):
                    review.verify(self.bundle)
            finally:
                path.write_bytes(old)

    def test_bundle_tampering(self):
        self.prepare()
        path = self.bundle / "bundle.json"
        body = review.load(path)
        body["proposals"][0]["bbox"][0] = 0
        review.write_json(path, body)
        with self.assertRaises(ValueError):
            review.verify(self.bundle)
        body["bundleId"] = review.digest({k: v for k, v in body.items() if k != "bundleId"})
        review.write_json(path, body)
        with self.assertRaises(ValueError):
            review.verify(self.bundle)

    def test_reject_bad_proposals_before_any_output(self):
        base = copy.deepcopy(self.evidence_data)
        changes = [
            lambda e: e["rows"][0].update(split="test"),
            lambda e: e["rows"][0].update(page="17r"),
            lambda e: e["rows"][0].update(bbox=[0, 0, 40, 50]),
            lambda e: e["rows"][0]["cutResults"][0].update(topBox=[-1, 3, 18, 13]),
            lambda e: e["rows"][0]["cutResults"][0].update(offset=11),
            lambda e: e["rows"][0].update(proposedCuts=[11]),
            lambda e: e["rows"][0].update(cutBoxes=[]),
            lambda e: e["rows"][0].update(refLineIndex=-1),
            lambda e: e["rows"][0]["refRows"][0].update(raw="not source"),
            lambda e: e.update(candidates=2, rows=e["rows"] * 2),
        ]
        for change in changes:
            evidence = copy.deepcopy(base)
            change(evidence)
            review.write_json(self.evidence, evidence)
            with self.subTest(evidence=evidence), self.assertRaises((ValueError, KeyError)):
                self.prepare()
            self.assertFalse(self.bundle.exists())

    def test_partial_prepare_and_export_clean_up(self):
        with patch.object(review.shutil, "copyfile", side_effect=OSError("injected copy failure")):
            with self.assertRaises(OSError):
                self.prepare()
        self.assertFalse(self.bundle.exists())
        self.assertEqual(list((self.root / "work").glob(".*partial-*")), [])
        self.prepare()
        self.approval()
        original_save = Image.Image.save
        calls = []

        def failing_save(image, *args, **kwargs):
            calls.append(1)
            if len(calls) == 2:
                raise OSError("injected second crop failure")
            return original_save(image, *args, **kwargs)

        with patch.object(Image.Image, "save", new=failing_save):
            with self.assertRaises(OSError):
                review.export(self.bundle, self.receipt, self.output)
        self.assertFalse(self.output.exists())
        self.assertEqual(list((self.root / "work").glob(".*partial-*")), [])
        review.export(self.bundle, self.receipt, self.output)  # retry succeeds

    def test_atomic_no_replace_race(self):
        output = self.root / "race"

        def writer(stage):
            (stage / "complete").write_text("complete")
            output.mkdir()  # competing publisher, even empty directories must survive

        with self.assertRaises(OSError):
            review.atomic_directory(output, writer)
        self.assertEqual(list(output.iterdir()), [])
        self.assertEqual(list(self.root.glob(".*partial-*")), [])

    def test_publication_failure_and_source_change_leave_no_output(self):
        self.prepare()
        self.approval()
        with patch.object(review, "publish", side_effect=OSError("publish failure")):
            with self.assertRaises(OSError):
                review.export(self.bundle, self.receipt, self.output)
        self.assertFalse(self.output.exists())
        original_save = Image.Image.save

        def change_source(image, *args, **kwargs):
            result = original_save(image, *args, **kwargs)
            self.original.write_text("changed during export")
            return result

        with patch.object(Image.Image, "save", new=change_source):
            with self.assertRaises(ValueError):
                review.export(self.bundle, self.receipt, self.output)
        self.assertFalse(self.output.exists())
        self.assertEqual(list((self.root / "work").glob(".*partial-*")), [])

    def test_protected_destinations_and_duplicate_keys(self):
        self.prepare()
        self.approval()
        for path in (self.bundle / "nested", self.root / "images/new", self.scan,
                     self.root / "results/new", self.root / "work/sheets/nested"):
            with self.subTest(path=path), self.assertRaises(ValueError):
                review.export(self.bundle, self.receipt, path)
        self.receipt.write_text('{"schema": 1, "schema": 2}')
        with self.assertRaises(ValueError):
            review.load(self.receipt)


if __name__ == "__main__":
    unittest.main()
