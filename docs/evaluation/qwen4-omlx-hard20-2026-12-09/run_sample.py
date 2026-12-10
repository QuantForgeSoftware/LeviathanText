"""Run Qwen4 on the original MiniMax crop batches using local oMLX."""
import argparse
import base64
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
from pathlib import Path
import time
from urllib.request import Request, build_opener, ProxyHandler
from urllib.error import HTTPError

ROOT = Path(__file__).resolve().parents[3]
SOURCE = ROOT / '.artifacts/experiments/minimax-m4-hard20-2026-12-09'
BASE = SOURCE.with_name('qwen4-omlx-hard20-2026-12-09')
MODEL = 'Qwen4-35B-A3B-oQ4e-mtp'
ENDPOINT = 'http://127.0.0.1:8000/v1/chat/completions'
SINGLE_PROMPT = ('Transcribe the visible handwritten Greek in this one image. Preserve case, accents, '
                 'breathings, punctuation and spaces. Do not reconstruct missing text. '
                 'Use � for an unreadable character. Reply with only the transcription on a single line. '
                 'Reply exactly [UNREADABLE] if the entire image is unreadable.')


def digest(data):
    return hashlib.sha256(data).hexdigest()


def encode(obj):
    return json.dumps(obj, ensure_ascii=False).encode()


def read(path):
    return json.loads(path.read_bytes())


def write(path, obj):
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_suffix('.tmp')
    temporary.write_text(json.dumps(obj, ensure_ascii=False, indent=2) + '\n')
    temporary.replace(path)


def inputs():
    selection = SOURCE / 'selection.private.json'
    frozen = read(selection)
    prompt = read(SOURCE / 'run.json')['prompt']
    protocol = dict(model=MODEL, provider='oMLX local', endpoint=ENDPOINT, prompt=prompt,
                    selectionSha256=digest(selection.read_bytes()), maxTokens=2048,
                    temperature=0, enableThinking=False, batchSize=9)
    jobs = []
    for c in frozen['cases']:
        folder = SOURCE / 'crops' / c['id']
        receipt = read(folder / 'receipt.json')
        assert receipt['imageSha256'] == c['imageSha256']
        assert receipt['layoutSha256'] == c['native']['effectiveLayoutSha256']
        assert receipt['nativeOcrSha256'] == c['native']['ocrSha256']
        assert [r['row'] for r in receipt['rows']] == list(range(1, c['native']['rows'] + 1))
        batch, size = [], 0
        for r in receipt['rows']:
            raw = (folder / r['file']).read_bytes()
            assert digest(raw) == r['pngSha256'] and len(raw) == r['bytes']
            if len(batch) == 9 or size + r['bytes'] > 12 * 1024 * 1024:
                jobs.append((c['id'], folder, batch))
                batch, size = [], 0
            batch.append(r)
            size += r['bytes']
        if batch:
            jobs.append((c['id'], folder, batch))
    assert len(frozen['cases']) == 20 and len(jobs) == 128
    assert sum(len(rows) for _, _, rows in jobs) == 1073
    return frozen, protocol, jobs


def payload(protocol, folder, rows, plain=False):
    content = [dict(type='text', text=SINGLE_PROMPT if plain else protocol['prompt'])]
    for row in rows:
        raw = (folder / row['file']).read_bytes()
        assert digest(raw) == row['pngSha256']
        content.append(dict(type='image_url', image_url=dict(
            url='data:image/png;base64,' + base64.b64encode(raw).decode(), detail='high')))
    return encode(dict(model=MODEL, messages=[dict(role='user', content=content)],
                       max_tokens=protocol['maxTokens'], temperature=0, stream=False,
                       chat_template_kwargs=dict(enable_thinking=False)))


def parse(response, count, plain=False):
    if response.get('model') != MODEL:
        raise ValueError('Unexpected model: ' + str(response.get('model')))
    choice, = response['choices']
    if choice['finish_reason'] != 'stop':
        raise ValueError('Unexpected finish reason: ' + str(choice['finish_reason']))
    text = choice['message']['content'].strip()
    if text.startswith('```') and text.endswith('```'):
        text = text.split('\n', 1)[1].rsplit('```', 1)[0].strip()
    if plain:
        if not text or text == '[UNREADABLE]':
            return ['']
        if text.startswith(('[', '{', '"', '`')):
            value = json.loads(text)
            if isinstance(value, str):
                return [value]
            if isinstance(value, list) and all(isinstance(item, str) for item in value):
                return ['\n'.join(value)]
            raise ValueError('Expected transcription text')
        return [text]
    lines = json.loads(text)
    if not isinstance(lines, list) or len(lines) != count or not all(isinstance(s, str) for s in lines):
        raise ValueError(f'Expected an array of exactly {count} strings')
    return lines


def infer(protocol, case_id, folder, rows, plain=False):
    directory = 'single-crop-recovery' if plain else 'responses'
    dest = BASE / directory / case_id / f'row-{rows[0]["row"]:04d}-n{len(rows)}.json'
    data = payload(protocol, folder, rows, plain)
    request_hash = digest(data)
    if dest.exists():
        record = read(dest)
        assert record['requestSha256'] == request_hash
        return record
    start = time.time()
    record = dict(id=case_id, firstRow=rows[0]['row'], cropSha256=[r['pngSha256'] for r in rows],
                  requestSha256=request_hash, startedUnix=start)
    req = Request(ENDPOINT, data=data, headers={'Content-Type': 'application/json'})
    opener = build_opener(ProxyHandler({}))
    try:
        try:
            response = opener.open(req, timeout=600)
        except HTTPError as exc:
            response = exc
        with response:
            record['httpStatus'] = response.code
            raw = response.read()
        try:
            record['response'] = json.loads(raw)
        except ValueError:
            record['body'] = raw.decode(errors='replace')
        if record['httpStatus'] != 200:
            raise ValueError(f"HTTP {record['httpStatus']}")
        record['lines'] = parse(record['response'], len(rows), plain)
    except (OSError, ValueError, KeyError, TypeError, AttributeError) as exc:
        record['error'] = f'{type(exc).__name__}: {exc}'
    record['seconds'] = time.time() - start
    write(dest, record)
    return record


def resolve(protocol, job):
    case_id, folder, rows = job
    record = infer(protocol, case_id, folder, rows)
    if 'lines' in record:
        return list(zip(rows, record['lines']))
    if len(rows) == 1:
        return []
    # Preserve the failed batch and retry only its crop subset with fewer images.
    middle = len(rows) // 2
    return resolve(protocol, (case_id, folder, rows[:middle])) + resolve(protocol, (case_id, folder, rows[middle:]))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--preflight', action='store_true')
    parser.add_argument('--recover-singletons', action='store_true')
    parser.add_argument('--workers', type=int, default=2)
    args = parser.parse_args()
    _, protocol, jobs = inputs()
    destination = BASE / 'run.json'
    if destination.exists():
        assert read(destination) == protocol
    else:
        write(destination, protocol)
    if args.recover_singletons:
        source = {(case_id, row['row']): (case_id, folder, [row])
                  for case_id, folder, rows in jobs for row in rows}
        failures = [read(path) for path in sorted((BASE / 'responses').glob('*/row-*-n1.json'))]
        work = [source[r['id'], r['firstRow']] for r in failures if 'lines' not in r]
        write(BASE / 'singleton-recovery.json', dict(prompt=SINGLE_PROMPT, jobs=len(work)))
        with ThreadPoolExecutor(max_workers=args.workers) as pool:
            for i, r in enumerate(pool.map(lambda job: infer(protocol, *job, plain=True), work), 1):
                print(f'{i}/{len(work)} singleton recoveries: {r["id"]} row {r["firstRow"]}',
                      'valid' if 'lines' in r else r['error'], flush=True)
        return
    if args.preflight:
        record = infer(protocol, *jobs[0])
        print({k: v for k, v in record.items() if k != 'response'}, flush=True)
        if 'lines' not in record:
            print(str(record.get('response', record.get('body')))[:2200], flush=True)
        return
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        for i, outcomes in enumerate(pool.map(lambda job: resolve(protocol, job), jobs), 1):
            print(f'{i}/{len(jobs)} batches resolved, {len(outcomes)} valid crops in this batch', flush=True)


if __name__ == '__main__':
    main()
