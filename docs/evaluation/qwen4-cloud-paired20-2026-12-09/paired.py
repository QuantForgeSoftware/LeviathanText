"""Run and score cloud OCR on the frozen Qwen4 and archived Neon cohort."""
import argparse
import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import unicodedata

from PIL import Image

PUBLIC = Path(__file__).resolve().parent
ROOT = PUBLIC.parents[2]
EXPERIMENTS = ROOT / '.artifacts/experiments'
QWEN = EXPERIMENTS / 'qwen4-omlx-neon-paired20-2026-12-09'
QWEN_COUNTS = PUBLIC.parent / QWEN.name / 'sample-counts.json'
BASE = EXPERIMENTS / PUBLIC.name
LEGACY = PUBLIC.parent / 'hard20-model-comparison-2026-12-09'
RUNNERS = {
    'minimax-m4': 'minimax-m4-hard20-2026-12-09',
    'deepseek-v4.1-flash': 'deepseek-v4.1-flash1017-hard20-2026-12-09',
}
LABELS = {
    'minimax-m4': 'MiniMax M4',
    'deepseek-v4.1-flash': 'DeepSeek V4.1 Flash 1017',
    'qwen': 'Qwen4',
    'neonRaw': 'Archived Neon raw',
    'neonEdition': 'Archived Neon edition',
    'nativeCurrent': 'Plain LT',
    'stock': 'Stock Kraken',
}


def load_module(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def read(path):
    return json.loads(path.read_text())


def prepare():
    runner = load_module('minimax_runner', PUBLIC.parent / RUNNERS['minimax-m4'] / 'run_sample.py')
    selection = QWEN / 'selection.private.json'
    qwen = read(QWEN_COUNTS)
    assert runner.sha(selection) == qwen['protocol']['selectionSha256']
    assert runner.PROMPT == qwen['protocol']['prompt']
    qwen_cases = {page['id']: page for page in qwen['cases']}
    pages = []
    for source in read(selection):
        page_id = source['id']
        qwen_page = qwen_cases.pop(page_id)
        for key in ('imageSha256', 'referenceSha256'):
            assert source[key] == qwen_page[key]
        result = read(QWEN / 'outputs' / f'{page_id}.json')
        assert not result['missingRows'] and len(result['lines']) == len(source['rows'])
        crop_dir = BASE / 'crops' / page_id
        crop_dir.mkdir(parents=True, exist_ok=True)
        rows = []
        for archived in source['rows']:
            original = Path(archived['path'])
            assert runner.sha(original) == archived['sha256']
            index = archived['row']
            padded = QWEN / 'retry/padded' / page_id / f'{index:04d}.png'
            crop = original
            if padded.is_file():
                with Image.open(original) as image, Image.open(padded) as adjusted:
                    assert image.convert('RGB').tobytes() == adjusted.crop((0, 0, *image.size)).convert('RGB').tobytes()
                retry = read(QWEN / 'retry/single-crop-recovery' / page_id / f'row-{index:04d}-n1.json')
                assert retry['cropSha256'] == [runner.sha(padded)] and 'lines' in retry
                crop = padded
            filename = f'row-{index:04d}.png'
            link = crop_dir / filename
            if not link.exists():
                link.symlink_to(crop)
            assert link.resolve() == crop.resolve()
            rows.append(dict(row=index, file=filename, pngSha256=runner.sha(link),
                             bytes=link.stat().st_size, bbox=archived['bbox']))
        assert len(rows) == qwen_page['crops']
        # Bind ordered row geometry and the actual pixels used for a successful reading.
        import hashlib
        layout = hashlib.sha256(json.dumps(rows, sort_keys=True).encode()).hexdigest()
        receipt = dict(imageSha256=source['imageSha256'], layoutSha256=layout, rows=rows)
        receipt_path = crop_dir / 'receipt.json'
        if receipt_path.exists():
            assert read(receipt_path) == receipt
        else:
            runner.write(receipt_path, receipt)
        page = {key: source[key] for key in ('id', 'cohort', 'witness', 'folio', 'imageSha256',
                                             'referenceSha256', 'reference')}
        page['native'] = dict(rows=len(rows), effectiveLayoutSha256=layout)
        pages.append(page)
    assert not qwen_cases and len(pages) == 20 and sum(p['native']['rows'] for p in pages) == 627
    frozen = dict(qwenSelectionSha256=runner.sha(selection), qwenCountsSha256=runner.sha(QWEN_COUNTS),
                  qwenPrimaryPrompt=runner.PROMPT, cases=pages)
    for model in RUNNERS:
        target = BASE / model
        target.mkdir(exist_ok=True)
        if not (target / 'crops').exists():
            (target / 'crops').symlink_to(BASE / 'crops', target_is_directory=True)
        path = target / 'selection.private.json'
        if path.exists():
            assert read(path) == frozen
        else:
            runner.write(path, frozen)
    print('Verified 20 Qwen4 pages and 627 ordered crops for both Go models.', flush=True)
    return frozen


def score(frozen):
    assert unicodedata.unidata_version == '15.0.0'
    import hashlib
    sys.path.insert(0, str(PUBLIC.parent / RUNNERS['minimax-m4']))
    from score_sample import distance, normalize
    qwen = read(QWEN_COUNTS)
    assert hashlib.sha256(QWEN_COUNTS.read_bytes()).hexdigest() == frozen['qwenCountsSha256']
    qwen_cases = {page['id']: page for page in qwen['cases']}
    pairs, expected, rows = [], [], []
    for case in frozen['cases']:
        page_id = case['id']
        reference = case['reference']
        assert hashlib.sha256(reference.encode()).hexdigest() == case['referenceSha256']
        scores = dict(qwen_cases[page_id]['scores'])
        for model in RUNNERS:
            folder = BASE / model / 'outputs' / page_id
            path = folder / 'ocr.json'
            if not path.exists():
                failure = folder / 'failure.json'
                scores[model] = read(failure) if failure.exists() else {'status': 'pending'}
                continue
            result = read(path)
            assert result['model'] == model and result['provider'] == 'opencode-go'
            assert result['imageSha256'] == case['imageSha256']
            assert result['layoutSha256'] == case['native']['effectiveLayoutSha256']
            assert [line['row'] for line in result['lines']] == list(range(1, case['native']['rows']+1))
            text = '\n'.join(line['text'] for line in result['lines'])
            scores[model] = {}
            for profile, folded in [('caseInsensitive', True), ('strict', False)]:
                ref, prediction = normalize(reference, folded), normalize(text, folded)
                edits = distance(ref, prediction)
                pairs.extend(' '.join(str(ord(c)) for c in value) for value in (ref, prediction))
                expected.append(edits)
                scores[model][profile] = dict(edits=edits, referenceScalars=len(ref), cer=edits/len(ref))
        rows.append({**qwen_cases[page_id], 'scores': scores})
    if expected:
        cpp = EXPERIMENTS / 'csntm-complete-rerun-2026-12-08/independent-distance.cpp'
        binary = BASE / 'independent-distance'
        subprocess.run(['clang++', '-O3', '-std=c++17', str(cpp), '-o', str(binary)], check=True)
        proof = subprocess.check_output([str(binary)], input='\n'.join(pairs)+'\n', text=True)
        assert list(map(int, proof.split())) == expected
    common = [row for row in rows if all('caseInsensitive' in row['scores'][arm] for arm in LABELS)]
    statuses = {model: read(BASE/model/'finalization.json') if (BASE/model/'finalization.json').exists()
                else {'pendingBatches': None} for model in RUNNERS}

    def aggregate(pages, arm, profile):
        scores = [row['scores'][arm][profile] for row in pages if profile in row['scores'][arm]]
        size = sum(s['referenceScalars'] for s in scores)
        edits = sum(s['edits'] for s in scores)
        return dict(pages=len(scores), edits=edits, referenceScalars=size, cer=edits/size if size else None)

    profiles = ('caseInsensitive', 'strict')
    totals = {arm: {p: aggregate(rows, arm, p) for p in profiles} for arm in LABELS}
    paired = {arm: {p: aggregate(common, arm, p) for p in profiles} for arm in LABELS}
    result = dict(cases=rows, completedSubset=totals, pairedSubset=paired, cloudCoverage=statuses,
                  qwenCountsSha256=frozen['qwenCountsSha256'], pairedPageIds=[row['id'] for row in common],
                  independentlyVerifiedCloudDistances=len(expected))
    (PUBLIC/'comparison-counts.json').write_text(json.dumps(result, indent=2)+'\n')

    def metric(value):
        return '—' if value is None else f'{value:.2%}'

    lines = ['# OCR comparison on the Qwen4 Basel and Bezae pages', '',
             f'All workflows use the same 20 source pages and references. The cloud models use the 627 Qwen4 crop rows. '
             f'{len(common)} whole pages currently have complete transcriptions from every workflow.', '',
             '| Workflow | Complete pages | CER on completed subset | CER on common pages | Strict CER on common pages |',
             '|---|---:|---:|---:|---:|']
    for arm, label in LABELS.items():
        lines.append(f'| {label} | {totals[arm]["caseInsensitive"]["pages"]}/20 | '
                     f'{metric(totals[arm]["caseInsensitive"]["cer"])} | '
                     f'{metric(paired[arm]["caseInsensitive"]["cer"])} | '
                     f'{metric(paired[arm]["strict"]["cer"])} |')
    lines += ['', 'Use the common-page columns for direct comparisons. The completed-subset column can use different pages.',
              'CER is pooled by reference character count. The primary score ignores letter case.',
              '', '[Per-page scores and coverage](comparison-counts.json) · [Protocol](README.md)', '']
    (PUBLIC/'comparison.md').write_text('\n'.join(lines))
    print(f'Wrote comparison with {len(common)} common complete pages and {len(expected)} verified cloud distances.')


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('action', choices=['prepare', 'score', *RUNNERS])
    parser.add_argument('--workers', type=int, default=3)
    args = parser.parse_args()
    frozen = prepare()
    if args.action == 'prepare':
        return
    if args.action == 'score':
        score(frozen)
        return
    if args.action == 'deepseek-v4.1-flash':
        prior = BASE / 'minimax-m4' / 'finalization.json'
        if not prior.exists() or read(prior)['pendingBatches']:
            raise SystemExit('MiniMax still has pending batches.')
    model = args.action
    runner = load_module('cloud_runner', PUBLIC.parent / RUNNERS[model] / 'run_sample.py')
    runner.BASE = BASE / model
    if (runner.BASE / 'finalization.json').exists() and not read(runner.BASE/'finalization.json')['pendingBatches']:
        score(frozen)
        return
    sys.argv = [sys.argv[0], '--workers', str(args.workers)]
    exit_code = runner.main()
    subprocess.run([sys.executable, str(LEGACY/'finalize_received.py'), str(runner.BASE),
                    '--allow-pending'], check=True)
    score(frozen)
    return exit_code


if __name__ == '__main__':
    raise SystemExit(main())
