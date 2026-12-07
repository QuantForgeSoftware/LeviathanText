import { Component, input, OnDestroy, OnInit, output } from '@angular/core';
import { fakeAsync, TestBed, tick } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { ProjectsPage } from './projects-page';
import { SurfaceView } from './surface-view';
import { ProjectHealthPanel } from './project-health-panel';
import { ProjectMembersPanel } from './project-members-panel';
import { SessionsAdminPanel } from './sessions-admin-panel';
import { ModelRegistryPanel } from './model-registry-panel';
import { TEST_WORKSPACE_OWNER } from './workspace-testing.fixture.spec';
const freshProfile = { authenticated: true, mode: 'account', ...TEST_WORKSPACE_OWNER, name: 'Generated reviewer', role: 'Reviewer' };
const collections = [{ id: 'col1', name: 'generated1' }, { id: 'col2', name: 'generated2' }];

@Component({ selector: 'app-surface-view', standalone: true, template: '<p>{{ mountedText }}</p><img [attr.data-preview]="mountedImage" />' })
class SurfaceMountProbe implements OnInit, OnDestroy {
  static destroyed: string[] = [];
  projectId = input.required<string>(); surfaceId = input.required<string>(); focusLineId = input(''); navigationBlocked = output<boolean>();
  mountedText = ''; mountedImage = '';
  pendingWork = false;
  hasNavigationWork(): boolean { return this.pendingWork; }
  currentLineId(): string { return this.focusLineId(); }
  ngOnInit() { this.mountedText = 'text-' + this.surfaceId(); this.mountedImage = 'image-' + this.surfaceId(); }
  ngOnDestroy() { SurfaceMountProbe.destroyed.push(this.mountedImage); }
}
@Component({ selector: 'app-project-health-panel, app-project-members-panel, app-sessions-admin-panel, app-model-registry-panel', standalone: true, template: '' })
class UnrelatedPanelProbe { projectId = input(''); }

describe('ProjectsPage capture-view navigation identity', () => {
  beforeEach(() => {
    window.history.replaceState(null, '', '/'); SurfaceMountProbe.destroyed = [];
    TestBed.configureTestingModule({ imports: [ProjectsPage], providers: [provideHttpClient(), provideHttpClientTesting()] });
    TestBed.overrideComponent(ProjectsPage, { remove: { imports: [SurfaceView, ProjectHealthPanel, ProjectMembersPanel, SessionsAdminPanel, ModelRegistryPanel] }, add: { imports: [SurfaceMountProbe, UnrelatedPanelProbe] } });
  });
  afterEach(() => { TestBed.inject(HttpTestingController).verify(); window.history.replaceState(null, '', '/'); });
  function setup() {
    const fixture = TestBed.createComponent(ProjectsPage); const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/v1/me').flush(freshProfile);
    http.expectOne('/api/v1/projects').flush(collections); fixture.detectChanges();
    const component = fixture.componentInstance as any; component.select('col1');
    http.expectOne('/api/v1/me').flush(freshProfile);
    http.expectOne('/api/v1/projects/col1').flush({ id: 'col1', name: 'generated1', objects: [{ id: 'obj1', surfaces: ['surf1', 'surf2'].map(id => ({ id, kind: 'page', lines: [], regions: [], captures: [] })) }] });
    http.expectOne('/api/v1/projects').flush(collections);
    http.expectOne('/api/v1/projects/col1/stats').flush({ surfaces: 2, lines: 0, transcribedLines: 0, annotations: 0, flaggedLines: 0 });
    http.expectOne('/api/v1/projects/col1/review-summary').flush({ transcribedLines: 0, reviewedLines: 0, doubleReviewedLines: 0, disputedLines: 0, needsAdjudication: 0, lines: [] });

    component.openSurface('surf1'); fixture.detectChanges();
    return { fixture, component, http, view: () => fixture.debugElement.query(By.directive(SurfaceMountProbe)).componentInstance as SurfaceMountProbe };
  }
  async function mounted() {
    const result = setup();
    await result.fixture.whenStable();
    result.fixture.detectChanges();
    return result;
  }
  it('destroys the old surface view and renders fresh text/preview identity when navigating', async () => {
    const s = await mounted(); const previous = s.view(); s.component.navigateSurface(1); s.fixture.detectChanges(); await s.fixture.whenStable(); s.fixture.detectChanges();
    expect(s.view()).not.toBe(previous); expect(s.fixture.nativeElement.textContent).toContain('text-surf2');
    expect(s.fixture.nativeElement.textContent).not.toContain('text-surf1');
    expect(s.fixture.nativeElement.querySelector('app-surface-view img').getAttribute('data-preview')).toBe('image-surf2');
    expect(SurfaceMountProbe.destroyed).toContain('image-surf1');
  });
  it('blocks rendered and programmatic collection/surface navigation until geometry drafts or writes release the view', async () => {
    const s = await mounted(); const original = s.view();
    original.pendingWork = true;
    s.component.navigateSurface(1);
    expect(s.component.openSurfaceId()).toBe('surf1');
    original.pendingWork = false;
    original.navigationBlocked.emit(true); s.fixture.detectChanges();
    s.component.navigateSurface(1); s.component.openSurface('surf2'); s.component.select('col2'); s.fixture.detectChanges();
    expect(s.component.openSurfaceId()).toBe('surf1'); expect(s.component.selectedId()).toBe('col1'); expect(s.view()).toBe(original);
    expect((Array.from(s.fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>).find(button => button.textContent?.includes('Next surface'))!).disabled).toBeTrue();
    s.http.expectNone('/api/v1/projects/col2');
    original.navigationBlocked.emit(false); s.fixture.detectChanges(); s.component.navigateSurface(1); s.fixture.detectChanges(); expect(s.component.openSurfaceId()).toBe('surf2');
  });

  it('lists an uploaded image only after the same project confirms the exact capture', async () => {
    const s = await mounted();
    const original = s.view();
    const file = new File(['fixture'], 'ἄν + 24.png', { type: 'image/png' });
    const input = s.fixture.nativeElement.querySelector('input[accept*=".jpeg"]') as HTMLInputElement;
    const selection = new DataTransfer();
    selection.items.add(file);
    input.files = selection.files;
    input.dispatchEvent(new Event('change', { bubbles: true }));
    const upload = s.http.expectOne('/api/v1/projects/col1/upload-image');
    expect(upload.request.body).toBe(file);
    expect(upload.request.headers.get('X-Leviathan-Image-Name')).toBe(encodeURIComponent(file.name));
    upload.flush({ objectId: 'obj2', surfaceId: 'surf3', captureId: 'cap3', reused: false });
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.textContent).toContain('Uploading page image');
    expect(s.fixture.nativeElement.textContent).not.toContain(file.name);
    const previous = s.component.payloads()['col1'];
    s.http.expectOne('/api/v1/projects/col1').flush({ ...previous, objects: [...previous.objects,
      { id: 'obj2', surfaces: [{ id: 'surf3', kind: 'codex-page', lines: [], regions: [], captures: [{ id: 'cap3' }],
        externalRefs: { 'upload:filename': file.name } }] },
    ] });
    s.http.expectOne('/api/v1/projects/col1/stats').flush({ surfaces: 3, lines: 0 });
    s.http.expectOne('/api/v1/projects/col1/review-summary').flush({ needsAdjudication: 0 });
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.textContent).toContain('Page image uploaded.');
    expect(s.fixture.nativeElement.textContent).toContain(file.name);
    expect(s.view()).toBe(original);
  });

  it('keeps the confirmed image from a batch when a second file is rejected', async () => {
    const s = await mounted();
    const input = s.fixture.nativeElement.querySelector('input[accept*=".jpeg"]') as HTMLInputElement;
    const files = new DataTransfer();
    files.items.add(new File(['fixture'], 'first.jpg'));
    files.items.add(new File(['unreadable'], 'bad.jpg'));
    input.files = files.files;
    expect(input.multiple).toBeTrue();
    input.dispatchEvent(new Event('change', { bubbles: true }));
    const first = s.http.expectOne('/api/v1/projects/col1/upload-image');
    expect(first.request.headers.get('X-Leviathan-Image-Name')).toBe('first.jpg');
    first.flush({ objectId: 'obj2', surfaceId: 'surf3', captureId: 'cap3', reused: false });
    s.http.expectNone('/api/v1/projects/col1');
    const second = s.http.expectOne('/api/v1/projects/col1/upload-image');
    expect(second.request.headers.get('X-Leviathan-Image-Name')).toBe('bad.jpg');
    second.flush({}, { status: 422, statusText: 'Unprocessable Entity' });
    const previous = s.component.payloads()['col1'];
    s.http.expectOne('/api/v1/projects/col1').flush({ ...previous, objects: [...previous.objects,
      { id: 'obj2', surfaces: [{ id: 'surf3', kind: 'codex-page', lines: [], regions: [], captures: [{ id: 'cap3' }],
        externalRefs: { 'upload:filename': 'first.jpg' } }] },
    ] });
    s.http.expectOne('/api/v1/projects/col1/stats').flush({ surfaces: 3, lines: 0 });
    s.http.expectOne('/api/v1/projects/col1/review-summary').flush({ needsAdjudication: 0 });
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.textContent).toContain('Added 1 page.');
    expect(s.fixture.nativeElement.textContent).toContain('first.jpg');
    expect(s.fixture.nativeElement.textContent).toContain('bad.jpg · Choose a readable JPEG');
  });

  it('shows a PDF only after the fresh project confirms all ordered page captures', async () => {
    const s = await mounted();
    const original = s.view();
    const input = s.fixture.nativeElement.querySelector('input[accept*="application/pdf"]') as HTMLInputElement;
    const file = new File(['PDF fixture'], 'Φύλλο 01 & 02.pdf', { type: 'application/pdf' });
    const send = () => {
      const files = new DataTransfer();
      files.items.add(file);
      input.files = files.files;
      input.dispatchEvent(new Event('change', { bubbles: true }));
      const request = s.http.expectOne('/api/v1/projects/col1/upload-pdf');
      expect(request.request.body).toBe(file);
      expect(request.request.headers.get('X-Leviathan-Pdf-Name')).toBe(encodeURIComponent(file.name));
      request.flush({ objectId: 'obj-pdf', reused: false, pages: [
        { surfaceId: 'surf3', captureId: 'cap3' }, { surfaceId: 'surf4', captureId: 'cap4' },
      ] });
    };
    const previous = s.component.payloads()['col1'];
    const surfaces = ['surf3', 'surf4'].map((id, index) => ({
      id, kind: 'codex-page', lines: [], regions: [],
      captures: [{ id: `cap${index + 3}` }], externalRefs: { 'pdf:page': String(index + 1) },
    }));
    const project = (ordered: typeof surfaces) => ({ ...previous, objects: [...previous.objects,
      { id: 'obj-pdf', metadata: { 'pdf:browserFilename': file.name }, surfaces: ordered },
    ] });
    send();
    s.http.expectOne('/api/v1/projects/col1').flush(project([...surfaces].reverse()));
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.textContent).toContain('Upload could not be confirmed');
    expect(s.fixture.nativeElement.textContent).not.toContain(file.name);

    send();
    s.http.expectOne('/api/v1/projects/col1').flush(project(surfaces));
    s.http.expectOne('/api/v1/projects/col1/stats').flush({ surfaces: 4, lines: 0 });
    s.http.expectOne('/api/v1/projects/col1/review-summary').flush({ needsAdjudication: 0 });
    s.fixture.detectChanges();
    const content = s.fixture.nativeElement.textContent;
    expect(content).toContain('Added 2 pages from the PDF.');
    expect(content.indexOf(`${file.name} · page 1`)).toBeLessThan(content.indexOf(`${file.name} · page 2`));
    expect(s.view()).toBe(original);
  });

  it('queues a selected page and refreshes it after the worker publishes its result', fakeAsync(() => {
    const s = setup(); tick(); s.fixture.detectChanges();
    const previous = s.component.payloads()['col1'];
    const object = previous.objects[0];
    const [first, second] = object.surfaces;
    const prior = { ...previous, objects: [{ ...object, surfaces: [first, { ...second, captures: [{ id: 'cap2' }] }] }] };
    s.component.payloads.set({ col1: prior });
    s.fixture.detectChanges();
    const original = s.view();
    const checkbox = s.fixture.nativeElement.querySelector('input[aria-label="Select surf2 for layout"]') as HTMLInputElement;
    checkbox.checked = true;
    checkbox.dispatchEvent(new Event('change', { bubbles: true }));
    s.fixture.detectChanges();
    const commands = Array.from(s.fixture.nativeElement.querySelectorAll('button')) as HTMLButtonElement[];
    commands.find(button => button.textContent?.includes('Queue layout for selected pages'))!.click();
    const queued = s.http.expectOne('/api/v1/jobs');
    expect(queued.request.body).toEqual(jasmine.objectContaining({
      type: 'layout.project', projectId: 'col1', surfaceIds: ['surf2'], idempotencyKey: jasmine.any(String),
    }));
    queued.flush({ id: 'job-selected', type: 'layout.project', status: 'pending', retriesUsed: 0 });
    tick(1500);
    s.http.expectOne('/api/v1/jobs/job-selected').flush({ id: 'job-selected', type: 'layout.project',
      status: 'succeeded', retriesUsed: 0, outputs: [
        { entity: 'surf2', artifact: { algorithm: 'layout-page', digest: 'lines=2' } },
      ] });
    s.http.expectOne('/api/v1/projects/col1').flush(prior);
    s.http.expectOne('/api/v1/projects/col1/stats').flush({ surfaces: 2, lines: 2 });
    s.http.expectOne('/api/v1/projects/col1/review-summary').flush({ needsAdjudication: 0 });
    tick(1500);
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.textContent).toContain('Layout saved (2 lines)');
    expect(s.view()).toBe(original);
  }));

  it('selects each eligible group in one action and keeps the other group on clear', async () => {
    const s = await mounted();
    const previous = s.component.payloads()['col1'];
    const pages = [
      { id: 'surf1', captures: [{ id: 'cap1' }], lines: [], regions: [] },
      { id: 'surf2', captures: [{ id: 'cap2' }], lines: [], regions: [] },
      { id: 'surf3', captures: [{ id: 'cap3' }], lines: [{ id: 'ln3' }], regions: [] },
      { id: 'surf4', captures: [{ id: 'cap4' }], lines: [{ id: 'ln4' }], regions: [] },
      { id: 'surf5', captures: [], lines: [], regions: [] },
      { id: 'surf6', captures: [{ id: 'cap6' }], lines: [], regions: [{ id: 'reg6' }] },
    ];
    s.component.payloads.set({ col1: { ...previous, objects: [{ id: 'obj1', surfaces: pages }] } });
    s.fixture.detectChanges();
    const find = (text: string) => Array.from(s.fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
      .find(button => button.textContent?.trim() === text)!;
    find('Select all pages without layout').click();
    s.fixture.detectChanges();
    expect(s.component.layoutSelection()).toEqual(['surf1', 'surf2']);
    expect(s.component.recognitionSelection()).toEqual([]);
    find('Select all pages with lines').click();
    s.fixture.detectChanges();
    expect(s.component.recognitionSelection()).toEqual(['surf3', 'surf4']);
    find('Clear layout selection').click();
    s.fixture.detectChanges();
    expect(s.component.layoutSelection()).toEqual([]);
    expect(s.component.selectedJobPages()).toEqual(['surf3', 'surf4']);
    s.http.expectNone('/api/v1/jobs');
  });
});
