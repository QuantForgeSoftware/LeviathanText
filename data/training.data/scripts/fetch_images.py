#!/usr/bin/env python3
"""Fetch source manifests and one manuscript image per transcribed page.

Images are stored under data/training.data/images/<witness>/<canvas-label>.jpg.
A hash-verified manifest is written to data/training.data/images/manifest.json.
The script is idempotent: existing valid images are reused after hash check.
"""
from __future__ import annotations

import argparse
import concurrent.futures
import hashlib
import io
import json
import re
import subprocess
import sys
import time
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SOURCES = ROOT / "sources"
MANIFESTS = SOURCES / "manifests"
IMAGES = ROOT / "images"
SUMMARY = SOURCES / "transcriptions-summary-v2.json"
TRANSCRIPTIONS = SOURCES / "transcriptions-v2.json"


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


# Headers that work for Gallica's Cloudflare-protected IIIF endpoints with curl.
SAFARI_UA = (
    "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) "
    "AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Safari/605.1.15"
)
GALLICA_HEADERS = [
    "-H", f"User-Agent: {SAFARI_UA}",
    "-H", "Accept: text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8",
    "-H", "Accept-Language: en-US,en;q=0.9",
    "-H", "Sec-Fetch-Dest: document",
    "-H", "Sec-Fetch-Mode: navigate",
    "-H", "Sec-Fetch-Site: none",
    "-H", "Sec-Fetch-User: ?1",
]


def curl_download(url: str, target: Path, timeout: int = 120, retries: int = 4,
                  gallica: bool = False, expect: str = "image") -> dict:
    """Download URL with curl; retry on transient errors; write atomically."""
    target.parent.mkdir(parents=True, exist_ok=True)
    errors = []
    for attempt in range(1, retries + 1):
        part = target.with_suffix(target.suffix + f".part{attempt}")
        cmd = [
            "curl", "-sS", "-L", "-m", str(timeout), "--http1.1",
            "-o", str(part),
            "-w", "%{http_code}\t%{size_download}\t%{content_type}\t%{url_effective}",
        ]
        if gallica:
            cmd[1:1] = list(GALLICA_HEADERS)
        else:
            # CUDL / Trinity endpoints work with ordinary curl defaults, but use
            # a browser UA to be polite and avoid trivial bot filters.
            cmd[1:1] = ["-H", f"User-Agent: {SAFARI_UA}"]
        cmd.append(url)
        started = time.monotonic()
        proc = subprocess.run(cmd, capture_output=True, text=True)
        elapsed = round(time.monotonic() - started, 3)
        if proc.returncode == 0:
            parts = proc.stdout.strip().split("\t")
            code = int(parts[0]) if parts and parts[0].isdigit() else 0
            size = int(parts[1]) if len(parts) > 1 and parts[1].isdigit() else part.stat().st_size if part.exists() else 0
            ctype = parts[2] if len(parts) > 2 else ""
            ok_type = ctype.startswith("image/") if expect == "image" else ("json" in ctype or "text/" in ctype or "xml" in ctype or "octet" in ctype)
            if code == 200 and ok_type:
                part.replace(target)
                return dict(status=code, bytes=size, contentType=ctype, finalUrl=parts[3] if len(parts) > 3 else url,
                            seconds=elapsed, attempts=attempt)
            errors.append(dict(attempt=attempt, code=code, contentType=ctype, bytes=size, stderr=proc.stderr[-300:]))
            if part.exists():
                part.unlink()
        else:
            errors.append(dict(attempt=attempt, error=proc.stderr[-300:], code=proc.stdout[-300:]))
            if part.exists():
                part.unlink()
        # Gallica returns HTTP 429 under bursty concurrency; back off more
        # substantially for rate-limit responses.
        if errors and errors[-1].get("code") in (429, 503, 502, 504):
            time.sleep(min(10 * attempt, 60))
        else:
            time.sleep(min(2 * attempt, 8))
    raise RuntimeError(f"download failed for {url}: {errors}")


def fetch_manifest(witness: str, url: str, gallica: bool = False) -> Path:
    MANIFESTS.mkdir(parents=True, exist_ok=True)
    target = MANIFESTS / f"{witness}.json"
    if target.exists() and target.stat().st_size > 100:
        try:
            json.loads(target.read_text(encoding="utf-8"))
            return target
        except Exception:
            target.unlink()
    result = curl_download(url, target, timeout=90, retries=4, gallica=gallica, expect="json")
    json.loads(target.read_text(encoding="utf-8"))
    meta = dict(url=url, fetchedAt=time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()), **result)
    (MANIFESTS / f"{witness}.download.json").write_text(json.dumps(meta, indent=2) + "\n")
    return target


def get_canvases(manifest: dict) -> list[dict]:
    if "sequences" in manifest:
        canvases = manifest["sequences"][0]["canvases"]
    elif "items" in manifest:
        canvases = manifest["items"]
    else:
        raise ValueError("Unknown IIIF manifest shape")
    out = []
    for c in canvases:
        label = str(c.get("label"))
        if isinstance(c.get("label"), dict):
            label = str(c["label"].get("en") or next(iter(c["label"].values())))
        if "images" in c:
            resource = c["images"][0]["resource"]
        else:
            resource = c["items"][0]["items"][0]["body"]
        service = resource.get("service")
        if isinstance(service, list):
            service = service[0]
        out.append(dict(
            label=label,
            canvasId=c.get("@id") or c.get("id"),
            resourceId=resource.get("@id") or resource.get("id"),
            serviceId=service.get("@id") if isinstance(service, dict) else None,
            width=c.get("width") or resource.get("width"),
            height=c.get("height") or resource.get("height"),
        ))
    return out


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--only", action="append", choices=["bezae", "bnf_grec17", "trinity_o424"])
    parser.add_argument("--workers", type=int, default=6)
    parser.add_argument("--manifest-only", action="store_true")
    args = parser.parse_args()

    parsed = json.loads(TRANSCRIPTIONS.read_text(encoding="utf-8"))
    witnesses = {w["witness"]: w for w in parsed["witnesses"]}
    Image_dir = IMAGES
    Image_dir.mkdir(parents=True, exist_ok=True)
    manifest_path = IMAGES / "manifest.json"
    existing = json.loads(manifest_path.read_text()) if manifest_path.exists() else {"images": [], "sources": {}}
    records = {r["witness"] + "|" + r["canvasLabel"]: r for r in existing.get("images", [])}
    source_meta = dict(existing.get("sources", {}))

    specs = {
        "bezae": dict(
            url="https://cudl.lib.cam.ac.uk/iiif/MS-NN-00002-00041",
            gallica=False,
            size_suffix="/full/2500,/0/default.jpg",
            kind="cudl",
        ),
        "bnf_grec17": dict(
            url="https://gallica.bnf.fr/iiif/ark:/12148/btv1b10515747h/manifest.json",
            gallica=True,
            size_suffix="",
            kind="gallica",
        ),
        "trinity_o424": dict(
            url="https://mss-cat.trin.cam.ac.uk/Manuscript/O.4.24/manifest.json",
            gallica=False,
            size_suffix="/full/2000,/0/default.jpg",
            kind="trinity",
        ),
    }
    wanted = args.only or list(specs)
    jobs = []
    for wid in wanted:
        spec = specs[wid]
        mpath = fetch_manifest(wid, spec["url"], gallica=spec["gallica"])
        manifest = json.loads(mpath.read_text(encoding="utf-8"))
        canvases = get_canvases(manifest)
        if spec["kind"] == "cudl":
            source_meta[wid] = dict(
                manifestUrl=spec["url"], attribution=manifest.get("attribution"),
                label=manifest.get("label"), canvasCount=len(canvases),
                manifestSha256=sha256_file(mpath),
            )
        elif spec["kind"] == "trinity":
            source_meta[wid] = dict(
                manifestUrl=spec["url"], attribution=manifest.get("attribution"),
                license=manifest.get("license"), label=manifest.get("label"),
                canvasCount=len(canvases), manifestSha256=sha256_file(mpath),
            )
        else:
            source_meta[wid] = dict(
                manifestUrl=spec["url"], attribution=manifest.get("attribution"),
                license=manifest.get("license"), label=manifest.get("label"),
                related=manifest.get("related"), canvasCount=len(canvases),
                manifestSha256=sha256_file(mpath),
            )
        by_label = {}
        for c in canvases:
            by_label.setdefault(c["label"], c)
        witness = witnesses[wid]
        for page in witness["pages"]:
            label = page["canvas_label"]
            if label not in by_label:
                raise KeyError(f"{wid}: transcription canvas label {label!r} not in manifest ({len(by_label)} labels)")
            canvas = by_label[label]
            if spec["kind"] == "gallica":
                url = canvas["resourceId"]
            else:
                if not canvas.get("serviceId"):
                    raise KeyError(f"{wid}: no IIIF service for {label}: {canvas}")
                url = canvas["serviceId"] + spec["size_suffix"]
            target = IMAGES / wid / f"{label}.jpg"
            jobs.append(dict(
                witness=wid, canvasLabel=label, folioDisplay=page["folio_display"],
                url=url, target=target,
                manifestWidth=canvas.get("width"), manifestHeight=canvas.get("height"),
                canvasId=canvas.get("canvasId"), resourceId=canvas.get("resourceId"),
                gallica=spec["gallica"],
            ))
    if args.manifest_only:
        print(json.dumps(source_meta, indent=2))
        return

    def fetch_one(job: dict) -> dict:
        key = job["witness"] + "|" + job["canvasLabel"]
        target: Path = job["target"]
        if target.exists():
            try:
                with Image.open(target) as im:
                    im.verify()
                with Image.open(target) as im:
                    size = im.size
                rec = records.get(key)
                if rec and rec.get("sha256") == sha256_file(target) and rec.get("width") == size[0] and rec.get("height") == size[1]:
                    return rec
                return dict(
                    witness=job["witness"], canvasLabel=job["canvasLabel"], folioDisplay=job["folioDisplay"],
                    url=job["url"], canvasId=job["canvasId"], resourceId=job["resourceId"],
                    bytes=target.stat().st_size, sha256=sha256_file(target), width=size[0], height=size[1],
                    status=200, contentType="image/jpeg", cached=True,
                )
            except Exception:
                target.unlink(missing_ok=True)
        meta = curl_download(job["url"], target, timeout=180, retries=8 if job["gallica"] else 4, gallica=job["gallica"])
        if job["gallica"]:
            time.sleep(2.0)
        try:
            with Image.open(target) as im:
                im.load()
                width, height = im.size
            rec = dict(
                witness=job["witness"], canvasLabel=job["canvasLabel"], folioDisplay=job["folioDisplay"],
                url=job["url"], canvasId=job["canvasId"], resourceId=job["resourceId"],
                bytes=target.stat().st_size, sha256=sha256_file(target), width=width, height=height,
                status=meta["status"], contentType=meta["contentType"], cached=False,
                seconds=meta["seconds"], attempts=meta["attempts"],
            )
        except Exception:
            target.unlink(missing_ok=True)
            raise
        return rec

    results = []
    failures = []
    started = time.monotonic()
    with concurrent.futures.ThreadPoolExecutor(max_workers=args.workers) as pool:
        future_map = {pool.submit(fetch_one, j): j for j in jobs}
        done = 0
        for fut in concurrent.futures.as_completed(future_map):
            job = future_map[fut]
            done += 1
            try:
                rec = fut.result()
                results.append(rec)
                records[rec["witness"] + "|" + rec["canvasLabel"]] = rec
            except Exception as exc:
                failures.append(dict(witness=job["witness"], canvasLabel=job["canvasLabel"], url=job["url"], error=str(exc)))
                print(f"FAIL {job['witness']} {job['canvasLabel']}: {exc}", file=sys.stderr, flush=True)
            if done % 25 == 0 or done == len(jobs):
                print(f"images {done}/{len(jobs)} elapsed={time.monotonic()-started:.1f}s failures={len(failures)}", flush=True)
    all_records = sorted(records.values(), key=lambda r: (r["witness"], r["canvasLabel"]))
    manifest_out = dict(
        schema="leviathan-training-images-v1",
        updatedAt=time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        sources=source_meta,
        failures=failures,
        images=all_records,
    )
    manifest_path.write_text(json.dumps(manifest_out, ensure_ascii=False, indent=1) + "\n")
    counts = {}
    for r in all_records:
        counts[r["witness"]] = counts.get(r["witness"], 0) + 1
    print("done", counts, "failures", len(failures), "total_seconds", round(time.monotonic() - started, 1))
    if failures:
        sys.exit(1)


if __name__ == "__main__":
    main()
