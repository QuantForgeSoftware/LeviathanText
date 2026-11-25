import { fakeAsync, TestBed, tick } from '@angular/core/testing';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { authInterceptor, apiKey, setApiKey } from './auth';
import { subscribeWorkspaceBoundary } from './workspace-access';
import { WORKSPACE_ACCESS, WorkspaceAccess, WorkspaceAccessState, WorkspaceDraftScope, WorkspaceDraftSnapshot } from './workspace-access-types';
import { WorkspaceDraftStore } from './workspace-draft-store';
import { WorkspaceRecoveryDownload } from './workspace-recovery-download';
const owner = { workspaceNamespace: '11111111-1111-4111-8111-111111111111', accountId: 'usr-export-a' };
const scope: WorkspaceDraftScope = { ...owner, projectId: 'col-export', surfaceId: 'surf-export', lineId: 'ln-export', layer: 'L1Diplomatic' };
const profile = { ...owner, authenticated: true, mode: 'account', role: 'Reader', name: 'Generated account' };
function project() { return { id: scope.projectId, name: 'Generated export', objects: [{ id: 'obj-export', surfaces: [{ id: scope.surfaceId,
  captures: [], regions: [], lines: [{ id: scope.lineId }] }] }] }; }
function snapshot(text: string): WorkspaceDraftSnapshot { return { schemaVersion: 1, scope: { ...scope }, base: { revisionId: 'rev-base', text: 'α\u0313\u0301' },
  draftText: text, frame: null, undo: { version: 1, kind: 'line-editor-undo', data: [{ text: 'α', revisionId: 'rev-base' }] },
  geometry: { version: 1, kind: 'geometry', data: { points: [{ x: 3, y: 4 }] } }, readingOrder: null,
  unconfirmedWrites: [{ version: 1, kind: 'line-editor-write', data: { submitted: text, parentRevisionId: 'rev-base', acknowledged: false } }] }; }
class Access implements WorkspaceAccess {
  active = true; generation = 0; key = 'generated-export-key';
  readonly listeners = new Set<(state: WorkspaceAccessState) => void>();
  readonly boundary = subscribeWorkspaceBoundary(() => this.suspend());
  state(): WorkspaceAccessState { return { status: this.isActive() ? 'active' : 'suspended', generation: this.generation, reason: 'generated',
    principal: { mode: 'account', ...owner, role: 'Reader' } }; }
  isActive() { return this.active && apiKey() === this.key; }
  owner() { return this.isActive() ? { ...owner } : null; }
  projectId() { return this.isActive() ? scope.projectId : null; }
  capture() { const generation = this.generation, credential = this.key; return this.isActive() ? { credential, generation, projectId: scope.projectId,
    current: () => this.isActive() && this.generation === generation } : null; }
  subscribe(listener: (s: WorkspaceAccessState) => void) { this.listeners.add(listener); return () => this.listeners.delete(listener); }
  retry() {}
  suspend() { this.active = false; this.generation++; for (const listener of this.listeners) listener(this.state()); }
}
describe('Owned recovery download fresh authorization and preservation', () => {
  let access: Access, backend: HttpTestingController, fixture: any, component: any;
  let blobs: Blob[], created: jasmine.Spy, revoked: jasmine.Spy, clicks: jasmine.Spy;
  beforeEach(() => {
    localStorage.clear(); setApiKey('generated-export-key'); access = new Access();
    TestBed.configureTestingModule({ imports: [WorkspaceRecoveryDownload], providers: [provideHttpClient(withInterceptors([authInterceptor])),
      provideHttpClientTesting(), { provide: WORKSPACE_ACCESS, useValue: access }] });
    backend = TestBed.inject(HttpTestingController); fixture = TestBed.createComponent(WorkspaceRecoveryDownload);
    fixture.componentRef.setInput('lineId', scope.lineId); fixture.componentRef.setInput('surfaceId', scope.surfaceId); fixture.detectChanges();
    component = fixture.componentInstance; blobs = [];
    created = spyOn(URL, 'createObjectURL').and.callFake(blob => { blobs.push(blob as Blob); return 'blob:owned-generated'; });
    revoked = spyOn(URL, 'revokeObjectURL'); clicks = spyOn(HTMLAnchorElement.prototype, 'click');
  });
  afterEach(() => { fixture.destroy(); backend.verify({ ignoreCancelled: true }); access.boundary(); TestBed.resetTestingModule(); localStorage.clear(); setApiKey(''); });
  function seed() {
    const store = new WorkspaceDraftStore(); const a = store.save(snapshot('α\nἄ😀')); if (!a.ok) throw Error('Generated seed failed');
    const b = store.save(snapshot('β'), a.handle); if (!b.ok) throw Error('Generated seed failed');
    const first = JSON.parse(a.handle.raw), prefix = a.handle.storageKey.slice(0, -a.handle.recordId.length);
    localStorage.setItem(prefix + 'branch', JSON.stringify({ ...first, recordId: 'branch', parentRecordId: a.handle.recordId, snapshot: snapshot('γ') }));
    expect(store.load(scope).status).toBe('ambiguous');
    return Object.fromEntries(Array.from({ length: localStorage.length }, (_, i) => { const k = localStorage.key(i)!; return [k, localStorage.getItem(k)]; }));
  }
  function begin() { component.download(); const me = backend.expectOne('/api/v1/me');
    expect(me.request.headers.get('X-Api-Key')).toBe('generated-export-key'); expect(me.request.headers.get('Cache-Control')).toContain('no-store'); return me; }
  function projectRequest() { const r = backend.expectOne('/api/v1/projects/col-export');
    expect(r.request.headers.get('X-Api-Key')).toBe('generated-export-key'); expect(r.request.headers.get('Cache-Control')).toContain('no-store'); return r; }
  it('checks fresh account/project and copies every branch, exact raw data and pending writes for a Reader', async () => {
    const before = seed(); begin().flush(profile); projectRequest().flush(project());
    expect(created).toHaveBeenCalledTimes(1); expect(clicks).toHaveBeenCalledTimes(1); expect(revoked).toHaveBeenCalledOnceWith('blob:owned-generated');
    const text = await blobs[0].text(), packet = JSON.parse(text); expect(packet.scope).toEqual(scope); expect(packet.records.length).toBe(3);
    for (const r of packet.records) expect(r.raw).toBe(before[r.key]); expect(text).not.toContain('generated-export-key');
    for (const [key, raw] of Object.entries(before)) expect(localStorage.getItem(key)).toBe(raw);
    expect(component.status()).toContain('3 local records'); expect(component.status()).toContain('Pending saves remain unresolved');
    expect(packet.records.map((r: any) => JSON.parse(r.raw).snapshot.unconfirmedWrites.length)).toEqual([1, 1, 1]);
  });
  it('labels an empty-history copy without claiming a committed save', async () => {
    begin().flush(profile); projectRequest().flush(project()); expect(JSON.parse(await blobs[0].text()).records).toEqual([]);
    expect(component.status()).toContain('0 local records'); expect(component.status()).toContain('unresolved');
  });
  for (const mode of ['bootstrap', 'local', 'missing-account', 'different-account', 'different-namespace']) {
    it('refuses fresh identity ' + mode + ' before project or local payload export', () => {
      seed(); const changed: any = { ...profile };
      if (mode === 'bootstrap' || mode === 'local') changed.mode = mode;
      if (mode === 'missing-account') delete changed.accountId;
      if (mode === 'different-account') changed.accountId = 'usr-export-b';
      if (mode === 'different-namespace') changed.workspaceNamespace = '22222222-2222-4222-8222-222222222222';
      begin().flush(changed); backend.expectNone('/api/v1/projects/col-export'); expect(created).not.toHaveBeenCalled(); expect(clicks).not.toHaveBeenCalled();
    });
  }
  for (const when of ['identity', 'project']) {
    it('cancels pending ' + when + ' after credential/owner change', () => {
      seed(); const me = begin(), pending = when === 'project' ? (me.flush(profile), projectRequest()) : me;
      setApiKey('generated-new-owner'); expect(pending.cancelled).toBeTrue(); expect(created).not.toHaveBeenCalled(); expect(clicks).not.toHaveBeenCalled();
    });
  }
  for (const boundary of ['line', 'surface', 'destroy']) {
    it('drops delayed project continuation after ' + boundary, () => {
      begin().flush(profile); const request = projectRequest();
      if (boundary === 'destroy') component.ngOnDestroy(); else { fixture.componentRef.setInput(boundary === 'line' ? 'lineId' : 'surfaceId', 'changed'); fixture.detectChanges(); }
      expect(request.cancelled).toBeTrue(); expect(created).not.toHaveBeenCalled(); expect(clicks).not.toHaveBeenCalled();
    });
  }
  it('refuses an ambiguously duplicated line target', () => {
    begin().flush(profile); const changed = project(); changed.objects[0].surfaces[0].lines.push({ id: scope.lineId });
    projectRequest().flush(changed); expect(created).not.toHaveBeenCalled(); expect(component.status()).toContain('could not be verified');
  });
  it('blocks already suspended direct invocation without dispatch or serialization', () => {
    access.suspend(); component.download(); backend.expectNone('/api/v1/me'); expect(created).not.toHaveBeenCalled(); expect(clicks).not.toHaveBeenCalled();
  });
  it('refuses server revocation while preserving every local history string', () => {
    const before = seed(); begin().flush({ error: 'generated' }, { status: 403, statusText: 'Forbidden' });
    expect(created).not.toHaveBeenCalled(); expect(clicks).not.toHaveBeenCalled();
    for (const [key, raw] of Object.entries(before)) if (key.startsWith('leviathan:workspace-draft:')) expect(localStorage.getItem(key)).toBe(raw);
  });
  it('releases a URL on a synchronous authority change before the click', () => {
    created.and.callFake(blob => { blobs.push(blob as Blob); access.suspend(); return 'blob:owned-generated'; });
    begin().flush(profile); projectRequest().flush(project()); expect(clicks).not.toHaveBeenCalled(); expect(revoked).toHaveBeenCalledOnceWith('blob:owned-generated');
  });
  it('releases its URL if the browser action throws', () => {
    clicks.and.throwError('generated browser failure'); begin().flush(profile); projectRequest().flush(project());
    expect(revoked).toHaveBeenCalledOnceWith('blob:owned-generated'); expect(component.status()).toContain('could not be downloaded');
  });
  for (const kind of ['malformed', 'oversized']) {
    it('refuses ' + kind + ' owned history without downloading or deleting it', () => {
      seed(); const existing = Array.from({ length: localStorage.length }, (_, i) => localStorage.key(i)!).find(key => key.startsWith('leviathan:workspace-draft:'))!;
      const envelope = JSON.parse(localStorage.getItem(existing)!); const prefix = existing.slice(0, -envelope.recordId.length);
      const key = prefix + 'refused'; const raw = kind === 'malformed' ? '{invalid owned JSON' : 'x'.repeat(2 * 1024 * 1024 + 1);
      localStorage.setItem(key, raw);
      const before = Object.fromEntries(Array.from({ length: localStorage.length }, (_, i) => { const k = localStorage.key(i)!; return [k, localStorage.getItem(k)]; }));
      begin().flush(profile); projectRequest().flush(project());
      expect(created).not.toHaveBeenCalled(); expect(clicks).not.toHaveBeenCalled(); expect(component.busy()).toBeFalse();
      expect(component.status()).toContain('could not be copied');
      for (const [k, value] of Object.entries(before)) expect(localStorage.getItem(k)).toBe(value);
    });
  }
  it('times out an identity probe without retaining a busy state or deleting history', fakeAsync(() => {
    const before = seed(), me = begin(); tick(15001);
    expect(me.cancelled).toBeTrue(); expect(component.busy()).toBeFalse(); expect(created).not.toHaveBeenCalled(); expect(clicks).not.toHaveBeenCalled();
    expect(component.status()).toContain('could not be checked');
    for (const [key, raw] of Object.entries(before)) expect(localStorage.getItem(key)).toBe(raw);
  }));
  it('retains history and permits retry after a project read network failure', () => {
    const before = seed(); begin().flush(profile); projectRequest().flush({ error: 'generated' }, { status: 500, statusText: 'Generated failure' });
    expect(component.busy()).toBeFalse(); expect(created).not.toHaveBeenCalled(); expect(component.status()).toContain('could not be checked');
    for (const [key, raw] of Object.entries(before)) expect(localStorage.getItem(key)).toBe(raw);
    begin().flush(profile); projectRequest().flush(project()); expect(clicks).toHaveBeenCalledTimes(1);
  });
  it('never revives an old request after credential ABA and fresh activation', () => {
    seed(); begin().flush(profile); const pending = projectRequest();
    setApiKey('generated-new-owner'); setApiKey('generated-export-key'); access.active = true;
    expect(access.isActive()).toBeTrue(); expect(pending.cancelled).toBeTrue(); expect(created).not.toHaveBeenCalled(); expect(clicks).not.toHaveBeenCalled();
    begin().flush(profile); projectRequest().flush(project()); expect(clicks).toHaveBeenCalledTimes(1);
  });

});
