import type { CaptureDisplayDescriptor } from './api-client';
import type { WorkspaceOwner } from './workspace-access-types';
import { LineGeometryRecoveryStore } from './line-geometry-recovery';
import type { LineGeometryRecoveryScope, LineGeometryRecoveryObservation } from './line-geometry-recovery';
import { LineCreationRecoveryStore } from './line-creation-recovery';
import type { LineCreationRecoveryScope, LineCreationRecoveryObservation } from './line-creation-recovery';
import { LineRestructureRecoveryStore } from './line-restructure-recovery';
import type { LineRestructureRecoveryScope, LineRestructureRecoveryObservation } from './line-restructure-recovery';
import { GeometryOrderRecoveryStore } from './geometry-order-recovery';
import type { GeometryOrderRecoveryScope, GeometryOrderRecoveryObservation } from './geometry-order-recovery';
import { GeometryRegionOrderRecoveryStore } from './region-order-recovery';
import type { GeometryRegionOrderRecoveryScope, GeometryRegionOrderRecoveryObservation } from './region-order-recovery';
import type { GeometryRecoveryEvidence } from './geometry-recovery-export';

export interface GeometryRecoveryFullStorage {
  readonly length: number;
  key(index: number): string | null;
  getItem(key: string): string | null;
  setItem(key: string, value: string): void;
}

export type GeometryRecoveryFullExportResult =
  | { readonly status: 'ok'; readonly evidence: GeometryRecoveryEvidence; readonly scopeCount: number }
  | { readonly status: 'invalid' | 'unavailable' };

const STORAGE_KEY_MAX = 2048;
const TARGET_SCOPE_MAX = 128;
const RECORD_MAX = 128;
const COMMON_FIELDS = ['origin', 'area', 'workspaceNamespace', 'accountId', 'projectId', 'surfaceId',
  'captureId', 'frameRef', 'sourceWidth', 'sourceHeight', 'recordedSourceChecksum.algorithm',
  'recordedSourceChecksum.digest', 'observedSourceChecksum.algorithm', 'observedSourceChecksum.digest',
  'derivativeId', 'displayChecksum.algorithm', 'displayChecksum.digest'] as const;
const STORES = [
  { kind: 'lineGeometry', prefix: 'leviathan:line-geometry-recovery:v1:', extra: ['lineId', 'regionId'] },
  { kind: 'lineCreations', prefix: 'leviathan:line-creation-recovery:v1:', extra: ['regionId'] },
  { kind: 'lineRestructures', prefix: 'leviathan:line-restructure-recovery:v1:', extra: [] },
  { kind: 'regionOrders', prefix: 'leviathan:geometry-region-order-recovery:v1:', extra: [] },
  { kind: 'lineOrders', prefix: 'leviathan:geometry-order-recovery:v1:', extra: ['regionId'] },
] as const;
type StoreKind = typeof STORES[number]['kind'];
const KEY = /^(.+):([a-zA-Z0-9_-]{1,128}):(prepared|acknowledged)$/;

function defaultOrigin(): string {
  try { return globalThis.location?.origin ?? 'memory'; } catch { return 'memory'; }
}

function commonScope(owner: WorkspaceOwner, display: CaptureDisplayDescriptor, origin: string): readonly unknown[] {
  return [origin, 'localStorage', owner.workspaceNamespace, owner.accountId, display.projectId, display.surfaceId,
    display.captureId, display.sourceFrameRef, display.sourceWidth, display.sourceHeight,
    display.recordedSourceChecksum.algorithm, display.recordedSourceChecksum.digest,
    display.observedSourceChecksum.algorithm, display.observedSourceChecksum.digest,
    display.derivativeId, display.displayChecksum.algorithm, display.displayChecksum.digest];
}

function scopeFromArray(kind: StoreKind, value: readonly unknown[]): unknown {
  const extra = STORES.find(store => store.kind === kind)!.extra;
  if (value.length !== COMMON_FIELDS.length + extra.length) return null;
  const scope: Record<string, unknown> = {
    origin: value[0], area: value[1], workspaceNamespace: value[2], accountId: value[3],
    projectId: value[4], surfaceId: value[5], captureId: value[6], frameRef: value[7],
    sourceWidth: value[8], sourceHeight: value[9],
    recordedSourceChecksum: { algorithm: value[10], digest: value[11] },
    observedSourceChecksum: { algorithm: value[12], digest: value[13] },
    derivativeId: value[14], displayChecksum: { algorithm: value[15], digest: value[16] },
  };
  extra.forEach((field, index) => { scope[field] = value[COMMON_FIELDS.length + index]; });
  return scope;
}

function inspectScope(kind: StoreKind, scope: unknown, storage: GeometryRecoveryFullStorage, origin: string):
  { readonly status: 'ok'; readonly records: readonly unknown[] } | { readonly status: 'invalid' | 'unavailable' } {
  switch (kind) {
    case 'lineGeometry':
      return new LineGeometryRecoveryStore(storage, origin).inspect(scope as LineGeometryRecoveryScope);
    case 'lineCreations':
      return new LineCreationRecoveryStore(storage, origin).inspect(scope as LineCreationRecoveryScope);
    case 'lineRestructures':
      return new LineRestructureRecoveryStore(storage, origin).inspect(scope as LineRestructureRecoveryScope);
    case 'regionOrders':
      return new GeometryRegionOrderRecoveryStore(storage, origin).inspect(scope as GeometryRegionOrderRecoveryScope);
    case 'lineOrders':
      return new GeometryOrderRecoveryStore(storage, origin).inspect(scope as GeometryOrderRecoveryScope);
  }
}

/** Discover and validate every target scope encoded under the exact owner/frame.
 * Existing store inspectors remain the authority for record pairing and acknowledgements. */
export function collectFullGeometryRecoveryEvidence(
  storage: GeometryRecoveryFullStorage | null,
  owner: WorkspaceOwner | null,
  display: CaptureDisplayDescriptor | null,
  origin: string = defaultOrigin(),
): GeometryRecoveryFullExportResult {
  if (storage === null || owner === null || display === null) return { status: 'unavailable' };
  const expectedCommon = JSON.stringify(commonScope(owner, display, origin));
  try {
    const count = storage.length;
    if (!Number.isSafeInteger(count) || count < 0 || count > STORAGE_KEY_MAX) return { status: 'invalid' };
    const keys: string[] = [];
    for (let index = 0; index < count; index++) {
      const key = storage.key(index);
      if (key === null) return { status: 'invalid' };
      keys.push(key);
    }
    if (storage.length !== count || keys.some((key, index) => storage.key(index) !== key)) return { status: 'invalid' };
    const evidence: GeometryRecoveryEvidence = { lineGeometry: [], lineCreations: [], lineRestructures: [], regionOrders: [], lineOrders: [] };
    const seen = new Set<string>();
    const observed = new Map<string, string>();
    let scopeCount = 0;
    for (const store of STORES) {
      const scopes = new Map<string, readonly unknown[]>();
      for (const key of keys) {
        if (!key.startsWith(store.prefix)) continue;
        const raw = storage.getItem(key);
        if (raw === null) return { status: 'invalid' };
        observed.set(key, raw);
        const match = KEY.exec(key.slice(store.prefix.length));
        if (!match) return { status: 'invalid' };
        let decoded: unknown;
        try { decoded = JSON.parse(decodeURIComponent(match[1])); } catch { return { status: 'invalid' }; }
        if (!Array.isArray(decoded)) return { status: 'invalid' };
        if (JSON.stringify(decoded.slice(0, COMMON_FIELDS.length)) !== expectedCommon) continue;
        if (!scopeFromArray(store.kind, decoded)) return { status: 'invalid' };
        scopes.set(JSON.stringify(decoded), decoded);
        if (scopes.size > TARGET_SCOPE_MAX) return { status: 'invalid' };
      }
      for (const value of scopes.values()) {
        const inspected = inspectScope(store.kind, scopeFromArray(store.kind, value), storage, origin);
        if (inspected.status !== 'ok') return { status: inspected.status };
        const target = evidence[store.kind] as unknown[];
        for (const record of inspected.records) {
          const operationId = (record as { operationId: string }).operationId;
          if (seen.has(operationId)) return { status: 'invalid' };
          seen.add(operationId);
          target.push(record);
          if (target.length > RECORD_MAX) return { status: 'invalid' };
        }
        scopeCount++;
      }
    }
    if (storage.length !== count || keys.some((key, index) => storage.key(index) !== key)
      || [...observed].some(([key, raw]) => storage.getItem(key) !== raw)) return { status: 'invalid' };
    return { status: 'ok', evidence, scopeCount };
  } catch { return { status: 'unavailable' }; }
}
