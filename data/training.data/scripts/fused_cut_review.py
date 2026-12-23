#!/usr/bin/env python3
"""Offline, source-bound fused-cut review. No OCR, fitting, or automatic approval."""
import argparse
import ctypes
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import sys
import tempfile
import unicodedata

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SCHEMA = "fused-cut-human-review-v1"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def digest(value):
    return hashlib.sha256(json.dumps(value, ensure_ascii=False, sort_keys=True,
                                     separators=(",", ":"), allow_nan=False).encode()).hexdigest()


def file_hash(path):
    h = hashlib.sha256()
    with Path(path).open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            h.update(block)
    return h.hexdigest()


def load(path):
    def unique(pairs):
        result = {}
        for key, value in pairs:
            require(key not in result, f"duplicate JSON key: {key}")
            result[key] = value
        return result
    return json.loads(Path(path).read_text(encoding="utf-8"), object_pairs_hook=unique)


def write_json(path, data):
    Path(path).write_text(json.dumps(data, ensure_ascii=False, indent=2,
                                    allow_nan=False) + "\n", encoding="utf-8")


def inside(path, parent):
    return Path(path).resolve().is_relative_to(Path(parent).resolve())


def destination(path, root, protected=()):
    path = Path(path).absolute()
    require(not os.path.lexists(path), f"output already exists: {path}")
    path = path.resolve()
    for directory in ("sources", "images", "results", "models", "scripts"):
        require(not inside(path, root / directory), "output is inside protected inputs")
    for item in protected:
        item = Path(item).resolve()
        require(not inside(item, path), "output contains a protected input")
        if item.is_dir():
            require(not inside(path, item), "output is inside a protected artifact")
    return path


def publish(stage, output):
    """Atomic no-replace directory rename (macOS/Linux); never fall back to replace."""
    libc = ctypes.CDLL(None, use_errno=True)
    if sys.platform == "darwin":
        function = libc.renamex_np
        args = (os.fsencode(stage), os.fsencode(output), 4)  # RENAME_EXCL
    elif sys.platform.startswith("linux"):
        function = libc.renameat2
        args = (-100, os.fsencode(stage), -100, os.fsencode(output), 1)
    else:
        raise ValueError("atomic exclusive publication requires macOS or Linux")
    if function(*args) != 0:
        error = ctypes.get_errno()
        raise OSError(error, os.strerror(error), str(output))


def atomic_directory(output, writer):
    output.parent.mkdir(parents=True, exist_ok=True)
    stage = Path(tempfile.mkdtemp(prefix=f".{output.name}.partial-", dir=output.parent))
    try:
        writer(stage)
        # Flush contents before making the complete directory visible.
        for path in stage.rglob("*"):
            if path.is_file():
                with path.open("rb") as stream:
                    os.fsync(stream.fileno())
        publish(stage, output)
    finally:
        if stage.exists():
            shutil.rmtree(stage)


def box_ok(box, size):
    return (isinstance(box, list) and len(box) == 4
            and all(type(n) is int for n in box)
            and 0 <= box[0] < box[2] <= size[0]
            and 0 <= box[1] < box[3] <= size[1])


def build(root, proposal_path, transcription_path):
    root = Path(root).resolve()
    proposal_path, transcription_path = Path(proposal_path).resolve(), Path(transcription_path).resolve()
    evidence, transcription = load(proposal_path), load(transcription_path)
    require(evidence["schema"] == "fused-cut-review-v1", "unsupported proposal schema")
    require(evidence["sourceSha256"] == file_hash(transcription_path), "stale transcription hash")
    require(evidence["candidates"] == len(evidence["rows"]), "candidate count mismatch")
    sources = {}

    def bind(path):
        path = Path(path).resolve()
        require(path.is_file(), f"missing source: {path}")
        value = {"path": str(path), "sha256": file_hash(path)}
        sources[str(path)] = value
        return value

    bind(proposal_path)
    bind(transcription_path)
    pages = {}
    for witness in transcription["witnesses"]:
        original = root / witness["source_file"]
        require(bind(original)["sha256"] == witness["source_sha256"], "stale original transcription")
        for page in witness["pages"]:
            pages[(witness["witness"], page["folio_key"])] = [
                dict(line, column=column["column"])
                for column in page["columns"] for line in column["lines"]]
    proposals = []
    seen = set()
    assets = {}
    for row in evidence["rows"]:
        match = re.fullmatch(r"f?0*(\d+)[rv](?: Suppl)?", row["page"])
        require(match and int(match[1]) % 20 < 14 and row["split"] == "train",
                "nontrain or unknown physical leaf")
        require(row["reason"] == "split", "not a fused split candidate")
        key = (row["witness"], row["page"], row["ocrLineIndex"])
        require(key not in seen, "duplicate/conflicting proposal")
        seen.add(key)
        scan = bind(row["image"] if Path(row["image"]).is_absolute() else root / row["image"])
        require(inside(scan["path"], root / "images"), "scan outside input image directory")
        sheet = bind(root / row["sheetPath"])
        require(sheet["sha256"] == row["sheetSha256"], "stale contact sheet")
        with Image.open(scan["path"]) as image:
            size = list(image.size)
            image.verify()
        require(box_ok(row["bbox"], size), "out-of-frame fused box")
        index = row["refLineIndex"]
        require(type(index) is int and index >= 0, "bad reference index")
        references = pages[(row["witness"], row["page"])][index:index + 2]
        require(len(references) == 2 and len(row["refRows"]) == 2, "missing reference rows")
        require(all(a["raw"] == b["raw"] and a["column"] == b["column"]
                    for a, b in zip(references, row["refRows"])), "source reference mismatch")
        cuts = []
        x0, y0, x1, y1 = row["bbox"]
        for cut in row["cutResults"]:
            y = cut["cutY"]
            require(type(y) is int and y0 < y < y1
                    and cut["offset"] == y - y0
                    and cut["offset"] in row["proposedCuts"]
                    and cut["topBox"] == [x0, y0, x1, y]
                    and cut["bottomBox"] == [x0, y, x1, y1]
                    and box_ok(cut["topBox"], size) and box_ok(cut["bottomBox"], size),
                    "out-of-frame or untested cut geometry")
            require(y not in [c["cutY"] for c in cuts], "duplicate tested cut")
            require(any(entry[2:] == [cut["topBox"], cut["bottomBox"], cut["offset"]]
                        for entry in row["cutBoxes"]), "cut geometry not tested")
            cuts.append({k: cut[k] for k in ("cutY", "topBox", "bottomBox")})
        require(cuts, "no tested cuts")
        for source in (scan, sheet):
            extension = Path(source["path"]).suffix.lower()
            source["asset"] = f"assets/{source['sha256']}{extension}"
            assets[source["asset"]] = source
        proposal = dict(witness=row["witness"], page=row["page"], split="train",
                        ocrLineIndex=row["ocrLineIndex"], refLineIndex=index,
                        bbox=row["bbox"], size=size, scan=dict(scan), sheet=dict(sheet),
                        sourceRows=references, cuts=cuts,
                        suggestedLabels=[r.get("visible_training", r["training"]) for r in references],
                        status="proposal-not-approved")
        proposal["proposalId"] = "fc-" + digest(proposal)
        proposals.append(proposal)
    return dict(schema=SCHEMA, root=str(root), proposalPath=str(proposal_path),
                transcriptionPath=str(transcription_path),
                sources=sorted(sources.values(), key=lambda s: s["path"]),
                proposals=proposals), assets


def prepare(root, output, proposals=None, transcriptions=None):
    root = Path(root).resolve()
    body, assets = build(root, proposals or root / "results/v6/fused-cut-review.json",
                         transcriptions or root / "sources/transcriptions-v2.json")
    output = destination(output, root, [s["path"] for s in body["sources"]] +
                         [Path(p["sheet"]["path"]).parent for p in body["proposals"]])
    body["bundleId"] = digest(body)

    def writer(stage):
        (stage / "assets").mkdir()
        for name, source in assets.items():
            shutil.copyfile(source["path"], stage / name)
            require(file_hash(stage / name) == source["sha256"], "source changed during copy")
        write_json(stage / "bundle.json", body)
        template = Path(__file__).with_suffix(".html").read_text(encoding="utf-8")
        data = json.dumps(body, ensure_ascii=False).replace("<", "\\u003c")
        (stage / "review.html").write_text(template.replace("__BUNDLE__", data), encoding="utf-8")
        verify(stage)
    atomic_directory(output, writer)
    return {"proposals": len(body["proposals"]), "assets": len(assets),
            "testedCuts": sum(len(p["cuts"]) for p in body["proposals"]),
            "approvals": 0, "bundleId": body["bundleId"]}


def verify(bundle, receipt=None):
    bundle = Path(bundle).resolve()
    body = load(bundle / "bundle.json")
    bundle_id = body.pop("bundleId")
    require(digest(body) == bundle_id, "bundle digest mismatch")
    fresh, _ = build(body["root"], body["proposalPath"], body["transcriptionPath"])
    require(body == fresh, "stale source or modified bundle")
    for proposal in body["proposals"]:
        for kind in ("scan", "sheet"):
            source = proposal[kind]
            require(file_hash(bundle / source["asset"]) == source["sha256"], "stale bundle asset")
    body["bundleId"] = bundle_id
    if receipt is None:
        return body, []
    receipt = load(receipt)
    require(receipt["schema"] == SCHEMA and receipt["bundleId"] == bundle_id, "stale receipt")
    require(isinstance(receipt.get("reviewer"), str) and receipt["reviewer"].strip(), "missing human reviewer")
    require(isinstance(receipt.get("decisions"), list), "missing decisions")
    proposals = {p["proposalId"]: p for p in body["proposals"]}
    seen, approved = set(), []
    for decision in receipt["decisions"]:
        pid = decision["proposalId"]
        require(pid in proposals and pid not in seen, "unknown or duplicate/conflicting decision")
        seen.add(pid)
        require(decision["decision"] in ("approve", "reject", "defer"), "invalid decision")
        if decision["decision"] != "approve":
            require(not any(k in decision for k in ("cutY", "splitY", "cropPadding", "topLabel", "bottomLabel")),
                    "nonapproval contains training selection")
            continue
        require(decision.get("scanVerified") is True
                and decision.get("topLabelVerified") is True
                and decision.get("bottomLabelVerified") is True, "unverified human approval")
        if "splitY" in decision:
            endpoints = decision["splitY"]
            x0, y0, x1, y1 = proposals[pid]["bbox"]
            require("cutY" not in decision and x1 - x0 >= 2
                    and isinstance(endpoints, list) and len(endpoints) in (2, 3)
                    and x1 - x0 >= len(endpoints)
                    and all(type(y) is int and y0 < y < y1 for y in endpoints),
                    "invalid manual split endpoints")
            if "cropPadding" in decision:
                padding = decision["cropPadding"]
                require(isinstance(padding, list) and len(padding) == 2
                        and all(type(n) is int and n > 0 for n in padding)
                        and padding[0] <= min(endpoints)
                        and padding[1] <= proposals[pid]["size"][1] - max(endpoints),
                        "tilted crop extends outside the source image")
        else:
            require("cropPadding" not in decision and type(decision.get("cutY")) is int
                    and any(c["cutY"] == decision["cutY"] for c in proposals[pid]["cuts"]),
                    "untested cut geometry")
        for key in ("topLabel", "bottomLabel"):
            value = decision.get(key)
            require(isinstance(value, str) and value.strip()
                    and not any(unicodedata.category(c) == "Cc" for c in value)
                    and not any(c in value for c in "\u2028\u2029"),
                    "empty or multiline/control-containing training label")
        approved.append((proposals[pid], decision))
    return body, approved


def split_row(points, column, span):
    """Interpolate over the left, middle and right source pixel columns."""
    start, end = points[0], points[-1]
    if len(points) == 3:
        middle = span // 2
        if column <= middle:
            end, span = points[1], middle
        else:
            start, column, span = points[1], column - middle, span - middle
    return (start * (span - column) + end * column + span // 2) // span


def split_crop(scan, box, endpoints, half, padding=None):
    """Straighten a sloped crop by shifting source columns by whole pixels."""
    left, top, right, bottom = box
    width = right - left
    upper = half == "top"
    height = max(endpoints) - top if upper else bottom - min(endpoints)
    if padding is not None:
        height = padding[0 if upper else 1]
    image = Image.new("RGB", (width, height), "white")
    denominator = width - 1
    for column in range(width):
        y = split_row(endpoints, column, denominator)
        source_top, source_bottom = (top, y) if upper else (y, bottom)
        if padding is not None:
            source_top, source_bottom = (y - height, y) if upper else (y, y + height)
        x = left + column
        destination_y = height - (source_bottom - source_top) if upper else 0
        image.paste(scan.crop((x, source_top, x + 1, source_bottom)), (column, destination_y))
    return image


def export(bundle, receipt, output):
    # Bind the bytes before validation, so a concurrently replaced receipt
    # cannot supply provenance for crops made from the previous decisions.
    receipt_bytes = Path(receipt).read_bytes()
    receipt_hash = hashlib.sha256(receipt_bytes).hexdigest()
    body, approved = verify(bundle, receipt)
    require(file_hash(receipt) == receipt_hash, "receipt changed during validation")
    require(approved, "no verified human approvals to export")
    root = Path(body["root"])
    output = destination(output, root, [bundle, receipt] + [s["path"] for s in body["sources"]] +
                         [Path(p["sheet"]["path"]).parent for p in body["proposals"]])
    def writer(stage):
        pairs = []
        for proposal, decision in approved:
            endpoints = decision.get("splitY")
            if endpoints is None:
                cut = next(c for c in proposal["cuts"] if c["cutY"] == decision["cutY"])
            with Image.open(proposal["scan"]["path"]) as scan:
                for half in ("top", "bottom"):
                    name = proposal["proposalId"] + "-" + half
                    image_path, label_path = stage / (name + ".png"), stage / (name + ".gt.txt")
                    if endpoints is None:
                        bbox = cut[half + "Box"]
                        geometry = {"cutY": cut["cutY"]}
                        crop = scan.crop(tuple(bbox))
                    else:
                        left, top, right, bottom = proposal["bbox"]
                        bbox = [left, top, right, max(endpoints)] if half == "top" else [left, min(endpoints), right, bottom]
                        geometry = {"splitY": endpoints, "sourceBox": proposal["bbox"]}
                        padding = decision.get("cropPadding")
                        if padding is not None:
                            bbox = ([left, min(endpoints)-padding[0], right, max(endpoints)]
                                    if half == "top"
                                    else [left, min(endpoints), right, max(endpoints)+padding[1]])
                            geometry["cropPadding"] = padding
                        crop = split_crop(scan, proposal["bbox"], endpoints, half, padding)
                    crop.save(image_path, format="PNG")
                    label = decision[half + "Label"]
                    label_path.write_text(label + "\n", encoding="utf-8")
                    pairs.append(dict(proposalId=proposal["proposalId"], half=half,
                                      witness=proposal["witness"], page=proposal["page"], split="train",
                                      sourceScan=proposal["scan"], sourceRows=proposal["sourceRows"],
                                      bbox=bbox, **geometry, label=label,
                                      labelChanged=label != proposal["suggestedLabels"][0 if half == "top" else 1],
                                      image=image_path.name, imageSha256=file_hash(image_path),
                                      text=label_path.name, textSha256=file_hash(label_path)))
        # Recheck all sources and decisions after writing; never publish partial/stale results.
        verify(bundle, receipt)
        require(file_hash(receipt) == receipt_hash, "receipt changed during export")
        (stage / "receipt.json").write_bytes(receipt_bytes)
        preprocessing = "source pixels; integer half-open crop; no resize or deskew"
        if any("splitY" in decision for _, decision in approved):
            preprocessing = ("source pixels; manual splits use integer column shifts "
                             "with white padding; no resampling")
        write_json(stage / "manifest.json", dict(schema=SCHEMA, bundleId=body["bundleId"],
                   receiptSha256=receipt_hash, sources=body["sources"], pairs=pairs,
                   preprocessing=preprocessing))
    atomic_directory(output, writer)
    return {"approvedProposals": len(approved), "pairs": 2 * len(approved)}


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    prep = sub.add_parser("prepare")
    prep.add_argument("--root", type=Path, default=ROOT)
    prep.add_argument("--proposals", type=Path)
    prep.add_argument("--transcriptions", type=Path)
    prep.add_argument("--out", type=Path, required=True)
    for command in ("verify", "export"):
        child = sub.add_parser(command)
        child.add_argument("--bundle", type=Path, required=True)
        child.add_argument("--receipt", type=Path, required=command == "export")
        if command == "export":
            child.add_argument("--out", type=Path, required=True)
    args = parser.parse_args(argv)
    try:
        if args.command == "prepare":
            result = prepare(args.root, args.out, args.proposals, args.transcriptions)
        elif args.command == "verify":
            body, approvals = verify(args.bundle, args.receipt)
            result = dict(proposals=len(body["proposals"]), approvals=len(approvals),
                          testedCuts=sum(len(p["cuts"]) for p in body["proposals"]),
                          bundleId=body["bundleId"])
        else:
            result = export(args.bundle, args.receipt, args.out)
        print(json.dumps(result, ensure_ascii=False))
    except (ValueError, OSError, KeyError, TypeError) as error:
        parser.exit(1, f"error: {error}\n")


if __name__ == "__main__":
    main()
