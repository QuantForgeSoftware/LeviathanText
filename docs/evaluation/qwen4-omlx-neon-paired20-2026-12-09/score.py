"""Reconstruct Qwen receipts and rescore the paired OCR workflows."""
from collections import Counter
import json
from pathlib import Path
import subprocess
import unicodedata

from paired import BASE, FROZEN, PUBLIC, ROOT, make_batches, qwen, read, sha
from score_sample import aggregate, distance, normalize
from retry import RETRY_PROMPT, retry_crop

CANONICAL = ROOT/'docs/evaluation/csntm-complete-rerun-2026-12-08/benchmark-counts.json'
CPP = ROOT/'.artifacts/experiments/csntm-complete-rerun-2026-12-08/independent-distance.cpp'
LABELS = dict(nativeCurrent='Plain LT', qwen='LT crops + Qwen4', neonRaw='LT + Neon, raw',
              neonEdition='LT + Neon, edition', stock='Stock Kraken')


def main():
    assert unicodedata.unidata_version == '15.0.0'
    cases = read(FROZEN)
    protocol = read(BASE/'run.json')
    assert protocol['selectionSha256'] == sha(FROZEN)
    canonical = {p['imageSha256']: p for p in read(CANONICAL)['cases'].values()}
    pairs, expected, pages = [], [], []
    receipts = []
    for page in cases:
        for relative, digest in page['archivePins'].items():
            assert sha(ROOT/relative) == digest
        case_id = page['id']
        ref = page['reference']
        assert qwen.digest(ref.encode()) == page['referenceSha256']
        matched = canonical[page['imageSha256']]
        assert matched['referenceRawSha256'] == page['referenceSha256']
        result = read(BASE/'outputs'/f'{case_id}.json')
        by_row = {x['row']: x for x in page['rows']}
        restored = {}
        for directory, plain, prompt in [('responses', False, qwen.SINGLE_PROMPT),
                ('single-crop-recovery', True, protocol['singletonRecoveryPrompt']),
                ('retry/single-crop-recovery', True, RETRY_PROMPT)]:
            qwen.SINGLE_PROMPT = prompt
            for path in sorted((BASE/directory/case_id).glob('*.json')):
                record = read(path)
                count = len(record['cropSha256'])
                rows = [by_row[i] for i in range(record['firstRow'], record['firstRow'] + count)]
                assert record['id'] == case_id
                prepared = ([retry_crop(case_id, r) for r in rows] if directory.startswith('retry/') else
                            [dict(r, file=r['path'], pngSha256=r['sha256']) for r in rows])
                assert record['cropSha256'] == [r['pngSha256'] for r in prepared]
                assert qwen.digest(qwen.payload(protocol, Path('/'), prepared, plain)) == record['requestSha256']
                if 'lines' in record:
                    assert record['httpStatus'] == 200
                    assert qwen.parse(record['response'], count, plain) == record['lines']
                    for row, text in zip(rows, record['lines']):
                        assert row['row'] not in restored
                        restored[row['row']] = text
                receipts.append(record)
        assert result['lines'] == [dict(row=i, text=restored[i]) for i in sorted(restored)]
        assert result['missingRows'] == sorted(by_row.keys() - restored.keys())
        scores = {}
        for arm in LABELS:
            if arm in ('neonRaw', 'neonEdition'):
                text = page[arm]
            elif arm == 'qwen':
                if result['missingRows']:
                    scores[arm] = dict(missingRows=result['missingRows'])
                    continue
                text = '\n'.join(restored[i] for i in sorted(restored))
            else:
                baseline = matched['arms'][arm]
                output = Path(baseline['source'].replace('[workspace]', str(ROOT)))
                assert sha(output) == baseline['ocrSha256']
                text = '\n'.join(x['text'] for x in read(output)['lines'])
            scores[arm] = {}
            for profile, folded in [('caseInsensitive', True), ('strict', False)]:
                a, b = normalize(ref, folded), normalize(text, folded)
                d = distance(a, b)
                if arm in ('nativeCurrent', 'stock'):
                    assert d == baseline[profile + 'Edits']
                pairs.extend(' '.join(str(ord(c)) for c in s) for s in (a, b))
                expected.append(d)
                scores[arm][profile] = dict(edits=d, referenceScalars=len(a), cer=d/len(a))
        pages.append(dict(id=case_id, cohort=page['cohort'], crops=len(page['rows']),
                          imageSha256=page['imageSha256'], referenceSha256=page['referenceSha256'], scores=scores))
    exe = BASE/'independent-distance'
    subprocess.run(['clang++', '-std=c++17', '-O3', str(CPP), '-o', str(exe)], check=True)
    verify = subprocess.run([str(exe)], input='\n'.join(pairs)+'\n', capture_output=True, text=True, check=True)
    assert list(map(int, verify.stdout.split())) == expected

    def summary(items):
        return {arm: aggregate([p['scores'][arm] for p in items if 'caseInsensitive' in p['scores'][arm]])
                for arm in LABELS}

    paired = [p for p in pages if 'caseInsensitive' in p['scores']['qwen']]
    comparisons = {}
    for arm in LABELS:
        if arm == 'qwen':
            continue
        differences = [p['scores']['qwen']['caseInsensitive']['edits'] - p['scores'][arm]['caseInsensitive']['edits'] for p in paired]
        comparisons[arm] = dict(better=sum(x < 0 for x in differences), tied=differences.count(0), worse=sum(x > 0 for x in differences))
    return dict(protocol=protocol, cases=pages, summary=summary(paired), comparisons=comparisons,
                cohortSummary={c: summary([p for p in paired if p['cohort'] == c]) for c in sorted({p['cohort'] for p in pages})},
                crops=sum(p['crops'] for p in pages), verifiedRequests=len(receipts),
                requestStatus=dict(Counter(str(r.get('httpStatus')) for r in receipts)),
                originalBatches=sum(len(make_batches(p)) for p in cases),
                singleCropRecoveries=len(list((BASE/'single-crop-recovery').glob('*/*.json'))),
                finalCropRetries=len(list((BASE/'retry/single-crop-recovery').glob('*/*.json'))),
                whitePaddedCrops=len(list((BASE/'retry/padded').glob('*/*.png'))),
                runtimeSeconds=max(r['startedUnix'] + r['seconds'] for r in receipts)-min(r['startedUnix'] for r in receipts),
                independentlyVerifiedDistances=len(expected), newNeonRequests=0, canonicalCountsSha256=sha(CANONICAL))


def report(result):
    def metric(scores, profile):
        cer = scores.get(profile, {}).get('cer')
        return f'{cer:.2%}' if cer is not None else '—'

    summary = result['summary']
    lines = ['# Qwen4 replay on 20 pages with archived Neon OCR', '',
             f'Qwen4 completed **{summary["qwen"]["pages"]}/20 pages** using the archived Neon line geometry. The sample includes {result["crops"]} line crops. No new Neon requests were made.', '',
             'Character error rate (CER) is pooled by reference character count. Lower is better.', '',
             '| Workflow | Matched pages | Case-insensitive CER | Strict CER |',
             '|---|---:|---:|---:|']
    for k, label in LABELS.items():
        s = summary[k]
        lines.append(f'| {label} | {s["pages"]} | {metric(s,"caseInsensitive")} | {metric(s,"strict")} |')
    lines += ['', '## Method', '',
              'The cohort contains the 18 earlier and fresh published Basel and Bezae pages with saved full-page Neon readings, plus Basel 269r and 269v from the archived development runs. The two development pages were chosen by folio order before Qwen inference. These are paired retrospective results on two manuscripts.',
              '',
              'Both recognizers had the same line geometry and page references. Qwen received individual archived line crops in batches, with the same prompt and settings as the previous local test. Historical Neon used contact sheets on the earlier pages and fresh Bezae, and direct full-resolution masked crops on fresh and development Basel. The direct Basel crops were reproduced byte-for-byte from the sealed PNG hashes. Neon edition text includes archived lowercase and word-spacing processing. Qwen received only pixels and left its emitted case and spacing as generated. Plain LT and stock Kraken used their own archived layouts on the same images and reference text.',
              '',
              f'All {result["verifiedRequests"]} request hashes were reconstructed and {result["independentlyVerifiedDistances"]} distances independently checked in C++. The final retry added white padding to {result["whitePaddedCrops"]} crop(s) to fit oMLX’s aspect ratio limit while preserving source pixels. Inference and retries took about {result["runtimeSeconds"]/60:.1f} minutes. Raw output and private provenance are in `.artifacts/experiments/{PUBLIC.name}/`.',
              '', '[Numeric evidence](sample-counts.json) · [Runner](paired.py) · [Scorer](score.py) · [Earlier Neon evaluation](../csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md)', '',
              'From the repository root, rebuild the crop exporter if needed, then run the replay and scorer. The replay reuses saved receipts on resumption.', '',
              '```sh',
              f'dotnet build docs/evaluation/{PUBLIC.name}/crop-export/CropExport.csproj -c Release',
              f'python3 docs/evaluation/{PUBLIC.name}/paired.py',
              f'python3 docs/evaluation/{PUBLIC.name}/retry.py',
              f'python3 docs/evaluation/{PUBLIC.name}/score.py',
              '```', '',
              '## Per-page case-insensitive CER', '',
              '| Cohort | Page | '+ ' | '.join(LABELS.values())+' |',
              '|---|---|'+ '|'.join('---:' for _ in LABELS)+'|']
    for page in result['cases']:
        values = ' | '.join(metric(page['scores'][k], 'caseInsensitive') for k in LABELS)
        lines.append(f'| {page["cohort"]} | {page["id"]} | {values} |')
    (PUBLIC/'README.md').write_text('\n'.join(lines)+'\n')


if __name__ == '__main__':
    result = main()
    qwen.write(PUBLIC/'sample-counts.json', result)
    report(result)
    print(json.dumps({k:result[k] for k in ('summary','comparisons','verifiedRequests','singleCropRecoveries')}, indent=2))
