#!/usr/bin/env python3
"""Score a run of OCR JSON outputs against the parsed transcriptions."""
from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import score as scorer  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / "work"
RESULTS = ROOT / "results"
TRANSCRIPTIONS = ROOT / "sources/transcriptions.json"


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
    parser.add_argument("--only-complete", action="store_true")
    args = parser.parse_args()
    parsed = json.loads(TRANSCRIPTIONS.read_text(encoding="utf-8"))
    run_root = WORK / "ocr" / args.run_name
    records_root = run_root / "_records"
    by_witness = {}
    failures = []
    overall_rows = []
    for witness in parsed["witnesses"]:
        wid = witness["witness"]
        page_scores = {}
        for page in witness["pages"]:
            label = page["canvas_label"]
            out = run_root / wid / f"{label}.json"
            rec_path = records_root / wid / f"{label}.json"
            rec = json.loads(rec_path.read_text()) if rec_path.exists() else None
            reference = page_reference(page)
            reference_training = page_reference_training(page)
            expected_lines = sum(len(c["lines"]) for c in page["columns"])
            if not out.exists():
                failures.append(dict(witness=wid, page=label, folio=page["folio_display"], reason="missing output"))
                continue
            try:
                data = json.loads(out.read_text(encoding="utf-8"))
                reading = "\n".join(line.get("text", "") for line in data.get("lines", []))
            except Exception as exc:
                failures.append(dict(witness=wid, page=label, folio=page["folio_display"], reason=f"invalid JSON: {exc}"))
                continue
            metrics = scorer.score(reference, reading)
            row = dict(
                witness=wid, page=label, folio=page["folio_display"],
                referenceLines=expected_lines, recognizedLines=len(data.get("lines", [])),
                status=rec.get("status") if rec else "no-record",
                flow=rec.get("flow") if rec else None,
                imageSha256=rec.get("imageSha256") if rec else None,
                outputSha256=rec.get("outputSha256") if rec else None,
                metrics=metrics,
            )
            page_scores[label] = row
            overall_rows.append(row)
        summary = scorer.summarize_pages({k: v["metrics"] for k, v in page_scores.items()})
        # Supplementary line-count/layout statistics.
        mismatched = [dict(page=k, reference=v["referenceLines"], recognized=v["recognizedLines"])
                      for k, v in page_scores.items() if v["referenceLines"] != v["recognizedLines"]]
        summary = dict(
            pages=len(page_scores),
            missingOrFailed=sum(1 for f in failures if f["witness"] == wid),
            lineCountMismatches=mismatched,
            profiles=summary,
        )
        by_witness[wid] = dict(summary=summary, pages=page_scores)
    pooled = scorer.pool([row["metrics"] for row in overall_rows]) if overall_rows else {}
    output = dict(
        run=args.run_name,
        scoredPages=len(overall_rows),
        failures=failures,
        overall=dict(profiles=pooled),
        witnesses=by_witness,
    )
    out_path = args.out or (RESULTS / f"scores-{args.run_name}.json")
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(json.dumps(output, indent=2, ensure_ascii=False) + "\n")
    print(f"scored {len(overall_rows)} pages; failures {len(failures)}")
    for wid, data in by_witness.items():
        prof = data["summary"]["profiles"]
        print(f"{wid}: pages={data['summary']['pages']} linesMismatch={len(data['summary']['lineCountMismatches'])} "
              f"letters={prof['letters']['pooled']['edits']}/{prof['letters']['pooled']['reference']} "
              f"({100*(prof['letters']['pooled']['cer'] or 0):.2f}%) "
              f"letters+spaces={100*(prof['letters_and_spaces']['pooled']['cer'] or 0):.2f}% "
              f"strict={100*(prof['strict']['pooled']['cer'] or 0):.2f}%")
    if pooled:
        print(f"overall: letters={100*(pooled['letters']['cer'] or 0):.2f}% "
              f"letters+spaces={100*(pooled['letters_and_spaces']['cer'] or 0):.2f}% "
              f"strict={100*(pooled['strict']['cer'] or 0):.2f}%")


if __name__ == "__main__":
    main()
