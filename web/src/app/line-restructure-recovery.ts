import type { CaptureDisplayDescriptor, GeometryPoint } from './api-client';
import type { WorkspaceOwner } from './workspace-access-types';

const PREFIX = 'leviathan:line-restructure-recovery:v1:';
const MAX_SPLIT_LINE_ID = 'ln-' + 'x'.repeat(63);
const OTHER_MAX_SPLIT_LINE_ID = 'ln-' + 'y'.repeat(63);
const LIMITS = Object.freeze({
  recordBytes: 64 * 1024,
  aggregateBytes: 1024 * 1024,
  records: 128,
  storageKeys: 2048,
  points: 1024,
  ids: 4096,
});
type Checksum = { readonly algorithm: string; readonly digest: string };

export interface LineRestructureRecoveryGeometry {
  readonly polygon: readonly GeometryPoint[];
  readonly baseline: readonly GeometryPoint[];
}

export type LineRestructureRecoverySubmission =
  | {
      readonly kind: 'split';
      readonly lineId: string;
      readonly geometry: LineRestructureRecoveryGeometry;
      readonly splitY: number;
    }
  | {
      readonly kind: 'merge';
      readonly firstLineId: string;
      readonly secondLineId: string;
      readonly firstGeometry: LineRestructureRecoveryGeometry;
      readonly secondGeometry: LineRestructureRecoveryGeometry;
    };

export type LineRestructureRecoveryResponse =
  | { readonly kind: 'split'; readonly topLineId: string; readonly bottomLineId: string }
  | { readonly kind: 'merge'; readonly lineId: string };

export interface LineRestructureRecoveryScope extends WorkspaceOwner {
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
}

export interface LineRestructureRecoveryObservation {
  readonly operationId: string;
  readonly state: 'prepared' | 'acknowledged';
  readonly scope: LineRestructureRecoveryScope;
  readonly submitted: LineRestructureRecoverySubmission;
  readonly expectedLineIds: readonly string[];
  readonly response?: LineRestructureRecoveryResponse;
}

export type LineRestructureRecoveryResult =
  | { readonly ok: true; readonly operationId: string }
  | { readonly ok: false; readonly reason: string };

export interface LineRestructureRecoveryStorage {
  readonly length: number;
  key(index: number): string | null;
  getItem(key: string): string | null;
  setItem(key: string, value: string): void;
}

interface Prepared {
  readonly version: 1;
  readonly kind: 'line-restructure-prepared';
  readonly operationId: string;
  readonly scope: LineRestructureRecoveryScope;
  readonly submitted: LineRestructureRecoverySubmission;
  readonly expectedLineIds: readonly string[];
}

interface Acknowledgement {
  readonly version: 1;
  readonly kind: 'line-restructure-acknowledged';
  readonly operationId: string;
  readonly scope: LineRestructureRecoveryScope;
  readonly response: LineRestructureRecoveryResponse;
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

function lineId(value: unknown): value is string {
  if (typeof value !== 'string' || value === 'ln-') return false;
  return (/^ln-[A-Za-z0-9_.:-]{1,63}$/u.test(value) || /^ln[A-Za-z0-9_.:-]{1,63}$/u.test(value)) && !/\s/u.test(value);
}

function newLineId(value: unknown): value is string {
  return typeof value === 'string' && /^ln-[A-Za-z0-9_.:-]{1,63}$/u.test(value) && !/\s/u.test(value);
}

function operationId(value: unknown): value is string {
  return typeof value === 'string' && /^[a-zA-Z0-9_-]{1,128}$/u.test(value) && !/\s/u.test(value);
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

function geometry(value: unknown): value is LineRestructureRecoveryGeometry {
  return object(value) && keys(value, ['polygon', 'baseline'])
    && points(value['polygon']) && points(value['baseline']);
}

function expectedIds(value: unknown): value is readonly string[] {
  if (!Array.isArray(value) || value.length > LIMITS.ids) return false;
  const seen = new Set<string>();
  for (let index = 0; index < value.length; index++) {
    if (!Object.hasOwn(value, index) || !lineId(value[index]) || seen.has(value[index])) return false;
    seen.add(value[index]);
  }
  return true;
}

function submission(value: unknown): value is LineRestructureRecoverySubmission {
  if (!object(value)) return false;
  if (value['kind'] === 'split') {
    return keys(value, ['kind', 'lineId', 'geometry', 'splitY']) && lineId(value['lineId'])
      && geometry(value['geometry']) && coordinate(value['splitY']);
  }
  if (value['kind'] === 'merge') {
    return keys(value, ['kind', 'firstLineId', 'secondLineId', 'firstGeometry', 'secondGeometry'])
      && lineId(value['firstLineId']) && lineId(value['secondLineId'])
      && value['firstLineId'] !== value['secondLineId']
      && geometry(value['firstGeometry']) && geometry(value['secondGeometry']);
  }
  return false;
}

function submissionMatchesExpected(
  value: LineRestructureRecoverySubmission,
  expected: readonly string[],
): boolean {
  if (value.kind === 'split') return expected.includes(value.lineId);
  return value.firstLineId !== value.secondLineId && expected.includes(value.firstLineId)
    && expected.includes(value.secondLineId);
}

function response(value: unknown): value is LineRestructureRecoveryResponse {
  if (!object(value)) return false;
  if (value['kind'] === 'split') {
    return keys(value, ['kind', 'topLineId', 'bottomLineId']) && newLineId(value['topLineId'])
      && newLineId(value['bottomLineId']) && value['topLineId'] !== value['bottomLineId'];
  }
  if (value['kind'] === 'merge') {
    return keys(value, ['kind', 'lineId']) && lineId(value['lineId']);
  }
  return false;
}

function samePoints(a: readonly GeometryPoint[], b: readonly GeometryPoint[]): boolean {
  return a.length === b.length && a.every((point, index) => point.x === b[index].x && point.y === b[index].y);
}

function sameGeometry(a: LineRestructureRecoveryGeometry, b: LineRestructureRecoveryGeometry): boolean {
  return samePoints(a.polygon, b.polygon) && samePoints(a.baseline, b.baseline);
}

function sameIds(a: readonly string[], b: readonly string[]): boolean {
  return a.length === b.length && a.every((value, index) => value === b[index]);
}

function sameSubmission(a: LineRestructureRecoverySubmission, b: LineRestructureRecoverySubmission): boolean {
  if (a.kind !== b.kind) return false;
  if (a.kind === 'split') {
    return b.kind === 'split' && a.lineId === b.lineId && a.splitY === b.splitY && sameGeometry(a.geometry, b.geometry);
  }
  return b.kind === 'merge' && a.firstLineId === b.firstLineId && a.secondLineId === b.secondLineId
    && sameGeometry(a.firstGeometry, b.firstGeometry) && sameGeometry(a.secondGeometry, b.secondGeometry);
}

function sameResponse(a: LineRestructureRecoveryResponse, b: LineRestructureRecoveryResponse): boolean {
  if (a.kind !== b.kind) return false;
  return a.kind === 'split'
    ? b.kind === 'split' && a.topLineId === b.topLineId && a.bottomLineId === b.bottomLineId
    : b.kind === 'merge' && a.lineId === b.lineId;
}

function scopeArray(scope: LineRestructureRecoveryScope): readonly unknown[] {
  return [scope.origin, scope.area, scope.workspaceNamespace, scope.accountId, scope.projectId, scope.surfaceId,
    scope.captureId, scope.frameRef, scope.sourceWidth, scope.sourceHeight,
    scope.recordedSourceChecksum.algorithm, scope.recordedSourceChecksum.digest,
    scope.observedSourceChecksum.algorithm, scope.observedSourceChecksum.digest,
    scope.derivativeId, scope.displayChecksum.algorithm, scope.displayChecksum.digest];
}

function validScope(value: unknown): value is LineRestructureRecoveryScope {
  if (!object(value) || !keys(value, ['origin', 'area', 'workspaceNamespace', 'accountId', 'projectId', 'surfaceId',
    'captureId', 'frameRef', 'sourceWidth', 'sourceHeight', 'recordedSourceChecksum', 'observedSourceChecksum',
    'derivativeId', 'displayChecksum'])) return false;
  return text(value['origin'], 1024) && value['area'] === 'localStorage'
    && id(value['workspaceNamespace'], 256) && id(value['accountId'], 256) && id(value['projectId']) && id(value['surfaceId'])
    && id(value['captureId']) && id(value['frameRef'])
    && typeof value['sourceWidth'] === 'number' && Number.isSafeInteger(value['sourceWidth']) && value['sourceWidth'] > 0
    && typeof value['sourceHeight'] === 'number' && Number.isSafeInteger(value['sourceHeight']) && value['sourceHeight'] > 0
    && checksum(value['recordedSourceChecksum']) && checksum(value['observedSourceChecksum'], true)
    && id(value['derivativeId']) && checksum(value['displayChecksum'], true);
}

function sameScope(a: LineRestructureRecoveryScope, b: LineRestructureRecoveryScope): boolean {
  return JSON.stringify(scopeArray(a)) === JSON.stringify(scopeArray(b));
}

function prefix(scope: LineRestructureRecoveryScope): string {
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
  if (value['kind'] === 'line-restructure-prepared') {
    if (!keys(value, ['version', 'kind', 'operationId', 'scope', 'submitted', 'expectedLineIds'])
      || !expectedIds(value['expectedLineIds']) || !submission(value['submitted'])
      || !submissionMatchesExpected(value['submitted'], value['expectedLineIds'])) return null;
    return value as unknown as Prepared;
  }
  if (value['kind'] === 'line-restructure-acknowledged') {
    if (!keys(value, ['version', 'kind', 'operationId', 'scope', 'response']) || !response(value['response'])) return null;
    return value as unknown as Acknowledgement;
  }
  return null;
}

function acknowledgementMatches(prepared: Prepared, value: LineRestructureRecoveryResponse): boolean {
  if (value.kind !== prepared.submitted.kind) return false;
  if (prepared.submitted.kind === 'split') {
    return value.kind === 'split' && value.topLineId !== value.bottomLineId
      && !prepared.expectedLineIds.includes(value.topLineId)
      && !prepared.expectedLineIds.includes(value.bottomLineId);
  }
  return value.kind === 'merge' && value.lineId === prepared.submitted.firstLineId;
}

function copyScope(scope: LineRestructureRecoveryScope): LineRestructureRecoveryScope {
  return { origin: scope.origin, area: 'localStorage', workspaceNamespace: scope.workspaceNamespace,
    accountId: scope.accountId, projectId: scope.projectId, surfaceId: scope.surfaceId,
    captureId: scope.captureId, frameRef: scope.frameRef, sourceWidth: scope.sourceWidth,
    sourceHeight: scope.sourceHeight, recordedSourceChecksum: { ...scope.recordedSourceChecksum },
    observedSourceChecksum: { ...scope.observedSourceChecksum }, derivativeId: scope.derivativeId,
    displayChecksum: { ...scope.displayChecksum } };
}

function copyPoints(value: readonly GeometryPoint[]): readonly GeometryPoint[] {
  const copied: GeometryPoint[] = [];
  for (let index = 0; index < value.length; index++) {
    const point = value[index];
    copied.push({ x: point.x, y: point.y });
  }
  return copied;
}

function copyGeometry(value: LineRestructureRecoveryGeometry): LineRestructureRecoveryGeometry {
  return { polygon: copyPoints(value.polygon), baseline: copyPoints(value.baseline) };
}

function copySubmission(value: LineRestructureRecoverySubmission): LineRestructureRecoverySubmission {
  if (value.kind === 'split') {
    return { kind: 'split', lineId: value.lineId, geometry: copyGeometry(value.geometry), splitY: value.splitY };
  }
  return { kind: 'merge', firstLineId: value.firstLineId, secondLineId: value.secondLineId,
    firstGeometry: copyGeometry(value.firstGeometry), secondGeometry: copyGeometry(value.secondGeometry) };
}

function copyIds(value: readonly string[]): readonly string[] {
  const copied: string[] = [];
  for (let index = 0; index < value.length; index++) copied.push(value[index]);
  return copied;
}

function copyResponse(value: LineRestructureRecoveryResponse): LineRestructureRecoveryResponse {
  return value.kind === 'split'
    ? { kind: 'split', topLineId: value.topLineId, bottomLineId: value.bottomLineId }
    : { kind: 'merge', lineId: value.lineId };
}

function operationSuffix(key: string, value: string): 'prepared' | 'acknowledged' | null {
  if (!key.startsWith(PREFIX)) return null;
  if (key.endsWith(':' + value + ':prepared')) return 'prepared';
  if (key.endsWith(':' + value + ':acknowledged')) return 'acknowledged';
  return null;
}

function anticipatedResponse(
  submission: LineRestructureRecoverySubmission,
): LineRestructureRecoveryResponse {
  return submission.kind === 'split'
    ? { kind: 'split', topLineId: MAX_SPLIT_LINE_ID, bottomLineId: OTHER_MAX_SPLIT_LINE_ID }
    : { kind: 'merge', lineId: submission.firstLineId };
}

/** Append-only frame-scoped restructure evidence. It never authorizes replay. */
export class LineRestructureRecoveryStore {
  constructor(private readonly storage: LineRestructureRecoveryStorage | null = defaultStorage(),
    private readonly origin: string = defaultOrigin()) {}

  scope(owner: WorkspaceOwner | null, display: CaptureDisplayDescriptor): LineRestructureRecoveryScope | null {
    if (!owner || !object(display)) return null;
    const candidate: unknown = { ...owner, origin: this.origin, area: 'localStorage',
      projectId: display.projectId, surfaceId: display.surfaceId, captureId: display.captureId,
      frameRef: display.sourceFrameRef, sourceWidth: display.sourceWidth, sourceHeight: display.sourceHeight,
      recordedSourceChecksum: display.recordedSourceChecksum, observedSourceChecksum: display.observedSourceChecksum,
      derivativeId: display.derivativeId, displayChecksum: display.displayChecksum };
    return validScope(candidate) ? copyScope(candidate) : null;
  }

  prepare(scope: LineRestructureRecoveryScope, submitted: LineRestructureRecoverySubmission,
    expectedLineIds: readonly string[], createOperationId: () => string = () => globalThis.crypto.randomUUID()): LineRestructureRecoveryResult {
    if (this.storage === null) return { ok: false, reason: 'storage-unavailable' };
    if (!validScope(scope) || scope.origin !== this.origin || !submission(submitted) || !expectedIds(expectedLineIds)
      || !submissionMatchesExpected(submitted, expectedLineIds)) return { ok: false, reason: 'scope-or-submission-invalid' };
    let value: string;
    try { value = createOperationId(); } catch { return { ok: false, reason: 'operation-id-unavailable' }; }
    if (!operationId(value)) return { ok: false, reason: 'operation-id-unavailable' };
    const key = prefix(scope) + value + ':prepared';
    const preparedScope = copyScope(scope), preparedSubmission = copySubmission(submitted);
    const preparedIds = copyIds(expectedLineIds);
    const record: Prepared = { version: 1, kind: 'line-restructure-prepared', operationId: value,
      scope: preparedScope, submitted: preparedSubmission, expectedLineIds: preparedIds };
    const raw = JSON.stringify(record);
    const acknowledgementRaw = JSON.stringify({ version: 1, kind: 'line-restructure-acknowledged', operationId: value,
      scope: preparedScope, response: anticipatedResponse(preparedSubmission) } satisfies Acknowledgement);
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
    return this.append(key, raw, value, 'operation-id-collision', scope, 'prepared', record);
  }

  acknowledge(id: string, submittedResponse: LineRestructureRecoveryResponse): LineRestructureRecoveryResult {
    if (this.storage === null) return { ok: false, reason: 'storage-unavailable' };
    if (!operationId(id) || !response(submittedResponse))
      return { ok: false, reason: 'acknowledgement-invalid' };
    const lookup = this.findPrepared(id);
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
    const key = prefix(prepared.scope) + id + ':acknowledged';
    const record: Acknowledgement = { version: 1, kind: 'line-restructure-acknowledged', operationId: id,
      scope: copyScope(prepared.scope), response: copyResponse(submittedResponse) };
    const raw = JSON.stringify(record);
    if (!bounded(raw)) return { ok: false, reason: 'record-too-large' };
    const existing = this.scan(prepared.scope);
    if (existing.status === 'unavailable') return { ok: false, reason: 'storage-unavailable' };
    if (existing.status === 'invalid')
      return { ok: false, reason: existing.reason === 'storage-budget' ? 'storage-budget' : 'existing-recovery-invalid' };
    if (existing.prepared.get(id)?.raw !== lookup.record.raw) return { ok: false, reason: 'storage-changed' };
    if (existing.acknowledgements.has(id)) return { ok: false, reason: 'acknowledgement-exists' };
    if (existing.prepared.size + existing.acknowledgements.size + 1 > LIMITS.records
      || existing.storageKeys + 1 > LIMITS.storageKeys
      || existing.bytes + byteLength(raw) > LIMITS.aggregateBytes) return { ok: false, reason: 'storage-budget' };
    return this.append(key, raw, id, 'acknowledgement-exists', prepared.scope, 'acknowledged', prepared, record.response, lookup.record);
  }

  inspect(scope: LineRestructureRecoveryScope): {
    readonly status: 'ok' | 'invalid' | 'unavailable';
    readonly records: readonly LineRestructureRecoveryObservation[];
  } {
    if (this.storage === null || !validScope(scope) || scope.origin !== this.origin)
      return { status: 'invalid', records: [] };
    const scanned = this.scan(scope);
    if (scanned.status !== 'ok') return { status: scanned.status, records: [] };
    const records: LineRestructureRecoveryObservation[] = [];
    for (const [operationId, entry] of scanned.prepared) {
      const prepared = entry.value as Prepared;
      const acknowledgement = scanned.acknowledgements.get(operationId)?.value as Acknowledgement | undefined;
      records.push({ operationId, state: acknowledgement ? 'acknowledged' : 'prepared', scope: prepared.scope,
        submitted: prepared.submitted, expectedLineIds: prepared.expectedLineIds,
        ...(acknowledgement ? { response: acknowledgement.response } : {}) });
    }
    records.sort((a, b) => a.operationId.localeCompare(b.operationId));
    return { status: 'ok', records };
  }

  private append(key: string, raw: string, operationId: string, collisionReason: string,
    scope: LineRestructureRecoveryScope, state: 'prepared' | 'acknowledged', expected: Prepared,
    expectedResponse?: LineRestructureRecoveryResponse, unchanged?: StoredRecord): LineRestructureRecoveryResult {
    try {
      if (this.storage!.getItem(key) !== null) return { ok: false, reason: collisionReason };
      if (unchanged !== undefined && this.storage!.getItem(unchanged.key) !== unchanged.raw)
        return { ok: false, reason: 'storage-changed' };
      this.storage!.setItem(key, raw);
      if (this.storage!.getItem(key) !== raw) return { ok: false, reason: 'write-not-verified' };
      const observed = this.inspect(scope);
      const entry = observed.records.find(record => record.operationId === operationId && record.state === state);
      const exact = entry !== undefined && sameScope(entry.scope, scope)
        && sameSubmission(entry.submitted, expected.submitted)
        && sameIds(entry.expectedLineIds, expected.expectedLineIds)
        && (state === 'prepared' || (expectedResponse !== undefined && entry.response !== undefined
          && sameResponse(entry.response, expectedResponse)));
      return observed.status === 'ok' && exact && this.storage!.getItem(key) === raw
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
      if (parsed?.kind !== 'line-restructure-prepared' || parsed.operationId !== value
        || parsed.scope.origin !== this.origin || key !== prefix(parsed.scope) + value + ':prepared')
        return { status: 'invalid' };
      return { status: 'found', record: { key, raw, value: parsed }, prepared: parsed };
    } catch { return { status: 'unavailable' }; }
  }

  private scan(scope: LineRestructureRecoveryScope, operationId?: string): ScopeScan {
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
        const suffix = value.kind === 'line-restructure-prepared' ? ':prepared' : ':acknowledged';
        if (entry.key !== expectedPrefix + value.operationId + suffix) return { status: 'invalid', reason: 'invalid' };
        const target = value.kind === 'line-restructure-prepared' ? prepared : acknowledgements;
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

function defaultStorage(): LineRestructureRecoveryStorage | null {
  try { return globalThis.localStorage ?? null; } catch { return null; }
}
