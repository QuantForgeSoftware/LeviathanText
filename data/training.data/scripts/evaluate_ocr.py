#!/usr/bin/env python3
"""Score a run of OCR JSON outputs against the complete version-2 references.

Every expected page ID from the reference is accounted for. Missing, failed,
record-mismatched or invalid outputs are scored as an empty reading and flagged;
unexpected output files are rejected. Scores include full_text, strict, letters
and letters_and_spaces profiles.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import score as scorer  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / "work"
RESULTS = ROOT / "results"
TRANSCRIPTIONS = ROOT / "sources/transcriptions-v2.json"


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def page_reference(page: dict) -> str:
    lines = []
    for col in page["columns"]:
        lines.extend(line["raw"] for line in col["lines"])
    return "\n".join(lines)


def page_reference_training(page: dict) -> str:
    lines = []
    for col in page["columns"]:
        lines.extend(line["training"] for line in col["lines"])
    return "\n".join(line for line in lines if line)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("run_name")
    parser.add_argument("--out", type=Path)
    parser.add_argument("--witness", action="append")
    parser.add_argument("--only-complete", action="store_true")
    args = parser.parse_args()
    parsed = json.loads(TRANSCRIPTIONS.read_text(encoding="utf-8"))
    run_root = WORK / "ocr" / args.run_name
    records_root = run_root / "_records"
    expected_ids = set()
    by_witness = {}
    failures = []
    all_rows = []
    for witness in parsed["witnesses"]:
        wid = witness["witness"]
        if args.witness and wid not in args.witness:
            continue
        expected_labels = {page["canvas_label"] for page in witness["pages"]}
        for page in witness["pages"]:
            expected_ids.add((wid, page["canvas_label"]))
        # Reject unexpected OCR files for this witness rather than silently dropping them.
        out_dir = run_root / wid
        unexpected = []
        if out_dir.exists():
            for path in sorted(out_dir.glob("*.json")):
                if path.stem not in expected_labels:
                    unexpected.append(path.name)
        if unexpected:
            raise ValueError(f"unexpected OCR page outputs for {wid}: {unexpected}")
        page_scores = {}
        for page in witness["pages"]:
            label = page["canvas_label"]
            out = out_dir / f"{label}.json"
            rec_path = records_root / wid / f"{label}.json"
            rec = None
            if rec_path.exists():
                try:
                    rec = json.loads(rec_path.read_text(encoding="utf-8"))
                except Exception as exc:
                    failures.append(dict(witness=wid, page=label, folio=page["folio_display"],
                                         reason=f"invalid record JSON: {exc}"))
            reference = page_reference(page)
            expected_lines = sum(len(c["lines"]) for c in page["columns"])
            status = rec.get("status") if rec else "missing-record"
            recognized = 0
            reading = ""
            failed_reason = None
            if not out.exists():
                failed_reason = "missing output"
            else:
                try:
                    data = json.loads(out.read_text(encoding="utf-8"))
                    lines = data.get("lines", [])
                    recognized = len(lines)
                    if rec is None:
                        failed_reason = "missing record"
                    elif rec.get("status") != "ok":
                        failed_reason = f"record status={rec.get('status')}"
                    elif rec.get("outputSha256") and rec["outputSha256"] != sha256_file(out):
                        failed_reason = "output hash mismatch"
                    else:
                        reading = "\n".join(line.get("text", "") for line in lines)
                except Exception as exc:
                    failed_reason = f"invalid JSON: {exc}"
            if failed_reason is not None:
                failures.append(dict(witness=wid, page=label, folio=page["folio_display"],
                                     reason=failed_reason, status=status))
                reading = ""
                recognized = 0
            metrics = scorer.score(reference, reading)
            row = dict(
                witness=wid, page=label, folio=page["folio_display"],
                referenceLines=expected_lines, recognizedLines=recognized,
                status=status, outputValid=failed_reason is None,
                flow=rec.get("flow") if rec else None,
                layoutFlags=rec.get("layoutFlags") if rec else None,
                imageSha256=rec.get("imageSha256") if rec else None,
                outputSha256=rec.get("outputSha256") if rec else None,
                metrics=metrics,
            )
            page_scores[label] = row
            all_rows.append(row)
        profile_summary = scorer.summarize_pages({k: v["metrics"] for k, v in page_scores.items()})
        mismatched = [dict(page=k, reference=v["referenceLines"], recognized=v["recognizedLines"])
                      for k, v in page_scores.items() if v["referenceLines"] != v["recognizedLines"]]
        summary = dict(
            pages=len(page_scores),
            expectedPages=len(expected_labels),
            missingOrFailed=sum(1 for f in failures if f["witness"] == wid),
            complete=(not any(f["witness"] == wid for f in failures) and len(page_scores) == len(expected_labels)),
            lineCountMismatches=mismatched,
            profiles=profile_summary,
        )
        by_witness[wid] = dict(summary=summary, pages=page_scores)
    pooled = scorer.pool([row["metrics"] for row in all_rows]) if all_rows else {}
    output = dict(
        run=args.run_name,
        referenceSchema=parsed.get("schema"),
        referenceSha256=sha256_file(TRANSCRIPTIONS),
        expectedPages=len(expected_ids),
        scoredPages=len(all_rows),
        complete=(not failures and len(all_rows) == len(expected_ids)),
        failures=failures,
        overall=dict(profiles=pooled),
        witnesses=by_witness,
    )
    out_path = args.out or (RESULTS / f"scores-{args.run_name}.json")
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(json.dumps(output, indent=2, ensure_ascii=False) + "\n")
    print(f"scored {len(all_rows)}/{len(expected_ids)} pages; failures {len(failures)}; complete={output['complete']}")
    for wid, data in by_witness.items():
        prof = data["summary"]["profiles"]
        print(f"{wid}: pages={data['summary']['pages']} missingFailed={data['summary']['missingOrFailed']} "
              f"linesMismatch={len(data['summary']['lineCountMismatches'])} "
              f"full_text={prof['full_text']['pooled']['edits']}/{prof['full_text']['pooled']['reference']} "
              f"({100*(prof['full_text']['pooled']['cer'] or 0):.2f}%) "
              f"letters={prof['letters']['pooled']['edits']}/{prof['letters']['pooled']['reference']} "
              f"({100*(prof['letters']['pooled']['cer'] or 0):.2f}%)")
    if pooled:
        print(f"overall: full_text={100*(pooled['full_text']['cer'] or 0):.2f}% "
              f"letters={100*(pooled['letters']['cer'] or 0):.2f}%")


if __name__ == "__main__":
    main()
