#!/usr/bin/env python3
"""Build source-bound, timed OCR review queues without reading transcriptions.

Priority and random arms use disjoint physical leaves, allocated within witness.
Gap boxes are geometry-only proposals, never asserted to contain missing text.
This intervention queue is deliberately independent of the blinded pair audit.
"""
from __future__ import annotations

import argparse
from collections import Counter, defaultdict, deque
import hashlib
import json
import math
import os
from pathlib import Path
import re
import shutil
import statistics
import sys
import tempfile
from urllib.parse import quote
import xml.etree.ElementTree as ET

SCHEMA = "lt-review-bundle-v1"
SESSION_SCHEMA = "lt-review-session-v1"
GAP_RATIO = 1.75
TEMPLATE = Path(__file__).with_suffix(".html")


def canonical(value: object) -> bytes:
    return json.dumps(value, sort_keys=True, ensure_ascii=False, separators=(",", ":"),
                      allow_nan=False).encode("utf-8")


def digest(value: object) -> str:
    return hashlib.sha256(canonical(value)).hexdigest()


def file_hash(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def read_json(path: Path) -> dict:
    def unique(pairs):
        result = {}
        for key, value in pairs:
            if key in result:
                raise ValueError(f"{path}: duplicate JSON key {key!r}")
            result[key] = value
        return result

    result = json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=unique,
                        parse_constant=lambda v: (_ for _ in ()).throw(ValueError(f"invalid number {v}")))
    if not isinstance(result, dict):
        raise ValueError(f"{path}: expected a JSON object")
    return result


def write_json(path: Path, value: object) -> None:
    """Atomic replacement: interrupted writes do not leave a partial receipt."""
    path.parent.mkdir(parents=True, exist_ok=True)
    fd, temporary = tempfile.mkstemp(prefix=path.name + ".", suffix=".tmp", dir=path.parent)
    try:
        with os.fdopen(fd, "w", encoding="utf-8") as stream:
            stream.write(json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False) + "\n")
        os.replace(temporary, path)
    finally:
        Path(temporary).unlink(missing_ok=True)


def leaf_and_split(page: str) -> tuple[int, str]:
    match = re.fullmatch(r"f?0*(\d+)[rv](?: Suppl)?", page)
    if not match:
        raise ValueError(f"cannot determine physical leaf from canvas label {page!r}")
    leaf = int(match[1])
    residue = leaf % 20
    return leaf, "train" if residue < 14 else "validation" if residue < 17 else "test"


def box(value: object, width: int, height: int) -> list[int]:
    if not isinstance(value, list) or len(value) != 4 or any(type(v) is not int for v in value):
        raise ValueError(f"invalid integer xyxy box: {value!r}")
    left, top, right, bottom = value
    if not (0 <= left < right <= width and 0 <= top < bottom <= height):
        raise ValueError(f"out-of-frame or empty box {value!r} for {width}x{height}")
    return value[:]


def line_confidence(line: dict) -> tuple[float | None, int]:
    value, count = line.get("confidence"), line.get("confidenceCount", 0)
    if type(count) is not int or count < 0:
        raise ValueError("confidenceCount must be a nonnegative integer")
    if value is None:
        if count:
            raise ValueError("unknown confidence must have confidenceCount=0")
        return None, 0
    if type(value) not in (int, float) or not math.isfinite(value) or not 0 <= value <= 1 or count < 1:
        raise ValueError("known confidence requires a finite [0,1] mean and positive count")
    return float(value), count


def region_groups(layout: Path, lines: list[dict], width: int, height: int) -> list[list[int]]:
    """Use PAGE regions only when their order and boxes bind to this OCR file."""
    root = ET.parse(layout).getroot()
    page = root.find(".//{*}Page")
    if page is None or (int(page.get("imageWidth", "0")), int(page.get("imageHeight", "0"))) != (width, height):
        raise ValueError(f"{layout}: PAGE image dimensions do not match the scan")
    groups, index = [], 0
    for region in page.findall(".//{*}TextRegion"):
        group = []
        for row in region.findall("./{*}TextLine"):
            coords = row.find("./{*}Coords")
            if coords is None:
                raise ValueError(f"{layout}: line without coordinates")
            points = [tuple(map(int, p.split(","))) for p in coords.get("points", "").split()]
            if not points or any(len(p) != 2 for p in points):
                raise ValueError(f"{layout}: invalid PAGE polygon")
            bbox = [min(p[0] for p in points), min(p[1] for p in points),
                    max(p[0] for p in points), max(p[1] for p in points)]
            if index >= len(lines) or bbox != lines[index]["bbox"]:
                raise ValueError(f"{layout}: PAGE/OCR geometry or reading order mismatch at line {index}")
            group.append(index)
            index += 1
        if group:
            groups.append(group)
    if index != len(lines):
        raise ValueError(f"{layout}: PAGE/OCR line counts do not match")
    return groups


def gap_proposals(lines: list[dict], groups: list[list[int]]) -> list[dict]:
    """Find unusually large interior gaps, never bridging columns or page edges."""
    proposals = []
    for group in groups:
        if len(group) < 4:
            continue
        ordered = sorted(group, key=lambda i: (sum(lines[i]["bbox"][1::2]), i))
        centers = [(lines[i]["bbox"][1] + lines[i]["bbox"][3]) / 2 for i in ordered]
        pitches = [b - a for a, b in zip(centers, centers[1:]) if b > a]
        if not pitches:
            continue
        pitch = statistics.median(pitches)
        for before, after, start, end in zip(ordered, ordered[1:], centers, centers[1:]):
            upper, lower = lines[before]["bbox"], lines[after]["bbox"]
            left, right = max(upper[0], lower[0]), min(upper[2], lower[2])
            # Common horizontal support avoids treating a column transition as a row gap.
            if (end - start > GAP_RATIO * pitch and upper[3] < lower[1]
                    and right - left >= .5 * min(upper[2] - upper[0], lower[2] - lower[0])):
                proposals.append(dict(bbox=[left, upper[3], right, lower[1]],
                                      before=before, after=after,
                                      gapRatio=round((end - start) / pitch, 6)))
    return proposals


def page_tasks(page: dict, lines: list[dict], groups: list[list[int]]) -> list[dict]:
    width, height = page["width"], page["height"]
    tasks = []
    group_for = {i: group for group in groups for i in group}
    for i, line in enumerate(lines):
        group = group_for.get(i, [i])
        position = group.index(i)
        nearby = group[max(0, position - 1):position + 2]
        tasks.append(dict(kind="line", bbox=line["bbox"], lineIndex=i, text=line["text"],
                          confidence=line["confidence"], confidenceCount=line["confidenceCount"],
                          neighbors=[dict(lineIndex=j, bbox=lines[j]["bbox"], text=lines[j]["text"])
                                     for j in nearby if j != i], gapRatio=None))
    for gap in gap_proposals(lines, groups):
        tasks.append(dict(kind="gap", bbox=gap["bbox"], lineIndex=None, text="",
                          confidence=None, confidenceCount=0, gapRatio=gap["gapRatio"],
                          neighbors=[dict(lineIndex=j, bbox=lines[j]["bbox"], text=lines[j]["text"])
                                     for j in (gap["before"], gap["after"])]))
    if not lines:
        tasks.append(dict(kind="empty-page", bbox=[0, 0, width, height], lineIndex=None,
                          text="", confidence=None, confidenceCount=0, neighbors=[], gapRatio=None))
    for task in tasks:
        task["pageId"] = page["id"]
        rectangles = [task["bbox"]] + [n["bbox"] for n in task["neighbors"]]
        padding = max(12, task["bbox"][3] - task["bbox"][1])
        task["contextBbox"] = [
            max(0, min(b[0] for b in rectangles) - padding),
            max(0, min(b[1] for b in rectangles) - padding),
            min(width, max(b[2] for b in rectangles) + padding),
            min(height, max(b[3] for b in rectangles) + padding)]
        task["id"] = digest(dict(pageId=page["id"], image=page["image"]["sha256"],
                                 ocr=page["ocr"]["sha256"], layout=page.get("layout"),
                                 kind=task["kind"], bbox=task["bbox"], lineIndex=task["lineIndex"]))
    return tasks


def seeded_rank(seed: str, namespace: str, value: str) -> str:
    return digest([seed, namespace, value])


def priority_order(tasks: list[dict], seed: str) -> list[str]:
    """Interleave blank rows, gaps, low-confidence rows and unknown legacy rows."""
    queues = defaultdict(list)
    for task in tasks:
        kind = ("gap" if task["kind"] != "line" else "blank" if not task["text"].strip()
                else "unknown" if task["confidence"] is None else "confidence")
        queues[kind].append(task)
    for kind, members in queues.items():
        members.sort(key=lambda t: ((t["confidence"] if kind == "confidence"
                                    else -(t.get("gapRatio") or 0)),
                                   seeded_rank(seed, "priority-tie", t["id"])))
    queues = {key: deque(value) for key, value in queues.items()}
    ordered = []
    # Fixed schedule, not fitted to the references or to reviewer outcomes.
    schedule = ("blank", "gap", "confidence", "confidence", "confidence", "unknown")
    while any(queues.values()):
        for kind in schedule:
            if queues.get(kind):
                ordered.append(queues[kind].popleft()["id"])
    return ordered


def allocate_arms(pages: list[dict], tasks: list[dict], seed: str) -> dict:
    by_witness = defaultdict(set)
    for page in pages:
        by_witness[page["witness"]].add(f"{page['witness']}/{page['leaf']}")
    leaf_arm = {}
    for witness, leaves in sorted(by_witness.items()):
        if len(leaves) < 2:
            raise ValueError(f"{witness}: need at least two physical leaves for disjoint review arms")
        ordered = sorted(leaves, key=lambda leaf: seeded_rank(seed, "leaf-allocation", leaf))
        offset = int(seeded_rank(seed, "allocation-offset", witness), 16) % 2
        leaf_arm.update({leaf: ("A", "B")[(i + offset) % 2] for i, leaf in enumerate(ordered)})
    # Mask which strategy A/B represents; changing seed can reverse it.
    priority_arm = ("A", "B")[int(seeded_rank(seed, "strategy", "arms"), 16) % 2]
    page_arm = {p["id"]: leaf_arm[f"{p['witness']}/{p['leaf']}"] for p in pages}
    arms = {}
    for arm in ("A", "B"):
        members = [t for t in tasks if page_arm[t["pageId"]] == arm]
        strategy = "priority" if arm == priority_arm else "random"
        by_witness_tasks = defaultdict(list)
        for task in members:
            by_witness_tasks[task["pageId"].split("/", 1)[0]].append(task)
        witness_order = sorted(by_witness_tasks, key=lambda w: seeded_rank(seed, "witness-order", w))
        queues = {}
        for witness in witness_order:
            candidates = by_witness_tasks[witness]
            queues[witness] = deque(
                priority_order(candidates, seed) if strategy == "priority" else
                [t["id"] for t in sorted(candidates, key=lambda t: seeded_rank(seed, "random-order", t["id"]))])
        ordered = []
        while any(queues.values()):
            for witness in witness_order:
                if queues[witness]:
                    ordered.append(queues[witness].popleft())
        arms[arm] = dict(
            strategy=strategy,
            leafIds=sorted(leaf for leaf, assigned in leaf_arm.items() if assigned == arm),
            taskIds=ordered)
    return arms


def build_bundle(ocr_root: Path, images_root: Path, layout_root: Path | None,
                 splits: list[str], witnesses: list[str] | None, seed: str, seconds: int,
                 output_dir: Path, require_confidence: bool = False) -> dict:
    from PIL import Image

    if seconds < 1:
        raise ValueError("arm duration must be positive")
    pages, tasks, warnings = [], [], []
    # Failed or missing outputs must not silently disappear from the review pool.
    # Standalone CLI JSON without run_ocr receipts is also supported.
    for record_path in sorted((ocr_root / "_records").glob("*/*.json")):
        witness, label = record_path.parent.name, record_path.stem
        if witnesses and witness not in witnesses:
            continue
        _, split = leaf_and_split(label)
        if split not in splits:
            continue
        record = read_json(record_path)
        if record.get("status") != "ok" or not (ocr_root / witness / f"{label}.json").exists():
            raise ValueError(f"{witness}/{label}: failed or missing recorded OCR; resolve it before building a comparison")
    for path in sorted(ocr_root.glob("*/*.json")):
        witness, label = path.parent.name, path.stem
        if witness.startswith("_") or (witnesses and witness not in witnesses):
            continue
        leaf, split = leaf_and_split(label)
        if split not in splits:
            continue
        ocr_sha = file_hash(path)
        doc = read_json(path)
        if not isinstance(doc.get("lines"), list):
            raise ValueError(f"{path}: missing OCR lines (failed pages must be explicit)")
        image = (images_root / witness / f"{label}.jpg").resolve()
        image_sha = file_hash(image)
        if doc.get("imageSha256") and doc["imageSha256"] != image_sha:
            raise ValueError(f"{path}: image SHA-256 mismatch")
        if not doc.get("imageSha256"):
            warnings.append(f"{witness}/{label}: legacy OCR has no image SHA-256 binding")
        with Image.open(image) as scan:
            width, height = scan.size
            scan.verify()
        lines = []
        for line in doc["lines"]:
            if not isinstance(line, dict) or not isinstance(line.get("text"), str):
                raise ValueError(f"{path}: OCR line text is not a string")
            confidence, count = line_confidence(line)
            lines.append(dict(bbox=box(line.get("bbox"), width, height),
                              text=line["text"], confidence=confidence, confidenceCount=count))
        page = dict(id=f"{witness}/{label}", witness=witness, page=label, leaf=leaf,
                    split=split, width=width, height=height,
                    image=dict(path=str(image), sha256=image_sha,
                               href=quote(Path(os.path.relpath(image, output_dir.resolve())).as_posix(), safe="/")),
                    ocr=dict(path=str(path.resolve()), sha256=ocr_sha),
                    recognition=doc.get("recognition"))
        record_path = ocr_root / "_records" / witness / f"{label}.json"
        if record_path.exists():
            record_sha = file_hash(record_path)
            record = read_json(record_path)
            if (record.get("outputSha256") != ocr_sha or
                    record.get("imageSha256") != image_sha):
                raise ValueError(f"{page['id']}: run receipt does not bind the OCR and scan")
            page["runReceipt"] = dict(path=str(record_path.resolve()), sha256=record_sha)
        layout = layout_root / witness / f"{label}.page.xml" if layout_root else None
        if layout and layout.exists():
            page["layout"] = dict(path=str(layout.resolve()), sha256=file_hash(layout))
            groups = region_groups(layout, lines, width, height)
        elif doc.get("mode") == "segment":
            groups = [list(range(len(lines)))]
        else:
            groups = []
            warnings.append(f"{page['id']}: no bound PAGE regions; gap detection disabled")
        unknown = sum(bool(line["text"].strip()) and line["confidence"] is None for line in lines)
        if unknown:
            if require_confidence:
                raise ValueError(f"{page['id']}: {unknown} nonblank rows lack confidence; rerun OCR with --include-confidence")
            warnings.append(f"{page['id']}: {unknown} nonblank rows have unknown confidence")
        pages.append(page)
        tasks.extend(page_tasks(page, lines, groups))
    if not pages:
        raise ValueError("no matching OCR pages; check roots, witnesses and split selection")
    missing_witnesses = set(witnesses or []) - {page["witness"] for page in pages}
    if missing_witnesses:
        raise ValueError(f"no matching OCR pages for requested witnesses: {sorted(missing_witnesses)}")
    bundle = dict(schema=SCHEMA, seed=seed, armSeconds=seconds, gapRatio=GAP_RATIO,
                  selectedSplits=sorted(set(splits)),
                  selectedWitnesses=sorted(set(witnesses)) if witnesses else None,
                  pages=pages, tasks=tasks,
                  arms=allocate_arms(pages, tasks, seed), warnings=warnings,
                  policy=dict(referenceTextRead=False, autoTrainingExport=False,
                              gapMeaning="geometry-only proposal; human verification required",
                              accuracyAudit="separate blinded pair audit, not this intervention queue",
                              witnessSampling="same witness round-robin in both arms; confidence ranked within witness",
                              timing="equal active wall-time budgets including navigation; no simulated human results"))
    bundle["bundleId"] = digest(bundle)
    return bundle


def verify_bundle(bundle: dict, verify_sources: bool = True) -> None:
    if bundle.get("schema") != SCHEMA:
        raise ValueError("unsupported review bundle schema")
    expected = digest({key: value for key, value in bundle.items() if key != "bundleId"})
    if bundle.get("bundleId") != expected:
        raise ValueError("review bundle digest mismatch")
    pages = {p["id"]: p for p in bundle["pages"]}
    tasks = {t["id"]: t for t in bundle["tasks"]}
    if len(pages) != len(bundle["pages"]) or len(tasks) != len(bundle["tasks"]):
        raise ValueError("duplicate page or task IDs")
    used, leaves = set(), set()
    strategies = []
    for arm in ("A", "B"):
        data = bundle["arms"][arm]
        ids, arm_leaves = data["taskIds"], set(data["leafIds"])
        strategies.append(data["strategy"])
        if len(ids) != len(set(ids)) or used.intersection(ids) or leaves.intersection(arm_leaves):
            raise ValueError("review arms overlap tasks or physical leaves")
        for task_id in ids:
            if task_id not in tasks or tasks[task_id]["pageId"] not in pages:
                raise ValueError("review arm contains unknown task/page")
            page = pages[tasks[task_id]["pageId"]]
            if f"{page['witness']}/{page['leaf']}" not in arm_leaves:
                raise ValueError("task assigned to the wrong physical-leaf arm")
        used.update(ids)
        leaves.update(arm_leaves)
    if used != set(tasks) or sorted(strategies) != ["priority", "random"]:
        raise ValueError("review arms must partition all tasks with one strategy each")
    if verify_sources:
        for page in pages.values():
            for role in ("image", "ocr", "layout", "runReceipt"):
                if role in page and file_hash(Path(page[role]["path"])) != page[role]["sha256"]:
                    raise ValueError(f"{page['id']}: changed {role} source")


def summary(bundle: dict) -> dict:
    by_witness = {}
    for witness in sorted({p["witness"] for p in bundle["pages"]}):
        pages = [p for p in bundle["pages"] if p["witness"] == witness]
        ids = {p["id"] for p in pages}
        tasks = [t for t in bundle["tasks"] if t["pageId"] in ids]
        by_witness[witness] = dict(
            pages=len(pages), leaves=len({p["leaf"] for p in pages}),
            tasksByKind=dict(Counter(t["kind"] for t in tasks)),
            knownConfidenceLines=sum(t["kind"] == "line" and t["confidence"] is not None for t in tasks),
            unknownConfidenceLines=sum(t["kind"] == "line" and t["confidence"] is None for t in tasks),
            blankOcrLines=sum(t["kind"] == "line" and not t["text"].strip() for t in tasks))
    return dict(schema="lt-review-queue-summary-v1", bundleId=bundle["bundleId"],
                armSeconds=bundle["armSeconds"], pages=len(bundle["pages"]), tasks=len(bundle["tasks"]),
                byWitness=by_witness, warnings=bundle["warnings"],
                arms={arm: dict(strategy=data["strategy"], leaves=len(data["leafIds"]),
                                tasks=len(data["taskIds"])) for arm, data in bundle["arms"].items()},
                humanReview="pending; queue preparation is not measured reviewer productivity or CER improvement")


def export_html(bundle: dict, output: Path) -> None:
    template = TEMPLATE.read_text(encoding="utf-8")
    if template.count("__BUNDLE_JSON__") != 1:
        raise ValueError("review HTML template must contain exactly one bundle placeholder")
    # A transcript containing </script> must remain data, never executable HTML.
    payload = json.dumps(bundle, ensure_ascii=False, allow_nan=False).replace("<", "\\u003c")
    output.write_text(template.replace("__BUNDLE_JSON__", payload), encoding="utf-8")


def finite_nonnegative(value: object, name: str) -> float:
    if type(value) not in (int, float) or not math.isfinite(value) or value < 0:
        raise ValueError(f"{name} must be a finite nonnegative number")
    return float(value)


def report_sessions(bundle: dict, sessions: list[dict]) -> dict:
    """Compute reviewer-verified edit yield, not independently audited accuracy."""
    from score import distance

    tasks = {t["id"]: t for t in bundle["tasks"]}
    totals, seen_sessions, seen_tasks = {}, set(), set()
    for session in sessions:
        if session.get("schema") != SESSION_SCHEMA or session.get("bundleId") != bundle["bundleId"]:
            raise ValueError("session schema or bundle binding mismatch")
        identity, reviewer, arm = (session.get(k) for k in ("sessionId", "reviewer", "arm"))
        if not isinstance(identity, str) or not identity or identity in seen_sessions:
            raise ValueError("missing or duplicate session ID; pass only the latest export of each session")
        if not isinstance(reviewer, str) or not reviewer.strip() or arm not in ("A", "B"):
            raise ValueError("session requires a reviewer and valid arm")
        seen_sessions.add(identity)
        elapsed = finite_nonnegative(session.get("elapsedSeconds"), "elapsedSeconds")
        if elapsed > bundle["armSeconds"] + .1:
            raise ValueError("session exceeded its frozen arm-time budget")
        key = (reviewer, arm)
        if key in totals:
            raise ValueError("multiple sessions for the same reviewer/arm; use a single resumed session")
        allowed = set(bundle["arms"][arm]["taskIds"])
        total = dict(reviewer=reviewer, arm=arm, strategy=bundle["arms"][arm]["strategy"],
                     elapsedSeconds=elapsed, reviewed=0, verifiedCharacterEdits=0,
                     recoveredRows=0, uncertain=0, notTarget=0, itemSeconds=0.0,
                     byWitness={})
        judgments = session.get("judgments")
        if not isinstance(judgments, list):
            raise ValueError("session judgments must be an array")
        for judgment in judgments:
            if not isinstance(judgment, dict):
                raise ValueError("session judgments must be objects")
            task_id = judgment.get("taskId")
            binding = (reviewer, task_id)
            if task_id not in allowed or binding in seen_tasks:
                raise ValueError("unknown, wrong-arm or duplicate reviewed task")
            if task_id != bundle["arms"][arm]["taskIds"][total["reviewed"]]:
                raise ValueError("review judgments must follow the assigned queue order")
            seen_tasks.add(binding)
            task = tasks[task_id]
            decision, corrected, verified, recovered = (
                judgment.get(k) for k in ("decision", "correctedText", "verified", "recoveredRows"))
            seconds = finite_nonnegative(judgment.get("seconds"), "judgment seconds")
            if decision not in ("correct", "corrected", "not-target", "uncertain") or not isinstance(corrected, str):
                raise ValueError("invalid review decision or corrected text")
            if type(verified) is not bool or type(recovered) is not int or recovered < 0:
                raise ValueError("invalid verification flag or recovered-row count")
            if decision in ("correct", "corrected") and not verified:
                raise ValueError("accepted review decisions must be explicitly verified")
            if seconds == 0:
                raise ValueError("reviewed items must record positive active time")
            if decision == "correct" and (corrected != task["text"] or recovered):
                raise ValueError("correct decision must preserve original text and recover no rows")
            if decision == "corrected":
                if corrected == task["text"]:
                    raise ValueError("corrected decision must change the text")
                if task["kind"] in ("gap", "empty-page"):
                    if recovered < 1 or recovered != len([row for row in corrected.splitlines() if row.strip()]):
                        raise ValueError("gap recovery count must equal its nonempty transcribed rows")
                elif recovered:
                    raise ValueError("line corrections cannot claim recovered gap rows")
                total["verifiedCharacterEdits"] += distance(task["text"], corrected)
                total["recoveredRows"] += recovered
            elif recovered:
                raise ValueError("only verified corrections can claim recovered rows")
            total["reviewed"] += 1
            total["uncertain"] += decision == "uncertain"
            total["notTarget"] += decision == "not-target"
            total["itemSeconds"] += seconds
            witness = task["pageId"].split("/", 1)[0]
            per_witness = total["byWitness"].setdefault(
                witness, dict(reviewed=0, verifiedCharacterEdits=0, recoveredRows=0, itemSeconds=0.0))
            per_witness["reviewed"] += 1
            per_witness["itemSeconds"] += seconds
            if decision == "corrected":
                per_witness["verifiedCharacterEdits"] += distance(task["text"], corrected)
                per_witness["recoveredRows"] += recovered
        if total["itemSeconds"] > elapsed + .1:
            raise ValueError("judgment time exceeds active session wall time")
        total["verifiedEditsPerMinute"] = (60 * total["verifiedCharacterEdits"] / elapsed) if elapsed else None
        total["recoveredRowsPerMinute"] = (60 * total["recoveredRows"] / elapsed) if elapsed else None
        total["budgetComplete"] = elapsed >= bundle["armSeconds"] - .1
        totals[key] = total
    comparisons = []
    for reviewer in sorted({key[0] for key in totals}):
        entries = [value for key, value in totals.items() if key[0] == reviewer]
        complete = len(entries) == 2 and all(entry["budgetComplete"] for entry in entries)
        comparisons.append(dict(reviewer=reviewer, equalTimeComplete=complete,
                                conclusion="ready for descriptive equal-time comparison" if complete else
                                "incomplete; no equal-time productivity conclusion"))
    return dict(schema="lt-review-yield-v1", bundleId=bundle["bundleId"],
                sessions=list(totals.values()), comparisons=comparisons,
                limitations=["Corrections and recovered rows are reviewer-verified, not independently audited.",
                             "Character edits are raw Unicode edit operations, not held-out CER reductions.",
                             "Different leaves can differ in difficulty; one timed comparison is descriptive only.",
                             "This intervention queue never replaces the independent blinded accuracy audit."])


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    build = commands.add_parser("build", help="Build a reproducible timed review bundle and offline UI")
    build.add_argument("--ocr-root", type=Path, required=True)
    build.add_argument("--images-root", type=Path, required=True)
    build.add_argument("--layout-root", type=Path)
    build.add_argument("--output", type=Path, required=True, help="New output directory")
    build.add_argument("--split", choices=("train", "validation"), action="append")
    build.add_argument("--witness", action="append")
    build.add_argument("--seed", default="20261220-review-v1")
    build.add_argument("--arm-seconds", type=int, default=600)
    build.add_argument("--require-confidence", action="store_true")
    verify = commands.add_parser("verify", help="Verify the bundle and every source hash")
    verify.add_argument("bundle", type=Path)
    report = commands.add_parser("report", help="Summarize exported human review sessions")
    report.add_argument("bundle", type=Path)
    report.add_argument("sessions", type=Path, nargs="+")
    report.add_argument("--output", type=Path, required=True)
    args = parser.parse_args(argv)
    try:
        if args.command == "build":
            # Never overwrite previous reviewer work; rebuilding identically is unnecessary.
            if args.output.exists():
                raise ValueError(f"output already exists: {args.output}; choose a new review directory")
            bundle = build_bundle(args.ocr_root, args.images_root, args.layout_root, args.split or ["train"],
                                  args.witness, args.seed, args.arm_seconds, args.output, args.require_confidence)
            verify_bundle(bundle)
            receipt = summary(bundle)
            args.output.parent.mkdir(parents=True, exist_ok=True)
            staging = Path(tempfile.mkdtemp(prefix=args.output.name + ".", dir=args.output.parent))
            try:
                write_json(staging / "bundle.json", bundle)
                export_html(bundle, staging / "review.html")
                write_json(staging / "summary.json", receipt)
                os.rename(staging, args.output)
            finally:
                if staging.exists():
                    shutil.rmtree(staging)
            print(json.dumps(receipt, ensure_ascii=False, indent=2))
        else:
            bundle = read_json(args.bundle)
            verify_bundle(bundle)
            if args.command == "verify":
                print(f"verified {bundle['bundleId']}: {len(bundle['pages'])} pages, {len(bundle['tasks'])} tasks")
            else:
                protected = {p.resolve() for p in [args.bundle, *args.sessions]}
                protected.update(Path(page[role]["path"]).resolve() for page in bundle["pages"]
                                 for role in ("image", "ocr", "layout", "runReceipt") if role in page)
                if args.output.resolve() in protected:
                    raise ValueError("report output cannot overwrite its inputs or source files")
                write_json(args.output, report_sessions(bundle, [read_json(path) for path in args.sessions]))
                print(f"wrote reviewer-yield report: {args.output}")
        return 0
    except (OSError, ValueError, KeyError, TypeError, ET.ParseError) as exc:
        print(f"review queue: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
