#!/usr/bin/env python3
"""Verify confidence-only OCR reruns and review-queue bindings against saved OCR.

No transcription, training-pair acceptance, reference CER or human labels enter
this check. It proves functional reproducibility, not reviewer effectiveness.
"""
from __future__ import annotations

import argparse
from collections import Counter
from pathlib import Path
import sys

import review_queue as review


def package_identity(doc: dict, ocr_path: Path, receipt_path: Path) -> dict:
    recognition = doc.get("recognition")
    if recognition is not None:
        if (not isinstance(recognition, dict) or not recognition.get("model") or
                not recognition.get("weightsSha256")):
            raise ValueError("incomplete recognition package binding")
        return dict(recognition=recognition)
    # Stock NOMIKOS intentionally has no adaptation/recognition object.
    # Its per-page run receipt binds the exact ONNX package instead.
    if not receipt_path.is_file():
        raise ValueError("missing recognition package binding and stock run receipt")
    receipt = review.read_json(receipt_path)
    if (receipt.get("status") != "ok" or receipt.get("outputSha256") != review.file_hash(ocr_path) or
            receipt.get("imageSha256") != doc.get("imageSha256")):
        raise ValueError("stock package receipt does not bind the OCR and image")
    context = receipt["cacheContext"]
    files = context.get("packageFiles", {})
    onnx = context.get("packageOnnx", {name: value for name, value in files.items()
                                      if name.endswith(".onnx")})
    if not onnx or any(not isinstance(value, str) or not value for value in onnx.values()):
        raise ValueError("stock package receipt has no ONNX hashes")
    return dict(onnx=onnx, descriptors={name: value for name, value in files.items()
                                      if name.endswith(".json")})


def verify(bundle: dict, baseline_root: Path) -> dict:
    review.verify_bundle(bundle)
    # Preserve an explicit filter, but do not infer an all-witness run's scope
    # from its survivors: a completely missing witness must also fail.
    selected_witnesses = bundle.get("selectedWitnesses")
    expected_pages = set()
    for path in baseline_root.glob("*/*.json"):
        if path.parent.name.startswith("_") or (
                selected_witnesses is not None and path.parent.name not in selected_witnesses):
            continue
        _, split = review.leaf_and_split(path.stem)
        if split in bundle["selectedSplits"]:
            expected_pages.add(f"{path.parent.name}/{path.stem}")
    if expected_pages != {p["id"] for p in bundle["pages"]}:
        raise ValueError("baseline-selected page IDs differ from the review bundle; incomplete or extra rerun pages")
    counts = Counter()
    witnesses = {}
    sources = []
    cli_hashes = set()
    for page in bundle["pages"]:
        baseline_path = baseline_root / page["witness"] / f"{page['page']}.json"
        baseline = review.read_json(baseline_path)
        enriched = review.read_json(Path(page["ocr"]["path"]))
        if (not baseline.get("imageSha256") or
                baseline["imageSha256"] != enriched.get("imageSha256") or
                enriched["imageSha256"] != page["image"]["sha256"]):
            raise ValueError(f"{page['id']}: OCR image binding changed")
        baseline_receipt = baseline_root / "_records" / page["witness"] / f"{page['page']}.json"
        enriched_receipt = Path(page.get("runReceipt", {}).get("path", "__missing_run_receipt__"))
        if (package_identity(baseline, baseline_path, baseline_receipt) !=
                package_identity(enriched, Path(page["ocr"]["path"]), enriched_receipt)):
            raise ValueError(f"{page['id']}: recognition package or receipt changed")
        old_lines = [(line["bbox"], line["text"]) for line in baseline["lines"]]
        new_lines = [(line["bbox"], line["text"]) for line in enriched["lines"]]
        if old_lines != new_lines:
            raise ValueError(f"{page['id']}: confidence rerun changed geometry, order or text")
        known, unknown, blank = 0, 0, 0
        for line in enriched["lines"]:
            if "confidence" not in line or "confidenceCount" not in line:
                raise ValueError(f"{page['id']}: missing explicit confidence export fields")
            mean, _ = review.line_confidence(line)
            known += mean is not None
            unknown += mean is None
            blank += not line["text"].strip()
        counts.update(pages=1, lines=len(new_lines), knownConfidenceLines=known,
                      unknownConfidenceLines=unknown, blankLines=blank)
        per_witness = witnesses.setdefault(page["witness"], Counter())
        per_witness.update(pages=1, lines=len(new_lines), knownConfidenceLines=known,
                           unknownConfidenceLines=unknown, blankLines=blank)
        if "runReceipt" in page:
            run = review.read_json(Path(page["runReceipt"]["path"]))
            cli_hashes.add(run["cacheContext"]["cliDllSha256"])
        source = dict(pageId=page["id"], baselineSha256=review.file_hash(baseline_path),
                      confidenceOcrSha256=page["ocr"]["sha256"],
                      imageSha256=page["image"]["sha256"])
        if baseline.get("recognition") is None:
            source["baselineRunReceiptSha256"] = review.file_hash(baseline_receipt)
        sources.append(source)
    return dict(schema="lt-review-workflow-verification-v1", bundleId=bundle["bundleId"],
                baselineRoot=str(baseline_root.resolve()), counts=dict(counts),
                cliDllSha256=sorted(cli_hashes),
                implementationSha256={name: review.file_hash(Path(__file__).with_name(name))
                                      for name in ("review_queue.py", "review_queue.html",
                                                   "run_ocr.py", "verify_review_workflow.py")},
                byWitness={key: dict(value) for key, value in witnesses.items()},
                checks=dict(identicalPageImages=True, identicalRecognitionPackages=True,
                            identicalBoxesOrderAndReadings=True, explicitConfidenceFields=True,
                            sourceHashesVerified=True, physicalLeafArmsDisjoint=True,
                            completeSelectedPageSet=True,
                            referenceTextRead=False),
                sources=sources,
                humanReview="pending; no productivity, accuracy or CER claim")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bundle", type=Path, required=True)
    parser.add_argument("--baseline-ocr-root", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    try:
        bundle = review.read_json(args.bundle)
        protected = {args.bundle.resolve()}
        for page in bundle["pages"]:
            protected.add((args.baseline_ocr_root / page["witness"] / f"{page['page']}.json").resolve())
            protected.add((args.baseline_ocr_root / "_records" / page["witness"] /
                           f"{page['page']}.json").resolve())
            protected.update(Path(page[role]["path"]).resolve()
                             for role in ("image", "ocr", "layout", "runReceipt") if role in page)
        if args.output.resolve() in protected:
            raise ValueError("verification output cannot overwrite its inputs")
        result = verify(bundle, args.baseline_ocr_root)
        review.write_json(args.output, result)
        print(f"verified confidence-only rerun: {result['counts']}")
        return 0
    except (OSError, ValueError, KeyError, TypeError) as exc:
        print(f"review workflow: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
