#!/usr/bin/env python3
"""Export a frozen adapted checkpoint to a local NOMIKOS CLI package."""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path

import onnx
import torch

from nomikos_inference.export.calamari.checkpoint import load_calamari_checkpoint
from nomikos_inference.export.calamari.export import export_calamari_onnx

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / "work"
MODELS = ROOT / "models"
INSTALLED_SHA = "ad92239e4c66096c833ae70c756529212adf10472fbe3ce1b558baa18a24006b"


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--witness", required=True)
    parser.add_argument("--run-dir", type=Path)
    parser.add_argument("--out-dir", type=Path,
                        help="Package directory; default models/<witness>-adapted.")
    parser.add_argument("--model-id", help="Descriptor modelId; default nomikos-training-data-<witness>-2026-12-17.")
    args = parser.parse_args()
    run_dir = args.run_dir if args.run_dir is not None else (WORK / "adaptation" / args.witness)
    fit_path = run_dir / "fit-frozen.json"
    fit = json.loads(fit_path.read_text())
    selected = fit["selected"]
    weight = run_dir / selected["weightFile"]
    assert sha256_file(weight) == selected["weightSha256"], "frozen weight hash mismatch"
    package = args.out_dir if args.out_dir is not None else MODELS / f"{args.witness}-adapted"
    package.mkdir(parents=True, exist_ok=True)
    destination = package / "adapted-nomikos.onnx"
    torch.set_num_threads(4)
    metadata = export_calamari_onnx(weight, destination)
    assert metadata.blank_index == 0 and metadata.line_height == 48
    assert metadata.classes == fit["codecClasses"], (metadata.classes, fit["codecClasses"])
    model = onnx.load(destination)
    onnx.checker.check_model(model)
    info = dict(
        frozenTorchSha256=selected["weightSha256"],
        onnxSha256=sha256_file(destination),
        onnxByteLength=destination.stat().st_size,
        onnxModuleVersion=onnx.__version__,
        torchVersion=torch.__version__,
        onnxOpsets={x.domain or "default": x.version for x in model.opset_import},
        onnxIrVersion=model.ir_version,
        classes=metadata.classes,
        blankIndex=metadata.blank_index,
        lineHeight=metadata.line_height,
        codecSha256=hashlib.sha256("\x1f".join(metadata.charset).encode("utf-8")).hexdigest(),
    )
    receipt = package / "training-receipt.json"
    receipt.write_text(json.dumps({
        "fitFrozen": fit,
        "fitFrozenSha256": sha256_file(fit_path),
        "onnxExport": info,
        "note": "Private local training-data adaptation; base NOMIKOS attribution retained in package metadata.",
    }, ensure_ascii=False, indent=2) + "\n")
    descriptor = {
        "formatVersion": 1,
        "modelId": args.model_id or f"nomikos-training-data-{args.witness}-2026-12-17",
        "baseWeightsSha256": INSTALLED_SHA,
        "weightsSha256": info["onnxSha256"],
        "trainingReceiptSha256": sha256_file(receipt),
        "classes": metadata.classes,
    }
    (package / "nomikos-adaptation.json").write_text(json.dumps(descriptor, indent=2) + "\n")
    (run_dir / "export.json").write_text(json.dumps({"package": str(package), **descriptor, "onnx": info}, indent=2) + "\n")
    print(json.dumps({"package": str(package), **descriptor, "onnxSha256": info["onnxSha256"]}, indent=2))


if __name__ == "__main__":
    main()
