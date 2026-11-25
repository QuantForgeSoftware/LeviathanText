import { LineRestructureRecoveryStore } from './line-restructure-recovery';
import type {
  LineRestructureRecoveryGeometry,
  LineRestructureRecoveryResponse,
  LineRestructureRecoveryScope,
  LineRestructureRecoveryStorage,
  LineRestructureRecoverySubmission,
} from './line-restructure-recovery';
import type { CaptureDisplayDescriptor } from './api-client';
import type { WorkspaceOwner } from './workspace-access-types';

class MemoryStorage implements LineRestructureRecoveryStorage {
  readonly values = new Map<string, string>();
  get length(): number { return this.values.size; }
  key(index: number): string | null { return [...this.values.keys()][index] ?? null; }
  getItem(key: string): string | null { return this.values.get(key) ?? null; }
  setItem(key: string, value: string): void { this.values.set(key, value); }
}

const ORIGIN = 'https://generated.invalid';
const OWNER: WorkspaceOwner = { workspaceNamespace: '11111111-1111-4111-8111-111111111111', accountId: 'account-a' };
const DISPLAY: CaptureDisplayDescriptor = {
  schemaVersion: 1, projectId: 'project-a', surfaceId: 'surface-a', captureId: 'capture-a', sourceFrameRef: 'frame-a',
  recordedSourceChecksum: { algorithm: 'sha256', digest: 'a'.repeat(64) }, recordedChecksumStatus: 'verified',
  observedSourceChecksum: { algorithm: 'sha256', digest: 'b'.repeat(64) }, sourceWidth: 100, sourceHeight: 80,
  displayWidth: 50, displayHeight: 40, scaleX: 0.5, scaleY: 0.5, orientation: 'raw', mediaType: 'image/png',
  derivativeId: 'derivative-a', displayChecksum: { algorithm: 'sha256', digest: 'c'.repeat(64) },
};
const GEOMETRY: LineRestructureRecoveryGeometry = {
  polygon: [{ x: 110, y: 10 }, { x: 210, y: 10 }, { x: 210, y: 50 }],
  baseline: [{ x: 110, y: 45 }, { x: 210, y: 45 }],
};
const SECOND_GEOMETRY: LineRestructureRecoveryGeometry = {
  polygon: [{ x: 110, y: 60 }, { x: 210, y: 60 }, { x: 210, y: 100 }],
  baseline: [{ x: 110, y: 95 }, { x: 210, y: 95 }],
};
const SPLIT: LineRestructureRecoverySubmission = { kind: 'split', lineId: 'ln-target', geometry: GEOMETRY, splitY: 30 };
const MERGE: LineRestructureRecoverySubmission = {
  kind: 'merge', firstLineId: 'ln-target', secondLineId: 'ln-other',
  firstGeometry: GEOMETRY, secondGeometry: SECOND_GEOMETRY,
};
const EXPECTED_IDS = ['ln-target', 'ln-other'] as const;
const SPLIT_RESPONSE: LineRestructureRecoveryResponse = { kind: 'split', topLineId: 'ln-top', bottomLineId: 'ln-bottom' };
const MERGE_RESPONSE: LineRestructureRecoveryResponse = { kind: 'merge', lineId: 'ln-target' };
const MAX_LINE_ID = 'ln-' + 'x'.repeat(63);
const OTHER_MAX_LINE_ID = 'ln-' + 'y'.repeat(63);

describe('LineRestructureRecoveryStore', () => {
  let storage: MemoryStorage, store: LineRestructureRecoveryStore, sequence: number;

  beforeEach(() => { storage = new MemoryStorage(); sequence = 0; store = new LineRestructureRecoveryStore(storage, ORIGIN); });

  function scope(): LineRestructureRecoveryScope {
    return store.scope(OWNER, DISPLAY)!;
  }

  function prepare(input: LineRestructureRecoveryScope = scope(), submitted: LineRestructureRecoverySubmission = SPLIT,
    expected: readonly string[] = EXPECTED_IDS, generatedId?: string): string {
    const result = store.prepare(input, submitted, expected, () => generatedId ?? `operation-${++sequence}`);
    if (!result.ok) throw Error(result.reason);
    return result.operationId;
  }

  function entry(suffix: ':prepared' | ':acknowledged' = ':prepared') {
    const key = [...storage.values.keys()].find(value => value.endsWith(suffix));
    if (key === undefined) throw Error('missing recovery entry');
    const raw = storage.getItem(key)!;
    return { key, raw, value: JSON.parse(raw) as Record<string, unknown> };
  }

  function keyPrefix(key: string, operationId: string, suffix: string): string {
    return key.slice(0, -(operationId + suffix).length);
  }

  function fillPreparedRecords(total: number, template = entry()): void {
    const firstId = template.value['operationId'] as string;
    const prefix = keyPrefix(template.key, firstId, ':prepared');
    for (let index = 2; index <= total; index++) {
      const id = `injected-${index}`;
      const value = { ...JSON.parse(template.raw) as Record<string, unknown>, operationId: id };
      storage.setItem(prefix + id + ':prepared', JSON.stringify(value));
    }
  }

  function totalBytes(values: Iterable<string>): number {
    return [...values].reduce((total, raw) => total + new TextEncoder().encode(raw).length, 0);
  }

  function largeExpectedIds(): string[] {
    const ids = Array.from({ length: 4094 }, (_, index) => `ln-${index.toString(36).padStart(4, '0')}-xxxx`);
    return [...ids, 'ln-target', 'ln-other'];
  }

  it('round-trips exact split scope, geometry, coordinates and splitY without replay authority', () => {
    const input = scope(); const id = prepare(input); const observed = store.inspect(input);
    expect(storage.length).toBe(1);
    expect(entry().value).toEqual({ version: 1, kind: 'line-restructure-prepared', operationId: id,
      scope: input, submitted: SPLIT, expectedLineIds: EXPECTED_IDS });
    expect(observed).toEqual({ status: 'ok', records: [{ operationId: id, state: 'prepared', scope: input,
      submitted: SPLIT, expectedLineIds: EXPECTED_IDS }] });
    expect(Object.keys(input).sort()).toEqual(['accountId', 'area', 'captureId', 'derivativeId', 'displayChecksum',
      'frameRef', 'observedSourceChecksum', 'origin', 'projectId', 'recordedSourceChecksum', 'sourceHeight',
      'sourceWidth', 'surfaceId', 'workspaceNamespace']);
    expect(Object.keys(observed.records[0]).sort()).not.toContain('replay');
    expect(JSON.stringify(observed)).not.toContain('replay');
  });

  it('round-trips exact merge IDs and both geometries', () => {
    const input = scope(); const id = prepare(input, MERGE);
    expect(store.inspect(input)).toEqual({ status: 'ok', records: [{ operationId: id, state: 'prepared', scope: input,
      submitted: MERGE, expectedLineIds: EXPECTED_IDS }] });
    expect(entry().value['submitted']).toEqual(MERGE);
  });

  it('appends and verifies a separate exact split acknowledgement without changing prepared bytes', () => {
    const id = prepare(); const prepared = entry();
    expect(store.acknowledge(id, SPLIT_RESPONSE)).toEqual({ ok: true, operationId: id });
    expect(storage.length).toBe(2);
    expect(entry()).toEqual(prepared);
    expect(entry(':acknowledged').value).toEqual({ version: 1, kind: 'line-restructure-acknowledged', operationId: id,
      scope: scope(), response: SPLIT_RESPONSE });
    const observed = store.inspect(scope());
    expect(observed.status).toBe('ok');
    expect(observed.records[0].state).toBe('acknowledged');
    expect(observed.records[0].response).toEqual(SPLIT_RESPONSE);
    expect(observed.records[0].submitted).toEqual(SPLIT);
  });

  it('appends and verifies a separate exact merge acknowledgement naming the first line', () => {
    const id = prepare(scope(), MERGE); const prepared = entry();
    expect(store.acknowledge(id, MERGE_RESPONSE)).toEqual({ ok: true, operationId: id });
    expect(entry()).toEqual(prepared);
    expect(entry(':acknowledged').value).toEqual({ version: 1, kind: 'line-restructure-acknowledged', operationId: id,
      scope: scope(), response: MERGE_RESPONSE });
    expect(store.inspect(scope()).records[0]).toEqual({ operationId: id, state: 'acknowledged', scope: scope(),
      submitted: MERGE, expectedLineIds: EXPECTED_IDS, response: MERGE_RESPONSE });
  });

  it('accepts any two distinct valid split IDs that were not expected', () => {
    const id = prepare();
    const response: LineRestructureRecoveryResponse = { kind: 'split', topLineId: 'ln-A.z_0:-', bottomLineId: 'ln-N.z_0:-' };
    expect(store.acknowledge(id, response)).toEqual({ ok: true, operationId: id });
    expect(store.inspect(scope()).records[0].response).toEqual(response);
  });

  it('rejects wrong response kinds, existing split IDs and duplicate new split IDs', () => {
    const id = prepare();
    const invalid: readonly LineRestructureRecoveryResponse[] = [
      MERGE_RESPONSE,
      { kind: 'split', topLineId: 'ln-target', bottomLineId: 'ln-bottom' },
      { kind: 'split', topLineId: 'ln-top', bottomLineId: 'ln-other' },
      { kind: 'split', topLineId: 'ln-new', bottomLineId: 'ln-new' },
    ];
    for (const response of invalid) {
      expect(store.acknowledge(id, response)).toEqual({ ok: false,
        reason: response.kind === 'split' && response.topLineId === response.bottomLineId
          ? 'acknowledgement-invalid' : 'acknowledgement-mismatch' });
      expect(storage.length).toBe(1);
    }
  });

  it('rejects merge acknowledgements that do not name the exact first line', () => {
    const id = prepare(scope(), MERGE);
    for (const lineId of ['ln-other', 'ln-merged', 'ln-target ']) {
      expect(store.acknowledge(id, { kind: 'merge', lineId }))
        .toEqual({ ok: false, reason: lineId === 'ln-target ' ? 'acknowledgement-invalid' : 'acknowledgement-mismatch' });
      expect(storage.length).toBe(1);
    }
    expect(store.acknowledge(id, SPLIT_RESPONSE)).toEqual({ ok: false, reason: 'acknowledgement-mismatch' });
  });

  it('refuses a second acknowledgement without changing either exact record', () => {
    const id = prepare(); store.acknowledge(id, SPLIT_RESPONSE); const before = [...storage.values.entries()];
    expect(store.acknowledge(id, SPLIT_RESPONSE)).toEqual({ ok: false, reason: 'acknowledgement-exists' });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('refuses acknowledgement when no prepared operation exists', () => {
    expect(store.acknowledge('operation-missing', SPLIT_RESPONSE)).toEqual({ ok: false, reason: 'prepared-missing' });
    expect(storage.length).toBe(0);
  });

  it('rejects a stored acknowledgement whose exact prepared record is missing', () => {
    const id = prepare(); store.acknowledge(id, SPLIT_RESPONSE);
    const acknowledged = entry(':acknowledged');
    storage.values.delete(entry().key);
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(storage.length).toBe(1);
    expect(entry(':acknowledged')).toEqual(acknowledged);
  });

  it('isolates owner, origin and every exact frame field', () => {
    prepare(); const input = scope();
    const variants: LineRestructureRecoveryScope[] = [
      store.scope({ ...OWNER, accountId: 'account-b' }, DISPLAY)!,
      store.scope({ ...OWNER, workspaceNamespace: '22222222-2222-4222-8222-222222222222' }, DISPLAY)!,
      store.scope(OWNER, { ...DISPLAY, projectId: 'project-b' })!,
      store.scope(OWNER, { ...DISPLAY, surfaceId: 'surface-b' })!,
      store.scope(OWNER, { ...DISPLAY, captureId: 'capture-b' })!,
      store.scope(OWNER, { ...DISPLAY, sourceFrameRef: 'frame-b' })!,
      store.scope(OWNER, { ...DISPLAY, sourceWidth: 101 })!,
      store.scope(OWNER, { ...DISPLAY, sourceHeight: 81 })!,
      store.scope(OWNER, { ...DISPLAY, recordedSourceChecksum: { algorithm: 'sha512', digest: 'd'.repeat(64) } })!,
      store.scope(OWNER, { ...DISPLAY, recordedSourceChecksum: { algorithm: 'sha256', digest: 'd'.repeat(64) } })!,
      store.scope(OWNER, { ...DISPLAY, observedSourceChecksum: { algorithm: 'sha256', digest: 'e'.repeat(64) } })!,
      store.scope(OWNER, { ...DISPLAY, derivativeId: 'derivative-b' })!,
      store.scope(OWNER, { ...DISPLAY, displayChecksum: { algorithm: 'sha256', digest: 'f'.repeat(64) } })!,
    ];
    for (const variant of variants) expect(store.inspect(variant)).toEqual({ status: 'ok', records: [] });
    expect(new LineRestructureRecoveryStore(storage, 'https://other.invalid').inspect(input))
      .toEqual({ status: 'invalid', records: [] });
  });

  it('does not bind target IDs or expected arrays into the frame scope', () => {
    const input = scope();
    const first = prepare(input, SPLIT, ['ln-target', 'ln-other'], 'operation-a');
    prepare(input, MERGE, ['ln-target', 'ln-other', 'ln-third'], 'operation-b');
    const observed = store.inspect(input);
    expect(observed.status).toBe('ok');
    expect(observed.records.map(record => record.operationId)).toEqual(['operation-a', 'operation-b']);
    expect(observed.records[0].expectedLineIds).toEqual(['ln-target', 'ln-other']);
    expect(observed.records[1].expectedLineIds).toEqual(['ln-target', 'ln-other', 'ln-third']);
    expect(Object.keys(input)).not.toContain('lineId');
    expect(Object.keys(input)).not.toContain('expectedLineIds');
    expect(store.acknowledge(first, SPLIT_RESPONSE).ok).toBeTrue();
    expect(store.inspect(input).records.map(record => record.state)).toEqual(['acknowledged', 'prepared']);
  });

  it('rejects invalid scope construction and scopes containing target IDs', () => {
    expect(store.scope(null, DISPLAY)).toBeNull();
    expect(store.scope(OWNER, { ...DISPLAY, sourceFrameRef: 'bad frame' })).toBeNull();
    expect(store.scope(OWNER, { ...DISPLAY, sourceWidth: 0 })).toBeNull();
    expect(store.scope(OWNER, { ...DISPLAY, sourceHeight: 1.5 })).toBeNull();
    expect(store.scope(OWNER, { ...DISPLAY, observedSourceChecksum: { algorithm: 'md5', digest: 'x' } } as unknown as CaptureDisplayDescriptor)).toBeNull();
    expect(store.scope({ ...OWNER, accountId: 'x'.repeat(257) }, DISPLAY)).toBeNull();
    for (const invalid of [
      { ...scope(), origin: 'https://other.invalid' },
      { ...scope(), area: 'sessionStorage' },
      { ...scope(), lineId: 'ln-target' },
      { ...scope(), expectedLineIds: EXPECTED_IDS },
    ]) {
      expect(store.prepare(invalid as LineRestructureRecoveryScope, SPLIT, EXPECTED_IDS, () => 'invalid').ok).toBeFalse();
      expect(store.inspect(invalid as LineRestructureRecoveryScope)).toEqual({ status: 'invalid', records: [] });
    }
    expect(storage.length).toBe(0);
  });

  it('rejects invalid operation IDs and operation-ID generator faults before writing', () => {
    for (const value of ['', 'bad id', 'bad:id', 'bad\nid', 'operation\n', 'é', 'x'.repeat(129)])
      expect(store.prepare(scope(), SPLIT, EXPECTED_IDS, () => value)).toEqual({ ok: false, reason: 'operation-id-unavailable' });
    expect(store.prepare(scope(), SPLIT, EXPECTED_IDS, () => { throw Error('generated fault'); }))
      .toEqual({ ok: false, reason: 'operation-id-unavailable' });
    expect(storage.length).toBe(0);
  });

  it('rejects duplicate operation IDs in one scope and across scopes without overwriting bytes', () => {
    const id = prepare(); const before = [...storage.values.entries()];
    expect(store.prepare(scope(), MERGE, EXPECTED_IDS, () => id)).toEqual({ ok: false, reason: 'operation-id-collision' });
    const other = store.scope(OWNER, { ...DISPLAY, sourceFrameRef: 'frame-b' })!;
    expect(store.prepare(other, SPLIT, EXPECTED_IDS, () => id)).toEqual({ ok: false, reason: 'operation-id-collision' });
    expect([...storage.values.entries()]).toEqual(before);
    const temporary = prepare(other, SPLIT, EXPECTED_IDS, 'temporary-operation');
    const temporaryKey = [...storage.values.keys()].find(key => key.endsWith(':temporary-operation:prepared'))!;
    storage.setItem(keyPrefix(temporaryKey, temporary, ':prepared') + id + ':prepared',
      JSON.stringify({ ...entry().value, scope: other }));
    expect(store.acknowledge(id, SPLIT_RESPONSE)).toEqual({ ok: false, reason: 'operation-ambiguous' });
    expect(store.inspect(scope()).status).toBe('ok');
    expect(store.inspect(other).status).toBe('ok');
  });

  it('rejects malformed prepared evidence without exposing payload or changing bytes', () => {
    prepare(); const original = entry(); const value = original.value;
    const submitted = value['submitted'] as LineRestructureRecoverySubmission;
    const originalScope = value['scope'] as LineRestructureRecoveryScope;
    const geometry = submitted.kind === 'split' ? submitted.geometry : submitted.firstGeometry;
    const variants = [
      '{not-json', 'x'.repeat(65537),
      JSON.stringify({ ...value, version: 2 }),
      JSON.stringify({ ...value, kind: 'line-restructure-unknown' }),
      JSON.stringify({ ...value, operationId: 'bad id' }),
      JSON.stringify({ ...value, operationId: 'operation\n' }),
      JSON.stringify({ ...value, credential: 'generated-secret' }),
      JSON.stringify({ ...value, scope: { ...originalScope, frameRef: 'bad frame' } }),
      JSON.stringify({ ...value, scope: { ...originalScope, lineId: 'ln-target' } }),
      JSON.stringify({ ...value, submitted: { ...submitted, splitY: '30' } }),
      JSON.stringify({ ...value, submitted: { ...submitted, splitY: null } }),
      JSON.stringify({ ...value, submitted: { ...submitted, geometry: { polygon: [{ x: 1, y: 2, z: 3 }], baseline: [] } } }),
      JSON.stringify({ ...value, submitted: { ...submitted, geometry: { polygon: [{ x: '1', y: 2 }], baseline: [] } } }),
      JSON.stringify({ ...value, submitted: { ...submitted, geometry: { polygon: geometry.polygon, baseline: 'bad' } } }),
      JSON.stringify({ ...value, submitted: { ...submitted, extra: true } }),
      JSON.stringify({ ...value, expectedLineIds: 'ln-target' }),
      JSON.stringify({ ...value, expectedLineIds: ['ln-target', 'ln-target'] }),
      JSON.stringify({ ...value, expectedLineIds: ['bad id'] }),
      JSON.stringify({ ...value, expectedLineIds: ['ln-other'] }),
      JSON.stringify({ ...value, expectedLineIds: [null] }),
      original.raw.replace('"x":110', '"x":-0'),
      original.raw.replace('"x":110', '"x":1e400'),
      original.raw.replace('"splitY":30', '"splitY":-0'),
    ];
    const write = spyOn(storage, 'setItem').and.callThrough();
    for (const raw of variants) {
      storage.setItem(original.key, raw);
      expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
      expect(storage.getItem(original.key)).toBe(raw);
    }
    write.and.callThrough();
    expect(original.raw).not.toContain('generated-secret');
    storage.setItem(original.key, original.raw);
    expect(store.inspect(scope()).status).toBe('ok');
  });

  it('rejects semantically invalid stored merge evidence', () => {
    prepare(scope(), MERGE); const original = entry(); const value = original.value;
    const submitted = value['submitted'] as LineRestructureRecoverySubmission;
    const variants = [
      JSON.stringify({ ...value, submitted: { ...submitted, secondLineId: 'ln-target' } }),
      JSON.stringify({ ...value, submitted: { ...submitted, secondLineId: 'ln-missing' } }),
      JSON.stringify({ ...value, submitted: { ...submitted, firstLineId: 'bad id' } }),
      original.raw.replace('"y":60', '"y":-0'),
    ];
    for (const raw of variants) {
      storage.setItem(original.key, raw);
      expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
      expect(storage.getItem(original.key)).toBe(raw);
    }
  });

  it('preserves exact valid stored bytes, including noncanonical JSON whitespace', () => {
    prepare(); const original = entry(); const spaced = ' \n' + original.raw + '\n\t ';
    storage.setItem(original.key, spaced);
    expect(store.inspect(scope()).status).toBe('ok');
    expect(storage.getItem(original.key)).toBe(spaced);
    expect([...storage.values.entries()]).toEqual([[original.key, spaced]]);
  });

  it('accepts the inclusive 64 KiB record bound and rejects one additional byte', () => {
    prepare(); const original = entry();
    const exact = original.raw + ' '.repeat(64 * 1024 - new TextEncoder().encode(original.raw).length);
    storage.setItem(original.key, exact);
    expect(store.inspect(scope()).status).toBe('ok');
    storage.setItem(original.key, exact + ' ');
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(storage.getItem(original.key)).toBe(exact + ' ');
  });

  it('rejects wrong prepared keys, operation IDs and scopes while preserving exact bytes', () => {
    const id = prepare(); const original = entry();
    const wrongKey = original.key + ':extra';
    storage.setItem(wrongKey, original.raw);
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(storage.getItem(wrongKey)).toBe(original.raw);
    storage.values.delete(wrongKey);
    storage.setItem(original.key, JSON.stringify({ ...original.value, operationId: 'operation-other' }));
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    storage.setItem(original.key, original.raw);
    const other = store.scope(OWNER, { ...DISPLAY, sourceFrameRef: 'frame-b' })!;
    const temporary = prepare(other, SPLIT, EXPECTED_IDS, 'temporary-operation');
    const temporaryKey = [...storage.values.keys()].find(key => key.endsWith(':temporary-operation:prepared'))!;
    storage.setItem(keyPrefix(temporaryKey, temporary, ':prepared') + id + ':prepared', original.raw);
    expect(store.inspect(other)).toEqual({ status: 'invalid', records: [] });
    expect(store.inspect(scope()).status).toBe('ok');
  });

  it('rejects malformed or semantically wrong acknowledgement evidence without changing bytes', () => {
    const id = prepare(); store.acknowledge(id, SPLIT_RESPONSE);
    const original = entry(':acknowledged'); const value = original.value;
    const originalResponse = value['response'] as LineRestructureRecoveryResponse;
    const originalScope = value['scope'] as LineRestructureRecoveryScope;
    const variants = [
      JSON.stringify({ ...value, operationId: 'operation-other' }),
      JSON.stringify({ ...value, scope: { ...originalScope, frameRef: 'frame-b' } }),
      JSON.stringify({ ...value, response: { ...originalResponse, topLineId: 'ln-target' } }),
      JSON.stringify({ ...value, response: { ...originalResponse, bottomLineId: 'ln-other' } }),
      JSON.stringify({ ...value, response: { ...originalResponse, bottomLineId: 'ln-top' } }),
      JSON.stringify({ ...value, response: { ...originalResponse, topLineId: 'bad id' } }),
      JSON.stringify({ ...value, response: MERGE_RESPONSE }),
      JSON.stringify({ ...value, response: { ...originalResponse, credential: 'generated-secret' } }),
      JSON.stringify({ ...value, credential: 'generated-secret' }),
    ];
    for (const raw of variants) {
      storage.setItem(original.key, raw);
      expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
      expect(storage.getItem(original.key)).toBe(raw);
    }
    const wrongKey = original.key + ':extra';
    storage.setItem(wrongKey, original.raw);
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(storage.getItem(wrongKey)).toBe(original.raw);
  });

  it('rejects stored merge acknowledgement evidence that does not name the first line', () => {
    const id = prepare(scope(), MERGE); store.acknowledge(id, MERGE_RESPONSE);
    const original = entry(':acknowledged');
    for (const lineId of ['ln-other', 'ln-merged']) {
      const raw = JSON.stringify({ ...original.value, response: { kind: 'merge', lineId } });
      storage.setItem(original.key, raw);
      expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
      expect(storage.getItem(original.key)).toBe(raw);
    }
  });

  it('rejects nonfinite, negative-zero, malformed, sparse and oversized geometry before writing', () => {
    const sparse = new Array<{ x: number; y: number }>(1);
    const invalid: unknown[] = [
      { polygon: [{ x: Number.NaN, y: 1 }], baseline: [] },
      { polygon: [{ x: Number.POSITIVE_INFINITY, y: 1 }], baseline: [] },
      { polygon: [{ x: -0, y: 1 }], baseline: [] },
      { polygon: [{ x: 1, y: -0 }], baseline: [] },
      { polygon: [{ x: '1', y: 2 }], baseline: [] },
      { polygon: [{ x: 1 }], baseline: [] },
      { polygon: [{ x: 1, y: 2, z: 3 }], baseline: [] },
      { polygon: sparse, baseline: [] },
      { polygon: 'bad', baseline: [] },
      { polygon: [], baseline: [{ x: 1, y: Number.NaN }] },
      { polygon: [], baseline: Array.from({ length: 1025 }, () => ({ x: 1, y: 2 })) },
      { polygon: [], baseline: [], extra: true },
    ];
    for (const geometry of invalid) {
      expect(store.prepare(scope(), { ...SPLIT, geometry } as LineRestructureRecoverySubmission, EXPECTED_IDS, () => 'invalid').ok).toBeFalse();
      expect(store.prepare(scope(), { ...MERGE, firstGeometry: geometry } as LineRestructureRecoverySubmission, EXPECTED_IDS, () => 'invalid').ok).toBeFalse();
      expect(store.prepare(scope(), { ...MERGE, secondGeometry: geometry } as LineRestructureRecoverySubmission, EXPECTED_IDS, () => 'invalid').ok).toBeFalse();
    }
    expect(storage.length).toBe(0);
  });

  it('accepts inclusive 1024-point bounds for every geometry array and finite negative values', () => {
    const polygon = Array.from({ length: 1024 }, (_, index) => ({ x: -index - 0.5, y: index + 1 }));
    const baseline = Array.from({ length: 1024 }, (_, index) => ({ x: index, y: -index - 1 }));
    const submitted: LineRestructureRecoverySubmission = { kind: 'split', lineId: 'ln-target',
      geometry: { polygon, baseline }, splitY: -0.5 };
    const id = prepare(scope(), submitted);
    expect(store.inspect(scope()).records[0].submitted).toEqual(submitted);
    expect(id).toBe('operation-1');
  });

  it('rejects invalid splitY values before writing', () => {
    for (const splitY of [Number.NaN, Number.POSITIVE_INFINITY, Number.NEGATIVE_INFINITY, -0, '30', null, undefined]) {
      expect(store.prepare(scope(), { ...SPLIT, splitY } as unknown as LineRestructureRecoverySubmission,
        EXPECTED_IDS, () => 'invalid')).toEqual({ ok: false, reason: 'scope-or-submission-invalid' });
    }
    expect(storage.length).toBe(0);
  });

  it('accepts legacy ln-prefixed target IDs without requiring the server new-ID hyphen', () => {
    const input = scope();
    const submitted: LineRestructureRecoverySubmission = { ...SPLIT, lineId: 'ln1' };
    const id = store.prepare(input, submitted, ['ln1', 'ln2'], () => 'legacy-target');
    expect(id).toEqual({ ok: true, operationId: 'legacy-target' });
    expect(store.inspect(input).records[0].submitted).toEqual(submitted);
    expect(store.acknowledge('legacy-target', SPLIT_RESPONSE).ok).toBeTrue();
  });

  it('accepts punctuation-first server IDs and unrelated punctuation-first inventory IDs', () => {
    const input = scope();
    const submitted: LineRestructureRecoverySubmission = { ...SPLIT, lineId: 'ln-_target' };
    const response: LineRestructureRecoveryResponse = { kind: 'split', topLineId: 'ln-.top', bottomLineId: 'ln-:bottom' };
    const id = store.prepare(input, submitted, ['ln-_target', 'ln-_other'], () => 'punctuation-ids');
    expect(id).toEqual({ ok: true, operationId: 'punctuation-ids' });
    expect(store.acknowledge('punctuation-ids', response)).toEqual({ ok: true, operationId: 'punctuation-ids' });
    expect(store.inspect(input).records[0].response).toEqual(response);
  });

  it('rejects invalid target IDs, missing expected targets and identical merge IDs', () => {
    const invalidIds = ['', 'line-a', 'ln-', 'ln-é', 'ln-bad id', 'ln-bad\n', `ln-${'x'.repeat(64)}`];
    for (const lineId of invalidIds) {
      expect(store.prepare(scope(), { ...SPLIT, lineId }, [lineId], () => 'invalid').ok).toBeFalse();
      expect(store.prepare(scope(), { ...MERGE, firstLineId: lineId }, EXPECTED_IDS, () => 'invalid').ok).toBeFalse();
    }
    expect(store.prepare(scope(), SPLIT, ['ln-other'], () => 'invalid').ok).toBeFalse();
    expect(store.prepare(scope(), MERGE, ['ln-target'], () => 'invalid').ok).toBeFalse();
    expect(store.prepare(scope(), { ...MERGE, secondLineId: 'ln-target' }, EXPECTED_IDS, () => 'invalid').ok).toBeFalse();
    expect(storage.length).toBe(0);
  });

  it('accepts the longest IDs permitted by the specified line-ID grammar', () => {
    const id = prepare();
    expect(store.acknowledge(id, { kind: 'split', topLineId: MAX_LINE_ID, bottomLineId: OTHER_MAX_LINE_ID }))
      .toEqual({ ok: true, operationId: id });
    const mergeId = prepare(scope(), { ...MERGE, firstLineId: MAX_LINE_ID, secondLineId: OTHER_MAX_LINE_ID },
      [MAX_LINE_ID, OTHER_MAX_LINE_ID], 'max-merge');
    expect(store.acknowledge(mergeId, { kind: 'merge', lineId: MAX_LINE_ID })).toEqual({ ok: true, operationId: 'max-merge' });
  });

  it('rejects invalid, duplicate, sparse and oversized expected ID arrays', () => {
    const sparse = new Array<string>(1);
    const invalid: unknown[] = [
      'ln-target', [''], ['bad id'], ['ln-bad\tid'], ['ln-bad\u00a0id'], ['ln-bad\u0000id'],
      [`ln-${'x'.repeat(64)}`], ['ln-target', 'ln-target'], sparse,
      Array.from({ length: 4097 }, (_, index) => `ln-${index}`), [null],
    ];
    for (const expected of invalid)
      expect(store.prepare(scope(), SPLIT, expected as readonly string[], () => 'invalid').ok).toBeFalse();
    expect(storage.length).toBe(0);
  });

  it('accepts the inclusive 4096-ID array bound when the byte bound allows it', () => {
    const expected = [...Array.from({ length: 4094 }, (_, index) => `ln-${index.toString(36)}`), 'ln-target', 'ln-other'];
    const id = prepare(scope(), SPLIT, expected);
    expect(store.inspect(scope()).records[0].expectedLineIds).toEqual(expected);
    expect(id).toBe('operation-1');
  });

  it('refuses oversized canonical records, including UTF-8 byte overflow', () => {
    const ascii = Array.from({ length: 4095 }, (_, index) => `ln-${index.toString(36).padStart(4, '0')}-${'x'.repeat(56)}`);
    expect(store.prepare(scope(), SPLIT, [...ascii, 'ln-target'], () => 'ascii-oversized'))
      .toEqual({ ok: false, reason: 'record-too-large' });
    const unicodeOrigin = 'https://' + 'é'.repeat(1010);
    const unicodeStore = new MemoryStorage(); const unicode = new LineRestructureRecoveryStore(unicodeStore, unicodeOrigin);
    const unicodeScope = unicode.scope(OWNER, DISPLAY)!;
    const unicodeIds = Array.from({ length: 939 }, (_, index) => `ln-${index.toString(36).padStart(4, '0')}-${'x'.repeat(56)}`);
    expect(unicode.prepare(unicodeScope, SPLIT, [...unicodeIds, 'ln-target'], () => 'unicode-oversized'))
      .toEqual({ ok: false, reason: 'record-too-large' });
    expect(storage.length).toBe(0); expect(unicodeStore.length).toBe(0);
  });

  it('rejects malformed acknowledgement arguments without writing', () => {
    const id = prepare();
    const invalid: unknown[] = [null, {}, { ...SPLIT_RESPONSE, topLineId: undefined },
      { ...SPLIT_RESPONSE, topLineId: 'bad id' }, { ...SPLIT_RESPONSE, topLineId: 'ln-"quoted"' },
      { ...SPLIT_RESPONSE, topLineId: 'ln-é' }, { ...SPLIT_RESPONSE, topLineId: `ln-${'x'.repeat(64)}` },
      { ...SPLIT_RESPONSE, topLineId: 'ln-new\n' }, { ...SPLIT_RESPONSE, bottomLineId: 'ln-top' },
      { ...SPLIT_RESPONSE, credential: 'generated-secret' }, { kind: 'merge', lineId: 'ln-target', extra: true }];
    for (const value of invalid)
      expect(store.acknowledge(id, value as LineRestructureRecoveryResponse)).toEqual({ ok: false, reason: 'acknowledgement-invalid' });
    for (const operation of ['', 'bad id', 'operation\n'])
      expect(store.acknowledge(operation, SPLIT_RESPONSE)).toEqual({ ok: false, reason: 'acknowledgement-invalid' });
    expect(storage.length).toBe(1);
  });

  it('defensively copies inputs and returns detached read-only observations', () => {
    const polygon = [{ x: 110, y: 10 }]; const baseline = [{ x: 110, y: 45 }];
    const expected = ['ln-target', 'ln-other'];
    const submitted: LineRestructureRecoverySubmission = { kind: 'split', lineId: 'ln-target',
      geometry: { polygon, baseline }, splitY: 30 };
    const input = scope(); prepare(input, submitted, expected);
    const original = JSON.parse(JSON.stringify(submitted)) as LineRestructureRecoverySubmission;
    polygon[0].x = 999; baseline[0].y = 999; expected.push('ln-later');
    (submitted as { lineId: string }).lineId = 'ln-changed';
    const observed = store.inspect(input);
    expect(observed.records[0].submitted).toEqual(original);
    const mutable = observed.records[0] as unknown as {
      submitted: { geometry: { polygon: { x: number; y: number }[] } }; expectedLineIds: string[];
    };
    mutable.submitted.geometry.polygon[0].x = 777; mutable.expectedLineIds.push('ln-mutated');
    expect(store.inspect(input).records[0].submitted).toEqual(original);
    expect(store.inspect(input).records[0].expectedLineIds).toEqual(EXPECTED_IDS);
  });

  it('returns bounded refusals when storage reads throw', () => {
    const read = spyOn(storage, 'getItem').and.throwError('generated read fault');
    expect(store.prepare(scope(), SPLIT, EXPECTED_IDS, () => 'read-fault'))
      .toEqual({ ok: false, reason: 'storage-unavailable' });
    read.and.callThrough();
    const id = prepare();
    read.and.throwError('generated read fault');
    expect(store.inspect(scope())).toEqual({ status: 'unavailable', records: [] });
    expect(store.acknowledge(id, SPLIT_RESPONSE)).toEqual({ ok: false, reason: 'storage-unavailable' });
  });

  it('returns bounded refusals when storage writes throw without changing old bytes', () => {
    const write = spyOn(storage, 'setItem').and.throwError('generated quota fault');
    expect(store.prepare(scope(), SPLIT, EXPECTED_IDS, () => 'write-fault'))
      .toEqual({ ok: false, reason: 'storage-unavailable' });
    expect(storage.length).toBe(0);
    write.and.callThrough();
    const id = prepare(); const before = entry();
    write.and.throwError('generated quota fault');
    expect(store.acknowledge(id, SPLIT_RESPONSE)).toEqual({ ok: false, reason: 'storage-unavailable' });
    expect(storage.length).toBe(1); expect(entry()).toEqual(before);
  });

  it('returns bounded refusals when key enumeration or length reads throw', () => {
    prepare();
    spyOn(storage, 'key').and.throwError('generated key fault');
    expect(store.inspect(scope())).toEqual({ status: 'unavailable', records: [] });
    (storage.key as jasmine.Spy).and.callThrough();
    spyOnProperty(storage, 'length', 'get').and.throwError('generated length fault');
    expect(store.inspect(scope())).toEqual({ status: 'unavailable', records: [] });
    expect(store.prepare(scope(), MERGE, EXPECTED_IDS, () => 'length-fault').ok).toBeFalse();
  });

  it('refuses an unverifiable prepared write without deleting the bytes storage accepted', () => {
    spyOn(storage, 'setItem').and.callFake((key, value) => { storage.values.set(key, value + 'x'); });
    expect(store.prepare(scope(), SPLIT, EXPECTED_IDS, () => 'unverified'))
      .toEqual({ ok: false, reason: 'write-not-verified' });
    expect(storage.length).toBe(1);
    const raw = storage.getItem([...storage.values.keys()][0])!;
    expect(raw.endsWith('x')).toBeTrue();
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(storage.getItem([...storage.values.keys()][0])).toBe(raw);
  });

  it('refuses an unverifiable acknowledgement write without changing prepared bytes', () => {
    const id = prepare(); const before = entry();
    spyOn(storage, 'setItem').and.callFake((key, value) => { storage.values.set(key, value + 'x'); });
    expect(store.acknowledge(id, SPLIT_RESPONSE)).toEqual({ ok: false, reason: 'write-not-verified' });
    expect(storage.length).toBe(2); expect(entry()).toEqual(before);
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
  });

  it('returns write-not-verified when readback lies although storage retained exact bytes', () => {
    const real = storage.getItem.bind(storage); let lied = false;
    spyOn(storage, 'getItem').and.callFake(key => {
      const value = real(key);
      if (!lied && key.endsWith(':prepared') && value !== null) { lied = true; return 'generated-wrong-readback'; }
      return value;
    });
    expect(store.prepare(scope(), SPLIT, EXPECTED_IDS, () => 'readback'))
      .toEqual({ ok: false, reason: 'write-not-verified' });
    expect(storage.length).toBe(1);
    expect(store.inspect(scope()).status).toBe('ok');
  });

  it('returns write-not-verified when post-write inspection loses the exact operation', () => {
    const real = storage.key.bind(storage); let changed = false;
    spyOn(storage, 'key').and.callFake(index => {
      if (!changed && storage.length === 1) { changed = true; storage.values.clear(); }
      return real(index);
    });
    expect(store.prepare(scope(), SPLIT, EXPECTED_IDS, () => 'post-inspect'))
      .toEqual({ ok: false, reason: 'write-not-verified' });
    expect(storage.length).toBe(0);
  });

  it('rejects invalid storage lengths and missing keys before scanning values', () => {
    for (const length of [-1, 1.5, Number.NaN]) {
      const invalid: LineRestructureRecoveryStorage = { length, key: jasmine.createSpy('key'),
        getItem: jasmine.createSpy('get'), setItem: jasmine.createSpy('set') };
      expect(new LineRestructureRecoveryStore(invalid, ORIGIN).inspect(scope())).toEqual({ status: 'invalid', records: [] });
      expect(invalid.key).not.toHaveBeenCalled(); expect(invalid.getItem).not.toHaveBeenCalled();
    }
    const missing: LineRestructureRecoveryStorage = { length: 1, key: () => null,
      getItem: jasmine.createSpy('get'), setItem: jasmine.createSpy('set') };
    expect(new LineRestructureRecoveryStore(missing, ORIGIN).inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(missing.getItem).not.toHaveBeenCalled();
  });

  it('bounds untrusted storage scanning before reading matching values', () => {
    const huge: LineRestructureRecoveryStorage = { length: 2049, key: jasmine.createSpy('key'),
      getItem: jasmine.createSpy('get'), setItem: jasmine.createSpy('set') };
    const bounded = new LineRestructureRecoveryStore(huge, ORIGIN);
    expect(bounded.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(bounded.prepare(scope(), SPLIT, EXPECTED_IDS, () => 'bounded').ok).toBeFalse();
    expect(bounded.acknowledge('bounded', SPLIT_RESPONSE)).toEqual({ ok: false, reason: 'storage-budget' });
    expect(huge.key).not.toHaveBeenCalled(); expect(huge.getItem).not.toHaveBeenCalled(); expect(huge.setItem).not.toHaveBeenCalled();
  });

  it('allows 2048 unrelated keys without reading values but reserves no room for two preparation keys', () => {
    for (let index = 0; index < 2048; index++) storage.setItem(`unrelated-${index}`, 'untrusted');
    const read = spyOn(storage, 'getItem').and.callThrough();
    expect(store.inspect(scope())).toEqual({ status: 'ok', records: [] });
    expect(store.prepare(scope(), SPLIT, EXPECTED_IDS, () => 'key-capacity'))
      .toEqual({ ok: false, reason: 'storage-budget' });
    expect(read).not.toHaveBeenCalled();
    expect(storage.length).toBe(2048);
  });

  it('detects storage mutation during inspection without writing', () => {
    storage.setItem('unrelated-a', 'a'); storage.setItem('unrelated-b', 'b');
    const original = storage.key.bind(storage);
    spyOn(storage, 'key').and.callFake(index => index === 1 ? null : original(index));
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(storage.length).toBe(2);
  });

  it('refuses an acknowledgement if prepared bytes disappear immediately before append', () => {
    const id = prepare(); const preparedKey = entry().key; const original = storage.getItem.bind(storage);
    spyOn(storage, 'getItem').and.callFake(key => {
      const value = original(key);
      if (key.endsWith(':acknowledged') && value === null) storage.values.delete(preparedKey);
      return value;
    });
    expect(store.acknowledge(id, SPLIT_RESPONSE)).toEqual({ ok: false, reason: 'storage-changed' });
    expect(storage.length).toBe(0);
  });

  it('reserves two records and refuses preparation at 127 scoped records', () => {
    prepare(); fillPreparedRecords(127); const before = [...storage.values.entries()];
    expect(storage.length).toBe(127);
    expect(store.prepare(scope(), MERGE, EXPECTED_IDS, () => 'no-ack-slot'))
      .toEqual({ ok: false, reason: 'storage-budget' });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('allows preparation and acknowledgement at the exact scoped record capacity', () => {
    prepare(); fillPreparedRecords(126);
    expect(store.prepare(scope(), MERGE, EXPECTED_IDS, () => 'reserved-exact'))
      .toEqual({ ok: true, operationId: 'reserved-exact' });
    expect(storage.length).toBe(127);
    expect(store.acknowledge('reserved-exact', MERGE_RESPONSE)).toEqual({ ok: true, operationId: 'reserved-exact' });
    expect(storage.length).toBe(128);
    expect(store.inspect(scope()).records.find(record => record.operationId === 'reserved-exact')?.state).toBe('acknowledged');
  });

  it('enforces prospective global key capacity for both preparation and acknowledgement', () => {
    for (let index = 0; index < 2047; index++) storage.setItem(`unrelated-${index}`, 'generated');
    expect(store.prepare(scope(), SPLIT, EXPECTED_IDS, () => 'global-full'))
      .toEqual({ ok: false, reason: 'storage-budget' });
    expect(storage.length).toBe(2047);
    storage.values.delete('unrelated-2046');
    expect(store.prepare(scope(), SPLIT, EXPECTED_IDS, () => 'global-exact'))
      .toEqual({ ok: true, operationId: 'global-exact' });
    expect(storage.length).toBe(2047);
    expect(store.acknowledge('global-exact', SPLIT_RESPONSE)).toEqual({ ok: true, operationId: 'global-exact' });
    expect(storage.length).toBe(2048);
    expect(store.inspect(scope()).records[0].state).toBe('acknowledged');
  });

  it('enforces the prospective single acknowledgement key when prepared evidence already exists', () => {
    const id = prepare();
    for (let index = 0; index < 2047; index++) storage.setItem(`unrelated-${index}`, 'generated');
    expect(storage.length).toBe(2048);
    expect(store.acknowledge(id, SPLIT_RESPONSE)).toEqual({ ok: false, reason: 'storage-budget' });
    storage.values.delete('unrelated-2046');
    expect(store.acknowledge(id, SPLIT_RESPONSE)).toEqual({ ok: true, operationId: id });
    expect(storage.length).toBe(2048);
  });

  it('returns write-not-verified when concurrent writes overflow scoped capacity during prepare', () => {
    prepare(); fillPreparedRecords(126);
    spyOn(storage, 'setItem').and.callFake((key, raw) => {
      storage.values.set(key, raw);
      const prefix = key.slice(0, -'concurrent-prepare:prepared'.length);
      storage.values.set(prefix + 'concurrent-a:prepared', raw.replace('concurrent-prepare', 'concurrent-a'));
      storage.values.set(prefix + 'concurrent-b:prepared', raw.replace('concurrent-prepare', 'concurrent-b'));
    });
    expect(store.prepare(scope(), SPLIT, EXPECTED_IDS, () => 'concurrent-prepare'))
      .toEqual({ ok: false, reason: 'write-not-verified' });
    expect(storage.length).toBe(129);
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
  });

  it('returns write-not-verified when concurrent writes overflow scoped capacity during acknowledgement', () => {
    const id = prepare(); fillPreparedRecords(127); const template = entry();
    const prefix = keyPrefix(template.key, id, ':prepared');
    spyOn(storage, 'setItem').and.callFake((key, raw) => {
      storage.values.set(key, raw);
      storage.values.set(prefix + 'concurrent-overflow:prepared', template.raw.replace(id, 'concurrent-overflow'));
    });
    expect(store.acknowledge(id, SPLIT_RESPONSE)).toEqual({ ok: false, reason: 'write-not-verified' });
    expect(storage.length).toBe(129);
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
  });

  it('reserves exact maximum split acknowledgement bytes before admitting prepared evidence', () => {
    const input = scope(); prepare(input, SPLIT, largeExpectedIds(), 'large-1');
    const template = entry(); const prefix = keyPrefix(template.key, 'large-1', ':prepared');
    for (let index = 2; index <= 16; index++) {
      const id = `large-${index}`;
      storage.setItem(prefix + id + ':prepared', template.raw.replace('large-1', id));
    }
    const probeStorage = new MemoryStorage(); const probe = new LineRestructureRecoveryStore(probeStorage, ORIGIN);
    expect(probe.prepare(input, SPLIT, EXPECTED_IDS, () => 'aggregate-reserved').ok).toBeTrue();
    expect(probe.prepare(input, SPLIT, EXPECTED_IDS, () => 'padding').ok).toBeTrue();
    const probeRaw = (id: string) => probeStorage.getItem([...probeStorage.values.keys()]
      .find(key => key.endsWith(`:${id}:prepared`))!)!;
    const preparedRaw = probeRaw('aggregate-reserved'), paddingRaw = probeRaw('padding');
    const acknowledgementRaw = JSON.stringify({ version: 1, kind: 'line-restructure-acknowledged', operationId: 'aggregate-reserved',
      scope: input, response: { kind: 'split', topLineId: MAX_LINE_ID, bottomLineId: OTHER_MAX_LINE_ID } });
    const preparedBytes = new TextEncoder().encode(preparedRaw).length;
    const acknowledgementBytes = new TextEncoder().encode(acknowledgementRaw).length;
    const baseBytes = totalBytes(storage.values.values());
    const targetExistingBytes = 1024 * 1024 - preparedBytes - acknowledgementBytes + 1;
    const paddingBytes = targetExistingBytes - baseBytes;
    expect(paddingBytes).toBeGreaterThanOrEqual(paddingRaw.length);
    expect(paddingBytes).toBeLessThanOrEqual(64 * 1024);
    storage.setItem(prefix + 'padding:prepared', paddingRaw + ' '.repeat(paddingBytes - paddingRaw.length));
    const existingBytes = totalBytes(storage.values.values());
    expect(existingBytes + preparedBytes).toBeLessThanOrEqual(1024 * 1024);
    expect(existingBytes + preparedBytes + acknowledgementBytes).toBeGreaterThan(1024 * 1024);
    expect(store.inspect(input).status).toBe('ok');
    const before = [...storage.values.entries()];
    expect(store.prepare(input, SPLIT, EXPECTED_IDS, () => 'aggregate-reserved'))
      .toEqual({ ok: false, reason: 'storage-budget' });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('reserves the exact first-line merge acknowledgement bytes before admitting prepared evidence', () => {
    const input = scope(); const submitted: LineRestructureRecoverySubmission = { ...MERGE, firstLineId: MAX_LINE_ID,
      secondLineId: OTHER_MAX_LINE_ID };
    const expected = [MAX_LINE_ID, OTHER_MAX_LINE_ID];
    prepare(input, submitted, largeExpectedIds().slice(0, 4094).concat(MAX_LINE_ID, OTHER_MAX_LINE_ID), 'large-1');
    const template = entry(); const prefix = keyPrefix(template.key, 'large-1', ':prepared');
    for (let index = 2; index <= 16; index++) {
      const id = `large-${index}`;
      storage.setItem(prefix + id + ':prepared', template.raw.replace('large-1', id));
    }
    const probeStorage = new MemoryStorage(); const probe = new LineRestructureRecoveryStore(probeStorage, ORIGIN);
    expect(probe.prepare(input, submitted, expected, () => 'aggregate-merge').ok).toBeTrue();
    expect(probe.prepare(input, submitted, expected, () => 'padding').ok).toBeTrue();
    const probeRaw = (id: string) => probeStorage.getItem([...probeStorage.values.keys()]
      .find(key => key.endsWith(`:${id}:prepared`))!)!;
    const preparedRaw = probeRaw('aggregate-merge'), paddingRaw = probeRaw('padding');
    const acknowledgementRaw = JSON.stringify({ version: 1, kind: 'line-restructure-acknowledged', operationId: 'aggregate-merge',
      scope: input, response: { kind: 'merge', lineId: MAX_LINE_ID } });
    const preparedBytes = new TextEncoder().encode(preparedRaw).length;
    const acknowledgementBytes = new TextEncoder().encode(acknowledgementRaw).length;
    const targetExistingBytes = 1024 * 1024 - preparedBytes - acknowledgementBytes + 1;
    const paddingBytes = targetExistingBytes - totalBytes(storage.values.values());
    expect(paddingBytes).toBeGreaterThanOrEqual(paddingRaw.length);
    expect(paddingBytes).toBeLessThanOrEqual(64 * 1024);
    storage.setItem(prefix + 'padding:prepared', paddingRaw + ' '.repeat(paddingBytes - paddingRaw.length));
    expect(totalBytes(storage.values.values()) + preparedBytes + acknowledgementBytes).toBeGreaterThan(1024 * 1024);
    expect(store.inspect(input).status).toBe('ok');
    expect(store.prepare(input, submitted, expected, () => 'aggregate-merge'))
      .toEqual({ ok: false, reason: 'storage-budget' });
  });

  it('refuses new prepared evidence at 128 scoped records without deleting old bytes', () => {
    prepare(); fillPreparedRecords(128); const before = [...storage.values.entries()];
    expect(store.inspect(scope()).status).toBe('ok');
    expect(store.prepare(scope(), SPLIT, EXPECTED_IDS, () => 'overflow'))
      .toEqual({ ok: false, reason: 'storage-budget' });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('rejects inspection of a 129th scoped record', () => {
    prepare(); fillPreparedRecords(129); const before = [...storage.values.entries()];
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('refuses acknowledgements at the scoped record capacity', () => {
    const id = prepare(); fillPreparedRecords(128); const before = [...storage.values.entries()];
    expect(store.acknowledge(id, SPLIT_RESPONSE)).toEqual({ ok: false, reason: 'storage-budget' });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('refuses scope aggregate usage above 1 MiB and preserves all bytes', () => {
    prepare(scope(), SPLIT, largeExpectedIds()); fillPreparedRecords(17);
    const before = [...storage.values.entries()];
    expect(totalBytes(before.map(([, raw]) => raw))).toBeGreaterThan(1024 * 1024);
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(store.prepare(scope(), MERGE, EXPECTED_IDS, () => 'aggregate-overflow'))
      .toEqual({ ok: false, reason: 'storage-budget' });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('sorts exact-scope observations by operation ID', () => {
    prepare(scope(), SPLIT, EXPECTED_IDS, 'operation-z');
    prepare(scope(), MERGE, EXPECTED_IDS, 'operation-a');
    prepare(scope(), SPLIT, EXPECTED_IDS, 'operation-m');
    expect(store.inspect(scope()).records.map(record => record.operationId))
      .toEqual(['operation-a', 'operation-m', 'operation-z']);
  });

  it('returns bounded results when storage is unavailable', () => {
    const unavailable = new LineRestructureRecoveryStore(null, ORIGIN);
    expect(unavailable.prepare(scope(), SPLIT, EXPECTED_IDS, () => 'unavailable'))
      .toEqual({ ok: false, reason: 'storage-unavailable' });
    expect(unavailable.acknowledge('unavailable', SPLIT_RESPONSE))
      .toEqual({ ok: false, reason: 'storage-unavailable' });
    expect(unavailable.inspect(scope())).toEqual({ status: 'invalid', records: [] });
  });
});
