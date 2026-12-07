# Copyright (c) 2026 John Baima. SPDX-License-Identifier: Apache-2.0
"""Verify the stock archive and the December 6–7 comparisons from this directory."""

import hashlib
import json
from pathlib import Path, PurePosixPath
import subprocess
import sys
from tempfile import TemporaryDirectory
from zipfile import ZipFile


REPORT = Path(__file__).resolve().parent
COUNTS = "CSNTM-LeviathanText-Neon-2026-12-04-counts.json"
STOCK = "Stock-Kraken-comparison-evidence.zip"
GEOMETRY = "December-6-CSNTM-layout-evidence.zip"
NUMERIC = "December-6-CSNTM-numeric-evidence.zip"
WORKFLOW = "December-6-CSNTM-workflow-evidence.zip"
FOLLOWUP = "December-7-CSNTM-evidence.zip"
GUARDED_BASELINE = "Vienna-guarded-baseline-qualification-counts.json"
SUPPLEMENTS = {
    GEOMETRY: "verify_leading.py",
    NUMERIC: "verify_pages.py",
    WORKFLOW: "verify.py",
}


def verify_archive(name, expected, verifier=None):
    archive = REPORT / name
    digest = hashlib.sha256()
    with archive.open("rb") as source:
        for block in iter(lambda: source.read(1024 * 1024), b""):
            digest.update(block)
    actual = digest.hexdigest()
    if actual != expected:
        raise ValueError(f"{name} SHA-256 mismatch. Expected {expected}, found {actual}.")
    print(name, actual, flush=True)
    if verifier:
        with TemporaryDirectory(prefix="csntm-evidence-") as directory, ZipFile(archive) as bundle:
            names = bundle.namelist()
            if len(names) != len(set(names)):
                raise ValueError("The evidence archive contains duplicate entry names.")
            for name in names:
                entry = PurePosixPath(name)
                if entry.is_absolute() or ".." in entry.parts or "\\" in name:
                    raise ValueError(f"Unsafe ZIP entry {name!r}.")
                if archive.name == FOLLOWUP and entry.as_posix() != name:
                    raise ValueError(f"Noncanonical ZIP entry {name!r}.")
            bundle.extractall(directory)
            if archive.name == GEOMETRY:
                if "verify_ablation.py" in bundle.namelist():
                    verifier = "verify_ablation.py"
                elif "verify_contrast.py" in bundle.namelist():
                    verifier = "verify_contrast.py"
                elif "verify_dense.py" in bundle.namelist():
                    verifier = "verify_dense.py"
                elif "verify_calibration.py" in bundle.namelist():
                    verifier = "verify_calibration.py"
                elif "verify_extension.py" in bundle.namelist():
                    verifier = "verify_extension.py"
            if archive.name == NUMERIC:
                if "verify_mark_profile.py" in bundle.namelist():
                    verifier = "verify_mark_profile.py"
                elif "verify_vienna_recheck.py" in bundle.namelist():
                    verifier = "verify_vienna_recheck.py"
                elif "verify_alexandrinus.py" in bundle.namelist():
                    verifier = "verify_alexandrinus.py"
                elif "verify_sinaiticus.py" in bundle.namelist():
                    verifier = "verify_sinaiticus.py"
                elif "verify_transfer.py" in bundle.namelist():
                    verifier = "verify_transfer.py"
                elif "verify_spacing.py" in bundle.namelist():
                    verifier = "verify_spacing.py"
                elif "verify_bezae.py" in bundle.namelist():
                    verifier = "verify_bezae.py"
            if archive.name == WORKFLOW and "verify_continuation.py" in bundle.namelist():
                verifier = "verify_continuation.py"
            runtime = [sys.executable, "-I"] if archive.name == FOLLOWUP else [sys.executable]
            subprocess.run([*runtime, verifier], cwd=directory, check=True)


def verify_basel_replay(basel):
    folios = basel["perFolio"]
    if len(folios) != basel["folios"]:
        raise ValueError("The Basel replay folio count does not match.")
    for arm in ("baseline", "combined"):
        for route in ("optical", "edition"):
            inputs = [folio[arm][route] for folio in folios.values()]
            recorded = basel["scores"][arm][route]
            for counter in ("edits", "referenceScalars"):
                if sum(item[counter] for item in inputs) != recorded[counter]:
                    raise ValueError(f"The Basel {arm}/{route} {counter} does not match.")
    print(f"Recomputed four Basel edit totals across {len(folios)} folio sides.")


def verify_current_summary(report):
    with ZipFile(REPORT / GEOMETRY) as bundle:
        geometry = json.loads(bundle.read("ga053-geometry.json"))
        staggered = json.loads(bundle.read("ga460-geometry.json"))
        leading = json.loads(bundle.read("ga053-leading.json"))
        prospective = json.loads(bundle.read("ga053-further-sides.json")) if "ga053-further-sides.json" in bundle.namelist() else None
        calibration = (json.loads(bundle.read("ga053-local-calibration.json"))
                       if "ga053-local-calibration.json" in bundle.namelist() else None)
        dense = json.loads(bundle.read("ga053-dense-247.json")) if "ga053-dense-247.json" in bundle.namelist() else None
        contrast = (json.loads(bundle.read("ga053-native-contrast.json"))
                    if "ga053-native-contrast.json" in bundle.namelist() else None)
        recovery = (json.loads(bundle.read("ga053-line-recovery-ablation.json"))
                    if "ga053-line-recovery-ablation.json" in bundle.namelist() else None)
    if report["ga460Staggered"] != staggered["totals"]:
        raise ValueError("The GA 460 position or reading-order totals do not match the evidence.")
    if report["ga053LeadingRows"] != leading["totals"]:
        raise ValueError("The GA 053 leading-row position and reading-order totals do not match the evidence.")
    if report.get("ga053Through245") != (prospective["combination"] if prospective else None):
        raise ValueError("The pooled GA 053 counts through folio 245 do not match the evidence.")
    if report.get("ga053LocalCalibration") != (calibration["totals"] if calibration else None):
        raise ValueError("The witness-calibrated GA 053 geometry counts do not match the evidence.")
    if report.get("ga053DenseBodyRows") != (dense["totals"] if dense else None):
        raise ValueError("The dense GA 053 body counts do not match the evidence.")
    if report.get("ga053NativeContrast") != (
        {name: contrast[name] for name in ("totalsByCohort", "pooled", "mountedExact", "ordinaryOldBuildGeometryExact")}
        if contrast else None
    ):
        raise ValueError("The GA 053 contrast and browser counts do not match the evidence.")
    if report.get("ga053ColumnRecoveryAblation") != (
        {"layoutTotals": recovery["totals"], "sameSinaiticusReadingRuns": len(recovery["sinaiticusReadings"])}
        if recovery else None
    ):
        raise ValueError("The GA 053 and Sinaiticus line-recovery results do not match the evidence.")
    totals = {(row["arm"], row["cap"]): row for row in geometry["pooledComparisons"]
              if row["panel"] == "all-twelve"}
    ga053 = report["ga053TwelveSides"]
    stock = next(row for (arm, _), row in totals.items() if arm == "stock")
    if (stock["marks"], stock["positional"], stock["ordered"]) != (
        ga053["marks"], ga053["stockPosition"], ga053["stockOrder"],
    ):
        raise ValueError("The GA 053 stock totals do not match the evidence.")
    for arm, prefix in (("ordinary", "localAutomaticAt"), ("recovery", "localWithRecoveryAt")):
        for cap in (900000, 12000000):
            row = totals[arm, cap]
            if row["positional"] != ga053[f"{prefix}{cap}"]:
                raise ValueError(f"The GA 053 {arm} total at {cap} pixels does not match the evidence.")

    with ZipFile(REPORT / NUMERIC) as bundle:
        numeric = json.loads(bundle.read("claims.json"))
        vienna_folds = json.loads(bundle.read("vienna-folds.json"))
        vienna_pages = json.loads(bundle.read("vienna-pages.json"))
        bezae = json.loads(bundle.read("bezae-heldout.json")) if "bezae-heldout.json" in bundle.namelist() else None
        spacing = json.loads(bundle.read("bezae-spacing.json")) if "bezae-spacing.json" in bundle.namelist() else None
        transfer = (json.loads(bundle.read("bezae-locked-transfer.json"))
                    if "bezae-locked-transfer.json" in bundle.namelist() else None)
        sinaiticus = (json.loads(bundle.read("sinaiticus-layout-contrast.json"))
                      if "sinaiticus-layout-contrast.json" in bundle.namelist() else None)
        alexandrinus = (json.loads(bundle.read("alexandrinus-layout-contrast.json"))
                       if "alexandrinus-layout-contrast.json" in bundle.namelist() else None)
        vienna_recheck = (json.loads(bundle.read("vienna-recheck.json"))
                         if "vienna-recheck.json" in bundle.namelist() else None)
        mark_profile = (json.loads(bundle.read("combining-mark-profile.json"))["total"]
                        if "combining-mark-profile.json" in bundle.namelist() else None)
    if report["viennaHeldOutFullPages"] != vienna_pages:
        raise ValueError("The Vienna held-out full-page CER totals do not match the evidence.")
    if report.get("bezaeEarlierHeldOut") != bezae:
        raise ValueError("The earlier Bezae supplied-line or full-page totals do not match the evidence.")
    if report.get("bezaeLocalSpacing") != spacing:
        raise ValueError("The Bezae local edition-spacing results do not match the evidence.")
    if report.get("bezaeLockedTransfer") != transfer:
        raise ValueError("The Bezae locked optical and spacing transfer results do not match the evidence.")
    if report.get("sinaiticusLocalContrast") != sinaiticus:
        raise ValueError("The Sinaiticus contrast OCR results do not match the evidence.")
    if report.get("alexandrinusLocalContrast") != alexandrinus:
        raise ValueError("The Alexandrinus contrast OCR results do not match the evidence.")
    if report.get("viennaWidthAndFitRecheck") != vienna_recheck:
        raise ValueError("The Vienna width and larger-fit recheck totals do not match the evidence.")
    if report.get("combiningMarkProfile") != mark_profile:
        raise ValueError("The full-page combining mark counts do not match the evidence.")
    folded = report["viennaPhysicalLeafOut"]
    if folded["totals"] != vienna_folds["totals"] or folded["perLeaf"] != [
        {"leaf": fold["leaf"], **fold["totals"]} for fold in vienna_folds["folds"]
    ]:
        raise ValueError("The Vienna per-leaf CER totals do not match the evidence.")
    vat = numeric["vaticanPrivateAdaptationAndBody"]
    supplied = report["privateVaticanAdaptation"]
    for panel, name in (("sevenPublisherTest", "pairedSeven"), ("threeFreshPublisherTest", "freshThreeLocalOnly")):
        row, claim = supplied[panel], vat["suppliedLines"][name]
        if (row["rows"], row["referenceScalars"], row["strictEdits"]) != (
            claim["referenceLines"], claim["referenceScalars"], claim["edits"],
        ):
            raise ValueError(f"The Vatican {panel} supplied-line totals do not match the evidence.")

    body = report["vaticanBodyComparison"]
    ordinary = vat["initialBody"]["ordinary"]
    recovery = vat["initialBody"]["optIn"][vat["initialBody"]["primaryOptIn"]]
    fresh = vat["prospectiveBody"]["byFolio"]["306r"]
    if body["initialReferenceScalars"] != ordinary["referenceScalars"]:
        raise ValueError("The initial Vatican body reference size does not match the evidence.")
    for arm, edits in ordinary["edits"].items():
        if body["initialOrdinaryAndStock"][arm]["strictEdits"] != edits:
            raise ValueError(f"The ordinary Vatican body score for {arm} does not match the evidence.")
    for arm in ("published", "vat-adapted"):
        if body["initialRecovered"][arm]["strictEdits"] != recovery["edits"][arm]:
            raise ValueError(f"The recovered Vatican body score for {arm} does not match the evidence.")
    if body["fresh306r"]["referenceScalars"] != fresh["referenceScalars"] or any(
        body["fresh306r"]["modesInRecordedOrder"][arm]["strictEdits"] != edits for arm, edits in fresh["edits"].items()
    ):
        raise ValueError("The prospective Vatican body totals do not match the evidence.")
    slope = numeric["inkSlopeReplay"]["pooledVatican"]
    for panel, row in report["vaticanInkSlopeReplay"]["initialResults"].items():
        claim = slope[panel]
        if row["scalars"] != claim["referenceScalars"] or row["unchangedStockEdits"] != claim["edits"]["stock"]:
            raise ValueError(f"The {panel} ink-slope reference or stock score does not match the evidence.")
        for arm in ("published", "vat-adapted"):
            if any(row[arm][mode] != claim["edits"][f"{arm}-{mode}"] for mode in ("ordinary", "inkSlope")):
                raise ValueError(f"The {panel} ink-slope score for {arm} does not match the evidence.")
    if (report["newNeonRequests"], report["newNeonUsd"]) != (numeric["neonRequests"], numeric["neonUsd"]):
        raise ValueError("The Neon usage totals do not match the evidence.")
    with ZipFile(REPORT / WORKFLOW) as bundle:
        workflow = json.loads(bundle.read("claims.json"))
        if "verify_continuation.py" in bundle.namelist():
            audits = {name: json.loads(bundle.read(f"{name}.json"))
                      for name in ("continuation-236m", "near-vertical-165m")}
            if report["continuationIndependentAudits"] != audits:
                raise ValueError("The continuation endurance summaries do not match the evidence.")
            export = json.loads(bundle.read("new-layout-page-export.json"))
            if report["registeredPageExportAfterLayout"] != export:
                raise ValueError("The registered PAGE export after new layout does not match the evidence.")
            for field, name in {
                "publisherIiifIntake": "publisher-iiif-intake.json",
                "preparedDiplomaticBatch": "batch-prepared-normal.json",
                "preparedDiplomaticLostResponse": "batch-prepared-lost-response.json",
                "batchDiplomaticEndurance": "batch-endurance-150m.json",
                "batchIndexedEndurance": "batch-indexed-78m.json",
                "batchServiceLatency": "batch-service-latency.json",
                "batchMountedLatency": "batch-mounted-latency.json",
                "offlineStrictCerPerformance": "offline-strict-cer-performance.json",
                "offlineStrictCerParity": "offline-strict-cer-parity.json",
                "stockContrastPageHandoff": "contrast-stock-page-receipt.json",
                "contrastWorkflowEndurance": "contrast-endurance-60m.json",
                "contrastWorkflowReadOnlyAudit": "contrast-read-only-audit.json",
                "mountedColumnPreview": "column-preview-qualification.json",
                "columnPreviewConcurrency": "column-preview-concurrent-workflow.json",
                "columnPreviewEndurance": "preview-endurance-50m.json",
                "columnPreviewReadOnlyAudit": "preview-read-only-audit.json",
            }.items():
                if report[field] != json.loads(bundle.read(name)):
                    raise ValueError(f"The {field} report counts do not match the workflow evidence.")
        elif report["continuationIndependentAudits"]:
            raise ValueError("The continuation audit archive is missing.")
    for label in ("before", "after"):
        mounted = workflow["mountedBrowser"]["latestEditor"][label]
        report_values = report["largeCollectionView"]["matchedPageEditor"]
        if (mounted["medianProjectJsonBytes"], mounted["medianVisibleMs"], mounted["trials"]) != (
            report_values[f"{label}ProjectPayloadBytes"], report_values[f"{label}VisibleMilliseconds"], report_values["browserTrials"],
        ):
            raise ValueError(f"The {label} mounted page editor results do not match the evidence.")
    handoff = workflow["mountedHandoffEndurance"]
    terminal = report["combinedBrowserEndurance"]
    if (handoff["rounds"], handoff["nativeLineChecks"], handoff["standardPageSchemas"]) != (
        terminal["rounds"], terminal["exactNativeLineChecks"], terminal["standardPagesSchemaValidated"],
    ):
        raise ValueError("The mounted PAGE export results do not match the evidence.")
    print("Cross-checked the geometry, Vatican, mounted workflow and Neon totals against the verified bundles.")


def verify_followup(record):
    if record["evidenceName"] != FOLLOWUP:
        raise ValueError("The December 7 evidence archive name does not match.")
    verify_archive(FOLLOWUP, record["evidenceSha256"], "verify.py")
    with ZipFile(REPORT / FOLLOWUP) as bundle:
        evidence_summary = bundle.read("summary.json")
    if hashlib.sha256(evidence_summary).hexdigest() != record["summarySha256"]:
        raise ValueError("The December 7 evidence summary checksum does not match.")
    checked = json.loads(evidence_summary)
    if checked["completedTerminalRun"] is not True:
        raise ValueError("The December 7 evidence archive has an unfinished trial.")
    expected_runs = {
        "contrastPreview", "registeredLocalOcr", "integratedVienna", "sourceBoundVienna",
        "finalContextVienna", "continuedContextVienna", "parallelContextVienna", "sourceArchiveIntake",
    }
    if set(checked["endurance"]) != expected_runs:
        raise ValueError("The December 7 evidence must cover all eight completed endurance runs.")
    if checked != record["summary"]:
        raise ValueError("The report totals differ from the verified December 7 evidence.")


def verify_guarded_baseline(record, stock_hash):
    if record["evidenceName"] != GUARDED_BASELINE:
        raise ValueError("The Vienna guarded baseline evidence name does not match.")
    payload = (REPORT / GUARDED_BASELINE).read_bytes()
    if hashlib.sha256(payload).hexdigest() != record["evidenceSha256"]:
        raise ValueError("The Vienna guarded baseline evidence checksum does not match.")
    evidence = json.loads(payload)
    unseen = evidence["unseen"]
    arms = ("scalars", "baseline", "guarded", "stock")
    rows = unseen["rows"]
    reference_rows = [("r03", 132), ("r04", 135), ("r05", 125), ("r06", 127), ("r07", 130)]
    if unseen["folio"] != record["folio"] or record["folio"] != "84r" or [
        (row["id"], row["scalars"]) for row in rows
    ] != reference_rows:
        raise ValueError("The frozen Vienna f. 84r scoring scope does not match.")
    totals = {key: sum(row[key] for row in rows) for key in arms}
    totals.update(
        lines=len(rows),
        retriedCrops=sum(row["retry"] is not None for row in rows),
        improved=sum(row["guarded"] < row["baseline"] for row in rows),
        regressed=sum(row["guarded"] > row["baseline"] for row in rows),
    )
    if totals != unseen["totals"] or totals != record["unseen"]:
        raise ValueError("The Vienna f. 84r report totals differ from the verified rows.")
    if any(
        (row["retry"] is None) != (row["originalCropSha256"] == row["guardedCropSha256"])
        for row in rows
    ):
        raise ValueError("A Vienna crop checksum contradicts the reported retry.")
    regression = {}
    for side, sample in evidence["regression"].items():
        regression[side] = {key: sum(row[key] for row in sample["rows"]) for key in arms}
        if regression[side] != sample["totals"]:
            raise ValueError(f"The Vienna regression totals do not match for {side}.")
    if regression != record["regression"] or set(regression) != {"0094r", "0094v"}:
        raise ValueError("The Vienna regression report totals differ from the verified rows.")

    inputs, runtime = evidence["stockInputs"], evidence["stockRuntime"]
    for receipt, digest in (
        (inputs, runtime["inputReceiptSha256"]), (runtime, evidence["stockRuntimeReceiptSha256"]),
    ):
        serialized = (json.dumps(receipt, indent=2) + "\n").encode("utf-8")
        if hashlib.sha256(serialized).hexdigest() != digest:
            raise ValueError("The Vienna stock receipt checksum does not match.")
    matched, = runtime["stockResults"]
    if (
        evidence["stockArchiveSha256"] != stock_hash
        or runtime["unchangedStockArchiveSha256"] != stock_hash
        or inputs["photoSha256"] != unseen["imageSha256"]
        or inputs["pageSha256"] != unseen["pageSha256"]
        or inputs["freezeSha256"] != unseen["freezeSha256"]
        or runtime["runtimeSha256"] != inputs["expectedRuntimeSha256"]
        or matched["outputSha256"] != unseen["stockOutputSha256"]
        or inputs["scopes"] != ["matched"]
        or matched["scope"] != "matched"
        or any(matched[key] != len(rows) for key in ("lines", "exactSourceLineIds", "exactPolygons", "exactBaselines"))
    ):
        raise ValueError("The Vienna stock comparison did not verify against the frozen matched geometry.")
    if any((record["neonUsd"], evidence["neonUsd"], evidence["newNeonCalls"],
            inputs["hostedRequests"], runtime["hostedRequests"], runtime["neonUsd"])):
        raise ValueError("The Vienna run contains unexpected hosted inference or spend.")
    print(GUARDED_BASELINE, record["evidenceSha256"], flush=True)
    print("Cross-checked the Vienna supplied-line counts, stock runtime and zero-credit run.")


def main():
    counts = json.loads((REPORT / COUNTS).read_bytes())
    stock = counts["offlineOrdinaryCliTransfer"]["checks"]["stockReadOnlyRescore"]
    verify_archive(STOCK, stock["archivedEvidenceZipSha256"])

    december = counts["offlineDecemberSixHourRun"]
    for name, verifier in SUPPLEMENTS.items():
        verify_archive(name, december["supplementaryEvidence"][name], verifier)
    verify_basel_replay(december["baselFrozenGeometryReplay"])
    verify_current_summary(december)
    if "decemberSevenCompetitiveFollowUp" in counts:
        verify_followup(counts["decemberSevenCompetitiveFollowUp"])
    if "viennaGuardedBaselineRetry" in counts:
        verify_guarded_baseline(counts["viennaGuardedBaselineRetry"], stock["archivedEvidenceZipSha256"])


if __name__ == "__main__":
    main()
