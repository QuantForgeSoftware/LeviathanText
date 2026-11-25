import { LineGeometryRecoveryStore } from './line-geometry-recovery';
import type { LineGeometryRecoveryStorage } from './line-geometry-recovery';
import type { CaptureDisplayDescriptor } from './api-client';
import type { WorkspaceOwner } from './workspace-access-types';

class MemoryStorage implements LineGeometryRecoveryStorage {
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
const SUBMITTED = { polygon: [{ x: 110, y: 10 }, { x: 210, y: 10 }, { x: 210, y: 50 }], baseline: [{ x: 110, y: 45 }, { x: 210, y: 45 }] } as const;
const EXPECTED = { polygon: [{ x: 100, y: 10 }, { x: 200, y: 10 }, { x: 200, y: 50 }], baseline: [{ x: 100, y: 45 }, { x: 200, y: 45 }] } as const;
const RESPONSE = { lineId: 'ln-a', frameRef: 'frame-a', polygon: SUBMITTED.polygon, baseline: SUBMITTED.baseline } as const;

describe('LineGeometryRecoveryStore', () => {
  let storage: MemoryStorage, store: LineGeometryRecoveryStore, sequence: number;
  beforeEach(() => { storage = new MemoryStorage(); sequence = 0; store = new LineGeometryRecoveryStore(storage, 'https://generated.invalid'); });
  function scope() { return store.scope(OWNER, DISPLAY, 'ln-a', 'reg-a')!; }
  function prepare() {
    const result = store.prepare(scope(), SUBMITTED, EXPECTED, () => `operation-${++sequence}`);
    if (!result.ok) throw Error(result.reason);
    return result.operationId;
  }

  it('round-trips exact line, region, frame, submitted and expected geometry without replay authority', () => {
    const input = scope(); const id = prepare(); const observed = store.inspect(input);
    expect(observed.status).toBe('ok'); expect(observed.records.length).toBe(1);
    expect(observed.records[0]).toEqual({ operationId: id, state: 'prepared', scope: input, submitted: SUBMITTED, expected: EXPECTED });
    expect(Object.keys(observed.records[0]).sort()).not.toContain('replay');
  });

  it('records an acknowledgement only for the exact submitted line geometry', () => {
    const id = prepare();
    expect(store.acknowledge(id, { ...RESPONSE, polygon: EXPECTED.polygon })).toEqual({ ok: false, reason: 'acknowledgement-mismatch' });
    expect(storage.length).toBe(1);
    expect(store.acknowledge(id, RESPONSE)).toEqual({ ok: true, operationId: id });
    const observed = store.inspect(scope());
    expect(observed.status).toBe('ok'); expect(observed.records[0].state).toBe('acknowledged');
    expect(observed.records[0].response).toEqual(RESPONSE); expect(storage.length).toBe(2);
  });

  it('refuses a second acknowledgement without changing either exact record', () => {
    const id = prepare(); store.acknowledge(id, RESPONSE); const before = [...storage.values.entries()];
    expect(store.acknowledge(id, RESPONSE)).toEqual({ ok: false, reason: 'acknowledgement-exists' });
    expect([...storage.values.entries()]).toEqual(before);
  });

  it('never hydrates a different owner, origin, frame, line or original region', () => {
    prepare();
    const variants = [
      store.scope({ ...OWNER, accountId: 'account-b' }, DISPLAY, 'ln-a', 'reg-a')!,
      store.scope(OWNER, { ...DISPLAY, sourceFrameRef: 'frame-b' }, 'ln-a', 'reg-a')!,
      store.scope(OWNER, DISPLAY, 'ln-b', 'reg-a')!,
      store.scope(OWNER, DISPLAY, 'ln-a', 'reg-b')!,
      store.scope(OWNER, DISPLAY, 'ln-a', null)!,
    ];
    for (const variant of variants) expect(store.inspect(variant)).toEqual({ status: 'ok', records: [] });
    expect(new LineGeometryRecoveryStore(storage, 'https://other.invalid').inspect(scope())).toEqual({ status: 'invalid', records: [] });
  });

  it('rejects malformed matching evidence without exposing payload or deleting bytes', () => {
    prepare(); const key = [...storage.values.keys()][0]; const raw = storage.getItem(key)!;
    storage.setItem(key, JSON.stringify({ ...JSON.parse(raw), credential: 'generated-secret' }));
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(storage.getItem(key)).toContain('generated-secret');
  });

  it('rejects an acknowledgement without its exact prepared record', () => {
    const id = prepare(); store.acknowledge(id, RESPONSE);
    storage.values.delete([...storage.values.keys()].find(key => key.endsWith(':prepared'))!);
    expect(store.inspect(scope())).toEqual({ status: 'invalid', records: [] }); expect(storage.length).toBe(1);
  });

  it('rejects nonfinite, negative-zero and oversized geometry before writing', () => {
    for (const polygon of [[{ x: Number.NaN, y: 1 }], [{ x: -0, y: 1 }], Array.from({ length: 1025 }, () => ({ x: 1, y: 2 }))])
      expect(store.prepare(scope(), { polygon, baseline: [] }, EXPECTED, () => 'invalid').ok).toBeFalse();
    expect(storage.length).toBe(0);
  });

  it('returns bounded refusals when storage reads or writes throw', () => {
    spyOn(storage, 'getItem').and.throwError('generated read fault');
    expect(store.prepare(scope(), SUBMITTED, EXPECTED, () => 'read-fault')).toEqual({ ok: false, reason: 'storage-unavailable' });
    (storage.getItem as jasmine.Spy).and.callThrough();
    const id = prepare(); const before = storage.getItem([...storage.values.keys()][0]);
    spyOn(storage, 'setItem').and.throwError('generated write fault');
    expect(store.prepare(scope(), SUBMITTED, EXPECTED, () => 'write-fault').ok).toBeFalse();
    expect(storage.length).toBe(1); expect(storage.getItem([...storage.values.keys()][0])).toBe(before); expect(id).toBe('operation-1');
  });

  it('refuses new evidence at the explicit per-scope record bound without deleting old bytes', () => {
    prepare(); const template = [...storage.values.entries()][0]; const keyPrefix = template[0].slice(0, -'operation-1:prepared'.length);
    for (let index = 2; index <= 128; index++) {
      const id = `injected-${index}`; storage.setItem(keyPrefix + id + ':prepared', template[1].replace('operation-1', id));
    }
    expect(storage.length).toBe(128);
    expect(store.prepare(scope(), SUBMITTED, EXPECTED, () => 'overflow')).toEqual({ ok: false, reason: 'storage-budget' });
    expect(storage.length).toBe(128);
  });

  it('reserves acknowledgement capacity before admitting a prepared record', () => {
    prepare();
    const template = [...storage.values.entries()][0];
    const keyPrefix = template[0].slice(0, -'operation-1:prepared'.length);
    for (let index = 2; index <= 127; index++) {
      const id = `injected-${index}`; storage.setItem(keyPrefix + id + ':prepared', template[1].replace('operation-1', id));
    }
    expect(storage.length).toBe(127);
    expect(store.prepare(scope(), SUBMITTED, EXPECTED, () => 'no-ack-slot')).toEqual({ ok: false, reason: 'storage-budget' });
    expect(storage.length).toBe(127);
  });

  it('enforces prospective global key capacity for both preparation and acknowledgement', () => {
    for (let index = 0; index < 2047; index++) storage.setItem(`unrelated-${index}`, 'generated');
    expect(store.prepare(scope(), SUBMITTED, EXPECTED, () => 'global-full')).toEqual({ ok: false, reason: 'storage-budget' });
    expect(storage.length).toBe(2047);
    storage.values.delete('unrelated-2046');
    const id = store.prepare(scope(), SUBMITTED, EXPECTED, () => 'global-exact');
    expect(id.ok).toBeTrue(); expect(storage.length).toBe(2047);
    if (id.ok) expect(store.acknowledge(id.operationId, RESPONSE)).toEqual({ ok: true, operationId: id.operationId });
    expect(storage.length).toBe(2048); expect(store.inspect(scope()).status).toBe('ok');
  });

  it('bounds untrusted storage scanning before reading matching values', () => {
    const huge: LineGeometryRecoveryStorage = { length: 2049, key: jasmine.createSpy('key'), getItem: jasmine.createSpy('get'), setItem: jasmine.createSpy('set') };
    expect(new LineGeometryRecoveryStore(huge, 'https://generated.invalid').inspect(scope())).toEqual({ status: 'invalid', records: [] });
    expect(huge.key).not.toHaveBeenCalled(); expect(huge.getItem).not.toHaveBeenCalled();
  });
});
