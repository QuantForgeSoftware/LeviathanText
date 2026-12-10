"""Verify local Granite receipts and independently score the frozen hard20 sample."""
import collections
import hashlib
import json
from pathlib import Path
import subprocess
import unicodedata

from run_sample import BASE, MODEL, ROOT, SOURCE, finalize, parse_response, request_body, sha, verified_jobs, write

PUBLIC = Path(__file__).resolve().parent
ARMS = ('nativeCurrent', 'stock', 'graniteDoclingV2')


def normalize(value, folded):
    value = unicodedata.normalize('NFC', value)
    return unicodedata.normalize('NFC', value.casefold()) if folded else value


def distance(a, b):
    if not a:
        return len(b)
    eq = {}
    for i, char in enumerate(a):
        eq[char] = eq.get(char, 0) | (1 << i)
    vp, vn, score, top = ~0, 0, len(a), 1 << (len(a)-1)
    for char in b:
        x = eq.get(char, 0) | vn
        d = (((x & vp) + vp) ^ vp) | x
        hp, hn = vn | ~(d | vp), vp & d
        score += bool(hp & top) - bool(hn & top)
        hp, hn = (hp << 1) | 1, hn << 1
        vp, vn = hn | ~(d | hp), d & hp
    return score


def aggregate(scores):
    scores = list(scores)
    result = dict(pages=len(scores))
    for profile in ('caseInsensitive', 'strict'):
        edits = sum(s[profile]['edits'] for s in scores)
        denominator = sum(s[profile]['referenceScalars'] for s in scores)
        result[profile] = dict(edits=edits, referenceScalars=denominator,
                               cer=edits/denominator if denominator else None)
    return result


def main():
    assert unicodedata.unidata_version == '15.0.0'
    frozen, jobs = verified_jobs()
    finalization = finalize(frozen, jobs)
    records, restored = [], collections.defaultdict(list)
    contract = sha(BASE / 'run.json')
    for case, row in jobs:
        path = BASE / 'responses' / case['id'] / f'row-{row["row"]:04d}.json'
        if not path.exists():
            continue
        record = json.loads(path.read_text())
        assert record['id'] == case['id'] and record['row'] == row['row']
        assert record['runSha256'] == contract and record['cropSha256'] == row['pngSha256']
        body = request_body(BASE / 'crops' / case['id'] / row['file'])
        assert hashlib.sha256(json.dumps(body, ensure_ascii=False).encode()).hexdigest() == record['requestSha256']
        if 'text' in record:
            assert record['httpStatus'] == 200 and parse_response(record['response']) == record['text']
            restored[case['id']].append(dict(row=row['row'], bbox=row['bbox'], text=record['text']))
        records.append(record)
    cases, pairs, checks = [], [], []
    for case in frozen['cases']:
        assert hashlib.sha256(case['reference'].encode()).hexdigest() == case['referenceSha256']
        item = {k: case[k] for k in ('rank', 'id', 'witness', 'folio', 'imageSha256', 'referenceSha256')}
        item.update(rows=case['native']['rows'], layoutSha256=case['native']['effectiveLayoutSha256'], scores={})
        for arm in ARMS:
            if arm == 'graniteDoclingV2':
                path = BASE / 'outputs' / case['id'] / 'ocr.json'
                if not path.exists():
                    item['scores'][arm] = dict(status='incomplete', receivedRows=len(restored[case['id']]))
                    continue
            else:
                baseline = case['baseline']['arms'][arm]
                path = Path(baseline['source'].replace('[workspace]', str(ROOT)))
                assert sha(path) == baseline['ocrSha256']
            output = json.loads(path.read_text())
            if arm == 'graniteDoclingV2':
                assert output['model'] == MODEL and output['provider'] == 'lmstudio-local'
                assert output['imageSha256'] == case['imageSha256']
                assert output['layoutSha256'] == case['native']['effectiveLayoutSha256']
                assert output['lines'] == restored[case['id']]
                assert len(output['lines']) == case['native']['rows']
            text = '\n'.join(row['text'] for row in output['lines'])
            if arm == 'graniteDoclingV2':
                assert (path.parent / 'transcription.txt').read_text() == text
            scores = dict(status='success', ocrSha256=sha(path), outputRows=len(output['lines']),
                          emptyRows=sum(not row['text'].strip() for row in output['lines']),
                          replacementCharacters=text.count('\ufffd'))
            for profile, folded in [('caseInsensitive', True), ('strict', False)]:
                ref, hyp = normalize(case['reference'], folded), normalize(text, folded)
                edits = distance(ref, hyp)
                denominator = case['baseline']['referenceCasefoldScalars' if folded else 'referenceStrictScalars']
                assert len(ref) == denominator
                if arm != 'graniteDoclingV2':
                    assert edits == case['baseline']['arms'][arm][profile + 'Edits']
                scores[profile] = dict(edits=edits, referenceScalars=len(ref), cer=edits/len(ref))
                pairs.extend([' '.join(str(ord(c)) for c in ref), ' '.join(str(ord(c)) for c in hyp)])
                checks.append((case['id'], arm, profile, edits))
            item['scores'][arm] = scores
        cases.append(item)
    source = ROOT / '.artifacts/experiments/csntm-complete-rerun-2026-12-08/independent-distance.cpp'
    binary = BASE / 'independent-distance'
    subprocess.run(['clang++', '-O3', '-std=c++17', str(source), '-o', str(binary)], check=True)
    result = subprocess.run([str(binary)], input='\n'.join(pairs)+'\n', text=True, capture_output=True, check=True)
    actual = [int(value) for value in result.stdout.split()]
    assert len(actual) == len(checks)
    assert all(value == check[3] for value, check in zip(actual, checks))
    for path, digest in frozen['publicationPins'].items():
        assert sha(path) == digest, 'Existing benchmark file changed: ' + path
    summary = {arm: aggregate(c['scores'][arm] for c in cases if c['scores'][arm]['status']=='success') for arm in ARMS}
    complete = [c for c in cases if c['scores']['graniteDoclingV2']['status']=='success']
    matched = {arm: aggregate(c['scores'][arm] for c in complete) for arm in ARMS[:2]}
    paired = {}
    for arm in ARMS[:2]:
        paired[arm] = {}
        for profile in ('caseInsensitive', 'strict'):
            differences = [c['scores']['graniteDoclingV2'][profile]['edits']-c['scores'][arm][profile]['edits'] for c in complete]
            paired[arm][profile] = dict(better=sum(d<0 for d in differences), tie=sum(d==0 for d in differences), worse=sum(d>0 for d in differences))
    usage = collections.Counter()
    for record in records:
        for key, value in record.get('response', {}).get('usage', {}).items():
            if isinstance(value, (int, float)):
                usage[key] += value
    controls = []
    for path in sorted((BASE / 'controls').glob('*.json')):
        control = json.loads(path.read_text())
        prediction = parse_response(control['response'])
        controls.append(dict(id=path.stem, exactMatch=prediction==control['expected'],
                             expected=control['expected'], actual=prediction))
    report = dict(status='complete' if finalization['pagesComplete']==20 else 'evaluation-complete-with-failures' if len(records)==1073 else 'incomplete',
                  evaluationComplete=len(records)==1073, model=MODEL, provider='lmstudio-local',
                  selection=frozen['selection'], selectionSha256=sha(BASE/'selection.private.json'),
                  sourceSelectionSha256=sha(SOURCE/'selection.private.json'), runSha256=contract,
                  protocol=json.loads((BASE/'run.json').read_text()), pages=20, crops=1073,
                  witnessCounts=frozen['witnessCounts'], summary=summary, matchedBaselineSummary=matched,
                  pairedComparisons=paired, cases=cases, finalization=finalization,
                  requests=len(records), validResponses=sum('text' in r for r in records),
                  emptyResponses=sum('text' in r and not r['text'].strip() for r in records),
                  httpStatusCounts=dict(collections.Counter(str(r.get('httpStatus')) for r in records)),
                  usage=dict(usage), run=json.loads((BASE/'run-status.json').read_text()),
                  controls=controls, diagnosticRequests=4+len(list((BASE/'timing-controls').glob('*.json'))),
                  observedWallSeconds=max(r['startedUnix']+r['seconds'] for r in records)-min(r['startedUnix'] for r in records),
                  verification=dict(independentScores=len(checks), method='Myers bit-vector versus independent C++ dynamic programming',
                                    unicodeVersion=unicodedata.unidata_version, cropHashesVerified=1073,
                                    sourceHashesVerified=True, requestPayloadsReconstructed=len(records),
                                    outputsReconstructedFromRawResponses=True, selectionIdenticalToMiniMax=True,
                                    publicationFilesUnchanged=len(frozen['publicationPins']),
                                    scorerSha256=sha(__file__), runnerSha256=sha(PUBLIC/'run_sample.py'),
                                    independentCppSourceSha256=sha(source)),
                  limitations=['Retrospective 20-page stress sample selected for highest native case-insensitive CER; not representative or unseen.',
                               'Same frozen line crops and reference scoring as MiniMax; Granite uses its native OCR task prompt, one image per request, temperature 0 and 16384 max tokens. Not an identical-prompt comparison.',
                               'Frozen native line coverage; no fresh layout detection.',
                               'Case-insensitive NFC/full-fold/NFC CER retains accents, punctuation, spaces and line breaks; strict NFC CER is secondary.',
                               'Valid empty DocLang outputs are scored as empty transcriptions. Invalid or truncated responses leave their whole pages incomplete.',
                               'LM Studio token counts are reported as received; image token accounting is not independently established.',
                               'Synthetic printed Greek control produced empty output; English control was exact.'])
    write(PUBLIC / 'sample-counts.json', report)
    print(json.dumps({k: report[k] for k in ('status', 'summary', 'pairedComparisons', 'validResponses', 'emptyResponses', 'verification')}, indent=2))


if __name__ == '__main__':
    main()
