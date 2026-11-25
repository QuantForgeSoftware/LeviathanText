import type { GeometryOrderRecoveryObservation } from './geometry-order-recovery';
import type { LineGeometryRecoveryObservation } from './line-geometry-recovery';
import type { LineCreationRecoveryObservation } from './line-creation-recovery';
import type { LineRestructureRecoveryObservation } from './line-restructure-recovery';
import type { GeometryRegionOrderRecoveryObservation } from './region-order-recovery';

export const GeometryRecoveryExportLimits = Object.freeze({
  packetBytes: 4 * 1024 * 1024,
  recordsPerKind: 128,
});

export class GeometryRecoveryExportOverflow extends Error {}

export type GeometryRecoveryExportMode = 'visible' | 'full';

export interface GeometryRecoveryEvidence {
  readonly lineGeometry: readonly LineGeometryRecoveryObservation[];
  readonly lineCreations: readonly LineCreationRecoveryObservation[];
  readonly lineRestructures: readonly LineRestructureRecoveryObservation[];
  readonly regionOrders: readonly GeometryRegionOrderRecoveryObservation[];
  readonly lineOrders: readonly GeometryOrderRecoveryObservation[];
}

const VISIBLE_NOTICE = 'Read-only copy of currently visible recovery evidence. Prepared records do not prove dispatch or commit. This packet carries no replay authority.';
const FULL_NOTICE = 'Read-only copy of all recovery evidence for the exact owner and source frame. Prepared records do not prove dispatch or commit. This packet carries no replay authority.';

function record(value: unknown): Record<string, unknown> | null {
  return typeof value === 'object' && value !== null && !Array.isArray(value)
    ? value as Record<string, unknown> : null;
}

function validObservation(value: unknown, payloads: readonly string[]): value is Record<string, unknown> {
  const entry = record(value);
  return !!entry && typeof entry['operationId'] === 'string' && entry['operationId'].length > 0
    && entry['operationId'].length <= 128 && (entry['state'] === 'prepared' || entry['state'] === 'acknowledged')
    && !!record(entry['scope']) && payloads.every(name => Object.hasOwn(entry, name));
}

function selected(value: Record<string, unknown>): Record<string, unknown> {
  const result: Record<string, unknown> = {
    operationId: value['operationId'], state: value['state'], scope: value['scope'],
    submitted: value['submitted'], expected: value['expected'],
  };
  if (Object.hasOwn(value, 'expectedLineIds')) result['expectedLineIds'] = value['expectedLineIds'];
  if (Object.hasOwn(value, 'resultFull')) result['resultFull'] = value['resultFull'];
  if (Object.hasOwn(value, 'response')) result['response'] = value['response'];
  return result;
}

/** Serialize only observations already admitted by the editor's owner/frame gate.
 * The explicit field projection prevents future transport or credential fields
 * from entering an operator copy. The packet is evidence, never an import. */
export function serializeGeometryRecoveryEvidence(
  evidence: GeometryRecoveryEvidence,
  exportedAt: string = new Date().toISOString(),
  mode: GeometryRecoveryExportMode = 'visible',
): { readonly json: string; readonly utf8Bytes: number; readonly recordCount: number } {
  if (typeof exportedAt !== 'string' || exportedAt.length === 0 || exportedAt.length > 64) throw new TypeError('export-time-invalid');
  if (mode !== 'visible' && mode !== 'full') throw new TypeError('export-mode-invalid');
  const format = mode === 'full' ? 'leviathan.geometry-recovery-full-export' : 'leviathan.geometry-recovery-evidence';
  const notice = mode === 'full' ? FULL_NOTICE : VISIBLE_NOTICE;
  const groups: readonly [string, readonly unknown[], readonly string[]][] = [
    ['lineGeometry', evidence?.lineGeometry, ['submitted', 'expected']],
    ['lineCreations', evidence?.lineCreations, ['submitted', 'expected']],
    ['lineRestructures', evidence?.lineRestructures, ['submitted', 'expectedLineIds']],
    ['regionOrders', evidence?.regionOrders, ['submitted', 'expected', 'resultFull']],
    ['lineOrders', evidence?.lineOrders, ['submitted', 'expected', 'resultFull']],
  ];
  const encoder = new TextEncoder();
  const parts: string[] = [];
  let bytes = 0;
  const append = (part: string): void => {
    bytes += encoder.encode(part).length;
    if (bytes > GeometryRecoveryExportLimits.packetBytes) throw new GeometryRecoveryExportOverflow();
    parts.push(part);
  };
  append('{"format":' + JSON.stringify(format) + ',"version":1,"exportedAt":' + JSON.stringify(exportedAt)
    + ',"notice":' + JSON.stringify(notice) + ',"records":{');
  let recordCount = 0;
  for (let groupIndex = 0; groupIndex < groups.length; groupIndex++) {
    const [name, values, payloads] = groups[groupIndex];
    if (!Array.isArray(values) || values.length > GeometryRecoveryExportLimits.recordsPerKind) throw new TypeError('recovery-records-invalid');
    append((groupIndex === 0 ? '' : ',') + JSON.stringify(name) + ':[');
    for (let index = 0; index < values.length; index++) {
      const value = values[index];
      if (!validObservation(value, payloads)) throw new TypeError('recovery-record-invalid');
      append((index === 0 ? '' : ',') + JSON.stringify(selected(value)));
      recordCount++;
    }
    append(']');
  }
  append('}}');
  return { json: parts.join(''), utf8Bytes: bytes, recordCount };
}
