"""Score OCRia page transcriptions against the archived paired 20-page sample."""
import base64
from concurrent.futures import ThreadPoolExecutor
import io
import json
from pathlib import Path
import subprocess
import sys
import time
import unicodedata
from urllib.request import Request, urlopen
from urllib.error import HTTPError

from PIL import Image

PUBLIC = Path(__file__).resolve().parent
sys.path.insert(0, str(PUBLIC.with_name('qwen4-omlx-neon-paired20-2026-12-09')))
from paired import FROZEN, make_batches, qwen, read, sha
from score_sample import aggregate, distance, normalize

BASE = FROZEN.parent.with_name(PUBLIC.name)
MODEL = 'OCRia-1-BF16'
ENDPOINT = 'http://127.0.0.1:18086/v1/chat/completions'
PROMPT = BASE/'models'/MODEL/'prompt.txt'
COUNTS = PUBLIC.with_name(FROZEN.parent.name)/'sample-counts.json'


def sheet(page):
    images = []
    for row in page['rows']:
        path = Path(row['path'])
        assert sha(path) == row['sha256']
        with Image.open(path) as image:
            images.append(image.convert('RGB'))
    canvas = Image.new('RGB', (max(i.width for i in images)+32,
                               sum(i.height+8 for i in images)+24), 'white')
    y = 16
    for image in images:
        canvas.paste(image, (16, y))
        y += image.height+8
    buf = io.BytesIO()
    canvas.save(buf, format='PNG', compress_level=2)
    return buf.getvalue()


def infer(page):
    png = sheet(page)
    url = 'data:image/png;base64,' + base64.b64encode(png).decode()
    messages = [dict(role='system', content=PROMPT.read_text()),
                dict(role='user', content=[dict(type='image_url', image_url=dict(url=url))])]
    data = qwen.encode(dict(model=MODEL, messages=messages, temperature=0, max_tokens=4096,
                            stream=False, chat_template_kwargs=dict(enable_thinking=False)))
    dest = BASE/'responses'/(page['id']+'.json')
    if not dest.exists():
        start = time.time()
        try:
            with urlopen(Request(ENDPOINT, data, {'Content-Type':'application/json'}), timeout=600) as r:
                response = json.load(r)
        except HTTPError as e:
            print(e.read()[:500])
            raise
        qwen.write(dest, dict(requestSha256=qwen.digest(data), seconds=time.time()-start,
                              sheetSha256=qwen.digest(png), response=response))
    record = read(dest)
    assert record['requestSha256'] == qwen.digest(data)
    assert record['response']['model'] == MODEL
    choice, = record['response']['choices']
    text = choice['message']['content'].strip()
    if text.startswith('```markdown\n'):
        text = text[len('```markdown\n'):].removesuffix('```').strip()
    print(page['id'], choice['finish_reason'], len(text), round(record['seconds'],1), flush=True)
    return record, text, choice['finish_reason']


def main():
    old = read(COUNTS)
    assert sha(FROZEN) == old['protocol']['selectionSha256']
    assert unicodedata.unidata_version == '15.0.0'
    pages = read(FROZEN)
    assert len(pages) == 20 and sum(len(p['rows']) for p in pages) == 627
    if '--pilot' in sys.argv:
        qwen.BASE, qwen.MODEL, qwen.ENDPOINT = BASE/'pilot', MODEL, ENDPOINT
        for p in [pages[0], pages[6]]:
            result = qwen.infer(old['protocol'], *make_batches(p)[0])
            print(p['id'], result.get('error'), result.get('httpStatus'), flush=True)
        return
    pairs, expected, results = [], [], []
    with ThreadPoolExecutor(max_workers=4) as pool:
        outputs = list(pool.map(infer, pages))
    for page, prior, output in zip(pages, old['cases'], outputs):
        assert all(page[k] == prior[k] for k in ('id','imageSha256','referenceSha256'))
        assert qwen.digest(page['reference'].encode()) == prior['referenceSha256']
        record, text, finish = output
        scores = prior['scores'].copy()
        scores['ocria'] = {}
        for key, fold in [('caseInsensitive', True), ('strict', False)]:
            ref, hyp = normalize(page['reference'], fold), normalize(text, fold)
            edits = distance(ref, hyp)
            pairs.extend(' '.join(str(ord(c)) for c in s) for s in (ref,hyp))
            expected.append(edits)
            scores['ocria'][key] = dict(edits=edits, referenceScalars=len(ref), cer=edits/len(ref))
        results.append(dict(id=page['id'], scores=scores, finish=finish,
                            requestSha256=record['requestSha256'], seconds=record['seconds']))
    exe = BASE/'independent-distance'
    cpp = BASE.parent/'csntm-complete-rerun-2026-12-08/independent-distance.cpp'
    subprocess.run(['clang++','-std=c++17','-O3',str(cpp),'-o',str(exe)], check=True)
    check = subprocess.check_output([str(exe)], input='\n'.join(pairs)+'\n', text=True)
    assert list(map(int, check.split())) == expected

    def summarize(group):
        return {arm: aggregate([p['scores'][arm] for p in group]) for arm in results[0]['scores']}

    summary = summarize(results)
    assert {k:v for k,v in summary.items() if k != 'ocria'} == old['summary']
    subsets = {'normalStop': summarize([p for p in results if p['finish'] == 'stop'])}
    for name, prefix in [('Basel', 'ga01'), ('Bezae', 'ga05')]:
        group = [p for p in results if p['id'].startswith(prefix)]
        subsets[name] = summarize(group)
        subsets[name+'NormalStop'] = summarize([p for p in group if p['finish'] == 'stop'])
    print(summary)
    qwen.write(PUBLIC/'counts.json', dict(model=MODEL, promptSha256=sha(PROMPT),
               baselineSha256=sha(COUNTS), summary=summary, subsets=subsets, pages=results))


if __name__ == '__main__':
    main()
