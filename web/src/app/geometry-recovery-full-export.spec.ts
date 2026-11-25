import type { CaptureDisplayDescriptor } from './api-client';
import type { WorkspaceOwner } from './workspace-access-types';
import { collectFullGeometryRecoveryEvidence } from './geometry-recovery-full-export';
import type { GeometryRecoveryFullStorage } from './geometry-recovery-full-export';
import { LineGeometryRecoveryStore } from './line-geometry-recovery';
import { LineCreationRecoveryStore } from './line-creation-recovery';
import { LineRestructureRecoveryStore } from './line-restructure-recovery';
import { GeometryOrderRecoveryStore } from './geometry-order-recovery';
import { GeometryRegionOrderRecoveryStore } from './region-order-recovery';

class MemoryStorage implements GeometryRecoveryFullStorage {
  protected readonly values = new Map<string, string>();
  get length(): number { return this.values.size; }
  key(index: number): string | null { return [...this.values.keys()][index] ?? null; }
  getItem(key: string): string | null { return this.values.get(key) ?? null; }
  setItem(key: string, value: string): void { this.values.set(key, value); }
}

class MidScanMutatingStorage extends MemoryStorage {
  private armed = false;
  private mutated = false;
  arm(): void { this.armed = true; }
  override getItem(key: string): string | null {
    if (this.armed && !this.mutated && key.startsWith('leviathan:geometry-region-order-recovery:v1:')) {
      this.mutated = true;
      const target = [...this.values.keys()].find(candidate => candidate.startsWith('leviathan:line-geometry-recovery:v1:'));
      if (target !== undefined) super.setItem(target, super.getItem(target) + ' ');
    }
    return super.getItem(key);
  }
}

class MidScanKeyMutatingStorage extends MemoryStorage {
  private armed = false;
  private mutated = false;
  arm(): void { this.armed = true; }
  override getItem(key: string): string | null {
    if (this.armed && !this.mutated && key.startsWith('leviathan:geometry-region-order-recovery:v1:')) {
      this.mutated = true;
      super.setItem('leviathan:unrelated-generated-key', 'generated');
    }
    return super.getItem(key);
  }
}

describe('full exact-scope geometry recovery export', () => {
  const origin = 'https://leviathan.example';
  const owner: WorkspaceOwner = { workspaceNamespace: '11111111-1111-4111-8111-111111111111', accountId: 'usr-private' };
  const display: CaptureDisplayDescriptor = { schemaVersion: 1, projectId: 'col-private', surfaceId: 'surf-private',
    captureId: 'cap-private', sourceFrameRef: 'der-private', recordedSourceChecksum: { algorithm: 'sha256', digest: 'd'.repeat(64) },
    recordedChecksumStatus: 'verified', observedSourceChecksum: { algorithm: 'sha256', digest: 'a'.repeat(64) },
    sourceWidth: 400, sourceHeight: 300, displayWidth: 400, displayHeight: 300, scaleX: 1, scaleY: 1,
    orientation: 'raw', mediaType: 'image/png', derivativeId: 'c'.repeat(64),
    displayChecksum: { algorithm: 'sha256', digest: 'b'.repeat(64) } };
  const geometry = { polygon: [{ x: 10, y: 20 }, { x: 40, y: 20 }], baseline: [{ x: 10, y: 18 }, { x: 40, y: 18 }] };
  const expected = { polygon: [{ x: 1, y: 2 }, { x: 3, y: 2 }], baseline: [{ x: 1, y: 1 }, { x: 3, y: 1 }] };

  function seed(storage: MemoryStorage) {
    const line = new LineGeometryRecoveryStore(storage, origin);
    for (const [lineId, regionId, id] of [['ln-one', 'reg-one', 'geo-one'], ['ln-two', 'reg-two', 'geo-two'],
      ['ln-deleted', null, 'geo-deleted']] as const)
      expect(line.prepare(line.scope(owner, display, lineId, regionId)!, geometry, expected, () => id).ok).toBeTrue();
    const creation = new LineCreationRecoveryStore(storage, origin);
    expect(creation.prepare(creation.scope(owner, display, null)!, geometry, { lineIds: ['ln-one'], regionIds: ['reg-one'] }, () => 'create-null').ok).toBeTrue();
    expect(creation.prepare(creation.scope(owner, display, 'reg-one')!, geometry, { lineIds: ['ln-one'], regionIds: ['reg-one'] }, () => 'create-region').ok).toBeTrue();
    const restructure = new LineRestructureRecoveryStore(storage, origin);
    expect(restructure.prepare(restructure.scope(owner, display)!, { kind: 'split', lineId: 'ln-one', geometry, splitY: 30 },
      ['ln-one', 'ln-two'], () => 'split-one').ok).toBeTrue();
    const regions = new GeometryRegionOrderRecoveryStore(storage, origin);
    expect(regions.prepare(regions.scope(owner, display)!, ['reg-two', 'reg-one'], ['reg-one', 'reg-two'],
      ['reg-two', 'reg-one'], () => 'region-one').ok).toBeTrue();
    const lines = new GeometryOrderRecoveryStore(storage, origin);
    for (const [regionId, id] of [['reg-one', 'line-one'], ['reg-two', 'line-two']] as const)
      expect(lines.prepare(lines.scope(owner, display, regionId)!, ['ln-two', 'ln-one'], ['ln-one', 'ln-two'],
        ['ln-two', 'ln-one'], () => id).ok).toBeTrue();
  }

  it('collects every target scope in the exact frame, including unselected and deleted targets', () => {
    const storage = new MemoryStorage(); seed(storage);
    const result = collectFullGeometryRecoveryEvidence(storage, owner, display, origin);
    expect(result.status).toBe('ok');
    if (result.status !== 'ok') return;
    expect(result.scopeCount).toBe(9);
    expect(result.evidence.lineGeometry.map(record => record.operationId).sort()).toEqual(['geo-deleted', 'geo-one', 'geo-two']);
    expect(result.evidence.lineCreations.map(record => record.operationId).sort()).toEqual(['create-null', 'create-region']);
    expect(result.evidence.lineRestructures.map(record => record.operationId)).toEqual(['split-one']);
    expect(result.evidence.regionOrders.map(record => record.operationId)).toEqual(['region-one']);
    expect(result.evidence.lineOrders.map(record => record.operationId).sort()).toEqual(['line-one', 'line-two']);
  });

  it('excludes records for another owner, project, surface, capture or frame', () => {
    const storage = new MemoryStorage(); seed(storage);
    const line = new LineGeometryRecoveryStore(storage, origin);
    expect(line.prepare(line.scope({ ...owner, accountId: 'usr-other' }, display, 'ln-one', 'reg-one')!, geometry, expected, () => 'wrong-owner').ok).toBeTrue();
    expect(line.prepare(line.scope(owner, { ...display, sourceFrameRef: 'der-other' }, 'ln-one', 'reg-one')!, geometry, expected, () => 'wrong-frame').ok).toBeTrue();
    expect(line.prepare(line.scope(owner, { ...display, projectId: 'col-other' }, 'ln-one', 'reg-one')!, geometry, expected, () => 'wrong-project').ok).toBeTrue();
    const result = collectFullGeometryRecoveryEvidence(storage, owner, display, origin);
    expect(result.status).toBe('ok');
    if (result.status !== 'ok') return;
    expect(result.evidence.lineGeometry.map(record => record.operationId).sort()).toEqual(['geo-deleted', 'geo-one', 'geo-two']);
  });

  it('refuses malformed keys under a recovery prefix instead of silently omitting them', () => {
    const storage = new MemoryStorage(); seed(storage);
    storage.setItem('leviathan:line-geometry-recovery:v1:not-a-scope', '{}');
    expect(collectFullGeometryRecoveryEvidence(storage, owner, display, origin)).toEqual({ status: 'invalid' });
  });

  it('refuses duplicate operation identities across target scopes', () => {
    const storage = new MemoryStorage(); const line = new LineGeometryRecoveryStore(storage, origin);
    expect(line.prepare(line.scope(owner, display, 'ln-one', 'reg-one')!, geometry, expected, () => 'duplicate').ok).toBeTrue();
    expect(line.prepare(line.scope(owner, display, 'ln-two', 'reg-two')!, geometry, expected, () => 'duplicate').ok).toBeTrue();
    expect(collectFullGeometryRecoveryEvidence(storage, owner, display, origin)).toEqual({ status: 'invalid' });
  });

  it('refuses duplicate operation identities across different recovery kinds', () => {
    const storage = new MemoryStorage();
    const line = new LineGeometryRecoveryStore(storage, origin);
    expect(line.prepare(line.scope(owner, display, 'ln-one', 'reg-one')!, geometry, expected, () => 'cross-kind').ok).toBeTrue();
    const creation = new LineCreationRecoveryStore(storage, origin);
    expect(creation.prepare(creation.scope(owner, display, null)!, geometry, { lineIds: ['ln-one'], regionIds: ['reg-one'] }, () => 'cross-kind').ok).toBeTrue();
    expect(collectFullGeometryRecoveryEvidence(storage, owner, display, origin)).toEqual({ status: 'invalid' });
  });

  it('refuses more than the bounded number of target scopes', () => {
    const storage = new MemoryStorage();
    const common = [origin, 'localStorage', owner.workspaceNamespace, owner.accountId, display.projectId, display.surfaceId,
      display.captureId, display.sourceFrameRef, display.sourceWidth, display.sourceHeight,
      display.recordedSourceChecksum.algorithm, display.recordedSourceChecksum.digest,
      display.observedSourceChecksum.algorithm, display.observedSourceChecksum.digest,
      display.derivativeId, display.displayChecksum.algorithm, display.displayChecksum.digest];
    for (let index = 0; index < 129; index++) {
      const scope = JSON.stringify([...common, `ln-${index}`, null]);
      storage.setItem('leviathan:line-geometry-recovery:v1:' + encodeURIComponent(scope) + `:op-${index}:prepared`, '{}');
    }
    expect(collectFullGeometryRecoveryEvidence(storage, owner, display, origin)).toEqual({ status: 'invalid' });
  });

  it('refuses a same-key value change that occurs during the scoped scan', () => {
    const storage = new MidScanMutatingStorage(); seed(storage); storage.arm();
    expect(collectFullGeometryRecoveryEvidence(storage, owner, display, origin)).toEqual({ status: 'invalid' });
  });

  it('refuses a key-set change that occurs during the scoped scan', () => {
    const storage = new MidScanKeyMutatingStorage(); seed(storage); storage.arm();
    expect(collectFullGeometryRecoveryEvidence(storage, owner, display, origin)).toEqual({ status: 'invalid' });
  });

  it('refuses more than 128 observations aggregated across otherwise valid target scopes', () => {
    const storage = new MemoryStorage(); const line = new LineGeometryRecoveryStore(storage, origin);
    const first = line.scope(owner, display, 'ln-cap-one', 'reg-one')!;
    for (let index = 0; index < 127; index++)
      expect(line.prepare(first, geometry, expected, () => `cap-${index}`).ok).toBeTrue();
    expect(line.prepare(line.scope(owner, display, 'ln-cap-two', 'reg-two')!, geometry, expected, () => 'cap-extra-one').ok).toBeTrue();
    expect(line.prepare(line.scope(owner, display, 'ln-cap-three', 'reg-three')!, geometry, expected, () => 'cap-extra-two').ok).toBeTrue();
    expect(collectFullGeometryRecoveryEvidence(storage, owner, display, origin)).toEqual({ status: 'invalid' });
  });

  it('fails closed when storage or the current owner/frame is unavailable', () => {
    expect(collectFullGeometryRecoveryEvidence(null, owner, display, origin)).toEqual({ status: 'unavailable' });
    expect(collectFullGeometryRecoveryEvidence(new MemoryStorage(), null, display, origin)).toEqual({ status: 'unavailable' });
    expect(collectFullGeometryRecoveryEvidence(new MemoryStorage(), owner, null, origin)).toEqual({ status: 'unavailable' });
  });
});
