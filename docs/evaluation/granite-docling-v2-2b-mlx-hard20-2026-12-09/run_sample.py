"""Run the exact MiniMax hard20 crops through local LM Studio's Granite Docling."""
import argparse
import base64
from concurrent.futures import ThreadPoolExecutor, as_completed
import hashlib
import json
from pathlib import Path
import time
import xml.etree.ElementTree as ET

import requests

ROOT = Path(__file__).resolve().parents[3]
BASE = ROOT / '.artifacts/experiments/granite-docling-v2-2b-mlx-hard20-2026-12-09'
SOURCE = ROOT / '.artifacts/experiments/minimax-m4-hard20-2026-12-09'
MODEL = 'granite-docling-v2-2b-mlx'
ENDPOINT = 'http://127.0.0.1:1234/v1/chat/completions'
PROMPT = '<doclang> [<ocr>]'


def sha(path):
    with Path(path).open('rb') as handle:
        return hashlib.file_digest(handle, 'sha256').hexdigest()


def write(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_suffix(path.suffix + '.tmp')
    temporary.write_text(json.dumps(value, ensure_ascii=False, indent=2) + '\n')
    temporary.replace(path)


def request_body(crop):
    content = [dict(type='text', text=PROMPT),
               dict(type='image_url', image_url=dict(
                   url='data:image/png;base64,' + base64.b64encode(crop.read_bytes()).decode(),
                   detail='high'))]
    return dict(model=MODEL, messages=[dict(role='user', content=content)],
                max_tokens=16384, temperature=0, stream=False)


def parse_response(response):
    if response.get('model') != MODEL:
        raise ValueError('Unexpected model: ' + str(response.get('model')))
    choice, = response['choices']
    if choice['finish_reason'] != 'stop':
        raise ValueError('Incomplete response: ' + str(choice['finish_reason']))
    raw = choice['message']['content'].strip()
    try:
        doc = ET.fromstring(raw)
    except ET.ParseError as exc:
        raise ValueError('Invalid DocLang XML: ' + str(exc)) from exc
    if doc.tag != 'doclang':
        raise ValueError('Expected DocLang root')
    # Preserve all emitted text, including inline handwriting/style tags. Never
    # consult references or silently replace malformed/truncated output with empty text.
    parts = []
    if doc.text and doc.text.strip():
        parts.append(doc.text)
    for element in doc:
        parts.append(''.join(element.itertext()))
        if element.tail and element.tail.strip():
            parts.append(element.tail)
    return '\n'.join(parts)


def verified_jobs():
    assert sha(BASE / 'selection.private.json') == sha(SOURCE / 'selection.private.json')
    frozen = json.loads((BASE / 'selection.private.json').read_text())
    jobs = []
    for case in frozen['cases']:
        folder = BASE / 'crops' / case['id']
        receipt = json.loads((folder / 'receipt.json').read_text())
        assert sha(case['image']) == case['imageSha256']
        assert receipt['imageSha256'] == case['imageSha256']
        assert receipt['layoutSha256'] == case['native']['effectiveLayoutSha256']
        assert receipt['nativeOcrSha256'] == case['native']['ocrSha256']
        assert len(receipt['rows']) == case['native']['rows']
        assert [r['row'] for r in receipt['rows']] == list(range(1, len(receipt['rows']) + 1))
        for row in receipt['rows']:
            assert sha(folder / row['file']) == row['pngSha256']
            jobs.append((case, row))
    assert len(frozen['cases']) == 20 and len(jobs) == 1073
    return frozen, jobs


def finalize(frozen, jobs):
    pages = []
    for case in frozen['cases']:
        restored, missing = [], []
        for current, row in jobs:
            if current['id'] != case['id']:
                continue
            path = BASE / 'responses' / case['id'] / f'row-{row["row"]:04d}.json'
            if not path.exists():
                missing.append(dict(row=row['row'], status='not-attempted'))
                continue
            record = json.loads(path.read_text())
            assert record['runSha256'] == sha(BASE / 'run.json')
            if 'text' not in record:
                missing.append(dict(row=row['row'], status='failed', error=record.get('error')))
                continue
            assert record['cropSha256'] == row['pngSha256']
            assert record['text'] == parse_response(record['response'])
            restored.append(dict(row=row['row'], bbox=row['bbox'], text=record['text']))
        folder = BASE / 'outputs' / case['id']
        output = dict(model=MODEL, provider='lmstudio-local', imageSha256=case['imageSha256'],
                      layoutSha256=case['native']['effectiveLayoutSha256'], lines=restored)
        if missing:
            assert not (folder / 'ocr.json').exists()
            write(folder / 'partial-ocr.json', output)
            write(folder / 'failure.json', dict(expectedRows=case['native']['rows'],
                                              receivedRows=len(restored), missing=missing))
        else:
            assert len(restored) == case['native']['rows']
            write(folder / 'ocr.json', output)
            (folder / 'transcription.txt').write_text('\n'.join(r['text'] for r in restored))
        pages.append(dict(id=case['id'], complete=not missing, expectedRows=case['native']['rows'],
                          receivedRows=len(restored), missing=missing))
    result = dict(model=MODEL, pagesTotal=20, pagesComplete=sum(p['complete'] for p in pages),
                  cropsTotal=1073, cropsReceived=sum(p['receivedRows'] for p in pages),
                  cropsAttempted=len(list((BASE / 'responses').glob('*/row-*.json'))),
                  pages=pages)
    write(BASE / 'finalization.json', result)
    return result


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--workers', type=int, default=4)
    parser.add_argument('--preflight', action='store_true')
    opt = parser.parse_args()
    assert 1 <= opt.workers <= 4
    frozen, jobs = verified_jobs()
    protocol = dict(model=MODEL, provider='lmstudio-local', endpoint=ENDPOINT, prompt=PROMPT,
                    maxTokens=16384, temperature=0, batchSize=1,
                    selectionSha256=sha(BASE / 'selection.private.json'),
                    sourceSelection='minimax-m4-hard20-2026-12-09',
                    parser='Strict DocLang XML; join top-level text with newline; retain inline text',
                    protocolDifference='Same frozen crops; native OCR task prompt and one image per request. '
                    'The MiniMax nine-image free-form JSON prompt failed the Granite preflight.',
                    promptSource='https://huggingface.co/ibm-granite/granite-docling-v2-2b-mlx#prompts')
    if (BASE / 'run.json').exists():
        assert json.loads((BASE / 'run.json').read_text()) == protocol
    else:
        write(BASE / 'run.json', protocol)
    contract, executor = sha(BASE / 'run.json'), sha(__file__)
    write(BASE / 'executors' / (executor + '.json'), dict(scriptSha256=executor, workers=opt.workers,
                                                      runSha256=contract, startedUnix=time.time()))
    print(f'Verified 20 frozen pages, {len(jobs)} identical crops; workers={opt.workers}', flush=True)

    def execute(job):
        case, row = job
        path = BASE / 'responses' / case['id'] / f'row-{row["row"]:04d}.json'
        if path.exists():
            previous = json.loads(path.read_text())
            assert previous['runSha256'] == contract and previous['cropSha256'] == row['pngSha256']
            if 'text' in previous:
                assert parse_response(previous['response']) == previous['text']
            return case['id'], 'text' in previous, previous.get('error')
        body = request_body(BASE / 'crops' / case['id'] / row['file'])
        start = time.time()
        record = dict(id=case['id'], row=row['row'], cropSha256=row['pngSha256'], runSha256=contract,
                      executorSha256=executor, startedUnix=start,
                      requestSha256=hashlib.sha256(json.dumps(body, ensure_ascii=False).encode()).hexdigest())
        try:
            response = requests.post(ENDPOINT, json=body, timeout=(10, 900))
            record['httpStatus'] = response.status_code
            try:
                record['response'] = response.json()
            except ValueError:
                record['body'] = response.text
            response.raise_for_status()
            record['text'] = parse_response(record['response'])
        except (requests.RequestException, ValueError, KeyError, TypeError) as exc:
            record['error'] = type(exc).__name__ + ': ' + str(exc)
        record['seconds'] = time.time() - start
        write(path, record)
        return case['id'], 'text' in record, record.get('error')

    start = time.time()
    work = jobs[:1] if opt.preflight else jobs
    successful, failed = 0, []
    with ThreadPoolExecutor(max_workers=opt.workers) as pool:
        futures = {pool.submit(execute, job): job for job in work}
        for number, future in enumerate(as_completed(futures), 1):
            case_id, valid, error = future.result()
            successful += valid
            if not valid:
                failed.append(dict(id=case_id, row=futures[future][1]['row'], error=error))
                print('FAILED', case_id, futures[future][1]['row'], error, flush=True)
            if number % 25 == 0 or number == len(work):
                status = dict(completed=number, total=len(work), successful=successful,
                              failed=len(failed), elapsedSeconds=time.time()-start)
                write(BASE / 'progress.json', status)
                print(json.dumps(status), flush=True)
    if not opt.preflight:
        result = finalize(frozen, jobs)
        write(BASE / 'run-status.json', dict(**result, elapsedSeconds=time.time()-start, failed=failed))
        print(f'FINISHED: {result["pagesComplete"]}/20 pages, {result["cropsReceived"]}/1073 crops', flush=True)
    return 1 if failed else 0


if __name__ == '__main__':
    raise SystemExit(main())
