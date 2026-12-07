export interface ReadingPart {
  text: string;
  changed: boolean;
}

export interface ReadingDiff {
  first: ReadingPart[];
  second: ReadingPart[];
  distance: number | null;
}

interface Grapheme {
  text: string;
  canonical: string;
}

const exactComparisonCells = 250_000;
const segmenter = typeof Intl.Segmenter === 'function'
  ? new Intl.Segmenter(undefined, { granularity: 'grapheme' }) : null;

function graphemes(text: string): Grapheme[] {
  if (!text) return [];
  const segments = segmenter ? Array.from(segmenter.segment(text), item => item.segment) : [text];
  return segments.map(segment => ({ text: segment, canonical: segment.normalize('NFC') }));
}

function append(parts: ReadingPart[], text: string, changed: boolean): void {
  if (!text) return;
  const last = parts.at(-1);
  if (last?.changed === changed) last.text += text;
  else parts.push({ text, changed });
}

function endsOnly(first: Grapheme[], second: Grapheme[]): ReadingDiff {
  let prefix = 0;
  while (prefix < first.length && prefix < second.length && first[prefix].canonical === second[prefix].canonical) prefix++;
  let suffix = 0;
  while (suffix < first.length - prefix && suffix < second.length - prefix &&
      first[first.length - suffix - 1].canonical === second[second.length - suffix - 1].canonical) suffix++;
  const parts = (items: Grapheme[]): ReadingPart[] => {
    const result: ReadingPart[] = [];
    const until = items.length - suffix;
    for (let i = 0; i < items.length; i++) append(result, items[i].text, i >= prefix && i < until);
    return result;
  };
  return { first: parts(first), second: parts(second), distance: null };
}

/** Compare canonical graphemes while rendering each reading's original Unicode. */
export function compareReadings(left: string, right: string): ReadingDiff {
  const first = graphemes(left), second = graphemes(right);
  const stride = second.length + 1;
  if (!segmenter || (first.length + 1) * stride > exactComparisonCells) return endsOnly(first, second);

  const costs = new Uint32Array((first.length + 1) * stride);
  for (let j = 0; j <= second.length; j++) costs[j] = j;
  for (let i = 1; i <= first.length; i++) {
    let at = i * stride;
    costs[at] = i;
    for (let j = 1; j <= second.length; j++) {
      at++;
      const unequal = first[i - 1].canonical !== second[j - 1].canonical;
      costs[at] = Math.min(costs[at - stride - 1] + Number(unequal), costs[at - stride] + 1, costs[at - 1] + 1);
    }
  }

  const a: ReadingPart[] = [], b: ReadingPart[] = [];
  let i = first.length, j = second.length;
  const distance = costs[i * stride + j];
  while (i > 0 || j > 0) {
    const at = i * stride + j;
    if (i > 0 && j > 0) {
      const unequal = first[i - 1].canonical !== second[j - 1].canonical;
      if (costs[at] === costs[at - stride - 1] + Number(unequal)) {
        a.push({ text: first[--i].text, changed: unequal });
        b.push({ text: second[--j].text, changed: unequal });
        continue;
      }
    }
    if (i > 0 && costs[at] === costs[at - stride] + 1) a.push({ text: first[--i].text, changed: true });
    else b.push({ text: second[--j].text, changed: true });
  }

  const grouped = (reversed: ReadingPart[]) => {
    const parts: ReadingPart[] = [];
    for (let index = reversed.length - 1; index >= 0; index--) append(parts, reversed[index].text, reversed[index].changed);
    return parts;
  };
  return { first: grouped(a), second: grouped(b), distance };
}
