import type { CaptureDisplayDescriptor, GeometryPoint, ProjectPayload } from './api-client';
import { orderedSurfaceLines } from './diplomatic-batch';

export const maxWitnessBytes = 64 * 1024;
const maxLines = 256;
const maxLineScalars = 2048;

export function decodeWitnessText(bytes: ArrayBuffer): string[] {
  if (bytes.byteLength > maxWitnessBytes) throw new Error('Choose a UTF-8 text file up to 64 KiB.');
  let text: string;
  try { text = new TextDecoder('utf-8', { fatal: true }).decode(bytes); }
  catch { throw new Error('Save the reference as UTF-8 plain text.'); }
  if (text.includes('\0')) throw new Error('Save the reference as UTF-8 plain text.');
  const rows = text.split(/\r\n?|\n/);
  if (rows.at(-1) === '') rows.pop(); // A file terminator is separate from an empty line.
  if (rows.length > maxLines || rows.some(line => [...line].length > maxLineScalars))
    throw new Error('Use up to 256 reference lines of at most 2,048 characters each.');
  if (!rows.some(line => line.trim())) throw new Error('The reference needs at least one nonblank line.');
  return rows;
}

interface AlignedLine {
  pair: number | null;
  candidates: number;
}

export function alignWitness(reference: readonly string[], saved: readonly (string | null)[]): {
  reference: AlignedLine[]; saved: AlignedLine[]; paired: number;
} {
  if (reference.length > maxLines || saved.length > maxLines) throw new Error('Use a single page of up to 256 lines.');
  const normalized = (text: string | null) => text?.trim() ? text.normalize('NFC') : null;
  const left = reference.map(normalized), right = saved.map(normalized);
  const n = left.length, m = right.length, stride = m + 1;
  const cell = (i: number, j: number) => i * stride + j;
  const equal = (i: number, j: number) => left[i] !== null && left[i] === right[j];
  const before = new Uint16Array((n + 1) * (m + 1)), after = new Uint16Array(before.length);
  for (let i = 1; i <= n; i++) {
    for (let j = 1; j <= m; j++) {
      before[cell(i, j)] = equal(i - 1, j - 1) ? before[cell(i - 1, j - 1)] + 1
        : Math.max(before[cell(i - 1, j)], before[cell(i, j - 1)]);
    }
  }
  for (let i = n - 1; i >= 0; i--) {
    for (let j = m - 1; j >= 0; j--) {
      after[cell(i, j)] = equal(i, j) ? after[cell(i + 1, j + 1)] + 1
        : Math.max(after[cell(i + 1, j)], after[cell(i, j + 1)]);
    }
  }

  const length = before[cell(n, m)];
  const ranks = Array.from({ length }, () => ({ choices: 0, left: 0, right: 0 }));
  const referenceRows = Array.from({ length: n }, (): AlignedLine => ({ pair: null, candidates: 0 }));
  const savedRows = Array.from({ length: m }, (): AlignedLine => ({ pair: null, candidates: 0 }));
  for (let i = 0; i < n; i++) {
    for (let j = 0; j < m; j++) {
      const rank = before[cell(i, j)];
      if (!equal(i, j) || rank + 1 + after[cell(i + 1, j + 1)] !== length) continue;
      ranks[rank].choices++;
      ranks[rank].left = i;
      ranks[rank].right = j;
      referenceRows[i].candidates++;
      savedRows[j].candidates++;
    }
  }

  // Every longest alignment has one pair at each rank. A rank with only one viable
  // pair identifies that correspondence independently of any arbitrary tie break.
  let paired = 0;
  for (const rank of ranks) {
    if (rank.choices !== 1) continue;
    referenceRows[rank.left].pair = rank.right;
    savedRows[rank.right].pair = rank.left;
    paired++;
  }
  return { reference: referenceRows, saved: savedRows, paired };
}

type Surface = ProjectPayload['objects'][number]['surfaces'][number];
type SavedRevision = NonNullable<Surface['revisions']>[number];

export interface WitnessPageLine {
  id: string;
  crop: string | null;
}

export interface WitnessPage {
  version: number;
  lines: WitnessPageLine[];
  tracks: { label: string; readings: (string | null)[] }[];
}

export function witnessPage(project: ProjectPayload, display: CaptureDisplayDescriptor): WitnessPage {
  const surface = project.objects.flatMap(object => object.surfaces).find(page => page.id === display.surfaceId);
  const capture = surface?.captures.find(c => c.id === display.captureId);
  const recorded = capture?.frame?.imageChecksum;
  if (project.id !== display.projectId || !surface || display.orientation !== 'raw' || display.recordedChecksumStatus !== 'verified'
      || capture?.frame?.imageRef !== display.sourceFrameRef || recorded?.algorithm.toLowerCase() !== 'sha256'
      || recorded.digest.toLowerCase() !== display.observedSourceChecksum.digest.toLowerCase()
      || typeof project.version !== 'number' || !Number.isSafeInteger(project.version) || project.version < 1)
    throw new Error('The saved page differs from the verified capture. Reload the capture and try again.');

  const lines = orderedSurfaceLines(surface).filter(({ line }) => line.frameRef === display.sourceFrameRef).map(({ line }) => line);
  if (!lines.length || lines.length > maxLines) throw new Error('The displayed capture needs 1–256 saved lines.');
  const visibleLines = new Set(lines.map(line => line.id));
  const revisionIds = new Map<string, SavedRevision | null>();
  const raw = new Map<string, Map<string, { text: string; time: number; submillisecond: number }>>();
  for (const revision of surface.revisions ?? []) {
    if (revision.id) revisionIds.set(revision.id, revisionIds.has(revision.id) ? null : revision);
    const name = revision.author?.modelIdentity;
    if (!name || revision.author?.isModel !== true || revision.layer !== 'l0RawRecognition'
        || !visibleLines.has(revision.scopeId) || typeof revision.text !== 'string' || !revision.createdAt) continue;
    const time = Date.parse(revision.createdAt);
    if (!Number.isFinite(time)) continue;
    // The native timestamps can retain seven fractional digits, beyond Date.parse precision.
    const fraction = /\.(\d+)(?:Z|[+-]\d{2}:\d{2})$/.exec(revision.createdAt)?.[1] ?? '';
    const submillisecond = Number(fraction.padEnd(7, '0').slice(3, 7));
    let readings = raw.get(name);
    if (!readings) raw.set(name, readings = new Map());
    const previous = readings.get(revision.scopeId);
    if (!previous || time > previous.time || (time === previous.time && submillisecond >= previous.submillisecond))
      readings.set(revision.scopeId, { text: revision.text, time, submillisecond });
  }

  const diplomatic = lines.map(line => {
    const revision = line.diplomaticRevisionId ? revisionIds.get(line.diplomaticRevisionId) : null;
    return revision?.scopeId === line.id && revision.layer === 'l1Diplomatic' && typeof revision.text === 'string'
      ? revision.text : null;
  });
  const tracks = [{ label: 'Diplomatic (L1)', readings: diplomatic }];
  for (const name of [...raw.keys()].sort()) {
    const readings = raw.get(name)!;
    tracks.push({ label: `OCR (L0) · ${name}`, readings: lines.map(line => readings.get(line.id)?.text ?? null) });
  }
  return {
    version: project.version,
    lines: lines.map(line => ({ id: line.id, crop: cropBox(line.polygon.length >= 3 ? line.polygon : line.baseline, display) })),
    tracks,
  };
}

function cropBox(points: GeometryPoint[], display: CaptureDisplayDescriptor): string | null {
  if (points.length < 2) return null;
  const { sourceWidth, sourceHeight } = display;
  let minX = sourceWidth, minY = sourceHeight, maxX = 0, maxY = 0;
  for (const { x, y } of points) {
    if (!Number.isFinite(x) || !Number.isFinite(y) || x < 0 || y < 0 || x > sourceWidth || y > sourceHeight) return null;
    minX = Math.min(minX, x); minY = Math.min(minY, y);
    maxX = Math.max(maxX, x); maxY = Math.max(maxY, y);
  }
  if (minX === maxX && minY === maxY) return null;
  const originX = Math.max(0, Math.floor(minX) - 4), originY = Math.max(0, Math.floor(minY) - 4);
  const width = Math.min(sourceWidth, Math.ceil(maxX) + 4) - originX;
  const height = Math.min(sourceHeight, Math.ceil(maxY) + 4) - originY;
  return `${originX} ${originY} ${width} ${height}`;
}
