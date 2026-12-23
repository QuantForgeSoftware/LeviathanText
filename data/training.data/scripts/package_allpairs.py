#!/usr/bin/env python3
"""Promote the seed-17 rebuilt all-pair packages to a versioned manifest entry.

Copies the exported packages from work/plan-review-v8/models/<witness>-rebuilt-all
into models/<version>/<witness>-adapted, gives each a unique modelId, and
records weights, receipt, dataset and spacing hashes in models/versions.json.
Weights and receipts are copied byte-for-byte; only the descriptor modelId
changes.  Refuses to overwrite an existing version unless --force is given.
"""
from __future__ import annotations
import argparse
import hashlib
import json
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCES = {
    "bezae": ("bezae-rebuilt-all", "bezae-newpairs-all"),
    "bnf_grec17": ("bnf_grec17-rebuilt-all", "bnf-newpairs-all"),
    "trinity_o424": ("trinity_o424-rebuilt-all", "trinity-newpairs-all"),
}
WITNESSES = ("bezae", "bnf_grec17", "trinity_o424")


def sha256_file(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--version", default="v4")
    parser.add_argument("--date", default="2026-12-22")
    parser.add_argument("--source-root", type=Path,
                        default=ROOT / "work/plan-review-v8/models")
    parser.add_argument("--force", action="store_true")
    args = parser.parse_args()
    manifest_path = ROOT / "models/versions.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    if args.version in manifest["packages"] and not args.force:
        raise SystemExit(f"{args.version} already present in versions.json; use --force to replace")
    entries = {}
    seen_model_ids = {entry["modelId"] for packages in manifest["packages"].values()
                      for entry in packages.values()}
    for witness in WITNESSES:
        source_name, fit_name = SOURCES[witness]
        source = args.source_root / source_name
        fit = json.loads((ROOT / f"work/adaptation-v6/{fit_name}/fit-frozen.json")
                         .read_text(encoding="utf-8"))
        if fit.get("witness") != witness or fit.get("optimizer", {}).get("seed") != 20261217:
            raise SystemExit(f"{fit_name}/fit-frozen.json is not the seed-20261217 {witness} fit")
        descriptor = json.loads((source / "nomikos-adaptation.json").read_text(encoding="utf-8"))
        assert sha256_file(source / "adapted-nomikos.onnx") == descriptor["weightsSha256"]
        assert sha256_file(source / "training-receipt.json") == descriptor["trainingReceiptSha256"]
        model_id = f"nomikos-rebuilt-{args.version}-{witness}-{args.date}"
        if model_id in seen_model_ids:
            raise SystemExit(f"duplicate modelId {model_id}")
        seen_model_ids.add(model_id)
        dest = ROOT / f"models/{args.version}/{witness}-adapted"
        if dest.exists() and not args.force:
            raise SystemExit(f"{dest} already exists; use --force to replace")
        if dest.exists():
            shutil.rmtree(dest)
        dest.mkdir(parents=True)
        shutil.copyfile(source / "adapted-nomikos.onnx", dest / "adapted-nomikos.onnx")
        shutil.copyfile(source / "training-receipt.json", dest / "training-receipt.json")
        descriptor = dict(descriptor, modelId=model_id)
        (dest / "nomikos-adaptation.json").write_text(
            json.dumps(descriptor, indent=2) + "\n", encoding="utf-8")
        assert sha256_file(dest / "adapted-nomikos.onnx") == descriptor["weightsSha256"]
        assert sha256_file(dest / "training-receipt.json") == descriptor["trainingReceiptSha256"]
        entry = {
            "path": f"models/{args.version}/{witness}-adapted",
            "descriptor": f"models/{args.version}/{witness}-adapted/nomikos-adaptation.json",
            "receipt": f"models/{args.version}/{witness}-adapted/training-receipt.json",
            "modelId": model_id,
            "weightsSha256": descriptor["weightsSha256"],
            "trainingReceiptSha256": descriptor["trainingReceiptSha256"],
            "classes": descriptor["classes"],
            "seed": 20261217,
            "fitRun": f"work/adaptation-v6/{fit_name}",
            "datasetSha256": fit["datasetSha256"],
            "splitRule": "run_ocr.split_for_folio (physical leaf, residue mod 20)",
            "selectedEpoch": fit["selected"]["epoch"],
        }
        if witness in manifest.get("wordSpacing", {}):
            entry["spacingSha256"] = manifest["wordSpacing"][witness]["sha256"]
        entries[witness] = entry
        print(f"{witness}: {dest} modelId={model_id}")
    manifest["packages"][args.version] = entries
    manifest.setdefault("packageNotes", {})[args.version] = (
        "Seed-20261217 rebuilt all-pair packages (all three witnesses, 3-epoch 600-line "
        "budget). Unique modelIds and manifest hashes; weights and receipts byte-identical "
        "to the work/plan-review-v8 exports. Fresh-leaf confirmation pending.")
    manifest_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n",
                             encoding="utf-8")
    print(f"versions.json updated: {args.version} added")


if __name__ == "__main__":
    main()
