#!/usr/bin/env python3
"""Audit editorial markers and visible training labels without changing sources."""
from __future__ import annotations

import argparse
import hashlib
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(Path(__file__).resolve().parent))
import transcriptions as tr  # noqa: E402


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", type=Path, default=ROOT / "results/v6/editorial-review.json")
    args = parser.parse_args()
    source_path = ROOT / "sources/transcriptions-v2.json"
    parsed = json.loads(source_path.read_text(encoding="utf-8"))
    witnesses = {}
    total_rows = total_visible = total_label_mismatch = 0
    for witness in parsed["witnesses"]:
        wid = witness["witness"]
        counts = dict(pages=len(witness["pages"]), totalRows=0, emptyVisibleLabels=0,
                      linesWithEditorialMarkers=0, linesWithRestorations=0,
                      linesWithOmissions=0, linesWithUncertainSpans=0,
                      linesWithUnmatchedBrackets=0, linesWithUnmatchedBraces=0,
                      linesWithOmTokens=0, omTokens=0, longLines=0,
                      visibleLabelMismatches=0)
        flags = []
        restoration_samples = []
        for page in witness["pages"]:
            for column in page["columns"]:
                for line in column["lines"]:
                    counts["totalRows"] += 1
                    raw = line["raw"]
                    training = line["training"]
                    ed = line["editorial"]
                    counts["emptyVisibleLabels"] += int(not training)
                    counts["linesWithEditorialMarkers"] += int(ed["hasEditorialMarkers"])
                    counts["linesWithRestorations"] += int(bool(ed["restorations"]))
                    counts["linesWithOmissions"] += int(bool(ed["omissions"]))
                    counts["linesWithUncertainSpans"] += int(bool(ed["uncertainSpans"]))
                    counts["linesWithUnmatchedBrackets"] += int(ed["unmatchedBrackets"])
                    counts["linesWithUnmatchedBraces"] += int(ed["unmatchedBraces"])
                    counts["linesWithOmTokens"] += int(ed["omTokens"] > 0)
                    counts["omTokens"] += ed["omTokens"]
                    long_line = len(raw) > tr.LONG_LINE_CHARACTERS
                    counts["longLines"] += int(long_line)
                    clean = tr.clean_training_label(raw)
                    mismatch = clean != training or line["visible_training"] != training
                    counts["visibleLabelMismatches"] += int(mismatch)
                    ident = dict(folio=page["folio_display"], canvasLabel=page["canvas_label"],
                                 column=column["column"], line=line["line"],
                                 sourceCharStart=line["sourceCharStart"],
                                 sourceCharEnd=line["sourceCharEnd"], raw=raw, training=training)
                    if ed["omTokens"] or ed["unmatchedBrackets"] or ed["unmatchedBraces"] or long_line or mismatch:
                        flags.append(dict(reason=[name for name, on in (
                            ("om-token", ed["omTokens"] > 0),
                            ("unmatched-brackets", ed["unmatchedBrackets"]),
                            ("unmatched-braces", ed["unmatchedBraces"]),
                            ("long-line", long_line),
                            ("visible-label-mismatch", mismatch)) if on], **ident))
                    if ed["restorations"] and len(restoration_samples) < 10:
                        restoration_samples.append(dict(restorations=ed["restorations"], **ident))
        witnesses[wid] = dict(counts=counts, flaggedLines=flags,
                              restorationSamples=restoration_samples)
        total_rows += counts["totalRows"]
        total_visible += counts["totalRows"] - counts["emptyVisibleLabels"]
        total_label_mismatch += counts["visibleLabelMismatches"]
    result = dict(
        schema="leviathan-editorial-review-v1", reviewDate="2026-12-19",
        source=dict(path="sources/transcriptions-v2.json",
                    sha256=hashlib.sha256(source_path.read_bytes()).hexdigest()),
        policy=dict(
            diplomaticScoreReference="line.raw preserves all supplied marks, punctuation, spacing and editorial brackets",
            visibleTrainingLabel="line.training/visible_training removes editorial brackets/braces and non-Greek signs via clean_training_label; never used for diplomatic scores",
            longLineThreshold=tr.LONG_LINE_CHARACTERS,
        ),
        totalRows=total_rows, rowsWithVisibleLabels=total_visible,
        visibleLabelMismatches=total_label_mismatch, witnesses=witnesses,
    )
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(result, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
    print(json.dumps({w: v["counts"] for w, v in witnesses.items()}, indent=2))
    print("flagged lines:", {w: len(v["flaggedLines"]) for w, v in witnesses.items()})


if __name__ == "__main__":
    main()
