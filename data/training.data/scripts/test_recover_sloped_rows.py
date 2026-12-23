from pathlib import Path
import tempfile
import unittest

import cv2
import numpy as np
from PIL import Image, ImageDraw

from recover_sloped_rows import (
    apply_contact_review, bands, body_region, foreground, mask_left_frame, prepare, recovery_patches, rectify, row_boxes,
    suppress_frame_ink, write_recovered_page,
)


class SlopedRowsTests(unittest.TestCase):
    def test_recovers_sloped_rows_and_short_final_line(self):
        scan = Image.new("RGB", (440, 260), (231, 223, 204))
        draw = ImageDraw.Draw(scan)
        for i, baseline in enumerate([44, 83, 122, 161, 200]):
            for x in range(68, 200 if i == 4 else 390, 17):
                y = baseline + round(-.044 * (x-220))
                draw.rectangle((x, y, x+9, y+12), fill=(58, 27, 11))
        # A separate marginal mark must not enlarge the first body crop.
        draw.rectangle((10, 48, 16, 55), fill=(58, 27, 11))
        original = np.asarray(scan)
        _, ink, slope = rectify(original, foreground(original), .075)
        self.assertAlmostEqual(slope, -.044, delta=.006)
        boxes = row_boxes(ink, bands(ink, 25), 25)
        self.assertEqual(len(boxes), 5)
        self.assertGreater(boxes[0]["rectified_box"][0], 45)
        self.assertLess(boxes[-1]["rectified_box"][2], 230)

    def test_blank_region_has_no_phantom_rows(self):
        scan = np.full((120, 220, 3), 235, dtype=np.uint8)
        with self.assertRaisesRegex(ValueError, "no foreground"):
            rectify(scan, foreground(scan), .075)

    def test_body_detection_retains_a_continuous_short_tail(self):
        scan = Image.new("RGB", (740, 400), (231, 223, 204))
        draw = ImageDraw.Draw(scan)
        for i,y in enumerate(range(70, 283, 36)):
            for x in range(150, 370 if i > 3 else 480, 17):
                draw.rectangle((x, y, x+9, y+12), fill=(58, 27, 11))
        for y in range(65, 285, 29):
            draw.rectangle((674, y, 691, y+10), fill=(58, 27, 11))
        left,top,right,bottom = body_region(foreground(np.asarray(scan)), 25)
        self.assertLess(left, 150)
        self.assertLess(top, 70)
        self.assertGreater(right, 470)
        self.assertLess(right, 674)
        self.assertGreater(bottom, 260)

    def test_frame_suppression_preserves_ink_on_a_short_body_row(self):
        ink = np.zeros((400, 500), dtype=np.float32)
        ink[:, :55] = 90
        ink[-40:, :] = 100
        ink[283:299, 160:177] = 75
        ink[282:298, 190:205] = 96
        filtered = suppress_frame_ink(ink, 25)
        np.testing.assert_array_equal(filtered[280:300, 150:210], ink[280:300, 150:210])
        self.assertFalse(filtered[:, :55].any())
        self.assertFalse(filtered[-40:, :].any())

    def test_left_frame_mask_preserves_the_paper_and_its_writing(self):
        scan = np.full((120, 240, 3), 218, dtype=np.uint8)
        for y in range(len(scan)):
            scan[y, :30 + y // 8] = 24
        scan[60:73, 65:79] = 59
        ink = foreground(scan)
        masked, layout_ink = mask_left_frame(scan, ink)
        self.assertTrue(np.all(masked[:, :26] == 218))
        self.assertFalse(layout_ink[:, :26].any())
        np.testing.assert_array_equal(masked[:, 52:], scan[:, 52:])
        np.testing.assert_array_equal(layout_ink[:, 52:], ink[:, 52:])

    def test_heading_is_kept_separate_above_body_with_detached_ink(self):
        scan = Image.new("RGB", (480, 230), (231, 223, 204))
        draw = ImageDraw.Draw(scan)
        draw.rectangle((110, 24, 140, 39), fill=(58, 27, 11))
        for y in (91, 132, 173):
            for x in (110, 125, 140, 290, 305, 320, 335, 350):
                draw.rectangle((x, y, x + 8, y + 12), fill=(58, 27, 11))
        heading = [95, 10, 157, 47]
        with tempfile.TemporaryDirectory() as temp:
            source = Path(temp) / "scan.png"
            output = Path(temp) / "body"
            scan.save(source)
            result = prepare(source, output, [70, 65, 410, 207], 25, .075, restore_clipping=True,
                             keep_detached_ink=True, heading_region=heading)
            rows = result["recovered_page"]["rows"]
            self.assertEqual(len(rows), 4)
            self.assertEqual(rows[0]["source_capture"], heading)
            for row in result["rows"]:
                left, _, right, _ = row["rectified_box"]
                self.assertLessEqual(left, 40)
                self.assertGreater(right, 288)
            with Image.open(output / "recovered.png") as raster:
                x, y, right, bottom = rows[0]["ocr_box"]
                np.testing.assert_array_equal(np.array(raster.crop((x - 8, y - 6, right + 8, bottom + 6))),
                                              np.array(scan.crop(heading)))

    def test_owned_descender_is_preserved_in_extended_crop(self):
        image = np.full((115,180,3), 230, dtype=np.uint8)
        ink = np.zeros((115,180), dtype=np.float32)
        ink[30:47, 80:93] = 100
        ink[46:56, 85:88] = 100
        image[ink > 0] = 45
        rows = [dict(rectified_box=[24,18,145,48]), dict(rectified_box=[24,48,145,85])]
        crops, records, contacts = recovery_patches(image, ink, rows)
        self.assertEqual(len(records[0]["restored_components"]), 1)
        self.assertFalse(records[1]["restored_components"])
        self.assertFalse(contacts)
        left,top,_,bottom = records[0]["rectified_capture"]
        self.assertGreater(bottom, 55)
        np.testing.assert_array_equal(crops[0][55-top, 86-left], [45,45,45])

    def test_thin_join_does_not_copy_an_adjacent_rows_stroke(self):
        image = np.full((108,170,3), 230, dtype=np.uint8)
        ink = np.zeros((108,170), dtype=np.float32)
        ink[33:43, 82:90] = 100
        ink[42:60, 86:88] = 100
        ink[58:76, 78:95] = 100
        image[ink > 0] = 45
        rows = [dict(rectified_box=[25,20,142,51]), dict(rectified_box=[25,51,142,87])]
        _, records, contacts = recovery_patches(image, ink, rows)
        self.assertFalse(any(record["restored_components"] for record in records))
        self.assertEqual([row["status"] for row in contacts], ["both fragments within their crops"])
        self.assertEqual(contacts[0]["rows"], [1, 2])

    def test_reviewed_contacts_restore_owned_pixels_and_remove_neighbor_fragments(self):
        ink = np.zeros((100, 120), dtype=np.float32)
        ink[22:25, 30:40] = 100
        ink[24:58, 33:36] = 100
        ink[56:65, 30:40] = 100
        ink[40:76, 70:74] = 100
        image = np.full((100, 120, 3), 230, dtype=np.uint8)
        image[ink > 0] = 45
        _, labels, _, _ = cv2.connectedComponentsWithStats((ink > 0).astype(np.uint8))
        join, stem = int(labels[22, 30]), int(labels[40, 70])
        boxes = [[10, 12, 110, 48], [10, 46, 110, 71]]
        crops = [image[t:b, l:r].copy() for l,t,r,b in boxes]
        records = [dict(rectified_capture=box.copy()) for box in boxes]
        contacts = [dict(component=k, rows=[2], status="ambiguous clipping") for k in (join,stem)]
        apply_contact_review(image, ink, crops, records, contacts,
                             [dict(component=join, rows=[1,2], split_y=45), dict(component=stem, rows=[2])])
        self.assertEqual([item["status"] for item in contacts], ["reviewed contact", "reviewed contact"])
        for row, (crop, record) in enumerate(zip(crops, records, strict=True), 1):
            l,t,r,b = record["rectified_capture"]
            owned = ((labels == join) & ((np.arange(len(image))[:, None] < 45) == (row == 1)))
            if row == 2:
                owned |= labels == stem
            yy, xx = np.where(owned)
            np.testing.assert_array_equal(crop[yy-t,xx-l], image[yy,xx])
            outside = ((labels[t:b,l:r] == join) | (labels[t:b,l:r] == stem)) & ~owned[t:b,l:r]
            self.assertTrue(np.all(crop[outside] > 45))
        self.assertGreater(records[1]["reviewed_pixels_recovered"], 0)

    def test_recognition_padding_keeps_every_recovered_crop_pixel(self):
        image = np.full((115, 180, 3), 230, dtype=np.uint8)
        ink = np.zeros((115, 180), dtype=np.float32)
        ink[30:47, 80:93] = 100
        ink[46:56, 85:88] = 100
        image[ink > 0] = 45
        rows = [dict(rectified_box=[24, 18, 145, 48]), dict(rectified_box=[24, 48, 145, 85])]
        crops, _, _ = recovery_patches(image, ink, rows)
        with tempfile.TemporaryDirectory() as temp:
            output = Path(temp)
            receipt = write_recovered_page(output, image, ink, rows, side_padding=8)
            with Image.open(output / "recovered.png") as raster:
                for crop, record in zip(crops, receipt["rows"], strict=True):
                    left, top, right, bottom = record["ocr_box"]
                    captured = np.array(raster.crop((left-8, top-6, right+8, bottom+6)))
                    np.testing.assert_array_equal(captured[:, 8:-8], crop)
                    self.assertTrue(np.all(captured[:, :8] == 255))
                    self.assertTrue(np.all(captured[:, -8:] == 255))
            self.assertEqual(receipt["recognition_side_padding"], 8)
