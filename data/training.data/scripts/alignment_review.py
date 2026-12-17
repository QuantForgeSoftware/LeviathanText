#!/usr/bin/env python3
"""Build audit files for corrected references and v2 training-pair alignment."""
from __future__ import annotations
import csv, hashlib, json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / "work"
OUT = WORK / "review-v2-20261217"
DATASET = WORK / "dataset-v2/dataset.json"
REJECTED = WORK / "dataset-v2/rejected.json"
OLD_FLAGS = WORK / "plan-review-20261217/fit-review.tsv"


def rank(key: str) -> bytes:
    return hashlib.sha256(("20261217-audit:" + key).encode()).digest()


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    data = json.loads(DATASET.read_text())
    rec = {r["id"]: r for r in data["records"]}
    rejected = json.loads(REJECTED.read_text())
    old_flags = list(csv.DictReader(OLD_FLAGS.open(encoding="utf-8"), delimiter="\t"))
    rows = []
    for r in old_flags:
        nr = rec.get(r["id"])
        rows.append(dict(
            old_id=r["id"], image=r["image"], imageSHA256=r["imageSHA256"],
            bbox_xyxy=r["bbox_xyxy"], old_alignment=r["alignment"], old_reading=r["reading"],
            old_assignedColumn=r["assignedColumn"], old_assignedRow=r["assignedRow"],
            old_assignedText=r["assignedText"], old_assignedCost=r["assignedCost"],
            old_nearColumn=r["nearColumn"], old_nearRow=r["nearRow"],
            old_nearText=r["nearText"], old_nearCost=r["nearCost"],
            new_status="accepted-corrected-row" if nr else "rejected-or-not-emitted",
            new_refRow=None if not nr else nr["refLineIndex"] + 1,
            new_rawReference=None if not nr else nr["rawReference"],
            new_textCost=None if not nr else nr["textCost"],
            new_nearCost=None if not nr else nr["nearCost"],
            new_costGap=None if not nr else nr["costGap"],
            reason=("old positional pair corrected to different reference row" if nr
                    else "old positional pair no longer emitted after monotone alignment"),
        ))
    with (OUT / "old-flags-resolution.tsv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0]), delimiter="\t", lineterminator="\n")
        writer.writeheader(); writer.writerows(rows)
    summary = {"oldFlags": len(rows),
               "oldFlagsStillAcceptedWithSameOcrLine": sum(1 for x in rows if x["new_status"].startswith("accepted")),
               "oldFlagsRemoved": sum(1 for x in rows if x["new_status"] == "rejected-or-not-emitted"),
               "byWitness": {}}
    for wid in ("bezae", "bnf_grec17", "trinity_o424"):
        accepted = [r for r in data["records"] if r["witness"] == wid and r["split"] == "train"
                    and r["trainingLabel"] and r["capacityOk"]]
        rejected_w = [r for r in rejected if r["witness"] == wid and r["split"] == "train"]
        # Deterministic stratified sample: 100 accepted and up to 100 rejected across reasons/splits.
        acc_sorted = sorted(accepted, key=lambda r: rank(r["id"]))
        rej_sorted = sorted(rejected_w, key=lambda r: rank(f"{r['reason']}:{r.get('ocrLineIndex')}:{r['page']}"))
        (OUT / f"accepted-sample-100-{wid}.json").write_text(
            json.dumps(acc_sorted[:100], ensure_ascii=False, indent=1) + "\n")
        (OUT / f"rejected-sample-{wid}.json").write_text(
            json.dumps(rej_sorted[:100], ensure_ascii=False, indent=1) + "\n")
        summary["byWitness"][wid] = {
            "trainAccepted": len(accepted), "trainRejected": len(rejected_w),
            "acceptedSample": min(100, len(accepted)), "rejectedSample": min(100, len(rejected_w)),
            "rejectedReasons": {reason: sum(1 for r in rejected_w if r["reason"] == reason)
                                for reason in sorted({r["reason"] for r in rejected_w})},
        }
    (OUT / "summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2) + "\n")
    print(json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
