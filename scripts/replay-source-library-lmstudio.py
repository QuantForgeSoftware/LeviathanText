#!/usr/bin/env python3
"""Pinned local-input replay. Default is preflight only; --execute admits model calls.

Never reads reference files. No acquisition, credentials, redirects, retries, or
server termination. Hard child deadlines do not guarantee daemon-side cancellation
or cleanup after this process is killed; inspect cleanup.json before claiming success.
"""
from __future__ import annotations

import argparse
import base64
import copy
import datetime as dt
import hashlib
import json
import os
from pathlib import Path
import signal
import subprocess
import sys
import tempfile
import time
import uuid

ENDPOINT = "http://127.0.0.1:1234/v1/chat/completions"
PROMPT = ("Transcribe ALL text visible in this image using the appropriate Unicode script. "
          "Output ONLY the raw text. No commentary, no translation, no labels, no markdown.")
MAX_IMAGE_BYTES = 40_000_000
MAX_RESPONSE_BYTES = 10_000_000
MAX_LOG_BYTES = 1_048_576


class ReplayError(Exception):
    pass


def utc():
    return dt.datetime.now(dt.timezone.utc).isoformat()


def digest(data):
    return hashlib.sha256(data).hexdigest()


def atomic_json(path, value):
    temporary = path.with_suffix(path.suffix + ".tmp")
    temporary.write_text(json.dumps(value, indent=2, ensure_ascii=False) + "\n")
    temporary.replace(path)


def read_pinned(path, expected, maximum=None, check_deadline=lambda: None):
    """One handle: hash the exact returned bytes; never trust a prior stat/check."""
    data = bytearray()
    h = hashlib.sha256()
    with path.open("rb") as source:
        while True:
            check_deadline()
            block = source.read(1024 * 1024)
            if not block:
                break
            h.update(block)
            if maximum is not None:
                if len(data) + len(block) > maximum:
                    raise ReplayError("Input exceeds declared bound: " + path.name)
                data.extend(block)
    if h.hexdigest() != expected:
        raise ReplayError("Input SHA-256 mismatch: " + path.name)
    return bytes(data) if maximum is not None else None


class Commands:
    """Bounded direct children in distinct owned process groups; never shell commands."""
    def run(self, argv, timeout):
        if timeout <= 0:
            raise ReplayError("Deadline exhausted before dispatch")
        started = time.monotonic()
        with tempfile.TemporaryFile() as out, tempfile.TemporaryFile() as err:
            child = subprocess.Popen(argv, stdin=subprocess.DEVNULL, stdout=out,
                                     stderr=err, start_new_session=True)
            failure = None
            try:
                while child.poll() is None:
                    if time.monotonic() - started >= timeout:
                        failure = "command-deadline"
                        break
                    if os.fstat(out.fileno()).st_size > MAX_LOG_BYTES or os.fstat(err.fileno()).st_size > MAX_LOG_BYTES:
                        failure = "command-log-cap"
                        break
                    time.sleep(min(.025, max(.001, timeout - (time.monotonic() - started))))
            finally:
                # Reap this exact process group even if the group leader exited first.
                try:
                    os.killpg(child.pid, signal.SIGTERM)
                except ProcessLookupError:
                    pass
                try:
                    child.wait(timeout=1)
                except subprocess.TimeoutExpired:
                    pass
                try:
                    os.killpg(child.pid, signal.SIGKILL)
                except ProcessLookupError:
                    pass
                child.wait(timeout=1)
            out.seek(0)
            err.seek(0)
            stdout, stderr = out.read(MAX_LOG_BYTES + 1), err.read(MAX_LOG_BYTES + 1)
            if len(stdout) > MAX_LOG_BYTES or len(stderr) > MAX_LOG_BYTES:
                failure = failure or "command-log-cap"
            result = {"argv": list(argv), "exitCode": child.returncode,
                      "elapsedSeconds": time.monotonic() - started,
                      "stdout": stdout[:MAX_LOG_BYTES].decode("utf-8", "replace"),
                      "stderr": stderr[:MAX_LOG_BYTES].decode("utf-8", "replace"),
                      "failure": failure}
            return result


class Replay:
    def __init__(self, args, commands=None, clock=time.monotonic, writer=atomic_json):
        self.args, self.commands, self.clock, self.writer = args, commands or Commands(), clock, writer
        self.started = clock()
        self.end = self.started + args.wall_seconds
        self.work_end = self.end - args.cleanup_reserve_seconds
        self.identifier = "lt-source-library-" + uuid.uuid4().hex
        self.slots, self.receipt_errors, self.command_receipts = [], [], []
        self.load_attempted = False
        self.resume_chain = None
        self.resume_validated = False
        self.selected_slots = set(range(132))
        self.origins = None
        self.eligible_slots = set()
        self.out = args.out

    def remaining(self, cleanup=False):
        return (self.end if cleanup else self.work_end) - self.clock()

    def check_deadline(self):
        if self.remaining() <= 0:
            raise ReplayError("Work deadline exhausted; cleanup reserve retained")

    def save(self, name, value):
        try:
            self.writer(self.out / name, value)
            return True
        except Exception as error:
            self.receipt_errors.append({"file": name, "errorType": type(error).__name__})
            return False

    def command(self, argv, cap, cleanup=False):
        result = self.commands.run(argv, min(cap, self.remaining(cleanup)))
        self.command_receipts.append(result)
        recorded = self.save("commands.json", self.command_receipts)
        if not recorded and not cleanup:
            raise ReplayError("Command receipt failure; no further dispatch")
        if result.get("failure"):
            raise ReplayError(result["failure"])
        if result["exitCode"] != 0:
            raise ReplayError("Command failed with exit " + str(result["exitCode"]))
        return result

    def loaded(self, cleanup=False):
        result = self.command([str(self.args.lms), "ps", "--json"], 20, cleanup)
        value = json.loads(result["stdout"])
        if not isinstance(value, list):
            raise ReplayError("Invalid loaded-model listing")
        return value

    def prepare(self):
        a = self.args
        if a.only_script is not None and not a.scope_reason:
            raise ReplayError("Script selection requires an explicit scope reason")
        pages_bytes = read_pinned(a.pages, a.pages_sha256, 2_000_000, self.check_deadline)
        pages = [json.loads(line) for line in pages_bytes.decode("utf-8").splitlines()]
        if len(pages) != 44:
            raise ReplayError("Expected exactly 44 page manifest entries")
        if len({p["slug"] for p in pages}) != 44:
            raise ReplayError("Duplicate page slug")
        for page in pages:
            slug = page["slug"]
            if not isinstance(slug, str) or not slug.replace("-", "").isascii() or not slug.replace("-", "").isalnum():
                raise ReplayError("Invalid page slug")
        pages.sort(key=lambda p: (p["script"] != "greek", p["slug"]))
        self.slots = [{"slot": rep * 44 + index, "slug": p["slug"], "script": p["script"],
                       "repetition": rep + 1, "status": "NotAttempted"}
                      for rep in range(3) for index, p in enumerate(pages)]
        self.selected_slots = {row["slot"] for row in self.slots if a.only_script is None or row["script"] == a.only_script}
        if a.only_script == "greek" and len(self.selected_slots) != 39:
            raise ReplayError("Greek scope requires exactly 13 pages / 39 logical slots")
        self.eligible_slots = set(self.selected_slots)
        if a.resume_ledger is None:
            self.save("attempts.json", self.slots)
        image_bytes = read_pinned(a.images_manifest, a.images_manifest_sha256, 2_000_000, self.check_deadline)
        images = json.loads(image_bytes)
        if not isinstance(images, list) or len(images) != 44 or len({i["slug"] for i in images}) != 44:
            raise ReplayError("Expected one unique image receipt per page")
        self.images = {image["slug"]: image for image in images}
        if set(self.images) != {p["slug"] for p in pages}:
            raise ReplayError("Image/page membership mismatch")
        for image in images:
            self.image_data(image)
        for path, expected in [(a.model_path, a.model_sha256), (a.projector_path, a.projector_sha256)]:
            read_pinned(path, expected, check_deadline=self.check_deadline)
            with path.open("rb") as source:
                if source.read(4) != b"GGUF":
                    raise ReplayError("Expected GGUF magic: " + path.name)
        self.origins = [self.identifier] * 132
        if a.resume_ledger is not None:
            self.inherit_resume()
        plan = {"protocol": "SOURCE-LIBRARY-LOCAL-REPLAY-2", "createdUtc": utc(),
                "execute": a.execute, "endpoint": ENDPOINT, "identifier": self.identifier,
                "arguments": {key: str(value) if isinstance(value, Path) else value for key, value in vars(a).items()},
                "python": {"executable": sys.executable, "version": sys.version, "platform": sys.platform},
                "modelKey": a.model_key, "prompt": PROMPT, "promptSha256": digest(PROMPT.encode()),
                "runnerSha256": digest(Path(__file__).read_bytes()), "pagesSha256": a.pages_sha256,
                "imagesManifestSha256": a.images_manifest_sha256,
                "modelPath": str(a.model_path), "modelSha256": a.model_sha256,
                "projectorPath": str(a.projector_path), "projectorSha256": a.projector_sha256,
                "projectorSelection": "Input hash pinned; actual daemon projector selection not independently attested",
                "lmsExecutable": str(a.lms), "curlExecutable": str(a.curl),
                "contextLength": 32768, "gpu": "max", "temperature": 0, "topP": 1,
                "seed": 42, "maxOutputTokens": 16000, "requestDeadlineSeconds": a.request_seconds,
                "wallSecondsIncludingPreflightLoadCleanup": a.wall_seconds,
                "cleanupReserveSeconds": a.cleanup_reserve_seconds,
                "imageTransform": "none-original-jpeg-bytes",
                "resumeChain": self.resume_chain, "slotServingIdentifiers": self.origins,
                "onlyScript": a.only_script, "scopeReason": a.scope_reason,
                "selectedSlotIds": sorted(self.selected_slots), "selectedRequests": len(self.selected_slots),
                "plannedRequests": 132, "slots": self.slots,
                "limitations": ["Current local image snapshot, not historical-byte reproduction",
                                "No references read; scoreable-reference denominator is a separate evaluation concern",
                                "Cleanup after SIGKILL/host failure is not guaranteed",
                                "No acquisition or model installation; pre-existing local inputs only"]}
        if not self.save("plan.json", plan):
            raise ReplayError("Cannot persist plan; execute not admitted")
        if a.execute and self.eligible_slots:
            if not a.lms.is_absolute() or not a.curl.is_absolute():
                raise ReplayError("Executable paths must be absolute")
            plan["lmsExecutableSha256"] = digest(a.lms.read_bytes())
            plan["curlExecutableSha256"] = digest(a.curl.read_bytes())
            if not self.save("plan.json", plan):
                raise ReplayError("Cannot persist executable provenance")
        if self.receipt_errors:
            raise ReplayError("Preflight receipt failure; execute not admitted")
        return plan

    def inherit_resume(self):
        """Copy only verified historical records; never turn an uncertain call into work."""
        a = self.args
        prior = json.loads(read_pinned(a.resume_plan, a.resume_plan_sha256, 2_000_000, self.check_deadline))
        ledger = json.loads(read_pinned(a.resume_ledger, a.resume_ledger_sha256, 256_000_000, self.check_deadline))
        protocol = prior.get("protocol")
        if protocol not in ("SOURCE-LIBRARY-LMSTUDIO-REPLAY-1", "SOURCE-LIBRARY-LOCAL-REPLAY-2"):
            raise ReplayError("Unsupported resume protocol")
        expected = {"plannedRequests": 132, "modelKey": a.model_key, "prompt": PROMPT,
                    "promptSha256": digest(PROMPT.encode()), "contextLength": 32768,
                    "gpu": "max", "temperature": 0, "topP": 1, "seed": 42,
                    "maxOutputTokens": 16000, "imageTransform": "none-original-jpeg-bytes"}
        for name, value in expected.items():
            if type(prior.get(name)) is not type(value) or prior.get(name) != value:
                raise ReplayError("Conflicting resume parameter: " + name)
        deadline_name = "requestTimeoutSeconds" if protocol == "SOURCE-LIBRARY-LMSTUDIO-REPLAY-1" else "requestDeadlineSeconds"
        if type(prior.get(deadline_name)) not in (int, float) or prior.get(deadline_name) != a.request_seconds:
            raise ReplayError("Conflicting resume request deadline")
        if protocol == "SOURCE-LIBRARY-LMSTUDIO-REPLAY-1":
            if a.resume_legacy_images_sha256 != a.images_manifest_sha256:
                raise ReplayError("Legacy resume requires explicit separately pinned image receipt")
            weights = prior.get("weights")
            if not isinstance(weights, list) or len(weights) != 2:
                raise ReplayError("Invalid legacy weight binding")
            for weight, path, expected_sha in zip(weights, (a.model_path, a.projector_path), (a.model_sha256, a.projector_sha256)):
                if weight.get("sha256") != expected_sha or weight.get("size") != path.stat().st_size:
                    raise ReplayError("Conflicting legacy model/projector hash or size")
            image_binding = "Explicit operator-pinned legacy image receipt; not cryptographically embedded in v1 plan"
        else:
            for name, value in {"pagesSha256": a.pages_sha256, "imagesManifestSha256": a.images_manifest_sha256,
                                "modelSha256": a.model_sha256, "projectorSha256": a.projector_sha256}.items():
                if prior.get(name) != value:
                    raise ReplayError("Conflicting resume digest: " + name)
            image_binding = "Prior plan binds exact page and image-manifest digests"
        prior_id = prior.get("identifier")
        if not isinstance(prior_id, str) or not prior_id.startswith("lt-source-library-"):
            raise ReplayError("Invalid prior serving identifier")
        origins = prior.get("slotServingIdentifiers")
        if origins is None:
            origins = [prior_id] * 132
        if not isinstance(origins, list) or len(origins) != 132 or any(not isinstance(x, str) or not x.startswith("lt-source-library-") for x in origins):
            raise ReplayError("Invalid prior per-slot serving identifiers")
        prior_slots = prior.get("slots")
        if not isinstance(prior_slots, list) or len(prior_slots) != 132 or not isinstance(ledger, list) or len(ledger) != 132:
            raise ReplayError("Resume must retain exactly 132 plan and ledger records")
        identity = ("slot", "slug", "repetition", "script")
        permitted = {"NotAttempted", "Completed", "Failed", "Cancelled", "Truncated", "InvalidFinishReason"}
        eligible, inherited = set(), []
        for index, (current, planned, row) in enumerate(zip(self.slots, prior_slots, ledger)):
            if not isinstance(planned, dict) or not isinstance(row, dict):
                raise ReplayError("Invalid resume slot object")
            for name in identity:
                if (type(planned.get(name)) is not type(current[name]) or type(row.get(name)) is not type(current[name])
                        or planned.get(name) != current[name] or row.get(name) != current[name]):
                    raise ReplayError("Conflicting resume slot identity: " + str(index))
            status = row.get("status")
            if status not in permitted:
                raise ReplayError("Unknown/in-flight resume outcome; no automatic retry")
            if status == "NotAttempted":
                if set(row) != set(identity) | {"status"}:
                    raise ReplayError("NotAttempted contains attempt evidence; no automatic retry")
                if index in self.selected_slots:
                    eligible.add(index)
                    self.origins[index] = self.identifier
                else:
                    self.origins[index] = origins[index]
            else:
                self.origins[index] = origins[index]
                for key in ("imageSha256", "requestSha256", "responseSha256"):
                    value = row.get(key)
                    if value is not None and (not isinstance(value, str) or len(value) != 64 or any(c not in "0123456789abcdef" for c in value)):
                        raise ReplayError("Invalid prior hash: " + key)
                if status in ("Completed", "Truncated", "InvalidFinishReason"):
                    if not all(row.get(k) for k in ("imageSha256", "requestSha256", "responseSha256")) or not isinstance(row.get("raw_text"), str):
                        raise ReplayError("Completed/truncated row lacks provenance/output")
                    reason = row.get("finish_reason")
                    derived_status = "Completed" if reason == "stop" else "Truncated" if reason == "length" else "InvalidFinishReason"
                    if type(row.get("httpStatus")) is not int or row.get("httpStatus") != 200 or status != derived_status:
                        raise ReplayError("Prior terminal status conflicts with HTTP/finish reason")
                if row.get("imageSha256") is not None and row["imageSha256"] != self.images[row["slug"]]["sha256"]:
                    raise ReplayError("Prior image hash differs from pinned snapshot")
                if row.get("requestSha256") is not None:
                    payload = self.payload(origins[index], self.image_data(self.images[row["slug"]]))
                    if digest(payload) != row["requestSha256"]:
                        raise ReplayError("Prior request hash does not match frozen inference inputs")
                    (self.out / "requests" / f"{index:03d}.json").write_bytes(payload)
                if row.get("responseSha256") is not None:
                    source = a.resume_ledger.parent / "responses" / f"{index:03d}.json"
                    raw = read_pinned(source, row["responseSha256"], MAX_RESPONSE_BYTES, self.check_deadline)
                    if "raw_text" in row:
                        response = json.loads(raw)["choices"][0]
                        if response.get("message", {}).get("content") != row["raw_text"] or response.get("finish_reason") != row.get("finish_reason"):
                            raise ReplayError("Prior response disagrees with ledger output")
                    (self.out / "responses" / f"{index:03d}.json").write_bytes(raw)
            inherited.append(copy.deepcopy(row))
        prior_selection = prior.get("selectedSlotIds", list(range(132)))
        if (not isinstance(prior_selection, list) or any(type(index) is not int or not 0 <= index < 132 for index in prior_selection)
                or len(set(prior_selection)) != len(prior_selection)):
            raise ReplayError("Invalid prior slot selection")
        if set(prior_selection) != self.selected_slots and not a.scope_reason:
            raise ReplayError("Changing prior selection requires an explicit scope reason")
        self.slots = inherited
        self.resume_validated = True
        self.eligible_slots = eligible
        self.resume_chain = {"priorPlanSha256": a.resume_plan_sha256,
                             "priorLedgerSha256": a.resume_ledger_sha256,
                             "priorProtocol": protocol, "priorServingIdentifier": prior_id,
                             "newServingIdentifier": self.identifier,
                             "priorSlotServingIdentifiers": origins,
                             "legacyImagesReceiptSha256": a.resume_legacy_images_sha256,
                             "imageBinding": image_binding,
                             "logicalSlots": 132, "eligibleNotAttempted": len(eligible),
                             "priorSelectedSlotIds": prior_selection,
                             "selectedSlotIds": sorted(self.selected_slots), "scopeReason": a.scope_reason,
                             "preservedTerminalSlots": sum(row["status"] != "NotAttempted" for row in inherited),
                             "preservedOutOfScopeSlots": 132 - len(self.selected_slots),
                             "limitation": "New admission window/serving instance; no historical pixel identity or quality-based retry claim"}
        if not self.save("attempts.json", self.slots):
            raise ReplayError("Cannot persist inherited ledger; no dispatch admitted")

    def image_data(self, image):
        path = self.args.images_dir / (image["slug"] + ".jpg")
        data = read_pinned(path, image["sha256"], MAX_IMAGE_BYTES, self.check_deadline)
        if len(data) != image["size"] or not data.startswith(b"\xff\xd8\xff"):
            raise ReplayError("Image size/JPEG signature mismatch: " + image["slug"])
        return data

    def payload(self, identifier, data):
        body = {"model": identifier, "messages": [{"role": "user", "content": [
                    {"type": "text", "text": PROMPT},
                    {"type": "image_url", "image_url": {"url": "data:image/jpeg;base64," + base64.b64encode(data).decode("ascii")}}]}],
                "temperature": 0, "top_p": 1, "seed": 42, "max_tokens": 16000, "stream": False}
        return json.dumps(body, separators=(",", ":")).encode()

    def request(self, row):
        self.check_deadline()
        data = self.image_data(self.images[row["slug"]])
        payload = self.payload(self.identifier, data)
        request_path = self.out / "requests" / (f"{row['slot']:03d}.json")
        response_path = self.out / "responses" / (f"{row['slot']:03d}.json")
        request_path.write_bytes(payload)
        row.update(status="InFlight", imageSha256=digest(data), requestSha256=digest(payload), startedUtc=utc())
        if not self.save("attempts.json", self.slots):
            raise ReplayError("Cannot persist request admission")
        seconds = min(self.args.request_seconds, self.remaining())
        # --disable is first: ignores ~/.curlrc. No -L, proxies, cookies, auth or retries.
        argv = [str(self.args.curl), "--disable", "--silent", "--show-error", "--noproxy", "*",
                "--proto", "=http", "--max-redirs", "0", "--max-time", str(seconds),
                "--max-filesize", str(MAX_RESPONSE_BYTES), "--request", "POST",
                "--header", "Content-Type: application/json", "--data-binary", "@" + str(request_path),
                "--output", str(response_path), "--write-out", "%{http_code}", ENDPOINT]
        result = self.command(argv, seconds)
        status = int(result["stdout"].strip())
        row["httpStatus"] = status
        if 300 <= status < 400:
            raise ReplayError("Inference redirect refused")
        if status in (401, 403):
            raise ReplayError("Authentication refused; no credential fallback")
        if status != 200:
            row.update(status="Failed", error="HTTP " + str(status))
            return
        if response_path.stat().st_size > MAX_RESPONSE_BYTES:
            raise ReplayError("Response exceeds bound")
        raw = response_path.read_bytes()
        row["responseSha256"] = digest(raw)
        obj = json.loads(raw)
        choice = obj["choices"][0]
        text = choice.get("message", {}).get("content")
        reason = choice.get("finish_reason")
        row.update(finish_reason=reason, usage=obj.get("usage"))
        if not isinstance(text, str):
            raise ReplayError("Missing textual final output")
        row["raw_text"] = text
        row["status"] = "Completed" if reason == "stop" else "Truncated" if reason == "length" else "InvalidFinishReason"

    def cleanup(self):
        result = {"ownedIdentifier": self.identifier, "loadAttempted": self.load_attempted,
                  "ownedModelAbsent": not self.load_attempted, "verified": not self.load_attempted}
        if self.load_attempted:
            try:
                self.command([str(self.args.lms), "unload", self.identifier], 90, cleanup=True)
                result["unloadSucceeded"] = True
            except BaseException as error:
                result["unloadError"] = type(error).__name__ + ": " + str(error)
            # Verify even when the unload command or its receipt failed.
            try:
                remaining = self.loaded(cleanup=True)
                result["ownedModelAbsent"] = not any(m.get("identifier") == self.identifier or m.get("id") == self.identifier for m in remaining)
                result["remainingIdentifiers"] = [m.get("identifier", m.get("id")) for m in remaining]
                result["verified"] = result["ownedModelAbsent"]
            except BaseException as error:
                result["verificationError"] = type(error).__name__ + ": " + str(error)
        self.save("cleanup.json", result)
        return result

    def run(self):
        self.out.mkdir(parents=True, exist_ok=False)
        (self.out / "requests").mkdir()
        (self.out / "responses").mkdir()
        error, cleanup = None, None
        try:
            self.prepare()
            if self.args.execute and self.eligible_slots:
                if self.loaded():
                    raise ReplayError("Service not idle; existing models left untouched")
                self.load_attempted = True
                self.command([str(self.args.lms), "load", self.args.model_key,
                              "--context-length", "32768", "--gpu", "max",
                              "--identifier", self.identifier, "--ttl", "900"], 120)
                loaded = self.loaded()
                owned = [m for m in loaded if m.get("identifier") == self.identifier]
                if len(owned) != 1:
                    raise ReplayError("Owned model admission not verified")
                server_path = Path(owned[0].get("path", ""))
                if not server_path.is_absolute():
                    server_path = self.args.lms_model_root / server_path
                if server_path.resolve() != self.args.model_path.resolve() or not owned[0].get("vision") or owned[0].get("contextLength") != 32768:
                    raise ReplayError("Loaded model path/vision/context mismatch")
                if not self.save("service-loaded.json", loaded):
                    raise ReplayError("Loaded-service receipt failure; no inference admitted")
                for row in self.slots:
                    if row["slot"] not in self.eligible_slots:
                        continue
                    # A window boundary is not a failed inference. Leave every
                    # untouched slot pristine and eligible for a later window.
                    self.check_deadline()
                    started = self.clock()
                    try:
                        self.request(row)
                    except BaseException as failure:
                        row.update(status="Failed", error=type(failure).__name__ + ": " + str(failure))
                        raise
                    finally:
                        row["elapsedSeconds"] = self.clock() - started
                        if not self.save("attempts.json", self.slots):
                            raise ReplayError("Attempt receipt failure; no further dispatch")
        except BaseException as failure:
            error = type(failure).__name__ + ": " + str(failure)
        finally:
            # Receipt errors are accumulated, never allowed to bypass owned cleanup.
            if self.args.resume_ledger is None or self.resume_validated:
                self.save("attempts.json", self.slots)
            else:
                self.save("resume-refusal.json", {"error": error, "priorPlanSha256": self.args.resume_plan_sha256,
                                                  "priorLedgerSha256": self.args.resume_ledger_sha256,
                                                  "noReplacementLedgerEmitted": True})
            cleanup = self.cleanup()
        success = (error is None and not self.receipt_errors and cleanup.get("verified")
                   and (not self.load_attempted or cleanup.get("unloadSucceeded"))
                   and (not self.args.execute or all(row["status"] == "Completed" for row in self.slots if row["slot"] in self.selected_slots)))
        summary = {"success": bool(success), "execute": self.args.execute, "error": error,
                   "plannedRequests": 132,
                   "admittedSlotRecords": len(self.slots) if self.args.resume_ledger is None or self.resume_validated else 0,
                   "resumeValidated": self.resume_validated,
                   "selectedRequests": len(self.selected_slots), "selectedSlotIds": sorted(self.selected_slots),
                   "selectedStatusCounts": {status: sum(r["status"] == status and r["slot"] in self.selected_slots for r in self.slots) for status in sorted({r["status"] for r in self.slots if r["slot"] in self.selected_slots})},
                   "successScope": "Selected slots only; full logical plan remains 132",
                   "eligibleThisWindow": len(self.eligible_slots) if self.args.resume_ledger is None or self.resume_validated else 0,
                   "resumeChain": self.resume_chain, "statusCounts": {status: sum(r["status"] == status for r in self.slots) for status in sorted({r["status"] for r in self.slots})},
                   "elapsedSeconds": self.clock() - self.started, "cleanup": cleanup,
                   "receiptErrors": self.receipt_errors}
        saved = self.save("summary.json", summary)
        return 0 if success and saved else 1


def arguments(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pages", "images-manifest", "images-dir", "model-path", "projector-path", "out"):
        parser.add_argument("--" + name, type=Path, required=True)
    for name in ("pages-sha256", "images-manifest-sha256", "model-sha256", "projector-sha256"):
        parser.add_argument("--" + name, required=True)
    parser.add_argument("--model-key", default="qwen3-vl-8b-instruct")
    parser.add_argument("--lms", type=Path, default=Path.home() / ".lmstudio/bin/lms")
    parser.add_argument("--lms-model-root", type=Path, default=Path.home() / ".lmstudio/models")
    parser.add_argument("--curl", type=Path, default=Path("/usr/bin/curl"))
    parser.add_argument("--execute", action="store_true")
    parser.add_argument("--only-script", choices=["greek"])
    parser.add_argument("--scope-reason", help="Nonsecret explicit user scope/admission reason; stored in provenance")
    parser.add_argument("--resume-plan", type=Path)
    parser.add_argument("--resume-plan-sha256")
    parser.add_argument("--resume-ledger", type=Path)
    parser.add_argument("--resume-ledger-sha256")
    parser.add_argument("--resume-legacy-images-sha256")
    parser.add_argument("--wall-seconds", type=float, default=5400)
    parser.add_argument("--cleanup-reserve-seconds", type=float, default=120)
    parser.add_argument("--request-seconds", type=float, default=240)
    args = parser.parse_args(argv)
    if not 0 < args.request_seconds <= 240 or not 0 < args.cleanup_reserve_seconds < args.wall_seconds <= 5400:
        parser.error("Require positive request<=240, cleanup reserve<wall<=5400")
    for key in ("pages_sha256", "images_manifest_sha256", "model_sha256", "projector_sha256"):
        value = getattr(args, key)
        if len(value) != 64 or any(c not in "0123456789abcdef" for c in value):
            parser.error("SHA-256 arguments must be lowercase 64-digit hex")
    if args.only_script and (not args.scope_reason or not args.scope_reason.strip() or len(args.scope_reason) > 2000):
        parser.error("Script selection requires a nonempty scope reason of at most 2000 characters")
    if args.scope_reason is not None and (not args.scope_reason.strip() or len(args.scope_reason) > 2000):
        parser.error("Scope reason must be nonempty and at most 2000 characters")
    resume_values = (args.resume_plan, args.resume_plan_sha256, args.resume_ledger, args.resume_ledger_sha256)
    if any(value is not None for value in resume_values) and not all(value is not None for value in resume_values):
        parser.error("Resume requires both plan and ledger paths and SHA-256 pins")
    if args.resume_legacy_images_sha256 and args.resume_ledger is None:
        parser.error("Legacy image binding requires a resume plan/ledger")
    for key in ("resume_plan_sha256", "resume_ledger_sha256", "resume_legacy_images_sha256"):
        value = getattr(args, key)
        if value is not None and (len(value) != 64 or any(c not in "0123456789abcdef" for c in value)):
            parser.error("Resume SHA-256 arguments must be lowercase 64-digit hex")
    return args


def main(argv=None):
    # First SIGTERM unwinds into Replay.run's cleanup; repeats do not interrupt
    # cleanup. SIGKILL, interpreter failure and host loss remain uncatchable.
    args = arguments(argv)
    interrupted = False
    previous = signal.getsignal(signal.SIGTERM)
    def terminate(number, frame):
        nonlocal interrupted
        if not interrupted:
            interrupted = True
            raise ReplayError("Termination signal " + str(number))
    signal.signal(signal.SIGTERM, terminate)
    try:
        return Replay(args).run()
    finally:
        signal.signal(signal.SIGTERM, previous)


if __name__ == "__main__":
    raise SystemExit(main())
