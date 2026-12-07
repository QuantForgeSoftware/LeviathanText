import { TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { ApiClient, PageSourceArchivePreview, PageSourceArchiveReceipt, ProjectPageList } from './api-client';
import { PageSourceArchivePanel } from './page-source-archive-panel';
import { provideWorkspaceTestAccess } from './workspace-testing.fixture.spec';

describe('PAGE and images ZIP browser intake', () => {
  const first = 'a'.repeat(64), second = 'b'.repeat(64), manifest = 'c'.repeat(64), archive = 'd'.repeat(64);
  const pages: PageSourceArchivePreview['pages'] = [
    { position: 1, imageFilename: 'first.png', pageMember: 'page/001.page.xml', width: 400, height: 700,
      regionCount: 2, lineCount: 3, imageSha256: first, pageMemberSha256: '1'.repeat(64), issues: [] },
    { position: 2, imageFilename: 'second.jpg', pageMember: 'page/002.page.xml', width: 500, height: 800,
      regionCount: 1, lineCount: 4, imageSha256: second, pageMemberSha256: '2'.repeat(64), issues: [] },
  ];
  const preview: PageSourceArchivePreview = { archiveSha256: archive, manifestSha256: manifest, format: 'leviathan-page', pages };
  const savedPages = pages.map(page => ({ position: page.position, imageFilename: page.imageFilename, imageSha256: page.imageSha256,
    objectId: `obj-${page.position}`, surfaceId: `surf-${page.position}`, captureId: `cap-${page.position}` }));
  const receipt: PageSourceArchiveReceipt = { archiveSha256: archive, manifestSha256: manifest, version: 7, reused: true, pages: savedPages };
  const project: ProjectPageList = { id: 'col-archive', name: 'generated', version: 7, objects: savedPages.map(row => ({ id: row.objectId,
    surfaces: [{ id: row.surfaceId, kind: 'codex-page', externalRefs: { 'upload:filename': row.imageFilename }, lines: [], regions: [],
      captures: [{ id: row.captureId, frame: { imageRef: row.captureId, imageChecksum: { algorithm: 'sha256', digest: row.imageSha256 } } }] }] })) };

  function setup(role: 'Annotator' | 'Reader' = 'Annotator') {
    const api = { previewPageSourceArchive: jasmine.createSpy('preview source ZIP').and.returnValue(of(preview)),
      uploadPageSourceArchive: jasmine.createSpy('upload source ZIP').and.returnValue(of(receipt)),
      loadProjectPageList: jasmine.createSpy('reopen selected collection').and.returnValue(of(project)) };
    TestBed.configureTestingModule({ imports: [PageSourceArchivePanel], providers: [
      { provide: ApiClient, useValue: api }, provideWorkspaceTestAccess({ projectId: project.id, role }),
    ] });
    const fixture = TestBed.createComponent(PageSourceArchivePanel);
    fixture.componentRef.setInput('projectId', project.id); fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const file = new File(['bounded fixture'], 'page-images.zip');
    const choose = () => {
      const input = root.querySelector<HTMLInputElement>('input[type=file]')!;
      const data = new DataTransfer(); data.items.add(file); input.files = data.files;
      input.dispatchEvent(new Event('change', { bubbles: true })); fixture.detectChanges();
    };
    const confirm = () => { root.querySelector<HTMLButtonElement>('button')!.click(); fixture.detectChanges(); };
    const imported = jasmine.createSpy('confirmed collection');
    fixture.componentInstance.imported.subscribe(imported);
    return { api, fixture, root, file, choose, confirm, imported };
  }

  it('shows the approved pairings and retries the very same file after a lost response', () => {
    const t = setup();
    t.choose();
    expect(t.api.previewPageSourceArchive).toHaveBeenCalledOnceWith(project.id, t.file);
    expect(t.api.uploadPageSourceArchive).not.toHaveBeenCalled();
    const table = [...t.root.querySelectorAll('tbody tr')].map(row => row.textContent);
    expect(table[0]).toContain('first.png'); expect(table[0]).toContain('400 × 700');
    expect(table[1]).toContain('page/002.page.xml'); expect(table[1]).toContain('500 × 800');
    t.api.uploadPageSourceArchive.and.returnValue(throwError(() => ({ status: 0 })));
    t.confirm();
    expect(t.root.textContent).toContain('Retry the same archive');
    expect(t.imported).not.toHaveBeenCalled();
    t.api.uploadPageSourceArchive.and.returnValue(of(receipt));
    t.confirm();
    expect(t.api.uploadPageSourceArchive.calls.allArgs()).toEqual([[project.id, t.file, archive], [project.id, t.file, archive]]);
    expect(t.imported).toHaveBeenCalledOnceWith(project);
    expect(t.root.textContent).toContain('already in the collection');
  });

  it('requires the confirmed archive manifest and registered crop frame', () => {
    const t = setup();
    t.choose();
    t.api.uploadPageSourceArchive.and.returnValue(of({ ...receipt, manifestSha256: '8'.repeat(64) }));
    t.confirm();
    expect(t.api.loadProjectPageList).not.toHaveBeenCalled();
    expect(t.imported).not.toHaveBeenCalled();
    t.api.uploadPageSourceArchive.and.returnValue(of(receipt));
    t.api.loadProjectPageList.and.returnValue(of({ ...project, objects: [...project.objects].reverse() }));
    t.confirm();
    expect(t.imported).not.toHaveBeenCalled();
    expect(t.root.textContent).toContain('Retry the same archive');
  });

  it('clears an old preview when another collection is selected and refuses a late reply', () => {
    const t = setup(), pending = new Subject<PageSourceArchivePreview>();
    t.api.previewPageSourceArchive.and.returnValue(pending);
    t.choose();
    t.fixture.componentRef.setInput('projectId', 'col-other'); t.fixture.detectChanges();
    pending.next(preview); pending.complete(); t.fixture.detectChanges();
    expect(t.root.querySelector('table')).toBeNull();
    expect(t.root.querySelector('button')).toBeNull();
    expect(t.imported).not.toHaveBeenCalled();
  });

  it('refuses a reader preview even if the file input receives a local event', () => {
    const t = setup('Reader');
    t.choose();
    expect(t.api.previewPageSourceArchive).not.toHaveBeenCalled();
    expect(t.api.uploadPageSourceArchive).not.toHaveBeenCalled();
  });
});
