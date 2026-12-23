#!/usr/bin/env python3
"""Select 'verified faint' training lines by measured crop brightness.

A training line is faint when its 48px tensor crop is bright on average
(few dark ink pixels). This script ranks the witness's train records by
mean pixel value and writes the faintest fraction as a JSON id list, so
fine_tune can apply contrast variation only to measured-faint records
instead of assuming faintness from page-level checks.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def mean_brightness(tensors_dir: Path, witness: str, page: str, idx: int) -> float:
    directory = tensors_dir / witness / page
    row = json.loads((directory / "tensors.json").read_text())[idx]
    raw = (directory / row["filename"]).read_bytes()
    return sum(raw) / len(raw)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--witness", required=True)
    parser.add_argument("--dataset", type=Path, default=ROOT / "work/dataset-v6/combined-dataset.json")
    parser.add_argument("--tensors-dir", type=Path, default=ROOT / "work/tensors-v6-combined")
    parser.add_argument("--fraction", type=float, default=0.25)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    assert 0 < args.fraction < 1
    records = [r for r in json.loads(args.dataset.read_text())["records"]
               if r["witness"] == args.witness and r["split"] == "train"]
    scored = [(mean_brightness(args.tensors_dir, r["witness"], r["page"], r["ocrLineIndex"]), r["id"])
              for r in records]
    scored.sort(reverse=True)  # brightest (faindest) first
    cutoff = max(1, round(len(scored) * args.fraction))
    selected = sorted(record_id for _, record_id in scored[:cutoff])
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps({
        "witness": args.witness, "fraction": args.fraction,
        "candidates": len(scored), "selected": len(selected),
        "thresholdMeanBrightness": scored[cutoff - 1][0], "ids": selected,
    }, indent=1) + "\n")
    print(args.witness, "faintest", len(selected), "of", len(scored),
          "threshold mean brightness", round(scored[cutoff - 1][0], 2))


if __name__ == "__main__":
    main()
