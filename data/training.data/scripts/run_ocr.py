#!/usr/bin/env python3
"""Run LeviathanText OCR on the downloaded manuscript pages.

Single-column pages use `image ocr --mode segment --format json` directly.
Multi-column pages (BnF Grec 17) are imported into a disposable project,
processed with `layout detect --columns`, exported as PAGE geometry, and
recognized with the same model package on that geometry.  Outputs and per-page
records are checkpointed so retries skip completed pages.
"""
from __future__ import annotations

import argparse
import concurrent.futures
import hashlib
import json
import math
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REPO = ROOT.parents[1]
CLI_DLL = REPO / "src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll"
WORK = ROOT / "work"
TRANSCRIPTIONS = ROOT / "sources/transcriptions-v2.json"
IMAGES = ROOT / "images"
DEFAULT_PACKAGE = Path.home() / ".leviathantext/models/nomikos-greek-calamari"
PAGE_HEADER = """<?xml version="1.0" encoding="UTF-8"?>
<PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
  <Metadata><Creator>LeviathanText training evaluation</Creator><Created>2026-12-17T00:00:00Z</Created><LastChange>2026-12-17T00:00:00Z</LastChange></Metadata>
  <Page imageFilename="{name}" imageWidth="{width}" imageHeight="{height}"/>
</PcGts>
"""


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def split_for_folio(folio: str) -> str:
    """Keep both sides (and supplementary sides) of a physical leaf together."""
    match = re.search(r"\d+", folio)
    if not match:
        raise ValueError(f"no physical leaf number in {folio!r}")
    residue = int(match[0]) % 20
    return "train" if residue < 14 else "validation" if residue < 17 else "test"


def leaf_number(folio: str) -> int:
    match = re.search(r"\d+", folio)
    if not match:
        raise ValueError(f"no physical leaf number in {folio!r}")
    return int(match[0])


def leaf_parity_matches(folio: str, parity: int | None) -> bool:
    """True when parity is unset or matches the physical leaf number parity."""
    return parity is None or leaf_number(folio) % 2 == parity


def confidence_flags(cache_context: dict) -> list[str]:
    return ["--include-confidence"] if cache_context.get("includeConfidence") else []


def read_cache_record(path: Path) -> dict:
    """An interrupted receipt is a cache miss, never evidence of completed OCR."""
    try:
        record = json.loads(path.read_text(encoding="utf-8"))
    except (json.JSONDecodeError, UnicodeError, FileNotFoundError):
        return {}
    return record if isinstance(record, dict) else {}


def read_ocr_output(path: Path, cache_context: dict) -> dict:
    data = json.loads(path.read_text(encoding="utf-8"))
    if cache_context.get("includeConfidence"):
        if not isinstance(data.get("lines"), list):
            raise ValueError("confidence export has no OCR lines")
        for line in data["lines"]:
            if "confidence" not in line or "confidenceCount" not in line:
                raise ValueError("CLI did not export requested confidence fields; rebuild the Release CLI")
            value, count = line["confidence"], line["confidenceCount"]
            if type(count) is not int or count < 0 or (
                value is None and count != 0
            ) or (
                value is not None and (type(value) not in (int, float) or
                                       not math.isfinite(value) or not 0 <= value <= 1 or count < 1)
            ):
                raise ValueError("CLI exported invalid confidence semantics")
    return data


def image_size(path: Path) -> tuple[int, int]:
    from PIL import Image
    with Image.open(path) as im:
        return im.size


def parse_id(text: str, prefix: str) -> str:
    m = re.search(rf"({re.escape(prefix)}-[A-Za-z0-9_-]+)", text)
    if not m:
        raise RuntimeError(f"Could not find {prefix} id in output: {text[:500]}")
    return m.group(1)


def run_cmd(cmd: list[str], timeout: int = 300, cwd: Path | None = None) -> dict:
    started = time.monotonic()
    env = dict(os.environ)
    env.setdefault("DOTNET_CLI_TELEMETRY_OPTOUT", "1")
    env.setdefault("DOTNET_NOLOGO", "1")
    # Standalone image commands need no project database. Explicit --store
    # arguments still select each disposable project in the column workflow.
    env["LEVIATHAN_STORE"] = ":memory:"
    try:
        proc = subprocess.run(cmd, cwd=cwd, text=True, capture_output=True, timeout=timeout, env=env)
        return dict(returncode=proc.returncode, stdout=proc.stdout[-4000:], stderr=proc.stderr[-4000:],
                    seconds=round(time.monotonic() - started, 3), timeout=False)
    except subprocess.TimeoutExpired as exc:
        return dict(returncode=124, stdout=(exc.stdout or "")[-4000:] if isinstance(exc.stdout, str) else "",
                    stderr=(exc.stderr or "")[-4000:] if isinstance(exc.stderr, str) else "",
                    seconds=round(time.monotonic() - started, 3), timeout=True)


def make_project_page_xml(image: Path, out: Path) -> None:
    w, h = image_size(image)
    out.write_text(PAGE_HEADER.format(name=image.name, width=w, height=h), encoding="utf-8")


def ocr_segment(job: dict, package: Path, out: Path, record_path: Path, force: bool,
                cache_context: dict) -> dict:
    image = Path(job["image"])
    if out.exists() and record_path.exists() and not force:
        rec = read_cache_record(record_path)
        if (rec.get("status") == "ok" and rec.get("outputSha256") == sha256_file(out)
                and rec.get("imageSha256") == sha256_file(image)
                and rec.get("cacheContext") == cache_context):
            return rec
    out.parent.mkdir(parents=True, exist_ok=True)
    record_path.parent.mkdir(parents=True, exist_ok=True)
    if out.exists():
        out.unlink()
    cmd = ["dotnet", str(CLI_DLL), "image", "ocr", str(image), str(out), "--mode", "segment",
           "--format", "json", "--package", str(package), *confidence_flags(cache_context)]
    result = run_cmd(cmd, timeout=300)
    record = dict(witness=job["witness"], page=job["canvasLabel"], folio=job["folioDisplay"],
                  flow="segment", command=cmd, result=result, cacheContext=cache_context)
    if result["returncode"] == 0 and out.exists():
        try:
            data = read_ocr_output(out, cache_context)
            lines = data.get("lines", [])
            record.update(status="ok", lineCount=len(lines), outputSha256=sha256_file(out),
                          imageSha256=sha256_file(image))
        except Exception as exc:
            record.update(status="error", error=f"invalid output JSON: {exc}")
    else:
        record.update(status="error", error="command failed")
    record_path.write_text(json.dumps(record, indent=2) + "\n")
    return record


def ocr_reused_layout(job: dict, package: Path, out: Path, record_path: Path, layout_path: Path,
                      force: bool, source_run: str, cache_context: dict) -> dict:
    image = Path(job["image"])
    if out.exists() and layout_path.exists() and record_path.exists() and not force:
        rec = read_cache_record(record_path)
        if (rec.get("status") == "ok" and rec.get("outputSha256") == sha256_file(out)
                and rec.get("imageSha256") == sha256_file(image)
                and rec.get("layoutSha256") == sha256_file(layout_path)
                and rec.get("cacheContext") == cache_context):
            return rec
    out.parent.mkdir(parents=True, exist_ok=True)
    record_path.parent.mkdir(parents=True, exist_ok=True)
    out.unlink(missing_ok=True)
    if not layout_path.exists():
        record = dict(witness=job["witness"], page=job["canvasLabel"], folio=job["folioDisplay"],
                      flow="reused-layout", status="error", error=f"missing layout {layout_path}")
        record_path.write_text(json.dumps(record, indent=2) + "\n")
        return record
    layout_sha = sha256_file(layout_path)
    cmd = ["dotnet", str(CLI_DLL), "image", "ocr", str(layout_path), str(out), "--image", str(image),
           "--format", "json", "--package", str(package), *confidence_flags(cache_context)]
    result = run_cmd(cmd, timeout=300)
    record = dict(witness=job["witness"], page=job["canvasLabel"], folio=job["folioDisplay"],
                  flow=f"reused-layout:{source_run}", command=cmd, result=result,
                  layoutPath=str(layout_path), layoutSha256=layout_sha, cacheContext=cache_context)
    if result["returncode"] == 0 and out.exists():
        try:
            data = read_ocr_output(out, cache_context)
            record.update(status="ok", lineCount=len(data.get("lines", [])), outputSha256=sha256_file(out),
                          imageSha256=sha256_file(image))
        except Exception as exc:
            record.update(status="error", error=f"invalid output JSON: {exc}")
    else:
        record.update(status="error", error="ocr command failed")
    record_path.write_text(json.dumps(record, indent=2) + "\n")
    return record


def ocr_segment_guarded(job: dict, package: Path, out: Path, record_path: Path, force: bool,
                        cache_context: dict, extra_flags: list[str] | None = None) -> dict:
    image = Path(job["image"])
    if out.exists() and record_path.exists() and not force:
        rec = read_cache_record(record_path)
        if (rec.get("status") == "ok" and rec.get("outputSha256") == sha256_file(out)
                and rec.get("imageSha256") == sha256_file(image)
                and rec.get("cacheContext") == cache_context):
            return rec
    out.parent.mkdir(parents=True, exist_ok=True)
    record_path.parent.mkdir(parents=True, exist_ok=True)
    if out.exists():
        out.unlink()
    cmd = ["dotnet", str(CLI_DLL), "image", "ocr", str(image), str(out), "--mode", "segment",
           "--format", "json", "--package", str(package), "--guarded-layout-recovery",
           *(extra_flags or []), *confidence_flags(cache_context)]
    result = run_cmd(cmd, timeout=300)
    record = dict(witness=job["witness"], page=job["canvasLabel"], folio=job["folioDisplay"],
                  flow="guarded-segment", command=cmd, result=result, cacheContext=cache_context)
    if result["returncode"] == 0 and out.exists():
        try:
            data = read_ocr_output(out, cache_context)
            lines = data.get("lines", [])
            record.update(status="ok", lineCount=len(lines), outputSha256=sha256_file(out),
                          imageSha256=sha256_file(image), recoverySelection=data.get("recoverySelection"))
        except Exception as exc:
            record.update(status="error", error=f"invalid output JSON: {exc}")
    else:
        record.update(status="error", error="command failed")
    record_path.write_text(json.dumps(record, indent=2) + "\n")
    return record


def ocr_project(job: dict, package: Path, out: Path, record_path: Path, layout_path: Path, force: bool,
                layout_flags: list[str], flow_name: str, cache_context: dict) -> dict:
    image = Path(job["image"])
    if out.exists() and layout_path.exists() and record_path.exists() and not force:
        rec = read_cache_record(record_path)
        if (rec.get("status") == "ok" and rec.get("outputSha256") == sha256_file(out)
                and rec.get("imageSha256") == sha256_file(image)
                and rec.get("layoutSha256") == sha256_file(layout_path)
                and rec.get("cacheContext") == cache_context):
            return rec
    out.parent.mkdir(parents=True, exist_ok=True)
    record_path.parent.mkdir(parents=True, exist_ok=True)
    layout_path.parent.mkdir(parents=True, exist_ok=True)
    out.unlink(missing_ok=True)
    tmp = Path(tempfile.mkdtemp(prefix=f"lt-layout-{job['witness']}-{job['canvasLabel']}-", dir=str(WORK)))
    steps = []
    try:
        store = tmp / "layout.db"
        input_xml = tmp / "input.page.xml"
        # The PAGE importer resolves the image filename relative to the XML directory.
        (tmp / image.name).symlink_to(image.resolve())
        make_project_page_xml(image, input_xml)
        steps.append(run_cmd(["dotnet", str(CLI_DLL), "--store", str(store), "project", "new", "layout"], timeout=120, cwd=tmp))
        if steps[-1]["returncode"] != 0:
            raise RuntimeError("project new failed")
        project_id = parse_id(steps[-1]["stdout"], "col")
        steps.append(run_cmd(["dotnet", str(CLI_DLL), "--store", str(store), "import", "page", project_id, str(input_xml)], timeout=120, cwd=tmp))
        if steps[-1]["returncode"] != 0:
            raise RuntimeError("import page failed")
        surface_id = parse_id(steps[-1]["stdout"], "surf")
        steps.append(run_cmd(["dotnet", str(CLI_DLL), "--store", str(store), "layout", "detect", project_id, surface_id, *layout_flags], timeout=180, cwd=tmp))
        if steps[-1]["returncode"] != 0:
            raise RuntimeError("layout detect failed")
        layout_tmp = tmp / "layout.page.xml"
        with layout_tmp.open("w", encoding="utf-8") as handle:
            started = time.monotonic()
            proc = subprocess.run(["dotnet", str(CLI_DLL), "--store", str(store), "export", "page", project_id, surface_id,
                                   "--standard-layout", image.name], cwd=tmp, text=True, capture_output=True, timeout=180)
            steps.append(dict(returncode=proc.returncode, stdout=proc.stdout[-4000:], stderr=proc.stderr[-4000:],
                              seconds=round(time.monotonic() - started, 3), timeout=False))
            handle.write(proc.stdout)
        if steps[-1]["returncode"] != 0 or not layout_tmp.exists() or layout_tmp.stat().st_size == 0:
            raise RuntimeError("export page failed")
        shutil.copyfile(layout_tmp, layout_path)
        cmd = ["dotnet", str(CLI_DLL), "image", "ocr", str(layout_path), str(out), "--image", str(image),
               "--format", "json", "--package", str(package), *confidence_flags(cache_context)]
        ocr_result = run_cmd(cmd, timeout=300)
        record = dict(witness=job["witness"], page=job["canvasLabel"], folio=job["folioDisplay"], flow=flow_name,
                      layoutFlags=layout_flags, steps=steps, command=cmd, result=ocr_result,
                      layoutPath=str(layout_path), layoutSha256=sha256_file(layout_path),
                      cacheContext=cache_context)
        if ocr_result["returncode"] == 0 and out.exists():
            data = read_ocr_output(out, cache_context)
            record.update(status="ok", lineCount=len(data.get("lines", [])), outputSha256=sha256_file(out),
                          imageSha256=sha256_file(image))
        else:
            record.update(status="error", error="ocr command failed")
    except Exception as exc:
        record = dict(witness=job["witness"], page=job["canvasLabel"], folio=job["folioDisplay"], flow=flow_name,
                      layoutFlags=layout_flags, steps=steps, status="error", error=str(exc),
                      cacheContext=cache_context)
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    record_path.write_text(json.dumps(record, indent=2) + "\n")
    return record


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--run-name", default="stock-nomikos")
    parser.add_argument("--package", type=Path, default=DEFAULT_PACKAGE)
    parser.add_argument("--transcriptions", type=Path, default=TRANSCRIPTIONS,
                        help="Transcription JSON (default: the versioned v2 file). "
                             "Use a new-leaf file for fresh-leaf confirmation; pass no --split to score every page in it.")
    parser.add_argument("--images-root", type=Path, default=IMAGES,
                        help="Root containing <witness>/<canvas_label>.jpg (default: images/).")
    parser.add_argument("--witness", action="append")
    parser.add_argument("--split", choices=("train", "validation", "test"), action="append",
                        help="Process only these physical-leaf splits (default: all).")
    parser.add_argument("--leaf-parity", type=int, choices=(0, 1),
                        help="Process only pages whose physical leaf number has this parity.")
    parser.add_argument("--include-confidence", action="store_true",
                        help="Export per-line confidence for source-bound review queues.")
    parser.add_argument("--workers", type=int, default=6)
    parser.add_argument("--limit", type=int)
    parser.add_argument("--force", action="store_true")
    parser.add_argument("--isolate-writing-area", action="store_true")
    parser.add_argument("--trim-horizontal-margins", action="store_true")
    parser.add_argument("--project-flow", action="store_true",
                        help="Use the project layout path for single-column pages too.")
    parser.add_argument("--reuse-layout-run", help="Reuse PAGE layouts saved by an earlier run name.")
    parser.add_argument("--normalize-layout-contrast", action="store_true")
    parser.add_argument("--guarded-layout-recovery", action="store_true",
                        help="Select source-guarded paper-grid or contrast recovery from the image and log the choice.")
    parser.add_argument("--compare-all-layouts", action="store_true",
                        help="With --guarded-layout-recovery, evaluate every eligible alternate layout.")
    parser.add_argument("--tall-box-trigger", action="store_true",
                        help="With --guarded-layout-recovery, evaluate alternates only when the primary layout has suspicious geometry.")
    parser.add_argument("--row-repair", action="store_true",
                        help="With --guarded-layout-recovery, merge only ink-supported candidate rows into suspicious primary rows.")
    parser.add_argument("--guarded-segment-ocr", action="store_true",
                        help="Direct JPEG segment OCR with source-guarded candidate selection by raw-model confidence.")
    parser.add_argument("--no-columns", action="store_true",
                        help="Baseline control: never request column detection.")
    parser.add_argument("--auto-columns", action="store_true",
                        help="Image-only column probe: request --columns for every selected page regardless of transcription columns.")
    parser.add_argument("--assisted-columns", action="store_true",
                        help="Assisted control: request --columns only when the parsed transcription has multiple columns (labels run assisted).")
    args = parser.parse_args()
    if sum(bool(x) for x in (args.no_columns, args.auto_columns, args.assisted_columns)) > 1:
        raise SystemExit("Choose only one of --no-columns, --auto-columns, --assisted-columns.")
    if not CLI_DLL.exists():
        raise SystemExit(f"CLI DLL not found: {CLI_DLL}; build Release first")
    package = args.package.resolve()
    parsed = json.loads(args.transcriptions.read_text(encoding="utf-8"))
    jobs = []
    missing_images = []
    for witness in parsed["witnesses"]:
        wid = witness["witness"]
        if args.witness and wid not in args.witness:
            continue
        for page in witness["pages"]:
            label = page["canvas_label"]
            if args.split and split_for_folio(page["folio_display"]) not in args.split:
                continue
            if not leaf_parity_matches(page["folio_display"], args.leaf_parity):
                continue
            image = args.images_root / wid / f"{label}.jpg"
            if not image.exists():
                print(f"MISSING IMAGE {wid}/{label}", file=sys.stderr)
                missing_images.append((wid, label, image))
                continue
            job = dict(witness=wid, canvasLabel=label, folioDisplay=page["folio_display"],
                       image=str(image), transcriptionColumns=len(page["columns"]))
            jobs.append(job)
    if args.limit:
        jobs = jobs[:args.limit]
    WORK.mkdir(parents=True, exist_ok=True)
    run_root = WORK / "ocr" / args.run_name
    records_root = run_root / "_records"
    layouts_root = WORK / "layouts" / args.run_name
    run_root.mkdir(parents=True, exist_ok=True)
    for wid, label, image in missing_images:
        record_path = records_root / wid / f"{label}.json"
        record_path.parent.mkdir(parents=True, exist_ok=True)
        record_path.write_text(json.dumps(dict(
            witness=wid, page=label, status="error", error="missing image", imagePath=str(image)),
            indent=2) + "\n", encoding="utf-8")
    column_policy = "image-only-auto" if args.auto_columns else "assisted-reference" if args.assisted_columns else "no-columns" if args.no_columns else "single-column-flow"
    meta_path = run_root / "_run-meta.json"
    package_meta = {}
    for name in ("nomikos-adaptation.json", "training-receipt.json"):
        candidate = package / name
        if candidate.exists():
            package_meta[name] = sha256_file(candidate)
    packaged_onnx = sorted(package.glob("*.onnx"))
    base_context = dict(
        cliDllSha256=sha256_file(CLI_DLL), package=str(package), packageFiles=package_meta,
        packageOnnx={p.name: sha256_file(p) for p in packaged_onnx},
        columnPolicy=column_policy, isolateWritingArea=args.isolate_writing_area,
        normalizeLayoutContrast=args.normalize_layout_contrast,
        trimHorizontalMargins=args.trim_horizontal_margins,
        projectFlow=args.project_flow, reuseLayoutRun=args.reuse_layout_run,
        guardedLayoutRecovery=args.guarded_layout_recovery,
        compareAllLayouts=args.compare_all_layouts,
        tallBoxTrigger=args.tall_box_trigger,
        rowRepair=args.row_repair,
        guardedSegmentOcr=args.guarded_segment_ocr,
        includeConfidence=args.include_confidence,
        confidenceExportSchema="line-mean-v1" if args.include_confidence else None,
        selectedSplits=sorted(set(args.split)) if args.split else ["train", "validation", "test"],
        leafParity=args.leaf_parity,
    )
    meta = dict(
        run=args.run_name, command=sys.argv, referenceSha256=sha256_file(TRANSCRIPTIONS),
        **base_context, workers=args.workers,
    )
    # Always rewrite metadata for the current invocation; cached pages verify their own context.
    meta_path.write_text(json.dumps(meta, indent=2) + "\n")

    def execute(job: dict) -> dict:
        wid, label = job["witness"], job["canvasLabel"]
        out = run_root / wid / f"{label}.json"
        record_path = records_root / wid / f"{label}.json"
        layout_path = layouts_root / wid / f"{label}.page.xml"
        if args.reuse_layout_run:
            saved_layout = WORK / "layouts" / args.reuse_layout_run / wid / f"{label}.page.xml"
            context = dict(base_context, flow=f"reused-layout:{args.reuse_layout_run}")
            return ocr_reused_layout(job, package, out, record_path, saved_layout, args.force,
                                     args.reuse_layout_run, context)
        if args.guarded_segment_ocr:
            seg_flags = []
            if args.compare_all_layouts: seg_flags.append("--compare-all-layouts")
            if args.tall_box_trigger: seg_flags.append("--tall-box-trigger")
            if args.row_repair: seg_flags.append("--row-repair")
            context = dict(base_context, flow="guarded-segment", flags=seg_flags)
            return ocr_segment_guarded(job, package, out, record_path, args.force, context,
                                       extra_flags=seg_flags)
        use_project = args.project_flow or args.isolate_writing_area or args.trim_horizontal_margins or args.auto_columns or args.assisted_columns or args.guarded_layout_recovery
        if use_project:
            flags = []
            if args.auto_columns or (args.assisted_columns and job["transcriptionColumns"] > 1 and not args.no_columns):
                flags.append("--columns")
            if args.isolate_writing_area:
                flags.append("--isolate-writing-area")
            if args.trim_horizontal_margins:
                flags.append("--trim-horizontal-margins")
            if args.normalize_layout_contrast:
                flags.append("--normalize-layout-contrast")
            if args.guarded_layout_recovery:
                flags.append("--guarded-layout-recovery")
            flow_name = "project:" + ",".join(flags) if flags else "project"
            context = dict(base_context, flow=flow_name, layoutFlags=flags)
            return ocr_project(job, package, out, record_path, layout_path, args.force, flags, flow_name, context)
        context = dict(base_context, flow="segment")
        return ocr_segment(job, package, out, record_path, args.force, context)

    started = time.monotonic()
    done = 0
    errors = len(missing_images)
    if not jobs and not errors:
        print("No pages matched the requested witnesses/splits.", file=sys.stderr)
        return 1
    with concurrent.futures.ThreadPoolExecutor(max_workers=args.workers) as pool:
        future_map = {pool.submit(execute, job): job for job in jobs}
        for fut in concurrent.futures.as_completed(future_map):
            job = future_map[fut]
            done += 1
            try:
                rec = fut.result()
                if rec.get("status") != "ok":
                    errors += 1
                    print(f"ERROR {job['witness']}/{job['canvasLabel']}: {rec.get('error')}", file=sys.stderr, flush=True)
            except Exception as exc:
                errors += 1
                print(f"EXCEPTION {job['witness']}/{job['canvasLabel']}: {exc}", file=sys.stderr, flush=True)
                failed_record = records_root / job["witness"] / f"{job['canvasLabel']}.json"
                failed_record.parent.mkdir(parents=True, exist_ok=True)
                failed_record.write_text(json.dumps(dict(
                    witness=job["witness"], page=job["canvasLabel"], status="error",
                    error=str(exc), cacheContext=base_context), indent=2) + "\n", encoding="utf-8")
            if done % 25 == 0 or done == len(jobs):
                print(f"ocr {done}/{len(jobs)} elapsed={time.monotonic()-started:.1f}s errors={errors}", flush=True)
    print(f"done ocr {done} pages, errors={errors}, elapsed={round(time.monotonic()-started,1)}s")
    return 1 if errors else 0


if __name__ == "__main__":
    raise SystemExit(main())
