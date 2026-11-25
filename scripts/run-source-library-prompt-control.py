#!/usr/bin/env python3
"""SL-MSS-PROMPT-1: independent 24-request two-prompt control; preflight by default.

Imports frozen input validation and physical lifecycle helpers. Never reads references,
trains, retries unknown outcomes, or admits the rejected framing replication.
"""
import argparse
import datetime as dt
import hashlib
import importlib.util
import json
from pathlib import Path
import signal
import sys
import time

FRAMING_PATH=Path(__file__).with_name('run-source-library-framing.py')
FRAMING_SHA256='263946bd89b515ba735ad03c7ab2a00a8f3239f90b8a72ab34d49908c309d4f7'
if hashlib.sha256(FRAMING_PATH.read_bytes()).hexdigest()!=FRAMING_SHA256:
    raise RuntimeError('Frozen framing helper changed; re-review required')
spec=importlib.util.spec_from_file_location('prompt_control_framing',FRAMING_PATH)
framing=importlib.util.module_from_spec(spec)
spec.loader.exec_module(framing)
base=framing.base
PROTOCOL='SL-MSS-PROMPT-1'
PROMPTS={'original':base.PROMPT,'candidate':base.PROMPT+'\nIf no text is visible, return an empty string.'}


def ordered_slots(stimuli,identifier):
    rows=[]
    for i,item in enumerate(stimuli):
        arms=['original','candidate'] if i%2==0 else ['candidate','original']
        for arm in arms:
            rows.append({'slot':len(rows),'stimulusId':item['id'],'slug':item['id'],
                'sourceSlug':item['sourceSlug'],'condition':item['condition'],'role':item['role'],
                'blankFamily':item['blankFamily'],'mime':item['mime'],'stage':'prompt-control',
                'repetition':1,'arm':arm,'promptSha256':base.digest(PROMPTS[arm].encode()),
                'modelIdentifier':identifier,'status':'NotAttempted'})
    return rows


class PromptReplay(framing.FramingReplay):
    def __init__(self,*args,**kwargs):
        super().__init__(*args,**kwargs)
        self.active_arm=None

    def prepare(self):
        self.validate_cohort()
        for path,expected in [(self.args.model_path,self.args.model_sha256),(self.args.projector_path,self.args.projector_sha256)]:
            base.read_pinned(path,expected,check_deadline=self.check_deadline)
            with path.open('rb') as source:
                if source.read(4)!=b'GGUF':raise base.ReplayError('Expected pinned GGUF')
        self.slots=ordered_slots(self.stimuli,self.identifier)
        self.eligible_slots=set(range(24))
        self.selected_slots=set(range(24))
        self.validated=True
        fixed=self.fixed_parameters()
        fixed.pop('prompt');fixed.pop('promptSha256')
        plan={'protocol':PROTOCOL,'stage':'prompt-control','identifier':self.identifier,
            'plannedRequests':24,'maximumCampaignRequests':24,'slots':self.slots,
            'campaignStartedUtc':self.campaign_started.isoformat(),'campaignDeadlineUtc':self.campaign_deadline.isoformat(),
            'cleanupReserveSeconds':120,'cohortSha256':self.args.cohort_sha256,
            'prompts':PROMPTS,'promptSha256':{k:base.digest(v.encode()) for k,v in PROMPTS.items()},
            **fixed,'modelKey':self.args.model_key,'modelSha256':self.args.model_sha256,
            'projectorSha256':self.args.projector_sha256,'endpoint':base.ENDPOINT,
            'runnerSha256':base.digest(Path(__file__).read_bytes()),'framingHelperSha256':FRAMING_SHA256,
            'lifecycleHelperSha256':framing.BASE_SHA256,'pillowVersion':framing.PILLOW_VERSION,
            'pythonVersion':sys.version,'arguments':{k:str(v) if isinstance(v,Path) else v for k,v in vars(self.args).items()},
            'limits':{'encodedBytes':base.MAX_IMAGE_BYTES,'pixels':framing.MAX_PIXELS,'responseBytes':base.MAX_RESPONSE_BYTES},
            'limitations':['One visit per stimulus/arm; counterbalanced adjacent requests, no latency superiority claim.',
                'Prompt-output contract only, not manuscript accuracy acceptance, training or model promotion.']}
        if not self.save('plan.json',plan) or not self.save('attempts.json',self.slots):
            raise base.ReplayError('Required preflight receipt failure')
        if self.args.execute:
            if not self.args.lms.is_absolute() or not self.args.curl.is_absolute():
                raise base.ReplayError('Absolute executable paths required')
            if not self.save('executables.json',{str(p):base.digest(p.read_bytes()) for p in (self.args.lms,self.args.curl)}):
                raise base.ReplayError('Executable receipt failure')
        if self.receipt_errors:raise base.ReplayError('Preflight receipt failure')

    def request(self,row):
        expected=ordered_slots(self.stimuli,self.identifier)[row['slot']]
        if any(row.get(k)!=expected[k] for k in ['arm','promptSha256','stimulusId','modelIdentifier']):
            raise base.ReplayError('Prompt arm/identity drift before dispatch')
        self.active_arm=row['arm']
        try:return super().request(row)
        finally:self.active_arm=None

    def payload(self,identifier,data):
        if self.active_arm not in PROMPTS:raise base.ReplayError('No admitted prompt arm')
        body=json.loads(super().payload(identifier,data))
        body['messages'][0]['content'][0]['text']=PROMPTS[self.active_arm]
        return json.dumps(body,separators=(',',':')).encode()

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
                   "execute": self.args.execute, "plannedRequests": 24,
                   "maximumCampaignRequests": 24, "admittedSlotRecords": len(self.slots) if self.validated else 0, "statusCounts": {s: sum(x["status"] == s for x in self.slots) for s in sorted({x["status"] for x in self.slots})},
                   "elapsedThisProcessSeconds": self.clock() - self.started,
                   "campaignDeadlineUtc": self.campaign_deadline.isoformat(), "cleanup": cleanup,
                   "inputClosureVerified": closure, "receiptErrors": self.receipt_errors,
                   "qualityAcceptanceAsserted": False,
                   "note": "Separate prompt contract: offline numerical and runtime audit required; no replication or quality adoption implied"}
        saved = self.save("summary.json", summary)
        return 0 if success and saved else 1

def arguments(argv=None):
    args=framing.arguments(argv)
    if args.stage!='screen':raise base.ReplayError('Prompt-control protocol has no replication mode')
    args.stage='prompt-control'
    return args


def main(argv=None):
    args=arguments(argv)
    previous=signal.getsignal(signal.SIGTERM)
    interrupted=False
    def terminate(number,frame):
        nonlocal interrupted
        if not interrupted:
            interrupted=True
            raise base.ReplayError('Termination signal '+str(number))
    signal.signal(signal.SIGTERM,terminate)
    try:return PromptReplay(args).run()
    finally:signal.signal(signal.SIGTERM,previous)


if __name__=='__main__':raise SystemExit(main())
