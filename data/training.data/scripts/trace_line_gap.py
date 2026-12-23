"""Locate the gap between two manuscript rows at three places across a scan."""
from __future__ import annotations

import numpy as np


def trace_line_gap(scan, box, start, end, *, adjust_ends=False):
    """Follow low ink between neighboring rows near an initial split.

    Use a central band for the middle point and inset bands for the endpoints
    so page borders and empty margins have less influence. Keep the search
    local to avoid crossing the text into the next gap.
    """
    left, top, right, bottom = box
    gray = np.asarray(scan.crop(box).convert("L"), dtype=np.float32)
    height, width = gray.shape
    if height < 7 or width < 8:
        raise ValueError("scan region is too small to trace")
    radius = max(2, round(height * .18))
    anchors = [start, (start + end) // 2, end]
    for index in (range(3) if adjust_ends else (1,)):
        position = (0.13, 0.50, 0.87)[index]
        first = round(width * (position - .09))
        last = max(first + 1, round(width * (position + .09)))
        band = gray[:, first:last]
        paper = np.percentile(band, 85, axis=0)
        ink = np.maximum(paper - band, 0).mean(axis=1)
        smooth = np.convolve(ink, [1/4, 1/2, 1/4], mode="same")
        center = anchors[index] - top
        candidates = range(max(2, center-radius), min(height-3, center+radius)+1)
        if not candidates:
            continue
        # A flat or faint band gives little reason to leave the initial split.
        scale = max(1, np.percentile(smooth, 90))
        def cost(row):
            return (smooth[row] / scale + .20 * ((row-center)/radius)**2,
                    abs(row-center), row)
        anchors[index] = top + min(candidates, key=cost)
    return anchors
