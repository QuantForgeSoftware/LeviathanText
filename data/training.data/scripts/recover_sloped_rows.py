#!/usr/bin/env python3
"""Prepare a rectified PAGE layout for a manuscript body region.

The body region is detected from the image unless an override is supplied.
The output includes the source coordinate map, a rectified image and a PAGE file.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

from prepare_dataset import page_geometry_xml


def digest(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def foreground(rgb: np.ndarray) -> np.ndarray:
    gray = cv2.cvtColor(rgb, cv2.COLOR_RGB2GRAY)
    paper = cv2.dilate(gray, np.ones((29, 29), np.uint8))
    contrast = np.maximum(paper.astype(np.float32) - gray - 42, 0)
    contrast[gray > 154] = 0
    return contrast


def suppress_frame_ink(ink: np.ndarray, min_pitch: int) -> np.ndarray:
    """Exclude oversized components from layout analysis while keeping source pixels."""
    _, labels, stats, _ = cv2.connectedComponentsWithStats((ink > 0).astype(np.uint8))
    _, _, width, height, area = stats.T
    keep = (width <= 6 * min_pitch) & (height <= 4.4 * min_pitch) & (area <= 5 * min_pitch ** 2)
    keep[0] = False
    return ink * keep[labels]


def mask_left_frame(rgb: np.ndarray, ink: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """Replace the dark surround left of the first sustained patch of paper."""
    gray = cv2.cvtColor(rgb, cv2.COLOR_RGB2GRAY).astype(np.float32)
    paper = cv2.blur(gray, (13, 5))[:, :rgb.shape[1] // 3] >= 117
    if not paper.any(axis=1).all():
        raise ValueError("could not trace the left paper edge throughout the body region")
    rgb = rgb.copy()
    ink = ink.copy()
    for y, edge in enumerate(paper.argmax(axis=1)):
        if edge:
            sample_start = min(edge + 12, rgb.shape[1] - 1)
            rgb[y, :edge] = np.median(rgb[y, sample_start:edge+25], axis=0)
            ink[y, :edge] = 0
    return rgb, ink


def body_region(ink: np.ndarray, min_pitch: int) -> list[int]:
    """Find the dominant coherent body of handwriting in the frame."""
    height, width = ink.shape
    _, labels, stats, _ = cv2.connectedComponentsWithStats((ink > 0).astype(np.uint8))
    x, _, w, h, area = stats.T
    usable = (
        (area >= max(8, min_pitch // 3)) & (w >= 2) & (h >= 4)
        & (w <= 6 * min_pitch) & (h <= 4.4 * min_pitch)
        & (x >= .03 * width) & (x + w <= .985 * width)
    )
    usable[0] = False
    letters = usable[labels]
    linked = cv2.dilate(letters.astype(np.uint8), np.ones((2 * min_pitch - 1, 3 * min_pitch - 4), np.uint8))
    count, groups = cv2.connectedComponents(linked)
    votes = np.bincount(groups[letters], minlength=count)
    votes[0] = 0
    winner = int(votes.argmax())
    if votes[winner] < min_pitch ** 2:
        raise ValueError("could not identify a dominant body region")
    ys, xs = np.where(letters & (groups == winner))
    if np.ptp(ys) < 3 * min_pitch or np.ptp(xs) < 4 * min_pitch:
        raise ValueError("the foreground cluster does not span a body of manuscript rows")
    padx, pady = 3 * min_pitch, (3 * min_pitch) // 2
    return [max(0, int(xs.min()) - padx), max(0, int(ys.min()) - pady),
            min(width, int(xs.max()) + 1 + padx), min(height, int(ys.max()) + 1 + pady)]


def rectify(rgb: np.ndarray, ink: np.ndarray, max_slope: float) -> tuple[np.ndarray, np.ndarray, float]:
    height, width = ink.shape
    ys, xs = np.where(ink > 0)
    if not len(ys):
        raise ValueError("no foreground ink in the selected region")
    weights = ink[ys, xs]
    columns = np.arange(width) - width // 2
    pad = int(np.ceil(width * max_slope)) + 1

    def projection_score(slope: float) -> float:
        shifts = np.rint(slope * columns).astype(int)
        profile = np.bincount(ys - shifts[xs] + pad, weights=weights, minlength=height + 2 * pad)
        smoothed = cv2.GaussianBlur(profile, (1, 5), 1.2)
        return float(np.sum(smoothed ** 2))

    trials = np.linspace(-max_slope, max_slope, 2 * round(max_slope * 1000) + 1)
    slope = float(max(trials, key=projection_score))
    shifts = np.rint(slope * columns).astype(int)
    result = np.full_like(rgb, 255)
    shifted_ink = np.zeros_like(ink)
    for x, dy in enumerate(shifts):
        start, end = max(0, -dy), min(height, height - dy)
        result[start:end, x] = rgb[start+dy:end+dy, x]
        shifted_ink[start:end, x] = ink[start+dy:end+dy, x]
    return result, shifted_ink, slope


def bands(ink: np.ndarray, min_pitch: int) -> list[int]:
    profile = np.convolve(ink.sum(axis=1), np.ones(7) / 7, mode="same")
    threshold = max(float(np.percentile(profile, 75)) * .16, float(profile.max()) * .04)
    peaks: list[int] = []
    for y in np.argsort(-profile, kind="stable"):
        if profile[y] < threshold:
            break
        if all(abs(y - prior) >= min_pitch for prior in peaks):
            peaks.append(int(y))
    peaks.sort()
    if len(peaks) < 2:
        raise ValueError("could not identify a run of manuscript rows")
    limits = [max(0, peaks[0] - min_pitch + 1)]
    for a, b in zip(peaks, peaks[1:]):
        choices = np.arange(a + (b-a)//4, b - (b-a)//4 + 1)
        cost = profile[choices] + max(profile[a], profile[b]) * .002 * abs(choices - (a+b)/2)
        limits.append(int(choices[np.argmin(cost)]))
    limits.append(min(ink.shape[0], peaks[-1] + min_pitch - 1))
    return limits


def row_boxes(ink: np.ndarray, limits: list[int], min_pitch: int, keep_detached_ink: bool = False) -> list[dict]:
    rows: list[dict] = []
    for i, (top, bottom) in enumerate(zip(limits, limits[1:])):
        counts = np.count_nonzero(ink[top:bottom], axis=0)
        columns = np.flatnonzero(counts >= 2)
        if not len(columns):
            raise ValueError(f"band {i+1} contains no usable ink")
        if not keep_detached_ink:
            groups = np.split(columns, np.flatnonzero(np.diff(columns) > 2 * min_pitch) + 1)
            columns = max(groups, key=lambda group: counts[group].sum())
        left = max(0, int(columns[0]) - 10)
        right = min(ink.shape[1], int(columns[-1]) + 11)
        rows.append(dict(row=i+1, rectified_box=[left, top, right, bottom]))
    return rows


def padded_boxes(rows: list[dict], width: int, height: int) -> list[list[int]]:
    # NOMIKOS PAGE extraction adds eight pixels on the sides and up to six
    # above and below the line. Account for that before measuring clipping.
    padded = []
    for row in rows:
        x,y,X,Y = row["rectified_box"]
        pad = min(6, (Y-y)/4)
        left, top = max(0, x-8), max(0, math.floor(y-pad))
        padded.append([left, top, min(width, left+X-x+16), min(height, top+math.ceil(Y-y+2*pad))])
    return padded


def recovery_patches(rgb: np.ndarray, ink: np.ndarray, rows: list[dict]) -> tuple[list[np.ndarray], list[dict], list[dict]]:
    """Recover ink outside a padded crop with strong evidence of row ownership."""
    height, width = ink.shape
    boxes = np.asarray([r["rectified_box"] for r in rows])
    padded = padded_boxes(rows, width, height)
    _, labels, stats, _ = cv2.connectedComponentsWithStats((ink > 0).astype(np.uint8))
    extensions: list[list[int]] = [[] for _ in rows]
    contacts: list[dict] = []
    for component, (x, y, w, h, area) in enumerate(stats[1:], 1):
        if area < 12 or w < 2 or h < 4:
            continue
        yy, xx = np.where(labels[y:y+h, x:x+w] == component)
        yy += y
        xx += x
        counts = [np.count_nonzero((xx >= a) & (xx < c) & (yy >= b) & (yy < d)) for a,b,c,d in boxes]
        owner = int(np.argmax(counts))
        left, top, right, bottom = padded[owner]
        outside = (yy < top) | (yy >= bottom) | (xx < left) | (xx >= right)
        if not 4 <= outside.sum() <= area - 4 or counts[owner] < .65 * area:
            continue
        if counts[owner] >= .83 * area and xx.min() >= left and xx.max() < right:
            extensions[owner].append(component)
            continue

        # A dark component can join one stroke from each of two neighboring
        # rows. Look for a narrow neck near the band boundary. Both fragments
        # must already fit inside their respective padded crops to clear it.
        other = max((i for i in range(len(rows)) if i != owner), key=counts.__getitem__)
        resolved = False
        if abs(other-owner) == 1 and counts[other] >= .12 * area:
            upper, lower = sorted((owner, other))
            joint = int(boxes[lower, 1])
            profile = np.bincount(yy-y, minlength=h)
            choices = [k for k in range(joint-5, joint+6) if y+2 <= k < y+h-2]
            if choices:
                neck = min(choices, key=lambda k: (int(profile[k-y]), abs(k-joint)))
                if profile[neck-y] <= .20 * profile.max():
                    resolved = True
                    for row, mask in [(upper, yy < neck), (lower, yy >= neck)]:
                        a,b,c,d = padded[row]
                        outside_row = (xx < a) | (xx >= c) | (yy < b) | (yy >= d)
                        if np.count_nonzero(mask & outside_row) >= 4:
                            resolved = False
                    if resolved:
                        contacts.append(dict(component=component, rows=[upper+1, lower+1], neck=neck,
                                             status="both fragments within their crops"))
        if not resolved:
            contacts.append(dict(component=component, rows=[owner+1], status="ambiguous clipping"))

    crops = []
    records = []
    for (left, top, right, bottom), keep in zip(padded, extensions, strict=True):
        y0, y1 = top, bottom
        if keep:
            y0 = max(0, min(top, min(int(stats[k, 1]) - 1 for k in keep)))
            y1 = min(height, max(bottom, max(int(stats[k, 1] + stats[k, 3]) + 1 for k in keep)))
        crop = rgb[y0:y1, left:right].copy()
        if keep:
            owned = np.isin(labels[y0:y1, left:right], keep)
            outside_band = ((np.arange(y0, y1) < top) | (np.arange(y0, y1) >= bottom))[:, None]
            neighbors = (foreground(crop) > 0) & outside_band & ~owned
            mask = cv2.dilate(neighbors.astype(np.uint8), np.ones((3, 3), np.uint8))
            mask &= outside_band.astype(np.uint8)
            mask[owned] = 0
            crop = cv2.inpaint(crop, mask, 2, cv2.INPAINT_TELEA)
        crops.append(crop)
        records.append(dict(rectified_capture=[left,y0,right,y1], restored_components=keep))
    return crops, records, contacts


def apply_contact_review(rgb: np.ndarray, ink: np.ndarray, crops: list[np.ndarray], records: list[dict],
                         contacts: list[dict], decisions: list[dict]) -> None:
    """Assign reviewed contact pixels and extend only the crops that own them."""
    flagged = {item["component"]: item for item in contacts if item["status"] == "ambiguous clipping"}
    _, labels, _, _ = cv2.connectedComponentsWithStats((ink > 0).astype(np.uint8))
    owners = np.zeros(ink.shape, dtype=np.int32)
    for decision in decisions:
        component = decision["component"]
        if component not in flagged:
            raise ValueError(f"component {component} is not an unresolved clipping flag")
        rows = decision["rows"]
        if not rows or any(not 1 <= row <= len(records) or "rectified_capture" not in records[row-1] for row in rows):
            raise ValueError("reviewed contact must name valid body rows")
        yy, xx = np.where(labels == component)
        if len(rows) == 1:
            owners[yy, xx] = rows[0]
        elif len(rows) == 2 and rows[1] == rows[0] + 1 and yy.min() < decision["split_y"] <= yy.max():
            owners[yy, xx] = np.where(yy < decision["split_y"], rows[0], rows[1])
        else:
            raise ValueError("a split contact must name adjacent rows and a cut through its ink")
        flagged.pop(component).update(decision, status="reviewed contact")

    for row, (crop, record) in enumerate(zip(crops, records, strict=True), 1):
        if "rectified_capture" not in record:
            continue
        left, top, right, bottom = record["rectified_capture"]
        yy, xx = np.where(owners == row)
        if len(yy) and (xx.min() < left or xx.max() >= right):
            raise ValueError("reviewed contact falls outside the row's horizontal crop")
        start = min(top, max(0, int(yy.min()) - 1)) if len(yy) else top
        end = max(bottom, min(len(rgb), int(yy.max()) + 2)) if len(yy) else bottom
        ownership = owners[start:end, left:right]
        own = ownership == row
        other = (ownership != 0) & ~own
        if start == top and end == bottom and not other.any() and not own.any():
            continue
        repaired = rgb[start:end, left:right].copy()
        repaired[top-start:bottom-start] = crop
        added = ((np.arange(start, end) < top) | (np.arange(start, end) >= bottom))[:, None]
        neighbors = (foreground(repaired) > 0) & added & ~own
        mask = cv2.dilate(neighbors.astype(np.uint8), np.ones((3, 3), np.uint8))
        mask &= added.astype(np.uint8)
        mask[other] = 1
        mask[own] = 0
        repaired = cv2.inpaint(repaired, mask, 2, cv2.INPAINT_TELEA)
        repaired[own] = rgb[start:end, left:right][own]
        crops[row-1] = repaired
        record["rectified_capture"] = [left, start, right, end]
        record["reviewed_pixels_recovered"] = int(np.count_nonzero(own & added))
        record["reviewed_neighbor_pixels_masked"] = int(other.sum())


def write_recovered_page(output: Path, rgb: np.ndarray, ink: np.ndarray, rows: list[dict],
                         side_padding: int = 0, heading: tuple[np.ndarray, list[int]] | None = None,
                         contact_review: dict | None = None) -> dict:
    crops, records, contacts = recovery_patches(rgb, ink, rows)
    width = rgb.shape[1]
    if heading is not None:
        crop, box = heading
        crops.insert(0, crop)
        records.insert(0, dict(role="heading", source_capture=box, restored_components=[]))
        width = max(width, crop.shape[1])
        for contact in contacts:
            contact["rows"] = [row + 1 for row in contact["rows"]]
    margins = [side_padding] * len(crops)
    if contact_review is not None:
        apply_contact_review(rgb, ink, crops, records, contacts, contact_review["contacts"])
        for key, margin in contact_review.get("row_side_padding", {}).items():
            row = int(key)
            if not 1 <= row <= len(crops) or not isinstance(margin, int) or margin < 0:
                raise ValueError("reviewed recognition padding must name a valid row and be nonnegative")
            margins[row-1] = margin
            records[row-1]["recognition_side_padding"] = margin
    width = max(width + 2 * side_padding, max(c.shape[1] + 2*p for c,p in zip(crops,margins,strict=True)))
    height = sum(c.shape[0]+16 for c in crops)
    image = np.full((height,width,3), 255, dtype=np.uint8)
    top = 0
    for crop, record, margin in zip(crops, records, margins, strict=True):
        h,w = crop.shape[:2]
        if h < 36 or w <= 16:
            raise ValueError("a recovered row is too small for standard PAGE padding")
        image[top:top+h, margin:margin+w] = crop
        record["ocr_box"] = [8, top+6, w+2*margin-8, top+h-6]
        top += h+16
    raster = output / "recovered.png"
    page = output / "recovered.page.xml"
    Image.fromarray(image).save(raster)
    page.write_text(page_geometry_xml({}, dict(lines=[dict(bbox=r["ocr_box"]) for r in records]),
                                      raster.name, width, height), encoding="utf-8")
    receipt = dict(raster_sha256=digest(raster), page_sha256=digest(page), rows=records, contacts=contacts)
    if side_padding:
        receipt["recognition_side_padding"] = side_padding
    return receipt


def prepare(image: Path, output: Path, region: list[int] | None, min_pitch: int, max_slope: float,
            restore_clipping: bool = False, recognition_side_padding: int = 0,
            ignore_frame_ink: bool = False, remove_left_frame: bool = False,
            keep_detached_ink: bool = False, heading_region: list[int] | None = None,
            contact_review_path: Path | None = None) -> dict:
    if min_pitch < 8 or not 0 < max_slope <= .25:
        raise ValueError("use a minimum row pitch of at least 8 pixels and a positive slope limit at most .25")
    if recognition_side_padding < 0 or (recognition_side_padding and not restore_clipping):
        raise ValueError("recognition side padding must be nonnegative and requires clipping recovery")
    if heading_region is not None and not restore_clipping:
        raise ValueError("a separate heading region requires clipping recovery")
    if contact_review_path is not None and not restore_clipping:
        raise ValueError("a contact review requires clipping recovery")
    automatic = region is None
    heading = None
    with Image.open(image) as scan:
        rgb = np.asarray(scan.convert("RGB"))
        if region is None or (ignore_frame_ink and not remove_left_frame):
            full_ink = foreground(rgb)
        if region is None:
            region = body_region(full_ink, min_pitch)
        x0, y0, x1, y1 = region
        if not (0 <= x0 < x1 <= scan.width and 0 <= y0 < y1 <= scan.height):
            raise ValueError("region must be inside the source image")
        if heading_region is not None:
            left, top, right, bottom = heading_region
            if not (0 <= left < right <= scan.width and 0 <= top < bottom <= y0):
                raise ValueError("heading region must be inside the image and above the body")
            if right - left <= 16 or bottom - top < 36:
                raise ValueError("heading region is too small for standard PAGE padding")
            heading = (rgb[top:bottom, left:right], heading_region)
        rgb = rgb[y0:y1, x0:x1]
    if remove_left_frame:
        rgb, layout_ink = mask_left_frame(rgb, foreground(rgb))
        if ignore_frame_ink:
            layout_ink = suppress_frame_ink(layout_ink, min_pitch)
    elif ignore_frame_ink:
        layout_ink = suppress_frame_ink(full_ink, min_pitch)[y0:y1, x0:x1]
    else:
        layout_ink = foreground(rgb)
    deskewed, ink, slope = rectify(rgb, layout_ink, max_slope)
    limits = bands(ink, min_pitch)
    if restore_clipping or keep_detached_ink:
        recovery_ink = foreground(deskewed)
        if ignore_frame_ink:
            recovery_ink = suppress_frame_ink(recovery_ink, min_pitch)
    rows = row_boxes(recovery_ink if keep_detached_ink else ink, limits, min_pitch, keep_detached_ink)
    output.mkdir(parents=True, exist_ok=False)
    raster = output / "rectified.png"
    Image.fromarray(deskewed).save(raster)
    xml = output / "rows.page.xml"
    height, width = ink.shape
    xml.write_text(page_geometry_xml({}, dict(lines=[dict(bbox=r["rectified_box"]) for r in rows]),
                                     raster.name, width, height), encoding="utf-8")
    receipt = dict(schema="sloped-row-recovery-v1", source=image.name, source_sha256=digest(image),
                   region=region, region_selection="automatic" if automatic else "manual",
                   slope=slope, min_pitch=min_pitch, max_slope=max_slope,
                   source_mapping="local source y = rectified y + round(slope * (rectified x - region width // 2)); add region origin",
                   raster_sha256=digest(raster), page_sha256=digest(xml), rows=rows)
    if ignore_frame_ink:
        receipt["ignore_frame_ink"] = True
    if remove_left_frame:
        receipt["mask_left_frame"] = True
    if keep_detached_ink:
        receipt["keep_detached_ink"] = True
    contact_review = None
    if contact_review_path is not None:
        review_bytes = contact_review_path.read_bytes()
        contact_review = json.loads(review_bytes)
        if (contact_review["rectified_sha256"] != receipt["raster_sha256"]
                or contact_review["layout_sha256"] != receipt["page_sha256"]):
            raise ValueError("the contact review was made on a different rectified image or row layout")
        receipt["contact_review_sha256"] = hashlib.sha256(review_bytes).hexdigest()
    if restore_clipping:
        receipt["recovered_page"] = write_recovered_page(
            output, deskewed, recovery_ink, rows, recognition_side_padding, heading, contact_review)
    (output / "manifest.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
    return receipt


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("image",type=Path)
    parser.add_argument("output",type=Path)
    parser.add_argument("--region", type=int,nargs=4,metavar=("LEFT","TOP","RIGHT","BOTTOM"),
                        help="Override the automatically detected body region.")
    parser.add_argument("--min-pitch", type=int,default=25)
    parser.add_argument("--max-slope",type=float,default=.075)
    parser.add_argument("--restore-clipping",action="store_true",
                        help="Also create a PAGE layout with recovered outer strokes.")
    parser.add_argument("--recognition-side-padding", type=int, default=0,
                        help="Add white pixels to both sides of each recovered OCR crop.")
    parser.add_argument("--ignore-frame-ink", action="store_true",
                        help="Exclude oversized ink components when finding and repairing rows.")
    parser.add_argument("--mask-left-frame", action="store_true",
                        help="Remove the dark surround before the left edge of the paper.")
    parser.add_argument("--keep-detached-ink", action="store_true",
                        help="Retain all ink groups across each row in the selected body region.")
    parser.add_argument("--heading-region", type=int, nargs=4, metavar=("LEFT","TOP","RIGHT","BOTTOM"),
                        help="Include a separate heading above the recovered body rows.")
    parser.add_argument("--contact-review", type=Path,
                        help="Apply reviewed contact assignments tied to the rectified image.")
    args = parser.parse_args()
    if args.output.exists():
        parser.error("choose a new output directory")
    result = prepare(
        args.image, args.output, args.region, args.min_pitch, args.max_slope,
        restore_clipping=args.restore_clipping, recognition_side_padding=args.recognition_side_padding,
        ignore_frame_ink=args.ignore_frame_ink, remove_left_frame=args.mask_left_frame,
        keep_detached_ink=args.keep_detached_ink, heading_region=args.heading_region,
        contact_review_path=args.contact_review)
    print(f"Prepared {len(result['rows'])} rows at slope {result['slope']:+.4f}")


if __name__ == "__main__":
    main()
