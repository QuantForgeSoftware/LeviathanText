import { Component, input, NO_ERRORS_SCHEMA, output } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { By } from '@angular/platform-browser';
import { App } from './app';
import { appConfig } from './app.config';
import { ProjectsPage } from './projects-page';
import { SurfaceView } from './surface-view';
import { ProjectHealthPanel } from './project-health-panel';
import { ProjectMembersPanel } from './project-members-panel';
import { SessionsAdminPanel } from './sessions-admin-panel';
import { ModelRegistryPanel } from './model-registry-panel';
import { setApiKey } from './auth';

@Component({ selector: 'app-surface-view', standalone: true, template: '<p>{{ unsavedText }}</p><span [attr.data-native-line]="focusLineId()"></span>' })
class NativeSurfaceMountProbe {
  projectId = input.required<string>(); surfaceId = input.required<string>(); focusLineId = input(''); navigationBlocked = output<boolean>();
  hasNavigationWork(): boolean { return false; }
  currentLineId(): string { return this.focusLineId(); }
  unsavedText = 'generated unsubmitted ἄνθρωπος'; geometry = [{ x: 42, y: 70 }, { x: 142, y: 70 }];
}
@Component({ selector: 'app-project-health-panel, app-project-members-panel, app-sessions-admin-panel, app-model-registry-panel', standalone: true, template: '' })
class UnrelatedPanelProbe { projectId = input(''); }

// Actual App config and ProjectsPage with real HTTP/auth/workspace boundaries.
// SurfaceMountProbe tests mounted identity/state retention, not real editor geometry.
describe('Native history collection entry without router services', () => {
  let fixture: ComponentFixture<App> | undefined;
  let http: HttpTestingController;
  const rows = [{ id: 'col-one', name: 'Generated one' }, { id: 'col-two', name: 'Generated two' }];
  const profile = (id = 'account-a') => ({ authenticated: true, mode: 'account', accountId: id,
    workspaceNamespace: 'bd1cc7a8-c6e2-4a8e-918d-4baf67c9b775', name: 'Same generated display name', role: 'Reviewer' });
  const payload = { id: 'col-one', name: 'Generated one', objects: [{ id: 'obj-one', surfaces: [
    { id: 'surf-one', kind: 'page', captures: [], regions: [], lines: [{ id: 'ln-one' }] },
    { id: 'surf-two', kind: 'page', captures: [], regions: [], lines: [{ id: 'ln-two' }] },
  ] }] };
  const page = () => fixture!.debugElement.query(By.directive(ProjectsPage)).componentInstance as any;
  const view = () => fixture!.debugElement.query(By.directive(NativeSurfaceMountProbe))?.componentInstance as NativeSurfaceMountProbe | undefined;
  beforeEach(async () => {
    localStorage.clear(); setApiKey(''); history.replaceState(null, '', '/ui/');
    await TestBed.configureTestingModule({ imports: [App], providers: [...appConfig.providers, provideHttpClientTesting()] })
      .overrideComponent(App, { set: { imports: [ProjectsPage], schemas: [NO_ERRORS_SCHEMA] } })
      .overrideComponent(ProjectsPage, { remove: { imports: [SurfaceView, ProjectHealthPanel, ProjectMembersPanel, SessionsAdminPanel, ModelRegistryPanel] },
        add: { imports: [NativeSurfaceMountProbe, UnrelatedPanelProbe] } }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    fixture?.destroy(); http.verify({ ignoreCancelled: true }); TestBed.resetTestingModule(); fixture = undefined;
    localStorage.clear(); setApiKey(''); history.replaceState(null, '', '/');
  });
  function create(query = '?project=col-one&surface=surf-one&line=ln-one') {
    history.replaceState(null, '', '/ui/' + query); fixture = TestBed.createComponent(App); fixture.detectChanges();
  }
  function finishWorkspace() {
    http.expectOne('/api/v1/me').flush(profile());
    http.expectOne('/api/v1/projects/col-one').flush(payload);
    http.expectOne('/api/v1/projects').flush(rows);
    http.expectOne('/api/v1/projects/col-one/stats').flush({ surfaces: 2, lines: 2, transcribedLines: 0, annotations: 0, flaggedLines: 0 });
    http.expectOne('/api/v1/projects/col-one/review-summary').flush({ transcribedLines: 0, reviewedLines: 0, doubleReviewedLines: 0, disputedLines: 0, needsAdjudication: 0, lines: [] });
    fixture!.detectChanges();
  }
  function acceptDeepLink() {
    http.expectOne('/api/v1/me').flush(profile()); http.expectOne('/api/v1/projects').flush(rows); finishWorkspace();
  }
  it('restores authorized project/surface/line query intent with replaceState and no new history entry', async () => {
    setApiKey('generated-key-a'); const entries = history.length; const push = spyOn(history, 'pushState').and.callThrough();
    create(); acceptDeepLink();
    await fixture!.whenStable(); fixture!.detectChanges();
    expect(page().selectedId()).toBe('col-one'); expect(page().openSurfaceId()).toBe('surf-one'); expect(page().focusLineId()).toBe('ln-one');
    expect(view()?.projectId()).toBe('col-one'); expect(view()?.surfaceId()).toBe('surf-one'); expect(view()?.focusLineId()).toBe('ln-one');
    expect(location.pathname).toBe('/ui/'); expect(new URLSearchParams(location.search).get('line')).toBe('ln-one');
    expect(history.length).toBe(entries); expect(push).not.toHaveBeenCalled(); expect(location.search).not.toContain('generated-key-a');
  });
  it('keeps deep-link intent untrusted after a fresh identity refusal and sends no project/list request', () => {
    setApiKey('generated-denied-key'); create(); const url = location.href;
    http.expectOne('/api/v1/me').flush({}, { status: 403, statusText: 'Forbidden' }); fixture!.detectChanges();
    http.expectNone('/api/v1/projects'); http.expectNone('/api/v1/projects/col-one');
    expect(location.href).toBe(url); expect(page().selectedId()).toBeNull(); expect(view()).toBeUndefined();
    const list = fixture!.nativeElement.querySelector('[data-workspace-collections]') as HTMLElement;
    expect(list.hidden).toBeTrue(); expect(list.inert).toBeTrue();
  });
  it('does not infer authorization or fetch a project absent from the freshly admitted collection list', () => {
    setApiKey('generated-key-a'); create('?project=col-missing&surface=surf-one&line=ln-one'); const url = location.href;
    http.expectOne('/api/v1/me').flush(profile()); http.expectOne('/api/v1/projects').flush(rows); fixture!.detectChanges();
    http.expectNone('/api/v1/projects/col-missing'); http.expectNone('/api/v1/me');
    expect(page().selectedId()).toBeNull(); expect(view()).toBeUndefined(); expect(location.href).toBe(url);
  });
  it('refuses a line missing from the selected surface rather than mounting a guessed capture target', () => {
    setApiKey('generated-key-a'); create('?project=col-one&surface=surf-one&line=ln-other'); acceptDeepLink();
    expect(page().selectedId()).toBe('col-one'); expect(page().openSurfaceId()).toBeNull(); expect(page().focusLineId()).toBe('');
    expect(view()).toBeUndefined(); expect(new URLSearchParams(location.search).get('surface')).toBeNull();
    expect(new URLSearchParams(location.search).get('line')).toBeNull();
  });
  it('retains mounted work on an account boundary and blocks navigation while that view reports unsaved work', async () => {
    setApiKey('generated-key-a'); create(); acceptDeepLink(); await fixture!.whenStable(); fixture!.detectChanges(); const mountedPage = page(), mounted = view()!;
    mounted.unsavedText = 'retained generated draft ἄ'; const coordinates = JSON.stringify(mounted.geometry);
    mounted.navigationBlocked.emit(true); fixture!.detectChanges(); mountedPage.select('col-two'); mountedPage.navigateSurface(1); fixture!.detectChanges();
    expect(page().selectedId()).toBe('col-one'); expect(view()).toBe(mounted); http.expectNone('/api/v1/projects/col-two');
    setApiKey('generated-key-b'); fixture!.detectChanges(); expect(page()).toBe(mountedPage); expect(view()).toBe(mounted);
    http.expectOne('/api/v1/me').flush(profile('account-b')); http.expectNone('/api/v1/projects/col-one'); fixture!.detectChanges();
    expect(mountedPage.workspaceAvailable()).toBeFalse(); expect(mounted.unsavedText).toBe('retained generated draft ἄ');
    expect(JSON.stringify(mounted.geometry)).toBe(coordinates);
  });
  it('uses current credentials at eager shell construction and never puts them in the native history URL', () => {
    setApiKey('generated-old-key'); setApiKey('generated-current-key'); create('');
    const me = http.expectOne('/api/v1/me'); expect(me.request.headers.get('X-Api-Key')).toBe('generated-current-key');
    expect(me.request.urlWithParams).not.toContain('generated-current-key'); me.flush(profile());
    const list = http.expectOne('/api/v1/projects'); expect(list.request.headers.get('X-Api-Key')).toBe('generated-current-key'); list.flush(rows); fixture!.detectChanges();
    expect(page().collectionsAvailable()).toBeTrue(); expect(location.search).toBe('');
  });
});
