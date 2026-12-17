#!/usr/bin/env python3
"""Independently recompute primary pooled metrics from saved page OCR outputs.

Uses a separately compiled C++ codepoint Levenshtein implementation for every page
and compares per-page edit counts and pooled totals against saved result JSON files.
"""
from __future__ import annotations

import argparse
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / "work"
RESULTS = ROOT / "results"
TRANSCRIPTIONS = ROOT / "sources/transcriptions.json"
HERE = Path(__file__).resolve().parent
CPP = HERE / "independent_distance.cpp"
EXE = WORK / "independent_distance"


def build() -> None:
    WORK.mkdir(parents=True, exist_ok=True)
    subprocess.run(["clang++", "-std=c++17", "-O3", str(CPP), "-o", str(EXE)], check=True)


def page_reference(page: dict) -> str:
    lines = []
    for col in page["columns"]:
        lines.extend(line["raw"] for line in col["lines"])
    return "\n".join(lines)


def encode(text: str) -> str:
    return " ".join(str(ord(ch)) for ch in text)


def cpp_distances(pairs: list[tuple[str, str]]) -> list[int]:
    payload = "".join(encode(a) + "\n" + encode(b) + "\n" for a, b in pairs)
    output = subprocess.check_output([str(EXE)], input=payload, text=True)
    values = [int(x) for x in output.split()]
    assert len(values) == len(pairs), (len(values), len(pairs))
    return values


def verify_run(run_name: str, score_file: Path, only_witness: list[str] | None = None) -> dict:
    sys.path.insert(0, str(HERE))
    import score as scorer
    parsed = json.loads(TRANSCRIPTIONS.read_text(encoding="utf-8"))
    saved = json.loads(score_file.read_text())
    pages_saved = {}
    for wid, data in saved["witnesses"].items():
        for label, row in data["pages"].items():
            pages_saved[(wid, label)] = row
    pairs = []
    meta = []
    for witness in parsed["witnesses"]:
        wid = witness["witness"]
        if only_witness and wid not in only_witness:
            continue
        for page in witness["pages"]:
            key = (wid, page["canvas_label"])
            if key not in pages_saved:
                continue
            path = WORK / "ocr" / run_name / wid / f"{page['canvas_label']}.json"
            if not path.exists():
                continue
            data = json.loads(path.read_text(encoding="utf-8"))
            reference = page_reference(page)
            reading = "\n".join(line.get("text", "") for line in data.get("lines", []))
            for profile in scorer.PROFILES:
                a = scorer.normalize(reference, profile)
                b = scorer.normalize(reading, profile)
                pairs.append((a, b))
                meta.append((key, profile, len(a), pages_saved[key]["metrics"][profile]["edits"]))
    distances = cpp_distances(pairs)
    totals = {}
    checked = 0
    for (key, profile, ref_len, saved_edits), edits in zip(meta, distances, strict=True):
        if saved_edits != edits or pages_saved[key]["metrics"][profile]["reference"] != ref_len:
            raise AssertionError((key, profile, saved_edits, edits))
        checked += 1
        key2 = (key[0], profile)
        edits_sum, ref_sum = totals.get(key2, (0, 0))
        totals[key2] = (edits_sum + edits, ref_sum + ref_len)
    for wid, data in saved["witnesses"].items():
        if only_witness and wid not in only_witness:
            continue
        for profile in scorer.PROFILES:
            if (wid, profile) not in totals:
                continue
            pooled = data["summary"]["profiles"][profile]["pooled"]
            edits, refs = totals[(wid, profile)]
            assert pooled["edits"] == edits and pooled["reference"] == refs, (wid, profile, pooled, edits, refs)
    return dict(run=run_name, scoreFile=str(score_file), pages_checked=len(pages_saved), profile_page_checks=checked,
                witnesses=sorted({k[0] for k in pages_saved}), status="verified")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--run-score", action="append", nargs=2, metavar=("RUN", "SCORE_FILE"))
    args = parser.parse_args()
    build()
    jobs = args.run_score or []
    for run_name, score_file in jobs:
        info = verify_run(run_name, Path(score_file))
        print(json.dumps(info))
    if not jobs:
        print("no --run-score pairs supplied")


if __name__ == "__main__":
    main()
