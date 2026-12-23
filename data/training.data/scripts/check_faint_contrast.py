#!/usr/bin/env python3
"""Faint-line check: OCR accuracy at half ink contrast vs original.

Runs the versioned v4 package with guarded segment layout on validation
pages, once on the original image and once on a copy blended 50% toward
white. Scores concatenated letter accuracy against the training
reference. Faint copies are generated on the fly; originals untouched.
"""
from __future__ import annotations

import argparse
import json
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import evaluate_ocr  # noqa: E402
import fit_spacing_model as fsm  # noqa: E402
import prepare_dataset as prep  # noqa: E402
import score  # noqa: E402
from PIL import Image, ImageEnhance  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
REPO = ROOT.parents[1]
CLI = REPO / "src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll"


def faint_copy(src: Path, dst: Path, factor: float) -> None:
    with Image.open(src) as image:
        rgb = image.convert("RGB")
        white = Image.new("RGB", rgb.size, (255, 255, 255))
        Image.blend(rgb, white, factor).save(dst, "JPEG", quality=95)


def run_ocr(image: Path, out: Path, package: Path) -> dict:
    subprocess.run(["dotnet", str(CLI), "image", "ocr", str(image), str(out),
                    "--mode", "segment", "--format", "json",
                    "--package", str(package), "--guarded-layout-recovery"],
                   check=True, stdout=subprocess.DEVNULL)
    return json.loads(out.read_text(encoding="utf-8"))


def letter_accuracy(reference: str, ocr: dict) -> dict:
    predicted = " ".join(line.get("text", "") for line in ocr.get("lines", []))
    edits = score.distance(score.normalize(reference, "letters"),
                           score.normalize(predicted, "letters"))
    ref_len = len(score.normalize(reference, "letters"))
    return dict(lines=len(ocr.get("lines", [])), refLetters=ref_len, edits=edits,
                accuracy=round(1.0 - edits / ref_len, 4) if ref_len else None)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--pages", nargs="+", default=["bezae:115v", "bezae:194v", "bnf_grec17:14r"])
    parser.add_argument("--factor", type=float, default=0.5)
    parser.add_argument("--out", type=Path, default=ROOT / "results/faint-contrast-check.json")
    args = parser.parse_args()
    manifest = json.loads((ROOT / "models/versions.json").read_text(encoding="utf-8"))
    pages = {(e["witness"], p["canvas_label"]): p
             for e in json.loads((ROOT / "sources/transcriptions-v2.json").read_text(encoding="utf-8"))["witnesses"]
             for p in e["pages"]}
    report = dict(factor=args.factor, packageVersion="v4", pages=[])
    for spec in args.pages:
        witness, label = spec.split(":")
        page = pages[(witness, label)]
        assert prep.split_for_folio(page["folio_display"]) == "validation", spec
        image = ROOT / "images" / witness / f"{label}.jpg"
        package = ROOT / manifest["packages"]["v4"][witness]["path"]
        work = args.out.parent / f"faint-check-{witness}-{label}"
        work.mkdir(parents=True, exist_ok=True)
        faint = work / "faint.jpg"
        faint_copy(image, faint, args.factor)
        original = letter_accuracy(evaluate_ocr.page_reference_training(page),
                                   run_ocr(image, work / "original.json", package))
        faint_result = letter_accuracy(evaluate_ocr.page_reference_training(page),
                                       run_ocr(faint, work / "faint.json", package))
        report["pages"].append(dict(witness=witness, page=label, original=original, faint=faint_result))
        print(spec, "original", original, "faint", faint_result)
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
