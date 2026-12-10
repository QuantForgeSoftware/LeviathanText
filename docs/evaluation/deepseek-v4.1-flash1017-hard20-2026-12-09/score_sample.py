"""Score the frozen sample, verify distances with independent C++ DP, preserve all baselines."""
import collections
import base64
import hashlib
import json
from pathlib import Path
import subprocess
import unicodedata

from run_sample import parse_response

ROOT = Path(__file__).resolve().parents[3]
BASE = ROOT / '.artifacts/experiments/deepseek-v4.1-flash1017-hard20-2026-12-09'
PUBLIC = Path(__file__).resolve().parent


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def normalize(s, folded):
    s = unicodedata.normalize('NFC', s)
    return unicodedata.normalize('NFC', s.casefold()) if folded else s


def distance(a, b):
    if not a:
        return len(b)
    eq = {}
    for i, c in enumerate(a):
        eq[c] = eq.get(c, 0) | (1 << i)
    vp, vn, score, top = ~0, 0, len(a), 1 << (len(a)-1)
    for c in b:
        x = eq.get(c, 0) | vn
        d = (((x & vp) + vp) ^ vp) | x
        hp, hn = vn | ~(d | vp), vp & d
        score += bool(hp & top) - bool(hn & top)
        hp, hn = (hp << 1) | 1, hn << 1
        vp, vn = hn | ~(d | hp), d & hp
    return score


def main():
    frozen = json.loads((BASE / 'selection.private.json').read_text())
    assert unicodedata.unidata_version == '15.0.0'
    rows, pairs, checks = [], [], []
    crop_count = 0
    verified_batches = 0
    for c in frozen['cases']:
        baseline = c['baseline']
        assert sha(c['image']) == c['imageSha256']
        assert hashlib.sha256(c['reference'].encode()).hexdigest() == c['referenceSha256']
        crop_dir = BASE / 'crops' / c['id']
        receipt = json.loads((crop_dir / 'receipt.json').read_text())
        assert receipt['imageSha256'] == c['imageSha256']
        assert receipt['layoutSha256'] == c['native']['effectiveLayoutSha256']
        assert receipt['nativeOcrSha256'] == c['native']['ocrSha256']
        assert len(receipt['rows']) == c['native']['rows']
        for r in receipt['rows']:
            assert sha(crop_dir / r['file']) == r['pngSha256']
            crop_count += 1
        row = {k:c[k] for k in ('rank','id','witness','folio','imageSha256','referenceSha256')}
        row['rows'] = len(receipt['rows'])
        row['layoutSha256'] = receipt['layoutSha256']
        row['scores'] = {}
        for arm in ('nativeCurrent','stock','deepseekV41Flash'):
            if arm == 'deepseekV41Flash':
                path = BASE / 'outputs' / c['id'] / 'ocr.json'
                if not path.exists():
                    failure = path.parent/'failure.json'
                    row['scores'][arm] = {'status':'incomplete' if failure.exists() else 'not-run'}
                    if failure.exists():
                        row['scores'][arm]['failure'] = json.loads(failure.read_text())
                        row['scores'][arm]['status'] = row['scores'][arm]['failure']['status']
                    continue
            else:
                entry = baseline['arms'][arm]
                path = Path(entry['source'].replace('[workspace]', str(ROOT)))
                assert sha(path) == entry['ocrSha256']
            obj = json.loads(path.read_text())
            if arm == 'deepseekV41Flash':
                assert obj['model'] == 'deepseek-v4.1-flash' and obj['provider'] == 'opencode-go'
                assert obj['imageSha256'] == c['imageSha256']
                assert obj['layoutSha256'] == receipt['layoutSha256']
                restored = []
                responses = BASE / 'responses' / c['id']
                for batch_path in sorted(responses.glob('batch-*.json')):
                    if '.attempt-' in batch_path.name:
                        continue
                    batch = json.loads(batch_path.read_text())
                    assert batch['runSha256'] == sha(BASE/'run.json')
                    assert batch['httpStatus'] == 200
                    assert batch['firstRow'] == len(restored) + 1
                    crops = receipt['rows'][len(restored):len(restored)+batch['rows']]
                    assert batch['cropSha256'] == [r['pngSha256'] for r in crops]
                    protocol = json.loads((BASE/'run.json').read_text())
                    content = [{'type':'text','text':protocol['prompt']}]
                    content.extend({'type':'image_url','image_url':{'url':'data:image/png;base64,'+base64.b64encode((crop_dir/r['file']).read_bytes()).decode(),'detail':'high'}} for r in crops)
                    request = dict(model=protocol['model'],messages=[{'role':'user','content':content}],reasoning_effort=protocol['reasoningEffort'],max_completion_tokens=protocol['maxCompletionTokens'],stream=False)
                    assert hashlib.sha256(json.dumps(request,ensure_ascii=False).encode()).hexdigest() == batch['requestSha256']
                    assert parse_response(batch['response'],len(crops)) == batch['lines']
                    restored.extend(dict(bbox=r['bbox'],text=t,row=r['row']) for r,t in zip(crops,batch['lines']))
                    verified_batches += 1
                assert len(restored) == c['native']['rows']
                assert restored == obj['lines']
                assert (path.parent/'transcription.txt').read_text() == '\n'.join(r['text'] for r in restored)
            text = '\n'.join(r['text'] for r in obj['lines'])
            scores = {'status':'success', 'ocrSha256':sha(path), 'outputRows':len(obj['lines']),
                      'emptyRows':sum(not r['text'].strip() for r in obj['lines']),
                      'replacementCharacters':text.count('\uFFFD')}
            for name, folded in [('caseInsensitive',True),('strict',False)]:
                ref, hyp = normalize(c['reference'],folded), normalize(text,folded)
                edits = distance(ref,hyp)
                if arm != 'deepseekV41Flash':
                    assert edits == baseline['arms'][arm][name+'Edits'], (c['id'],arm,name)
                denom = baseline['referenceCasefoldScalars' if folded else 'referenceStrictScalars']
                assert len(ref) == denom
                scores[name] = {'edits':edits,'referenceScalars':len(ref),'cer':edits/len(ref)}
                pairs.extend([' '.join(str(ord(x)) for x in ref),' '.join(str(ord(x)) for x in hyp)])
                checks.append((c['id'],arm,name,edits))
            row['scores'][arm] = scores
        rows.append(row)
    source = ROOT / '.artifacts/experiments/csntm-complete-rerun-2026-12-08/independent-distance.cpp'
    binary = BASE / 'independent-distance'
    subprocess.run(['clang++','-O3','-std=c++17',str(source),'-o',str(binary)],check=True)
    result = subprocess.run([str(binary)],input='\n'.join(pairs)+'\n',text=True,capture_output=True,check=True)
    actual = [int(x) for x in result.stdout.split()]
    assert len(actual) == len(checks)
    assert all(v == check[3] for v,check in zip(actual,checks))
    for p,h in frozen['publicationPins'].items():
        assert sha(p) == h, 'Existing benchmark file changed: '+p
    summary = {}
    for arm in ('nativeCurrent','stock','deepseekV41Flash'):
        complete = [r['scores'][arm] for r in rows if r['scores'][arm]['status']=='success']
        summary[arm] = {'pages':len(complete)}
        for profile in ('caseInsensitive','strict'):
            edits = sum(s[profile]['edits'] for s in complete)
            denominator = sum(s[profile]['referenceScalars'] for s in complete)
            summary[arm][profile] = {'edits':edits,'referenceScalars':denominator,'cer':edits/denominator if denominator else None}
    attempts = [json.loads(p.read_text()) for p in (BASE/'responses').glob('*/*.attempt-*.json')]
    diagnostic_path = BASE/'single-crop-probe.json'
    diagnostics = [json.loads(diagnostic_path.read_text())] if diagnostic_path.exists() else []
    interrupted = [json.loads(p.read_text()) for p in BASE.glob('interrupted-*-pilot.json')]
    if (BASE/'interrupted-pilot.json').exists():
        interrupted.append(json.loads((BASE/'interrupted-pilot.json').read_text()))
    all_receipts = attempts + diagnostics
    usage = collections.Counter()
    provider_receipts = collections.Counter()
    billing_sources = collections.Counter()
    for a in all_receipts:
        receipt_usage = a.get('response',{}).get('usage',{})
        for k,v in receipt_usage.items():
            if isinstance(v,(int,float)):
                usage[k] += v
        for name in ('prompt_tokens_details','completion_tokens_details'):
            for k,v in receipt_usage.get(name,{}).items():
                if isinstance(v,(int,float)):
                    usage[name+'.'+k] += v
        meta = receipt_usage.get('opencode',{})
        if meta.get('billing_source'):
            billing_sources[meta['billing_source']] += 1
        for k in ('list_cost','allowance'):
            if isinstance(meta.get(k),(int,float)):
                provider_receipts[k] += meta[k]
    comparisons = {}
    completed = [r for r in rows if r['scores']['deepseekV41Flash']['status']=='success']
    matched_baselines = {}
    for baseline in ('nativeCurrent','stock'):
        comparisons[baseline] = {}
        matched_baselines[baseline] = {'pages':len(completed)}
        for profile in ('caseInsensitive','strict'):
            differences = [r['scores']['deepseekV41Flash'][profile]['edits']-r['scores'][baseline][profile]['edits'] for r in completed]
            comparisons[baseline][profile] = dict(better=sum(d<0 for d in differences),tie=sum(d==0 for d in differences),worse=sum(d>0 for d in differences))
            errors = sum(r['scores'][baseline][profile]['edits'] for r in completed)
            denominator = sum(r['scores'][baseline][profile]['referenceScalars'] for r in completed)
            matched_baselines[baseline][profile] = dict(edits=errors,referenceScalars=denominator,cer=errors/denominator if denominator else None)
    finalization_path = BASE/'finalization.json'
    finalization = json.loads(finalization_path.read_text()) if finalization_path.exists() else None
    evaluated = finalization is not None and finalization['pagesAttempted']==20 and finalization['batchesAttempted']==128 and finalization.get('pendingBatches',0)==0
    report = dict(status='complete' if summary['deepseekV41Flash']['pages']==20 else 'evaluation-complete-with-failures' if evaluated else 'incomplete',
                  evaluationComplete=evaluated,finalization=finalization,matchedBaselineSummary=matched_baselines,
                  model='deepseek-v4.1-flash',provider='opencode-go',selection=frozen['selection'],
                  selectionSha256=sha(BASE/'selection.private.json'),pages=20,crops=crop_count,
                  witnessCounts=frozen['witnessCounts'],summary=summary,cases=rows,pairedComparisons=comparisons,
                  requests=len(all_receipts),successfulRequests=sum(a.get('httpStatus')==200 and 'lines' in a for a in attempts),
                  http200Responses=sum(a.get('httpStatus')==200 for a in all_receipts),
                  invalidCompletions=sum(a.get('httpStatus')==200 and 'lines' not in a for a in all_receipts),
                  interruptedRequests=len(interrupted),interruptedRequestUsageUnknown=bool(interrupted),
                  httpStatusCounts=dict(collections.Counter(str(a.get('httpStatus')) for a in all_receipts)),
                  usage=dict(usage),providerReceiptTotals=dict(provider_receipts),billingSources=dict(billing_sources),newNeonCalls=0,
                  verification=dict(independentScores=len(checks),method='Myers bit-vector versus independent C++ dynamic programming',
                                    unicodeVersion=unicodedata.unidata_version,cropHashesVerified=crop_count,
                                    publicationFilesUnchanged=len(frozen['publicationPins']),sourceHashesVerified=True,
                                    completePageResponseBatchesVerified=verified_batches,
                                    responseBatchesVerified=finalization['validBatches'] if finalization else verified_batches,
                                    finalizationSha256=sha(finalization_path) if finalization else None,
                                    finalizerRequestPayloadsReconstructedAndVerified=bool(finalization and finalization['requestPayloadsReconstructedAndVerified']),
                                    outputsReconstructedFromRawResponses=True),
                  limitations=['Retrospective stress sample selected using known local OCR errors; not a representative or unseen holdout.',
                               'Frozen native line coverage limits both local recognition and M4; this does not test fresh layout detection.',
                               'Case-insensitive NFC/full-fold/NFC CER retains accents, punctuation, spaces and line breaks. Strict NFC CER is secondary.'])
    (PUBLIC/'sample-counts.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n')
    print(json.dumps({k:report[k] for k in ('status','pages','crops','summary','verification')},indent=2))


if __name__=='__main__':
    main()
