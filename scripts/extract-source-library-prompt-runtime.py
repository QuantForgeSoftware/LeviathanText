#!/usr/bin/env python3
"""Offline SL-MSS-PROMPT-1 request/response and owned vision-grid evidence.

No inference or model lifecycle calls. Snapshots only the contiguous log range needed
for the owned run/load; full files may contain unrelated earlier lines, not redactions.
"""
from __future__ import annotations
import argparse
import base64
import datetime as dt
import hashlib
import importlib.util
import json
from pathlib import Path
import re
import shutil
from zoneinfo import ZoneInfo

MAX_LOG = 80_000_000
MAX_TOTAL_LOGS = 800_000_000
MAX_JSON = 128_000_000
MAX_IMAGE = 40_000_000
MAX_RESPONSE = 10_000_000
PROTOCOL = 'SL-MSS-PROMPT-RUNTIME-1'
CHAT = re.compile(r'^\[([^]]+)\]\[INFO\]\[([^]]+)\] Running chat completion')
STAMP = re.compile(r'^\[(\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2})\]')
MODEL = re.compile(r'llama_model_loader: loaded meta data .* from (.+?) \(version GGUF')

class RuntimeError(ValueError):
    pass

def digest(path, maximum=MAX_JSON):
    path = Path(path)
    if not path.is_file() or path.stat().st_size > maximum:
        raise RuntimeError('Missing/oversized input')
    h = hashlib.sha256()
    with path.open('rb') as stream:
        for b in iter(lambda: stream.read(1048576), b''): h.update(b)
    return h.hexdigest()

def hex_sha(value):
    return isinstance(value, str) and re.fullmatch('[a-f0-9]{64}', value) is not None

def pinned(path, expected, maximum=MAX_JSON):
    if not hex_sha(expected) or digest(path, maximum) != expected:
        raise RuntimeError('Input checksum mismatch')
    return Path(path).read_bytes()

def aware(value):
    try: result = dt.datetime.fromisoformat(value)
    except (TypeError, ValueError) as error: raise RuntimeError('Invalid request timestamp') from error
    if result.tzinfo is None: raise RuntimeError('Request timestamp requires timezone')
    return result.astimezone(dt.timezone.utc)

def validate_inputs(plan, ledger, cohort):
    if plan.get('protocol') != 'SL-MSS-PROMPT-1' or plan.get('stage') != 'prompt-control':
        raise RuntimeError('Wrong prompt-control protocol/stage')
    if plan.get('plannedRequests') != 24 or not isinstance(plan.get('slots'), list) or len(plan['slots']) != 24 or not isinstance(ledger, list) or len(ledger) != 24:
        raise RuntimeError('Expected all24 prompt-control slots')
    if cohort.get('protocol') != 'SL-MSS-FRAME-1' or not isinstance(cohort.get('stimuli'), list) or len(cohort['stimuli']) != 12:
        raise RuntimeError('Expected frozen12-stimulus framing cohort')
    stimuli = {s['id']: s for s in cohort['stimuli']}
    if len(stimuli) != 12: raise RuntimeError('Duplicate stimulus identity')
    prompts, hashes = plan.get('prompts'), plan.get('promptSha256')
    if not isinstance(prompts, dict) or set(prompts) != {'original', 'candidate'} or not isinstance(hashes, dict) or set(hashes) != set(prompts):
        raise RuntimeError('Expected original/candidate literal prompt maps')
    for arm, prompt in prompts.items():
        if not isinstance(prompt, str) or not prompt or hashlib.sha256(prompt.encode()).hexdigest() != hashes[arm]:
            raise RuntimeError('Prompt literal/hash mismatch')
    identifier = plan.get('identifier')
    if not isinstance(identifier, str) or not identifier: raise RuntimeError('Missing owned model identifier')
    by_slot = {}
    for row in ledger:
        slot = row.get('slot')
        if type(slot) is not int or slot in by_slot: raise RuntimeError('Invalid/duplicate ledger slot')
        by_slot[slot] = row
    seen = set()
    ordered = []
    for number, slot in enumerate(plan['slots']):
        row = by_slot.get(number)
        if slot.get('slot') != number or row is None: raise RuntimeError('Missing/misordered planned slot')
        arm, stimulus_id = slot.get('arm'), slot.get('stimulusId')
        if arm not in prompts or stimulus_id not in stimuli or (arm, stimulus_id) in seen:
            raise RuntimeError('Invalid/duplicate prompt condition identity')
        seen.add((arm, stimulus_id))
        for key in ('slot', 'stimulusId', 'arm', 'stage', 'promptSha256'):
            if type(row.get(key)) is not type(slot.get(key)) or row.get(key) != slot.get(key):
                raise RuntimeError('Ledger/plan identity mismatch')
        if row['stage'] != 'prompt-control' or row['promptSha256'] != hashes[arm] or row.get('modelIdentifier') != identifier:
            raise RuntimeError('Ledger prompt/model identity mismatch')
        if row.get('status') != 'Completed' or type(row.get('httpStatus')) is not int or row['httpStatus'] != 200 or row.get('finish_reason') != 'stop' or not isinstance(row.get('raw_text'), str):
            raise RuntimeError('Runtime complete proof requires24 normal textual final outputs')
        if not all(hex_sha(row.get(k)) for k in ('imageSha256', 'requestSha256', 'responseSha256')) or row['imageSha256'] != stimuli[stimulus_id]['sha256']:
            raise RuntimeError('Ledger image/request/response identity mismatch')
        aware(row.get('startedUtc'))
        ordered.append(row)
    if seen != {(a, s) for a in prompts for s in stimuli}: raise RuntimeError('Incomplete prompt-condition cohort')
    return ordered, stimuli

def validate_payloads(plan, rows, stimuli, requests, responses):
    for row in rows:
        number = row['slot']
        request = pinned(requests / f'{number:03d}.json', row['requestSha256'])
        response = pinned(responses / f'{number:03d}.json', row['responseSha256'], MAX_RESPONSE)
        body = json.loads(request)
        if set(body) != {'model', 'messages', 'temperature', 'top_p', 'seed', 'max_tokens', 'stream'}:
            raise RuntimeError('Unexpected request payload fields')
        if body['model'] != plan['identifier'] or type(body['seed']) is not int or body['seed'] != 42 or type(body['max_tokens']) is not int or body['max_tokens'] != 16000 or body['stream'] is not False:
            raise RuntimeError('Actual request model/decoding mismatch')
        for key, expected in [('temperature', 0), ('top_p', 1)]:
            if type(body[key]) not in (int, float) or body[key] != expected:
                raise RuntimeError('Actual sampling mismatch')
        messages = body['messages']
        if not isinstance(messages, list) or len(messages) != 1 or set(messages[0]) != {'role', 'content'} or messages[0]['role'] != 'user':
            raise RuntimeError('Unexpected request messages')
        content = messages[0]['content']
        if not isinstance(content, list) or len(content) != 2 or content[0] != {'type': 'text', 'text': plan['prompts'][row['arm']]}:
            raise RuntimeError('Actual request prompt mismatch')
        media = content[1]
        if not isinstance(media, dict) or set(media) != {'type', 'image_url'} or media['type'] != 'image_url' or not isinstance(media['image_url'], dict) or set(media['image_url']) != {'url'}:
            raise RuntimeError('Unexpected image content shape')
        item = stimuli[row['stimulusId']]
        prefix = 'data:' + item['mime'] + ';base64,'
        uri = media['image_url']['url']
        if not isinstance(uri, str) or not uri.startswith(prefix): raise RuntimeError('Actual image MIME mismatch')
        image = base64.b64decode(uri[len(prefix):], validate=True)
        if len(image) > MAX_IMAGE or hashlib.sha256(image).hexdigest() != item['sha256']:
            raise RuntimeError('Actual request image hash/bound mismatch')
        obj = json.loads(response)
        if not isinstance(obj.get('choices'), list) or len(obj['choices']) != 1:
            raise RuntimeError('Unexpected response choices')
        choice = obj['choices'][0]
        if choice.get('finish_reason') != 'stop' or choice.get('message', {}).get('content') != row['raw_text']:
            raise RuntimeError('Actual response final output mismatch')

def parse_events(log_paths, identifier, started, first_request, model_path, timezone):
    zone = ZoneInfo(timezone)
    events, foreign, receipts, load_indexes = [], [], [], []
    current = None
    seen = set()
    total = 0
    for index, path in enumerate(log_paths):
        path = Path(path)
        if not path.is_absolute() or str(path.resolve()) in seen: raise RuntimeError('Absolute unique ordered raw logs required')
        seen.add(str(path.resolve()))
        total += path.stat().st_size if path.is_file() else MAX_TOTAL_LOGS + 1
        if total > MAX_TOTAL_LOGS: raise RuntimeError('Raw log total bound exceeded')
        initial = digest(path, MAX_LOG)
        with path.open(encoding='utf8', errors='replace') as stream:
            for line_number, line in enumerate(stream, 1):
                stamp = STAMP.match(line)
                when = dt.datetime.fromisoformat(stamp[1]).replace(tzinfo=zone).astimezone(dt.timezone.utc) if stamp else None
                model = MODEL.search(line)
                if model and when is not None and started <= when <= first_request:
                    if model[1] != model_path: raise RuntimeError('Foreign model load during owned admission')
                    load_indexes.append(index)
                match = CHAT.match(line)
                if match:
                    current = {'localStarted': match[1], 'modelIdentifier': match[2], 'metadataLines': [],
                               'startRef': {'sourcePath': str(path), 'line': line_number}, 'logIndexes': {index}}
                    if match[2] == identifier: events.append(current)
                    else: foreign.append(current)
                if current is None or current['modelIdentifier'] != identifier: continue
                if re.search(r'preproc_out has|image_tokens->n[xy]|batch_f32 size|decoding image batch', line):
                    current['logIndexes'].add(index)
                    current['metadataLines'].append({'sourcePath': str(path), 'line': line_number, 'text': line.rstrip()})
                for pattern, key in [(r'preproc_out has (\d+) entries', 'preprocessedEntries'),
                                     (r'batch_f32 size = (\d+)', 'bitmapEntries'),
                                     (r'image_tokens->nx = (\d+)', 'nx'), (r'image_tokens->ny = (\d+)', 'ny')]:
                    found = re.search(pattern, line)
                    if found:
                        if key in current: raise RuntimeError('Multiple preprocessing grids/entries for one request')
                        current[key] = int(found[1])
                found = re.search(r'preproc_out has \d+ entries, grid_x = (\d+), grid_y = (\d+), has_overview = (\d+)', line)
                if found: current['tiling'] = list(map(int, found.groups()))
                found = re.search(r'decoding image batch (\d+)/(\d+), n_tokens_batch = (\d+)', line)
                if found: current.setdefault('batches', []).append(list(map(int, found.groups())))
        if digest(path, MAX_LOG) != initial: raise RuntimeError('Raw log changed during parsing')
        receipts.append({'sourcePath': str(path), 'sha256': initial, 'bytes': path.stat().st_size})
    return events, foreign, receipts, load_indexes

def join_events(rows, events, foreign, timezone):
    if len(events) != 24: raise RuntimeError('Expected exactly24 owned runtime events')
    zone = ZoneInfo(timezone)
    parsed = [dt.datetime.fromisoformat(e['localStarted']).replace(tzinfo=zone).astimezone(dt.timezone.utc) for e in events]
    used, records = set(), []
    for row in rows:
        start = aware(row['startedUtc'])
        matches = [i for i, when in enumerate(parsed) if abs((when - start).total_seconds()) < 2]
        if len(matches) != 1 or matches[0] in used: raise RuntimeError('Ambiguous/missing/reused request runtime event')
        index = matches[0]
        used.add(index)
        event = events[index]
        if any(type(event.get(key)) is not int or event[key] <= 0 for key in ('nx', 'ny')):
            raise RuntimeError('Missing/invalid token grid')
        tokens = event['nx'] * event['ny']
        batches = event.get('batches', [])
        if event.get('preprocessedEntries') != 1 or event.get('bitmapEntries') != 1 or event.get('tiling') != [0, 0, 0]:
            raise RuntimeError('Unexpected image entry/bitmap/tiling counts')
        if not batches or [b[0] for b in batches] != list(range(1, len(batches) + 1)) or any(b[1] != len(batches) or b[2] <= 0 for b in batches) or sum(b[2] for b in batches) != tokens:
            raise RuntimeError('Incomplete or mismatched image-token batches')
        keys = ('slot', 'stimulusId', 'arm', 'imageSha256', 'requestSha256', 'modelIdentifier')
        records.append({k: row[k] for k in keys} | {'grid': [event['nx'], event['ny']], 'imageTokens': tokens,
                       'preprocessedEntries': 1, 'bitmapEntries': 1, 'runtimeEvent': event})
    lo = min(aware(r['startedUtc']) for r in rows) - dt.timedelta(seconds=2)
    hi = max(aware(r['startedUtc']) + dt.timedelta(seconds=r.get('elapsedSeconds', 240)) for r in rows) + dt.timedelta(seconds=2)
    for event in foreign:
        when = dt.datetime.fromisoformat(event['localStarted']).replace(tzinfo=zone).astimezone(dt.timezone.utc)
        if lo <= when <= hi: raise RuntimeError('Foreign request interleaved with owned run')
    return records

def audit(plan_path, plan_sha, ledger_path, ledger_sha, cohort_path, cohort_sha, log_paths, out, timezone='America/Chicago'):
    if out.exists(): raise RuntimeError('Fresh output directory required')
    plan = json.loads(pinned(plan_path, plan_sha))
    ledger = json.loads(pinned(ledger_path, ledger_sha))
    cohort = json.loads(pinned(cohort_path, cohort_sha))
    if plan.get('cohortSha256') != cohort_sha: raise RuntimeError('Plan/cohort binding mismatch')
    rows, stimuli = validate_inputs(plan, ledger, cohort)
    validate_payloads(plan, rows, stimuli, ledger_path.parent / 'requests', ledger_path.parent / 'responses')
    arguments = plan.get('arguments', {})
    model_path = plan.get('modelPath', arguments.get('model_path'))
    if not isinstance(model_path, str) or not Path(model_path).is_absolute(): raise RuntimeError('Pinned plan model path required')
    events, foreign, logs, load_indexes = parse_events(log_paths, plan['identifier'], aware(plan['campaignStartedUtc']), min(aware(r['startedUtc']) for r in rows), model_path, timezone)
    records = join_events(rows, events, foreign, timezone)
    indexes = {i for event in events for i in event['logIndexes']}
    if load_indexes: indexes.update(range(min(load_indexes), max(indexes) + 1))
    out.mkdir(parents=True)
    raw = out / 'raw-logs'
    raw.mkdir()
    selected = []
    paths = {}
    for index in sorted(indexes):
        log = logs[index]
        source = Path(log['sourcePath'])
        target = raw / f'{index:03d}-{source.name}'
        shutil.copyfile(source, target)
        if digest(target, MAX_LOG) != log['sha256'] or digest(source, MAX_LOG) != log['sha256']:
            raise RuntimeError('Raw log changed during snapshot')
        paths[str(source)] = str(target.resolve())
        selected.append(log | {'path': str(target.resolve())})
    for record in records:
        event = record['runtimeEvent']
        event.pop('logIndexes')
        for ref in [event['startRef']] + event['metadataLines']:
            ref['path'] = paths[ref['sourcePath']]
    for path, expected in [(plan_path, plan_sha), (ledger_path, ledger_sha), (cohort_path, cohort_sha)]:
        if digest(path) != expected: raise RuntimeError('Input changed before receipt publication')
    result = {'protocol': PROTOCOL, 'complete': True, 'cohortSha256': cohort_sha, 'planSha256': plan_sha,
              'ledgerSha256': ledger_sha, 'records': records, 'rawLogs': selected,
              'extractorSha256': digest(Path(__file__)), 'timezone': timezone,
              'limitations': ['Operator-audited identifier/timestamp/request-byte provenance, not binary/tensor attestation.',
                             'Per-request token grids are logged values; decoder batches are not spatial tiles.',
                             'Supplemental context-bound load metadata is a separate audit.',
                             'Whole referenced raw files may contain unrelated earlier lines; not redacted exports.']}
    (out / 'runtime-evidence.json').write_text(json.dumps(result, indent=2) + '\n')
    return result

def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ('plan', 'ledger', 'cohort', 'logs-dir', 'out'):
        parser.add_argument('--' + key, type=Path, required=True)
    for key in ('plan-sha256', 'ledger-sha256', 'cohort-sha256', 'log-glob'):
        parser.add_argument('--' + key, required=True)
    parser.add_argument('--timezone', default='America/Chicago')
    args = parser.parse_args(argv)
    if '/' in args.log_glob or '\\' in args.log_glob: parser.error('Log glob must select filenames only')
    def order(path):
        try: return (path.name.rsplit('.', 2)[0], int(path.name.rsplit('.', 2)[1]))
        except (ValueError, IndexError): return (path.name, -1)
    logs = sorted(args.logs_dir.resolve().glob(args.log_glob), key=order)
    if not logs: parser.error('No raw log files selected')
    result = audit(args.plan.resolve(), args.plan_sha256, args.ledger.resolve(), args.ledger_sha256,
                   args.cohort.resolve(), args.cohort_sha256, logs, args.out.resolve(), args.timezone)
    print(json.dumps({'complete': result['complete'], 'records': len(result['records']),
                      'rawLogFiles': len(result['rawLogs']), 'evidenceSha256': digest(args.out / 'runtime-evidence.json')}, indent=2))

if __name__ == '__main__': main()
