import { GeometryOrderRecoveryStore } from './geometry-order-recovery';
import type { GeometryOrderRecoveryStorage } from './geometry-order-recovery';
import type { CaptureDisplayDescriptor } from './api-client';
import type { WorkspaceOwner } from './workspace-access-types';

class MemoryStorage implements GeometryOrderRecoveryStorage {
  readonly values = new Map<string, string>();
  get length(): number { return this.values.size; }
  key(index: number): string | null { return [...this.values.keys()][index] ?? null; }
  getItem(key: string): string | null { return this.values.get(key) ?? null; }
  setItem(key: string, value: string): void { this.values.set(key, value); }
}

const OWNER: WorkspaceOwner = { workspaceNamespace: '11111111-1111-4111-8111-111111111111', accountId: 'account-a' };
const DISPLAY: CaptureDisplayDescriptor = {
  schemaVersion: 1, projectId: 'project-a', surfaceId: 'surface-a', captureId: 'capture-a', sourceFrameRef: 'frame-a',
  recordedSourceChecksum: { algorithm: 'sha256', digest: 'a'.repeat(64) }, recordedChecksumStatus: 'verified',
  observedSourceChecksum: { algorithm: 'sha256', digest: 'b'.repeat(64) }, sourceWidth: 100, sourceHeight: 80,
  displayWidth: 50, displayHeight: 40, scaleX: 0.5, scaleY: 0.5, orientation: 'raw', mediaType: 'image/png',
  derivativeId: 'derivative-a', displayChecksum: { algorithm: 'sha256', digest: 'c'.repeat(64) },
};
const SUBMITTED = ['line-b', 'line-a'] as const;
const EXPECTED = ['line-a', 'line-b', 'line-other-frame'] as const;
const RESULT = ['line-b', 'line-a', 'line-other-frame'] as const;

describe('GeometryOrderRecoveryStore', () => {
  let storage: MemoryStorage, store: GeometryOrderRecoveryStore, sequence: number;
  beforeEach(() => { storage = new MemoryStorage(); sequence = 0; store = new GeometryOrderRecoveryStore(storage, 'https://generated.invalid'); });
  function scope() { return store.scope(OWNER, DISPLAY, 'region-a')!; }
  function prepare() {
    const result = store.prepare(scope(), SUBMITTED, EXPECTED, RESULT, () => `operation-${++sequence}`);
    if (!result.ok) throw Error(result.reason);
    return result.operationId;
  }

  it('round-trips exact owner, frame, target, submitted and full expected order without replay authority', () => {
    const input = scope(); const id = prepare(); const observed = store.inspect(input);
    expect(observed.status).toBe('ok'); expect(observed.records.length).toBe(1);
    expect(observed.records[0]).toEqual({ operationId: id, state: 'prepared', scope: input,
      submitted: SUBMITTED, expected: EXPECTED, resultFull: RESULT });
    expect(Object.keys(observed.records[0]).sort()).not.toContain('replay');
  });

  it('records an acknowledgement only for the exact predicted full response', () => {
    const id = prepare();
    expect(store.acknowledge(id, { regionId: 'region-a', lineIds: ['line-a', 'line-b', 'line-other-frame'] }))
      .toEqual({ ok: false, reason: 'acknowledgement-mismatch' });
    expect(storage.length).toBe(1);
    expect(store.acknowledge(id, { regionId: 'region-a', lineIds: RESULT })).toEqual({ ok: true, operationId: id });
    const observed = store.inspect(scope());
    expect(observed.status).toBe('ok'); expect(observed.records[0].state).toBe('acknowledged');
    expect(observed.records[0].response).toEqual({ regionId: 'region-a', lineIds: RESULT });
    expect(storage.length).toBe(2);
  });

  it('refuses a second acknowledgement without changing either exact record', () => {
    const id = prepare(); store.acknowledge(id, { regionId: 'region-a', lineIds: RESULT });
    const before = [...storage.values.entries()];
    expect(store.acknowledge(id, { regionId: 'region-a', lineIds: RESULT })).toEqual({ ok: false, reason: 'acknowledgement-exists' });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('never hydrates a different owner, origin, frame, capture or target', () => {
    prepare();
    const variants = [
      store.scope({ ...OWNER, accountId: 'account-b' }, DISPLAY, 'region-a')!,
      store.scope(OWNER, { ...DISPLAY, sourceFrameRef: 'frame-b' }, 'region-a')!,
      store.scope(OWNER, { ...DISPLAY, captureId: 'capture-b' }, 'region-a')!,
      store.scope(OWNER, DISPLAY, 'region-b')!,
    ];
    for (const variant of variants) expect(store.inspect(variant)).toEqual({ status: 'ok', records: [] });
    expect(new GeometryOrderRecoveryStore(storage, 'https://other.invalid').inspect(scope())).toEqual({ status: 'invalid', records: [] });
  });

  it('rejects malformed matching evidence without exposing payload or deleting bytes', () => {
    const id = prepare(); const key = [...storage.values.keys()][0]; const raw = storage.getItem(key)!;
    storage.setItem(key, JSON.stringify({ ...JSON.parse(raw), credential: 'generated-secret' }));
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(storage.getItem(key)).toContain('generated-secret');
    expect(id).toBe('operation-1');
  });

  it('rejects an acknowledgement without its exact prepared record', () => {
    const id = prepare(); store.acknowledge(id, { regionId: 'region-a', lineIds: RESULT });
    const preparedKey = [...storage.values.keys()].find(key => key.endsWith(':prepared'))!;
    storage.values.delete(preparedKey);
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(storage.length).toBe(1);
  });

  it('refuses an oversized canonical record before writing', () => {
    const many = Array.from({ length: 2000 }, (_, index) => `line-${index}-${'x'.repeat(48)}`);
    expect(store.prepare(scope(), many, many, many, () => 'oversized')).toEqual({ ok: false, reason: 'record-too-large' });
    expect(storage.length).toBe(0);
  });

  it('returns a bounded refusal when storage reads throw before preparation', () => {
    spyOn(storage, 'getItem').and.throwError('generated read fault');
    expect(store.prepare(scope(), SUBMITTED, EXPECTED, RESULT, () => 'read-fault'))
      .toEqual({ ok: false, reason: 'storage-unavailable' });
    expect(storage.length).toBe(0);
  });

  it('preserves the mounted intent and prior bytes when storage throws', () => {
    const first = prepare(); const before = storage.getItem([...storage.values.keys()][0]);
    spyOn(storage, 'setItem').and.throwError('generated quota');
    expect(store.prepare(scope(), SUBMITTED, EXPECTED, RESULT, () => 'failed').ok).toBeFalse();
    expect(storage.length).toBe(1); expect(storage.getItem([...storage.values.keys()][0])).toBe(before);
    expect(first).toBe('operation-1');
  });

  it('refuses readback mismatch and retains the appended evidence for inspection', () => {
    const real = storage.getItem.bind(storage);
    spyOn(storage, 'getItem').and.callFake(key => key.endsWith(':prepared') && storage.values.has(key)
      ? 'generated-wrong-readback' : real(key));
    expect(store.prepare(scope(), SUBMITTED, EXPECTED, RESULT, () => 'readback').ok).toBeFalse();
    expect(storage.length).toBe(1);
  });

  it('refuses new evidence at the explicit per-scope record bound without deleting old bytes', () => {
    prepare();
    const template = [...storage.values.entries()][0];
    const prefix = template[0].slice(0, -'operation-1:prepared'.length);
    for (let index = 2; index <= 128; index++) {
      const id = `injected-${index}`;
      storage.setItem(prefix + id + ':prepared', template[1].replace('operation-1', id));
    }
    expect(storage.length).toBe(128);
    expect(store.prepare(scope(), SUBMITTED, EXPECTED, RESULT, () => 'overflow')).toEqual({ ok: false, reason: 'storage-budget' });
    expect(storage.length).toBe(128);
  });

  it('reserves acknowledgement capacity before admitting a prepared record', () => {
    prepare();
    const template = [...storage.values.entries()][0];
    const prefix = template[0].slice(0, -'operation-1:prepared'.length);
    for (let index = 2; index <= 127; index++) {
      const id = `injected-${index}`;
      storage.setItem(prefix + id + ':prepared', template[1].replace('operation-1', id));
    }
    expect(storage.length).toBe(127);
    expect(store.prepare(scope(), SUBMITTED, EXPECTED, RESULT, () => 'no-ack-slot')).toEqual({ ok: false, reason: 'storage-budget' });
    expect(storage.length).toBe(127);
  });

  it('enforces prospective global key capacity for both preparation and acknowledgement', () => {
    for (let index = 0; index < 2047; index++) storage.setItem(`unrelated-${index}`, 'generated');
    expect(store.prepare(scope(), SUBMITTED, EXPECTED, RESULT, () => 'global-full')).toEqual({ ok: false, reason: 'storage-budget' });
    expect(storage.length).toBe(2047);
    storage.values.delete('unrelated-2046');
    const id = store.prepare(scope(), SUBMITTED, EXPECTED, RESULT, () => 'global-exact');
    expect(id.ok).toBeTrue(); expect(storage.length).toBe(2047);
    if (id.ok) expect(store.acknowledge(id.operationId, { regionId: 'region-a', lineIds: RESULT })).toEqual({ ok: true, operationId: id.operationId });
    expect(storage.length).toBe(2048); expect(store.inspect(scope()).status).toBe('ok');
  });

  it('bounds untrusted storage scanning before reading matching values', () => {
    const huge: GeometryOrderRecoveryStorage = { length: 2049, key: jasmine.createSpy('key'), getItem: jasmine.createSpy('get'), setItem: jasmine.createSpy('set') };
    expect(new GeometryOrderRecoveryStore(huge, 'https://generated.invalid').inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(huge.key).not.toHaveBeenCalled(); expect(huge.getItem).not.toHaveBeenCalled();
  });
});
