#!/usr/bin/env python3
"""Align OCR lines to version-2 transcription rows, split pages, and export bound tensors.

Alignment is monotone within each detected layout column and never uses an
equal-count shortcut. The DP allows one-to-one matches plus explicit skips,
1 OCR -> 2 reference splits and 2 OCR -> 1 reference merges. Match cost combines
normalized text distance, crop-height deviation, ink continuity and CTC frame
capacity (including repeated symbols); quality also records the cost gap to nearby
alternative reference rows. Quarantined/marginal pairs are excluded from training.

Outputs are versioned under work/dataset-v2 and work/tensors-v2 so historical
first-run dataset/tensor snapshots remain untouched.
"""
from __future__ import annotations

import argparse
import concurrent.futures
import hashlib
import json
import math
import os
import re
import subprocess
import sys
import time
import xml.etree.ElementTree as ET
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
REPO = ROOT.parents[1]
WORK = ROOT / "work"
TRANSCRIPTIONS = ROOT / "sources/transcriptions-v2.json"
EXCEPTIONS = ROOT / "sources/transcription-exceptions-v1.json"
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

def load_source_exceptions(parsed: dict | None = None) -> dict[tuple[str, str], dict]:
    """Load versioned page exceptions bound to the current reference digest."""
    if not EXCEPTIONS.exists():
        return {}
    doc = json.loads(EXCEPTIONS.read_text(encoding="utf-8"))
    if doc.get("schema") != "leviathan-training-transcription-exceptions-v1":
        raise ValueError("unsupported transcription exception schema")
    if doc.get("source", {}).get("sha256") != sha256_file(TRANSCRIPTIONS):
        raise ValueError("transcription exception list does not match the current reference SHA-256")
    out: dict[tuple[str, str], dict] = {}
    for exception in doc.get("exceptions", []):
        page = exception.get("page", {})
        key = (exception.get("witness"), page.get("canvasLabel"))
        if not all(key):
            raise ValueError("transcription exception lacks witness or canvas label")
        if exception.get("action", {}).get("excludeFromPositivePairs"):
            if key in out:
                raise ValueError(f"duplicate transcription exception page {key}")
            out[key] = exception
    return out


def layout_region_groups(layout_path: Path, ocr_count: int) -> list[tuple[int, int]] | None:
    """Return [start,end) OCR line ranges for each PAGE TextRegion, if consistent."""
    if not layout_path.exists():
        return None
    try:
        root = ET.parse(layout_path).getroot()
        groups = []
        offset = 0
        for region in root.findall(".//{*}TextRegion"):
            count = len(region.findall(".//{*}TextLine"))
            groups.append((offset, offset + count))
            offset += count
        if offset == ocr_count and groups:
            return groups
    except Exception:
        return None
    return None


def line_features(bbox: list[int], page_median_height: float, ocr_text: str,
                  image_gray: np.ndarray | None = None) -> dict:
    l, t, r, b = [int(v) for v in bbox]
    width_px = max(1, r - l)
    height_px = max(1, b - t)
    width_tensor = max(1, round(width_px * 48 / height_px))
    frames = (width_tensor + 3) // 4
    continuity = 1.0
    if image_gray is not None:
        crop = image_gray[max(0, t):min(image_gray.shape[0], b), max(0, l):min(image_gray.shape[1], r)]
        if crop.size:
            paper = float(np.quantile(crop, 0.95))
            threshold = paper - max(12.0, 0.16 * paper)
            row_fraction = (crop < threshold).mean(axis=1)
            peak = float(row_fraction.max())
            if peak <= 0:
                continuity = 0.0
            else:
                active = np.where(row_fraction > max(0.01, 0.03 * peak))[0]
                if len(active) == 0:
                    continuity = 0.0
                else:
                    span = row_fraction[active[0]:active[-1] + 1]
                    continuity = float((span > 0.08 * peak).mean())
    return dict(
        widthPx=width_px, heightPx=height_px, widthTensor=width_tensor, ctcFrames=frames,
        heightRatio=height_px / max(1.0, page_median_height),
        tall=height_px > 1.6 * page_median_height,
        inkContinuity=round(continuity, 4),
        ocrNorm=scorer.normalize(ocr_text, "letters"),
        ocrLength=len(scorer.normalize(ocr_text, "letters")),
    )


def align_column(ocr_global: list[int], ocr_features: list[dict], refs: list[dict],
                 ref_offset: int, params: dict) -> tuple[list[dict], dict]:
    """Monotone column alignment with skips, splits and merges."""
    n, m = len(ocr_global), len(refs)
    ocr_norm = [ocr_features[oi]["ocrNorm"] for oi in ocr_global]
    ref_norm = [scorer.normalize(r["raw"], "letters") for r in refs]

    def text_cost(a: str, b: str) -> float:
        return scorer.distance(a, b) / max(len(a), len(b), 1)

    def match_penalty(feat: dict, label: str) -> tuple[float, bool, int, int]:
        repeats = sum(a == b for a, b in zip(label, label[1:]))
        need = len(label) + repeats
        feasible = need <= feat["ctcFrames"]
        penalty = 0.0
        if feat["tall"]:
            penalty += 0.12
        penalty += min(0.12, 0.04 * abs(math.log(max(1e-3, feat["heightRatio"]))))
        penalty += min(0.08, 0.16 * max(0.0, 0.75 - feat["inkContinuity"]))
        if not feasible:
            penalty += 0.25
        return penalty, feasible, need, repeats

    match_costs = [[0.0] * m for _ in range(n)]
    match_details = [[None] * m for _ in range(n)]
    for i in range(n):
        feat = ocr_features[ocr_global[i]]
        for j in range(m):
            tc = text_cost(ocr_norm[i], ref_norm[j])
            penalty, feasible, need, repeats = match_penalty(feat, refs[j]["training"])
            match_costs[i][j] = tc + penalty
            match_details[i][j] = dict(textCost=tc, penalty=penalty, capacityOk=feasible,
                                       ctcNeeded=need, ctcRepeats=repeats)
    gap = params["gapCost"]
    block = params["blockPenalty"]
    inf = float("inf")
    dp = [[inf] * (m + 1) for _ in range(n + 1)]
    back: list[list[tuple[str, int, int] | None]] = [[None] * (m + 1) for _ in range(n + 1)]
    dp[0][0] = 0.0
    for i in range(n + 1):
        for j in range(m + 1):
            current = dp[i][j]
            if current == inf:
                continue
            if i < n and j < m:
                v = current + match_costs[i][j]
                if v < dp[i + 1][j + 1]:
                    dp[i + 1][j + 1] = v
                    back[i + 1][j + 1] = ("match", i, j)
            if i < n:
                v = current + gap
                if v < dp[i + 1][j]:
                    dp[i + 1][j] = v
                    back[i + 1][j] = ("skip_ocr", i, -1)
            if j < m:
                v = current + gap
                if v < dp[i][j + 1]:
                    dp[i][j + 1] = v
                    back[i][j + 1] = ("skip_ref", -1, j)
            if i < n and j + 1 < m:
                cost = text_cost(ocr_norm[i], ref_norm[j] + ref_norm[j + 1]) + block
                v = current + cost
                if v < dp[i + 1][j + 2]:
                    dp[i + 1][j + 2] = v
                    back[i + 1][j + 2] = ("split", i, j)
            if i + 1 < n and j < m:
                cost = text_cost(ocr_norm[i] + ocr_norm[i + 1], ref_norm[j]) + block
                v = current + cost
                if v < dp[i + 2][j + 1]:
                    dp[i + 2][j + 1] = v
                    back[i + 2][j + 1] = ("merge", i, j)
    candidates = []
    i, j = n, m
    while i > 0 or j > 0:
        step = back[i][j]
        if step is None:
            raise RuntimeError("alignment backtrack failed")
        op, oi, rj = step
        if op == "match":
            feat = ocr_features[ocr_global[oi]]
            details = match_details[oi][rj]
            nearest = None
            for k in range(max(0, rj - 2), min(m, rj + 3)):
                if k == rj:
                    continue
                value = text_cost(ocr_norm[oi], ref_norm[k])
                if nearest is None or value < nearest:
                    nearest = value
            near_cost = nearest if nearest is not None else 1.0
            candidates.append(dict(
                op="match", ocrIndex=ocr_global[oi], refIndex=ref_offset + rj,
                columnRefIndex=rj, cost=match_costs[oi][rj],
                textCost=round(details["textCost"], 5), penalty=round(details["penalty"], 5),
                nearCost=round(near_cost, 5), costGap=round(near_cost - details["textCost"], 5),
                capacityOk=details["capacityOk"], ctcNeeded=details["ctcNeeded"],
                ctcRepeats=details["ctcRepeats"], ctcFrames=feat["ctcFrames"],
                cropHeight=feat["heightPx"], heightRatio=round(feat["heightRatio"], 4),
                inkContinuity=feat["inkContinuity"],
            ))
            i, j = i - 1, j - 1
        elif op == "skip_ocr":
            candidates.append(dict(op="skip_ocr", ocrIndex=ocr_global[oi], columnRefIndex=None))
            i -= 1
        elif op == "skip_ref":
            candidates.append(dict(op="skip_ref", ocrIndex=None, refIndex=ref_offset + rj,
                                   columnRefIndex=rj))
            j -= 1
        elif op == "split":
            candidates.append(dict(op="split", ocrIndex=ocr_global[oi],
                                   refIndex=ref_offset + rj, columnRefIndex=rj))
            i -= 1
            j -= 2
        elif op == "merge":
            candidates.append(dict(op="merge", ocrIndex=ocr_global[oi],
                                   refIndex=ref_offset + rj, columnRefIndex=rj))
            i -= 2
            j -= 1
        else:
            raise RuntimeError(op)
    candidates.reverse()
    counts = {name: sum(1 for c in candidates if c["op"] == name)
              for name in ("match", "skip_ocr", "skip_ref", "split", "merge")}
    counts["dpCost"] = round(dp[n][m], 4)
    return candidates, counts


def build_dataset(run_name: str, align_runs: dict[str, str], params: dict) -> dict:
    parsed = json.loads(TRANSCRIPTIONS.read_text(encoding="utf-8"))
    exceptions = load_source_exceptions(parsed)
    records = []
    rejected_records = []
    page_summaries = []
    for witness in parsed["witnesses"]:
        wid = witness["witness"]
        main_root = WORK / "ocr" / run_name
        align_root = WORK / "ocr" / align_runs.get(wid, run_name)
        for page in witness["pages"]:
            label = page["canvas_label"]
            split = split_for_folio(page["folio_display"])
            refs_by_col = [dict(column=col["column"], lines=col["lines"]) for col in page["columns"]]
            refs = ref_page_lines(page)
            if (wid, label) in exceptions:
                exception = exceptions[(wid, label)]
                for ref_i, ref in enumerate(refs):
                    rejected_records.append(dict(
                        witness=wid, page=label, split=split, reason="source-exception",
                        exceptionId=exception["id"], ocrLineIndex=None, refLineIndex=ref_i,
                        refColumn=ref["column"], evidenceText=None,
                        rawReference=ref["raw"], trainingLabel=ref["training"],
                        image=str(ROOT / "images" / wid / f"{label}.jpg"),
                    ))
                page_summaries.append(dict(
                    witness=wid, page=label, folio=page["folio_display"], split=split,
                    status="excluded_source_exception", sourceException=exception["id"],
                    refLines=len(refs), ocrLines=0, accepted=0,
                ))
                continue
            main_path = main_root / wid / f"{label}.json"
            ocr_path = align_root / wid / f"{label}.json"
            if not main_path.exists() or not ocr_path.exists():
                page_summaries.append(dict(witness=wid, page=label, folio=page["folio_display"], split=split,
                                           status="missing_ocr", refLines=len(refs), ocrLines=0, accepted=0))
                continue
            try:
                main_lines = json.loads(main_path.read_text(encoding="utf-8")).get("lines", [])
                ocr_lines = json.loads(ocr_path.read_text(encoding="utf-8")).get("lines", [])
            except Exception as exc:
                page_summaries.append(dict(witness=wid, page=label, folio=page["folio_display"], split=split,
                                           status=f"invalid_ocr: {exc}", refLines=len(refs), ocrLines=0, accepted=0))
                continue
            if len(main_lines) != len(ocr_lines) or any(a.get("bbox") != b.get("bbox")
                                                       for a, b in zip(main_lines, ocr_lines)):
                page_summaries.append(dict(witness=wid, page=label, folio=page["folio_display"], split=split,
                                           status="quarantined_evidence_geometry_mismatch", refLines=len(refs),
                                           ocrLines=len(ocr_lines), accepted=0))
                continue
            layout_path = WORK / "layouts" / run_name / wid / f"{label}.page.xml"
            groups = layout_region_groups(layout_path, len(ocr_lines))
            # Decide alignment scopes: per detected region when it matches reference column count.
            if len(refs_by_col) == 1:
                scopes = [("page", list(range(len(ocr_lines))), refs_by_col[0]["lines"], 0)]
            elif groups is not None and len(groups) == len(refs_by_col):
                scopes = []
                ref_offset = 0
                for (start, end), col in zip(groups, refs_by_col):
                    scopes.append((f"column-{col['column']}", list(range(start, end)), col["lines"], ref_offset))
                    ref_offset += len(col["lines"])
            else:
                page_summaries.append(dict(witness=wid, page=label, folio=page["folio_display"], split=split,
                                           status="quarantined_column_mismatch", refLines=len(refs),
                                           ocrLines=len(ocr_lines), accepted=0,
                                           detectedRegions=len(groups) if groups else 0,
                                           referenceColumns=len(refs_by_col)))
                continue
            heights = [max(1, int(ln["bbox"][3]) - int(ln["bbox"][1])) for ln in ocr_lines]
            median_height = float(np.median(heights)) if heights else 1.0
            try:
                image_path = ROOT / "images" / wid / f"{label}.jpg"
                with Image.open(image_path) as im:
                    gray = np.asarray(im.convert("L"), dtype=np.float32)
            except Exception:
                gray = None
            features = [line_features(ln["bbox"], median_height, ln.get("text", ""), gray)
                        for ln in ocr_lines]
            accepted = []
            op_counts = {k: 0 for k in ("match", "skip_ocr", "skip_ref", "split", "merge")}
            rejected = {"lowCost": 0, "suspicious": 0}
            for scope_name, ocr_indices, ref_col_lines, ref_offset in scopes:
                candidates, counts = align_column(ocr_indices, features, ref_col_lines, ref_offset, params)
                for k, v in counts.items():
                    if k in op_counts:
                        op_counts[k] += v
                max_cost = params["maxMatchTextCost"]
                for cand in candidates:
                    if cand["op"] != "match":
                        if cand["op"] in ("split", "merge", "skip_ocr", "skip_ref"):
                            oi = cand.get("ocrIndex")
                            ri = cand.get("refIndex")
                            rejected_records.append(dict(
                                witness=wid, page=label, split=split, reason=cand["op"],
                                ocrLineIndex=oi, refLineIndex=ri,
                                evidenceText=None if oi is None else ocr_lines[oi].get("text", ""),
                                rawReference=None if ri is None else refs[ri]["raw"],
                                bbox=None if oi is None else [int(v) for v in main_lines[oi]["bbox"]],
                                image=str(ROOT / "images" / wid / f"{label}.jpg"),
                            ))
                        continue
                    oi = cand["ocrIndex"]
                    ri = cand["refIndex"]
                    ref = refs[ri]
                    ocr = ocr_lines[oi]
                    feature = features[oi]
                    suspicious = (feature["ocrLength"] >= 10 and cand["textCost"] >= 0.50
                                  and cand["nearCost"] <= 0.20)
                    # A clearly cheaper neighboring row is an ambiguous alignment.
                    if cand["nearCost"] + 0.05 < cand["textCost"]:
                        suspicious = True
                    if suspicious:
                        rejected["suspicious"] += 1
                        rejected_records.append(dict(
                            witness=wid, page=label, split=split, reason="suspicious",
                            ocrLineIndex=oi, refLineIndex=ri, refColumn=ref["column"],
                            evidenceText=ocr.get("text", ""), rawReference=ref["raw"],
                            trainingLabel=ref["training"],
                            textCost=cand["textCost"], nearCost=cand["nearCost"],
                            costGap=cand["costGap"], capacityOk=cand["capacityOk"],
                            bbox=[int(v) for v in main_lines[oi]["bbox"]],
                            image=str(ROOT / "images" / wid / f"{label}.jpg"),
                        ))
                        continue
                    if cand["textCost"] > max_cost:
                        rejected["lowCost"] += 1
                        rejected_records.append(dict(
                            witness=wid, page=label, split=split, reason="low-cost",
                            ocrLineIndex=oi, refLineIndex=ri, refColumn=ref["column"],
                            evidenceText=ocr.get("text", ""), rawReference=ref["raw"],
                            trainingLabel=ref["training"],
                            textCost=cand["textCost"], nearCost=cand["nearCost"],
                            costGap=cand["costGap"], capacityOk=cand["capacityOk"],
                            bbox=[int(v) for v in main_lines[oi]["bbox"]],
                            image=str(ROOT / "images" / wid / f"{label}.jpg"),
                        ))
                        continue
                    accepted.append(dict(
                        id=f"{wid}:{label}:{oi:04d}",
                        witness=wid, page=label, folio=page["folio_display"], split=split,
                        ocrLineIndex=oi, refLineIndex=ri, refColumn=ref["column"],
                        ocrText=ocr.get("text", ""),
                        evidenceText=ocr.get("text", ""),
                        rawReference=ref["raw"], trainingLabel=ref["training"],
                        alignmentScope=scope_name,
                        alignmentOp="match", alignmentMethod="column-monotone-dp",
                        alignmentCost=round(cand["cost"], 5),
                        textCost=cand["textCost"], nearCost=cand["nearCost"],
                        costGap=cand["costGap"], penalty=cand["penalty"],
                        cropHeight=cand["cropHeight"], heightRatio=cand["heightRatio"],
                        inkContinuity=cand["inkContinuity"],
                        ctcFrames=cand["ctcFrames"], ctcNeeded=cand["ctcNeeded"],
                        capacityOk=cand["capacityOk"],
                        bbox=[int(v) for v in main_lines[oi]["bbox"]],
                    ))
            records.extend(accepted)
            page_summaries.append(dict(
                witness=wid, page=label, folio=page["folio_display"], split=split, status="ok",
                refLines=len(refs), ocrLines=len(ocr_lines),
                accepted=len(accepted), rejectedLowCost=rejected["lowCost"],
                rejectedSuspicious=rejected["suspicious"],
                trainingNonEmpty=sum(1 for r in accepted if r["trainingLabel"]),
                trainable=sum(1 for r in accepted if r["trainingLabel"] and r["capacityOk"]),
                ops=op_counts, scatter=len(ocr_lines) - op_counts["match"] - op_counts["skip_ocr"],
                image=str(ROOT / "images" / wid / f"{label}.jpg"),
                mainOcrPath=str(main_path), evidenceOcrPath=str(ocr_path),
                layoutPath=str(layout_path),
            ))
    summary = {}
    for wid in sorted({p["witness"] for p in page_summaries}):
        pages = [p for p in page_summaries if p["witness"] == wid]
        rows = [r for r in records if r["witness"] == wid]
        by_split = {}
        for split in ("train", "validation", "test"):
            sub = [r for r in rows if r["split"] == split]
            pages_sub = [p for p in pages if p["split"] == split]
            by_split[split] = dict(
                pages=len(pages_sub), pagesOk=sum(1 for p in pages_sub if p["status"] == "ok"),
                quarantinedPages=sum(1 for p in pages_sub if p["status"].startswith("quarantined")),
                lines=len(sub), trainingNonEmpty=sum(1 for r in sub if r["trainingLabel"]),
                trainable=sum(1 for r in sub if r["trainingLabel"] and r["capacityOk"]),
            )
        summary[wid] = dict(
            pages=len(pages), acceptedLines=len(rows),
            trainableLines=sum(1 for r in rows if r["trainingLabel"] and r["capacityOk"]),
            rejectedLowCost=sum(p.get("rejectedLowCost", 0) for p in pages),
            rejectedSuspicious=sum(p.get("rejectedSuspicious", 0) for p in pages),
            quarantinedPages=[p["page"] + ":" + p["status"] for p in pages if p["status"].startswith("quarantined")],
            sourceExceptionPages=[p["page"] for p in pages if p["status"] == "excluded_source_exception"],
            sourceExceptionLines=sum(p.get("refLines", 0) for p in pages if p["status"] == "excluded_source_exception"),
            ops={k: sum(p.get("ops", {}).get(k, 0) for p in pages)
                 for k in ("match", "skip_ocr", "skip_ref", "split", "merge")},
            splits=by_split,
        )
    return dict(schema="leviathan-training-dataset-v2", params=params,
                datasetRun=run_name, evidenceRuns=align_runs,
                records=records, pages=page_summaries, summary=summary), rejected_records


def page_geometry_xml(page: dict, ocr_data: dict, image_name: str, width: int, height: int) -> str:
    lines = []
    for idx, line in enumerate(ocr_data.get("lines", []), 1):
        l, t, r, b = [int(v) for v in line["bbox"]]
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


def write_geometry_and_tensors(parsed: dict, run_name: str, run_tensors: bool, workers: int,
                               tensors_dir: Path) -> None:
    pages_dir = WORK / "pages"
    tensors_root = tensors_dir
    ocr_root = WORK / "ocr" / run_name
    exceptions = load_source_exceptions(parsed)
    jobs = []
    for witness in parsed["witnesses"]:
        wid = witness["witness"]
        for page in witness["pages"]:
            label = page["canvas_label"]
            if (wid, label) in exceptions:
                continue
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
    tool_sha = sha256_file(TENSORS_DLL)

    def extract(job):
        wid, label, image, ocr_path, out_xml, out_dir = job
        marker = out_dir / "tensors.json"
        manifest_path = out_dir / "tensor-manifest.json"
        image_sha = sha256_file(image)
        xml_sha = sha256_file(out_xml)
        expected_cli = "dotnet " + str(TENSORS_DLL)
        if marker.exists() and manifest_path.exists():
            try:
                manifest = json.loads(manifest_path.read_text())
                if (manifest.get("imageSha256") == image_sha and
                        manifest.get("pageXmlSha256") == xml_sha and
                        manifest.get("toolSha256") == tool_sha and
                        manifest.get("command") == expected_cli):
                    existing = json.loads(marker.read_text())
                    ocr_lines = json.loads(ocr_path.read_text()).get("lines", [])
                    tensor_hashes = manifest.get("tensorHashes", {})
                    if (len(existing) == len(ocr_lines) and
                            len(tensor_hashes) == len(existing) and
                            all(existing[i].get("box") == [int(v) for v in ocr_lines[i]["bbox"]]
                                for i in range(len(existing))) and
                            all(row["filename"] in tensor_hashes and
                                sha256_file(out_dir / row["filename"]) == tensor_hashes[row["filename"]]
                                for row in existing)):
                        return dict(witness=wid, page=label, count=len(existing), cached=True,
                                    manifest=manifest)
            except Exception:
                pass
        out_dir.mkdir(parents=True, exist_ok=True)
        for stale in out_dir.glob("*"):
            if stale.is_file():
                stale.unlink()
        env = dict(os.environ)
        env.setdefault("DOTNET_CLI_TELEMETRY_OPTOUT", "1")
        proc = subprocess.run(["dotnet", str(TENSORS_DLL), str(image), str(out_xml), str(out_dir)],
                              capture_output=True, text=True, timeout=300, env=env)
        if proc.returncode != 0:
            return dict(witness=wid, page=label, error=proc.stderr[-1000:] + proc.stdout[-1000:])
        rows = json.loads(marker.read_text())
        ocr_lines = json.loads(ocr_path.read_text()).get("lines", [])
        if len(rows) != len(ocr_lines):
            return dict(witness=wid, page=label, error="tensor count mismatch")
        for i, (row, ocr_line) in enumerate(zip(rows, ocr_lines)):
            if row.get("box") != [int(v) for v in ocr_line["bbox"]]:
                return dict(witness=wid, page=label, error=f"box order mismatch at {i}")
            expected_len = int(row["width"]) * int(row["height"])
            if (out_dir / row["filename"]).stat().st_size != expected_len:
                return dict(witness=wid, page=label, error=f"tensor size mismatch at {i}")
        manifest = dict(
            imageSha256=image_sha, pageXmlSha256=xml_sha, toolSha256=tool_sha,
            command=expected_cli, lineCount=len(rows),
            orderedBoxes=[row["box"] for row in rows],
            tensorHashes={row["filename"]: sha256_file(out_dir / row["filename"]) for row in rows},
            sourceOcrPath=str(ocr_path), sourceOcrSha256=sha256_file(ocr_path),
        )
        manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=1) + "\n")
        return dict(witness=wid, page=label, count=len(rows), cached=False, manifest=manifest)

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
    cached = sum(1 for r in results if r.get("cached"))
    print(f"tensors done: {len(results)} pages, errors={len(errors)}, lines={sum(r.get('count',0) for r in results)}, cached={cached}")
    if errors:
        sys.exit(1)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--run-name", default="stock-isolated")
    parser.add_argument("--run-tensors", action="store_true")
    parser.add_argument("--workers", type=int, default=4)
    parser.add_argument("--align-run", action="append", default=[], metavar="WITNESS=RUN",
                        help="Use another OCR run for line-alignment text (same geometry/order).")
    parser.add_argument("--out-dir", type=Path, default=WORK / "dataset-v2")
    parser.add_argument("--tensors-dir", type=Path, default=WORK / "tensors-v2")
    parser.add_argument("--gap-cost", type=float, default=0.75)
    parser.add_argument("--block-penalty", type=float, default=0.35)
    parser.add_argument("--max-match-text-cost", type=float, default=0.65)
    args = parser.parse_args()
    align_runs = dict(item.split("=", 1) for item in args.align_run)
    params = dict(gapCost=args.gap_cost, blockPenalty=args.block_penalty,
                  maxMatchTextCost=args.max_match_text_cost)
    WORK.mkdir(parents=True, exist_ok=True)
    dataset, rejected_records = build_dataset(args.run_name, align_runs, params)
    out_dir = args.out_dir
    out_dir.mkdir(parents=True, exist_ok=True)
    (out_dir / "dataset.json").write_text(json.dumps(dataset, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    (out_dir / "summary.json").write_text(json.dumps(dataset["summary"], ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    (out_dir / "rejected.json").write_text(json.dumps(rejected_records, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    reason_counts = {k: sum(1 for r in rejected_records if r["reason"] == k)
                     for k in sorted({r["reason"] for r in rejected_records})}
    print("rejected candidates", len(rejected_records), reason_counts)
    for wid, info in dataset["summary"].items():
        print(wid, json.dumps({k: info[k] for k in ("acceptedLines", "trainableLines", "rejectedLowCost",
                                                    "rejectedSuspicious", "ops", "quarantinedPages")}, ensure_ascii=False))
        print("  splits", json.dumps(info["splits"], ensure_ascii=False))
    parsed = json.loads(TRANSCRIPTIONS.read_text(encoding="utf-8"))
    write_geometry_and_tensors(parsed, args.run_name, args.run_tensors, args.workers, args.tensors_dir)


if __name__ == "__main__":
    main()
