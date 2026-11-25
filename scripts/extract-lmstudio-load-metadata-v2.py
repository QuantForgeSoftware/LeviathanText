#!/usr/bin/env python3
"""Offline, hash-pinned extraction of timed multiline LM Studio vision-load metadata.

This emits supplemental load evidence only. It neither contacts LM Studio nor replaces
per-request image/grid evidence. Raw logs and prior sidecars remain untouched.
"""
from __future__ import annotations
import argparse
import datetime as dt
import hashlib
import json
from pathlib import Path
import re
from zoneinfo import ZoneInfo

PROTOCOL = 'LMSTUDIO-LOAD-METADATA-2'
MAX_JSON = 128_000_000
MAX_LOG = 80_000_000
MAX_TOTAL_LOGS = 800_000_000
FIELDS = ('projector', 'image_size', 'patch_size', 'n_merge', 'image_min_pixels', 'image_max_pixels')
TIMESTAMP = re.compile(r'^\[(\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2})\]')
HPARAM = re.compile(r'\bload_hparams: (' + '|'.join(FIELDS) + r'):\s*(.*?)\s*$')
MODEL = re.compile(r'llama_model_loader: loaded meta data .* from (.+?) \(version GGUF')
PROJECTOR = re.compile(r'load_tensors: loaded (\d+) tensors from (.+?)\s*$')
CHAT = re.compile(r'^\[[^]]+\]\[INFO\]\[([^]]+)\] Running chat completion')

class MetadataError(ValueError):
    pass

def digest(path: Path, maximum: int = MAX_LOG) -> str:
    if not path.is_file() or path.stat().st_size > maximum:
        raise MetadataError('Missing/oversized pinned input')
    h = hashlib.sha256()
    with path.open('rb') as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b''):
            h.update(block)
    return h.hexdigest()

def hex_sha(value):
    return isinstance(value, str) and re.fullmatch('[a-f0-9]{64}', value) is not None

def pinned_json(path, expected, maximum=MAX_JSON):
    if not hex_sha(expected) or digest(path, maximum) != expected:
        raise MetadataError('JSON input checksum mismatch')
    return json.loads(path.read_bytes())

def aware(value):
    try:
        value = dt.datetime.fromisoformat(value)
    except (TypeError, ValueError) as error:
        raise MetadataError('Invalid timestamp') from error
    if value.tzinfo is None:
        raise MetadataError('Timestamp lacks timezone')
    return value.astimezone(dt.timezone.utc)

def extract_sections(logs, model_path, projector_path, start, first_request, identifier, timezone='America/Chicago'):
    """Pure log parser with explicit pinned paths and bounded load window.

    Bare lines inherit their preceding timed line, but only after the matching model
    loader starts. A fresh matching projector completion supplies the second timed bound.
    Multiple complete loads or foreign model/projector interleaving refuse attribution.
    """
    zone = ZoneInfo(timezone)
    if not isinstance(identifier, str) or not identifier or start > first_request:
        raise MetadataError('Invalid load window/identifier')
    for path in (model_path, projector_path):
        if not isinstance(path, str) or not Path(path).is_absolute():
            raise MetadataError('Absolute model/projector paths required')
    current_time = None
    current_time_ref = None
    active = None
    sections = []
    owned_chat = []
    seen_paths = set()
    total = 0
    for log in logs:
        path = Path(log['path'])
        expected = log.get('sha256')
        if not path.is_absolute() or str(path.resolve()) in seen_paths or not hex_sha(expected):
            raise MetadataError('Invalid/duplicate log pin')
        seen_paths.add(str(path.resolve()))
        total += path.stat().st_size if path.is_file() else MAX_TOTAL_LOGS + 1
        if total > MAX_TOTAL_LOGS or digest(path) != expected:
            raise MetadataError('Log checksum/total size mismatch')
        with path.open(encoding='utf8', errors='replace') as stream:
            for line_number, line in enumerate(stream, 1):
                found = TIMESTAMP.match(line)
                if found:
                    current_time = dt.datetime.fromisoformat(found[1]).replace(tzinfo=zone).astimezone(dt.timezone.utc)
                    current_time_ref = {'path': str(path), 'line': line_number, 'utc': current_time.isoformat()}
                if current_time is None or not start <= current_time <= first_request:
                    continue
                ref = {'path': str(path), 'sha256': expected, 'line': line_number,
                       'text': line.rstrip(), 'timestampContext': current_time_ref}
                chat = CHAT.match(line)
                if chat:
                    if chat[1] != identifier:
                        raise MetadataError('Foreign inference in owned load window')
                    owned_chat.append(ref)
                    if active is not None:
                        raise MetadataError('Owned request began before projector load completed')
                model = MODEL.search(line)
                if model:
                    if model[1] != model_path:
                        raise MetadataError('Foreign model load in owned load window')
                    if not found:
                        raise MetadataError('Model-load start lacks direct timestamp')
                    if active is None:
                        active = {'startRef': ref, 'modelLoaderRefs': [ref], 'fields': {}, 'fieldRefs': {}}
                    else:
                        # LM Studio may inspect the same GGUF twice within one load.
                        active['modelLoaderRefs'].append(ref)
                param = HPARAM.search(line)
                if param and active is not None:
                    key, raw = param.groups()
                    if key in active['fields']:
                        raise MetadataError('Duplicate vision-load field in one load')
                    if key == 'projector':
                        if re.fullmatch(r'\S+', raw) is None:
                            raise MetadataError('Invalid projector vision-load field')
                        value = raw
                    else:
                        numeric = re.fullmatch(r'(0|[1-9][0-9]*)(?: \(custom value\))?', raw)
                        if numeric is None or int(numeric[1]) <= 0:
                            raise MetadataError('Invalid numeric vision-load field')
                        value = int(numeric[1])
                    active['fields'][key] = value
                    active['fieldRefs'][key] = ref
                completion = PROJECTOR.search(line)
                if completion and active is not None:
                    if completion[2] != projector_path:
                        raise MetadataError('Foreign projector completion in owned load window')
                    if not found or int(completion[1]) <= 0:
                        raise MetadataError('Projector completion lacks direct timestamp/tensors')
                    if set(active['fields']) != set(FIELDS):
                        raise MetadataError('Incomplete vision-load metadata')
                    if active['fields']['image_max_pixels'] < active['fields']['image_min_pixels']:
                        raise MetadataError('Invalid image pixel range')
                    active['completionRef'] = ref
                    active['projectorTensors'] = int(completion[1])
                    sections.append(active)
                    active = None
        if digest(path) != expected:
            raise MetadataError('Log changed during extraction')
    if active is not None or len(sections) != 1:
        raise MetadataError('Expected exactly one complete, unambiguous vision load')
    return sections[0], owned_chat

def extract(plan_path, plan_sha, ledger_path, ledger_sha, logs_path, logs_sha, model_path, projector_path, out, timezone='America/Chicago'):
    if out.exists():
        raise MetadataError('Output already exists')
    plan = pinned_json(plan_path, plan_sha)
    ledger = pinned_json(ledger_path, ledger_sha)
    declared = pinned_json(logs_path, logs_sha)
    logs = declared.get('rawLogs') if isinstance(declared, dict) else declared
    if not isinstance(logs, list) or not logs or not isinstance(ledger, list) or not ledger:
        raise MetadataError('Nonempty explicit logs/ledger required')
    identifier = plan.get('identifier')
    arguments = plan.get('arguments', {})
    if not isinstance(arguments, dict):
        raise MetadataError('Invalid plan arguments')
    expected_model = plan.get('modelPath', arguments.get('model_path'))
    expected_projector = plan.get('projectorPath', arguments.get('projector_path'))
    if expected_model != str(model_path) or expected_projector != str(projector_path):
        raise MetadataError('Model/projector paths differ from pinned plan')
    starts = []
    for row in ledger:
        if row.get('modelIdentifier') != identifier:
            raise MetadataError('Ledger model identifier mismatch')
        if row.get('startedUtc') is not None:
            starts.append(aware(row['startedUtc']))
    if not starts:
        raise MetadataError('No request admission timestamp')
    start = aware(plan.get('campaignStartedUtc'))
    first = min(starts)
    section, chats = extract_sections(logs, str(model_path), str(projector_path), start, first, identifier, timezone)
    fields = section['fields']
    result = {'protocol': PROTOCOL, 'complete': True, 'identifier': identifier,
              'planSha256': plan_sha, 'ledgerSha256': ledger_sha, 'logManifestSha256': logs_sha,
              'modelPath': str(model_path), 'projectorPath': str(projector_path),
              'campaignStartedUtc': start.isoformat(), 'firstRequestUtc': first.isoformat(),
              'timezone': timezone, 'load': section, 'ownedRequestBoundariesWithinWindow': chats,
              'rawLogs': logs, 'extractorSha256': digest(Path(__file__)),
              'pixelBudgetUnits': 'image_min_pixels and image_max_pixels are pixels, not image-token counts',
              'limitations': ['Supplemental operator-audited load provenance, not binary or tensor attestation.',
                             'Load paths and the bounded campaign interval do not independently attest ownership; idle-host/load receipts remain required.',
                             'Per-request image/grid/request/response evidence must be verified separately.',
                             'Raw log files may contain unrelated earlier entries; these are not redacted exports.']}
    # Recheck all metadata inputs before publishing a complete receipt.
    for path, expected in [(plan_path, plan_sha), (ledger_path, ledger_sha), (logs_path, logs_sha)]:
        if digest(path, MAX_JSON) != expected:
            raise MetadataError('Metadata input changed during extraction')
    for item in logs:
        if digest(Path(item['path'])) != item['sha256']:
            raise MetadataError('Log changed before receipt publication')
    out.parent.mkdir(parents=True, exist_ok=True)
    with out.open('x', encoding='utf8') as stream:
        stream.write(json.dumps(result, indent=2) + '\n')
    return result

def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ('plan', 'ledger', 'logs-manifest', 'model-path', 'projector-path', 'out'):
        parser.add_argument('--' + key, type=Path, required=True)
    for key in ('plan-sha256', 'ledger-sha256', 'logs-manifest-sha256'):
        parser.add_argument('--' + key, required=True)
    parser.add_argument('--timezone', default='America/Chicago')
    args = parser.parse_args(argv)
    result = extract(args.plan, args.plan_sha256, args.ledger, args.ledger_sha256,
                     args.logs_manifest, args.logs_manifest_sha256, args.model_path,
                     args.projector_path, args.out, args.timezone)
    print(json.dumps({'complete': result['complete'], 'fields': result['load']['fields'],
                      'outputSha256': digest(args.out)}, indent=2))

if __name__ == '__main__':
    main()
