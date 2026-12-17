#!/usr/bin/env python3
"""Independently recompute all profile metrics from saved OCR outputs.

Requires the saved score file to contain exactly the expected version-2 page IDs.
Missing/failed output is treated as an empty reading and all denominators are
checked with a separately compiled C++ codepoint Levenshtein implementation.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / "work"
TRANSCRIPTIONS = ROOT / "sources/transcriptions-v2.json"
HERE = Path(__file__).resolve().parent
CPP = HERE / "independent_distance.cpp"
EXE = WORK / "independent_distance"


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def build() -> None:
    WORK.mkdir(parents=True, exist_ok=True)
    subprocess.run(["clang++", "-std=c++17", "-O3", str(CPP), "-o", str(EXE)], check=True)


def page_reference(page: dict) -> str:
    lines = []
    for col in page["columns"]:
        lines.extend(line["raw"] for line in col["lines"])
    return "\n".join(lines)


def encode(text: str) -> str:
    return " ".join(str(ord(ch)) for ch in text)


def cpp_distances(pairs: list[tuple[str, str]]) -> list[int]:
    payload = "".join(encode(a) + "\n" + encode(b) + "\n" for a, b in pairs)
    output = subprocess.check_output([str(EXE)], input=payload, text=True)
    values = [int(x) for x in output.split()]
    assert len(values) == len(pairs), (len(values), len(pairs))
    return values


def verify_run(run_name: str, score_file: Path) -> dict:
    sys.path.insert(0, str(HERE))
    import score as scorer
    parsed = json.loads(TRANSCRIPTIONS.read_text(encoding="utf-8"))
    saved = json.loads(score_file.read_text())
    expected = {(w["witness"], p["canvas_label"])
                for w in parsed["witnesses"] for p in w["pages"]}
    assert saved.get("referenceSchema") == parsed.get("schema"), "reference schema mismatch"
    assert saved.get("referenceSha256") == sha256_file(TRANSCRIPTIONS), "reference digest mismatch"
    saved_rows = {}
    for wid, data in saved["witnesses"].items():
        for label, row in data["pages"].items():
            key = (wid, label)
            assert key not in saved_rows, f"duplicate saved page ID {key}"
            saved_rows[key] = row
    assert set(saved_rows) == expected, (
        f"saved page IDs differ: missing={sorted(expected - set(saved_rows))[:5]}, "
        f"extra={sorted(set(saved_rows) - expected)[:5]}")
    pairs = []
    meta = []
    for witness in parsed["witnesses"]:
        wid = witness["witness"]
        for page in witness["pages"]:
            label = page["canvas_label"]
            key = (wid, label)
            row = saved_rows[key]
            assert row["witness"] == wid and row["page"] == label
            path = WORK / "ocr" / run_name / wid / f"{label}.json"
            rec_path = WORK / "ocr" / run_name / "_records" / wid / f"{label}.json"
            valid = False
            if path.exists() and rec_path.exists():
                try:
                    rec = json.loads(rec_path.read_text(encoding="utf-8"))
                    data = json.loads(path.read_text(encoding="utf-8"))
                    if rec.get("status") == "ok" and (not rec.get("outputSha256") or
                                                         rec["outputSha256"] == sha256_file(path)):
                        valid = True
                    reading = "\n".join(line.get("text", "") for line in data.get("lines", []))
                except Exception:
                    reading = ""
            else:
                reading = ""
            if not valid:
                reading = ""
            reference = page_reference(page)
            assert row["referenceLines"] == sum(len(c["lines"]) for c in page["columns"])
            for profile in scorer.PROFILES:
                a = scorer.normalize(reference, profile)
                b = scorer.normalize(reading, profile)
                pairs.append((a, b))
                saved_metric = row["metrics"].get(profile)
                assert saved_metric is not None, (key, profile, "missing profile")
                meta.append((key, profile, len(a), saved_metric["edits"]))
    distances = cpp_distances(pairs)
    totals: dict[tuple[str, str], tuple[int, int]] = {}
    checked = 0
    for (key, profile, ref_len, saved_edits), edits in zip(meta, distances, strict=True):
        row = saved_rows[key]
        if saved_edits != edits or row["metrics"][profile]["reference"] != ref_len:
            raise AssertionError((key, profile, saved_edits, edits, row["metrics"][profile]["reference"], ref_len))
        checked += 1
        key2 = (key[0], profile)
        edits_sum, ref_sum = totals.get(key2, (0, 0))
        totals[key2] = (edits_sum + edits, ref_sum + ref_len)
    for wid, data in saved["witnesses"].items():
        if not data["pages"]:
            continue
        for profile in scorer.PROFILES:
            pooled = data["summary"]["profiles"][profile]["pooled"]
            edits, refs = totals[(wid, profile)]
            assert pooled["edits"] == edits and pooled["reference"] == refs, (wid, profile, pooled, edits, refs)
            assert data["summary"]["profiles"][profile]["pooled"]["pages"] == len(data["pages"])
    if set(saved.get("witnesses", {})) and all(saved["witnesses"].get(w, {}).get("pages") for w in
                                                 {k[0] for k in expected}):
        for profile in scorer.PROFILES:
            overall = saved["overall"]["profiles"][profile]
            edits = sum(totals[(wid, profile)][0] for wid in {k[0] for k in expected})
            refs = sum(totals[(wid, profile)][1] for wid in {k[0] for k in expected})
            assert overall["edits"] == edits and overall["reference"] == refs, (profile, overall, edits, refs)
            assert overall["pages"] == len(expected)
    missing = [f for f in saved.get("failures", [])]
    return dict(run=run_name, scoreFile=str(score_file), pages_checked=len(expected),
                profile_page_checks=checked, complete=bool(saved.get("complete")) and not missing,
                failures=len(missing), denominators={p: {"edits": sum(totals[(w, p)][0] for w in {k[0] for k in expected}),
                                                          "reference": sum(totals[(w, p)][1] for w in {k[0] for k in expected})}
                                                       for p in scorer.PROFILES},
                status="verified")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--run-score", action="append", nargs=2, metavar=("RUN", "SCORE_FILE"))
    args = parser.parse_args()
    build()
    for run_name, score_file in args.run_score or []:
        print(json.dumps(verify_run(run_name, Path(score_file))))
    if not args.run_score:
        print("no --run-score pairs supplied")


if __name__ == "__main__":
    main()
