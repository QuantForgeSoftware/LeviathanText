"""Resume the frozen DeepSeek V4.1 Flash 1017 sample; credentials stay in memory and out of artifacts."""
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import time
import threading
import uuid
from concurrent.futures import ThreadPoolExecutor, as_completed

import requests

ROOT = Path(__file__).resolve().parents[3]
BASE = ROOT / '.artifacts/experiments/deepseek-v4.1-flash1017-hard20-2026-12-09'
PROMPT = ('Transcribe each supplied image in attachment order. Each image shows one line of handwritten Greek. '
          'Preserve case, accents, breathings, punctuation and spaces. Render abbreviations as written. '
          'Use the visible text of each line. Make a brief visual inspection and commit to your best reading; '
          'do not repeatedly speculate or reconstruct missing text from memory. '
          'Use the replacement character \uFFFD for unreadable characters, or an empty string if the entire line is unreadable. '
          'Return ONLY a JSON array of strings, exactly one string per image, '
          'in attachment order. Do not supply commentary or Markdown fences.')
ENDPOINT = 'https://opencode.ai/inference/go/openai/v1/chat/completions'


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def write(path, data):
    tmp = path.with_suffix(path.suffix + '.tmp')
    tmp.write_text(json.dumps(data, ensure_ascii=False, indent=2) + '\n')
    tmp.replace(path)


def parse_response(body, count):
    if body.get('model') not in ('deepseek-v4.1-flash', 'DeepSeek-V4.1-Flash-1017', 'deepseek/deepseek-v4.1-flash-1017'):
        raise ValueError('Unexpected reported model: ' + str(body.get('model')))
    choice, = body['choices']
    if choice['finish_reason'] != 'stop':
        raise ValueError('Incomplete response: ' + str(choice['finish_reason']))
    content = choice['message']['content'].strip()
    if content.startswith('```') and content.endswith('```'):
        content = content.split('\n', 1)[1].rsplit('```', 1)[0].strip()
    lines = json.loads(content)
    if not isinstance(lines, list) or len(lines) != count or not all(isinstance(x, str) for x in lines):
        raise ValueError('Expected exactly one string per input crop')
    return lines


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--workers', type=int, default=3)
    ap.add_argument('--preflight', action='store_true')
    opt = ap.parse_args()
    frozen = json.loads((BASE / 'selection.private.json').read_text())
    auth = json.loads((Path.home() / '.local/share/opencode/auth.json').read_text())
    key = os.environ.get('OPENCODE_GO_API_KEY') or auth['opencode-go']['key']
    run = BASE / 'run.json'
    protocol = dict(model='deepseek-v4.1-flash', provider='opencode-go', endpoint=ENDPOINT,
                    prompt=PROMPT, reasoningEffort='low', maxCompletionTokens=32768,
                    selectionSha256=sha(BASE / 'selection.private.json'), batchSize=9,
                    scriptSha256=sha(__file__))
    if run.exists():
        prior = json.loads(run.read_text())
        assert all(prior[k] == v for k, v in protocol.items() if k != 'scriptSha256'), 'Inference protocol changed'
        session = prior['session']
    else:
        session = 'leviathan-hard20-' + str(uuid.uuid4())
        write(run, dict(**protocol, session=session))
    headers = {'Authorization': 'Bearer ' + key, 'Content-Type': 'application/json',
               'User-Agent': 'LeviathanText-evaluation/1.0 (Codex)', 'x-opencode-session': session}
    stop_for_quota = threading.Event()
    executors = BASE / 'executors'; executors.mkdir(exist_ok=True)
    write(executors / (sha(__file__) + '.json'), dict(scriptSha256=sha(__file__),runSha256=sha(run),workers=opt.workers,
          note='Implementation revisions may change scheduling and quota handling; frozen inference fields must match.'))
    jobs = []
    for c in frozen['cases']:
        folder = BASE / 'crops' / c['id']
        receipt = json.loads((folder / 'receipt.json').read_text())
        assert receipt['imageSha256'] == c['imageSha256']
        assert receipt['layoutSha256'] == c['native']['effectiveLayoutSha256']
        assert len(receipt['rows']) == c['native']['rows']
        current, size = [], 0
        for r in receipt['rows']:
            assert sha(folder / r['file']) == r['pngSha256']
            if len(current) == 9 or size + r['bytes'] > 12 * 1024 * 1024:
                jobs.append((c, current)); current, size = [], 0
            current.append(r); size += r['bytes']
        if current:
            jobs.append((c, current))
    print(f'Frozen {len(frozen["cases"])} pages, {len(jobs)} batches', flush=True)

    def batch(job):
        c, rows = job
        out = BASE / 'responses' / c['id']; out.mkdir(parents=True, exist_ok=True)
        stem = f'batch-{rows[0]["row"]:04d}'
        result = out / (stem + '.json')
        hashes = [r['pngSha256'] for r in rows]
        if result.exists():
            saved = json.loads(result.read_text())
            assert saved['cropSha256'] == hashes and saved['runSha256'] == sha(run)
            assert parse_response(saved['response'], len(rows)) == saved['lines']
            return c['id'], rows[0]['row'], 'cached'
        attempts = sorted(out.glob(stem + '.attempt-*.json'))
        for path in attempts:
            previous = json.loads(path.read_text())
            if (previous.get('runSha256') == sha(run) and previous.get('httpStatus') == 200
                    and previous.get('error', '').startswith('ValueError:')):
                return c['id'], rows[0]['row'], 'failed-completion-retained'
        if stop_for_quota.is_set():
            return c['id'], rows[0]['row'], 'pending-quota'
        content = [{'type': 'text', 'text': PROMPT}]
        for r in rows:
            data = (BASE / 'crops' / c['id'] / r['file']).read_bytes()
            content.append({'type': 'image_url', 'image_url': {'url': 'data:image/png;base64,' + base64.b64encode(data).decode(), 'detail': 'high'}})
        body = dict(model='deepseek-v4.1-flash', messages=[{'role': 'user', 'content': content}],
                    reasoning_effort='low', max_completion_tokens=32768, stream=False)
        request_hash = hashlib.sha256(json.dumps(body, ensure_ascii=False).encode()).hexdigest()
        # Every attempt gets its own receipt, including failures. Never overwrite a paid response.
        for attempt in range(len(attempts) + 1, len(attempts) + 4):
            start = time.time()
            record = dict(id=c['id'], firstRow=rows[0]['row'], rows=len(rows), cropSha256=hashes,
                          runSha256=sha(run), executorSha256=sha(__file__), requestSha256=request_hash, startedUnix=start, attempt=attempt)
            try:
                response = requests.post(ENDPOINT, headers=headers, json=body, timeout=(30, 900))
                record.update(httpStatus=response.status_code, seconds=time.time()-start)
                try:
                    record['response'] = response.json()
                except ValueError:
                    record['body'] = response.text[:3000]
                assert key not in json.dumps(record), 'Credential echoed by provider'
                if response.status_code == 200:
                    record['lines'] = parse_response(record['response'], len(rows))
                    write(out / f'{stem}.attempt-{attempt}.json', record)
                    write(result, record)
                    return c['id'], rows[0]['row'], f'ok {record["seconds"]:.1f}s'
                record['error'] = f'HTTP {response.status_code}'
                write(out / f'{stem}.attempt-{attempt}.json', record)
                if record.get('response',{}).get('error',{}).get('type') == 'GoUsageLimitError':
                    stop_for_quota.set()
                    return c['id'], rows[0]['row'], 'pending-quota'
                if response.status_code not in (429, 500, 502, 503, 504):
                    raise RuntimeError(f'{c["id"]} {stem}: HTTP {response.status_code}; see saved receipt')
                delay = min(float(response.headers.get('Retry-After', '15')), 60)
            except (requests.RequestException, ValueError) as e:
                record.update(error=type(e).__name__ + ': ' + str(e), seconds=time.time()-start)
                assert key not in json.dumps(record)
                write(out / f'{stem}.attempt-{attempt}.json', record)
                if isinstance(e, ValueError):
                    raise RuntimeError(f'{c["id"]} {stem}: invalid completion saved; no automatic identical retry') from e
                delay = 10
            print('RETRY', c['id'], stem, record.get('error'), flush=True)
            time.sleep(delay)
        raise RuntimeError(f'{c["id"]} {stem}: attempts exhausted')

    work = jobs[:1] if opt.preflight else jobs
    failed = []
    with ThreadPoolExecutor(max_workers=opt.workers) as pool:
        futures = {pool.submit(batch, j): j for j in work}
        for k, f in enumerate(as_completed(futures), 1):
            try:
                outcome = f.result()
                if outcome[2] == 'failed-completion-retained':
                    failed.append(outcome)
                if outcome[2] != 'pending-quota':
                    print(k, '/', len(work), *outcome, flush=True)
            except Exception as exc:
                c, batch_rows = futures[f]
                failed.append((c['id'],batch_rows[0]['row'],str(exc)))
                print('FAILED',c['id'],batch_rows[0]['row'],str(exc),flush=True)
    if opt.preflight:
        return 2 if stop_for_quota.is_set() else 1 if failed else 0
    complete_pages = 0
    for c in frozen['cases']:
        rows = []
        missing = False
        for case, batch_rows in jobs:
            if case['id'] != c['id']:
                continue
            path = BASE / 'responses' / c['id'] / f'batch-{batch_rows[0]["row"]:04d}.json'
            if not path.exists():
                missing = True
                continue
            saved = json.loads(path.read_text())
            rows.extend(dict(bbox=r['bbox'], text=t, row=r['row']) for r,t in zip(batch_rows,saved['lines']))
        if missing:
            continue
        assert len(rows) == c['native']['rows']
        complete_pages += 1
        out = BASE / 'outputs' / c['id']; out.mkdir(parents=True, exist_ok=True)
        write(out / 'ocr.json', dict(model='deepseek-v4.1-flash',provider='opencode-go',imageSha256=c['imageSha256'],
                                   layoutSha256=c['native']['effectiveLayoutSha256'],lines=rows))
        (out / 'transcription.txt').write_text('\n'.join(r['text'] for r in rows))
    write(BASE/'run-status.json',dict(completePages=complete_pages,quotaBlocked=stop_for_quota.is_set(),failedBatches=failed))
    print(f'RUN FINISHED: {complete_pages}/20 complete pages; quota blocked: {stop_for_quota.is_set()}',flush=True)
    return 2 if stop_for_quota.is_set() else 1 if failed else 0


if __name__ == '__main__':
    raise SystemExit(main())
