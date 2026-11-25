import type { CaptureDisplayDescriptor } from './api-client';
import type { WorkspaceOwner } from './workspace-access-types';

const PREFIX = 'leviathan:geometry-order-recovery:v1:';
const LIMITS = Object.freeze({ recordBytes: 64 * 1024, aggregateBytes: 1024 * 1024, records: 128, storageKeys: 2048, ids: 2048 });
type Checksum = { readonly algorithm: string; readonly digest: string };

export interface GeometryOrderRecoveryScope extends WorkspaceOwner {
  readonly origin: string;
  readonly area: 'localStorage';
  readonly projectId: string;
  readonly surfaceId: string;
  readonly captureId: string;
  readonly frameRef: string;
  readonly sourceWidth: number;
  readonly sourceHeight: number;
  readonly recordedSourceChecksum: Checksum;
  readonly observedSourceChecksum: Checksum;
  readonly derivativeId: string;
  readonly displayChecksum: Checksum;
  readonly regionId: string;
}

export interface GeometryOrderRecoveryObservation {
  readonly operationId: string;
  readonly state: 'prepared' | 'acknowledged';
  readonly scope: GeometryOrderRecoveryScope;
  readonly submitted: readonly string[];
  readonly expected: readonly string[];
  readonly resultFull: readonly string[];
  readonly response?: { readonly regionId: string; readonly lineIds: readonly string[] };
}

export type GeometryOrderRecoveryResult =
  | { readonly ok: true; readonly operationId: string }
  | { readonly ok: false; readonly reason: string };

export interface GeometryOrderRecoveryStorage {
  readonly length: number;
  key(index: number): string | null;
  getItem(key: string): string | null;
  setItem(key: string, value: string): void;
}

interface Prepared {
  readonly version: 1;
  readonly kind: 'geometry.line-order-prepared';
  readonly operationId: string;
  readonly scope: GeometryOrderRecoveryScope;
  readonly submitted: readonly string[];
  readonly expected: readonly string[];
  readonly resultFull: readonly string[];
}
interface Acknowledgement {
  readonly version: 1;
  readonly kind: 'geometry.line-order-acknowledged';
  readonly operationId: string;
  readonly scope: GeometryOrderRecoveryScope;
  readonly response: { readonly regionId: string; readonly lineIds: readonly string[] };
}

function object(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}
function keys(value: Record<string, unknown>, expected: readonly string[]): boolean {
  const actual = Object.keys(value).sort();
  return actual.length === expected.length && actual.every((key, index) => key === [...expected].sort()[index]);
}
function text(value: unknown, max = 512): value is string {
  return typeof value === 'string' && value.length > 0 && value.length <= max && value === value.trim()
    && !/[\u0000-\u001f\u007f]/.test(value);
}
function operationId(value: unknown): value is string {
  return typeof value === 'string' && /^[a-zA-Z0-9_-]{1,128}$/.test(value);
}
function checksum(value: unknown, sha256Only = false): value is Checksum {
  return object(value) && keys(value, ['algorithm', 'digest']) && text(value['algorithm'], 64)
    && (!sha256Only || value['algorithm'] === 'sha256') && text(value['digest'], 512);
}
function ids(value: unknown): value is readonly string[] {
  return Array.isArray(value) && value.length <= LIMITS.ids && value.every(id => text(id))
    && new Set(value).size === value.length;
}
function sameArray(a: readonly string[], b: readonly string[]): boolean {
  return a.length === b.length && a.every((value, index) => value === b[index]);
}
function scopeArray(scope: GeometryOrderRecoveryScope): readonly unknown[] {
  return [scope.origin, scope.area, scope.workspaceNamespace, scope.accountId, scope.projectId, scope.surfaceId,
    scope.captureId, scope.frameRef, scope.sourceWidth, scope.sourceHeight,
    scope.recordedSourceChecksum.algorithm, scope.recordedSourceChecksum.digest,
    scope.observedSourceChecksum.algorithm, scope.observedSourceChecksum.digest,
    scope.derivativeId, scope.displayChecksum.algorithm, scope.displayChecksum.digest, scope.regionId];
}
function validScope(value: unknown): value is GeometryOrderRecoveryScope {
  if (!object(value) || !keys(value, ['origin', 'area', 'workspaceNamespace', 'accountId', 'projectId', 'surfaceId',
    'captureId', 'frameRef', 'sourceWidth', 'sourceHeight', 'recordedSourceChecksum', 'observedSourceChecksum',
    'derivativeId', 'displayChecksum', 'regionId'])) return false;
  return text(value['origin'], 1024) && value['area'] === 'localStorage'
    && text(value['workspaceNamespace'], 256) && text(value['accountId'], 256)
    && text(value['projectId']) && text(value['surfaceId']) && text(value['captureId']) && text(value['frameRef'])
    && typeof value['sourceWidth'] === 'number' && Number.isSafeInteger(value['sourceWidth']) && value['sourceWidth'] > 0
    && typeof value['sourceHeight'] === 'number' && Number.isSafeInteger(value['sourceHeight']) && value['sourceHeight'] > 0
    && checksum(value['recordedSourceChecksum']) && checksum(value['observedSourceChecksum'], true)
    && text(value['derivativeId']) && checksum(value['displayChecksum'], true) && text(value['regionId']);
}
function sameScope(a: GeometryOrderRecoveryScope, b: GeometryOrderRecoveryScope): boolean {
  return JSON.stringify(scopeArray(a)) === JSON.stringify(scopeArray(b));
}
function prefix(scope: GeometryOrderRecoveryScope): string {
  return PREFIX + encodeURIComponent(JSON.stringify(scopeArray(scope))) + ':';
}
function bounded(raw: string): boolean {
  return raw.length <= LIMITS.recordBytes && new TextEncoder().encode(raw).length <= LIMITS.recordBytes;
}
function parse(raw: string): Prepared | Acknowledgement | null {
  if (!bounded(raw)) return null;
  let value: unknown;
  try { value = JSON.parse(raw); } catch { return null; }
  if (!object(value) || value['version'] !== 1 || !operationId(value['operationId']) || !validScope(value['scope'])) return null;
  if (value['kind'] === 'geometry.line-order-prepared') {
    if (!keys(value, ['version', 'kind', 'operationId', 'scope', 'submitted', 'expected', 'resultFull'])
      || !ids(value['submitted']) || !ids(value['expected']) || !ids(value['resultFull'])) return null;
    const submitted = value['submitted'], expected = value['expected'], result = value['resultFull'];
    if (expected.length !== result.length || !submitted.every(id => expected.includes(id))
      || !sameArray(result.filter(id => submitted.includes(id)), submitted)
      || new Set(result).size !== expected.length) return null;
    return value as unknown as Prepared;
  }
  if (value['kind'] === 'geometry.line-order-acknowledged') {
    const response = value['response'];
    if (!keys(value, ['version', 'kind', 'operationId', 'scope', 'response']) || !object(response)
      || !keys(response, ['regionId', 'lineIds']) || !text(response['regionId']) || !ids(response['lineIds'])) return null;
    return value as unknown as Acknowledgement;
  }
  return null;
}

/** Append-only, surface/frame-scoped preservation. It never authorizes replay. */
export class GeometryOrderRecoveryStore {
  constructor(private readonly storage: GeometryOrderRecoveryStorage | null = defaultStorage(),
    private readonly origin: string = globalThis.location?.origin ?? 'memory') {}

  scope(owner: WorkspaceOwner | null, display: CaptureDisplayDescriptor, regionId: string): GeometryOrderRecoveryScope | null {
    if (!owner || !validScope({ origin: this.origin, area: 'localStorage', ...owner,
      projectId: display.projectId, surfaceId: display.surfaceId, captureId: display.captureId,
      frameRef: display.sourceFrameRef, sourceWidth: display.sourceWidth, sourceHeight: display.sourceHeight,
      recordedSourceChecksum: display.recordedSourceChecksum, observedSourceChecksum: display.observedSourceChecksum,
      derivativeId: display.derivativeId, displayChecksum: display.displayChecksum, regionId })) return null;
    return { origin: this.origin, area: 'localStorage', ...owner,
      projectId: display.projectId, surfaceId: display.surfaceId, captureId: display.captureId,
      frameRef: display.sourceFrameRef, sourceWidth: display.sourceWidth, sourceHeight: display.sourceHeight,
      recordedSourceChecksum: { ...display.recordedSourceChecksum },
      observedSourceChecksum: { ...display.observedSourceChecksum },
      derivativeId: display.derivativeId, displayChecksum: { ...display.displayChecksum }, regionId };
  }

  prepare(scope: GeometryOrderRecoveryScope, submitted: readonly string[], expected: readonly string[], resultFull: readonly string[],
    createOperationId: () => string = () => globalThis.crypto.randomUUID()): GeometryOrderRecoveryResult {
    if (this.storage === null || !validScope(scope) || scope.origin !== this.origin || !ids(submitted) || !ids(expected) || !ids(resultFull)
      || expected.length !== resultFull.length || !submitted.every(id => expected.includes(id))
      || !sameArray(resultFull.filter(id => submitted.includes(id)), submitted) || new Set(resultFull).size !== expected.length)
      return { ok: false, reason: 'scope-or-order-invalid' };
    const id = createOperationId();
    if (!operationId(id)) return { ok: false, reason: 'operation-id-unavailable' };
    const key = prefix(scope) + id + ':prepared';
    try {
      if (this.storage.getItem(key) !== null) return { ok: false, reason: 'operation-id-collision' };
    } catch { return { ok: false, reason: 'storage-unavailable' }; }
    const record: Prepared = { version: 1, kind: 'geometry.line-order-prepared', operationId: id,
      scope, submitted: [...submitted], expected: [...expected], resultFull: [...resultFull] };
    const raw = JSON.stringify(record);
    const acknowledgementRaw = JSON.stringify({ version: 1, kind: 'geometry.line-order-acknowledged', operationId: id,
      scope, response: { regionId: scope.regionId, lineIds: [...resultFull] } } satisfies Acknowledgement);
    if (!bounded(raw) || !bounded(acknowledgementRaw)) return { ok: false, reason: 'record-too-large' };
    if (this.inspect(scope).status !== 'ok') return { ok: false, reason: 'existing-recovery-invalid' };
    const usage = this.usage(scope);
    const bytes = new TextEncoder().encode(raw).length + new TextEncoder().encode(acknowledgementRaw).length;
    if (!usage || usage.keys + 2 > LIMITS.storageKeys || usage.records + 2 > LIMITS.records
      || usage.bytes + bytes > LIMITS.aggregateBytes)
      return { ok: false, reason: 'storage-budget' };
    try {
      this.storage.setItem(key, raw);
      if (this.storage.getItem(key) !== raw) return { ok: false, reason: 'write-not-verified' };
      const observed = this.inspect(scope);
      return observed.status === 'ok' && observed.records.some(entry => entry.operationId === id && entry.state === 'prepared')
        ? { ok: true, operationId: id } : { ok: false, reason: 'write-not-verified' };
    } catch { return { ok: false, reason: 'storage-unavailable' }; }
  }

  acknowledge(id: string, response: { readonly regionId: string; readonly lineIds: readonly string[] }): GeometryOrderRecoveryResult {
    if (this.storage === null || !operationId(id) || !text(response.regionId) || !ids(response.lineIds))
      return { ok: false, reason: 'acknowledgement-invalid' };
    try {
      const count = this.storage.length;
      if (!Number.isSafeInteger(count) || count < 0 || count + 1 > LIMITS.storageKeys) return { ok: false, reason: 'storage-budget' };
      const allKeys: string[] = [];
      let preparedKey: string | null = null, preparedRaw: string | null = null;
      for (let index = 0; index < count; index++) {
        const key = this.storage.key(index);
        if (key === null) return { ok: false, reason: 'storage-changed' };
        allKeys.push(key);
        if (!key.startsWith(PREFIX) || !key.endsWith(':' + id + ':prepared')) continue;
        if (preparedKey !== null) return { ok: false, reason: 'operation-ambiguous' };
        preparedKey = key; preparedRaw = this.storage.getItem(key);
      }
      if (this.storage.length !== count || allKeys.some((key, index) => this.storage!.key(index) !== key))
        return { ok: false, reason: 'storage-changed' };
      if (preparedKey === null || preparedRaw === null) return { ok: false, reason: 'prepared-missing' };
      const prepared = parse(preparedRaw);
      if (prepared?.kind !== 'geometry.line-order-prepared' || prepared.operationId !== id
        || preparedKey !== prefix(prepared.scope) + id + ':prepared') return { ok: false, reason: 'prepared-invalid' };
      if (response.regionId !== prepared.scope.regionId || !sameArray(response.lineIds, prepared.resultFull))
        return { ok: false, reason: 'acknowledgement-mismatch' };
      const key = prefix(prepared.scope) + id + ':acknowledged';
      if (this.storage.getItem(key) !== null) return { ok: false, reason: 'acknowledgement-exists' };
      const record: Acknowledgement = { version: 1, kind: 'geometry.line-order-acknowledged', operationId: id,
        scope: prepared.scope, response: { regionId: response.regionId, lineIds: [...response.lineIds] } };
      const raw = JSON.stringify(record);
      if (!bounded(raw)) return { ok: false, reason: 'record-too-large' };
      if (this.inspect(prepared.scope).status !== 'ok') return { ok: false, reason: 'existing-recovery-invalid' };
      const usage = this.usage(prepared.scope);
      if (!usage || usage.keys + 1 > LIMITS.storageKeys || usage.records + 1 > LIMITS.records
        || usage.bytes + new TextEncoder().encode(raw).length > LIMITS.aggregateBytes)
        return { ok: false, reason: 'storage-budget' };
      this.storage.setItem(key, raw);
      if (this.storage.getItem(key) !== raw) return { ok: false, reason: 'write-not-verified' };
      const observed = this.inspect(prepared.scope);
      return observed.status === 'ok' && observed.records.some(entry => entry.operationId === id && entry.state === 'acknowledged')
        ? { ok: true, operationId: id } : { ok: false, reason: 'write-not-verified' };
    } catch { return { ok: false, reason: 'storage-unavailable' }; }
  }

  private usage(scope: GeometryOrderRecoveryScope): { records: number; bytes: number; keys: number } | null {
    if (this.storage === null) return null;
    try {
      const count = this.storage.length, expectedPrefix = prefix(scope), allKeys: string[] = [];
      const matching: { key: string; raw: string }[] = [];
      let bytes = 0;
      for (let index = 0; index < count; index++) {
        const key = this.storage.key(index);
        if (key === null) return null;
        allKeys.push(key);
        if (!key.startsWith(expectedPrefix)) continue;
        const raw = this.storage.getItem(key);
        if (raw === null || !bounded(raw)) return null;
        matching.push({ key, raw });
        if (matching.length > LIMITS.records) return null;
        bytes += new TextEncoder().encode(raw).length;
        if (bytes > LIMITS.aggregateBytes) return null;
      }
      if (this.storage.length !== count || allKeys.some((key, index) => this.storage!.key(index) !== key)
        || matching.some(entry => this.storage!.getItem(entry.key) !== entry.raw)) return null;
      return { records: matching.length, bytes, keys: count };
    } catch { return null; }
  }

  inspect(scope: GeometryOrderRecoveryScope): { readonly status: 'ok' | 'invalid' | 'unavailable'; readonly records: readonly GeometryOrderRecoveryObservation[] } {
    if (this.storage === null || !validScope(scope) || scope.origin !== this.origin) return { status: 'invalid', records: [] };
    try {
      const count = this.storage.length;
      if (!Number.isSafeInteger(count) || count < 0 || count > LIMITS.storageKeys) return { status: 'invalid', records: [] };
      const expectedPrefix = prefix(scope), allKeys: string[] = [];
      const prepared = new Map<string, { key: string; raw: string; value: Prepared }>();
      const acknowledgements = new Map<string, { key: string; raw: string; value: Acknowledgement }>();
      let bytes = 0;
      for (let index = 0; index < count; index++) {
        const key = this.storage.key(index);
        if (key === null) return { status: 'invalid', records: [] };
        allKeys.push(key);
        if (!key.startsWith(expectedPrefix)) continue;
        if (prepared.size + acknowledgements.size >= LIMITS.records) return { status: 'invalid', records: [] };
        const raw = this.storage.getItem(key);
        if (raw === null || !bounded(raw)) return { status: 'invalid', records: [] };
        bytes += new TextEncoder().encode(raw).length;
        if (bytes > LIMITS.aggregateBytes) return { status: 'invalid', records: [] };
        const value = parse(raw);
        if (!value || !sameScope(value.scope, scope)) return { status: 'invalid', records: [] };
        const suffix = value.kind === 'geometry.line-order-prepared' ? ':prepared' : ':acknowledged';
        if (key !== expectedPrefix + value.operationId + suffix) return { status: 'invalid', records: [] };
        if (value.kind === 'geometry.line-order-prepared') {
          if (prepared.has(value.operationId)) return { status: 'invalid', records: [] };
          prepared.set(value.operationId, { key, raw, value });
        } else {
          if (acknowledgements.has(value.operationId)) return { status: 'invalid', records: [] };
          acknowledgements.set(value.operationId, { key, raw, value });
        }
      }
      if (this.storage.length !== count || allKeys.some((key, index) => this.storage!.key(index) !== key))
        return { status: 'invalid', records: [] };
      for (const entry of [...prepared.values(), ...acknowledgements.values()])
        if (this.storage.getItem(entry.key) !== entry.raw) return { status: 'invalid', records: [] };
      const records: GeometryOrderRecoveryObservation[] = [];
      for (const [id, entry] of acknowledgements) {
        const source = prepared.get(id);
        if (!source || !sameArray(entry.value.response.lineIds, source.value.resultFull)
          || entry.value.response.regionId !== source.value.scope.regionId) return { status: 'invalid', records: [] };
      }
      for (const [id, entry] of prepared) {
        const acknowledgement = acknowledgements.get(id)?.value;
        records.push({ operationId: id, state: acknowledgement ? 'acknowledged' : 'prepared', scope: entry.value.scope,
          submitted: entry.value.submitted, expected: entry.value.expected, resultFull: entry.value.resultFull,
          ...(acknowledgement ? { response: acknowledgement.response } : {}) });
      }
      records.sort((a, b) => a.operationId.localeCompare(b.operationId));
      return { status: 'ok', records };
    } catch { return { status: 'unavailable', records: [] }; }
  }
}

function defaultStorage(): GeometryOrderRecoveryStorage | null {
  try { return globalThis.localStorage ?? null; } catch { return null; }
}
