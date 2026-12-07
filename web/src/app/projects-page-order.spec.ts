import { ComponentFixture, DeferBlockBehavior, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ProjectsPage } from './projects-page';
import { setApiKey } from './auth';
import { clearCache } from './offline-cache-storage';
import type { ProjectPageList } from './api-client';
import { TEST_WORKSPACE_OWNER } from './workspace-testing.fixture.spec';

describe('Selected pages in collection display order', () => {
  const project = 'col-order';
  const projectRoute = '/api/v1/projects/' + project;
  const moveRoute = projectRoute + '/objects/obj-main/page-order';
  const list = [{ id: project, name: 'Test collection' }];
  const ids = ['surf-1', 'surf-2', 'surf-3'];
  const pages = ids.map((id, index) => ({
    id, kind: 'codex-page', externalRefs: { 'pdf:page': String(index + 1) },
    captures: [{ id: 'cap-' + (index + 1) }], lines: [], regions: [],
  }));
  const payload: ProjectPageList = {
    ...list[0], version: 1,
    objects: [{ id: 'obj-main', metadata: { 'pdf:browserFilename': 'Source.pdf' }, pageOrderEditable: true, surfaces: pages },
      { id: 'obj-publisher', pageOrderProtected: true, surfaces: [{ id: 'surf-protected', kind: 'codex-page',
        externalRefs: { 'iiif:label': 'Publisher folio' }, captures: [{ id: 'cap-published' }], lines: [], regions: [] }] }],
  };
  let fixture: ComponentFixture<ProjectsPage>;
  let http: HttpTestingController;

  beforeEach(() => {
    setApiKey('synthetic-page-order'); clearCache(); history.replaceState(null, '', '/');
    TestBed.configureTestingModule({
      imports: [ProjectsPage], providers: [provideHttpClient(), provideHttpClientTesting()],
      deferBlockBehavior: DeferBlockBehavior.Manual,
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProjectsPage);
  });

  afterEach(() => {
    fixture.destroy(); http.verify({ ignoreCancelled: true });
    setApiKey(''); clearCache(); history.replaceState(null, '', '/');
  });

  function open(role: 'Reader' | 'Annotator', draft: ProjectPageList = payload): void {
    const profile = { authenticated: true, mode: 'account', ...TEST_WORKSPACE_OWNER, name: 'Generated tester', role };
    fixture.detectChanges();
    http.expectOne('/api/v1/me').flush(profile);
    http.expectOne('/api/v1/projects').flush(list);
    fixture.componentInstance['select'](project);
    http.expectOne('/api/v1/me').flush(profile);
    http.expectOne(projectRoute).flush(draft);
    http.expectOne('/api/v1/projects').flush(list);
    http.expectOne(projectRoute + '/stats').flush({ surfaces: 4, lines: 0 });
    http.expectOne(projectRoute + '/review-summary').flush({ lines: [], needsAdjudication: 0 });
    fixture.detectChanges();
    for (const request of http.match('/api/v1/sessions')) request.flush([]);
  }

  function select(label: string): void {
    const match = [...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLInputElement>('input[type=checkbox]')]
      .find(node => node.getAttribute('aria-label')?.includes(label));
    expect(match).withContext(label).toBeDefined();
    match!.click();
    fixture.detectChanges();
  }

  function button(text: string): HTMLButtonElement | undefined {
    return [...(fixture.nativeElement as HTMLElement).querySelectorAll('app-object-page-order button')]
      .find(node => node.textContent?.trim() === text) as HTMLButtonElement | undefined;
  }

  function updated(order: string[], version = 2): ProjectPageList {
    return { ...payload, version, objects: [{ ...payload.objects[0], pagePresentationOrder: order }, payload.objects[1]] };
  }

  function currentPdfLabels(): string[] {
    return [...(fixture.nativeElement as HTMLElement).querySelectorAll('button.link')]
      .map(node => node.textContent!.trim())
      .filter(text => text.startsWith('Source.pdf'))
      .map(text => text.split(' (codex-page')[0]);
  }

  it('moves selected pages using the shown revision and verifies a compact read before reporting success', () => {
    open('Annotator');
    select('Source.pdf · page 3');
    select('Source.pdf · page 2');
    button('Move to top')!.click();
    fixture.detectChanges();
    const save = http.expectOne(moveRoute);
    expect(save.request.method).toBe('PUT');
    expect(save.request.body).toEqual({ projectVersion: 1, surfaceIds: [ids[2], ids[1]], beforeSurfaceId: ids[0] });
    expect(button('Move to top')!.disabled).toBeTrue();
    expect(currentPdfLabels()).toEqual(['Source.pdf · page 1', 'Source.pdf · page 2', 'Source.pdf · page 3']);
    const order = [ids[1], ids[2], ids[0]];
    save.flush({ objectId: 'obj-main', version: 2, changed: true, surfaceIds: order });
    const read = http.expectOne(projectRoute);
    expect(read.request.headers.get('X-Leviathan-Project-View')).toBe('pages');
    read.flush(updated(order));
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Page order saved.');
    expect(currentPdfLabels()).toEqual(['Source.pdf · page 2', 'Source.pdf · page 3', 'Source.pdf · page 1']);
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('input[aria-label^="Select Source.pdf"]:checked').length).toBe(2);
    expect(button('Move to top')!.disabled).toBeFalse();
  });

  it('re-reads a stale order without overwriting the concurrent change', () => {
    open('Annotator');
    select('Source.pdf · page 1');
    button('Move to bottom')!.click();
    const save = http.expectOne(moveRoute);
    save.flush({}, { status: 412, statusText: 'Precondition Failed' });
    http.expectOne(projectRoute).flush(updated([ids[2], ids[0], ids[1]], 3));
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Pages changed in this collection. Review the latest order.');
    expect(currentPdfLabels()).toEqual(['Source.pdf · page 3', 'Source.pdf · page 1', 'Source.pdf · page 2']);
    http.expectNone(moveRoute);
  });

  it('gives an explicit publisher-order explanation and withholds controls for cross-document selections', () => {
    open('Annotator');
    select('Publisher folio');
    expect(fixture.nativeElement.querySelector('app-object-page-order').textContent).toContain("publisher's page order");
    expect(button('Move to top')).toBeUndefined();
    select('Source.pdf · page 1');
    expect(button('Move to bottom')).toBeUndefined();
    http.expectNone(moveRoute);
  });

  it('shows the saved order to readers without offering modification', () => {
    open('Reader', updated([ids[2], ids[1], ids[0]]));
    expect(fixture.nativeElement.querySelector('app-object-page-order')).toBeNull();
    expect(currentPdfLabels()).toEqual(['Source.pdf · page 3', 'Source.pdf · page 2', 'Source.pdf · page 1']);
    http.expectNone(moveRoute);
  });

  it('uses the persisted display order for selected PAGE archive targets', () => {
    const prepared = updated([ids[2], ids[1], ids[0]]);
    prepared.objects[0].surfaces = pages.map((page, index) => {
      const capture = page.captures[0].id;
      return { ...page, lines: [{ id: 'ln-' + index }], captures: [{ id: capture, frame: { imageRef: capture } }] };
    });
    open('Annotator', prepared);
    select('Source.pdf · page 1');
    select('Source.pdf · page 3');
    const exportButton = [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')]
      .find(node => node.textContent?.trim() === 'Download selected PAGE ZIP')!;
    exportButton.click();
    http.expectOne(projectRoute).flush(prepared);
    const zip = http.expectOne(request => request.url === projectRoute + '/page-layout.zip');
    expect(zip.request.params.getAll('target')).toEqual(['surf-3~cap-3~cap-3', 'surf-1~cap-1~cap-1']);
    zip.flush(new Blob(), { status: 412, statusText: 'Precondition Failed' });
  });

  for (const changed of [false, true]) {
    it(`handles source-archive checksum ${changed ? 'drift' : 'binding'} before fetching the ZIP`, () => {
      const prepared = updated([ids[2], ids[1], ids[0]]);
      prepared.objects[0].surfaces = pages.map((page, index) => {
        const capture = page.captures[0].id;
        return { ...page, lines: [{ id: 'ln-' + index }], captures: [{ id: capture, frame: {
          imageRef: capture, imageChecksum: { algorithm: 'sha256', digest: 'a'.repeat(64) },
        } }] };
      });
      open('Annotator', prepared);
      select('Source.pdf · page 1');
      select('Source.pdf · page 3');
      const download = [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')]
        .find(node => node.textContent?.trim() === 'Download selected PAGE and images')!;
      const clicked = spyOn(HTMLAnchorElement.prototype, 'click');
      download.click();
      const reloaded: ProjectPageList = JSON.parse(JSON.stringify(prepared));
      if (changed) reloaded.objects[0].surfaces[0].captures[0].frame!.imageChecksum!.digest = 'b'.repeat(64);
      http.expectOne(projectRoute).flush(reloaded);
      const packaged = projectRoute + '/page-source-layout.zip';
      http.expectNone(request => request.url === projectRoute + '/page-layout.zip');
      if (changed) {
        http.expectNone(request => request.url === packaged);
        fixture.detectChanges();
        expect(fixture.nativeElement.textContent).toContain('The selected pages changed.');
        expect(clicked).not.toHaveBeenCalled();
      } else {
        const archive = http.expectOne(request => request.url === packaged);
        expect(archive.request.params.get('version')).toBe('2');
        expect(archive.request.params.getAll('target')).toEqual(['surf-3~cap-3~cap-3', 'surf-1~cap-1~cap-1']);
        archive.flush(new Blob(['mock-archive'], { type: 'application/zip' }));
        fixture.detectChanges();
        expect(fixture.nativeElement.textContent).toContain('PAGE and images ZIP ready.');
        expect(clicked).toHaveBeenCalledTimes(1);
      }
    });
  }
});
