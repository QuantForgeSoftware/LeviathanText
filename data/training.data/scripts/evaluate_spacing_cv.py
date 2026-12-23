#!/usr/bin/env python3
"""Held-out physical-leaf cross-validation of Greek word-boundary precision/recall.

Folds are by physical leaf (folio number mod 3) over the training split only.
Each fold model is fit on the other two folds and scored on continuous
(spaces stripped) held-out reference lines at the production addition
threshold. Removal behaviour is not scored here: it only applies when a
space already exists in the recognizer output.
"""
from __future__ import annotations

import argparse
import json
import math
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import fit_spacing_model as fsm  # noqa: E402
import prepare_dataset as prep  # noqa: E402


def probability(model: dict, left: str, right: str) -> float:
    z = 0.0
    for feature in fsm.features(left, right):
        index = model["features"].get(feature)
        if index is not None:
            z += model["weights"][index]
    return 1.0 / (1.0 + math.exp(-z))


def score_fold(witness: str, held: set[str], threshold: float) -> dict:
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False) as tmp:
        path = Path(tmp.name)
    try:
        fsm.fit(witness, path, skip_folios=frozenset(held))
        model = json.loads(path.read_text(encoding="utf-8"))
    finally:
        path.unlink(missing_ok=True)
    tp = fp = fn = boundaries = 0
    for page in fsm.pages_for(witness):
        if prep.split_for_folio(page["folio_display"]) != "train":
            continue
        if page["folio_display"] not in held:
            continue
        for line in prep.ref_page_lines(page):
            for (left, right), is_gap in fsm.line_examples(line):
                boundaries += 1
                predicted = probability(model, left, right) >= threshold
                if predicted and is_gap:
                    tp += 1
                elif predicted:
                    fp += 1
                elif is_gap:
                    fn += 1
    precision = tp / (tp + fp) if tp + fp else 1.0
    recall = tp / (tp + fn) if tp + fn else 1.0
    return dict(heldPages=sorted(held), boundaries=boundaries, tp=tp, fp=fp, fn=fn,
                precision=round(precision, 4), recall=round(recall, 4),
                f1=round(2 * precision * recall / (precision + recall), 4) if precision + recall else 0.0)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--witness", action="append", default=["bezae", "bnf_grec17"])
    parser.add_argument("--folds", type=int, default=3)
    parser.add_argument("--threshold", type=float, default=0.70)
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    report = dict(threshold=args.threshold, folds=args.folds, witnesses={})
    for witness in args.witness:
        leaves = sorted({page["folio_display"] for page in fsm.pages_for(witness)
                         if prep.split_for_folio(page["folio_display"]) == "train"})
        fold_reports = []
        for fold in range(args.folds):
            held = {leaf for leaf in leaves if prep.leaf_number(leaf) % args.folds == fold}
            fold_reports.append(score_fold(witness, held, args.threshold))
        tp = sum(r["tp"] for r in fold_reports)
        fp = sum(r["fp"] for r in fold_reports)
        fn = sum(r["fn"] for r in fold_reports)
        precision = tp / (tp + fp) if tp + fp else 1.0
        recall = tp / (tp + fn) if tp + fn else 1.0
        report["witnesses"][witness] = dict(
            folds=fold_reports, tp=tp, fp=fp, fn=fn,
            precision=round(precision, 4), recall=round(recall, 4),
            f1=round(2 * precision * recall / (precision + recall), 4) if precision + recall else 0.0)
        print(witness, json.dumps(report["witnesses"][witness], indent=2))
    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        args.out.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
