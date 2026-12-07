import type { alignWitness } from './witness-alignment';

type ExactAlignment = ReturnType<typeof alignWitness>;

// Frozen on GA 02 69v before the independent GA 02 79r and GA 2372 194v checks.
const maxComparisonDistance = 0.40;
const maxExactTextDistance = 0.52;
const minimumMargin = 0.075;
const minComparisonLength = 12;
const maxCloseLineScalars = 256;
const maxCloseInputCodeUnits = 4096;
const maxDistanceCells = 8_000_000;

interface Candidate {
  position: number;
  distance: number;
  qualified: boolean;
}

interface Nearest {
  first: Candidate | null;
  secondDistance: number;
}

interface CloseRow {
  pair: number | null;
  possible: boolean;
}

interface CloseAlignment {
  reference: CloseRow[];
  saved: CloseRow[];
  paired: number;
  limited: boolean;
}

/** Keep exact correspondences and suggest only distinct, mutually preferred pairs in page order. */
export function suggestWitnessPairs(reference: readonly string[], saved: readonly (string | null)[], exact: ExactAlignment): CloseAlignment {
  const result = (limited: boolean): CloseAlignment => ({
    reference: reference.map(() => ({ pair: null, possible: false })),
    saved: saved.map(() => ({ pair: null, possible: false })), paired: 0, limited,
  });
  if ([...reference, ...saved].some(line => line && line.length > maxCloseInputCodeUnits)) return result(true);

  const left = reference.map(profile), right = saved.map(profile);
  const leftKeys = frequencies(left), rightKeys = frequencies(right);
  const exactLeft = new Set(left.map(line => line.text)), exactRight = new Set(right.map(line => line.text));
  const nearestLeft = left.map(newNearest), nearestRight = right.map(newNearest);
  const proposals = result(false);
  const anchors = [[-1, -1], ...exact.reference.flatMap((row, i) => row.pair === null ? [] : [[i, row.pair]]),
    [left.length, right.length]];

  const previous = new Uint16Array(maxCloseLineScalars + 1), next = new Uint16Array(previous.length);
  let cells = 0;
  for (let interval = 1; interval < anchors.length; interval++) {
    const [fromLeft, fromRight] = anchors[interval - 1], [toLeft, toRight] = anchors[interval];
    for (let i = fromLeft + 1; i < toLeft; i++) {
      if (!left[i].eligible) continue;
      for (let j = fromRight + 1; j < toRight; j++) {
        if (!right[j].eligible) continue;
        const a = left[i], b = right[j];
        // A more distant row cannot affect the margin of any qualifying candidate.
        if (lengthDifference(a.soft, b.soft) > maxComparisonDistance + minimumMargin) continue;
        const primary = boundedDistance(a.soft, b.soft);
        if (primary === null) return result(true);
        if (primary > maxComparisonDistance + minimumMargin) continue;

        let qualified = false;
        if (primary <= maxComparisonDistance && lengthDifference(a.raw, b.raw) <= maxExactTextDistance) {
          const secondary = boundedDistance(a.raw, b.raw);
          if (secondary === null) return result(true);
          qualified = secondary <= maxExactTextDistance;
        }
        consider(nearestLeft[i], { position: j, distance: primary, qualified });
        consider(nearestRight[j], { position: i, distance: primary, qualified });
        if (qualified) proposals.reference[i].possible = proposals.saved[j].possible = true;
      }
    }
  }

  const reciprocal = nearestLeft.flatMap((choice, i) => {
    const candidate = choice.first;
    if (!candidate?.qualified || !clearMargin(choice)) return [];
    const j = candidate.position, reverse = nearestRight[j];
    if (reverse.first?.position !== i || !clearMargin(reverse)) return [];
    if (leftKeys.get(left[i].key) !== 1 || rightKeys.get(right[j].key) !== 1
        || exactRight.has(left[i].text) || exactLeft.has(right[j].text)) return [];
    return [{ i, j }];
  });
  for (const pair of reciprocal) {
    // Leave every crossing unresolved rather than choosing a preferred order.
    if (reciprocal.some(other => (pair.i - other.i) * (pair.j - other.j) < 0)) continue;
    proposals.reference[pair.i].pair = pair.j;
    proposals.saved[pair.j].pair = pair.i;
    proposals.paired++;
  }
  return proposals;

  function boundedDistance(a: string[], b: string[]): number | null {
    cells += a.length * b.length;
    if (cells > maxDistanceCells) return null;
    let last = previous, row = next;
    for (let j = 0; j <= b.length; j++) last[j] = j;
    for (let i = 1; i <= a.length; i++) {
      row[0] = i;
      for (let j = 1; j <= b.length; j++) {
        row[j] = a[i - 1] === b[j - 1] ? last[j - 1] : 1 + Math.min(last[j], row[j - 1], last[j - 1]);
      }
      [last, row] = [row, last];
    }
    return last[b.length] / Math.max(a.length, b.length);
  }
}

function profile(source: string | null) {
  const text = source?.trim() ? source.normalize('NFC') : '';
  const key = text.normalize('NFD').replace(/[\p{Mark}\p{White_Space}]/gu, '').normalize('NFC');
  const raw = [...text], soft = [...key];
  return { text, key, raw, soft, eligible: raw.length <= maxCloseLineScalars && soft.length <= maxCloseLineScalars
    && soft.length >= minComparisonLength };
}

function frequencies(lines: { key: string }[]): Map<string, number> {
  const counts = new Map<string, number>();
  for (const { key } of lines) counts.set(key, (counts.get(key) ?? 0) + 1);
  return counts;
}

function newNearest(): Nearest { return { first: null, secondDistance: Infinity }; }

function lengthDifference(a: string[], b: string[]): number { return Math.abs(a.length - b.length) / Math.max(a.length, b.length); }

function consider(best: Nearest, candidate: Candidate): void {
  if (!best.first || candidate.distance < best.first.distance) {
    best.secondDistance = best.first?.distance ?? Infinity;
    best.first = candidate;
  } else best.secondDistance = Math.min(best.secondDistance, candidate.distance);
}

function clearMargin(nearest: Nearest): boolean {
  return !!nearest.first && nearest.secondDistance - nearest.first.distance >= minimumMargin - 1e-12;
}
