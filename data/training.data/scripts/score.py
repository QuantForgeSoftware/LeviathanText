#!/usr/bin/env python3
"""Scoring helpers for the training-data evaluation.

Profiles:
  full_text          NFC -> Unicode default full case fold -> NFC, retaining all
                     spaces, punctuation, marks, editorial signs and line breaks
                     (matches LeviathanText.Evaluation TextComparison CaseInsensitiveNfc).
  strict             NFC scalar Levenshtein (case, marks, brackets, punctuation, whitespace).
  letters            NFD lowercase, fold ς/ϲ to σ, keep Greek base letters α–ω only.
  letters_and_spaces letters plus normalized single whitespace separators.
CER is edits / reference scalars, pooled by summing edits and reference scalars.
"""
from __future__ import annotations

import json
import re
import unicodedata
from pathlib import Path

PROFILES = ("full_text", "strict", "letters", "letters_and_spaces")


def normalize(text: str, profile: str) -> str:
    if profile == "full_text":
        return unicodedata.normalize("NFC", unicodedata.normalize("NFC", text).casefold())
    if profile == "strict":
        return unicodedata.normalize("NFC", text)
    if profile not in ("letters", "letters_and_spaces"):
        raise ValueError(f"unknown profile: {profile}")
    folded = unicodedata.normalize("NFD", text).lower().translate(str.maketrans("ϲς", "σσ"))
    if profile == "letters":
        return "".join(ch for ch in folded if "\u03b1" <= ch <= "\u03c9")
    kept = "".join(ch for ch in folded if ("\u03b1" <= ch <= "\u03c9") or ch.isspace())
    return re.sub(r"\s+", " ", kept).strip()


def distance(reference: str, reading: str) -> int:
    """Unit-cost Levenshtein distance (Myers bit-vector implementation)."""
    if reference == reading:
        return 0
    if len(reference) < len(reading):
        reference, reading = reading, reference
    if not reading:
        return len(reference)
    m = len(reference)
    mask = (1 << m) - 1
    high = 1 << (m - 1)
    peq: dict[str, int] = {}
    for i, ch in enumerate(reference):
        peq[ch] = peq.get(ch, 0) | (1 << i)
    pv = mask
    mv = 0
    score = m
    for ch in reading:
        eq = peq.get(ch, 0)
        xv = eq | mv
        xh = (((eq & pv) + pv) ^ pv) | eq
        ph = mv | (~(xh | pv) & mask)
        mh = pv & xh
        if ph & high:
            score += 1
        elif mh & high:
            score -= 1
        ph = ((ph << 1) | 1) & mask
        mh = (mh << 1) & mask
        pv = mh | (~(xv | ph) & mask)
        mv = ph & xv
    return score


def score(reference: str, reading: str) -> dict:
    result = {}
    for profile in PROFILES:
        expected = normalize(reference, profile)
        actual = normalize(reading, profile)
        edits = distance(expected, actual)
        result[profile] = dict(
            edits=edits,
            reference=len(expected),
            cer=(edits / len(expected)) if expected else (0.0 if edits == 0 else None),
        )
    return result


def pool(rows: list[dict]) -> dict:
    result = {}
    for profile in PROFILES:
        edits = sum(row[profile]["edits"] for row in rows)
        reference = sum(row[profile]["reference"] for row in rows)
        result[profile] = dict(edits=edits, reference=reference,
                               cer=(edits / reference) if reference else None,
                               pages=len(rows))
    return result


def summarize_pages(page_scores: dict[str, dict]) -> dict:
    rows = list(page_scores.values())
    pooled = pool(rows)
    by = {}
    for profile in PROFILES:
        values = [r[profile]["cer"] for r in rows if r[profile]["cer"] is not None]
        by[profile] = dict(
            pooled=pooled[profile],
            pageMeanCer=(sum(values) / len(values)) if values else None,
            pagesScored=len(values),
        )
    return by


def main() -> None:
    import argparse

    parser = argparse.ArgumentParser()
    parser.add_argument("reference", type=Path)
    parser.add_argument("reading", type=Path)
    args = parser.parse_args()
    reference = args.reference.read_text(encoding="utf-8").strip()
    data = json.loads(args.reading.read_text(encoding="utf-8"))
    if isinstance(data, dict) and "lines" in data:
        reading = "\n".join(line.get("text", "") for line in data["lines"])
    else:
        reading = args.reading.read_text(encoding="utf-8").strip()
    print(json.dumps(score(reference, reading), indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
