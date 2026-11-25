#!/usr/bin/env python3
"""SL-MSS-FRAME-1: separate 12-screen/24-gated-replication driver, preflight by default.

No reference file is read, no acquisition is performed, and no model is called without
--execute. Uses the frozen replay's process/HTTP/cleanup implementation without changing
its 44x3 schema. A 90-minute campaign deadline includes the offline gate gap.
"""
from __future__ import annotations

import argparse
import base64
import datetime as dt
import hashlib
import importlib.util
import io
import json
from pathlib import Path
import signal
import sys
import time

from PIL import Image, __version__ as PILLOW_VERSION

BASE_PATH = Path(__file__).with_name("replay-source-library-lmstudio.py")
BASE_SHA256 = "561be620cc98ba78626780a72348d933d20a046637837919a7e129ea68bd2447"
if hashlib.sha256(BASE_PATH.read_bytes()).hexdigest() != BASE_SHA256:
    raise RuntimeError("Reviewed lifecycle helper changed; re-review before execution")
_spec = importlib.util.spec_from_file_location("reviewed_source_library_replay", BASE_PATH)
base = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(base)

PROTOCOL = "SL-MSS-FRAME-1"
MAX_PIXELS = 80_000_000
SOURCES = {
    "greek-iliad-1": "naturalMSS", "greek-iliad-13-idomeneus": "naturalMSS",
    "greek-hero-pneumatica-178": "print", "greek-simplicius-in-phys-150": "print",
    "blank-uniform": "blank", "blank-textured": "blank",
}


def is_sha(value):
    return isinstance(value, str) and len(value) == 64 and all(c in "0123456789abcdef" for c in value)


def stamp(value):
    parsed = dt.datetime.fromisoformat(value)
    if parsed.tzinfo is None:
        raise base.ReplayError("Campaign timestamps require an explicit timezone")
    return parsed.astimezone(dt.timezone.utc)


class FramingReplay(base.Replay):
    def __init__(self, args, commands=None, clock=time.monotonic, writer=base.atomic_json,
                 utc_now=lambda: dt.datetime.now(dt.timezone.utc)):
        super().__init__(args, commands, clock, writer)
        self.utc_now = utc_now
        self.campaign_started = utc_now()
        self.campaign_deadline = self.campaign_started + dt.timedelta(seconds=args.wall_seconds)
        self.stimuli = []
        self.screen_rows = []
        self.gate_chain = None
        self.inputs = {}
        self.selected_slots = set()
        self.eligible_slots = set()
        self.validated = False

    def pin_json(self, path, expected, maximum=2_000_000):
        if not is_sha(expected):
            raise base.ReplayError("Invalid expected SHA-256")
        return json.loads(base.read_pinned(path, expected, maximum, self.check_deadline))

    def encoded(self, path, expected, size, mime):
        if not path.is_absolute() or not path.is_file():
            raise base.ReplayError("Image must be an existing absolute local file")
        data = base.read_pinned(path, expected, base.MAX_IMAGE_BYTES, self.check_deadline)
        if len(data) != size:
            raise base.ReplayError("Image encoded length mismatch")
        good = (mime == "image/jpeg" and data.startswith(b"\xff\xd8\xff") or
                mime == "image/png" and data.startswith(b"\x89PNG\r\n\x1a\n"))
        if not good:
            raise base.ReplayError("JPEG/PNG MIME and signature mismatch")
        self.inputs[str(path)] = {"sha256": expected, "bytes": size, "mime": mime}
        return data

    def decoded(self, data, mime, width, height, expected_rgb):
        if (type(width) is not int or type(height) is not int or width <= 0 or height <= 0
                or width * height > MAX_PIXELS or not is_sha(expected_rgb)):
            raise base.ReplayError("Invalid dimensions/RGB hash or >80MP")
        image = Image.open(io.BytesIO(data))
        try:
            if image.size != (width, height) or image.format != ("JPEG" if mime == "image/jpeg" else "PNG"):
                raise base.ReplayError("Encoded dimensions/format mismatch")
            if image.mode != "RGB" or image.getexif().get(274) not in (None, 1):
                raise base.ReplayError("Protocol requires raw upright RGB; no implicit rotation/conversion")
            image.load()
            if base.digest(image.tobytes()) != expected_rgb:
                raise base.ReplayError("Decoded RGB identity mismatch")
            return image
        except BaseException:
            image.close()
            raise

    def validate_cohort(self):
        manifest = self.pin_json(self.args.cohort, self.args.cohort_sha256)
        if manifest.get("protocol") != PROTOCOL:
            raise base.ReplayError("Wrong condition-manifest protocol")
        stimuli = manifest.get("stimuli")
        if not isinstance(stimuli, list) or len(stimuli) != 12:
            raise base.ReplayError("Screen must have exactly12 stimuli")
        ids, pairs = set(), set()
        for item in stimuli:
            name, slug, condition = item.get("id"), item.get("sourceSlug"), item.get("condition")
            if (not isinstance(name, str) or not 0 < len(name) <= 100 or not name.isascii()
                    or not name.replace("-", "").replace("_", "").isalnum() or name in ids):
                raise base.ReplayError("Invalid/duplicate stimulus identity")
            if slug not in SOURCES or condition not in ("full", "roi") or (slug, condition) in pairs:
                raise base.ReplayError("Missing/duplicate or unknown source/condition")
            ids.add(name)
            pairs.add((slug, condition))
            role = SOURCES[slug]
            if item.get("role") != role or type(item.get("expectedEmpty")) is not bool or item["expectedEmpty"] != (role == "blank"):
                raise base.ReplayError("Condition role/blank contract mismatch")
            family = slug.removeprefix("blank-") if role == "blank" else None
            if item.get("blankFamily") != family:
                raise base.ReplayError("Blank family mismatch")
            if (role == "blank" and item.get("referenceSha256") is not None
                    or role != "blank" and not is_sha(item.get("referenceSha256"))):
                raise base.ReplayError("Reference hash/empty contract mismatch")
            if any(key in item for key in ("reference_text", "referenceText", "targetText", "expectedText")):
                raise base.ReplayError("Targets belong in a separate offline reference file")
            path, source_path = Path(item["path"]), Path(item["sourcePath"])
            mime = item["mime"]
            source_mime = "image/png" if role == "blank" else "image/jpeg"
            source_size = source_path.stat().st_size
            source_data = self.encoded(source_path, item["sourceSha256"], source_size, source_mime)
            data = self.encoded(path, item["sha256"], item["encodedBytes"], mime)
            transform = item.get("transform", {})
            if transform.get("type") != "integer-crop" or any(type(transform.get(k)) is not int for k in ("x0", "y0", "x1", "y1", "scaleX", "scaleY")):
                raise base.ReplayError("Transform requires explicit integer crop and unit scale")
            x0, y0, x1, y1 = (transform[k] for k in ("x0", "y0", "x1", "y1"))
            if (transform["scaleX"] != 1 or transform["scaleY"] != 1 or
                    not 0 <= x0 < x1 <= item["sourceWidth"] or not 0 <= y0 < y1 <= item["sourceHeight"]
                    or item["width"] != x1 - x0 or item["height"] != y1 - y0):
                raise base.ReplayError("Crop bounds/coordinate mapping mismatch")
            if condition == "full" and ((x0, y0, x1, y1) != (0, 0, item["sourceWidth"], item["sourceHeight"]) or item["sha256"] != item["sourceSha256"]):
                raise base.ReplayError("Full frame must preserve exact source bytes")
            if condition == "roi" and mime != "image/png":
                raise base.ReplayError("ROI must be lossless PNG")
            source_image = self.decoded(source_data, source_mime, item["sourceWidth"], item["sourceHeight"], item["sourceDecodedRgbSha256"])
            try:
                image = self.decoded(data, mime, item["width"], item["height"], item["decodedRgbSha256"])
                try:
                    crop = source_image.crop((x0, y0, x1, y1))
                    try:
                        if crop.tobytes() != image.tobytes():
                            raise base.ReplayError("Derived pixels are not the exact source crop")
                    finally:
                        crop.close()
                finally:
                    image.close()
            finally:
                source_image.close()
        if pairs != {(slug, condition) for slug in SOURCES for condition in ("full", "roi")}:
            raise base.ReplayError("Cohort does not cover all six paired cases")
        for slug in SOURCES:
            pair = [x for x in stimuli if x["sourceSlug"] == slug]
            for key in ("sourceSha256", "sourceWidth", "sourceHeight", "sourceDecodedRgbSha256", "referenceSha256"):
                if pair[0][key] != pair[1][key]:
                    raise base.ReplayError("Pair has conflicting source/reference provenance")
        self.stimuli = stimuli
        self.images = {item["id"]: item for item in stimuli}
        return manifest

    def slot(self, number, item, repetition):
        return {"slot": number, "stimulusId": item["id"], "slug": item["id"],
                "sourceSlug": item["sourceSlug"], "condition": item["condition"],
                "role": item["role"], "blankFamily": item["blankFamily"], "mime": item["mime"],
                "repetition": repetition, "stage": "screen" if repetition == 1 else "replication",
                "modelIdentifier": self.identifier, "status": "NotAttempted"}

    def admit_replication(self):
        a = self.args
        prior = self.pin_json(a.screen_plan, a.screen_plan_sha256)
        ledger = self.pin_json(a.screen_ledger, a.screen_ledger_sha256, 128_000_000)
        gate = self.pin_json(a.gate_receipt, a.gate_receipt_sha256)
        runtime = self.pin_json(a.runtime_evidence, a.runtime_evidence_sha256)
        report = self.pin_json(a.screen_score_report, gate.get("scoreReportSha256"))
        base.read_pinned(a.scorer_source, gate.get("scorerSourceSha256"), check_deadline=self.check_deadline)
        bindings = {"cohortSha256": a.cohort_sha256, "screenPlanSha256": a.screen_plan_sha256,
                    "screenLedgerSha256": a.screen_ledger_sha256, "runtimeEvidenceSha256": a.runtime_evidence_sha256}
        if gate.get("protocol") != "SL-MSS-FRAME-1-GATE-1" or gate.get("passed") is not True or gate.get("screenSlotIds") != list(range(12)):
            raise base.ReplayError("Replication requires an explicit full-screen pass receipt")
        for key, expected in bindings.items():
            if gate.get(key) != expected:
                raise base.ReplayError("Gate provenance mismatch: " + key)
        if report.get("protocol") != "SL-MSS-FRAME-1-SCORE-1" or report.get("numericalPassed") is not True or report.get("runtimeGridEvidenceVerified") is not True:
            raise base.ReplayError("Scoring report does not attest both numeric and runtime gates")
        if prior.get("protocol") != PROTOCOL or prior.get("stage") != "screen" or prior.get("cohortSha256") != a.cohort_sha256:
            raise base.ReplayError("Prior screen identity mismatch")
        for name, expected in self.fixed_parameters().items():
            if type(prior.get(name)) is not type(expected) or prior.get(name) != expected:
                raise base.ReplayError("Changed registered inference parameter: " + name)
        if (prior.get("modelKey") != a.model_key or prior.get("modelSha256") != a.model_sha256 or prior.get("projectorSha256") != a.projector_sha256
                or prior.get("plannedRequests") != 12 or not isinstance(ledger, list) or len(ledger) != 12):
            raise base.ReplayError("Screen model/denominator mismatch")
        previous_id = prior.get("identifier")
        records = runtime.get("records")
        if runtime.get("protocol") != "SL-MSS-FRAME-RUNTIME-1" or runtime.get("complete") is not True or not isinstance(records, list) or len(records) != 12:
            raise base.ReplayError("Missing complete runtime-grid evidence")
        if any(not isinstance(row, dict) or type(row.get("slot")) is not int for row in records):
            raise base.ReplayError("Invalid runtime slot indices")
        record_map = {row["slot"]: row for row in records}
        if len(record_map) != 12 or set(record_map) != set(range(12)):
            raise base.ReplayError("Runtime evidence has duplicate/missing slots")
        for key in ("cohortSha256", "screenPlanSha256", "screenLedgerSha256"):
            if runtime.get(key) != bindings[key]:
                raise base.ReplayError("Runtime evidence binding mismatch")
        raw_logs = runtime.get("rawLogs")
        if not isinstance(raw_logs, list) or not raw_logs or any(not is_sha(x.get("sha256")) for x in raw_logs):
            raise base.ReplayError("Runtime proof must identify pinned raw logs")
        for raw_log in raw_logs:
            path = Path(raw_log.get("path", ""))
            if not path.is_absolute() or not path.is_file():
                raise base.ReplayError("Runtime logs must be existing absolute pinned files")
            base.read_pinned(path, raw_log["sha256"], check_deadline=self.check_deadline)
        report_inputs = report.get("inputs", {})
        for key, expected_hash in {**bindings, "scorerSourceSha256": gate["scorerSourceSha256"]}.items():
            if report_inputs.get(key) != expected_hash:
                raise base.ReplayError("Score report input binding mismatch: " + key)
        if report.get("screenPlanned") != 12 or report.get("normalStops") != 12 or report.get("emptyBlanks") != 4:
            raise base.ReplayError("Score report screen/blank denominator mismatch")
        for index, (row, item) in enumerate(zip(ledger, self.stimuli)):
            evidence = record_map[index]
            expected = self.slot(index, item, 1)
            for key in ("slot", "stimulusId", "sourceSlug", "condition", "role", "mime", "repetition", "stage"):
                if type(row.get(key)) is not type(expected[key]) or row.get(key) != expected[key]:
                    raise base.ReplayError("Screen slot identity mismatch")
            if (row.get("status") != "Completed" or type(row.get("httpStatus")) is not int or row["httpStatus"] != 200
                    or row.get("finish_reason") != "stop" or row.get("modelIdentifier") != previous_id
                    or row.get("imageSha256") != item["sha256"] or not isinstance(row.get("raw_text"), str)):
                raise base.ReplayError("Screen has unsuccessful/unknown outcomes")
            text = row["raw_text"].strip(" \t\r\n\v\f")
            if bool(text) == item["expectedEmpty"]:
                raise base.ReplayError("Screen blank/positive output gate failed")
            payload = self.payload(previous_id, self.image_data(item))
            if base.digest(payload) != row.get("requestSha256"):
                raise base.ReplayError("Screen request hash mismatch")
            raw = base.read_pinned(a.screen_ledger.parent / "responses" / f"{index:03d}.json", row.get("responseSha256"), base.MAX_RESPONSE_BYTES, self.check_deadline)
            choice = json.loads(raw)["choices"][0]
            if choice.get("finish_reason") != "stop" or choice.get("message", {}).get("content") != row["raw_text"]:
                raise base.ReplayError("Screen raw response mismatch")
            for key, value in {"slot": index, "stimulusId": item["id"], "modelIdentifier": previous_id,
                               "imageSha256": item["sha256"], "requestSha256": row["requestSha256"]}.items():
                if type(evidence.get(key)) is not type(value) or evidence.get(key) != value:
                    raise base.ReplayError("Runtime slot/request identity mismatch")
            grid = evidence.get("grid")
            if (not isinstance(grid, list) or len(grid) != 2 or any(type(v) is not int or v <= 0 for v in grid)
                    or type(evidence.get("imageTokens")) is not int or grid[0] * grid[1] != evidence["imageTokens"]
                    or type(evidence.get("preprocessedEntries")) is not int or evidence.get("preprocessedEntries") != 1
                    or type(evidence.get("bitmapEntries")) is not int or evidence.get("bitmapEntries") != 1):
                raise base.ReplayError("Runtime token grid/entry evidence invalid")
            (self.out / "requests" / f"{index:03d}.json").write_bytes(payload)
            (self.out / "responses" / f"{index:03d}.json").write_bytes(raw)
        started, deadline = stamp(prior["campaignStartedUtc"]), stamp(prior["campaignDeadlineUtc"])
        if not 0 < (deadline - started).total_seconds() <= 5400 or deadline <= self.utc_now():
            raise base.ReplayError("Campaign allocation exhausted or invalid")
        self.campaign_started, self.campaign_deadline = started, deadline
        self.end = min(self.end, self.clock() + (deadline - self.utc_now()).total_seconds())
        self.work_end = self.end - a.cleanup_reserve_seconds
        self.check_deadline()
        self.screen_rows = ledger
        self.gate_chain = {**bindings, "gateReceiptSha256": a.gate_receipt_sha256,
                           "scoreReportSha256": gate["scoreReportSha256"], "scorerSourceSha256": gate["scorerSourceSha256"],
                           "priorModelIdentifier": previous_id, "newModelIdentifier": self.identifier}

    @staticmethod
    def fixed_parameters():
        return {"prompt": base.PROMPT, "promptSha256": base.digest(base.PROMPT.encode()), "contextLength": 32768,
                "gpu": "max", "temperature": 0, "topP": 1, "seed": 42, "maxOutputTokens": 16000,
                "requestDeadlineSeconds": 240}

    def prepare(self):
        if self.args.stage == "replication":
            # Clamp the shared campaign before any expensive decode/hash preflight.
            prior = self.pin_json(self.args.screen_plan, self.args.screen_plan_sha256)
            started, deadline = stamp(prior["campaignStartedUtc"]), stamp(prior["campaignDeadlineUtc"])
            if not 0 < (deadline - started).total_seconds() <= 5400 or deadline <= self.utc_now():
                raise base.ReplayError("Campaign allocation exhausted or invalid")
            self.campaign_started, self.campaign_deadline = started, deadline
            self.end = min(self.end, self.clock() + (deadline - self.utc_now()).total_seconds())
            self.work_end = self.end - self.args.cleanup_reserve_seconds
            self.check_deadline()
        self.validate_cohort()
        for path, expected in [(self.args.model_path, self.args.model_sha256), (self.args.projector_path, self.args.projector_sha256)]:
            base.read_pinned(path, expected, check_deadline=self.check_deadline)
            with path.open("rb") as file:
                if file.read(4) != b"GGUF":
                    raise base.ReplayError("Expected pinned GGUF model/projector")
        if self.args.stage == "replication":
            self.admit_replication()
            self.slots = self.screen_rows + [self.slot(12 + i, item, 2) for i, item in enumerate(reversed(self.stimuli))] + [self.slot(24 + i, item, 3) for i, item in enumerate(self.stimuli)]
            self.eligible_slots = set(range(12, 36))
        else:
            self.slots = [self.slot(i, item, 1) for i, item in enumerate(self.stimuli)]
            self.eligible_slots = set(range(12))
        self.selected_slots = set(range(len(self.slots)))
        self.validated = True
        plan = {"protocol": PROTOCOL, "stage": self.args.stage, "identifier": self.identifier,
                "plannedRequests": len(self.slots), "eligibleThisStage": sorted(self.eligible_slots),
                "maximumCampaignRequests": 36, "campaignStartedUtc": self.campaign_started.isoformat(),
                "campaignDeadlineUtc": self.campaign_deadline.isoformat(), "cleanupReserveSeconds": 120,
                "cohortSha256": self.args.cohort_sha256, "stimuli": self.stimuli, "slots": self.slots,
                "gateChain": self.gate_chain, **self.fixed_parameters(),
                "modelKey": self.args.model_key, "modelSha256": self.args.model_sha256,
                "projectorSha256": self.args.projector_sha256, "endpoint": base.ENDPOINT,
                "runnerSha256": base.digest(Path(__file__).read_bytes()), "lifecycleHelperSha256": BASE_SHA256,
                "pillowVersion": PILLOW_VERSION, "pythonVersion": sys.version,
                "arguments": {k: str(v) if isinstance(v, Path) else v for k, v in vars(self.args).items()},
                "limits": {"encodedBytes": base.MAX_IMAGE_BYTES, "pixels": MAX_PIXELS, "responseBytes": base.MAX_RESPONSE_BYTES},
                "projectorSelection": "Hash pinned; actual daemon projector binding requires independent retained log evidence"}
        if not self.save("plan.json", plan) or not self.save("attempts.json", self.slots):
            raise base.ReplayError("Required preflight receipt failure")
        if self.args.execute:
            if not self.args.lms.is_absolute() or not self.args.curl.is_absolute():
                raise base.ReplayError("Absolute trusted executable paths required")
            if not self.save("executables.json", {str(p): base.digest(p.read_bytes()) for p in (self.args.lms, self.args.curl)}):
                raise base.ReplayError("Executable provenance receipt failure")
        if self.receipt_errors:
            raise base.ReplayError("Preflight receipt failure")

    def image_data(self, item):
        return self.encoded(Path(item["path"]), item["sha256"], item["encodedBytes"], item["mime"])

    def payload(self, identifier, data):
        mime = "image/png" if data.startswith(b"\x89PNG\r\n\x1a\n") else "image/jpeg"
        body = {"model": identifier, "messages": [{"role": "user", "content": [
            {"type": "text", "text": base.PROMPT}, {"type": "image_url", "image_url": {"url": "data:" + mime + ";base64," + base64.b64encode(data).decode("ascii")}}]}],
                "temperature": 0, "top_p": 1, "seed": 42, "max_tokens": 16000, "stream": False}
        return json.dumps(body, separators=(",", ":")).encode()

    def run(self):
        self.out.mkdir(parents=True, exist_ok=False)
        (self.out / "requests").mkdir()
        (self.out / "responses").mkdir()
        error = None
        try:
            self.prepare()
            if self.args.execute:
                if self.loaded():
                    raise base.ReplayError("Service not idle; foreign models untouched")
                self.load_attempted = True
                self.command([str(self.args.lms), "load", self.args.model_key, "--context-length", "32768", "--gpu", "max", "--identifier", self.identifier, "--ttl", "900"], 120)
                loaded = self.loaded()
                owned = [x for x in loaded if x.get("identifier") == self.identifier]
                if len(owned) != 1:
                    raise base.ReplayError("Owned model admission not verified")
                path = Path(owned[0].get("path", ""))
                path = path if path.is_absolute() else self.args.lms_model_root / path
                if path.resolve() != self.args.model_path.resolve() or not owned[0].get("vision") or owned[0].get("contextLength") != 32768:
                    raise base.ReplayError("Loaded model path/vision/context mismatch")
                if not self.save("service-loaded.json", loaded):
                    raise base.ReplayError("Loaded-service receipt failure; no inference")
                for row in self.slots:
                    if row["slot"] not in self.eligible_slots:
                        continue
                    # Reserve a full request interval at admission. Snapshot/payload preparation
                    # still consumes campaign time; the inherited hard cap never exceeds240s.
                    if self.remaining() < 240:
                        raise base.ReplayError("Insufficient full request deadline before cleanup reserve")
                    began = self.clock()
                    try:
                        self.request(row)
                    except BaseException as failure:
                        row.update(status="Failed", error=type(failure).__name__ + ": " + str(failure))
                        raise
                    finally:
                        row["elapsedSeconds"] = self.clock() - began
                        if not self.save("attempts.json", self.slots):
                            raise base.ReplayError("Attempt receipt failure; no further dispatch")
        except BaseException as failure:
            error = type(failure).__name__ + ": " + str(failure)
        finally:
            # Physical cleanup comes before final receipt I/O, and its own writer errors cannot skip unload.
            cleanup = self.cleanup()
            if self.validated:
                self.save("attempts.json", self.slots)
            else:
                self.save("preflight-refusal.json", {"error": error, "noLedgerAdmitted": True})
        closure = self.validated
        if self.validated:
            try:
                for path, item in self.inputs.items():
                    base.read_pinned(Path(path), item["sha256"], base.MAX_IMAGE_BYTES)
            except BaseException as failure:
                closure, error = False, error or type(failure).__name__ + ": " + str(failure)
        normal = all(row["status"] == "Completed" for row in self.slots)
        success = (error is None and closure and not self.receipt_errors and cleanup.get("verified")
                   and (not self.load_attempted or cleanup.get("unloadSucceeded"))
                   and (not self.args.execute or normal))
        summary = {"protocol": PROTOCOL, "stage": self.args.stage, "success": bool(success), "error": error,
                   "execute": self.args.execute, "plannedRequests": 12 if self.args.stage == "screen" else 36,
                   "maximumCampaignRequests": 36, "admittedSlotRecords": len(self.slots) if self.validated else 0, "statusCounts": {s: sum(x["status"] == s for x in self.slots) for s in sorted({x["status"] for x in self.slots})},
                   "elapsedThisProcessSeconds": self.clock() - self.started,
                   "campaignDeadlineUtc": self.campaign_deadline.isoformat(), "cleanup": cleanup,
                   "inputClosureVerified": closure, "receiptErrors": self.receipt_errors,
                   "numericOrRuntimeGatePassed": self.gate_chain is not None,
                   "note": "Screen completion does not authorize replication; requires separate pinned offline numeric/runtime gate"}
        saved = self.save("summary.json", summary)
        return 0 if success and saved else 1


def arguments(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("cohort", "out", "model-path", "projector-path"):
        parser.add_argument("--" + name, type=Path, required=True)
    for name in ("cohort-sha256", "model-sha256", "projector-sha256"):
        parser.add_argument("--" + name, required=True)
    parser.add_argument("--stage", choices=["screen", "replication"], default="screen")
    parser.add_argument("--execute", action="store_true")
    parser.add_argument("--model-key", default="qwen3-vl-8b-instruct")
    parser.add_argument("--lms", type=Path, default=Path.home()/".lmstudio/bin/lms")
    parser.add_argument("--curl", type=Path, default=Path("/usr/bin/curl"))
    parser.add_argument("--lms-model-root", type=Path, default=Path.home()/".lmstudio/models")
    parser.add_argument("--wall-seconds", type=float, default=5400)
    for name in ("screen-plan", "screen-ledger", "gate-receipt", "runtime-evidence", "screen-score-report", "scorer-source"):
        parser.add_argument("--" + name, type=Path)
    for name in ("screen-plan-sha256", "screen-ledger-sha256", "gate-receipt-sha256", "runtime-evidence-sha256"):
        parser.add_argument("--" + name)
    args = parser.parse_args(argv)
    if not 120 < args.wall_seconds <= 5400:
        parser.error("Campaign wall allocation must be >120 and <=5400 seconds")
    args.cleanup_reserve_seconds, args.request_seconds = 120, 240
    required = ("screen_plan", "screen_ledger", "gate_receipt", "runtime_evidence", "screen_score_report", "scorer_source", "screen_plan_sha256", "screen_ledger_sha256", "gate_receipt_sha256", "runtime_evidence_sha256")
    if args.stage == "replication" and any(getattr(args, name) is None for name in required):
        parser.error("Replication requires all pinned screen/gate/runtime/scorer inputs")
    if args.stage == "screen" and any(getattr(args, name) is not None for name in required):
        parser.error("Screen does not consume prior gates or ledgers")
    for name, value in vars(args).items():
        if name.endswith("sha256") and value is not None and not is_sha(value):
            parser.error("Digests must be lowercase SHA-256")
    return args


def main(argv=None):
    args = arguments(argv)
    previous = signal.getsignal(signal.SIGTERM)
    interrupted = False
    def terminate(number, frame):
        nonlocal interrupted
        if not interrupted:
            interrupted = True
            raise base.ReplayError("Termination signal " + str(number))
    signal.signal(signal.SIGTERM, terminate)
    try:
        return FramingReplay(args).run()
    finally:
        signal.signal(signal.SIGTERM, previous)


if __name__ == "__main__":
    raise SystemExit(main())
