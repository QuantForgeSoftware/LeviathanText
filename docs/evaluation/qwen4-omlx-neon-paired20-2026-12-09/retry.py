"""Retry only crops still unresolved after normal Qwen recovery."""
from pathlib import Path
from PIL import Image

from paired import BASE, FROZEN, qwen, read

RETRY_PROMPT = ('Read the Greek writing visible in this image, in order. '
                'Copy each visible line once. Stop after the visible text. '
                'Return only the transcription, or [UNREADABLE] if you cannot read it.')


def retry_crop(case_id, row, write=False):
    source = Path(row['path'])
    crop = dict(row, file=str(source), pngSha256=row['sha256'])
    with Image.open(source) as image:
        if max(image.size) / min(image.size) < 200:
            return crop
        width, height = image.size
        size = (max(width, (height + 99)//100), max(height, (width + 99)//100))
        destination = BASE/'retry/padded'/case_id/f'{row["row"]:04d}.png'
        padded = Image.new('RGB', size, 'white')
        padded.paste(image.convert('RGB'), (0, 0))
        if write and not destination.exists():
            destination.parent.mkdir(parents=True, exist_ok=True)
            padded.save(destination)
        with Image.open(destination) as saved:
            assert saved.size == padded.size and saved.tobytes() == padded.tobytes()
        return dict(crop, file=str(destination), pngSha256=qwen.digest(destination.read_bytes()))


def main():
    protocol = read(BASE/'run.json')
    qwen.BASE = BASE/'retry'
    qwen.SINGLE_PROMPT = RETRY_PROMPT
    qwen.write(qwen.BASE/'protocol.json', dict(prompt=RETRY_PROMPT))
    for page in read(FROZEN):
        output = BASE/'outputs'/f'{page["id"]}.json'
        result = read(output)
        remaining = []
        for index in result['missingRows']:
            row = page['rows'][index-1]
            crop = retry_crop(page['id'], row, write=True)
            record = qwen.infer(protocol, page['id'], Path('/'), [crop], plain=True)
            if 'lines' in record:
                result['lines'].append(dict(row=index, text=record['lines'][0]))
            else:
                remaining.append(index)
            print(page['id'], index, record.get('error', 'recovered'), flush=True)
        result['lines'].sort(key=lambda x: x['row'])
        result['missingRows'] = remaining
        qwen.write(output, result)


if __name__ == '__main__':
    main()
