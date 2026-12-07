import { ComponentFixture, DeferBlockBehavior, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ProjectsPage } from './projects-page';
import { setApiKey } from './auth';
import { clearCache } from './offline-cache-storage';
import { TEST_WORKSPACE_OWNER } from './workspace-testing.fixture.spec';

describe('Selected reviewed training dataset', () => {
  const projectId = 'col-reviewed', projectUrl = '/api/v1/projects/' + projectId;
  const rows = [{ id: projectId, name: 'Generated corpus' }];
  const profile = { authenticated: true, mode: 'account', ...TEST_WORKSPACE_OWNER, name: 'Editor', role: 'Annotator' };
  const digest = (suffix: string) => suffix.repeat(64);
  const page = (id: string, checksum: string) => ({
    id: 'surf-' + id, kind: 'codex-page', lines: [{ id: 'ln-' + id }], regions: [],
    captures: [{ id: 'cap-' + id, frame: { imageRef: 'cap-' + id, imageChecksum: { algorithm: 'sha256', digest: checksum } } }],
  });
  const body = {
    ...rows[0], version: 17, objects: [
      { id: 'obj-train', surfaces: [page('recto', digest('a')), page('verso', digest('b'))] },
      { id: 'obj-dev', surfaces: [page('held', digest('c'))] },
    ],
  };
  const route = projectUrl + '/reviewed-dataset.zip';
  let fixture: ComponentFixture<ProjectsPage>;
  let http: HttpTestingController;
  let root: HTMLElement;

  beforeEach(() => {
    setApiKey('generated-dataset-access'); clearCache(); history.replaceState(null, '', '/');
    TestBed.configureTestingModule({
      imports: [ProjectsPage], providers: [provideHttpClient(), provideHttpClientTesting()],
      deferBlockBehavior: DeferBlockBehavior.Manual,
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProjectsPage);
    root = fixture.nativeElement;
    fixture.detectChanges();
    http.expectOne('/api/v1/me').flush(profile);
    http.expectOne('/api/v1/projects').flush(rows);
    fixture.componentInstance['select'](projectId);
    http.expectOne('/api/v1/me').flush(profile);
    http.expectOne(projectUrl).flush(body);
    http.expectOne('/api/v1/projects').flush(rows);
    http.expectOne(projectUrl + '/stats').flush({ surfaces: 3, lines: 3 });
    http.expectOne(projectUrl + '/review-summary').flush({ lines: [], needsAdjudication: 0 });
    fixture.detectChanges();
    for (const pending of http.match('/api/v1/sessions')) pending.flush([]);
  });

  afterEach(() => {
    fixture.destroy(); http.verify({ ignoreCancelled: true });
    setApiKey(''); clearCache(); history.replaceState(null, '', '/');
  });

  function select(id: string): void {
    root.querySelector<HTMLInputElement>(`input[aria-label="Select surf-${id} for OCR"]`)!.click();
    fixture.detectChanges();
  }

  function openAssignments(): HTMLSelectElement[] {
    select('recto'); select('verso'); select('held');
    const panel = root.querySelector('app-reviewed-dataset-panel details')!;
    panel.querySelector('summary')!.click();
    return [...panel.querySelectorAll('select')];
  }

  function choose(select: HTMLSelectElement, split: string): void {
    select.value = split;
    select.dispatchEvent(new Event('change', { bubbles: true }));
    fixture.detectChanges();
  }

  function download(): HTMLButtonElement {
    return root.querySelector<HTMLButtonElement>('app-reviewed-dataset-panel button')!;
  }

  it('assigns both sides of a selected object with one control and downloads the exact version', () => {
    const choices = openAssignments();
    expect(choices.length).toBe(2);
    expect(download().disabled).toBeTrue();
    choose(choices[0], 'train');
    choose(choices[1], 'train');
    expect(download().disabled).toBeTrue();
    http.expectNone(request => request.url === route);
    choose(choices[1], 'dev');
    expect(download().disabled).toBeFalse();
    const save = spyOn(HTMLAnchorElement.prototype, 'click');
    download().click();
    const request = http.expectOne(candidate => candidate.url === route);
    expect(request.request.method).toBe('GET');
    expect(request.request.params.get('version')).toBe('17');
    expect(request.request.params.getAll('target')).toEqual([
      'train~obj-train~surf-recto~cap-recto~cap-recto~' + digest('a'),
      'train~obj-train~surf-verso~cap-verso~cap-verso~' + digest('b'),
      'dev~obj-dev~surf-held~cap-held~cap-held~' + digest('c'),
    ]);
    request.flush(new Blob(['mock archive'], { type: 'application/zip' }));
    fixture.detectChanges();
    expect(root.textContent).toContain('Reviewed dataset ready.');
    expect(save).toHaveBeenCalledTimes(1);
    http.expectNone(projectUrl + '/training-export');
  });

  it('refuses to download a response for a selection superseded while awaiting export', () => {
    const choices = openAssignments();
    choose(choices[0], 'train'); choose(choices[1], 'dev');
    const save = spyOn(HTMLAnchorElement.prototype, 'click');
    download().click();
    const request = http.expectOne(candidate => candidate.url === route);
    select('verso');
    if (!request.cancelled) request.flush(new Blob(['mock archive'], { type: 'application/zip' }));
    fixture.detectChanges();
    expect(save).not.toHaveBeenCalled();
  });
});
