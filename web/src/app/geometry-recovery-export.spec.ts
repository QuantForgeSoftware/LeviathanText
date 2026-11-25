import { GeometryRecoveryExportLimits, GeometryRecoveryExportOverflow, serializeGeometryRecoveryEvidence } from './geometry-recovery-export';
import type { GeometryRecoveryEvidence } from './geometry-recovery-export';
import goldenPacket from './fixtures/geometry-recovery-evidence-v1.json';
import goldenCandidate from './fixtures/geometry-recovery-evidence-v1-candidate.json';

describe('geometry recovery evidence export', () => {
  const geometry = { polygon: [{ x: 10, y: 20 }, { x: 40, y: 20 }], baseline: [{ x: 10, y: 18 }, { x: 40, y: 18 }] };
  const scope = { origin: 'https://leviathan.example', area: 'localStorage' as const,
    workspaceNamespace: 'workspace-one', accountId: 'account-one', projectId: 'project-one', surfaceId: 'surface-one',
    captureId: 'capture-one', frameRef: 'frame-one', sourceWidth: 400, sourceHeight: 300,
    recordedSourceChecksum: { algorithm: 'sha256', digest: 'a'.repeat(64) },
    observedSourceChecksum: { algorithm: 'sha256', digest: 'b'.repeat(64) },
    derivativeId: 'derivative-one', displayChecksum: { algorithm: 'sha256', digest: 'c'.repeat(64) } };
  const lineGeometry = { operationId: 'geometry-one', state: 'prepared' as const, scope: { ...scope, lineId: 'ln-one', regionId: 'reg-one' },
    submitted: geometry, expected: geometry };
  const lineCreation = { operationId: 'creation-one', state: 'acknowledged' as const, scope: { ...scope, regionId: null },
    submitted: geometry, expected: { lineIds: ['ln-one'], regionIds: ['reg-one'] },
    response: { lineId: 'ln-new', regionId: 'reg-new', frameRef: 'frame-one', ...geometry } };
  const split = { operationId: 'split-one', state: 'prepared' as const, scope,
    submitted: { kind: 'split' as const, lineId: 'ln-one', geometry, splitY: 30 }, expectedLineIds: ['ln-one'] };
  const regionOrder = { operationId: 'region-one', state: 'acknowledged' as const, scope,
    submitted: ['reg-two', 'reg-one'], expected: ['reg-one', 'reg-two'], resultFull: ['reg-two', 'reg-one'],
    response: { surfaceId: 'surface-one', regionIds: ['reg-two', 'reg-one'] } };
  const lineOrder = { operationId: 'line-one', state: 'prepared' as const, scope: { ...scope, regionId: 'reg-one' },
    submitted: ['ln-two', 'ln-one'], expected: ['ln-one', 'ln-two'], resultFull: ['ln-two', 'ln-one'] };
  const evidence: GeometryRecoveryEvidence = { lineGeometry: [lineGeometry], lineCreations: [lineCreation],
    lineRestructures: [split], regionOrders: [regionOrder], lineOrders: [lineOrder] };
  const empty = (): GeometryRecoveryEvidence => ({ lineGeometry: [], lineCreations: [], lineRestructures: [], regionOrders: [], lineOrders: [] });

  it('round-trips all five visible evidence kinds without adding replay authority', () => {
    const packet = serializeGeometryRecoveryEvidence(evidence, '2026-11-24T20:00:00.000Z');
    const parsed = JSON.parse(packet.json);
    expect(packet.recordCount).toBe(5);
    expect(parsed.format).toBe('leviathan.geometry-recovery-evidence');
    expect(parsed.version).toBe(1);
    expect(parsed.exportedAt).toBe('2026-11-24T20:00:00.000Z');
    expect(parsed.notice).toContain('no replay authority');
    expect(parsed.records).toEqual({ lineGeometry: [lineGeometry], lineCreations: [lineCreation],
      lineRestructures: [split], regionOrders: [regionOrder], lineOrders: [lineOrder] });
    expect(packet.json).not.toContain('"replay"');
  });

  it('reports exact UTF-8 bytes and preserves non-ASCII scope evidence', () => {
    const unicode = { ...empty(), lineGeometry: [{ ...lineGeometry,
      scope: { ...lineGeometry.scope, projectId: '项目-α' } }] };
    const packet = serializeGeometryRecoveryEvidence(unicode, '2026-11-24T20:00:00.000Z');
    expect(packet.utf8Bytes).toBe(new TextEncoder().encode(packet.json).length);
    expect(JSON.parse(packet.json).records.lineGeometry[0].scope.projectId).toBe('项目-α');
  });

  it('projects only evidence fields and excludes credentials or future transport fields', () => {
    const withSecret = { ...lineGeometry, credential: 'secret-key', authorization: 'Bearer private' } as unknown as typeof lineGeometry;
    const packet = serializeGeometryRecoveryEvidence({ ...empty(), lineGeometry: [withSecret] }, '2026-11-24T20:00:00.000Z');
    expect(packet.json).not.toContain('secret-key'); expect(packet.json).not.toContain('Bearer private');
    expect(JSON.parse(packet.json).records.lineGeometry[0]).toEqual(lineGeometry);
  });

  it('serializes an empty visible snapshot as a valid read-only packet', () => {
    const packet = serializeGeometryRecoveryEvidence(empty(), '2026-11-24T20:00:00.000Z');
    expect(packet.recordCount).toBe(0);
    expect(JSON.parse(packet.json).records).toEqual({ lineGeometry: [], lineCreations: [], lineRestructures: [], regionOrders: [], lineOrders: [] });
  });

  it('is deterministic for the same evidence and export time', () => {
    expect(serializeGeometryRecoveryEvidence(evidence, '2026-11-24T20:00:00.000Z').json)
      .toBe(serializeGeometryRecoveryEvidence(evidence, '2026-11-24T20:00:00.000Z').json);
  });

  it('refuses more than the per-kind record bound', () => {
    const records = Array.from({ length: GeometryRecoveryExportLimits.recordsPerKind + 1 }, () => lineGeometry);
    expect(() => serializeGeometryRecoveryEvidence({ ...empty(), lineGeometry: records })).toThrowError(/recovery-records-invalid/);
  });

  it('refuses malformed observations instead of exporting partial evidence', () => {
    expect(() => serializeGeometryRecoveryEvidence({ ...empty(), lineGeometry: [{ ...lineGeometry, state: 'unknown' } as unknown as typeof lineGeometry] }))
      .toThrowError(/recovery-record-invalid/);
    const missing = { operationId: 'bad', state: 'prepared', scope } as unknown as typeof lineGeometry;
    expect(() => serializeGeometryRecoveryEvidence({ ...empty(), lineGeometry: [missing] })).toThrowError(/recovery-record-invalid/);
    expect(() => serializeGeometryRecoveryEvidence({ ...empty(), lineOrders: undefined as unknown as [] })).toThrowError(/recovery-records-invalid/);
  });

  it('refuses a packet over the fixed byte budget', () => {
    const oversized = { ...lineOrder, submitted: ['x'.repeat(GeometryRecoveryExportLimits.packetBytes)] };
    expect(() => serializeGeometryRecoveryEvidence({ ...empty(), lineOrders: [oversized] })).toThrowError(GeometryRecoveryExportOverflow);
  });

  it('matches the committed exporter golden packet used by the offline inspector', () => {
    const packet = serializeGeometryRecoveryEvidence(goldenPacket.records as unknown as GeometryRecoveryEvidence,
      goldenPacket.exportedAt);
    expect(JSON.parse(packet.json)).toEqual(goldenPacket);
    expect(packet.recordCount).toBe(5);
  });

  it('matches the committed comparison candidate packet used by the offline inspector', () => {
    const packet = serializeGeometryRecoveryEvidence(goldenCandidate.records as unknown as GeometryRecoveryEvidence,
      goldenCandidate.exportedAt);
    expect(JSON.parse(packet.json)).toEqual(goldenCandidate);
    expect(packet.recordCount).toBe(5);
  });

  it('marks full exact-scope packets distinctly without changing their evidence schema', () => {
    const packet = serializeGeometryRecoveryEvidence(evidence, '2026-11-25T03:00:00.000Z', 'full');
    const parsed = JSON.parse(packet.json);
    expect(parsed.format).toBe('leviathan.geometry-recovery-full-export');
    expect(parsed.notice).toContain('all recovery evidence for the exact owner and source frame');
    expect(parsed.records).toEqual(JSON.parse(serializeGeometryRecoveryEvidence(evidence, '2026-11-25T03:00:00.000Z').json).records);
    expect(() => serializeGeometryRecoveryEvidence(evidence, '2026-11-25T03:00:00.000Z', 'other' as 'full'))
      .toThrowError(/export-mode-invalid/);
  });

  it('refuses an invalid export timestamp', () => {
    expect(() => serializeGeometryRecoveryEvidence(empty(), '')).toThrowError(/export-time-invalid/);
    expect(() => serializeGeometryRecoveryEvidence(empty(), 'x'.repeat(65))).toThrowError(/export-time-invalid/);
  });
});
