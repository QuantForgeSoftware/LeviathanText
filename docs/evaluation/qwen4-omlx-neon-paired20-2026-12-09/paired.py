"""Replay Qwen OCR on 20 pages with archived Neon optical and edition readings."""
import argparse
from concurrent.futures import ThreadPoolExecutor, as_completed
import json
from pathlib import Path
import subprocess
import sys

PUBLIC = Path(__file__).resolve().parent
sys.path.insert(0, str(PUBLIC.with_name('qwen4-omlx-hard20-2026-12-09')))
import run_sample as qwen

ROOT = qwen.ROOT
EXPERIMENTS = ROOT / '.artifacts/experiments'
BASE = EXPERIMENTS / PUBLIC.name
qwen.BASE = BASE
DIRECT = EXPERIMENTS / 'neon-hybrid-run/direct-google-confirmatory'
EARLY = EXPERIMENTS / 'neon-48h-run'
BEZAE = EXPERIMENTS / 'neon-48h-continuation/bezae-replay/private-complete'
FROZEN = BASE / 'selection.private.json'


def read(path):
    return qwen.read(path)


def sha(path):
    return qwen.digest(path.read_bytes())


def make_case(cohort, folio, witness, source, raws, editions, crops, boxes, evidence):
    meta = next(p for p in read(source/'source-manifest.json')['pages'] if p['folio'] == folio)
    image = source/'images'/f'{folio}.jpg'
    assert sha(image) == meta['imageSha256']
    ref = '\n'.join(row['reference'] for row in read(source/'references-workflow.json')['pages'][folio])
    raw_lines = [line for p in raws for line in read(p)['lines']]
    edition_lines = [line for p in editions for line in read(p)['lines']]
    assert boxes == [x['bbox'] for x in raw_lines] == [x['bbox'] for x in edition_lines], (cohort, folio)
    assert len(crops) == len(boxes) > 0
    crop_rows = [dict(row=i, path=str(p), sha256=sha(p), bytes=p.stat().st_size, bbox=box)
                 for i, (p, box) in enumerate(zip(crops, boxes), 1)]
    return dict(id=f'{witness}-{folio}', witness=witness, folio=folio, cohort=cohort,
                imageSha256=meta['imageSha256'], reference=ref, referenceSha256=qwen.digest(ref.encode()),
                rows=crop_rows, neonRaw='\n'.join(x['text'] for x in raw_lines),
                neonEdition='\n'.join(x['text'] for x in edition_lines),
                archivePins={str(p.relative_to(ROOT)): sha(p) for p in [*raws, *editions, *evidence,
                    source/'source-manifest.json', source/'references-workflow.json']})


def prepare():
    if FROZEN.exists():
        return read(FROZEN)
    cases = []
    for witness, key in [('ga05', 'bezae'), ('ga01', 'basel')]:
        source = EARLY/key
        for page in read(source/'source-manifest.json')['pages']:
            folio = page['folio']
            studio = EARLY/'studio'/key/folio
            raw = source/'results/leviathan-neon'/f'automatic-{folio}.json'
            edition = source/'results/leviathan-neon-edition'/f'automatic-{folio}.json'
            assert read(raw)['model'] == 'gemini-4-neon'
            assert sha(studio/'automatic.png') == read(raw)['inputSheetSha256']
            assert sha(studio/'automatic-response.json') == read(raw)['responseSha256']
            folder = studio/'automatic'
            boxes = read(folder/'boxes.json')
            cases.append(make_case(f'{key}-earlier', folio, witness, source, [raw], [edition],
                                   sorted(folder.glob('*.png')), boxes,
                                   [studio/'automatic.png', studio/'automatic-response.json', folder/'boxes.json']))
    source = EXPERIMENTS/'neon-bezae-new-sealed/bezae'
    for page in read(source/'source-manifest.json')['pages']:
        folio = page['folio']
        folder = BEZAE/folio/'automatic'
        receipt = read(folder/'receipt.json')
        assert receipt['modelId'] == 'gemini-4-neon'
        assert receipt['sheetSha256'] == sha(folder/'sheet.png')
        assert receipt['positionsSha256'] == sha(folder/'positions.json')
        boxes = [item['bbox'] for item in read(folder/'positions.json')]
        cases.append(make_case('bezae-fresh', folio, 'ga05', source, [folder/'raw.json'], [folder/'edition.json'],
                               sorted((folder/'crops').glob('*.png')), boxes,
                               [folder/n for n in ('receipt.json', 'sheet.png', 'positions.json', 'response.json')]))
    exporter = PUBLIC/'crop-export/bin/Release/net10.0/CropExport.dll'
    for cohort in ('fresh', 'development'):
        plan_path = DIRECT/f'{cohort}-plan.json'
        plan = read(plan_path)
        source = EXPERIMENTS/plan['sourceRelative']
        assert sha(source/'source-manifest.json') == plan['pageManifestSha256']
        assert plan['releaseModel'] == 'gemini-4-neon'
        pages = sorted((p for p in plan['rows'] if p['mode'] == 'projection'), key=lambda p: p['folio'])
        for page in (pages[:2] if cohort == 'development' else pages):
            folio = page['folio']
            image = EXPERIMENTS/page['image']
            assert sha(image) == page['imageSha256']
            crops, raws, editions, boxes = [], [], [], []
            pins = [plan_path]
            for chunk in page['chunks']:
                layout = DIRECT/chunk['layout']
                stem = layout.with_suffix('')
                raw = stem.with_name(stem.name + '-raw.json')
                edition = stem.with_name(stem.name + '-edition-neon.json')
                receipt = stem.with_name(stem.name + '-image-neon-receipt.json')
                entry = read(receipt)
                assert sha(layout) == chunk['layoutSha256'] == entry['batchLayoutSha256']
                assert sha(raw) == entry['outputSha256'] and entry['imageSha256'] == page['imageSha256']
                assert entry['batchRows'] == len(chunk['rowIds'])
                out = BASE/'crops'/folio/stem.name
                result = subprocess.check_output(['dotnet', str(exporter), str(image), str(layout), str(out)])
                assert json.loads(result) == chunk['nativePngAudit'], (cohort, folio, chunk['index'])
                crops.extend(sorted(out.glob('crop-*.png')))
                raws.append(raw)
                editions.append(edition)
                boxes.extend(chunk['boxes'])
                pins.extend([layout, receipt])
            cases.append(make_case(f'basel-{cohort}', folio, 'ga01', source, raws, editions, crops, boxes, pins))
    assert len(cases) == len({p['id'] for p in cases}) == len({p['imageSha256'] for p in cases}) == 20
    qwen.write(FROZEN, cases)
    return cases


def make_batches(case):
    batches, rows, size = [], [], 0
    for row in case['rows']:
        assert sha(Path(row['path'])) == row['sha256']
        if len(rows) == 9 or size + row['bytes'] > 12 * 1024 * 1024:
            batches.append((case['id'], Path('/'), rows))
            rows, size = [], 0
        rows.append(dict(row, file=row['path'], pngSha256=row['sha256']))
        size += row['bytes']
    if rows:
        batches.append((case['id'], Path('/'), rows))
    return batches


def execute_batch(protocol, job):
    case_id, folder, rows = job
    record = qwen.infer(protocol, case_id, folder, rows)
    assert record['cropSha256'] == [r['pngSha256'] for r in rows]
    if 'lines' in record:
        assert qwen.parse(record['response'], len(rows)) == record['lines']
        return dict(zip((r['row'] for r in rows), record['lines']))
    if len(rows) > 1:
        middle = len(rows) // 2
        return execute_batch(protocol, (case_id, folder, rows[:middle])) | execute_batch(
            protocol, (case_id, folder, rows[middle:]))
    recovery = qwen.infer(protocol, case_id, folder, rows, plain=True)
    if 'lines' in recovery:
        assert qwen.parse(recovery['response'], 1, plain=True) == recovery['lines']
        return {rows[0]['row']: recovery['lines'][0]}
    return {}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--prepare-only', action='store_true')
    args = parser.parse_args()
    cases = prepare()
    jobs = [job for case in cases for job in make_batches(case)]
    print(f'{len(cases)} verified pages, {sum(len(p["rows"]) for p in cases)} crops, {len(jobs)} original batches', flush=True)
    if args.prepare_only:
        return
    protocol = read(EXPERIMENTS/'qwen4-omlx-hard20-2026-12-09/run.json')
    protocol['selectionSha256'] = sha(FROZEN)
    protocol['singletonRecoveryPrompt'] = qwen.SINGLE_PROMPT
    if (BASE/'run.json').exists():
        assert read(BASE/'run.json') == protocol
    else:
        qwen.write(BASE/'run.json', protocol)
    results = {case['id']: {} for case in cases}
    with ThreadPoolExecutor(max_workers=2) as pool:
        futures = {pool.submit(execute_batch, protocol, job): job for job in jobs}
        for i, f in enumerate(as_completed(futures), 1):
            case_id, _, rows = futures[f]
            result = f.result()
            assert not (results[case_id].keys() & result.keys())
            results[case_id].update(result)
            print(f'{i}/{len(jobs)} batches, {case_id}, {len(result)}/{len(rows)} lines', flush=True)
    for c in cases:
        rows = results[c['id']]
        missing = sorted(set(range(1, len(c['rows'])+1)) - rows.keys())
        qwen.write(BASE/'outputs'/f'{c["id"]}.json', dict(missingRows=missing,
            lines=[dict(row=i, text=rows[i]) for i in sorted(rows)]))


if __name__ == '__main__':
    main()
