#!/usr/bin/env python3
"""Prepare an offline blinded candidate-pair audit; validate human exports.

Only reviewer/ is shareable. Everything alongside it is private provenance.
This tool never approves or exports training pairs.
"""
from __future__ import annotations

import argparse
from collections import Counter
import hashlib
import io
import json
import math
import os
from pathlib import Path
import re
import shutil
import tempfile

from PIL import Image
from transcriptions import clean_training_label

ROOT = Path(__file__).resolve().parents[1]
WITNESSES = ("bezae", "bnf_grec17", "trinity_o424")
BUILD_SCHEMA = "leviathan-blinded-pairs-v1"
EXPORT_SCHEMA = "leviathan-blinded-judgments-v1"


def canonical(value):
    return json.dumps(value, ensure_ascii=False, sort_keys=True,
                      separators=(",", ":"), allow_nan=False).encode("utf-8")


def digest(value):
    return hashlib.sha256(canonical(value)).hexdigest()


def file_hash(path):
    h = hashlib.sha256()
    with Path(path).open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            h.update(block)
    return h.hexdigest()


def read_json(path):
    def unique(pairs):
        out = {}
        for key, value in pairs:
            if key in out:
                raise ValueError(f"duplicate JSON key: {key}")
            out[key] = value
        return out
    return json.loads(Path(path).read_text(encoding="utf-8"),
                      object_pairs_hook=unique,
                      parse_constant=lambda v: (_ for _ in ()).throw(
                          ValueError(f"invalid JSON number: {v}")))


def atomic_json(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    fd, name = tempfile.mkstemp(prefix=f".{path.name}.", dir=path.parent)
    try:
        with os.fdopen(fd, "wb") as stream:
            stream.write(canonical(value) + b"\n")
            stream.flush()
            os.fsync(stream.fileno())
        os.replace(name, path)
    finally:
        if os.path.exists(name):
            os.unlink(name)


def bind_file(path):
    path = Path(path).resolve(strict=True)
    return {"path": str(path), "sha256": file_hash(path)}


def verify_bindings(bindings):
    for item in bindings:
        path = Path(item["path"])
        if not path.is_file() or file_hash(path) != item["sha256"]:
            raise ValueError(f"stale or missing source: {path}")


def safe_destination(path, protected, reviewer=None):
    destination = Path(path).resolve()
    if destination in {Path(p).resolve() for p in protected}:
        raise ValueError("output would overwrite a source or provenance file")
    if reviewer is not None and destination.is_relative_to(Path(reviewer).resolve()):
        raise ValueError("private output must stay outside the reviewer directory")


def training_leaf(page):
    match = re.fullmatch(r"f?0*(\d+)[rv](?: Suppl)?", page)
    if not match:
        raise ValueError(f"unrecognized physical leaf: {page}")
    return int(match[1]) % 20 < 14


def valid_bbox(box, width, height):
    return (isinstance(box, list) and len(box) == 4
            and all(type(v) in (int, float) and math.isfinite(v) for v in box)
            and 0 <= box[0] < box[2] <= width
            and 0 <= box[1] < box[3] <= height)


def build(root=ROOT, output=None, seed=20261220, count=100, ambiguous=5,
          receipt=None):
    """Build atomically into a new directory; shortages are explicit, not filled."""
    root = Path(root).resolve()
    output = Path(output or root / "work/blinded-review-v7").resolve()
    if output.exists():
        raise ValueError(f"output already exists; preserve it: {output}")
    if count < 1 or ambiguous < 0:
        raise ValueError("count must be positive and ambiguous nonnegative")
    paths = [root / "work/dataset-v6/rebuilt/dataset.json",
             root / "work/dataset-v6/rebuilt/rejected.json",
             root / "images/manifest.json",
             root / "sources/transcription-exceptions-v1.json",
             root / "sources/transcriptions-v2.json",
             Path(__file__).resolve(),
             Path(__file__).with_suffix(".html").resolve(),
             Path(__file__).with_name("transcriptions.py").resolve()]
    if receipt is not None:
        safe_destination(receipt, paths + [output / "private-key.json",
                                          output / "preparation.json"],
                         output / "reviewer")
    bindings = [bind_file(p) for p in paths]
    dataset, rejected, manifest, exceptions, _ = [read_json(p) for p in paths[:5]]
    if dataset.get("schema") != "leviathan-training-dataset-v2":
        raise ValueError("unsupported dataset schema")
    if exceptions.get("schema") != "leviathan-training-transcription-exceptions-v1":
        raise ValueError("unsupported exceptions schema")
    if exceptions.get("source", {}).get("sha256") != bindings[4]["sha256"]:
        raise ValueError("stale transcription exception binding")
    # Bind the original supplied transcriptions when listed in the exception file.
    for exception in exceptions.get("exceptions", []):
        for source in exception.get("sourceFiles", []):
            source_path = (root / source["path"]).resolve(strict=True)
            binding = bind_file(source_path)
            if binding["sha256"] != source["sha256"]:
                raise ValueError("stale original transcription")
            bindings.append(binding)
    excluded = {(x["witness"], x["page"]["canvasLabel"])
                for x in exceptions.get("exceptions", [])
                if x.get("action", {}).get("excludeFromPositivePairs")}
    image_index = {}
    for image in manifest["images"]:
        key = image["witness"], image["canvasLabel"]
        if key in image_index:
            raise ValueError("duplicate image manifest page")
        image_index[key] = image
    pages = {}
    for page in dataset["pages"]:
        key = page["witness"], page["page"]
        if key in pages:
            raise ValueError("duplicate dataset page")
        pages[key] = page
    images = {}

    def image_for(key, record):
        if key not in image_index or key not in pages:
            raise ValueError(f"missing page/image provenance: {key}")
        meta = image_index[key]
        expected_path = (root / "images" / key[0] / f"{key[1]}.jpg").resolve()
        # Never substitute an unrelated record/page image.
        for name in (record.get("image"), pages[key].get("image")):
            if name and Path(name).resolve() != expected_path:
                raise ValueError("record image path does not match manifest page")
        if key not in images:
            raw = expected_path.read_bytes()
            image_hash = hashlib.sha256(raw).hexdigest()
            if image_hash != meta["sha256"]:
                raise ValueError(f"stale image: {expected_path}")
            with Image.open(io.BytesIO(raw)) as im:
                im.load()
                dimensions = im.size
            if dimensions != (meta["width"], meta["height"]):
                raise ValueError("image dimensions disagree with manifest")
            images[key] = (expected_path, dimensions, image_hash)
        return images[key]

    stats = {w: {"accepted": Counter(), "rejected": Counter()} for w in WITNESSES}
    pools = {w: {"accepted": [], "rejected": []} for w in WITNESSES}
    for source_class, records in (("accepted", dataset["records"]),
                                  ("rejected", rejected)):
        if not isinstance(records, list):
            raise ValueError("expected record list")
        identities = set()
        for position, record in enumerate(records):
            witness, page = record["witness"], record["page"]
            if witness not in pools:
                raise ValueError(f"unknown witness: {witness}")
            counter = stats[witness][source_class]
            counter["sourceRecords"] += 1
            if record.get("split") != "train":
                counter["outsideTraining"] += 1
                continue
            if not training_leaf(page):
                raise ValueError("record claims training split on a held-out leaf")
            if (witness, page) in excluded:
                counter["sourceException"] += 1
                continue
            if source_class == "accepted" and (
                    record.get("capacityOk") is not True
                    or not isinstance(record.get("trainingLabel"), str)
                    or not record["trainingLabel"].strip()):
                counter["notTrainable"] += 1
                continue
            text = record.get("trainingLabel")
            if text is None:
                text = clean_training_label(record.get("rawReference") or "")
            if not isinstance(text, str):
                raise ValueError("proposed text must be a string")
            text = text.strip()
            unlocated = record.get("bbox") is None
            no_proposal = not text
            if unlocated:
                counter["unlocated"] += 1
            if no_proposal:
                counter["noProposal"] += 1
            if unlocated or no_proposal:
                counter["unlocatedOrNoProposal"] += 1
                continue
            key = witness, page
            if pages.get(key, {}).get("split") != "train":
                raise ValueError("record/page split disagreement")
            image_path, (width, height), image_hash = image_for(key, record)
            if not valid_bbox(record["bbox"], width, height):
                counter["invalidBbox"] += 1
                continue
            identity = (witness, page, tuple(record["bbox"]), text)
            if identity in identities:
                raise ValueError("duplicate source candidate pair")
            identities.add(identity)
            counter["eligible"] += 1
            token = digest([seed, source_class, position, record])
            pools[witness][source_class].append({
                "id": token[:24], "rank": token, "witness": witness,
                "page": page, "sourceClass": source_class, "position": position,
                "originalId": record.get("id"),
                "recordSha256": digest(record), "bbox": record["bbox"],
                "visibleText": text, "imagePath": str(image_path),
                "imageSha256": image_hash,
                "ambiguous": record.get("reason") == "suspicious"})
    selected = []
    summary = {}
    for witness in WITNESSES:
        summary[witness] = {}
        for source_class in ("accepted", "rejected"):
            pool = sorted(pools[witness][source_class], key=lambda x: x["rank"])
            chosen = pool[:count]
            for item in chosen:
                selected.append({**item, "stratum": source_class})
            summary[witness][source_class] = {
                **dict(stats[witness][source_class]),
                "requested": count, "sampled": len(chosen),
                "shortfall": max(0, count - len(chosen))}
        chosen_ids = {x["id"] for x in selected}
        extra = sorted((x for x in pools[witness]["rejected"]
                        if x["ambiguous"] and x["id"] not in chosen_ids),
                       key=lambda x: x["rank"])[:ambiguous]
        selected.extend({**x, "stratum": "ambiguous"} for x in extra)
        summary[witness]["ambiguous"] = {
            "definition": "suspicious neighboring-row match, disjoint from main samples",
            "requested": ambiguous, "sampled": len(extra),
            "shortfall": ambiguous - len(extra)}
    # Independent deterministic ordering, not a concatenation of source classes.
    selected.sort(key=lambda x: digest([seed, "presentation", x["id"]]))
    if len({x["id"] for x in selected}) != len(selected):
        raise ValueError("opaque ID collision")
    bindings.extend({"path": str(path), "sha256": sha}
                    for path, _, sha in images.values())
    bindings = sorted({b["path"]: b for b in bindings}.values(),
                      key=lambda x: x["path"])
    if receipt is not None:
        safe_destination(receipt, [b["path"] for b in bindings],
                         output / "reviewer")
    output.parent.mkdir(parents=True, exist_ok=True)
    stage = Path(tempfile.mkdtemp(prefix=f".{output.name}.", dir=output.parent))
    try:
        reviewer = stage / "reviewer"
        (reviewer / "assets").mkdir(parents=True)
        public_items, private_items = [], []
        for item in selected:
            x0, y0, x1, y1 = item["bbox"]
            # Same context recipe for every case. Do not deskew or erase ink.
            with Image.open(item["imagePath"]) as source:
                margin_y = max(80, math.ceil((y1 - y0) * 2))
                region = [max(0, math.floor(x0) - 70),
                          max(0, math.floor(y0) - margin_y),
                          min(source.width, math.ceil(x1) + 70),
                          min(source.height, math.ceil(y1) + margin_y)]
                crop = source.crop(region).convert("RGB")
                # No source EXIF/comments/profiles or filename-bearing metadata.
                crop.info.clear()
                name = f"assets/{item['id']}.png"
                crop.save(reviewer / name, format="PNG")
            public = {
                "id": item["id"], "image": name,
                "bbox": [x0 - region[0], y0 - region[1],
                         x1 - region[0], y1 - region[1]],
                "visibleText": item["visibleText"]}
            public["pairHash"] = digest(public)
            public_items.append(public)
            private_items.append({**item, "contextRegion": region,
                                  "cropSha256": file_hash(reviewer / name),
                                  "pairHash": public["pairHash"]})
        binding = {"seed": seed, "requestedPerClass": count,
                   "sources": bindings, "selection": summary,
                   "items": private_items}
        build_id = digest(binding)
        payload = {"schema": BUILD_SCHEMA, "buildId": build_id,
                   "items": public_items}
        # Escape HTML-sensitive characters even though this is an external script.
        js_json = canonical(payload).decode("utf-8")
        for char in ("<", ">", "&", "\u2028", "\u2029"):
            js_json = js_json.replace(char, f"\\u{ord(char):04x}")
        (reviewer / "bundle.js").write_text(
            f"window.PAIR_REVIEW = {js_json};\n", encoding="utf-8")
        shutil.copyfile(paths[6], reviewer / "index.html")
        artifacts = [{"path": str(p.relative_to(stage)), "sha256": file_hash(p)}
                     for p in sorted(reviewer.rglob("*")) if p.is_file()]
        key = {"schema": BUILD_SCHEMA, "buildId": build_id,
               "binding": binding, "artifacts": artifacts}
        atomic_json(stage / "private-key.json", key)
        preparation = {
            "schema": "leviathan-blinded-pair-preparation-v1",
            "buildId": build_id, "humanReview": "pending",
            "reviewerDirectory": str(output / "reviewer"),
            "privateKey": str(output / "private-key.json"),
            "selection": summary, "reviewerItems": len(selected),
            "requestedMainPairs": len(WITNESSES) * 2 * count,
            "mainPairs": sum(x["stratum"] != "ambiguous" for x in selected),
            "completeRequestedMainSample": all(
                summary[w][c]["shortfall"] == 0 for w in WITNESSES
                for c in ("accepted", "rejected")),
            "sourceHashes": bindings,
            "reviewerArtifacts": artifacts,
            "privateKeySha256": file_hash(stage / "private-key.json"),
            "trainingPairsExported": 0}
        atomic_json(stage / "preparation.json", preparation)
        verify_bindings(bindings)
        # Rename only once every asset and provenance check has succeeded.
        if output.exists():
            raise ValueError("output appeared during build")
        stage.rename(output)
    finally:
        if stage.exists():
            shutil.rmtree(stage)
    if receipt is not None:
        atomic_json(receipt, preparation)
    return preparation


def validate_package(key_path):
    key_path = Path(key_path).resolve(strict=True)
    key = read_json(key_path)
    if (key.get("schema") != BUILD_SCHEMA
            or digest(key["binding"]) != key.get("buildId")):
        raise ValueError("invalid private key binding")
    verify_bindings(key["binding"]["sources"])
    base = key_path.parent
    expected = set()
    for artifact in key["artifacts"]:
        relative = Path(artifact["path"])
        path = (base / relative).resolve()
        if (relative.is_absolute() or ".." in relative.parts
                or not path.is_relative_to(base / "reviewer")
                or path in expected):
            raise ValueError("invalid reviewer artifact path")
        expected.add(path)
        if not path.is_file() or file_hash(path) != artifact["sha256"]:
            raise ValueError(f"stale reviewer artifact: {path}")
    actual = {p.resolve() for p in (base / "reviewer").rglob("*") if p.is_file()}
    if expected != actual:
        raise ValueError("unexpected or missing reviewer files")
    items = key["binding"]["items"]
    if len({x["id"] for x in items}) != len(items):
        raise ValueError("duplicate key IDs")
    return key


def report(key_path, exports, output=None):
    key = validate_package(key_path)
    if output is not None:
        safe_destination(output, [key_path, Path(key_path).parent / "preparation.json",
                                  *[b["path"] for b in key["binding"]["sources"]],
                                  *exports],
                         Path(key_path).parent / "reviewer")
    items = {x["id"]: x for x in key["binding"]["items"]}
    judgments = {}
    export_hashes = []
    for export in exports:
        # Bind before parsing, then recheck before publication. Otherwise a
        # replacement between reading and hashing could misattribute judgments.
        export_hashes.append(bind_file(export))
        document = read_json(export)
        if (document.get("schema") != EXPORT_SCHEMA
                or document.get("buildId") != key["buildId"]
                or not isinstance(document.get("judgments"), list)):
            raise ValueError("wrong or malformed judgment export")
        for judgment in document["judgments"]:
            if not isinstance(judgment, dict) or set(judgment) != {
                    "id", "pairHash", "judgment", "notes"}:
                raise ValueError("malformed judgment")
            token = judgment["id"]
            if not isinstance(token, str) or token not in items:
                raise ValueError("unknown pair ID")
            if token in judgments:
                raise ValueError("duplicate judgment; submit one final export per case")
            if judgment["pairHash"] != items[token]["pairHash"]:
                raise ValueError("wrong or stale pair binding")
            if (judgment["judgment"] not in ("correct", "incorrect", "uncertain")
                    or not isinstance(judgment["notes"], str)):
                raise ValueError("invalid human judgment")
            judgments[token] = judgment
    witnesses = {}
    for witness in WITNESSES:
        witness_report = {}
        for stratum in ("accepted", "rejected", "ambiguous"):
            cases = [x for x in items.values()
                     if x["witness"] == witness and x["stratum"] == stratum]
            counts = Counter(judgments[x["id"]]["judgment"]
                             for x in cases if x["id"] in judgments)
            row = {"sampled": len(cases), "judged": sum(counts.values()),
                   "pending": len(cases) - sum(counts.values()),
                   **{choice: counts[choice]
                      for choice in ("correct", "incorrect", "uncertain")}}
            if stratum == "accepted":
                row["correctOutOf100"] = counts["correct"]
                row["precisionGate"] = (
                    "pending" if len(cases) != 100 or row["judged"] != 100
                    else "met" if counts["correct"] >= 98 else "not-met")
            if stratum == "rejected":
                row["potentiallyRecoverable"] = counts["correct"]
                row["interpretation"] = (
                    "Human-judged exact visible candidate pairs only; not approval "
                    "for training and not recovery of unlocated rows.")
            witness_report[stratum] = row
        witnesses[witness] = witness_report
    result = {
        "schema": "leviathan-blinded-pair-report-v1",
        "buildId": key["buildId"],
        "humanReview": "complete" if len(judgments) == len(items) else "pending",
        "witnesses": witnesses, "selection": key["binding"]["selection"],
        "judgmentExports": export_hashes, "trainingPairsExported": 0,
        "coverageLimitation": "This is a candidate-pair audit, not an estimate of "
        "missing-row recovery or damaged-text coverage. Unlocated/no-proposal "
        "records are separately counted in selection."}
    # Check again immediately before publishing a result.
    validate_package(key_path)
    verify_bindings(export_hashes)
    if output is not None:
        atomic_json(output, result)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    prepare = commands.add_parser("build")
    prepare.add_argument("--root", type=Path, default=ROOT)
    prepare.add_argument("--output", type=Path)
    prepare.add_argument("--seed", type=int, default=20261220)
    prepare.add_argument("--count", type=int, default=100)
    prepare.add_argument("--ambiguous", type=int, default=5)
    prepare.add_argument("--receipt", type=Path)
    summarize = commands.add_parser("report")
    summarize.add_argument("--key", type=Path, required=True)
    summarize.add_argument("--judgments", type=Path, nargs="+", required=True)
    summarize.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    try:
        if args.command == "build":
            result = build(args.root, args.output, args.seed, args.count,
                           args.ambiguous, args.receipt)
        else:
            result = report(args.key, args.judgments, args.output)
        print(json.dumps(result, ensure_ascii=False, indent=2))
    except (ValueError, OSError, KeyError, TypeError) as error:
        parser.exit(1, f"error: {error}\n")


if __name__ == "__main__":
    main()
