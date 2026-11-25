import { LineCreationRecoveryStore } from './line-creation-recovery';
import type {
  LineCreationRecoveryExpected,
  LineCreationRecoveryGeometry,
  LineCreationRecoveryResponse,
  LineCreationRecoveryScope,
  LineCreationRecoveryStorage,
} from './line-creation-recovery';
import type { CaptureDisplayDescriptor } from './api-client';
import type { WorkspaceOwner } from './workspace-access-types';

class MemoryStorage implements LineCreationRecoveryStorage {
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
const SUBMITTED = { polygon: [{ x: 110, y: 10 }, { x: 210, y: 10 }, { x: 210, y: 50 }], baseline: [{ x: 110, y: 45 }, { x: 210, y: 45 }] } as const;
const EXPECTED_GEOMETRY = { polygon: [{ x: 100, y: 10 }, { x: 200, y: 10 }, { x: 200, y: 50 }], baseline: [{ x: 100, y: 45 }, { x: 200, y: 45 }] } as const;
const EXPECTED_IDS = { lineIds: ['ln-existing', 'ln-other'], regionIds: ['reg-existing', 'reg-a'] } as const;
const RESPONSE = { lineId: 'ln-new', regionId: 'reg-a', frameRef: 'frame-a', polygon: SUBMITTED.polygon, baseline: SUBMITTED.baseline } as const;

describe('LineCreationRecoveryStore', () => {
  let storage: MemoryStorage, store: LineCreationRecoveryStore, sequence: number;

  beforeEach(() => { storage = new MemoryStorage(); sequence = 0; store = new LineCreationRecoveryStore(storage, ORIGIN); });

  function scope(regionId: string | null = 'reg-a'): LineCreationRecoveryScope {
    return store.scope(OWNER, DISPLAY, regionId)!;
  }

  function prepare(input: LineCreationRecoveryScope = scope(), submitted: LineCreationRecoveryGeometry = SUBMITTED,
    anticipated: LineCreationRecoveryExpected = EXPECTED_IDS, generatedId?: string): string {
    const result = store.prepare(input, submitted, anticipated, () => generatedId ?? `operation-${++sequence}`);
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

  it('round-trips exact pre-dispatch scope, arrays and coordinates without replay authority', () => {
    const input = scope(); const id = prepare(input); const observed = store.inspect(input);
    expect(storage.length).toBe(1);
    expect(entry().value).toEqual({ version: 1, kind: 'line-creation-prepared', operationId: id,
      scope: input, submitted: SUBMITTED, expected: EXPECTED_IDS });
    expect(observed).toEqual({ status: 'ok', records: [{ operationId: id, state: 'prepared', scope: input,
      submitted: SUBMITTED, expected: EXPECTED_IDS }] });
    expect(Object.keys(input)).not.toContain('lineId');
    expect(Object.keys(observed.records[0]).sort()).not.toContain('replay');
  });

  it('appends and verifies a separate acknowledgement for an explicit original region', () => {
    const id = prepare(); const prepared = entry();
    expect(store.acknowledge(id, RESPONSE)).toEqual({ ok: true, operationId: id });
    expect(storage.length).toBe(2);
    expect(entry()).toEqual(prepared);
    expect(entry(':acknowledged').value).toEqual({ version: 1, kind: 'line-creation-acknowledged', operationId: id,
      scope: scope(), response: RESPONSE });
    const observed = store.inspect(scope());
    expect(observed.status).toBe('ok');
    expect(observed.records[0].state).toBe('acknowledged');
    expect(observed.records[0].scope.regionId).toBe('reg-a');
    expect(observed.records[0].response?.regionId).toBe('reg-a');
  });

  it('accepts and preserves a server-generated region when the original association was null', () => {
    const input = scope(null); const id = prepare(input);
    const generated: LineCreationRecoveryResponse = { ...RESPONSE, regionId: 'reg-generated' };
    expect(store.acknowledge(id, generated)).toEqual({ ok: true, operationId: id });
    const observed = store.inspect(input);
    expect(observed.status).toBe('ok');
    expect(observed.records[0].scope.regionId).toBeNull();
    expect(observed.records[0].response).toEqual(generated);
    expect(observed.records[0].expected).toEqual(EXPECTED_IDS);
  });

  it('accepts a null response region only when the original association was null', () => {
    const id = prepare(scope(null));
    expect(store.acknowledge(id, { ...RESPONSE, regionId: null })).toEqual({ ok: true, operationId: id });
    expect(store.inspect(scope(null)).records[0].response?.regionId).toBeNull();
  });

  it('rejects an existing line ID or a generated region already present in expected IDs', () => {
    const id = prepare(scope(null));
    for (const invalid of [
      { ...RESPONSE, lineId: 'ln-existing', regionId: 'reg-generated' },
      { ...RESPONSE, regionId: 'reg-existing' },
      { ...RESPONSE, regionId: 'reg-a' },
    ]) {
      expect(store.acknowledge(id, invalid)).toEqual({ ok: false, reason: 'acknowledgement-mismatch' });
      expect(storage.length).toBe(1);
    }
  });

  it('rejects wrong frame, original region, polygon and baseline evidence', () => {
    const id = prepare();
    const invalid: readonly LineCreationRecoveryResponse[] = [
      { ...RESPONSE, frameRef: 'frame-b' },
      { ...RESPONSE, regionId: null },
      { ...RESPONSE, regionId: 'reg-other' },
      { ...RESPONSE, polygon: EXPECTED_GEOMETRY.polygon },
      { ...RESPONSE, baseline: EXPECTED_GEOMETRY.baseline },
      { ...RESPONSE, polygon: [...RESPONSE.polygon].reverse() },
      { ...RESPONSE, polygon: [{ x: 111, y: 10 }, ...RESPONSE.polygon.slice(1)] },
    ];
    for (const value of invalid) {
      expect(store.acknowledge(id, value)).toEqual({ ok: false, reason: 'acknowledgement-mismatch' });
      expect(storage.length).toBe(1);
    }
  });

  it('refuses a second acknowledgement without changing either exact record', () => {
    const id = prepare(); store.acknowledge(id, RESPONSE); const before = [...storage.values.entries()];
    expect(store.acknowledge(id, RESPONSE)).toEqual({ ok: false, reason: 'acknowledgement-exists' });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('refuses acknowledgement when no prepared operation exists', () => {
    expect(store.acknowledge('operation-missing', RESPONSE)).toEqual({ ok: false, reason: 'prepared-missing' });
    expect(storage.length).toBe(0);
  });

  it('rejects a stored acknowledgement whose exact prepared record is missing', () => {
    const id = prepare(); store.acknowledge(id, RESPONSE);
    const acknowledged = entry(':acknowledged');
    storage.values.delete(entry().key);
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(storage.length).toBe(1);
    expect(entry(':acknowledged')).toEqual(acknowledged);
  });

  it('isolates owner, origin, frame, target, checksums, dimensions, derivative and original region', () => {
    prepare(); const input = scope();
    const variants: LineCreationRecoveryScope[] = [
      store.scope({ ...OWNER, accountId: 'account-b' }, DISPLAY, 'reg-a')!,
      store.scope({ ...OWNER, workspaceNamespace: '22222222-2222-4222-8222-222222222222' }, DISPLAY, 'reg-a')!,
      store.scope(OWNER, { ...DISPLAY, projectId: 'project-b' }, 'reg-a')!,
      store.scope(OWNER, { ...DISPLAY, surfaceId: 'surface-b' }, 'reg-a')!,
      store.scope(OWNER, { ...DISPLAY, captureId: 'capture-b' }, 'reg-a')!,
      store.scope(OWNER, { ...DISPLAY, sourceFrameRef: 'frame-b' }, 'reg-a')!,
      store.scope(OWNER, { ...DISPLAY, sourceWidth: 101 }, 'reg-a')!,
      store.scope(OWNER, { ...DISPLAY, sourceHeight: 81 }, 'reg-a')!,
      store.scope(OWNER, { ...DISPLAY, recordedSourceChecksum: { algorithm: 'sha256', digest: 'd'.repeat(64) } }, 'reg-a')!,
      store.scope(OWNER, { ...DISPLAY, observedSourceChecksum: { algorithm: 'sha256', digest: 'e'.repeat(64) } }, 'reg-a')!,
      store.scope(OWNER, { ...DISPLAY, derivativeId: 'derivative-b' }, 'reg-a')!,
      store.scope(OWNER, { ...DISPLAY, displayChecksum: { algorithm: 'sha256', digest: 'f'.repeat(64) } }, 'reg-a')!,
      { ...input, regionId: 'reg-b' }, { ...input, regionId: null },
    ];
    for (const variant of variants) expect(store.inspect(variant)).toEqual({ status: 'ok', records: [] });
    expect(new LineCreationRecoveryStore(storage, 'https://other.invalid').inspect(input))
      .toEqual({ status: 'invalid', records: [] });
  });

  it('does not bind the future line ID or expected target arrays into the scope', () => {
    const input = scope();
    const first = prepare(input, SUBMITTED, { lineIds: ['ln-existing-a'], regionIds: [] }, 'operation-a');
    const second = prepare(input, SUBMITTED, { lineIds: ['ln-existing-b'], regionIds: ['reg-b'] }, 'operation-b');
    const observed = store.inspect(input);
    expect(observed.status).toBe('ok');
    expect(observed.records.map(record => record.operationId)).toEqual(['operation-a', 'operation-b']);
    expect(observed.records[0].expected).toEqual({ lineIds: ['ln-existing-a'], regionIds: [] });
    expect(observed.records[1].expected).toEqual({ lineIds: ['ln-existing-b'], regionIds: ['reg-b'] });
    expect(store.acknowledge(first, { ...RESPONSE, lineId: 'ln-created-a' }).ok).toBeTrue();
    expect(store.inspect(input).records.map(record => record.state)).toEqual(['acknowledged', 'prepared']);
    expect(second).toBe('operation-b');
  });

  it('rejects invalid scope construction and scopes that contain a future line ID', () => {
    expect(store.scope(null, DISPLAY, 'reg-a')).toBeNull();
    expect(store.scope(OWNER, { ...DISPLAY, sourceFrameRef: 'bad frame' }, 'reg-a')).toBeNull();
    expect(store.scope(OWNER, { ...DISPLAY, sourceWidth: 0 }, 'reg-a')).toBeNull();
    expect(store.scope(OWNER, { ...DISPLAY, observedSourceChecksum: { algorithm: 'md5', digest: 'x' } } as unknown as CaptureDisplayDescriptor, 'reg-a')).toBeNull();
    expect(store.scope(OWNER, DISPLAY, 'bad region')).toBeNull();
    expect(store.scope({ ...OWNER, accountId: 'x'.repeat(257) }, DISPLAY, 'reg-a')).toBeNull();
    for (const invalid of [
      { ...scope(), origin: 'https://other.invalid' },
      { ...scope(), area: 'sessionStorage' },
      { ...scope(), lineId: 'ln-future' },
    ]) expect(store.prepare(invalid as LineCreationRecoveryScope, SUBMITTED, EXPECTED_IDS, () => 'invalid').ok).toBeFalse();
    expect(storage.length).toBe(0);
  });

  it('rejects invalid operation IDs and operation-ID generator faults before writing', () => {
    for (const value of ['', 'bad id', 'bad:id', 'bad\nid', 'é', 'x'.repeat(129)])
      expect(store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => value)).toEqual({ ok: false, reason: 'operation-id-unavailable' });
    expect(store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => { throw Error('generated fault'); }))
      .toEqual({ ok: false, reason: 'operation-id-unavailable' });
    expect(storage.length).toBe(0);
  });

  it('rejects duplicate operation IDs in one scope and across scopes without overwriting bytes', () => {
    const id = prepare(); const before = [...storage.values.entries()];
    expect(store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => id)).toEqual({ ok: false, reason: 'operation-id-collision' });
    expect(store.prepare(scope('reg-b'), SUBMITTED, EXPECTED_IDS, () => id)).toEqual({ ok: false, reason: 'operation-id-collision' });
    expect([...storage.values.entries()]).toEqual(before);
    const temporary = prepare(scope('reg-b'), SUBMITTED, EXPECTED_IDS, 'temporary-operation');
    const temporaryKey = [...storage.values.keys()].find(key => key.endsWith(':temporary-operation:prepared'))!;
    const prefix = keyPrefix(temporaryKey, temporary, ':prepared');
    storage.setItem(prefix + id + ':prepared', JSON.stringify({ ...entry().value, scope: scope('reg-b') }));
    expect(store.acknowledge(id, RESPONSE)).toEqual({ ok: false, reason: 'operation-ambiguous' });
    expect(store.inspect(scope()).status).toBe('ok');
    expect(store.inspect(scope('reg-b')).status).toBe('ok');
  });

  it('rejects malformed prepared evidence without exposing payload or changing bytes', () => {
    prepare(); const original = entry(); const value = original.value;
    const submitted = value['submitted'] as LineCreationRecoveryGeometry;
    const originalScope = value['scope'] as LineCreationRecoveryScope;
    const variants = [
      '{not-json', 'x'.repeat(65537),
      JSON.stringify({ ...value, version: 2 }),
      JSON.stringify({ ...value, kind: 'line-creation-unknown' }),
      JSON.stringify({ ...value, operationId: 'bad id' }),
      JSON.stringify({ ...value, credential: 'generated-secret' }),
      JSON.stringify({ ...value, scope: { ...originalScope, frameRef: 'bad frame' } }),
      JSON.stringify({ ...value, scope: { ...originalScope, lineId: 'ln-future' } }),
      JSON.stringify({ ...value, submitted: { polygon: [{ x: 1, y: 2, z: 3 }], baseline: [] } }),
      JSON.stringify({ ...value, submitted: { polygon: [{ x: '1', y: 2 }], baseline: [] } }),
      JSON.stringify({ ...value, submitted: { polygon: submitted.polygon, baseline: 'bad' } }),
      JSON.stringify({ ...value, expected: { lineIds: 'ln-existing', regionIds: [] } }),
      JSON.stringify({ ...value, expected: { lineIds: ['ln-existing', 'ln-existing'], regionIds: [] } }),
      JSON.stringify({ ...value, expected: { lineIds: ['bad id'], regionIds: [] } }),
      JSON.stringify({ ...value, expected: { lineIds: [], regionIds: [null] } }),
      original.raw.replace('"x":110', '"x":-0'),
      original.raw.replace('"x":110', '"x":1e400'),
    ];
    for (const raw of variants) {
      storage.setItem(original.key, raw);
      expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
      expect(storage.getItem(original.key)).toBe(raw);
    }
    expect(original.raw).not.toContain('generated-secret');
    storage.setItem(original.key, original.raw);
    expect(store.inspect(scope()).status).toBe('ok');
  });

  it('preserves exact valid stored bytes, including noncanonical JSON whitespace', () => {
    prepare(); const original = entry(); const spaced = ' \n' + original.raw + '\n\t ';
    storage.setItem(original.key, spaced);
    expect(store.inspect(scope()).status).toBe('ok');
    expect(storage.getItem(original.key)).toBe(spaced);
    expect([...storage.values.entries()]).toEqual([[original.key, spaced]]);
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
    const other = scope('reg-b'); const temporary = prepare(other, SUBMITTED, EXPECTED_IDS, 'temporary-operation');
    const temporaryKey = [...storage.values.keys()].find(key => key.endsWith(':temporary-operation:prepared'))!;
    storage.setItem(keyPrefix(temporaryKey, temporary, ':prepared') + id + ':prepared', original.raw);
    expect(store.inspect(other)).toEqual({ status: 'invalid', records: [] });
    expect(store.inspect(scope()).status).toBe('ok');
  });

  it('rejects malformed or semantically wrong acknowledgement evidence without changing bytes', () => {
    const id = prepare(); store.acknowledge(id, RESPONSE); const original = entry(':acknowledged'); const value = original.value;
    const originalResponse = value['response'] as LineCreationRecoveryResponse;
    const originalScope = value['scope'] as LineCreationRecoveryScope;
    const variants = [
      JSON.stringify({ ...value, operationId: 'operation-other' }),
      JSON.stringify({ ...value, scope: { ...originalScope, frameRef: 'frame-b' } }),
      JSON.stringify({ ...value, response: { ...originalResponse, frameRef: 'frame-b' } }),
      JSON.stringify({ ...value, response: { ...originalResponse, lineId: 'ln-existing' } }),
      JSON.stringify({ ...value, response: { ...originalResponse, regionId: null } }),
      JSON.stringify({ ...value, response: { ...originalResponse, regionId: 'reg-other' } }),
      JSON.stringify({ ...value, response: { ...originalResponse, polygon: EXPECTED_GEOMETRY.polygon } }),
      JSON.stringify({ ...value, response: { ...originalResponse, baseline: EXPECTED_GEOMETRY.baseline } }),
      JSON.stringify({ ...value, response: { ...originalResponse, credential: 'generated-secret' } }),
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

  it('rejects stored generated-region evidence that names an already expected region', () => {
    const input = scope(null); const id = prepare(input); const prepared = entry();
    const prefix = keyPrefix(prepared.key, id, ':prepared');
    const raw = JSON.stringify({ version: 1, kind: 'line-creation-acknowledged', operationId: id, scope: input,
      response: { ...RESPONSE, regionId: 'reg-existing' } });
    storage.setItem(prefix + id + ':acknowledged', raw);
    expect(store.inspect(input)).toEqual({ status: 'invalid', records: [] });
    expect(storage.getItem(prefix + id + ':acknowledged')).toBe(raw);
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
      { polygon: Array.from({ length: 1025 }, () => ({ x: 1, y: 2 })), baseline: [] },
    ];
    for (const value of invalid)
      expect(store.prepare(scope(), value as LineCreationRecoveryGeometry, EXPECTED_IDS, () => 'invalid').ok).toBeFalse();
    expect(storage.length).toBe(0);
  });

  it('accepts the inclusive 1024-point geometry bound', () => {
    const submitted = { polygon: Array.from({ length: 1024 }, (_, index) => ({ x: index, y: index + 1 })), baseline: [] };
    const id = prepare(scope(), submitted);
    expect(store.inspect(scope()).records[0].submitted).toEqual(submitted);
    expect(id).toBe('operation-1');
  });

  it('rejects invalid, duplicate, sparse, overlong and oversized expected ID arrays', () => {
    const sparse = new Array<string>(1);
    const invalid: unknown[] = [
      { lineIds: 'ln-existing', regionIds: [] },
      { lineIds: [''], regionIds: [] },
      { lineIds: ['bad id'], regionIds: [] },
      { lineIds: ['bad\tid'], regionIds: [] },
      { lineIds: ['bad\u00a0id'], regionIds: [] },
      { lineIds: ['bad\u0000id'], regionIds: [] },
      { lineIds: ['x'.repeat(513)], regionIds: [] },
      { lineIds: ['ln-existing', 'ln-existing'], regionIds: [] },
      { lineIds: sparse, regionIds: [] },
      { lineIds: Array.from({ length: 4097 }, (_, index) => `ln-${index}`), regionIds: [] },
      { lineIds: [], regionIds: ['bad region'] },
      { lineIds: [], regionIds: ['reg-a', 'reg-a'] },
    ];
    for (const value of invalid)
      expect(store.prepare(scope(), SUBMITTED, value as LineCreationRecoveryExpected, () => 'invalid').ok).toBeFalse();
    expect(storage.length).toBe(0);
  });

  it('accepts the inclusive 4096-ID array bound when the byte bound allows it', () => {
    const lineIds = Array.from({ length: 4096 }, (_, index) => `ln-${index.toString(36)}`);
    const anticipated = { lineIds, regionIds: [] };
    const id = prepare(scope(), SUBMITTED, anticipated);
    expect(store.inspect(scope()).records[0].expected).toEqual(anticipated);
    expect(id).toBe('operation-1');
  });

  it('refuses oversized canonical records, including UTF-8 byte overflow', () => {
    const ascii = Array.from({ length: 300 }, (_, index) => `${index}`.padStart(3, '0') + 'x'.repeat(509));
    expect(store.prepare(scope(), SUBMITTED, { lineIds: ascii, regionIds: [] }, () => 'ascii-oversized'))
      .toEqual({ ok: false, reason: 'record-too-large' });
    const unicode = Array.from({ length: 4096 }, (_, index) => 'é'.repeat(6) + index.toString(36));
    expect(store.prepare(scope(), SUBMITTED, { lineIds: unicode, regionIds: [] }, () => 'unicode-oversized'))
      .toEqual({ ok: false, reason: 'record-too-large' });
    expect(storage.length).toBe(0);
  });

  it('rejects malformed acknowledgement arguments without writing', () => {
    const id = prepare();
    const invalid: unknown[] = [null, {}, { ...RESPONSE, regionId: undefined }, { ...RESPONSE, lineId: 'bad id' },
      { ...RESPONSE, lineId: 'ln-"quoted"' }, { ...RESPONSE, lineId: 'ln-é' },
      { ...RESPONSE, lineId: `ln-${'x'.repeat(64)}` }, { ...RESPONSE, regionId: 'reg-"quoted"' },
      { ...RESPONSE, frameRef: 'bad frame' }, { ...RESPONSE, polygon: [{ x: -0, y: 1 }] },
      { ...RESPONSE, credential: 'generated-secret' }];
    for (const value of invalid)
      expect(store.acknowledge(id, value as LineCreationRecoveryResponse)).toEqual({ ok: false, reason: 'acknowledgement-invalid' });
    expect(storage.length).toBe(1);
  });

  it('returns bounded refusals when storage reads throw', () => {
    const read = spyOn(storage, 'getItem').and.throwError('generated read fault');
    expect(store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => 'read-fault'))
      .toEqual({ ok: false, reason: 'storage-unavailable' });
    read.and.callThrough();
    const id = prepare();
    read.and.throwError('generated read fault');
    expect(store.inspect(scope())).toEqual({ status: 'unavailable', records: [] });
    expect(store.acknowledge(id, RESPONSE)).toEqual({ ok: false, reason: 'storage-unavailable' });
  });

  it('returns bounded refusals when storage writes throw without changing old bytes', () => {
    const write = spyOn(storage, 'setItem').and.throwError('generated quota fault');
    expect(store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => 'write-fault'))
      .toEqual({ ok: false, reason: 'storage-unavailable' });
    expect(storage.length).toBe(0);
    write.and.callThrough();
    const id = prepare(); const before = entry();
    write.and.throwError('generated quota fault');
    expect(store.acknowledge(id, RESPONSE)).toEqual({ ok: false, reason: 'storage-unavailable' });
    expect(storage.length).toBe(1); expect(entry()).toEqual(before);
  });

  it('returns bounded refusals when key enumeration or length reads throw', () => {
    prepare();
    spyOn(storage, 'key').and.throwError('generated key fault');
    expect(store.inspect(scope())).toEqual({ status: 'unavailable', records: [] });
    (storage.key as jasmine.Spy).and.callThrough();
    spyOnProperty(storage, 'length', 'get').and.throwError('generated length fault');
    expect(store.inspect(scope())).toEqual({ status: 'unavailable', records: [] });
    expect(store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => 'length-fault').ok).toBeFalse();
  });

  it('refuses an unverifiable prepared write without deleting the bytes storage accepted', () => {
    spyOn(storage, 'setItem').and.callFake((key, value) => { storage.values.set(key, value + 'x'); });
    expect(store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => 'unverified'))
      .toEqual({ ok: false, reason: 'write-not-verified' });
    expect(storage.length).toBe(1);
    const raw = storage.getItem([...storage.values.keys()][0])!;
    expect(raw.endsWith('x')).toBeTrue();
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(storage.getItem([...storage.values.keys()][0])).toBe(raw);
  });

  it('refuses an unverifiable acknowledgement write without changing the prepared bytes', () => {
    const id = prepare(); const before = entry();
    spyOn(storage, 'setItem').and.callFake((key, value) => { storage.values.set(key, value + 'x'); });
    expect(store.acknowledge(id, RESPONSE)).toEqual({ ok: false, reason: 'write-not-verified' });
    expect(storage.length).toBe(2); expect(entry()).toEqual(before);
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
  });

  it('rejects invalid storage lengths and missing keys before scanning values', () => {
    for (const length of [-1, 1.5, Number.NaN]) {
      const invalid: LineCreationRecoveryStorage = { length, key: jasmine.createSpy('key'),
        getItem: jasmine.createSpy('get'), setItem: jasmine.createSpy('set') };
      expect(new LineCreationRecoveryStore(invalid, ORIGIN).inspect(scope())).toEqual({ status: 'invalid', records: [] });
      expect(invalid.key).not.toHaveBeenCalled(); expect(invalid.getItem).not.toHaveBeenCalled();
    }
    const missing: LineCreationRecoveryStorage = { length: 1, key: () => null,
      getItem: jasmine.createSpy('get'), setItem: jasmine.createSpy('set') };
    expect(new LineCreationRecoveryStore(missing, ORIGIN).inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(missing.getItem).not.toHaveBeenCalled();
  });

  it('bounds untrusted storage scanning before reading matching values', () => {
    const huge: LineCreationRecoveryStorage = { length: 2049, key: jasmine.createSpy('key'),
      getItem: jasmine.createSpy('get'), setItem: jasmine.createSpy('set') };
    const bounded = new LineCreationRecoveryStore(huge, ORIGIN);
    expect(bounded.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(bounded.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => 'bounded').ok).toBeFalse();
    expect(bounded.acknowledge('bounded', RESPONSE)).toEqual({ ok: false, reason: 'storage-budget' });
    expect(huge.key).not.toHaveBeenCalled(); expect(huge.getItem).not.toHaveBeenCalled(); expect(huge.setItem).not.toHaveBeenCalled();
  });

  it('allows 2048 unrelated keys without reading their values but reserves no room for another key', () => {
    for (let index = 0; index < 2048; index++) storage.setItem(`unrelated-${index}`, 'untrusted');
    spyOn(storage, 'getItem').and.callThrough();
    expect(store.inspect(scope())).toEqual({ status: 'ok', records: [] });
    expect(store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => 'key-capacity'))
      .toEqual({ ok: false, reason: 'storage-budget' });
    expect(storage.getItem).not.toHaveBeenCalled();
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
    expect(store.acknowledge(id, RESPONSE)).toEqual({ ok: false, reason: 'storage-changed' });
    expect(storage.length).toBe(0);
  });

  it('reserves acknowledgement capacity and refuses preparation at 127 scoped records', () => {
    prepare(); fillPreparedRecords(127); const before = [...storage.values.entries()];
    expect(storage.length).toBe(127);
    expect(store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => 'no-ack-slot'))
      .toEqual({ ok: false, reason: 'storage-budget' });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('allows preparation and acknowledgement at the exact scoped record capacity', () => {
    prepare(); fillPreparedRecords(126);
    const result = store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => 'reserved-exact');
    expect(result).toEqual({ ok: true, operationId: 'reserved-exact' });
    expect(storage.length).toBe(127);
    expect(store.acknowledge('reserved-exact', RESPONSE)).toEqual({ ok: true, operationId: 'reserved-exact' });
    expect(storage.length).toBe(128);
    expect(store.inspect(scope()).records.find(record => record.operationId === 'reserved-exact')?.state).toBe('acknowledged');
  });

  it('enforces prospective global key capacity for both preparation and acknowledgement', () => {
    for (let index = 0; index < 2047; index++) storage.setItem(`unrelated-${index}`, 'generated');
    expect(store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => 'global-full'))
      .toEqual({ ok: false, reason: 'storage-budget' });
    expect(storage.length).toBe(2047);
    storage.values.delete('unrelated-2046');
    const result = store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => 'global-exact');
    expect(result).toEqual({ ok: true, operationId: 'global-exact' });
    expect(storage.length).toBe(2047);
    expect(store.acknowledge('global-exact', RESPONSE)).toEqual({ ok: true, operationId: 'global-exact' });
    expect(storage.length).toBe(2048);
    expect(store.inspect(scope()).records[0].state).toBe('acknowledged');
  });

  it('returns write-not-verified when concurrent writes overflow scoped capacity during prepare', () => {
    prepare(); fillPreparedRecords(126);
    spyOn(storage, 'setItem').and.callFake((key, raw) => {
      storage.values.set(key, raw);
      const prefix = key.slice(0, -'concurrent-prepare:prepared'.length);
      storage.values.set(prefix + 'concurrent-a:prepared', raw.replace('concurrent-prepare', 'concurrent-a'));
      storage.values.set(prefix + 'concurrent-b:prepared', raw.replace('concurrent-prepare', 'concurrent-b'));
    });
    expect(store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => 'concurrent-prepare'))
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
    expect(store.acknowledge(id, RESPONSE)).toEqual({ ok: false, reason: 'write-not-verified' });
    expect(storage.length).toBe(129);
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
  });

  it('reserves exact anticipated acknowledgement bytes for a generated region', () => {
    const input = scope(null);
    const largeIds = Array.from({ length: 4096 }, (_, index) => `line-${index.toString(36).padStart(4, '0')}-xx`);
    prepare(input, SUBMITTED, { lineIds: largeIds, regionIds: [] }, 'large-1');
    const template = entry(); const prefix = keyPrefix(template.key, 'large-1', ':prepared');
    for (let index = 2; index <= 16; index++) {
      const id = `large-${index}`;
      storage.setItem(prefix + id + ':prepared', template.raw.replace('large-1', id));
    }
    const probeStorage = new MemoryStorage(); const probe = new LineCreationRecoveryStore(probeStorage, ORIGIN);
    expect(probe.prepare(input, SUBMITTED, EXPECTED_IDS, () => 'aggregate-reserved').ok).toBeTrue();
    expect(probe.prepare(input, SUBMITTED, EXPECTED_IDS, () => 'padding').ok).toBeTrue();
    const probeRaw = (id: string) => probeStorage.getItem([...probeStorage.values.keys()]
      .find(key => key.endsWith(`:${id}:prepared`))!)!;
    const preparedRaw = probeRaw('aggregate-reserved'), paddingRaw = probeRaw('padding');
    const acknowledgementRaw = JSON.stringify({ version: 1, kind: 'line-creation-acknowledged', operationId: 'aggregate-reserved',
      scope: input, response: { lineId: 'generated-reserved-line', regionId: 'generated-reserved-region', frameRef: 'frame-a',
        polygon: SUBMITTED.polygon, baseline: SUBMITTED.baseline } });
    const preparedBytes = new TextEncoder().encode(preparedRaw).length;
    const acknowledgementBytes = new TextEncoder().encode(acknowledgementRaw).length;
    const baseBytes = [...storage.values.values()].reduce((total, raw) => total + new TextEncoder().encode(raw).length, 0);
    const targetExistingBytes = 1024 * 1024 - preparedBytes - acknowledgementBytes + 1;
    const paddingBytes = targetExistingBytes - baseBytes;
    expect(paddingBytes).toBeGreaterThanOrEqual(paddingRaw.length);
    expect(paddingBytes).toBeLessThanOrEqual(64 * 1024);
    storage.setItem(prefix + 'padding:prepared', paddingRaw + ' '.repeat(paddingBytes - paddingRaw.length));
    const existingBytes = [...storage.values.values()].reduce((total, raw) => total + new TextEncoder().encode(raw).length, 0);
    expect(existingBytes + preparedBytes).toBeLessThanOrEqual(1024 * 1024);
    expect(existingBytes + preparedBytes + acknowledgementBytes).toBeGreaterThan(1024 * 1024);
    expect(store.inspect(input).status).toBe('ok');
    const before = [...storage.values.entries()];
    expect(store.prepare(input, SUBMITTED, EXPECTED_IDS, () => 'aggregate-reserved'))
      .toEqual({ ok: false, reason: 'storage-budget' });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('refuses new prepared evidence at 128 scoped records without deleting old bytes', () => {
    prepare(); fillPreparedRecords(128); const before = [...storage.values.entries()];
    expect(store.inspect(scope()).status).toBe('ok');
    expect(store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => 'overflow'))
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
    expect(store.acknowledge(id, RESPONSE)).toEqual({ ok: false, reason: 'storage-budget' });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('refuses scope aggregate usage above 1 MiB and preserves all bytes', () => {
    const lineIds = Array.from({ length: 4096 }, (_, index) => `line-${index.toString(36).padStart(4, '0')}`);
    prepare(scope(), SUBMITTED, { lineIds, regionIds: [] }); fillPreparedRecords(21);
    const before = [...storage.values.entries()];
    expect(new TextEncoder().encode(before.map(([, raw]) => raw).join('')).length).toBeGreaterThan(1024 * 1024);
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(store.prepare(scope(), SUBMITTED, EXPECTED_IDS, () => 'aggregate-overflow'))
      .toEqual({ ok: false, reason: 'storage-budget' });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('sorts exact-scope observations by operation ID', () => {
    prepare(scope(), SUBMITTED, EXPECTED_IDS, 'operation-z');
    prepare(scope(), SUBMITTED, EXPECTED_IDS, 'operation-a');
    expect(store.inspect(scope()).records.map(record => record.operationId)).toEqual(['operation-a', 'operation-z']);
  });
});
