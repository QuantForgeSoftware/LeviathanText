import type { WorkspaceDraftScope } from './workspace-access-types';
export const WorkspaceDraftExportLimits = Object.freeze({ packetBytes: 16 * 1024 * 1024 });
export class WorkspaceRecoveryPacketOverflow extends Error {}
/** Exact well-formed JSON.stringify string byte count, without allocating an
 * escaped string or a complete UTF8 array. Stop at the fixed remaining budget. */
function jsonStringBytes(value: string, maximum: number): number {
  let bytes = 2;
  for (let i = 0; i < value.length; i++) {
    const unit = value.charCodeAt(i);
    if (unit === 34 || unit === 92 || unit === 8 || unit === 9 || unit === 10 || unit === 12 || unit === 13) bytes += 2;
    else if (unit < 32) bytes += 6;
    else if (unit >= 0xd800 && unit <= 0xdbff) {
      const next = value.charCodeAt(i + 1);
      if (next >= 0xdc00 && next <= 0xdfff) { bytes += 4; i++; }
      else bytes += 6;
    } else if (unit >= 0xdc00 && unit <= 0xdfff) bytes += 6;
    else bytes += unit < 128 ? 1 : unit < 2048 ? 2 : 3;
    if (bytes > maximum) throw new WorkspaceRecoveryPacketOverflow();
  }
  if (bytes > maximum) throw new WorkspaceRecoveryPacketOverflow();
  return bytes;
}

/** Internal packet encoder. The store owns scope/schema/stable-scan admission.
 * This helper only enforces exact deterministic serialization and its byte cap. */
export function serializeRecoveryPacket(scope: WorkspaceDraftScope, entries: readonly { readonly key: string; readonly raw: string }[]): { readonly json: string; readonly utf8Bytes: number } {
  const packetScope = { workspaceNamespace: scope.workspaceNamespace, accountId: scope.accountId,
    projectId: scope.projectId, surfaceId: scope.surfaceId, lineId: scope.lineId, layer: scope.layer };
  const head = '{"format":"leviathan.workspace-recovery","version":1,"scope":' + JSON.stringify(packetScope) + ',"records":[';
  const maximum = WorkspaceDraftExportLimits.packetBytes;
  let bytes = 0;
  for (const char of head) bytes += char.codePointAt(0)! <= 127 ? 1 : char.codePointAt(0)! <= 2047 ? 2 : char.codePointAt(0)! <= 65535 ? 3 : 4;
  bytes += 2;
  for (let i = 0; i < entries.length; i++) {
    bytes += (i === 0 ? 0 : 1) + '{"key":'.length + ',"raw":'.length + 1;
    if (bytes > maximum) throw new WorkspaceRecoveryPacketOverflow();
    bytes += jsonStringBytes(entries[i].key, maximum - bytes);
    bytes += jsonStringBytes(entries[i].raw, maximum - bytes);
  }
  if (bytes > maximum) throw new WorkspaceRecoveryPacketOverflow();
  const json = head + entries.map(entry => '{"key":' + JSON.stringify(entry.key) + ',"raw":' + JSON.stringify(entry.raw) + '}').join(',') + ']}';
  return { json, utf8Bytes: bytes };
}
