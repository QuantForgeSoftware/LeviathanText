#!/usr/bin/env python3
"""2-fold physical-leaf splitting for disjoint-fold teacher training.

Bezae train leaves are split by physical leaf number parity: fold 0 holds
even leaves, fold 1 holds odd leaves.  A teacher for fold F is trained only
on the other fold, then used to align fold F.  The assembled pool is
independent: no page was trained on by the teacher that aligned it.

Validation and test records are never folded: they stay identical in every
fold dataset so model selection scores the same fixed crops.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / "work"
DEFAULT_SOURCE = WORK / "dataset-v6" / "combined-dataset.json"


def leaf_number(page: str) -> int:
    m = re.search(r"(\d+)", page)
    if not m:
        raise ValueError(f"no physical leaf number in page label {page!r}")
    return int(m.group(1))


def fold_of(page: str) -> int:
    """Fold 0 = even physical leaves, fold 1 = odd physical leaves."""
    return leaf_number(page) % 2


def make_fold_dataset(dataset: dict, keep_fold: int) -> dict:
    """Dataset whose train records come only from `keep_fold`.

    Non-train splits pass through untouched.  The summary is annotated with
    the fold and the train-page / train-line counts for that fold.
    """
    if keep_fold not in (0, 1):
        raise ValueError(f"keep_fold must be 0 or 1, got {keep_fold!r}")
    records = []
    for rec in dataset["records"]:
        if rec["split"] == "train" and fold_of(rec["page"]) != keep_fold:
            continue
        records.append(rec)
    out = dict(dataset)
    out["records"] = records
    summary = {}
    for wid, info in dataset.get("summary", {}).items():
        info = dict(info)
        train_pages = sorted({r["page"] for r in records
                              if r["witness"] == wid and r["split"] == "train"})
        info["fold"] = keep_fold
        info["foldTrainPages"] = len(train_pages)
        info["foldTrainLines"] = sum(1 for r in records
                                     if r["witness"] == wid and r["split"] == "train")
        summary[wid] = info
    out["summary"] = summary
    return out


def assemble_independent_dataset(base: dict, aligned: list[tuple[int, dict]]) -> dict:
    """Combine per-fold aligned datasets into one independent pool.

    `aligned` is a list of (fold, dataset) where each dataset must contain
    train records only from that fold (produced by aligning that fold with a
    teacher that never trained on it).  Validation and test records come
    from `base`.  Raises if any aligned train record belongs to another fold.
    """
    if sorted(f for f, _ in aligned) != [0, 1]:
        raise ValueError("aligned must contain exactly one dataset per fold (0 and 1)")
    train_records = []
    fold_report = {}
    for fold, dataset in sorted(aligned):
        own = [r for r in dataset["records"] if r["split"] == "train"]
        stray = [r for r in own if fold_of(r["page"]) != fold]
        if stray:
            raise ValueError(f"fold {fold} aligned dataset holds {len(stray)} "
                             f"train records from the other fold (e.g. {stray[0]['page']})")
        train_records.extend(own)
        fold_report[str(fold)] = dict(
            trainPages=len({r["page"] for r in own}), trainLines=len(own),
            datasetSha256=hashlib.sha256(json.dumps(dataset, sort_keys=True).encode()).hexdigest(),
        )
    records = train_records + [r for r in base["records"] if r["split"] != "train"]
    records.sort(key=lambda r: (r["witness"], r["split"] != "train", r["page"], r["ocrLineIndex"]))
    out = dict(base)
    out["records"] = records
    summary = {}
    for wid, info in base.get("summary", {}).items():
        info = dict(info)
        info["independentFolds"] = fold_report
        summary[wid] = info
    out["summary"] = summary
    out["independentPool"] = dict(folds=fold_report, trainLines=len(train_records))
    return out


def _write_dataset(out_dir: Path, dataset: dict) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    (out_dir / "dataset.json").write_text(json.dumps(dataset, ensure_ascii=False, indent=1) + "\n",
                                          encoding="utf-8")
    (out_dir / "summary.json").write_text(json.dumps(dataset.get("summary", {}),
                                                     ensure_ascii=False, indent=2) + "\n",
                                          encoding="utf-8")


def main() -> None:
    parser = argparse.ArgumentParser()
    sub = parser.add_subparsers(dest="command", required=True)
    make = sub.add_parser("make", help="Write a dataset with train records from one fold only.")
    make.add_argument("--source", type=Path, default=DEFAULT_SOURCE)
    make.add_argument("--keep-fold", type=int, required=True, choices=(0, 1))
    make.add_argument("--out-dir", type=Path, required=True)
    asm = sub.add_parser("assemble", help="Assemble the independent pool from aligned fold datasets.")
    asm.add_argument("--base", type=Path, default=DEFAULT_SOURCE)
    asm.add_argument("--aligned", action="append", required=True, metavar="FOLD=DATASET_JSON",
                     help="Repeat for fold 0 and fold 1, e.g. 0=work/dataset-folds/aligned-0/dataset.json")
    asm.add_argument("--out-dir", type=Path, required=True)
    args = parser.parse_args()
    if args.command == "make":
        dataset = json.loads(args.source.read_text(encoding="utf-8"))
        out = make_fold_dataset(dataset, args.keep_fold)
        _write_dataset(args.out_dir, out)
        for wid, info in out["summary"].items():
            print(f"fold {args.keep_fold} {wid}: {info['foldTrainPages']} train pages, "
                  f"{info['foldTrainLines']} train lines")
    else:
        base = json.loads(args.base.read_text(encoding="utf-8"))
        aligned = []
        for item in args.aligned:
            fold, path = item.split("=", 1)
            aligned.append((int(fold), json.loads(Path(path).read_text(encoding="utf-8"))))
        out = assemble_independent_dataset(base, aligned)
        _write_dataset(args.out_dir, out)
        print(json.dumps(out["independentPool"], indent=2))


if __name__ == "__main__":
    main()
