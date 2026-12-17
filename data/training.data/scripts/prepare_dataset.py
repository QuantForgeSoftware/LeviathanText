#!/usr/bin/env python3
"""Align baseline OCR lines to transcription lines, split pages, and prepare
PAGE geometry files for NOMIKOS line-tensor extraction.

Outputs:
  work/dataset/dataset.json     accepted line pairs with split assignments
  work/dataset/summary.json     counts, alignment stats, split summary
  work/pages/<witness>/<label>.page.xml
  work/tensors/<witness>/<label>/...  (when --run-tensors is passed)
"""
from __future__ import annotations

import argparse
import concurrent.futures
import hashlib
import json
import os
import re
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REPO = ROOT.parents[1]
WORK = ROOT / "work"
TRANSCRIPTIONS = ROOT / "sources/transcriptions.json"
TENSORS_DLL = ROOT / "scripts/tensors/bin/Release/net10.0/Tensors.dll"
sys.path.insert(0, str(Path(__file__).resolve().parent))
import score as scorer  # noqa: E402

PAGE_TEMPLATE = """<?xml version="1.0" encoding="UTF-8"?>
<PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
  <Metadata><Creator>LeviathanText training evaluation</Creator><Created>2026-12-17T00:00:00Z</Created><LastChange>2026-12-17T00:00:00Z</LastChange></Metadata>
  <Page imageFilename="{name}" imageWidth="{width}" imageHeight="{height}">
{lines}
  </Page>
</PcGts>
"""


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def leaf_number(folio_display: str) -> int:
    m = re.search(r"(\d+)", folio_display)
    if not m:
        raise ValueError(f"no leaf number in {folio_display!r}")
    return int(m.group(1))


def split_for_folio(folio_display: str) -> str:
    r = leaf_number(folio_display) % 20
    if r < 14:
        return "train"
    if r < 17:
        return "validation"
    return "test"


def ref_page_lines(page: dict) -> list[dict]:
    out = []
    for col in page["columns"]:
        for line in col["lines"]:
            out.append(dict(column=col["column"], **line))
    return out


def align_lines(ocr_texts: list[str], refs: list[dict], gap_cost: float = 0.85) -> list[tuple[int, int, float, str]]:
    """Return matched pairs (ocr_index, ref_index, substitution_cost, method)."""
    n, m = len(ocr_texts), len(refs)
    if n == m:
        pairs = []
        for i in range(n):
            a = scorer.normalize(ocr_texts[i], "letters")
            b = scorer.normalize(refs[i]["raw"], "letters")
            d = scorer.distance(a, b) / max(len(a), len(b), 1)
            pairs.append((i, i, d, "equal-counts"))
        return pairs
    ocr_norm = [scorer.normalize(t, "letters") for t in ocr_texts]
    ref_norm = [scorer.normalize(r["raw"], "letters") for r in refs]
    costs = [[0.0] * m for _ in range(n)]
    for i in range(n):
        a = ocr_norm[i]
        for j in range(m):
            b = ref_norm[j]
            costs[i][j] = scorer.distance(a, b) / max(len(a), len(b), 1)
    # DP: rows 0..n, cols 0..m; operation costs.
    dp = [[0.0] * (m + 1) for _ in range(n + 1)]
    back = [[None] * (m + 1) for _ in range(n + 1)]
    for i in range(1, n + 1):
        dp[i][0] = i * gap_cost
        back[i][0] = "up"
    for j in range(1, m + 1):
        dp[0][j] = j * gap_cost
        back[0][j] = "left"
    for i in range(1, n + 1):
        ci = costs[i - 1]
        for j in range(1, m + 1):
            diag = dp[i - 1][j - 1] + ci[j - 1]
            up = dp[i - 1][j] + gap_cost
            left = dp[i][j - 1] + gap_cost
            if diag <= up and diag <= left:
                dp[i][j] = diag
                back[i][j] = "diag"
            elif up <= left:
                dp[i][j] = up
                back[i][j] = "up"
            else:
                dp[i][j] = left
                back[i][j] = "left"
    i, j = n, m
    pairs = []
    while i > 0 or j > 0:
        op = back[i][j]
        if op == "diag":
            pairs.append((i - 1, j - 1, costs[i - 1][j - 1], "dp"))
            i -= 1
            j -= 1
        elif op == "up":
            i -= 1
        else:
            j -= 1
    pairs.reverse()
    return pairs


def page_geometry_xml(page: dict, ocr_data: dict, image_name: str, width: int, height: int) -> str:
    lines = []
    for idx, line in enumerate(ocr_data.get("lines", []), 1):
        l, t, r, b = [int(v) for v in line["bbox"]]
        # Ensure a valid non-degenerate rectangle.
        if r <= l:
            r = l + 1
        if b <= t:
            b = t + 1
        ident = f"line{idx:04d}"
        lines.append(
            f'    <TextRegion id="region-{idx:04d}">\n'
            f'      <Coords points="{l},{t} {r},{t} {r},{b} {l},{b}" />\n'
            f'      <TextLine id="{ident}">\n'
            f'        <Coords points="{l},{t} {r},{t} {r},{b} {l},{b}" />\n'
            f'      </TextLine>\n'
            f'    </TextRegion>'
        )
    return PAGE_TEMPLATE.format(name=image_name, width=width, height=height, lines="\n".join(lines))


def build_dataset(run_name: str, align_runs: dict[str, str] | None = None) -> dict:
    parsed = json.loads(TRANSCRIPTIONS.read_text(encoding="utf-8"))
    align_runs = align_runs or {}
    pages_dir = WORK / "pages"
    records = []
    page_summaries = []
    for witness in parsed["witnesses"]:
        wid = witness["witness"]
        ocr_root = WORK / "ocr" / align_runs.get(wid, run_name)
        for page in witness["pages"]:
            label = page["canvas_label"]
            split = split_for_folio(page["folio_display"])
            refs = ref_page_lines(page)
            ocr_path = ocr_root / wid / f"{label}.json"
            if not ocr_path.exists():
                page_summaries.append(dict(witness=wid, page=label, folio=page["folio_display"], split=split,
                                           status="missing_ocr", refLines=len(refs), ocrLines=0, accepted=0))
                continue
            try:
                ocr_data = json.loads(ocr_path.read_text(encoding="utf-8"))
                ocr_lines = ocr_data.get("lines", [])
            except Exception as exc:
                page_summaries.append(dict(witness=wid, page=label, folio=page["folio_display"], split=split,
                                           status=f"invalid_ocr: {exc}", refLines=len(refs), ocrLines=0, accepted=0))
                continue
            pairs = align_lines([ln.get("text", "") for ln in ocr_lines], refs)
            # Filter emission for clearly non-matching substitutions on unequal-count pages.
            accepted = []
            rejected = 0
            for oi, ri, cost, method in pairs:
                if method == "dp" and cost > 0.88:
                    rejected += 1
                    continue
                record = dict(
                    id=f"{wid}:{label}:{oi:04d}",
                    witness=wid,
                    page=label,
                    folio=page["folio_display"],
                    split=split,
                    ocrLineIndex=oi,
                    refLineIndex=ri,
                    refColumn=refs[ri]["column"],
                    ocrText=ocr_lines[oi].get("text", ""),
                    rawReference=refs[ri]["raw"],
                    trainingLabel=refs[ri]["training"],
                    alignmentCost=round(cost, 5),
                    alignmentMethod=method,
                    bbox=[int(v) for v in ocr_lines[oi]["bbox"]],
                )
                accepted.append(record)
            records.extend(accepted)
            page_summaries.append(dict(
                witness=wid, page=label, folio=page["folio_display"], split=split, status="ok",
                refLines=len(refs), ocrLines=len(ocr_lines), equalCount=len(refs) == len(ocr_lines),
                alignedPairs=len(pairs), accepted=len(accepted), rejectedAlignment=rejected,
                trainingNonEmpty=sum(1 for r in accepted if r["trainingLabel"]),
                image=str(ROOT / "images" / wid / f"{label}.jpg"),
                ocrPath=str(ocr_path),
            ))
    summary = {}
    for wid in sorted({r["witness"] for r in records}):
        rows = [r for r in records if r["witness"] == wid]
        by_split = {}
        for split in ("train", "validation", "test"):
            sub = [r for r in rows if r["split"] == split]
            range_sub = [p for p in page_summaries if p["witness"] == wid and p["split"] == split]
            by_split[split] = dict(
                pages=len(range_sub),
                pagesOk=sum(1 for p in range_sub if p["status"] == "ok"),
                lines=len(sub),
                trainingNonEmpty=sum(1 for r in sub if r["trainingLabel"]),
            )
        summary[wid] = dict(
            pages=sum(1 for p in page_summaries if p["witness"] == wid),
            acceptedLines=len(rows),
            trainingNonEmpty=sum(1 for r in rows if r["trainingLabel"]),
            equalCountPages=sum(1 for p in page_summaries if p["witness"] == wid and p.get("equalCount")),
            rejectedAlignment=sum(p.get("rejectedAlignment", 0) for p in page_summaries if p["witness"] == wid),
            splits=by_split,
        )
    return dict(records=records, pages=page_summaries, summary=summary)


def write_geometry_and_tensors(parsed: dict, run_name: str, run_tensors: bool, workers: int) -> None:
    pages_dir = WORK / "pages"
    tensors_root = WORK / "tensors"
    ocr_root = WORK / "ocr" / run_name
    from PIL import Image
    jobs = []
    for witness in parsed["witnesses"]:
        wid = witness["witness"]
        for page in witness["pages"]:
            label = page["canvas_label"]
            image = ROOT / "images" / wid / f"{label}.jpg"
            ocr_path = ocr_root / wid / f"{label}.json"
            if not image.exists() or not ocr_path.exists():
                continue
            try:
                ocr_data = json.loads(ocr_path.read_text(encoding="utf-8"))
            except Exception:
                continue
            if not ocr_data.get("lines"):
                continue
            out_xml = pages_dir / wid / f"{label}.page.xml"
            out_dir = tensors_root / wid / label
            jobs.append((wid, label, image, ocr_path, out_xml, out_dir))
    pages_dir.mkdir(parents=True, exist_ok=True)
    tensors_root.mkdir(parents=True, exist_ok=True)

    def prepare_xml(job):
        wid, label, image, ocr_path, out_xml, out_dir = job
        with Image.open(image) as im:
            w, h = im.size
        ocr_data = json.loads(ocr_path.read_text(encoding="utf-8"))
        xml = page_geometry_xml(wid, ocr_data, image.name, w, h)
        out_xml.parent.mkdir(parents=True, exist_ok=True)
        out_xml.write_text(xml, encoding="utf-8")
        return len(ocr_data.get("lines", []))

    with concurrent.futures.ThreadPoolExecutor(max_workers=min(8, workers * 2)) as pool:
        counts = list(pool.map(prepare_xml, jobs))
    print(f"wrote {len(jobs)} PAGE geometry files ({sum(counts)} lines)", flush=True)
    if not run_tensors:
        return
    if not TENSORS_DLL.exists():
        raise SystemExit(f"tensor tool missing: {TENSORS_DLL}; build scripts/tensors first")

    def extract(job):
        wid, label, image, ocr_path, out_xml, out_dir = job
        marker = out_dir / "tensors.json"
        if marker.exists():
            try:
                existing = json.loads(marker.read_text())
                if len(existing) == len(json.loads(ocr_path.read_text()).get("lines", [])):
                    return dict(witness=wid, page=label, count=len(existing), cached=True)
            except Exception:
                pass
        out_dir.mkdir(parents=True, exist_ok=True)
        env = dict(os.environ)
        env.setdefault("DOTNET_CLI_TELEMETRY_OPTOUT", "1")
        proc = subprocess.run(["dotnet", str(TENSORS_DLL), str(image), str(out_xml), str(out_dir)],
                              capture_output=True, text=True, timeout=300, env=env)
        if proc.returncode != 0:
            return dict(witness=wid, page=label, error=proc.stderr[-1000:] + proc.stdout[-1000:])
        rows = json.loads(marker.read_text())
        return dict(witness=wid, page=label, count=len(rows), cached=False)

    started = time.monotonic()
    results = []
    with concurrent.futures.ThreadPoolExecutor(max_workers=workers) as pool:
        future_map = {pool.submit(extract, j): j for j in jobs}
        done = 0
        for fut in concurrent.futures.as_completed(future_map):
            job = future_map[fut]
            done += 1
            res = fut.result()
            results.append(res)
            if res.get("error"):
                print(f"TENSOR ERROR {job[0]}/{job[1]}: {res['error']}", file=sys.stderr, flush=True)
            if done % 40 == 0 or done == len(jobs):
                print(f"tensors {done}/{len(jobs)} elapsed={time.monotonic()-started:.1f}s", flush=True)
    errors = [r for r in results if r.get("error")]
    print(f"tensors done: {len(results)} pages, errors={len(errors)}, lines={sum(r.get('count',0) for r in results)}")
    if errors:
        sys.exit(1)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--run-name", default="stock-nomikos")
    parser.add_argument("--run-tensors", action="store_true")
    parser.add_argument("--workers", type=int, default=4)
    parser.add_argument("--align-run", action="append", default=[], metavar="WITNESS=RUN",
                        help="Use another OCR run for line-alignment text (same geometry/order).")
    args = parser.parse_args()
    align_runs = dict(item.split("=", 1) for item in args.align_run)
    WORK.mkdir(parents=True, exist_ok=True)
    dataset = build_dataset(args.run_name, align_runs)
    out_dir = WORK / "dataset"
    out_dir.mkdir(parents=True, exist_ok=True)
    (out_dir / "dataset.json").write_text(json.dumps(dataset, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    (out_dir / "summary.json").write_text(json.dumps(dataset["summary"], ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    for wid, info in dataset["summary"].items():
        print(wid, json.dumps(info["splits"], ensure_ascii=False))
        print(f"  accepted={info['acceptedLines']} equalPages={info['equalCountPages']}/{info['pages']} rejected={info['rejectedAlignment']}")
    parsed = json.loads(TRANSCRIPTIONS.read_text(encoding="utf-8"))
    write_geometry_and_tensors(parsed, args.run_name, args.run_tensors, args.workers)


if __name__ == "__main__":
    main()
