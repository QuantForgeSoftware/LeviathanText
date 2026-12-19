#!/usr/bin/env python3
"""Fine-tune the installed NOMIKOS checkpoint on aligned training-design lines.

The test split is never materialized during fitting or epoch selection.  One
frozen checkpoint is selected per witness by lowest validation letters CER
(earliest epoch on ties) and written under work/adaptation/<witness>/.

Run with:
  PYTHONPATH=.artifacts/experiments/greek-htr-alternatives-y3PX3y/publisher \
    python3 data/training.data/scripts/fine_tune.py --witness bezae
"""
from __future__ import annotations

import argparse
import hashlib
import json
import random
import sys
import time
import unicodedata
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path

import numpy as np
import torch

ROOT = Path(__file__).resolve().parents[1]
REPO = ROOT.parents[1]
WORK = ROOT / "work"
DATASET = WORK / "dataset/dataset.json"
TENSORS = WORK / "tensors"
BASE = REPO / ".artifacts/experiments/neon-hybrid-run/local-nomikos-adaptation-original-basel/base-best.pt"
BASE_SHA = "e76bd0848e732eff21eca1d7aaa88164d91d3d85ff1e7bd209803f609e505899"
INSTALLED_ONNX = Path.home() / ".leviathantext/models/nomikos-greek-calamari/nomikos-greek-calamari.onnx"
INSTALLED_SHA = "ad92239e4c66096c833ae70c756529212adf10472fbe3ce1b558baa18a24006b"
sys.path.insert(0, str(Path(__file__).resolve().parent))
import score as scorer  # noqa: E402

from nomikos_inference.export.calamari.checkpoint import load_calamari_checkpoint  # noqa: E402
from nomikos_inference.export.calamari.config import default_model_config  # noqa: E402
from nomikos_inference.export.calamari.model import CalamariTorchModel  # noqa: E402


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def nfc(text: str) -> str:
    return unicodedata.normalize("NFC", text)


def stable_rank(seed: int, identifier: str) -> bytes:
    return hashlib.sha256(f"{seed}:{identifier}".encode()).digest()


def select_lines(records: list[dict], split: str, limit: int | None, seed: int) -> list[dict]:
    usable = [r for r in records if r["split"] == split and r.get("trainingLabel")]
    usable.sort(key=lambda r: r["id"])
    if limit is not None and len(usable) > limit:
        usable = sorted(usable, key=lambda r: stable_rank(seed, r["id"]))[:limit]
        usable.sort(key=lambda r: r["id"])
    return usable


def load_tensor(wid: str, page: str, idx: int, tensors_root: Path | None = None) -> tuple[torch.Tensor, torch.Tensor, int]:
    directory = (tensors_root if tensors_root is not None else TENSORS) / wid / page
    rows = json.loads((directory / "tensors.json").read_text())
    row = rows[idx]
    manifest_path = directory / "tensor-manifest.json"
    if manifest_path.exists():
        manifest = json.loads(manifest_path.read_text())
        expected = manifest.get("tensorHashes", {}).get(row["filename"])
        if expected and expected != sha256_file(directory / row["filename"]):
            raise ValueError(f"tensor hash mismatch for {wid}/{page}/{idx}")
    raw = (directory / row["filename"]).read_bytes()
    width = int(row["width"])
    height = int(row["height"])
    assert height == 48 and len(raw) == width * height, (wid, page, idx, width, height, len(raw))
    image = torch.from_numpy(np.frombuffer(raw, dtype=np.uint8).copy()).reshape(1, width, height, 1)
    return image, torch.tensor([width], dtype=torch.long), width


def materialize(wid: str, records: list[dict], alphabet: dict[str, int] | None,
                tensors_root: Path | None = None, strip_spaces: bool = False) -> list[dict]:
    out = []
    for rec in records:
        image, width_tensor, width = load_tensor(wid, rec["page"], rec["ocrLineIndex"], tensors_root)
        label = nfc(rec["trainingLabel"])
        if strip_spaces:
            label = label.replace(" ", "")
        target = None
        if alphabet is not None:
            target = torch.tensor([alphabet[c] for c in label], dtype=torch.long)
        out.append(dict(record=rec, image=image, width=width_tensor, pxWidth=width, target=target, label=label))
    return out


def decode_rows(model: CalamariTorchModel, rows: list[dict], charset: list[str]) -> list[str]:
    model.eval()
    predictions = []
    with torch.inference_mode():
        for row in rows:
            out = model(row["image"], row["width"])
            steps = int(out["out_len"][0])
            logits = out["logits"]
            assert logits.shape == (1, steps, len(charset))
            tokens = logits[0, :steps].argmax(-1).tolist()
            prev = 0
            chars = []
            for token in tokens:
                if token != 0 and token != prev:
                    chars.append(charset[token])
                prev = token
            predictions.append("".join(chars))
    return predictions


def edit_count(references: list[str], readings: list[str], profile: str) -> tuple[int, int]:
    edits = 0
    scalars = 0
    for ref, read in zip(references, readings, strict=True):
        a = scorer.normalize(nfc(ref), profile)
        b = scorer.normalize(nfc(read), profile)
        edits += scorer.distance(a, b)
        scalars += len(a)
    return edits, scalars


def filter_ctc_capacity(rows: list[dict]) -> tuple[list[dict], list[dict]]:
    """Drop rows whose label cannot fit the model's deterministic output frames."""
    usable, excluded = [], []
    for row in rows:
        label = row["label"]
        repeats = sum(a == b for a, b in zip(label, label[1:]))
        frames = (int(row["pxWidth"]) + 3) // 4
        if label and len(label) + repeats <= frames:
            usable.append(row)
        else:
            excluded.append(dict(id=row["record"]["id"], labelLength=len(label), repeats=repeats,
                                 frames=frames, width=int(row["pxWidth"])))
    return usable, excluded


def expand_model(base_model: CalamariTorchModel, meta, charset: list[str], validation: list[dict]):
    if len(charset) == meta.classes:
        return base_model
    expanded = CalamariTorchModel(default_model_config(classes=len(charset), temperature=meta.temperature,
                                                      lstm_layers=meta.lstm_layers))
    expanded.eval()
    with torch.no_grad():
        expanded(torch.zeros((1, 8, 48, 1), dtype=torch.float32), torch.tensor([8]))
    canonical = base_model.state_dict()
    state = expanded.state_dict()
    old = meta.classes
    for key in tuple(canonical):
        if key not in state:
            continue
        new_value = state[key]
        old_value = canonical[key]
        if new_value.shape == old_value.shape:
            continue
        if key == "logits.weight":
            new_value.zero_()
            new_value[: old - 1].copy_(old_value[:-1])
            new_value[-1].copy_(old_value[-1])
        elif key == "logits.bias":
            new_value.fill_(-8)
            new_value[: old - 1].copy_(old_value[:-1])
            new_value[-1].copy_(old_value[-1])
        else:
            raise RuntimeError(f"unexpected shape change in {key}: {old_value.shape} -> {new_value.shape}")
        canonical[key] = new_value
    expanded.load_state_dict(canonical, strict=True)
    base_pred = decode_rows(base_model, validation, list(meta.charset))
    expanded_pred = decode_rows(expanded, validation, charset)
    assert base_pred == expanded_pred, "initial codec extension changed validation decoding"
    return expanded


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--witness", required=True)
    parser.add_argument("--epochs", type=int, default=3)
    parser.add_argument("--max-train-lines", type=int, default=600)
    parser.add_argument("--max-validation-lines", type=int, default=250)
    parser.add_argument("--seed", type=int, default=20261217)
    parser.add_argument("--learning-rate", type=float, default=1e-4)
    parser.add_argument("--weight-decay", type=float, default=0.01)
    parser.add_argument("--threads", type=int, default=4)
    parser.add_argument("--strip-target-spaces", action="store_true",
                        help="Train on continuous-letter labels without spaces (spacing draft evaluated separately).")
    parser.add_argument("--init-checkpoint", type=Path,
                        help="Optional starting checkpoint (e.g. a frozen cross-witness transfer weight file).")
    parser.add_argument("--run-dir", type=Path, help="Optional explicit adaptation output directory.")
    parser.add_argument("--dataset", type=Path, default=DATASET)
    parser.add_argument("--tensors-dir", type=Path, default=TENSORS)
    parser.add_argument("--refresh-dataset", action="store_true",
                        help="Rebuild work/dataset from work/ocr/stock-isolated if available.")
    args = parser.parse_args()
    run_dir = args.run_dir if args.run_dir is not None else (WORK / "adaptation" / args.witness)
    run_dir.mkdir(parents=True, exist_ok=True)
    if (run_dir / "fit-frozen.json").exists() and not args.refresh_dataset:
        raise SystemExit(f"fit-frozen already exists for {args.witness}: {run_dir}")
    dataset_run = "stock-isolated" if (WORK / "ocr/stock-isolated").exists() else "stock-nomikos"
    dataset_path = args.dataset
    if args.refresh_dataset or not dataset_path.exists():
        # Caller is expected to have run prepare_dataset --run-name stock-isolated --run-tensors first.
        raise SystemExit("Run prepare_dataset.py --run-name stock-isolated --run-tensors first; then run fine_tune.py")
    dataset = json.loads(dataset_path.read_text())
    records = dataset["records"]
    witness_records = [r for r in records if r["witness"] == args.witness]
    if not witness_records:
        raise SystemExit(f"no records for witness {args.witness}")
    # Confirm dataset records came from the expected run if recorded.
    train_records = select_lines(witness_records, "train", args.max_train_lines, args.seed)
    validation_records = select_lines(witness_records, "validation", args.max_validation_lines, args.seed)
    if not train_records or not validation_records:
        raise SystemExit("empty train or validation selection")
    assert {r["id"] for r in train_records}.isdisjoint(r["id"] for r in validation_records)
    assert all(r["split"] == "train" for r in train_records)
    assert all(r["split"] == "validation" for r in validation_records)

    assert sha256_file(BASE) == BASE_SHA, "base checkpoint hash mismatch"
    assert INSTALLED_ONNX.exists() and sha256_file(INSTALLED_ONNX) == INSTALLED_SHA
    torch.set_num_threads(args.threads)
    torch.set_num_interop_threads(1)
    torch.use_deterministic_algorithms(True)
    torch.manual_seed(args.seed)

    base_model, meta = load_calamari_checkpoint(BASE)
    assert meta.classes == 259 and meta.blank_index == 0 and meta.line_height == 48
    assert all(len(x) == 1 or i == 0 for i, x in enumerate(meta.charset))
    train_chars = Counter(c for r in train_records for c in nfc(r["trainingLabel"]))
    base_charset = set(meta.charset)
    extras = sorted(c for c in train_chars if c not in base_charset)
    codec = [*meta.charset, *extras]
    ids = {c: i for i, c in enumerate(codec)}
    unseen_val = Counter(c for r in validation_records for c in nfc(r["trainingLabel"]) if c not in ids)
    # Materialize only train/validation here; test records are not read during fitting.
    train = materialize(args.witness, train_records, ids, args.tensors_dir, args.strip_target_spaces)
    validation = materialize(args.witness, validation_records, None, args.tensors_dir, args.strip_target_spaces)
    train, excluded_train = filter_ctc_capacity(train)
    validation, excluded_validation = filter_ctc_capacity(validation)
    validation_refs = [r["label"] for r in validation]
    if not train or not validation:
        raise SystemExit("capacity filtering left an empty split")

    def validation_metrics(model_to_check: CalamariTorchModel) -> tuple[list[str], dict]:
        pred = decode_rows(model_to_check, validation, codec)
        letters, scalars = edit_count(validation_refs, pred, "letters")
        strict_edits, strict_scalars = edit_count(validation_refs, pred, "strict")
        return pred, dict(lettersEdits=letters, lettersScalars=scalars,
                          lettersCer=letters / max(1, scalars),
                          strictEdits=strict_edits, strictScalars=strict_scalars,
                          strictCer=strict_edits / max(1, strict_scalars))

    if args.init_checkpoint is not None:
        init_path = args.init_checkpoint.resolve()
        if not init_path.exists():
            raise SystemExit(f"initialization checkpoint missing: {init_path}")
        starting_model, init_meta = load_calamari_checkpoint(init_path)
        assert init_meta.classes == meta.classes and init_meta.blank_index == 0 and init_meta.line_height == 48
        assert tuple(init_meta.charset) == tuple(meta.charset), "cross-witness initialization must share the base codec"
        init_source = dict(path=str(init_path), sha256=sha256_file(init_path),
                           validation=None)
    else:
        starting_model, init_meta = base_model, meta
        init_source = None
    # Report stock base and starting-model validation before any fitting.
    base_pred, base_val = validation_metrics(base_model)
    if args.init_checkpoint is not None:
        init_pred, init_val = validation_metrics(starting_model)
        init_source["validation"] = init_val
        init_source["validationAgreementWithBase"] = init_pred == base_pred  # False expected for transfer
    else:
        init_val = base_val
    model = expand_model(starting_model, meta, codec, validation)
    print(f"{args.witness}: train={len(train)} validation={len(validation)} extras={extras!r} "
          f"baseVal letters={base_val['lettersEdits']}/{base_val['lettersScalars']} ({base_val['lettersCer']:.4f}) "
          f"initialVal letters={init_val['lettersEdits']}/{init_val['lettersScalars']} ({init_val['lettersCer']:.4f})",
          flush=True)

    opt = torch.optim.AdamW(model.parameters(), lr=args.learning_rate, weight_decay=args.weight_decay)
    criterion = torch.nn.CTCLoss(blank=0, zero_infinity=False)
    rng = random.Random(args.seed)
    clock = time.monotonic()
    candidates = []
    for epoch in range(1, args.epochs + 1):
        started = time.monotonic()
        model.train()
        indices = list(range(len(train)))
        rng.shuffle(indices)
        losses = []
        for offset in range(0, len(indices), 4):
            group = indices[offset:offset + 4]
            opt.zero_grad(set_to_none=True)
            for i in group:
                row = train[i]
                out = model(row["image"], row["width"])
                target = row["target"]
                repeats = int((target[:-1] == target[1:]).sum()) if len(target) > 1 else 0
                assert int(out["out_len"][0]) >= len(target) + repeats, (row["record"]["id"], int(out["out_len"][0]), len(target), repeats)
                log_probs = out["logits"].log_softmax(-1).transpose(0, 1)
                loss = criterion(log_probs, target, out["out_len"], torch.tensor([len(target)]))
                assert bool(torch.isfinite(loss)), row["record"]["id"]
                (loss / len(group)).backward()
                losses.append(float(loss.detach()))
            torch.nn.utils.clip_grad_norm_(model.parameters(), 5.0, error_if_nonfinite=True)
            opt.step()
            if (offset + len(group)) % 120 == 0 or offset + len(group) >= len(indices):
                print(f"{args.witness} epoch {epoch} lines {min(offset+len(group), len(indices))}/{len(indices)} "
                      f"elapsed={time.monotonic()-started:.1f}s", flush=True)
        predictions = decode_rows(model, validation, codec)
        val_letters, val_scalars_letters = edit_count(validation_refs, predictions, "letters")
        val_strict, val_scalars_strict = edit_count(validation_refs, predictions, "strict")
        checkpoint = run_dir / f"adapted-epoch-{epoch}.pt"
        torch.save(dict(format="calamari-pytorch-v1", classes=len(codec), charset=codec, blank_index=0,
                        line_height=48, temperature=meta.temperature, lstm_layers=meta.lstm_layers,
                        state_dict=model.state_dict()), checkpoint)
        cand = dict(epoch=epoch, trainLossMean=sum(losses) / len(losses),
                    validationLettersEdits=val_letters, validationLettersScalars=val_scalars_letters,
                    validationLettersCer=val_letters / max(1, val_scalars_letters),
                    validationStrictEdits=val_strict, validationStrictScalars=val_scalars_strict,
                    validationStrictCer=val_strict / max(1, val_scalars_strict),
                    epochSeconds=round(time.monotonic() - started, 3), weightFile=checkpoint.name,
                    weightSha256=sha256_file(checkpoint))
        candidates.append(cand)
        print(args.witness, cand, flush=True)
    selected = min(candidates, key=lambda c: (c["validationLettersEdits"], c["epoch"]))
    record = dict(
        witness=args.witness, datasetRun=dataset_run, datasetSha256=sha256_file(dataset_path),
        datasetSummary=json.loads((dataset_path.parent / "summary.json").read_text()).get(args.witness, {}) if (dataset_path.parent / "summary.json").exists() else {},
        frozenAt=datetime.now(timezone.utc).isoformat(),
        baseTorchSha256=BASE_SHA, installedOnnxSha256=INSTALLED_SHA,
        trainingRecords=len(train), validationRecords=len(validation),
        capacityExcludedTrain=len(excluded_train), capacityExcludedValidation=len(excluded_validation),
        trainingCharsExtras=[f"U+{ord(c):04X}" for c in extras],
        unseenValidationChars={f"U+{ord(c):04X}": n for c, n in sorted(unseen_val.items())},
        codecClasses=len(codec), codecSha256=hashlib.sha256("\x1f".join(codec).encode("utf-8")).hexdigest(),
        optimizer=dict(name="AdamW", learningRate=args.learning_rate, weightDecay=args.weight_decay,
                       batchLines=4, clipGradNorm=5.0, seed=args.seed, epochs=args.epochs,
                       device="cpu", threads=args.threads, torch=torch.__version__),
        selection="Minimum validation letters edits (case-insensitive Greek base letters against cleaned visible labels); earliest epoch on ties. Test split untouched during fitting/selection.",
        baseValidation=base_val, initialization=init_source, initialValidation=init_val,
        targetFormat="continuous-letters" if args.strip_target_spaces else "visible-cleaned",
        selected=selected, candidates=candidates,
        totalSeconds=round(time.monotonic() - clock, 3),
    )
    (run_dir / "fit-frozen.json").write_text(json.dumps(record, ensure_ascii=False, indent=2) + "\n")
    print(f"FROZEN {args.witness} epoch {selected['epoch']} letters={selected['validationLettersEdits']} "
          f"({selected['validationLettersCer']*100:.2f}%) total={record['totalSeconds']:.1f}s", flush=True)


if __name__ == "__main__":
    main()
