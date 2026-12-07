import { ComponentFixture, DeferBlockBehavior, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { setApiKey } from './auth';
import { clearCache } from './offline-cache-storage';
import { ProjectsPage } from './projects-page';
import { TEST_WORKSPACE_OWNER } from './workspace-testing.fixture.spec';

describe('Local IIIF manifest intake', () => {
  const project = 'col-iiif';
  const route = `/api/v1/projects/${project}/upload-iiif`;
  const rows = [{ id: project, name: 'Generated IIIF collection' }, { id: 'col-other', name: 'Other collection' }];
  const digest = 'a'.repeat(64);
  const preview = {
    manifestSha256: digest, manifestLabel: 'Greek manuscript',
    rightsStatement: 'Collection credit', rightsUri: 'https://example.invalid/license',
    pages: [
      { canvasId: 'https://example.invalid/canvas/12', canvasLabel: 'Leaf 12v' },
      { canvasId: 'https://example.invalid/canvas/2', canvasLabel: 'Leaf 2r' },
    ],
    warnings: ['1 canvas without a supported image body was skipped'],
  };
  let fixture: ComponentFixture<ProjectsPage>;
  let http: HttpTestingController;

  beforeEach(() => {
    setApiKey('generated-iiif-admission'); clearCache();
    history.replaceState(null, '', '/');
    TestBed.configureTestingModule({
      imports: [ProjectsPage], providers: [provideHttpClient(), provideHttpClientTesting()],
      deferBlockBehavior: DeferBlockBehavior.Manual,
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProjectsPage);
  });

  afterEach(() => {
    fixture.destroy();
    http.verify({ ignoreCancelled: true });
    setApiKey(''); clearCache(); history.replaceState(null, '', '/');
  });

  function summary(id: string, surfaces = 0): void {
    http.expectOne(`/api/v1/projects/${id}/stats`).flush({
      surfaces, lines: 0, transcribedLines: 0, annotations: 0, flaggedLines: 0,
    });
    http.expectOne(`/api/v1/projects/${id}/review-summary`).flush({
      transcribedLines: 0, reviewedLines: 0, doubleReviewedLines: 0, disputedLines: 0,
      needsAdjudication: 0, lines: [],
    });
  }

  function choose(id: string, role: 'Admin' | 'Annotator'): void {
    const profile = { authenticated: true, mode: 'account', ...TEST_WORKSPACE_OWNER, name: 'Generated tester', role };
    fixture.componentInstance['select'](id);
    http.expectOne('/api/v1/me').flush(profile);
    http.expectOne(`/api/v1/projects/${id}`).flush({ id, name: 'Generated IIIF collection', objects: [] });
    http.expectOne('/api/v1/projects').flush(rows);
    summary(id);
    fixture.detectChanges();
    for (const request of http.match('/api/v1/sessions')) request.flush([]);
  }

  function open(role: 'Admin' | 'Annotator'): void {
    fixture.detectChanges();
    http.expectOne('/api/v1/me').flush({ authenticated: true, mode: 'account', ...TEST_WORKSPACE_OWNER, name: 'Generated tester', role });
    http.expectOne('/api/v1/projects').flush(rows);
    choose(project, role);
  }

  const selector = 'input[accept*="application/ld+json"]';
  function pick(): File {
    const file = new File(['{"type":"Manifest"}'], 'local manuscript.json', { type: 'application/ld+json' });
    const target = fixture.nativeElement.querySelector(selector) as HTMLInputElement;
    const files = new DataTransfer();
    files.items.add(file);
    target.files = files.files;
    target.dispatchEvent(new Event('change', { bubbles: true }));
    fixture.detectChanges();
    return file;
  }

  for (const reused of [false, true]) {
    it(`previews exact bytes and shows the saved pages in order after ${reused ? 'an identical retry' : 'import'}`, () => {
      open('Admin');
      const file = pick();
      const pending = http.expectOne(request => request.url === route && request.params.get('preview') === 'true');
      expect(pending.request.method).toBe('POST');
      expect(pending.request.body).toBe(file);
      expect(pending.request.headers.get('Content-Type')).toBe('application/octet-stream');
      pending.flush(preview);
      fixture.detectChanges();
      expect(fixture.nativeElement.textContent).toContain('Collection credit');
      expect(fixture.nativeElement.textContent.indexOf('Leaf 12v')).toBeLessThan(fixture.nativeElement.textContent.indexOf('Leaf 2r'));
      http.expectNone(request => request.url === route && !request.params.has('preview'));

      const button = [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')]
        .find(item => item.textContent?.trim() === 'Import manuscript pages')!;
      button.click();
      const save = http.expectOne(request => request.url === route && !request.params.has('preview'));
      expect(save.request.body).toBe(file);
      expect(save.request.headers.get('If-Match')).toBe(`"${digest}"`);
      const pages = [{ surfaceId: 'surf-12', captureId: 'cap-12' }, { surfaceId: 'surf-2', captureId: 'cap-2' }];
      save.flush({ objectId: 'obj-iiif', manifestSha256: digest, pages, reused });
      const reread = http.expectOne(`/api/v1/projects/${project}`);
      expect(reread.request.headers.get('X-Leviathan-Project-View')).toBe('pages');
      reread.flush({ id: project, name: 'Generated IIIF collection', objects: [{ id: 'obj-iiif',
        surfaces: pages.map((page, index) => ({ id: page.surfaceId, kind: 'codex-page',
          externalRefs: { 'iiif:label': preview.pages[index].canvasLabel }, lines: [], regions: [],
          captures: [{ id: page.captureId }] })),
      }] });
      summary(project, 2);
      fixture.detectChanges();
      expect(fixture.nativeElement.textContent).toContain(reused ? 'This IIIF manifest is already in the collection.'
        : 'Added 2 pages from the IIIF manifest.');
      expect(fixture.nativeElement.querySelector('app-surface-view')).toBeNull();
      expect(fixture.nativeElement.textContent.indexOf('Leaf 12v')).toBeLessThan(fixture.nativeElement.textContent.indexOf('Leaf 2r'));
      http.expectNone(request => request.url.includes('/display') || request.url.startsWith('http'));
    });
  }

  it('keeps manifest import administrator-only', () => {
    open('Annotator');
    expect(fixture.nativeElement.querySelector(selector)).toBeNull();
    const file = new File(['{}'], 'manifest.json');
    fixture.componentInstance['previewIiif']({ target: { files: { item: () => file }, value: '' } } as unknown as Event);
    http.expectNone(request => request.url.includes('upload-iiif'));
  });

  it('discards a preview after selecting another collection', () => {
    open('Admin');
    pick();
    const pending = http.expectOne(request => request.url === route && request.params.get('preview') === 'true');
    choose('col-other', 'Admin');
    if (!pending.cancelled) pending.flush(preview);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).not.toContain('Leaf 12v');
    expect(fixture.nativeElement.textContent).not.toContain('Import manuscript pages');
    http.expectNone(request => request.url.includes('upload-iiif'));
  });
});
