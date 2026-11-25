import type { CaptureDisplayDescriptor, GeometryPoint } from './api-client';
import type { WorkspaceOwner } from './workspace-access-types';

const PREFIX = 'leviathan:line-creation-recovery:v1:';
const RESERVED_LINE_ID = 'x'.repeat(512);
const RESERVED_REGION_ID = 'x'.repeat(512);
const LIMITS = Object.freeze({
  recordBytes: 64 * 1024,
  aggregateBytes: 1024 * 1024,
  records: 128,
  storageKeys: 2048,
  points: 1024,
  ids: 4096,
});
type Checksum = { readonly algorithm: string; readonly digest: string };

export interface LineCreationRecoveryGeometry {
  readonly polygon: readonly GeometryPoint[];
  readonly baseline: readonly GeometryPoint[];
}

export interface LineCreationRecoveryExpected {
  readonly lineIds: readonly string[];
  readonly regionIds: readonly string[];
}

export interface LineCreationRecoveryResponse extends LineCreationRecoveryGeometry {
  readonly lineId: string;
  readonly regionId: string | null;
  readonly frameRef: string;
}

export interface LineCreationRecoveryScope extends WorkspaceOwner {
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
  /** The original association only; a null scope may acknowledge a newly generated region. */
  readonly regionId: string | null;
}

export interface LineCreationRecoveryObservation {
  readonly operationId: string;
  readonly state: 'prepared' | 'acknowledged';
  readonly scope: LineCreationRecoveryScope;
  readonly submitted: LineCreationRecoveryGeometry;
  readonly expected: LineCreationRecoveryExpected;
  readonly response?: LineCreationRecoveryResponse;
}

export type LineCreationRecoveryResult =
  | { readonly ok: true; readonly operationId: string }
  | { readonly ok: false; readonly reason: string };

export interface LineCreationRecoveryStorage {
  readonly length: number;
  key(index: number): string | null;
  getItem(key: string): string | null;
  setItem(key: string, value: string): void;
}

interface Prepared {
  readonly version: 1;
  readonly kind: 'line-creation-prepared';
  readonly operationId: string;
  readonly scope: LineCreationRecoveryScope;
  readonly submitted: LineCreationRecoveryGeometry;
  readonly expected: LineCreationRecoveryExpected;
}

interface Acknowledgement {
  readonly version: 1;
  readonly kind: 'line-creation-acknowledged';
  readonly operationId: string;
  readonly scope: LineCreationRecoveryScope;
  readonly response: LineCreationRecoveryResponse;
}

interface StoredRecord {
  readonly key: string;
  readonly raw: string;
  readonly value: Prepared | Acknowledgement;
}

type ScopeScan =
  | {
      readonly status: 'ok';
      readonly prepared: Map<string, StoredRecord>;
      readonly acknowledgements: Map<string, StoredRecord>;
      readonly bytes: number;
      readonly storageKeys: number;
      readonly operationCollision: boolean;
    }
  | { readonly status: 'invalid'; readonly reason: 'invalid' | 'storage-budget' }
  | { readonly status: 'unavailable' };

type PreparedLookup =
  | { readonly status: 'found'; readonly record: StoredRecord; readonly prepared: Prepared }
  | { readonly status: 'missing' | 'invalid' | 'ambiguous' | 'acknowledged' | 'budget' | 'changed' }
  | { readonly status: 'unavailable' };

function object(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function keys(value: Record<string, unknown>, expected: readonly string[]): boolean {
  const actual = Object.keys(value).sort();
  const ordered = [...expected].sort();
  return actual.length === ordered.length && actual.every((key, index) => key === ordered[index]);
}

function text(value: unknown, max = 512): value is string {
  return typeof value === 'string' && value.length > 0 && value.length <= max && value === value.trim()
    && !/[\u0000-\u001f\u007f-\u009f]/.test(value);
}

function id(value: unknown, max = 512): value is string {
  return text(value, max) && !/\s/u.test(value);
}

function responseId(value: unknown, prefix: 'ln' | 'reg'): value is string {
  return typeof value === 'string' && new RegExp(`^${prefix}-[A-Za-z0-9_.:-]{1,63}$`).test(value);
}

function operationId(value: unknown): value is string {
  return typeof value === 'string' && /^[a-zA-Z0-9_-]{1,128}$/.test(value);
}

function checksum(value: unknown, sha256Only = false): value is Checksum {
  return object(value) && keys(value, ['algorithm', 'digest']) && text(value['algorithm'], 64)
    && (!sha256Only || value['algorithm'] === 'sha256') && text(value['digest'], 512);
}

function coordinate(value: unknown): value is number {
  return typeof value === 'number' && Number.isFinite(value) && !Object.is(value, -0);
}

function points(value: unknown): value is readonly GeometryPoint[] {
  if (!Array.isArray(value) || value.length > LIMITS.points) return false;
  for (let index = 0; index < value.length; index++) {
    if (!Object.hasOwn(value, index)) return false;
    const point: unknown = value[index];
    if (!object(point) || !keys(point, ['x', 'y']) || !coordinate(point['x']) || !coordinate(point['y'])) return false;
  }
  return true;
}

function geometry(value: unknown): value is LineCreationRecoveryGeometry {
  return object(value) && keys(value, ['polygon', 'baseline'])
    && points(value['polygon']) && points(value['baseline']);
}

function ids(value: unknown): value is readonly string[] {
  if (!Array.isArray(value) || value.length > LIMITS.ids) return false;
  const seen = new Set<string>();
  for (let index = 0; index < value.length; index++) {
    if (!Object.hasOwn(value, index) || !id(value[index]) || seen.has(value[index])) return false;
    seen.add(value[index]);
  }
  return true;
}

function expectedIds(value: unknown): value is LineCreationRecoveryExpected {
  return object(value) && keys(value, ['lineIds', 'regionIds'])
    && ids(value['lineIds']) && ids(value['regionIds']);
}

function response(value: unknown): value is LineCreationRecoveryResponse {
  return object(value) && keys(value, ['lineId', 'regionId', 'frameRef', 'polygon', 'baseline'])
    && responseId(value['lineId'], 'ln') && (value['regionId'] === null || responseId(value['regionId'], 'reg'))
    && id(value['frameRef']) && points(value['polygon']) && points(value['baseline']);
}

function samePoints(a: readonly GeometryPoint[], b: readonly GeometryPoint[]): boolean {
  return a.length === b.length && a.every((point, index) => point.x === b[index].x && point.y === b[index].y);
}

function sameGeometry(a: LineCreationRecoveryGeometry, b: LineCreationRecoveryGeometry): boolean {
  return samePoints(a.polygon, b.polygon) && samePoints(a.baseline, b.baseline);
}

function scopeArray(scope: LineCreationRecoveryScope): readonly unknown[] {
  return [scope.origin, scope.area, scope.workspaceNamespace, scope.accountId, scope.projectId, scope.surfaceId,
    scope.captureId, scope.frameRef, scope.sourceWidth, scope.sourceHeight,
    scope.recordedSourceChecksum.algorithm, scope.recordedSourceChecksum.digest,
    scope.observedSourceChecksum.algorithm, scope.observedSourceChecksum.digest,
    scope.derivativeId, scope.displayChecksum.algorithm, scope.displayChecksum.digest, scope.regionId];
}

function validScope(value: unknown): value is LineCreationRecoveryScope {
  if (!object(value) || !keys(value, ['origin', 'area', 'workspaceNamespace', 'accountId', 'projectId', 'surfaceId',
    'captureId', 'frameRef', 'sourceWidth', 'sourceHeight', 'recordedSourceChecksum', 'observedSourceChecksum',
    'derivativeId', 'displayChecksum', 'regionId'])) return false;
  return text(value['origin'], 1024) && value['area'] === 'localStorage'
    && id(value['workspaceNamespace'], 256) && id(value['accountId'], 256) && id(value['projectId']) && id(value['surfaceId'])
    && id(value['captureId']) && id(value['frameRef'])
    && typeof value['sourceWidth'] === 'number' && Number.isSafeInteger(value['sourceWidth']) && value['sourceWidth'] > 0
    && typeof value['sourceHeight'] === 'number' && Number.isSafeInteger(value['sourceHeight']) && value['sourceHeight'] > 0
    && checksum(value['recordedSourceChecksum']) && checksum(value['observedSourceChecksum'], true)
    && id(value['derivativeId']) && checksum(value['displayChecksum'], true)
    && (value['regionId'] === null || id(value['regionId']));
}

function sameScope(a: LineCreationRecoveryScope, b: LineCreationRecoveryScope): boolean {
  return JSON.stringify(scopeArray(a)) === JSON.stringify(scopeArray(b));
}

function prefix(scope: LineCreationRecoveryScope): string {
  return PREFIX + encodeURIComponent(JSON.stringify(scopeArray(scope))) + ':';
}

function byteLength(raw: string): number {
  return new TextEncoder().encode(raw).length;
}

function bounded(raw: string): boolean {
  return raw.length <= LIMITS.recordBytes && byteLength(raw) <= LIMITS.recordBytes;
}

function parse(raw: string): Prepared | Acknowledgement | null {
  if (!bounded(raw)) return null;
  let value: unknown;
  try { value = JSON.parse(raw); } catch { return null; }
  if (!object(value) || value['version'] !== 1 || !operationId(value['operationId']) || !validScope(value['scope'])) return null;
  if (value['kind'] === 'line-creation-prepared') {
    if (!keys(value, ['version', 'kind', 'operationId', 'scope', 'submitted', 'expected'])
      || !geometry(value['submitted']) || !expectedIds(value['expected'])) return null;
    return value as unknown as Prepared;
  }
  if (value['kind'] === 'line-creation-acknowledged') {
    if (!keys(value, ['version', 'kind', 'operationId', 'scope', 'response']) || !response(value['response'])) return null;
    return value as unknown as Acknowledgement;
  }
  return null;
}

function acknowledgementMatches(prepared: Prepared, value: LineCreationRecoveryResponse): boolean {
  if (value.frameRef !== prepared.scope.frameRef || prepared.expected.lineIds.includes(value.lineId)
    || !sameGeometry(value, prepared.submitted)) return false;
  if (prepared.scope.regionId !== null) return value.regionId === prepared.scope.regionId;
  return value.regionId === null || !prepared.expected.regionIds.includes(value.regionId);
}

function copyScope(scope: LineCreationRecoveryScope): LineCreationRecoveryScope {
  return { origin: scope.origin, area: 'localStorage', workspaceNamespace: scope.workspaceNamespace,
    accountId: scope.accountId, projectId: scope.projectId, surfaceId: scope.surfaceId,
    captureId: scope.captureId, frameRef: scope.frameRef, sourceWidth: scope.sourceWidth,
    sourceHeight: scope.sourceHeight, recordedSourceChecksum: { ...scope.recordedSourceChecksum },
    observedSourceChecksum: { ...scope.observedSourceChecksum }, derivativeId: scope.derivativeId,
    displayChecksum: { ...scope.displayChecksum }, regionId: scope.regionId };
}

function copyPoints(value: readonly GeometryPoint[]): readonly GeometryPoint[] {
  const copied: GeometryPoint[] = [];
  for (let index = 0; index < value.length; index++) {
    const point = value[index];
    copied.push({ x: point.x, y: point.y });
  }
  return copied;
}

function copyGeometry(value: LineCreationRecoveryGeometry): LineCreationRecoveryGeometry {
  return { polygon: copyPoints(value.polygon), baseline: copyPoints(value.baseline) };
}

function copyIds(value: readonly string[]): readonly string[] {
  const copied: string[] = [];
  for (let index = 0; index < value.length; index++) copied.push(value[index]);
  return copied;
}

function copyExpected(value: LineCreationRecoveryExpected): LineCreationRecoveryExpected {
  return { lineIds: copyIds(value.lineIds), regionIds: copyIds(value.regionIds) };
}

function copyResponse(value: LineCreationRecoveryResponse): LineCreationRecoveryResponse {
  return { lineId: value.lineId, regionId: value.regionId, frameRef: value.frameRef, ...copyGeometry(value) };
}

function operationSuffix(key: string, value: string): 'prepared' | 'acknowledged' | null {
  if (!key.startsWith(PREFIX)) return null;
  if (key.endsWith(':' + value + ':prepared')) return 'prepared';
  if (key.endsWith(':' + value + ':acknowledged')) return 'acknowledged';
  return null;
}

/** Append-only line/frame-scoped creation evidence. Never authorizes replay. */
export class LineCreationRecoveryStore {
  constructor(private readonly storage: LineCreationRecoveryStorage | null = defaultStorage(),
    private readonly origin: string = defaultOrigin()) {}

  scope(owner: WorkspaceOwner | null, display: CaptureDisplayDescriptor, regionId: string | null): LineCreationRecoveryScope | null {
    if (!owner || !object(display)) return null;
    const candidate: unknown = { ...owner, origin: this.origin, area: 'localStorage',
      projectId: display.projectId, surfaceId: display.surfaceId, captureId: display.captureId,
      frameRef: display.sourceFrameRef, sourceWidth: display.sourceWidth, sourceHeight: display.sourceHeight,
      recordedSourceChecksum: display.recordedSourceChecksum, observedSourceChecksum: display.observedSourceChecksum,
      derivativeId: display.derivativeId, displayChecksum: display.displayChecksum, regionId };
    return validScope(candidate) ? copyScope(candidate) : null;
  }

  prepare(scope: LineCreationRecoveryScope, submitted: LineCreationRecoveryGeometry,
    expected: LineCreationRecoveryExpected, createOperationId: () => string = () => globalThis.crypto.randomUUID()): LineCreationRecoveryResult {
    if (this.storage === null) return { ok: false, reason: 'storage-unavailable' };
    if (!validScope(scope) || scope.origin !== this.origin || !geometry(submitted) || !expectedIds(expected))
      return { ok: false, reason: 'scope-or-geometry-invalid' };
    let value: string;
    try { value = createOperationId(); } catch { return { ok: false, reason: 'operation-id-unavailable' }; }
    if (!operationId(value)) return { ok: false, reason: 'operation-id-unavailable' };
    const key = prefix(scope) + value + ':prepared';
    const preparedScope = copyScope(scope), preparedGeometry = copyGeometry(submitted);
    const record: Prepared = { version: 1, kind: 'line-creation-prepared', operationId: value,
      scope: preparedScope, submitted: preparedGeometry, expected: copyExpected(expected) };
    const raw = JSON.stringify(record);
    const acknowledgementRaw = JSON.stringify({ version: 1, kind: 'line-creation-acknowledged', operationId: value,
      scope: preparedScope, response: { lineId: RESERVED_LINE_ID,
        regionId: scope.regionId ?? RESERVED_REGION_ID, frameRef: scope.frameRef,
        ...preparedGeometry } } satisfies Acknowledgement);
    if (!bounded(raw) || !bounded(acknowledgementRaw)) return { ok: false, reason: 'record-too-large' };
    const existing = this.scan(scope, value);
    if (existing.status === 'unavailable') return { ok: false, reason: 'storage-unavailable' };
    if (existing.status === 'invalid')
      return { ok: false, reason: existing.reason === 'storage-budget' ? 'storage-budget' : 'existing-recovery-invalid' };
    if (existing.operationCollision) return { ok: false, reason: 'operation-id-collision' };
    if (existing.prepared.size + existing.acknowledgements.size + 2 > LIMITS.records
      || existing.storageKeys + 2 > LIMITS.storageKeys
      || existing.bytes + byteLength(raw) + byteLength(acknowledgementRaw) > LIMITS.aggregateBytes)
      return { ok: false, reason: 'storage-budget' };
    return this.append(key, raw, value, 'operation-id-collision', scope, 'prepared');
  }

  acknowledge(value: string, submittedResponse: LineCreationRecoveryResponse): LineCreationRecoveryResult {
    if (this.storage === null || !operationId(value) || !response(submittedResponse))
      return { ok: false, reason: 'acknowledgement-invalid' };
    const lookup = this.findPrepared(value);
    if (lookup.status === 'unavailable') return { ok: false, reason: 'storage-unavailable' };
    if (lookup.status === 'budget') return { ok: false, reason: 'storage-budget' };
    if (lookup.status === 'changed') return { ok: false, reason: 'storage-changed' };
    if (lookup.status === 'missing') return { ok: false, reason: 'prepared-missing' };
    if (lookup.status === 'ambiguous') return { ok: false, reason: 'operation-ambiguous' };
    if (lookup.status === 'acknowledged') return { ok: false, reason: 'acknowledgement-exists' };
    if (lookup.status === 'invalid') return { ok: false, reason: 'prepared-invalid' };
    if (lookup.status !== 'found') return { ok: false, reason: 'prepared-invalid' };
    const prepared = lookup.prepared;
    if (!acknowledgementMatches(prepared, submittedResponse))
      return { ok: false, reason: 'acknowledgement-mismatch' };
    const key = prefix(prepared.scope) + value + ':acknowledged';
    const record: Acknowledgement = { version: 1, kind: 'line-creation-acknowledged', operationId: value,
      scope: copyScope(prepared.scope), response: copyResponse(submittedResponse) };
    const raw = JSON.stringify(record);
    if (!bounded(raw)) return { ok: false, reason: 'record-too-large' };
    const existing = this.scan(prepared.scope);
    if (existing.status === 'unavailable') return { ok: false, reason: 'storage-unavailable' };
    if (existing.status === 'invalid')
      return { ok: false, reason: existing.reason === 'storage-budget' ? 'storage-budget' : 'existing-recovery-invalid' };
    if (existing.prepared.get(value)?.raw !== lookup.record.raw)
      return { ok: false, reason: 'storage-changed' };
    if (existing.acknowledgements.has(value)) return { ok: false, reason: 'acknowledgement-exists' };
    if (existing.prepared.size + existing.acknowledgements.size + 1 > LIMITS.records
      || existing.storageKeys + 1 > LIMITS.storageKeys
      || existing.bytes + byteLength(raw) > LIMITS.aggregateBytes) return { ok: false, reason: 'storage-budget' };
    return this.append(key, raw, value, 'acknowledgement-exists', prepared.scope, 'acknowledged', lookup.record);
  }

  inspect(scope: LineCreationRecoveryScope): { readonly status: 'ok' | 'invalid' | 'unavailable'; readonly records: readonly LineCreationRecoveryObservation[] } {
    if (this.storage === null || !validScope(scope) || scope.origin !== this.origin)
      return { status: 'invalid', records: [] };
    const scanned = this.scan(scope);
    if (scanned.status !== 'ok') return { status: scanned.status, records: [] };
    const records: LineCreationRecoveryObservation[] = [];
    for (const [operationId, entry] of scanned.prepared) {
      const prepared = entry.value as Prepared;
      const acknowledgement = scanned.acknowledgements.get(operationId)?.value as Acknowledgement | undefined;
      records.push({ operationId, state: acknowledgement ? 'acknowledged' : 'prepared', scope: prepared.scope,
        submitted: prepared.submitted, expected: prepared.expected,
        ...(acknowledgement ? { response: acknowledgement.response } : {}) });
    }
    records.sort((a, b) => a.operationId.localeCompare(b.operationId));
    return { status: 'ok', records };
  }

  private append(key: string, raw: string, operationId: string, collisionReason: string,
    scope: LineCreationRecoveryScope, state: 'prepared' | 'acknowledged', unchanged?: StoredRecord): LineCreationRecoveryResult {
    try {
      if (this.storage!.getItem(key) !== null) return { ok: false, reason: collisionReason };
      if (unchanged !== undefined && this.storage!.getItem(unchanged.key) !== unchanged.raw)
        return { ok: false, reason: 'storage-changed' };
      this.storage!.setItem(key, raw);
      if (this.storage!.getItem(key) !== raw) return { ok: false, reason: 'write-not-verified' };
      const observed = this.inspect(scope);
      return observed.status === 'ok' && observed.records.some(entry => entry.operationId === operationId && entry.state === state)
        ? { ok: true, operationId } : { ok: false, reason: 'write-not-verified' };
    } catch { return { ok: false, reason: 'storage-unavailable' }; }
  }

  private findPrepared(value: string): PreparedLookup {
    if (this.storage === null) return { status: 'unavailable' };
    try {
      const count = this.storage.length;
      if (!Number.isSafeInteger(count) || count < 0 || count + 1 > LIMITS.storageKeys) return { status: 'budget' };
      const allKeys: string[] = [];
      const preparedKeys: string[] = [];
      let acknowledgementCount = 0;
      for (let index = 0; index < count; index++) {
        const key = this.storage.key(index);
        if (typeof key !== 'string') return { status: 'changed' };
        allKeys.push(key);
        const suffix = operationSuffix(key, value);
        if (suffix === 'prepared') preparedKeys.push(key);
        if (suffix === 'acknowledged') acknowledgementCount++;
      }
      if (this.storage.length !== count || allKeys.some((key, index) => this.storage!.key(index) !== key))
        return { status: 'changed' };
      if (preparedKeys.length === 0) return { status: 'missing' };
      if (preparedKeys.length !== 1) return { status: 'ambiguous' };
      const key = preparedKeys[0];
      if (acknowledgementCount > 0) return { status: 'acknowledged' };
      const raw = this.storage.getItem(key);
      if (raw === null) return { status: 'changed' };
      if (this.storage.getItem(key) !== raw) return { status: 'changed' };
      const parsed = parse(raw);
      if (parsed?.kind !== 'line-creation-prepared' || parsed.operationId !== value
        || parsed.scope.origin !== this.origin || key !== prefix(parsed.scope) + value + ':prepared')
        return { status: 'invalid' };
      return { status: 'found', record: { key, raw, value: parsed }, prepared: parsed };
    } catch { return { status: 'unavailable' }; }
  }

  private scan(scope: LineCreationRecoveryScope, operationId?: string): ScopeScan {
    if (this.storage === null) return { status: 'unavailable' };
    try {
      const count = this.storage.length;
      if (!Number.isSafeInteger(count) || count < 0 || count > LIMITS.storageKeys)
        return { status: 'invalid', reason: 'storage-budget' };
      const expectedPrefix = prefix(scope), allKeys: string[] = [];
      const matching: { readonly key: string; readonly raw: string }[] = [];
      let bytes = 0, operationCollision = false;
      for (let index = 0; index < count; index++) {
        const key = this.storage.key(index);
        if (typeof key !== 'string') return { status: 'invalid', reason: 'invalid' };
        allKeys.push(key);
        if (operationId !== undefined && operationSuffix(key, operationId) !== null) operationCollision = true;
        if (!key.startsWith(expectedPrefix)) continue;
        if (matching.length >= LIMITS.records) return { status: 'invalid', reason: 'storage-budget' };
        const raw = this.storage.getItem(key);
        if (typeof raw !== 'string' || !bounded(raw)) return { status: 'invalid', reason: 'invalid' };
        matching.push({ key, raw });
        bytes += byteLength(raw);
        if (bytes > LIMITS.aggregateBytes) return { status: 'invalid', reason: 'storage-budget' };
      }
      if (this.storage.length !== count || allKeys.some((key, index) => this.storage!.key(index) !== key))
        return { status: 'invalid', reason: 'invalid' };
      for (const entry of matching) if (this.storage.getItem(entry.key) !== entry.raw)
        return { status: 'invalid', reason: 'invalid' };
      const prepared = new Map<string, StoredRecord>(), acknowledgements = new Map<string, StoredRecord>();
      for (const entry of matching) {
        const value = parse(entry.raw);
        if (!value || !sameScope(value.scope, scope)) return { status: 'invalid', reason: 'invalid' };
        const suffix = value.kind === 'line-creation-prepared' ? ':prepared' : ':acknowledged';
        if (entry.key !== expectedPrefix + value.operationId + suffix) return { status: 'invalid', reason: 'invalid' };
        const target = value.kind === 'line-creation-prepared' ? prepared : acknowledgements;
        if (target.has(value.operationId)) return { status: 'invalid', reason: 'invalid' };
        target.set(value.operationId, { ...entry, value });
      }
      for (const [operationId, entry] of acknowledgements) {
        const source = prepared.get(operationId)?.value as Prepared | undefined;
        if (!source || !acknowledgementMatches(source, (entry.value as Acknowledgement).response))
          return { status: 'invalid', reason: 'invalid' };
      }
      return { status: 'ok', prepared, acknowledgements, bytes, storageKeys: count, operationCollision };
    } catch { return { status: 'unavailable' }; }
  }
}

function defaultOrigin(): string {
  try { return globalThis.location?.origin ?? 'memory'; } catch { return 'memory'; }
}

function defaultStorage(): LineCreationRecoveryStorage | null {
  try { return globalThis.localStorage ?? null; } catch { return null; }
}
