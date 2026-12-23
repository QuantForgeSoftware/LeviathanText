#!/usr/bin/env python3
"""Fresh-leaf confirmation harness (PLAN §4).

Runs identical guarded OCR inputs (run_ocr --auto-columns
--normalize-layout-contrast) for several packages on a NEW-leaf
transcription file, scores raw and edition-draft readings separately, and
writes a receipt: per-manuscript totals, row coverage, wins/ties/losses
vs the baseline package, per-page letter-CER median/p90, paired bootstrap
95% CI on the letters-edit difference, and CPU wall time per manuscript.
Failed or missing pages score as empty and are flagged.

Prepare-only: no new leaves exist yet. Smoke-test with --dry-run on the
versioned file (limit 2 pages) to exercise scoring without OCR.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import random
import statistics
import subprocess
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import evaluate_ocr  # noqa: E402
import score as scorer  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
REPO = ROOT.parents[1]
CLI = REPO / "src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll"


def sha256_file(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def run_ocr(package: Path, transcriptions: Path, images_root: Path,
            run_name: str, workers: int) -> float:
    started = time.perf_counter()
    subprocess.run([sys.executable, str(ROOT / "scripts/run_ocr.py"),
                    "--run-name", run_name, "--package", str(package),
                    "--transcriptions", str(transcriptions),
                    "--images-root", str(images_root),
                    "--auto-columns", "--normalize-layout-contrast",
                    "--workers", str(workers), "--force"], check=True)
    return time.perf_counter() - started


def draft_reading(raw_path: Path, model: Path | None, draft_path: Path) -> str:
    if model is None or not model.exists():
        return None
    draft_path.parent.mkdir(parents=True, exist_ok=True)
    draft_path.unlink(missing_ok=True)
    subprocess.run(["dotnet", str(CLI), "image", "edition-draft", str(raw_path),
                    str(draft_path), "--local-word-division", str(model)], check=True)
    data = json.loads(draft_path.read_text(encoding="utf-8"))
    return "\n".join(line.get("text", "") for line in data.get("lines", []))


def page_metrics(reference: str, reading: str) -> dict:
    scored = scorer.score(reference, reading)
    return {profile: scored[profile] for profile in ("full_text", "letters")}


def bootstrap_ci(pairs: list[tuple[int, int]], trials: int = 2000, seed: int = 20261223) -> list[float] | None:
    """95% CI for mean(per-page letters-edit difference), baseline minus candidate."""
    if not pairs:
        return None
    rng = random.Random(seed)
    diffs = [base - cand for base, cand in pairs]
    means = sorted(statistics.mean(rng.choices(diffs, k=len(diffs))) for _ in range(trials))
    return [means[int(0.025 * trials)], means[int(0.975 * trials)]]


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--transcriptions", type=Path, required=True)
    parser.add_argument("--images-root", type=Path, required=True)
    parser.add_argument("--package", action="append", required=True, metavar="NAME=PATH")
    parser.add_argument("--baseline", default=None, help="Package name to compare against (default: first).")
    parser.add_argument("--spacing-dir", type=Path, default=ROOT / "models/word-spacing")
    parser.add_argument("--run-prefix", default="fresh-leaf")
    parser.add_argument("--workers", type=int, default=6)
    parser.add_argument("--limit", type=int, default=None, help="Smoke-test: score at most N pages per witness.")
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()

    packages = []
    for spec in args.package:
        name, _, path = spec.partition("=")
        assert path, f"--package expects NAME=PATH, got {spec!r}"
        packages.append((name, Path(path)))
    baseline = args.baseline or packages[0][0]
    assert baseline in dict(packages), f"unknown baseline {baseline}"

    parsed = json.loads(args.transcriptions.read_text(encoding="utf-8"))
    pages = {}
    for witness in parsed["witnesses"]:
        for page in witness["pages"]:
            pages[(witness["witness"], page["canvas_label"])] = page

    results = {}
    elapsed = {}
    for name, package in packages:
        run_root = ROOT / "work/ocr" / f"{args.run_prefix}-{name}"
        elapsed[name] = (None if args.limit is not None else
                         run_ocr(package, args.transcriptions, args.images_root,
                                 f"{args.run_prefix}-{name}", args.workers))
        rows = {}
        seen_per_witness = {}
        for (wid, label), page in sorted(pages.items()):
            if args.limit is not None and seen_per_witness.get(wid, 0) >= args.limit:
                continue
            seen_per_witness[wid] = seen_per_witness.get(wid, 0) + 1
            raw_path = run_root / wid / f"{label}.json"
            reference = evaluate_ocr.page_reference(page)
            reading = ""
            if raw_path.exists():
                try:
                    data = json.loads(raw_path.read_text(encoding="utf-8"))
                    reading = "\n".join(line.get("text", "") for line in data.get("lines", []))
                    recognized = len(data.get("lines", []))
                except Exception:
                    recognized = 0
            else:
                recognized = 0  # failed/missing pages score as empty, flagged below
            draft = draft_reading(raw_path, args.spacing_dir / f"{wid}-v2.json",
                                  run_root / f"{args.run_prefix}-draft" / wid / f"{label}.json") \
                if raw_path.exists() else None
            rows[(wid, label)] = {
                "folio": page["folio_display"],
                "referenceLines": sum(len(c["lines"]) for c in page["columns"]),
                "recognizedLines": recognized, "outputValid": raw_path.exists(),
                "raw": page_metrics(reference, reading),
                "draft": page_metrics(reference, draft) if draft is not None else None,
                "draftAvailable": draft is not None,
            }
        results[name] = rows

    report = {"schema": "fresh-leaf-eval-v1", "transcriptions": str(args.transcriptions),
              "transcriptionsSha256": sha256_file(args.transcriptions),
              "cliDllSha256": sha256_file(CLI) if CLI.exists() else None,
              "baseline": baseline, "packages": {}, "elapsedSeconds": elapsed}
    for name, _ in packages:
        by_witness = {}
        for (wid, _label), row in results[name].items():
            totals = by_witness.setdefault(wid, {"pages": 0, "referenceLines": 0, "recognizedLines": 0,
                                                "rawFullEdits": 0, "rawLetterEdits": 0,
                                                "draftFullEdits": 0, "draftLetterEdits": 0,
                                                "draftPages": 0, "invalidPages": 0, "letterCers": []})
            totals["pages"] += 1
            totals["referenceLines"] += row["referenceLines"]
            totals["recognizedLines"] += row["recognizedLines"]
            totals["rawFullEdits"] += row["raw"]["full_text"]["edits"]
            totals["rawLetterEdits"] += row["raw"]["letters"]["edits"]
            totals["invalidPages"] += not row["outputValid"]
            if row["draft"] is not None:
                totals["draftPages"] += 1
                totals["draftFullEdits"] += row["draft"]["full_text"]["edits"]
                totals["draftLetterEdits"] += row["draft"]["letters"]["edits"]
            if row["raw"]["letters"]["reference"]:
                totals["letterCers"].append(row["raw"]["letters"]["edits"] / row["raw"]["letters"]["reference"])
        for totals in by_witness.values():
            totals["rowCoverage"] = (totals["recognizedLines"] / totals["referenceLines"]
                                     if totals["referenceLines"] else 0.0)
            totals["letterCerMedian"] = statistics.median(totals["letterCers"]) if totals["letterCers"] else None
            totals["letterCerP90"] = (sorted(totals["letterCers"])[int(0.9 * len(totals["letterCers"])) - 1]
                                      if totals["letterCers"] else None)
            del totals["letterCers"]
        report["packages"][name] = {"path": str(dict(packages)[name]), "byWitness": by_witness,
                                    "pages": {f"{wid}/{label}": row for (wid, label), row in results[name].items()}}
        if name != baseline:
            pairs = [(results[baseline][k]["raw"]["letters"]["edits"], results[name][k]["raw"]["letters"]["edits"])
                     for k in results[name]]
            report["packages"][name]["vsBaseline"] = {
                "wins": sum(1 for b, c in pairs if c < b), "ties": sum(1 for b, c in pairs if c == b),
                "losses": sum(1 for b, c in pairs if c > b),
                "pairedLettersEditDifferenceCi95": bootstrap_ci(pairs)}
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(report, indent=1, ensure_ascii=False) + "\n")
    print(f"wrote {args.out}")


if __name__ == "__main__":
    main()
