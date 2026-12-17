#!/usr/bin/env python3
"""Evaluate frozen adapted NOMIKOS checkpoints on untouched test-split line tensors."""
from __future__ import annotations

import argparse
import hashlib
import json
import sys
import time
from pathlib import Path

import torch

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / "work"
RESULTS = ROOT / "results"
sys.path.insert(0, str(Path(__file__).resolve().parent))
import score as scorer  # noqa: E402
import fine_tune as ft  # noqa: E402

from nomikos_inference.export.calamari.checkpoint import load_calamari_checkpoint  # noqa: E402


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def pooled_metrics(references: list[str], readings: list[str]) -> dict:
    out = {}
    for profile in scorer.PROFILES:
        edits = 0
        scalars = 0
        for ref, read in zip(references, readings, strict=True):
            a = scorer.normalize(ft.nfc(ref), profile)
            b = scorer.normalize(ft.nfc(read), profile)
            edits += scorer.distance(a, b)
            scalars += len(a)
        out[profile] = dict(edits=edits, reference=scalars,
                            cer=(edits / scalars) if scalars else None)
    return out


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--witness", required=True)
    parser.add_argument("--max-test-lines", type=int, default=0)
    parser.add_argument("--run-dir", type=Path)
    parser.add_argument("--dataset", type=Path, default=WORK / "dataset/dataset.json")
    parser.add_argument("--tensors-dir", type=Path, default=WORK / "tensors")
    parser.add_argument("--out", type=Path)
    parser.add_argument("--threads", type=int, default=4)
    args = parser.parse_args()
    run_dir = args.run_dir if args.run_dir is not None else (WORK / "adaptation" / args.witness)
    fit = json.loads((run_dir / "fit-frozen.json").read_text())
    weight = run_dir / fit["selected"]["weightFile"]
    assert sha256_file(weight) == fit["selected"]["weightSha256"]
    assert sha256_file(ft.BASE) == ft.BASE_SHA
    dataset = json.loads(args.dataset.read_text())
    test_records = [r for r in dataset["records"]
                    if r["witness"] == args.witness and r["split"] == "test" and r.get("trainingLabel")]
    test_records.sort(key=lambda r: r["id"])
    if args.max_test_lines and len(test_records) > args.max_test_lines:
        test_records = test_records[:args.max_test_lines]
    rows = ft.materialize(args.witness, test_records, None, args.tensors_dir)
    labels = [ft.nfc(r["record"]["trainingLabel"]) for r in rows]
    raw_refs = [r["record"]["rawReference"] for r in rows]
    torch.set_num_threads(args.threads)
    torch.set_num_interop_threads(1)
    base_model, base_meta = load_calamari_checkpoint(ft.BASE)
    adapted_model, adapted_meta = load_calamari_checkpoint(weight)
    assert adapted_meta.classes == fit.get("codecClasses", adapted_meta.classes)
    t0 = time.monotonic()
    base_pred = ft.decode_rows(base_model, rows, list(base_meta.charset))
    t_base = round(time.monotonic() - t0, 3)
    t0 = time.monotonic()
    adapted_pred = ft.decode_rows(adapted_model, rows, list(adapted_meta.charset))
    t_adapt = round(time.monotonic() - t0, 3)
    summary = {
        "witness": args.witness,
        "datasetRun": fit["datasetRun"],
        "selectedEpoch": fit["selected"]["epoch"],
        "selectedWeightSha256": fit["selected"]["weightSha256"],
        "baseTorchSha256": fit["baseTorchSha256"],
        "testLines": len(rows),
        "testPages": len({r["record"]["page"] for r in rows}),
        "baseSeconds": t_base,
        "adaptedSeconds": t_adapt,
        "againstTrainingLabel": {
            "base": pooled_metrics(labels, base_pred),
            "adapted": pooled_metrics(labels, adapted_pred),
        },
        "againstRawReference": {
            "base": pooled_metrics(raw_refs, base_pred),
            "adapted": pooled_metrics(raw_refs, adapted_pred),
        },
    }
    # Per-line audit record with normalized edit counts for primary profile and texts.
    line_rows = []
    for row, label, raw_ref, bp, ap in zip(rows, labels, raw_refs, base_pred, adapted_pred, strict=True):
        rec = row["record"]
        line_rows.append({
            "id": rec["id"], "page": rec["page"], "folio": rec["folio"],
            "trainingLabel": label, "rawReference": raw_ref,
            "baseText": bp, "adaptedText": ap,
            "lettersEditsBase": scorer.distance(scorer.normalize(label, "letters"), scorer.normalize(bp, "letters")),
            "lettersEditsAdapted": scorer.distance(scorer.normalize(label, "letters"), scorer.normalize(ap, "letters")),
            "lettersReference": len(scorer.normalize(label, "letters")),
        })
    summary["editConvergence"] = {
        "improvedLines": sum(1 for r in line_rows if r["lettersEditsAdapted"] < r["lettersEditsBase"]),
        "tiedLines": sum(1 for r in line_rows if r["lettersEditsAdapted"] == r["lettersEditsBase"]),
        "worsenedLines": sum(1 for r in line_rows if r["lettersEditsAdapted"] > r["lettersEditsBase"]),
    }
    if args.out is None:
        (run_dir / "test-evaluation.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2) + "\n")
        (run_dir / "test-line-scores.json").write_text(json.dumps(line_rows, ensure_ascii=False, indent=1) + "\n")
        out_path = RESULTS / f"adaptation-{args.witness}.json"
    else:
        out_path = args.out
        out_path.parent.mkdir(parents=True, exist_ok=True)
        out_path.with_suffix(".lines.json").write_text(json.dumps(line_rows, ensure_ascii=False, indent=1) + "\n")
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(json.dumps(summary, ensure_ascii=False, indent=2) + "\n")
    for key in ("againstTrainingLabel", "againstRawReference"):
        b = summary[key]["base"]["letters"]
        a = summary[key]["adapted"]["letters"]
        print(f"{args.witness} {key} letters: base {b['edits']}/{b['reference']} ({b['cer']*100:.2f}%) "
              f"-> adapted {a['edits']}/{a['reference']} ({a['cer']*100:.2f}%) "
              f"delta={(a['cer']-b['cer'])*100:+.2f} points")
    print("line convergence", summary["editConvergence"])


if __name__ == "__main__":
    main()
