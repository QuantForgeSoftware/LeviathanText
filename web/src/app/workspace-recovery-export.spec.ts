import { WorkspaceDraftStore } from './workspace-draft-store';
import { serializeRecoveryPacket, WorkspaceDraftExportLimits, WorkspaceRecoveryPacketOverflow } from './workspace-recovery-packet';
import type { WorkspaceDraftScope } from './workspace-access-types';
/** Browser-native independent byte oracle. No Node helpers, providers or timers. */
const utf8Bytes = (value: string, _encoding?: string): number => new TextEncoder().encode(value).length;
const assert = Object.assign((value: unknown): void => { expect(value).toBeTruthy(); }, {
    equal(actual: unknown, expected: unknown): void { expect(actual).toBe(expected); },
    deepEqual(actual: unknown, expected: unknown): void { expect(actual).toEqual(expected); },
    throws(action: () => unknown, errorType: new (...args: any[]) => Error): void { expect(action).toThrowError(errorType); },
});
const scope = { workspaceNamespace: '11111111-1111-4111-8111-111111111111', accountId: 'generated-owner', projectId: 'col-generated', surfaceId: 'surf-generated', lineId: 'ln-generated', layer: 'L1Diplomatic' };
const prefix = (s: WorkspaceDraftScope) => 'leviathan:workspace-draft:v1:' + encodeURIComponent(JSON.stringify([s.workspaceNamespace, s.accountId, s.projectId, s.surfaceId, s.lineId, s.layer])) + ':';
function raw(id: string, parent: string | null = null, text = '', s: WorkspaceDraftScope = scope) { return JSON.stringify({ version: 1, recordId: id, parentRecordId: parent, snapshot: { schemaVersion: 1, scope: s, base: { revisionId: 'rev-source', text: 'ἄ\n' }, draftText: text, frame: { captureId: 'cap-a', frameRef: 'frame-source', checksum: null, width: 200, height: 100 }, undo: { version: 1, kind: 'undo', data: ['', text] }, geometry: { version: 1, kind: 'geometry', data: { x: 1 } }, readingOrder: { version: 1, kind: 'order', data: [2, 1] }, unconfirmedWrites: [{ version: 1, kind: 'pending', data: { text } }] } }); }
class Storage {
    values: Map<string, string>;
    reads: string[];
    writes: number;
    constructor(rows: [
        string,
        string
    ][] = []) { this.values = new Map(rows); this.reads = []; this.writes = 0; }
    get length() { return this.values.size; }
    key(i: number) { return [...this.values.keys()][i] ?? null; }
    getItem(k: string) { this.reads.push(k); return this.values.get(k) ?? null; }
    setItem(_key: string, _value: string) { this.writes++; throw Error('Export attempted mutation'); }
}
const records = (parents: (string | null)[], text = ''): [
    string,
    string
][] => parents.map((p, i) => [prefix(scope) + 'r' + i, raw('r' + i, p, text)]);
function check(storage: Storage, expected: [
    string,
    string
][]) { const before = [...storage.values]; const r = new WorkspaceDraftStore(storage).exportRecovery(scope); assert.equal(r.ok, true); if (!r.ok)
    throw new Error('Export refused'); const p = JSON.parse(r.json); assert.deepEqual(Object.keys(p), ['format', 'version', 'scope', 'records']); assert.equal(p.format, 'leviathan.workspace-recovery'); assert.equal(p.version, 1); assert.deepEqual(p.scope, scope); assert.deepEqual(p.records, expected.map(([key, raw]) => ({ key, raw })).sort((a, b) => a.key < b.key ? -1 : a.key > b.key ? 1 : 0)); assert.equal(r.recordCount, expected.length); assert.equal(r.utf8Bytes, utf8Bytes(r.json, 'utf8')); assert.deepEqual([...storage.values], before); assert.equal(storage.writes, 0); return r; }
for (const [mode, parents] of ([['unique', [null, 'r0', 'r1']], ['branches', [null, 'r0', 'r0']], ['cycle', ['r1', 'r0']], ['missing', ['absent']]] as [
    string,
    (string | null)[]
][]))
    it('exports all exact records without selecting ' + mode, () => { const rows = records(parents, 'ἄ'); check(new Storage(rows), rows); assert.equal(check(new Storage([...rows].reverse()), rows).json, check(new Storage(rows), rows).json); });
it('empty owned history is deterministic and proves no save', () => { const r = check(new Storage(), []); assert.equal(r.recordCount, 0); });
it('independent JSON/UTF8 oracle covers exact whitespace escapes scalars and lone units', () => { const strings = ['', '\0\b\t\n\f\r"\\', 'ἄ', 'α\u0313\u0301', '😀', '\ud800', '\udc00', '\ud800\ud800\udc00', '\u2028\u2029', 'trailing  \r\n']; for (const text of strings) {
    const rows = records([null], text);
    check(new Storage(rows), rows);
    const helper = serializeRecoveryPacket(scope, [{ key: text, raw: text }]);
    assert.equal(helper.utf8Bytes, utf8Bytes(helper.json, 'utf8'));
    assert.deepEqual(JSON.parse(helper.json).records, [{ key: text, raw: text }]);
} });
it('every UTF16 unit and paired boundaries match independent JSON byte oracle', () => { for (let i = 0; i < 65536; i += 128) {
    const text = Array.from({ length: 128 }, (_, n) => String.fromCharCode(i + n)).join('');
    const r = serializeRecoveryPacket(scope, [{ key: text, raw: text }]);
    assert.equal(r.utf8Bytes, utf8Bytes(r.json));
} });
it('fixed packet cap admits exact boundary and refuses plus one before stringify', () => { const empty = serializeRecoveryPacket(scope, [{ key: 'k', raw: '' }]); const n = WorkspaceDraftExportLimits.packetBytes - empty.utf8Bytes; const r = serializeRecoveryPacket(scope, [{ key: 'k', raw: 'a'.repeat(n) }]); assert.equal(r.utf8Bytes, 16777216); assert.equal(utf8Bytes(r.json), 16777216); assert.throws(() => serializeRecoveryPacket(scope, [{ key: 'k', raw: 'a'.repeat(n + 1) }]), WorkspaceRecoveryPacketOverflow); });
it('exports 512 records including incomplete branches without deleting legacy or foreign bytes', () => { const rows = records(Array.from({ length: 512 }, (_, i) => i ? 'r' + (i - 1) : 'absent')); const foreign = prefix({ ...scope, accountId: 'different-owner' }) + 'foreign'; const s = new Storage([...rows, [foreign, 'DO NOT READ'], ['leviathan:draft:ln-generated', 'OWNERLESS']]); check(s, rows); assert(!s.reads.includes(foreign)); assert(!s.reads.includes('leviathan:draft:ln-generated')); });
it('refuses 513 records, storage key overflow and perrecord overflow without writes', () => { for (const s of [new Storage(records(Array(513).fill(null))), new Storage(Array.from({ length: 2049 }, (_, i) => ['unrelated' + i, 'x'])), new Storage([[prefix(scope) + 'r0', raw('r0', null, 'a'.repeat(2097153))]])]) {
    const before = [...s.values];
    assert.deepEqual(new WorkspaceDraftStore(s).exportRecovery(scope), { ok: false, reason: 'storage-budget' });
    assert.deepEqual([...s.values], before);
    assert.equal(s.writes, 0);
} });
it('refuses aggregate overflow rather than returning arbitrary valid subset', () => { const rows = records([null, null, null], 'a'.repeat(500000)); const s = new Storage(rows); assert.deepEqual(new WorkspaceDraftStore(s).exportRecovery(scope), { ok: false, reason: 'storage-budget' }); assert.deepEqual([...s.values], rows); });
it('malformed source scope/key mismatch self parent and forbidden data refuse all', () => { const bad = [['{bad'], [raw('r0', null, '', { ...scope, accountId: 'other' })], [raw('r1')], [raw('r0', 'r0')], [raw('r0').replace('"data":[2,1]', '"data":{"authorization":"never"}')]]; for (const [badraw] of bad) {
    const s = new Storage([[prefix(scope) + 'r0', badraw]]);
    assert.deepEqual(new WorkspaceDraftStore(s).exportRecovery(scope), { ok: false, reason: 'invalid-record' });
    assert.equal(s.writes, 0);
} });
it('refuses invalid reserved or absent owner scopes before payload reads', () => { for (const s of [{ ...scope, accountId: '' }, { ...scope, accountId: null }, { ...scope, workspaceNamespace: null }, { ...scope, accountId: 'usr-local' }, { ...scope, accountId: 'usr-bootstrap' }]) {
    const storage = new Storage(records([null]));
    const result = new WorkspaceDraftStore(storage).exportRecovery(s as unknown as WorkspaceDraftScope);
    assert.equal(result.ok, false);
    assert.equal(storage.reads.length, 0);
} });
it('scope accessors are not invoked and changed caller insertion order does not alter packet', () => { let read = 0; const evil = { ...scope }; Object.defineProperty(evil, 'accountId', { get() { read++; return scope.accountId; } }); assert.equal(new WorkspaceDraftStore(new Storage()).exportRecovery(evil).ok, false); assert.equal(read, 0); const reversed = Object.fromEntries([...Object.entries(scope)].reverse()); const result = new WorkspaceDraftStore(new Storage()).exportRecovery(reversed as unknown as WorkspaceDraftScope); if (!result.ok)
    throw new Error('Export refused'); assert.equal(result.json, check(new Storage(), []).json); });
it('storage failures use fixed diagnostics and never return exception payload', () => { const s = new Storage(); s.key = () => { throw Error('PRIVATE'); }; Object.defineProperty(s, 'length', { value: 1 }); assert.deepEqual(new WorkspaceDraftStore(s).exportRecovery(scope), { ok: false, reason: 'storage-unavailable' }); assert.deepEqual(new WorkspaceDraftStore(null).exportRecovery(scope), { ok: false, reason: 'storage-unavailable' }); });
it('observed mutation during scan refuses without writes', () => { const rows = records([null]); const s = new Storage(rows); const original = s.getItem.bind(s); let calls = 0; s.getItem = k => { const value = original(k); if (++calls === 1)
    s.values.set(k, raw('r0', null, 'changed')); return value; }; assert.deepEqual(new WorkspaceDraftStore(s).exportRecovery(scope), { ok: false, reason: 'storage-changed' }); assert.equal(s.writes, 0); });
it('mutation after first stable scan is caught by second exact pair comparison', () => { const s = new Storage(records([null])); const original = s.getItem.bind(s); let calls = 0; s.getItem = k => { if (++calls === 3)
    s.values.set(k, raw('r0', null, 'after-first-scan')); return original(k); }; assert.deepEqual(new WorkspaceDraftStore(s).exportRecovery(scope), { ok: false, reason: 'storage-changed' }); assert.equal(s.writes, 0); });
it('duplicate storage enumeration refuses impossible browser state without duplicating evidence', () => { const s = new Storage(records([null])); Object.defineProperty(s, 'length', { value: 2 }); s.key = () => prefix(scope) + 'r0'; assert.deepEqual(new WorkspaceDraftStore(s).exportRecovery(scope), { ok: false, reason: 'invalid-record' }); });
it('original raw formatting indentation and newline bytes are preserved', () => { const value = JSON.parse(raw('r0', null, 'ἄ\r\n')); const text = ' \n' + JSON.stringify(value, null, 2) + '\r\n '; const rows: [
    string,
    string
][] = [[prefix(scope) + 'r0', text]]; check(new Storage(rows), rows); });
it('no other scope payload is read across any of the six scope fields', () => { const own = records([null]); for (const key of Object.keys(scope)) {
    const foreign = { ...scope, [key]: key === 'workspaceNamespace' ? '22222222-2222-4222-8222-222222222222' : 'other-value' };
    const foreignKey = prefix(foreign) + 'foreign';
    const s = new Storage([...own, [foreignKey, '{malformed private'], ['leviathan:draft:ln-generated:recovery', 'legacy']]);
    const original = s.getItem.bind(s);
    s.getItem = k => { if (k === foreignKey || k.startsWith('leviathan:draft:'))
        throw Error('FOREIGN PAYLOAD READ'); return original(k); };
    check(s, own);
} });
function sizedRecord(id: string, size: number): [
    string,
    string
] { const base = raw(id); const n = size - utf8Bytes(base); assert(n >= 0); const value = JSON.parse(base); value.snapshot.draftText = 'a'.repeat(n); const text = JSON.stringify(value); assert.equal(utf8Bytes(text), size); return [prefix(scope) + id, text]; }
it('source per-record exact 2 MiB and aggregate exact 4 MiB accepted but next byte refused', () => { const limit = 2097152; const rows = [sizedRecord('r0', limit), sizedRecord('r1', limit)]; check(new Storage(rows), rows); const overflow = sizedRecord('r0', limit + 1); assert.deepEqual(new WorkspaceDraftStore(new Storage([overflow])).exportRecovery(scope), { ok: false, reason: 'storage-budget' }); const aggregate = [sizedRecord('r0', 1500000), sizedRecord('r1', 1500000), sizedRecord('r2', 4194305 - 3000000)]; assert.deepEqual(new WorkspaceDraftStore(new Storage(aggregate)).exportRecovery(scope), { ok: false, reason: 'storage-budget' }); });
it('changed keys or count during stability refuse the whole packet', () => { for (const mode of ['count', 'key']) {
    const s = new Storage(records([null]));
    let n = 0;
    const original = s.key.bind(s);
    s.key = i => { const result = original(i); if (++n === 1) {
        if (mode === 'count')
            s.values.set('new-unrelated', 'x');
        else {
            s.values.delete(prefix(scope) + 'r0');
            s.values.set('other', 'x');
        }
    } return result; };
    assert.deepEqual(new WorkspaceDraftStore(s).exportRecovery(scope), { ok: false, reason: 'storage-changed' });
    assert.equal(s.writes, 0);
} });
it('Unicode scope header fields have exact independent JSON UTF8 counts', () => { for (const value of ['ἄ', 'α\u0313\u0301', '😀', 'x\u2028y', 'quote"\\']) {
    const s = { ...scope, accountId: value, projectId: value, surfaceId: value, lineId: value, layer: value };
    const actual = new WorkspaceDraftStore(new Storage()).exportRecovery(s as unknown as WorkspaceDraftScope);
    assert.equal(actual.ok, true);
    if (!actual.ok)
        throw new Error('Export refused');
    assert.equal(actual.utf8Bytes, utf8Bytes(actual.json));
    assert.deepEqual(JSON.parse(actual.json).scope, s);
} });
it('reserved alias export refusal preserves existing save/load compatibility', () => { for (const accountId of ['usr-local', 'usr-bootstrap']) {
    const owner = { ...scope, accountId };
    const storage = new Storage();
    storage.setItem = (key, value) => { storage.values.set(key, value); };
    const store = new WorkspaceDraftStore(storage, () => 'generated-id');
    const snapshot = JSON.parse(raw('r0', null, '', owner)).snapshot;
    const saved = store.save(snapshot);
    assert.equal(saved.ok, true);
    assert.equal(store.load(owner).status, 'found');
    assert.deepEqual(store.exportRecovery(owner), { ok: false, reason: 'owner-unavailable' });
    assert.equal(storage.values.size, 1);
} });
