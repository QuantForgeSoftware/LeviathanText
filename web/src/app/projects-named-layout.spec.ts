import { ComponentFixture, DeferBlockBehavior, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ProjectsPage } from './projects-page';
import { setApiKey } from './auth';
import { clearCache } from './offline-cache-storage';
import { TEST_WORKSPACE_OWNER } from './workspace-testing.fixture.spec';

describe('Named layout queue for selected pages', () => {
  const projectId = 'col-named', collection = '/api/v1/projects/' + projectId;
  const rows = [{ id: projectId, name: 'Selected layout' }];
  const profile = { name: 'vienna', label: 'Vienna dense lines', version: 'c'.repeat(64) };
  const principal = { authenticated: true, mode: 'account', ...TEST_WORKSPACE_OWNER, name: 'Editor', role: 'Annotator' };
  const stage = collection + '/layout-profile-jobs';
  const layoutProfiles = collection + '/surfaces/surf-first/layout-profiles';
  const page = (suffix: string, digest: string) => ({
    id: 'surf-' + suffix, kind: 'codex-page', lines: [], regions: [],
    captures: [{ id: 'cap-' + suffix, frame: { imageRef: 'cap-' + suffix, imageChecksum: { algorithm: 'sha256', digest } } }],
  });
  let fixture: ComponentFixture<ProjectsPage>;
  let http: HttpTestingController;
  let root: HTMLElement;

  beforeEach(() => {
    setApiKey('generated-layout-account'); clearCache(); history.replaceState(null, '', '/');
    TestBed.configureTestingModule({
      imports: [ProjectsPage], providers: [provideHttpClient(), provideHttpClientTesting()],
      deferBlockBehavior: DeferBlockBehavior.Manual,
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProjectsPage);
    root = fixture.nativeElement;
    fixture.detectChanges();
    http.expectOne('/api/v1/me').flush(principal);
    http.expectOne('/api/v1/projects').flush(rows);
    fixture.componentInstance['select'](projectId);
    http.expectOne('/api/v1/me').flush(principal);
    http.expectOne(collection).flush({ ...rows[0], version: 2, objects: [{ id: 'obj-source',
      surfaces: [page('first', 'a'.repeat(64)), page('second', 'b'.repeat(64))] }] });
    http.expectOne('/api/v1/projects').flush(rows);
    http.expectOne(collection + '/stats').flush({ surfaces: 2, lines: 0 });
    http.expectOne(collection + '/review-summary').flush({ lines: [], needsAdjudication: 0 });
    fixture.detectChanges();
    for (const pending of http.match('/api/v1/sessions')) pending.flush([]);
  });

  afterEach(() => {
    fixture.destroy(); http.verify({ ignoreCancelled: true });
    setApiKey(''); clearCache(); history.replaceState(null, '', '/');
  });

  function pick(suffix: string): void {
    root.querySelector<HTMLInputElement>(`input[aria-label="Select surf-${suffix} for layout"]`)!.click();
    fixture.detectChanges();
  }

  function button(label: string): HTMLButtonElement | undefined {
    return [...root.querySelectorAll<HTMLButtonElement>('button')].find(control => control.textContent?.trim() === label);
  }

  function load(): void {
    pick('first'); pick('second');
    button('Load layout profiles for selection')!.click();
  }

  it('queues only the exact selected source frames and named profile version', () => {
    load();
    http.expectOne(layoutProfiles).flush([profile]);
    fixture.detectChanges();
    const select = [...root.querySelectorAll('label')].find(item => item.textContent?.startsWith('Layout profile'))!
      .querySelector('select')!;
    select.value = profile.name;
    select.dispatchEvent(new Event('change', { bubbles: true }));
    fixture.detectChanges();
    button('Queue named layout')!.click();
    const job = http.expectOne(stage);
    expect(job.request.body).toEqual({
      idempotencyKey: jasmine.any(String), kind: 'codex-page', profileName: 'vienna', profileVersion: profile.version,
      pages: [
        { surfaceId: 'surf-first', captureId: 'cap-first', frameRef: 'cap-first', sha256: 'a'.repeat(64) },
        { surfaceId: 'surf-second', captureId: 'cap-second', frameRef: 'cap-second', sha256: 'b'.repeat(64) },
      ],
    });
    job.flush({ id: 'job-named', type: 'layout.project', status: 'pending', outputs: [] });
    http.expectNone('/api/v1/jobs');
    http.expectNone(req => req.url.includes('/detect-layout'));
  });

  it('discards the profile list when the capture-bound selection changes', () => {
    load();
    const pending = http.expectOne(layoutProfiles);
    pick('second');
    if (!pending.cancelled) pending.flush([profile]);
    fixture.detectChanges();
    expect(button('Queue named layout')).toBeUndefined();
    http.expectNone(stage);
  });
});
