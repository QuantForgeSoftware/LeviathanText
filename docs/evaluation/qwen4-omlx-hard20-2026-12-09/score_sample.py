"""Verify saved oMLX requests and compare all available matched CER scores."""
from collections import Counter, defaultdict
from pathlib import Path
import subprocess
import unicodedata

from run_sample import BASE, ROOT, digest, inputs, parse, payload, read, write

PUBLIC = Path(__file__).resolve().parent
EVALUATION = PUBLIC.parent
GRANITE = EVALUATION / 'granite-docling-v2-2b-mlx-hard20-2026-12-09'
ARCHIVE = ROOT / '.artifacts/experiments/csntm-complete-rerun-2026-12-08'
NEON = ROOT / '.artifacts/experiments/closest-15-batch-2026-12-08/scoring/historical-casefold-counts.json'


def normalize(value, fold):
    value = unicodedata.normalize('NFC', value)
    return unicodedata.normalize('NFC', value.casefold()) if fold else value


def distance(reference, hypothesis):
    if not reference:
        return len(hypothesis)
    masks = defaultdict(int)
    for i, char in enumerate(reference):
        masks[char] |= 1 << i
    positive, negative, edits = ~0, 0, len(reference)
    top = 1 << (len(reference) - 1)
    for char in hypothesis:
        x = masks[char] | negative
        d = (((x & positive) + positive) ^ positive) | x
        hp, hn = negative | ~(d | positive), positive & d
        edits += bool(hp & top) - bool(hn & top)
        hp, hn = (hp << 1) | 1, hn << 1
        positive, negative = hn | ~(d | hp), d & hp
    return edits


def aggregate(scores):
    results = dict(pages=len(scores))
    for profile in ('caseInsensitive', 'strict'):
        edits = sum(row[profile]['edits'] for row in scores)
        refs = sum(row[profile]['referenceScalars'] for row in scores)
        results[profile] = dict(edits=edits, referenceScalars=refs, cer=edits / refs if refs else None)
    return results


def main():
    assert unicodedata.unidata_version == '15.0.0'
    frozen, protocol, jobs = inputs()
    assert protocol == read(BASE / 'run.json')
    granite = read(GRANITE / 'sample-counts.json')
    assert granite['selectionSha256'] == protocol['selectionSha256']
    prior = {row['id']: row for row in granite['cases']}
    historical = read(NEON)
    archived = {row['imageSha256']: row for row in historical['cases'] if row['arm'] == 'edition'}
    archived_pages = {p['imageSha256']: p for c in read(ARCHIVE / 'historical-neon-comparison.json')['cohorts'] for p in c['pages']}
    restored = defaultdict(dict)
    raw_receipts = []
    for path in sorted((BASE / 'responses').glob('*/*.json')):
        raw_receipts.append(read(path))
    receipts = {(r['id'], r['firstRow'], len(r['cropSha256'])): r for r in raw_receipts}
    assert len(receipts) == len(raw_receipts)
    checked = set()
    recovery = {}
    for path in sorted((BASE / 'single-crop-recovery').glob('*/*.json')):
        record = read(path)
        recovery[record['id'], record['firstRow']] = record
    recovered = set()

    def restore(case_id, folder, rows):
        key = (case_id, rows[0]['row'], len(rows))
        record = receipts[key]
        checked.add(key)
        assert record['cropSha256'] == [row['pngSha256'] for row in rows]
        assert digest(payload(protocol, folder, rows)) == record['requestSha256']
        if 'lines' in record:
            assert record['httpStatus'] == 200 and parse(record['response'], len(rows)) == record['lines']
            for row, text in zip(rows, record['lines']):
                assert row['row'] not in restored[case_id]
                restored[case_id][row['row']] = dict(row=row['row'], bbox=row['bbox'], text=text)
        elif len(rows) > 1:
            mid = len(rows) // 2
            restore(case_id, folder, rows[:mid])
            restore(case_id, folder, rows[mid:])
        elif (case_id, rows[0]['row']) in recovery:
            recovery_key = case_id, rows[0]['row']
            record = recovery[recovery_key]
            assert record['cropSha256'] == [rows[0]['pngSha256']]
            assert digest(payload(protocol, folder, rows, plain=True)) == record['requestSha256']
            try:
                lines = parse(record['response'], 1, plain=True) if record.get('httpStatus') == 200 else None
            except (ValueError, KeyError, TypeError, AttributeError):
                lines = None
            if 'lines' in record:
                assert lines == record['lines']
            if lines is not None:
                row = rows[0]
                restored[case_id][row['row']] = dict(row=row['row'], bbox=row['bbox'], text=lines[0])
            recovered.add(recovery_key)

    for job in jobs:
        restore(*job)
    assert checked == receipts.keys()
    assert recovered == recovery.keys()
    raw_receipts.extend(recovery.values())
    pairs, expected, cases = [], [], []
    for case in frozen['cases']:
        case_id = case['id']
        assert digest(Path(case['image']).read_bytes()) == case['imageSha256']
        assert digest(case['reference'].encode()) == case['referenceSha256']
        source = prior[case_id]
        assert all(source[k] == case[k] for k in ('imageSha256', 'referenceSha256', 'rank'))
        scores = dict(source['scores'])
        rows = [row for _, row in sorted(restored[case_id].items())]
        missing = sorted(set(range(1, case['native']['rows'] + 1)) - restored[case_id].keys())
        output = dict(model=protocol['model'], imageSha256=case['imageSha256'],
                      layoutSha256=case['native']['effectiveLayoutSha256'], lines=rows, missingRows=missing)
        write(BASE / 'outputs' / case_id / ('partial-ocr.json' if missing else 'ocr.json'), output)
        scores['qwen'] = dict(status='incomplete' if missing else 'success', missingRows=missing)

        def score(text):
            counts = dict(status='success')
            for profile, fold in [('caseInsensitive', True), ('strict', False)]:
                ref, hyp = [normalize(s, fold) for s in (case['reference'], text)]
                edits = distance(ref, hyp)
                counts[profile] = dict(edits=edits, referenceScalars=len(ref), cer=edits / len(ref))
                pairs.extend(' '.join(str(ord(c)) for c in s) for s in (ref, hyp))
                expected.append(edits)
            return counts

        if not missing:
            scores['qwen'] = score('\n'.join(r['text'] for r in rows))
        neon = archived.get(case['imageSha256'])
        if neon and archived_pages[case['imageSha256']]['referenceSha256'] == case['referenceSha256']:
            texts = []
            for item in neon['ocrSources']:
                path = ROOT / item['path']
                assert digest(path.read_bytes()) == item['sha256']
                texts.extend(line['text'] for line in read(path)['lines'])
            scores['neon'] = score('\n'.join(texts))
        else:
            scores['neon'] = dict(status='no verified archived match')
        cases.append(dict(id=case_id, rank=case['rank'], rows=case['native']['rows'],
                          imageSha256=case['imageSha256'], referenceSha256=case['referenceSha256'], scores=scores))
    executable = BASE / 'independent-distance'
    subprocess.run(['clang++', '-std=c++17', '-O3', str(ARCHIVE/'independent-distance.cpp'), '-o', str(executable)], check=True)
    check = subprocess.run([str(executable)], input='\n'.join(pairs)+'\n', text=True, capture_output=True, check=True)
    assert list(map(int, check.stdout.split())) == expected
    labels = dict(qwen='LT + Qwen4', nativeCurrent='Plain LT', neon='LT + Neon',
                  graniteDoclingV2='LT + Granite Docling', stock='Stock Kraken')
    summary, matched = {}, {}
    for arm in labels:
        summary[arm] = aggregate([p['scores'][arm] for p in cases if p['scores'][arm]['status'] == 'success'])
        overlap = [p['scores'] for p in cases if all(p['scores'][k]['status'] == 'success' for k in ('qwen', arm))]
        comparison = dict(qwen=aggregate([p['qwen'] for p in overlap]), baseline=aggregate([p[arm] for p in overlap]))
        diff = [p['qwen']['caseInsensitive']['edits'] - p[arm]['caseInsensitive']['edits'] for p in overlap]
        comparison.update(better=sum(d < 0 for d in diff), tied=sum(d == 0 for d in diff), worse=sum(d > 0 for d in diff))
        matched[arm] = comparison
    usable_rows = sum(len(r) for r in restored.values())
    usage = Counter()
    for r in raw_receipts:
        for key in ('prompt_tokens', 'completion_tokens'):
            usage[key] += r.get('response', {}).get('usage', {}).get(key, 0) or 0
    history = {cohort: scores['edition'] for cohort, scores in historical['summary'].items()}
    evidence = dict(protocol=protocol, summary=summary, paired=matched, cases=cases,
                    originalBatches=len(jobs), verifiedRequests=len(raw_receipts),
                    singleCropRecoveryRequests=len(recovery),
                    invalidResponses=sum('lines' not in r for r in raw_receipts),
                    validCrops=usable_rows, emptyCrops=sum(not row['text'].strip() for rows in restored.values() for row in rows.values()),
                    independentlyVerifiedDistances=len(expected), usage=dict(usage),
                    wallSeconds=max(r['startedUnix'] + r['seconds'] for r in raw_receipts) - min(r['startedUnix'] for r in raw_receipts),
                    historicalNeonSeparateCohorts=history)
    write(PUBLIC / 'sample-counts.json', evidence)
    print(summary, matched, usable_rows, len(checked), flush=True)


if __name__ == '__main__':
    main()
