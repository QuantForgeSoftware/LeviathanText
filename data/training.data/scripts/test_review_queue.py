#!/usr/bin/env python3
"""Source-only, model-free regression tests for the timed OCR review queue."""
from __future__ import annotations

import copy
import hashlib
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest import mock
import xml.etree.ElementTree as ET

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import review_queue as queue  # noqa: E402


def row(y=10, text="abc", confidence=.8, count=3, left=10, right=90):
    return dict(bbox=[left, y, right, y + 10], text=text,
                confidence=confidence, confidenceCount=count)


class ReviewFixture(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.images = self.root / "images"
        self.ocr = self.root / "ocr"
        self.layouts = self.root / "layouts"
        self.output = self.root / "review"

    def add_page(self, label, lines=None, witness="w", mode="segment", groups=None):
        image = self.images / witness / f"{label}.jpg"
        image.parent.mkdir(parents=True, exist_ok=True)
        Image.new("RGB", (240, 240), "white").save(image)
        ocr = self.ocr / witness / f"{label}.json"
        ocr.parent.mkdir(parents=True, exist_ok=True)
        doc = dict(mode=mode, lines=[row()] if lines is None else lines,
                   imageSha256=hashlib.sha256(image.read_bytes()).hexdigest())
        ocr.write_text(json.dumps(doc), encoding="utf-8")
        if groups is not None:
            self.write_layout(label, groups, witness)
        return image, ocr

    def write_layout(self, label, groups, witness="w", width=240, height=240):
        path = self.layouts / witness / f"{label}.page.xml"
        path.parent.mkdir(parents=True, exist_ok=True)
        root = ET.Element("PcGts", xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15")
        page = ET.SubElement(root, "Page", imageFilename=f"{label}.jpg",
                             imageWidth=str(width), imageHeight=str(height))
        for index, boxes in enumerate(groups):
            region = ET.SubElement(page, "TextRegion", id=f"r{index}")
            for line_index, bounds in enumerate(boxes):
                left, top, right, bottom = bounds
                line = ET.SubElement(region, "TextLine", id=f"r{index}l{line_index}")
                ET.SubElement(line, "Coords", points=f"{left},{top} {right},{top} {right},{bottom} {left},{bottom}")
        ET.ElementTree(root).write(path, encoding="utf-8", xml_declaration=True)
        return path

    def write_receipt(self, label, witness="w", **overrides):
        image = self.images / witness / f"{label}.jpg"
        ocr = self.ocr / witness / f"{label}.json"
        receipt = dict(status="ok", outputSha256=hashlib.sha256(ocr.read_bytes()).hexdigest(),
                       imageSha256=hashlib.sha256(image.read_bytes()).hexdigest())
        receipt.update(overrides)
        path = self.ocr / "_records" / witness / f"{label}.json"
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps(receipt), encoding="utf-8")
        return path

    def build(self, **kwargs):
        options = dict(ocr_root=self.ocr, images_root=self.images, layout_root=None,
                       splits=["train"], witnesses=None, seed="regression-seed",
                       seconds=60, output_dir=self.output)
        options.update(kwargs)
        return queue.build_bundle(**options)

    @staticmethod
    def rebind(bundle):
        bundle["bundleId"] = queue.digest({k: v for k, v in bundle.items() if k != "bundleId"})


class BuildTests(ReviewFixture):
    def test_build_is_repeatable_and_binds_exact_source_bytes(self):
        self.add_page("001r", [row(text="ἄλφα"), row(40, "βῆτα", .1)])
        self.add_page("002v", [])
        first, second = self.build(), self.build()
        self.assertEqual(first, second)
        self.assertEqual(first["bundleId"], queue.digest(
            {k: v for k, v in first.items() if k != "bundleId"}))
        self.assertEqual([t["id"] for t in first["tasks"]],
                         [t["id"] for t in second["tasks"]])
        for page in first["pages"]:
            for role in ("image", "ocr"):
                source = Path(page[role]["path"])
                self.assertEqual(page[role]["sha256"], hashlib.sha256(source.read_bytes()).hexdigest())
        queue.verify_bundle(first)
        self.assertFalse(first["policy"]["referenceTextRead"])
        self.assertFalse(first["policy"]["autoTrainingExport"])

    def test_task_id_changes_when_source_bytes_change(self):
        self.add_page("001r")
        _, path = self.add_page("002r")
        first = self.build()
        doc = json.loads(path.read_text())
        doc["lines"][0]["text"] = "changed OCR"
        path.write_text(json.dumps(doc), encoding="utf-8")
        second = self.build()
        before = {t["pageId"]: t["id"] for t in first["tasks"]}
        after = {t["pageId"]: t["id"] for t in second["tasks"]}
        self.assertEqual(before["w/001r"], after["w/001r"])
        self.assertNotEqual(before["w/002r"], after["w/002r"])
        self.assertNotEqual(first["bundleId"], second["bundleId"])

    def test_leaf_allocation_is_disjoint_and_stratified_per_witness(self):
        labels = ["001r", "001v", "001r Suppl", "001v Suppl", "002r", "003v", "004r"]
        for witness in ("alpha", "beta"):
            for label in labels:
                self.add_page(label, witness=witness)
        bundle = self.build()
        self.assertEqual(bundle, self.build())
        arms = bundle["arms"]
        self.assertFalse(set(arms["A"]["leafIds"]) & set(arms["B"]["leafIds"]))
        self.assertFalse(set(arms["A"]["taskIds"]) & set(arms["B"]["taskIds"]))
        self.assertEqual(set(arms["A"]["taskIds"]) | set(arms["B"]["taskIds"]),
                         {t["id"] for t in bundle["tasks"]})
        tasks = {t["id"]: t for t in bundle["tasks"]}
        page_arms = {}
        for arm, data in arms.items():
            for task_id in data["taskIds"]:
                page_arms[tasks[task_id]["pageId"]] = arm
        for witness in ("alpha", "beta"):
            for arm in ("A", "B"):
                self.assertEqual(sum(leaf.startswith(witness + "/") for leaf in arms[arm]["leafIds"]), 2)
            self.assertEqual(len({page_arms[f"{witness}/{label}"] for label in labels[:4]}), 1)
        self.assertEqual(sorted(data["strategy"] for data in arms.values()), ["priority", "random"])
        queue.verify_bundle(bundle)

    def test_each_witness_needs_two_distinct_physical_leaves(self):
        self.add_page("001r")
        self.add_page("001v")
        self.add_page("001r Suppl")
        with self.assertRaisesRegex(ValueError, "two physical leaves"):
            self.build()

    def test_both_arms_interleave_witnesses_even_when_task_pool_sizes_differ(self):
        for label in ("001r", "002r", "003r", "004r"):
            self.add_page(label, [row(10, confidence=.9), row(30, confidence=.1)], witness="alpha")
            self.add_page(label, [row(y, confidence=confidence) for y, confidence in
                                  ((10, .8), (30, .2), (50, .6), (70, .4), (90, 0))], witness="beta")
        bundle = self.build()
        tasks = {task["id"]: task for task in bundle["tasks"]}
        initial_witness_orders = []
        for arm in ("A", "B"):
            ordered = [tasks[identity] for identity in bundle["arms"][arm]["taskIds"]]
            witnesses = [task["pageId"].split("/")[0] for task in ordered]
            initial_witness_orders.append(witnesses[:2])
            # Alpha has four tasks in each arm: it must not be buried under
            # beta's ten tasks, irrespective of either strategy's ranking.
            for start in range(0, 8, 2):
                self.assertEqual(set(witnesses[start:start + 2]), {"alpha", "beta"})
            if bundle["arms"][arm]["strategy"] == "priority":
                for witness in ("alpha", "beta"):
                    values = [task["confidence"] for task in ordered
                              if task["pageId"].startswith(witness + "/")]
                    self.assertEqual(values, sorted(values))
        self.assertEqual(initial_witness_orders[0], initial_witness_orders[1])

    def test_split_filter_and_witness_filter(self):
        for label in ("013r", "014r", "016v", "017r", "020r"):
            self.add_page(label)
            self.add_page(label, witness="other")
        bundle = self.build(splits=["validation", "train"], witnesses=["w"])
        self.assertEqual({p["id"] for p in bundle["pages"]},
                         {"w/013r", "w/014r", "w/016v", "w/020r"})
        self.assertEqual(bundle["selectedSplits"], ["train", "validation"])
        self.assertEqual(bundle["selectedWitnesses"], ["w"])
        self.assertNotIn("test", {p["split"] for p in bundle["pages"]})
        with self.assertRaisesRegex(ValueError, "no matching"):
            self.build(witnesses=["absent"])
        with self.assertRaisesRegex(ValueError, "requested witnesses"):
            self.build(witnesses=["w", "absent"])

    def test_leaf_parser_keeps_supplements_and_boundaries_together(self):
        for number, split in ((0, "train"), (13, "train"), (14, "validation"),
                              (16, "validation"), (17, "test"), (19, "test"), (20, "train")):
            for suffix in ("r", "v", "r Suppl", "v Suppl"):
                with self.subTest(number=number, suffix=suffix):
                    self.assertEqual(queue.leaf_and_split(f"f{number:03d}{suffix}"), (number, split))
        for invalid in ("", "front", "12", "f12x", "12r garbage", "12r/13v"):
            with self.subTest(invalid=invalid), self.assertRaises(ValueError):
                queue.leaf_and_split(invalid)

    def test_legacy_missing_confidence_is_explicit_unknown(self):
        self.add_page("001r", [dict(bbox=[10, 10, 90, 20], text="legacy")])
        self.add_page("002r", [row(text="known zero", confidence=0)])
        bundle = self.build()
        legacy = next(t for t in bundle["tasks"] if t["text"] == "legacy")
        self.assertIsNone(legacy["confidence"])
        self.assertEqual(legacy["confidenceCount"], 0)
        self.assertTrue(any("unknown confidence" in warning for warning in bundle["warnings"]))
        with self.assertRaisesRegex(ValueError, "nonblank rows lack confidence"):
            self.build(require_confidence=True)

    def test_require_confidence_allows_blank_and_empty_pages(self):
        self.add_page("001r", [dict(bbox=[10, 10, 90, 20], text=" \t")])
        self.add_page("002r", [])
        bundle = self.build(require_confidence=True)
        self.assertFalse(any("unknown confidence" in warning for warning in bundle["warnings"]))
        empty = next(t for t in bundle["tasks"] if t["kind"] == "empty-page")
        self.assertEqual(empty["bbox"], [0, 0, 240, 240])
        self.assertEqual(empty["contextBbox"], [0, 0, 240, 240])
        self.assertEqual(empty["text"], "")
        self.assertEqual(empty["neighbors"], [])
        self.assertIsNone(empty["confidence"])
        self.assertEqual(empty["confidenceCount"], 0)

    def test_build_rejects_image_binding_mismatch(self):
        self.add_page("001r")
        _, path = self.add_page("002r")
        doc = json.loads(path.read_text())
        doc["imageSha256"] = "0" * 64
        path.write_text(json.dumps(doc), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "SHA-256 mismatch"):
            self.build()

    def test_existing_run_receipts_are_bound_and_rechecked_as_sources(self):
        self.add_page("001r")
        self.add_page("002r")
        receipt = self.write_receipt("001r")
        bundle = self.build()
        page = next(page for page in bundle["pages"] if page["page"] == "001r")
        self.assertEqual(page["runReceipt"]["path"], str(receipt.resolve()))
        self.assertEqual(page["runReceipt"]["sha256"], hashlib.sha256(receipt.read_bytes()).hexdigest())
        queue.verify_bundle(bundle)
        receipt.write_text("{}")
        with self.assertRaisesRegex(ValueError, "changed runReceipt source"):
            queue.verify_bundle(bundle)

    def test_failed_or_missing_recorded_ocr_cannot_silently_drop_out_of_pool(self):
        self.add_page("001r")
        _, ocr = self.add_page("002r")
        for status in ("error", "timeout", None):
            with self.subTest(status=status):
                self.write_receipt("002r", status=status)
                with self.assertRaisesRegex(ValueError, "failed or missing recorded OCR"):
                    self.build()
        self.write_receipt("002r")
        ocr.unlink()
        with self.assertRaisesRegex(ValueError, "failed or missing recorded OCR"):
            self.build()

    def test_receipt_hashes_must_bind_both_output_and_image(self):
        self.add_page("001r")
        self.add_page("002r")
        for field in ("outputSha256", "imageSha256"):
            with self.subTest(field=field):
                self.write_receipt("002r", **{field: "0" * 64})
                with self.assertRaisesRegex(ValueError, "run receipt does not bind"):
                    self.build()

    def test_no_transcription_or_reference_files_are_read(self):
        for label in ("001r", "002r"):
            self.add_page(label, groups=[[[10, 10, 90, 20]]])
        allowed = {p.resolve() for root in (self.images, self.ocr, self.layouts)
                   for p in root.rglob("*") if p.is_file()}
        opened = []
        original_open = Path.open

        def source_only(path, *args, **kwargs):
            resolved = path.resolve()
            self.assertIn(resolved, allowed, f"unexpected non-source read: {resolved}")
            opened.append(resolved)
            return original_open(path, *args, **kwargs)

        with mock.patch.object(Path, "open", source_only):
            bundle = self.build(layout_root=self.layouts)
            queue.verify_bundle(bundle)
        self.assertEqual(set(opened), allowed)
        self.assertFalse(any("transcription" in str(p) for p in opened))

    def test_invalid_ocr_boxes_are_rejected_during_build(self):
        self.add_page("001r")
        _, path = self.add_page("002r")
        bad_boxes = (None, [], [1, 2, 3], [1, 2, 3, 4, 5], [True, 1, 20, 30],
                     [1., 2, 3, 4], [-1, 0, 10, 10], [10, 0, 10, 10],
                     [20, 0, 10, 10], [0, 10, 10, 10], [0, 0, 241, 20],
                     [0, 0, 20, 241], [0, 0, float("nan"), 20])
        for bounds in bad_boxes:
            with self.subTest(bounds=bounds):
                path.write_text(json.dumps(dict(mode="segment", lines=[dict(row(), bbox=bounds)])))
                with self.assertRaises(ValueError):
                    self.build()

    def test_invalid_or_missing_lines_are_not_silently_empty_pages(self):
        self.add_page("001r")
        _, path = self.add_page("002r")
        for doc in ({}, {"lines": None}, {"lines": {}}, {"lines": [dict(row(), text=None)]},
                    {"lines": [None]}, {"lines": ["not a row"]}, {"lines": [1]}):
            with self.subTest(doc=doc):
                path.write_text(json.dumps(doc))
                with self.assertRaises(ValueError):
                    self.build()


class ConfidenceTests(unittest.TestCase):
    def test_valid_known_and_legacy_values(self):
        self.assertEqual(queue.line_confidence({}), (None, 0))
        self.assertEqual(queue.line_confidence({"confidence": None, "confidenceCount": 0}), (None, 0))
        for value in (0, 0., .5, 1):
            self.assertEqual(queue.line_confidence(dict(confidence=value, confidenceCount=2)), (float(value), 2))

    def test_invalid_confidence_values_or_counts(self):
        invalid = [
            dict(confidence=value, confidenceCount=1)
            for value in (float("nan"), float("inf"), -float("inf"), -.01, 1.01, True, False, "0.5", [])
        ] + [
            dict(confidence=.5, confidenceCount=count)
            for count in (0, -1, True, False, 1., "1", None)
        ] + [
            dict(confidence=None, confidenceCount=count)
            for count in (1, -1, True, False, .0, "0", None)
        ] + [dict(confidence=.5)]
        for line in invalid:
            with self.subTest(line=line), self.assertRaises(ValueError):
                queue.line_confidence(line)

    def test_nonfinite_json_and_duplicate_keys_are_rejected(self):
        with tempfile.TemporaryDirectory() as temporary:
            path = Path(temporary) / "ocr.json"
            for payload in ('{"lines": [], "lines": []}', '{"value": NaN}',
                            '{"value": Infinity}', '{"value": -Infinity}'):
                with self.subTest(payload=payload):
                    path.write_text(payload)
                    with self.assertRaises(ValueError):
                        queue.read_json(path)


class GeometryTests(ReviewFixture):
    def test_page_regions_bind_exact_boxes_order_and_dimensions(self):
        lines = [row(10), row(30), row(50), row(110), row(130)]
        bounds = [line["bbox"] for line in lines]
        self.add_page("001r", lines, mode="layout", groups=[bounds])
        self.add_page("002r")
        bundle = self.build(layout_root=self.layouts)
        gaps = [t for t in bundle["tasks"] if t["kind"] == "gap"]
        self.assertEqual(len(gaps), 1)
        self.assertEqual(gaps[0]["bbox"], [10, 60, 90, 110])
        self.assertEqual([n["lineIndex"] for n in gaps[0]["neighbors"]], [2, 3])
        self.assertEqual(gaps[0]["gapRatio"], 3)
        for role in ("image", "ocr", "layout"):
            self.assertIn(role, next(p for p in bundle["pages"] if p["page"] == "001r"))
        for groups, width, height in (([bounds[::-1]], 240, 240),
                                      ([[[11, 10, 90, 20], *bounds[1:]]], 240, 240),
                                      ([bounds[:-1]], 240, 240),
                                      ([bounds + [bounds[-1]]], 240, 240),
                                      ([bounds], 241, 240),
                                      ([bounds], 240, 241)):
            with self.subTest(groups=groups, width=width, height=height):
                self.write_layout("001r", groups, width=width, height=height)
                with self.assertRaises(ValueError):
                    self.build(layout_root=self.layouts)

    def test_two_columns_generate_only_column_local_gaps_and_neighbors(self):
        left = [row(y, left=10, right=90) for y in (10, 30, 50, 110, 130)]
        right = [row(y, left=140, right=220) for y in (15, 35, 55, 115, 135)]
        self.add_page("001r", left + right, mode="layout",
                      groups=[[line["bbox"] for line in left], [line["bbox"] for line in right]])
        self.add_page("002r")
        bundle = self.build(layout_root=self.layouts)
        tasks = [t for t in bundle["tasks"] if t["pageId"] == "w/001r"]
        self.assertEqual([t["bbox"] for t in tasks if t["kind"] == "gap"],
                         [[10, 60, 90, 110], [140, 65, 220, 115]])
        for task in tasks:
            for neighbor in task["neighbors"]:
                self.assertEqual(neighbor["bbox"][0], task["bbox"][0])
        for task in tasks:
            left_edge, top, right_edge, bottom = task["contextBbox"]
            self.assertTrue(0 <= left_edge < right_edge <= 240)
            self.assertTrue(0 <= top < bottom <= 240)

    def test_unbound_layout_disables_gaps_instead_of_crossing_columns(self):
        lines = [row(y) for y in (10, 30, 50, 110, 130)]
        self.add_page("001r", lines, mode="layout")
        self.add_page("002r")
        bundle = self.build()
        self.assertFalse(any(t["kind"] == "gap" for t in bundle["tasks"]))
        self.assertTrue(any("gap detection disabled" in warning for warning in bundle["warnings"]))
        self.assertTrue(all(not t["neighbors"] for t in bundle["tasks"] if t["pageId"] == "w/001r"))

    def test_geometry_proposals_do_not_bridge_columns_or_page_edges(self):
        lines = [row(y) for y in (10, 30, 50)] + [row(y, left=140, right=220) for y in (150, 170)]
        self.assertEqual(queue.gap_proposals(lines, [list(range(5))]), [])
        self.assertEqual(queue.gap_proposals([row(y) for y in (10, 30, 50, 70)], [[0, 1, 2, 3]]), [])
        self.assertEqual(queue.gap_proposals([row(10), row(110)], [[0, 1]]), [])


class RankingTests(unittest.TestCase):
    @staticmethod
    def task(identity, confidence=None, text="text", kind="line", ratio=None):
        return dict(id=identity, confidence=confidence, text=text, kind=kind, gapRatio=ratio)

    def test_lowest_known_confidence_first_with_blank_gap_unknown_interleave(self):
        tasks = [self.task("high", .9), self.task("unknown"), self.task("middle", .4),
                 self.task("zero", 0), self.task("low", .1),
                 self.task("blank", .99, " \t"), self.task("gap", kind="gap", ratio=3)]
        ordered = queue.priority_order(tasks, "seed")
        self.assertEqual(ordered, ["blank", "gap", "zero", "low", "middle", "unknown", "high"])
        self.assertLess(ordered.index("zero"), ordered.index("unknown"))
        self.assertEqual(ordered, queue.priority_order(list(reversed(tasks)), "seed"))

    def test_larger_gaps_first_and_ties_do_not_depend_on_input_order(self):
        tasks = [self.task("a", .2), self.task("b", .2),
                 self.task("small", kind="gap", ratio=2),
                 self.task("large", kind="gap", ratio=4),
                 self.task("empty", kind="empty-page")]
        ordered = queue.priority_order(tasks, "seed")
        self.assertEqual(ordered, queue.priority_order(tasks[::-1], "seed"))
        self.assertLess(ordered.index("large"), ordered.index("small"))
        self.assertEqual(set(ordered), {t["id"] for t in tasks})
        self.assertEqual(queue.priority_order([], "seed"), [])


class BundleVerificationTests(ReviewFixture):
    def setUp(self):
        super().setUp()
        self.add_page("001r", groups=[[[10, 10, 90, 20]]])
        self.add_page("002r", groups=[[[10, 10, 90, 20]]])
        self.bundle = self.build(layout_root=self.layouts)

    def test_tampered_bundle_digest_is_rejected(self):
        changed = copy.deepcopy(self.bundle)
        changed["tasks"][0]["text"] = "tampered"
        with self.assertRaisesRegex(ValueError, "digest"):
            queue.verify_bundle(changed)

    def test_changed_image_ocr_or_layout_source_is_rejected(self):
        for role in ("image", "ocr", "layout"):
            with self.subTest(role=role):
                source = Path(self.bundle["pages"][0][role]["path"])
                original = source.read_bytes()
                try:
                    source.write_bytes(original + b"\nchanged")
                    with self.assertRaisesRegex(ValueError, f"changed {role} source"):
                        queue.verify_bundle(self.bundle)
                    queue.verify_bundle(self.bundle, verify_sources=False)
                finally:
                    source.write_bytes(original)

    def test_rehashed_structural_tampering_is_rejected(self):
        def duplicate_page(bundle):
            bundle["pages"].append(copy.deepcopy(bundle["pages"][0]))

        def duplicate_task(bundle):
            bundle["tasks"].append(copy.deepcopy(bundle["tasks"][0]))

        def overlap_tasks(bundle):
            bundle["arms"]["A"]["taskIds"].extend(bundle["arms"]["B"]["taskIds"])

        def overlap_leaves(bundle):
            bundle["arms"]["A"]["leafIds"].extend(bundle["arms"]["B"]["leafIds"])

        def missing_task(bundle):
            bundle["arms"]["A"]["taskIds"].clear()

        def wrong_leaf(bundle):
            bundle["arms"]["A"]["leafIds"] = ["w/999"]

        def unknown_task(bundle):
            bundle["arms"]["A"]["taskIds"][0] = "not-a-task"

        def wrong_strategy(bundle):
            bundle["arms"]["A"]["strategy"] = bundle["arms"]["B"]["strategy"]

        for mutate in (duplicate_page, duplicate_task, overlap_tasks, overlap_leaves,
                       missing_task, wrong_leaf, unknown_task, wrong_strategy):
            with self.subTest(mutation=mutate.__name__):
                bundle = copy.deepcopy(self.bundle)
                mutate(bundle)
                self.rebind(bundle)
                with self.assertRaises(ValueError):
                    queue.verify_bundle(bundle)


class SessionTests(ReviewFixture):
    def setUp(self):
        super().setUp()
        for label in ("001r", "002r"):
            self.add_page(label, [row(10), row(30, " "), row(50), row(110), row(130)])
        self.bundle = self.build()
        self.tasks = {t["id"]: t for t in self.bundle["tasks"]}
        # Isolate report validation from ranking: give each arm the same small,
        # explicit review order (one ordinary row, then a gap, then the rest).
        # Build/ranking tests above separately cover the generated strategy order.
        for arm in ("A", "B"):
            line, gap = self.task(arm), self.task(arm, "gap")
            remaining = [identity for identity in self.bundle["arms"][arm]["taskIds"]
                         if identity not in (line["id"], gap["id"])]
            self.bundle["arms"][arm]["taskIds"] = [line["id"], gap["id"], *remaining]
        self.rebind(self.bundle)

    def task(self, arm="A", kind="line"):
        return next(self.tasks[identity] for identity in self.bundle["arms"][arm]["taskIds"]
                    if self.tasks[identity]["kind"] == kind and
                    (kind != "line" or self.tasks[identity]["text"] == "abc"))

    def judgment(self, task=None, **overrides):
        task = self.task() if task is None else task
        result = dict(taskId=task["id"], decision="correct", correctedText=task["text"],
                      verified=True, recoveredRows=0, seconds=1)
        result.update(overrides)
        return result

    def session(self, arm="A", **overrides):
        result = dict(schema=queue.SESSION_SCHEMA, bundleId=self.bundle["bundleId"],
                      sessionId=f"session-{arm}", reviewer="reviewer", arm=arm,
                      elapsedSeconds=60)
        if "judgments" not in overrides:
            result["judgments"] = [self.judgment(self.task(arm if arm in ("A", "B") else "A"))]
        result.update(overrides)
        return result

    def report(self, *sessions):
        return queue.report_sessions(self.bundle, list(sessions))

    def test_verified_edit_counts_recovered_rows_and_rates_are_raw_unicode(self):
        line, gap = self.task(), self.task(kind="gap")
        session = self.session(judgments=[
            self.judgment(line, decision="corrected", correctedText="axc", seconds=12),
            self.judgment(gap, decision="corrected", correctedText="αβ\nγ", recoveredRows=2, seconds=18)])
        report = self.report(session)
        result = report["sessions"][0]
        self.assertEqual(result["reviewed"], 2)
        self.assertEqual(result["verifiedCharacterEdits"], 5)  # one replacement + four inserted scalars
        self.assertEqual(result["recoveredRows"], 2)
        self.assertEqual(result["itemSeconds"], 30)
        self.assertEqual(result["verifiedEditsPerMinute"], 5)
        self.assertEqual(result["recoveredRowsPerMinute"], 2)
        self.assertTrue(result["budgetComplete"])
        self.assertFalse(report["comparisons"][0]["equalTimeComplete"])
        self.assertTrue(any("not held-out CER" in text for text in report["limitations"]))

    def test_equal_time_claim_requires_both_complete_arms_for_same_reviewer(self):
        for sessions, complete in (
                ([self.session()], False),
                ([self.session(), self.session("B", elapsedSeconds=30)], False),
                ([self.session(), self.session("B", reviewer="someone else")], False),
                ([self.session(), self.session("B")], True)):
            with self.subTest(sessions=sessions):
                report = self.report(*sessions)
                for comparison in report["comparisons"]:
                    self.assertEqual(comparison["equalTimeComplete"], complete)
                    if not complete:
                        self.assertIn("no equal-time productivity conclusion", comparison["conclusion"])

    def test_empty_and_zero_time_sessions_do_not_produce_nonfinite_rates(self):
        report = self.report(self.session(elapsedSeconds=0, judgments=[]))
        result = report["sessions"][0]
        self.assertEqual(result["reviewed"], 0)
        self.assertIsNone(result["verifiedEditsPerMinute"])
        self.assertIsNone(result["recoveredRowsPerMinute"])
        self.assertFalse(result["budgetComplete"])
        json.dumps(report, allow_nan=False)
        self.assertEqual(self.report()["sessions"], [])

    def test_summary_reports_pending_human_review_without_measured_improvement_claim(self):
        result = queue.summary(self.bundle)
        self.assertEqual(result["bundleId"], self.bundle["bundleId"])
        self.assertEqual(result["pages"], 2)
        self.assertEqual(result["tasks"], 12)
        self.assertEqual(result["byWitness"]["w"]["blankOcrLines"], 2)
        self.assertEqual(result["byWitness"]["w"]["knownConfidenceLines"], 10)
        self.assertIn("pending", result["humanReview"])
        self.assertIn("not measured", result["humanReview"])

    def test_uncertain_and_not_target_are_not_verified_edit_yield(self):
        ids = self.bundle["arms"]["A"]["taskIds"][:2]
        judgments = [self.judgment(self.tasks[identity], decision=decision,
                                   correctedText="unaccepted draft", verified=False)
                     for identity, decision in zip(ids, ("uncertain", "not-target"))]
        result = self.report(self.session(judgments=judgments))["sessions"][0]
        self.assertEqual(result["reviewed"], 2)
        self.assertEqual(result["uncertain"], 1)
        self.assertEqual(result["notTarget"], 1)
        self.assertEqual(result["verifiedCharacterEdits"], 0)
        self.assertEqual(result["recoveredRows"], 0)

    def test_invalid_session_schema_binding_identity_reviewer_or_arm(self):
        invalid = [dict(schema="wrong"), dict(bundleId="other"), dict(sessionId=""),
                   dict(sessionId=None), dict(sessionId=1), dict(reviewer=" \t"),
                   dict(reviewer=None), dict(arm="priority"), dict(arm=None),
                   dict(judgments=None), dict(judgments={})]
        for overrides in invalid:
            with self.subTest(overrides=overrides), self.assertRaises(ValueError):
                self.report(self.session(**overrides))

    def test_duplicate_session_reviewer_arm_or_task_and_wrong_arm_are_rejected(self):
        session = self.session()
        pairs = [
            [session, copy.deepcopy(session)],
            [session, self.session(sessionId="other")],
            [self.session(judgments=[self.judgment(), self.judgment()])],
            [self.session(judgments=[self.judgment(self.task("B"))])],
            [self.session(judgments=[self.judgment(taskId="unknown")])],
        ]
        for sessions in pairs:
            with self.subTest(sessions=sessions), self.assertRaises(ValueError):
                self.report(*sessions)

    def test_different_reviewers_can_review_same_task(self):
        report = self.report(self.session(), self.session(sessionId="other", reviewer="other"))
        self.assertEqual(len(report["sessions"]), 2)

    def test_accepted_decisions_need_boolean_explicit_verification(self):
        for decision in ("correct", "corrected"):
            for verified in (False, None, 0, 1, "true"):
                with self.subTest(decision=decision, verified=verified):
                    judgment = self.judgment(decision=decision, verified=verified,
                                             correctedText="axc" if decision == "corrected" else "abc")
                    with self.assertRaises(ValueError):
                        self.report(self.session(judgments=[judgment]))

    def test_invalid_decisions_and_text_are_rejected(self):
        for overrides in (dict(decision="accepted"), dict(correctedText=None),
                          dict(correctedText=1), dict(decision="correct", correctedText="changed"),
                          dict(decision="corrected", correctedText="abc")):
            with self.subTest(overrides=overrides), self.assertRaises(ValueError):
                self.report(self.session(judgments=[self.judgment(**overrides)]))

    def test_recovered_rows_require_verified_gap_correction_and_exact_nonblank_count(self):
        gap = self.task(kind="gap")
        invalid = [
            self.judgment(gap, decision="corrected", correctedText="α\nβ", recoveredRows=count)
            for count in (0, 1, 3, -1, True, False, 2., "2", None)
        ] + [
            self.judgment(gap, decision="corrected", correctedText=" \n\t", recoveredRows=1),
            self.judgment(gap, decision="corrected", correctedText="α", recoveredRows=1, verified=False),
            self.judgment(decision="corrected", correctedText="axc", recoveredRows=1),
        ] + [
            self.judgment(gap, decision=decision, recoveredRows=1)
            for decision in ("correct", "uncertain", "not-target")
        ]
        for judgment in invalid:
            judgments = ([self.judgment(), judgment] if judgment["taskId"] == gap["id"] else [judgment])
            with self.subTest(judgment=judgment), self.assertRaises(ValueError):
                self.report(self.session(judgments=judgments))
        valid = self.judgment(gap, decision="corrected", correctedText="α\n \nβ\n",
                              recoveredRows=2)
        self.assertEqual(self.report(self.session(judgments=[
            self.judgment(), valid]))["sessions"][0]["recoveredRows"], 2)

    def test_skipped_or_reordered_queue_tasks_are_rejected(self):
        line, gap = self.task(), self.task(kind="gap")
        for judgments in ([self.judgment(gap)], [self.judgment(gap), self.judgment(line)]):
            with self.subTest(judgments=judgments), self.assertRaisesRegex(ValueError, "queue order"):
                self.report(self.session(judgments=judgments))

    def test_empty_page_correction_uses_same_row_validation_as_gap(self):
        # Rebuild with empty pages so this tests actual generated empty-page tasks.
        for label in ("001r", "002r"):
            self.add_page(label, [])
        self.bundle = self.build()
        self.tasks = {t["id"]: t for t in self.bundle["tasks"]}
        task = self.task(kind="empty-page")
        valid = self.judgment(task, decision="corrected", correctedText="α\nβ", recoveredRows=2)
        session = self.session(judgments=[valid])
        self.assertEqual(self.report(session)["sessions"][0]["recoveredRows"], 2)
        for recovered in (0, 1, 3):
            with self.subTest(recovered=recovered), self.assertRaises(ValueError):
                self.report(dict(session, judgments=[dict(valid, recoveredRows=recovered)]))

    def test_elapsed_and_item_seconds_are_finite_nonnegative_numbers_not_bools(self):
        invalid = (None, -1, float("nan"), float("inf"), -float("inf"), True, False, "1")
        for value in invalid:
            with self.subTest(field="elapsedSeconds", value=value), self.assertRaises(ValueError):
                self.report(self.session(elapsedSeconds=value))
            with self.subTest(field="seconds", value=value), self.assertRaises(ValueError):
                self.report(self.session(judgments=[self.judgment(seconds=value)]))
        with self.assertRaisesRegex(ValueError, "positive active time"):
            self.report(self.session(judgments=[self.judgment(seconds=0)]))

    def test_arm_budget_and_sum_of_item_times_are_enforced(self):
        with self.assertRaisesRegex(ValueError, "budget"):
            self.report(self.session(elapsedSeconds=60.2))
        with self.assertRaisesRegex(ValueError, "wall time"):
            self.report(self.session(elapsedSeconds=2, judgments=[self.judgment(seconds=2.2)]))
        ids = self.bundle["arms"]["A"]["taskIds"][:2]
        judgments = [self.judgment(self.tasks[identity], seconds=2) for identity in ids]
        with self.assertRaisesRegex(ValueError, "wall time"):
            self.report(self.session(elapsedSeconds=3, judgments=judgments))
        self.assertEqual(self.report(self.session(elapsedSeconds=3, judgments=[
            self.judgment(seconds=3)]))["sessions"][0]["itemSeconds"], 3)


class HtmlExportTests(ReviewFixture):
    def test_export_escapes_script_termination_without_changing_bundle_data(self):
        if not queue.TEMPLATE.exists():
            self.skipTest("review HTML template has not been created yet")
        payload = '</script><script>alert("OCR")</script><!--\u2028\u2029&'
        self.add_page("001r", [row(text=payload)])
        self.add_page("002r")
        bundle = self.build()
        self.output.mkdir()
        path = self.output / "review.html"
        queue.export_html(bundle, path)
        html = path.read_text(encoding="utf-8")
        self.assertNotIn(payload, html)
        self.assertNotIn('__BUNDLE_JSON__', html)
        encoded = json.dumps(bundle, ensure_ascii=False, allow_nan=False).replace("<", "\\u003c")
        self.assertIn(encoded, html)
        self.assertEqual(json.loads(encoded), bundle)
        self.assertNotIn("</script>", encoded.lower())

    def test_export_rejects_missing_or_repeated_template_placeholder(self):
        template = self.root / "template.html"
        output = self.root / "review.html"
        for text in ("<html>no bundle</html>", "__BUNDLE_JSON____BUNDLE_JSON__"):
            with self.subTest(template=text):
                template.write_text(text)
                with mock.patch.object(queue, "TEMPLATE", template), self.assertRaises(ValueError):
                    queue.export_html({}, output)


if __name__ == "__main__":
    unittest.main()
