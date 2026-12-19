#!/usr/bin/env python3
"""Reproduce and verify the opt-in local edition-draft spacing workflow.

The raw OCR JSON rows are read-only inputs. For Bezae and BnF Grec 17 the script
runs `image edition-draft --local-word-division` with the versioned training-only
models and verifies source hashes, row geometry/order, non-space equality and
reversible scalar-offset edits. Trinity is kept unchanged.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REPO = ROOT.parents[1]
CLI = REPO / "src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll"
SOURCE = ROOT / "sources/transcriptions-v2.json"
MODELS = ROOT / "models/word-spacing"

sys.path.insert(0, str(ROOT / "scripts"))
import evaluate_ocr  # noqa: E402
import prepare_dataset as prep  # noqa: E402
import score  # noqa: E402

SPACED = ("bezae", "bnf_grec17")


def sha256_file(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def read_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8"))


def reversible(source: str, draft: str, added: list[int], removed: list[int]) -> None:
    source_scalars = list(source)
    draft_scalars = list(draft)
    if len(set(added)) != len(added) or len(set(removed)) != len(removed):
        raise ValueError("duplicate scalar boundary offsets")
    if set(added) & set(removed):
        raise ValueError("inserted and removed scalar offsets overlap")
    for index in removed:
        if not (0 <= index < len(source_scalars)) or source_scalars[index] != " ":
            raise ValueError(f"removed offset {index} is not a space in the source")
    for index in added:
        if not (0 <= index < len(source_scalars)) or source_scalars[index] == " ":
            raise ValueError(f"inserted offset {index} is not before a source character")
    if "".join(ch for ch in source_scalars if ch != " ") != "".join(
            ch for ch in draft_scalars if ch != " "):
        raise ValueError("non-space scalars changed")
    insertions, deletions = set(added), set(removed)
    rebuilt: list[str] = []
    for index, scalar in enumerate(source_scalars):
        if index in insertions:
            rebuilt.append(" ")
        if index not in deletions:
            rebuilt.append(scalar)
    if "".join(rebuilt) != draft:
        raise ValueError("recorded offsets do not reverse to the exact draft")


def score_pair(reference: str, prediction: str, metric: str) -> tuple[int, int]:
    a = score.normalize(reference, metric)
    b = score.normalize(prediction, metric)
    return score.distance(a, b), len(a)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--raw-root", type=Path, required=True,
                        help="Directory containing <witness>/<page>.json validation raw OCR files.")
    parser.add_argument("--output-root", type=Path, required=True,
                        help="New directory for the generated draft JSON files.")
    parser.add_argument("--result", type=Path, required=True)
    parser.add_argument("--split", default="validation")
    args = parser.parse_args()

    raw_root = args.raw_root.resolve()
    output_root = args.output_root.resolve()
    source = read_json(SOURCE)
    pages = {(entry["witness"], page["canvas_label"]): page
             for entry in source["witnesses"] for page in entry["pages"]}
    manifest = read_json(ROOT / "models/versions.json")
    rows = []
    totals = {w: {"full": [0, 0], "letters": [0, 0], "draftFull": [0, 0],
                  "draftLetters": [0, 0], "rawLines": 0, "draftLines": 0,
                  "added": 0, "removed": 0} for w in ("bezae", "bnf_grec17", "trinity_o424")}
    for (witness, label), page in sorted(pages.items()):
        if prep.split_for_folio(page["folio_display"]) != args.split:
            continue
        raw_path = raw_root / witness / f"{label}.json"
        if not raw_path.exists():
            raise FileNotFoundError(raw_path)
        raw = read_json(raw_path)
        image_path = ROOT / "images" / witness / f"{label}.jpg"
        raw_sha = sha256_file(raw_path)
        image_sha = sha256_file(image_path)
        if raw.get("imageSha256") != image_sha:
            raise ValueError(f"{witness} {label}: raw OCR image digest mismatch")
        if witness in SPACED:
            draft_path = output_root / witness / f"{label}.json"
            draft_path.parent.mkdir(parents=True, exist_ok=True)
            draft_path.unlink(missing_ok=True)
            model_path = MODELS / f"{witness}-v2.json"
            subprocess.run(["dotnet", str(CLI), "image", "edition-draft", str(raw_path),
                            str(draft_path), "--local-word-division", str(model_path)],
                           check=True, stdout=subprocess.DEVNULL)
            draft = read_json(draft_path)
            metadata = draft["editionDraft"]
            if metadata["sourceSha256"] != raw_sha:
                raise ValueError(f"{witness} {label}: draft source hash mismatch")
            expected_model = manifest["wordSpacing"][witness]["sha256"]
            if metadata["wordDivisionModelSha256"] != expected_model or sha256_file(model_path) != expected_model:
                raise ValueError(f"{witness} {label}: word-division model hash mismatch")
            if draft.get("imageSha256") != image_sha:
                raise ValueError(f"{witness} {label}: draft image hash mismatch")
            if len(draft["lines"]) != len(raw["lines"]):
                raise ValueError(f"{witness} {label}: row count changed")
            added = removed = 0
            for index, (source_line, draft_line) in enumerate(zip(raw["lines"], draft["lines"], strict=True)):
                source_text = source_line["text"]
                if draft_line.get("sourceText") != source_text:
                    raise ValueError(f"{witness} {label}: row {index} source text changed")
                if draft_line.get("bbox") != source_line.get("bbox"):
                    raise ValueError(f"{witness} {label}: row {index} geometry changed")
                inserted = draft_line.get("insertedWordBoundaries", [])
                removed_spaces = draft_line.get("removedWordSpaces", [])
                reversible(source_text, draft_line["text"], inserted, removed_spaces)
                added += len(inserted)
                removed += len(removed_spaces)
            raw_lines = len(raw["lines"])
            draft_lines = len(draft["lines"])
        else:
            if witness == "trinity_o424":
                draft = raw
                raw_lines = draft_lines = len(raw["lines"])
                added = removed = 0
            else:
                raise ValueError(f"unexpected witness {witness}")
        reference = evaluate_ocr.page_reference(page)
        raw_text = "\n".join(line["text"] for line in raw["lines"])
        draft_text = "\n".join(line["text"] for line in draft["lines"])
        full = score_pair(reference, raw_text, "full_text")
        letters = score_pair(reference, raw_text, "letters")
        draft_full = score_pair(reference, draft_text, "full_text")
        draft_letters = score_pair(reference, draft_text, "letters")
        bucket = totals[witness]
        bucket["full"][0] += full[0]; bucket["full"][1] += full[1]
        bucket["letters"][0] += letters[0]; bucket["letters"][1] += letters[1]
        bucket["draftFull"][0] += draft_full[0]; bucket["draftFull"][1] += draft_full[1]
        bucket["draftLetters"][0] += draft_letters[0]; bucket["draftLetters"][1] += draft_letters[1]
        bucket["rawLines"] += raw_lines; bucket["draftLines"] += draft_lines
        bucket["added"] += added; bucket["removed"] += removed
        rows.append(dict(
            witness=witness, page=label, folio=page["folio_display"],
            rawSha256=raw_sha, rawLines=raw_lines, rawFullEdits=full[0],
            rawFullReference=full[1], rawLetterEdits=letters[0],
            rawLetterReference=letters[1], draftSha256=sha256_file(
                output_root / witness / f"{label}.json") if witness in SPACED else raw_sha,
            draftLines=draft_lines, draftFullEdits=draft_full[0],
            draftFullReference=draft_full[1], draftLetterEdits=draft_letters[0],
            draftLetterReference=draft_letters[1], addedSpaces=added,
            removedSpaces=removed,
            modelSha256=manifest["wordSpacing"][witness]["sha256"] if witness in SPACED else None,
        ))
    overall = {
        "pages": len(rows),
        "rawFullEdits": sum(row["rawFullEdits"] for row in rows),
        "rawFullReference": sum(row["rawFullReference"] for row in rows),
        "rawLetterEdits": sum(row["rawLetterEdits"] for row in rows),
        "rawLetterReference": sum(row["rawLetterReference"] for row in rows),
        "draftFullEdits": sum(row["draftFullEdits"] for row in rows),
        "draftFullReference": sum(row["draftFullReference"] for row in rows),
        "draftLetterEdits": sum(row["draftLetterEdits"] for row in rows),
        "draftLetterReference": sum(row["draftLetterReference"] for row in rows),
        "rawLines": sum(row["rawLines"] for row in rows),
        "draftLines": sum(row["draftLines"] for row in rows),
        "addedSpaces": sum(row["addedSpaces"] for row in rows),
        "removedSpaces": sum(row["removedSpaces"] for row in rows),
    }
    result = dict(
        schema="word-spacing-workflow-verification-v1", split=args.split,
        cliDllSha256=sha256_file(CLI), referenceSha256=sha256_file(SOURCE),
        rawRoot=str(raw_root), outputRoot=str(output_root),
        models={witness: dict(
            path=manifest["wordSpacing"][witness]["path"],
            sha256=manifest["wordSpacing"][witness]["sha256"]) for witness in SPACED},
        overall=overall, byWitness=totals, rows=rows,
    )
    args.result.parent.mkdir(parents=True, exist_ok=True)
    args.result.write_text(json.dumps(result, indent=1) + "\n", encoding="utf-8")
    print(json.dumps(overall, indent=2))
    print(json.dumps(totals, indent=2))


if __name__ == "__main__":
    main()
