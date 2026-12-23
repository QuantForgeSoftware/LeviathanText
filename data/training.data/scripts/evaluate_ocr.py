#!/usr/bin/env python3
"""Score a run of OCR JSON outputs against the complete version-2 references.

Every expected page ID in the selected physical-leaf splits is accounted for.
Missing, failed, record-mismatched or invalid outputs are scored as an empty
reading and flagged; unexpected output files and duplicate reference pages are
rejected.  The run metadata is verified against the reference, package files
and package weights when they are present.  Scores include full_text, strict,
letters and letters_and_spaces profiles.
"""
from __future__ import annotations
import argparse
import hashlib
import json
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import run_ocr as runner  # noqa: E402
import score as scorer  # noqa: E402
ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / "work"
RESULTS = ROOT / "results"
TRANSCRIPTIONS = ROOT / "sources/transcriptions-v2.json"
CLI_DLL = ROOT.parents[1] / "src/LeviathanText.Cli/bin/Release/net10.0/LeviathanText.Cli.dll"
SPLITS = ("train", "validation", "test")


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


def _verify_hash(path: Path, expected: str, problems: list[str], what: str) -> None:
    if not expected:
        problems.append(f"{what}: no expected hash recorded")
    elif not path.exists():
        problems.append(f"{what}: missing file {path}")
    elif sha256_file(path) != expected:
        problems.append(f"{what}: hash mismatch for {path}")


def verify_run_meta(run_root: Path, reference_sha: str, selected_splits: set[str]) -> dict:
    """Verify _run-meta.json against the reference and the recorded package.

    Returns a report; ``verified`` is true only when every present check
    passes.  A missing metadata file is a problem, not a crash, so historical
    runs still score while being flagged as unverified.
    """
    meta_path = run_root / "_run-meta.json"
    report: dict = {"path": str(meta_path), "verified": False, "problems": [],
                    "cliDllSha256": None, "selectedSplits": None, "package": None}
    if not meta_path.exists():
        report["problems"].append(f"missing run metadata {meta_path}")
        return report
    try:
        meta = json.loads(meta_path.read_text(encoding="utf-8"))
    except Exception as exc:
        report["problems"].append(f"invalid run metadata JSON: {exc}")
        return report
    problems = report["problems"]
    report["cliDllSha256"] = meta.get("cliDllSha256")
    report["selectedSplits"] = meta.get("selectedSplits")
    report["package"] = meta.get("package")
    if meta.get("referenceSha256") != reference_sha:
        problems.append("run metadata referenceSha256 does not match transcriptions file")
    recorded_splits = set(meta.get("selectedSplits") or [])
    if recorded_splits and not selected_splits <= recorded_splits:
        problems.append(f"requested splits {sorted(selected_splits)} not covered by "
                        f"run metadata selectedSplits {sorted(recorded_splits)}")
    package = Path(meta["package"]) if meta.get("package") else None
    if package is None:
        problems.append("run metadata records no package")
    else:
        for name, digest in (meta.get("packageFiles") or {}).items():
            _verify_hash(package / name, digest, problems, f"package file {name}")
        for name, digest in (meta.get("packageOnnx") or {}).items():
            _verify_hash(package / name, digest, problems, f"package weight {name}")
        if not package.exists():
            problems.append(f"package directory missing: {package}")
    if CLI_DLL.exists() and meta.get("cliDllSha256"):
        _verify_hash(CLI_DLL, meta["cliDllSha256"], problems, "CLI dll")
    report["verified"] = not problems
    return report


def image_verified(rec: dict | None) -> bool:
    """True when a record's image hash is present and, where the recorded
    command names a still-present image file, matches that file."""
    if not rec or not rec.get("imageSha256"):
        return False
    for token in rec.get("command") or []:
        candidate = Path(token)
        if candidate.suffix.lower() in {".jpg", ".jpeg", ".png"} and candidate.exists():
            return sha256_file(candidate) == rec["imageSha256"]
    return True


def main(argv: list[str] | None = None) -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("run_name")
    parser.add_argument("--out", type=Path)
    parser.add_argument("--witness", action="append")
    parser.add_argument("--only-complete", action="store_true")
    parser.add_argument("--split", choices=SPLITS, action="append",
                        help="Score only these physical-leaf splits (default: all splits).")
    args = parser.parse_args(argv)
    selected_splits = set(args.split) if args.split else set(SPLITS)
    parsed = json.loads(TRANSCRIPTIONS.read_text(encoding="utf-8"))
    run_root = WORK / "ocr" / args.run_name
    records_root = run_root / "_records"
    reference_sha = sha256_file(TRANSCRIPTIONS)
    meta_report = verify_run_meta(run_root, reference_sha, selected_splits)
    expected_ids = set()
    seen_ids = set()
    by_witness = {}
    failures = []
    all_rows = []
    for witness in parsed["witnesses"]:
        wid = witness["witness"]
        if args.witness and wid not in args.witness:
            continue
        all_labels = set()
        for page in witness["pages"]:
            key = (wid, page["canvas_label"])
            if key in seen_ids:
                raise ValueError(f"duplicate reference page {wid}/{page['canvas_label']}")
            seen_ids.add(key)
            if page["canvas_label"] in all_labels:
                raise ValueError(f"duplicate canvas label {page['canvas_label']} for {wid}")
            all_labels.add(page["canvas_label"])
        pages = [p for p in witness["pages"]
                 if runner.split_for_folio(p["folio_display"]) in selected_splits]
        expected_labels = {page["canvas_label"] for page in pages}
        for page in pages:
            expected_ids.add((wid, page["canvas_label"]))
        # Reject unexpected OCR files for this witness rather than silently dropping them.
        # Outputs for pages outside the selected splits are expected when the run
        # processed every split, so they are not unexpected.
        out_dir = run_root / wid
        unexpected = []
        if out_dir.exists():
            for path in sorted(out_dir.glob("*.json")):
                if path.stem not in all_labels:
                    unexpected.append(path.name)
        if unexpected:
            raise ValueError(f"unexpected OCR page outputs for {wid}: {unexpected}")
        page_scores = {}
        for page in pages:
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
            elif rec is not None and rec.get("imageSha256") and not image_verified(rec):
                failures.append(dict(witness=wid, page=label, folio=page["folio_display"],
                                     reason="image hash mismatch", status=status))
            metrics = scorer.score(reference, reading)
            row = dict(
                witness=wid, page=label, folio=page["folio_display"],
                split=runner.split_for_folio(page["folio_display"]),
                referenceLines=expected_lines, recognizedLines=recognized,
                status=status, outputValid=failed_reason is None,
                imageVerified=image_verified(rec),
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
        referenceSha256=reference_sha,
        selectedSplits=sorted(selected_splits),
        expectedPages=len(expected_ids),
        scoredPages=len(all_rows),
        complete=(not failures and len(all_rows) == len(expected_ids)),
        failures=failures,
        meta=meta_report,
        overall=dict(profiles=pooled),
        witnesses=by_witness,
    )
    out_path = args.out or (RESULTS / f"scores-{args.run_name}.json")
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(json.dumps(output, indent=2, ensure_ascii=False) + "\n")
    print(f"scored {len(all_rows)}/{len(expected_ids)} pages; failures {len(failures)}; "
          f"complete={output['complete']}; metaVerified={meta_report['verified']}")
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
