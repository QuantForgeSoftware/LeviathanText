import { TEST_WORKSPACE_OWNER } from './workspace-testing.fixture.spec';
const freshProfile = { authenticated: true, mode: 'account', ...TEST_WORKSPACE_OWNER, name: 'Generated reviewer', role: 'Reviewer' };
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Subject, ReplaySubject, of } from 'rxjs';
import { controlledWorkspaceApi } from './workspace-controlled-api.fixture.spec';
import { ApiClient } from './api-client';
import { ProjectsPage } from './projects-page';
import { ApiKeyStorageKey, setApiKey } from './auth';
import { CacheAuthorityRevisionStorageKey, clearCache } from './offline-cache-storage';

/** Generated callback scheduling cases. Child editor ownership is deliberately outside this suite. */
describe('ProjectsPage asynchronous intent', () => {
  let page: any;
  let fixture: ComponentFixture<ProjectsPage>;
  let list: Subject<any>;
  let statistics: Subject<any>[];
  let reviews: Subject<any>[];
  let loads: Subject<any>[];
  let searches: Subject<any>[];
  let imports: Subject<any>[];
  let pdf: Subject<Blob>;
  let html: Subject<string>;
  let create: Subject<any>;
  let originalKey: string | null;
  const hit = (text: string) => ({ totalHits: 1, truncated: false, hits: [{ surfaceId: 's', lineId: 'l', revisionId: 'r', layer: 'L1Diplomatic', snippet: text, match: { start: 0, end: 1 } }] });
  const input = (value: string) => ({ target: { value } }) as unknown as Event;
  function deferredFile() {
    let resolve!: (value: string) => void;
    let reject!: (reason: unknown) => void;
    const promise = new Promise<string>((yes, no) => { resolve = yes; reject = no; });
    return { resolve, reject, event: { target: { files: [{ text: () => promise }] } } as unknown as Event };
  }
  async function settle() { await Promise.resolve(); await Promise.resolve(); }
  beforeEach(() => {
    originalKey = localStorage.getItem('leviathan:api-key');
    setApiKey('generated-A'); clearCache();
    window.history.replaceState(null, '', '/');
    TestBed.configureTestingModule({ imports: [ProjectsPage], providers: [provideHttpClient(), provideHttpClientTesting()] });
    list = new ReplaySubject(1); statistics = []; reviews = []; loads = []; searches = []; imports = [];
    pdf = new Subject(); html = new Subject(); create = new Subject();
    spyOn(ApiClient.prototype, 'me').and.returnValue(of(freshProfile as any));
    spyOn(ApiClient.prototype, 'listProjectsFresh').and.returnValue(list);
    spyOn(ApiClient.prototype, 'stats').and.callFake(() => { const s = new Subject<any>(); statistics.push(s); return s; });
    spyOn(ApiClient.prototype, 'reviewSummary').and.callFake(() => { const s = new Subject<any>(); reviews.push(s); return s; });
    spyOn(ApiClient.prototype, 'loadProjectPageList').and.callFake(id => { const s = new ReplaySubject<any>(1); loads.push(s); s.next({ id, name: 'initial ' + id, objects: [] }); return s; });
    spyOn(ApiClient.prototype, 'search').and.callFake(() => { const s = new Subject<any>(); searches.push(s); return s; });
    spyOn(ApiClient.prototype, 'importLineText').and.callFake(() => { const s = new Subject<any>(); imports.push(s); return s; });
    spyOn(ApiClient.prototype, 'projectSearchablePdf').and.returnValue(pdf);
    spyOn(ApiClient.prototype, 'projectEditionHtml').and.returnValue(html);
    spyOn(ApiClient.prototype, 'createProject').and.returnValue(create);
    // Endpoint prototype spies bypass HttpClient. Reproduce only the public scoped
    // transport's admission/response fence using its ACTUAL captured intent; the
    // coordinator and fresh identity checks remain real. Real HTTP has separate tests.
    spyOn(ApiClient.prototype, 'forWorkspaceRequest').and.callFake(function(this: ApiClient, intent) { return controlledWorkspaceApi(this, intent); });
    // No detectChanges: these are controller callback tests, not child editor mocks or cache tests.
    fixture = TestBed.createComponent(ProjectsPage);
    page = fixture.componentInstance;
    list.next([{ id: 'A', name: 'generated A' }, { id: 'B', name: 'generated B' }]);
    page.select('A');
  });
  afterEach(() => {
    TestBed.resetTestingModule();
    setApiKey(originalKey ?? ''); clearCache();
    window.history.replaceState(null, '', '/');
  });

  it('does not install old statistics, review or payload after selecting another collection', () => {
    (ApiClient.prototype.loadProjectPageList as jasmine.Spy).and.callFake(() => { const s = new Subject<any>(); loads.push(s); return s; });
    page.select('B');
    loads[1].next({ id: 'B', name: 'current', objects: [] });
    statistics[1].next({ lines: 2 }); reviews[1].next({ needsAdjudication: 2 });
    statistics[0].next({ lines: 900 }); reviews[0].next({ needsAdjudication: 900 });
    loads[0].next({ id: 'A', name: 'stale', objects: [] });
    expect(page.stats().lines).toBe(2); expect(page.review().needsAdjudication).toBe(2);
    expect(page.payloads()['A'].name).toBe('initial A'); expect(page.payloads()['B'].name).toBe('current');
  });
  it('rejects original A callbacks after selection A to B to A, including stale errors', () => {
    page.select('B'); page.select('A');
    statistics[2].next({ lines: 3 }); reviews[2].next({ needsAdjudication: 3 });
    statistics[0].error(new Error('old')); reviews[0].error(new Error('old'));
    loads[0].next({ id: 'A', name: 'old A', objects: [] });
    expect(page.stats().lines).toBe(3); expect(page.review().needsAdjudication).toBe(3);
    expect(page.payloads()['A'].name).toBe('initial A');
  });
  it('refreshes only review status and ignores earlier status responses for the same collection', () => {
    reviews[0].next({ needsAdjudication: 0 });
    page.refreshReview(); page.refreshReview();
    expect(statistics.length).toBe(1);
    expect(ApiClient.prototype.reviewSummary).toHaveBeenCalledWith('A', 'generated-A');
    reviews[2].next({ needsAdjudication: 2 });
    reviews[1].next({ needsAdjudication: 1 });
    expect(page.review().needsAdjudication).toBe(2);
    page.refreshReview(); reviews[3].error(new Error('generated refresh error'));
    expect(page.review().needsAdjudication).toBe(2);
  });
  it('expands the loaded adjudication list only for the current collection', () => {
    const lines = Array.from({ length: 18 }, (_, index) => ({ lineId: `generated-line-${index}`, needsAdjudication: true }));
    const summary = { lines, needsAdjudication: lines.length };
    reviews[0].next(summary);
    expect(page.adjudicationLines()).toEqual(lines.slice(0, 10));
    page.toggleAdjudication();
    expect(page.adjudicationLines()).toEqual(lines);
    expect(reviews.length).toBe(1);
    page.select('B'); reviews[1].next(summary);
    expect(page.adjudicationLines()).toEqual(lines.slice(0, 10));
  });
  it('reclassifies only the currently shown source after a confirmed PAGE attachment', () => {
    const surface = { id: 'source-a', regions: [], lines: [], captures: [{ id: 'capture-a', frame: { imageRef: 'frame-a' } }] };
    const before = { id: 'A', name: 'generated A', version: 5, objects: [{ id: 'source-object', surfaces: [surface] }] };
    const untouched = { id: 'B', name: 'generated B', version: 2, objects: [] };
    page.payloads.set({ A: before, B: untouched });
    page.openSurface(surface.id);
    page.selectedJobPages.set([surface.id, 'another-selected-surface']);
    const attached = { ...surface, lines: [{ id: 'line-a' }] };
    const result = { ...before, version: 6, objects: [{ ...before.objects[0], surfaces: [attached] }] };
    const event = { project: result, objectId: 'source-object', surfaceId: surface.id, captureId: 'capture-a', frameRef: 'frame-a' };
    page.applyPageLayoutAttachment({ ...event, frameRef: 'different-frame' });
    expect(page.payloads()['A']).toBe(before);
    page.applyPageLayoutAttachment(event);
    expect(page.payloads()['A']).toBe(result);
    expect(page.payloads()['B']).toBe(untouched);
    expect(page.selectedJobPages()).toEqual(['another-selected-surface']);
    expect(page.layoutJobPages()).toEqual([]);
    expect(page.preparedJobPages()).toEqual([attached]);
    page.applyPageLayoutAttachment({ ...event, project: { ...result, version: 4 } });
    expect(page.payloads()['A']).toBe(result);
    page.select('B');
    page.applyPageLayoutAttachment({ ...event, project: { ...result, version: 7 } });
    expect(page.payloads()['A']).toBe(result);
  });
  it('downloads only the selected standard PAGE frames from the freshly read project version', () => {
    const pages = ['one', 'two', 'unchecked'].map(id => ({
      id: 'surf-' + id, lines: [{ id: 'ln-' + id }], regions: [],
      captures: [{ id: 'cap-' + id, frame: { imageRef: 'cap-' + id } }],
    }));
    const snapshot = { id: 'A', name: 'generated A', version: 3, objects: [{ id: 'object', surfaces: pages }] };
    page.payloads.set({ A: snapshot });
    page.selectedJobPages.set([pages[1].id, pages[0].id]);
    (ApiClient.prototype.loadProjectPageList as jasmine.Spy).and.returnValue(of({ ...snapshot, version: 4 }));
    const requested = spyOn(ApiClient.prototype, 'selectedPageLayoutZip').and.returnValue(of(new Blob(['PK'], { type: 'application/zip' })));
    const downloaded = spyOn(HTMLAnchorElement.prototype, 'click');
    page.downloadSelectedPageLayouts();
    expect(requested).toHaveBeenCalledOnceWith('A', 4, [
      { surfaceId: 'surf-one', captureId: 'cap-one', frameRef: 'cap-one' },
      { surfaceId: 'surf-two', captureId: 'cap-two', frameRef: 'cap-two' },
    ]);
    expect(downloaded).toHaveBeenCalledTimes(1);
    expect(page.selectedJobPages()).toEqual(['surf-two', 'surf-one']);
  });
  it('discards an archive receipt when the selection changes in place', () => {
    const source = { id: 'surf-one', lines: [{ id: 'ln-one' }], regions: [],
      captures: [{ id: 'cap-one', frame: { imageRef: 'cap-one' } }] };
    const snapshot = { id: 'A', name: 'generated A', version: 3, objects: [{ id: 'object', surfaces: [source] }] };
    page.payloads.set({ A: snapshot });
    page.selectedJobPages.set([source.id]);
    (ApiClient.prototype.loadProjectPageList as jasmine.Spy).and.returnValue(of(snapshot));
    const archive = new Subject<Blob>();
    spyOn(ApiClient.prototype, 'selectedPageLayoutZip').and.returnValue(archive);
    const downloaded = spyOn(HTMLAnchorElement.prototype, 'click');
    page.downloadSelectedPageLayouts();
    page.selectedJobPages.set([]);
    archive.next(new Blob(['PK'], { type: 'application/zip' }));
    archive.complete();
    expect(downloaded).not.toHaveBeenCalled();
    expect(page.pageLayoutZipBusy()).toBeFalse();
  });
  it('keeps the newest search result when old success and error callbacks arrive', () => {
    page.query.set('alpha'); page.runSearch(); page.runSearch(); page.runSearch();
    searches[2].next(hit('newest')); searches[0].next(hit('old')); searches[1].error(new Error('old'));
    expect(page.searchHits()[0].snippet).toBe('newest'); expect(page.searchStatus()).toBe('1 hit(s)');
  });
  for (const change of ['query', 'mode', 'selection']) {
    it(`clears hits and invalidates an outstanding search on ${change} change`, () => {
      page.query.set('alpha'); page.runSearch(); searches[0].next(hit('visible'));
      page.runSearch();
      if (change === 'query') page.onQuery(input('beta'));
      else if (change === 'mode') page.onMode(input('base'));
      else page.select('B');
      expect(page.searchHits()).toEqual([]); expect(page.searchStatus()).toBe('');
      searches[1].next(hit('late')); expect(page.searchHits()).toEqual([]);
    });
  }
  for (const change of ['selection', 'layer', 'credentials', 'shared authority ABA', 'destroy']) {
    it(`does not submit deferred CSV after ${change} change`, async () => {
      const file = deferredFile(); page.onCsvFile(file.event);
      if (change === 'selection') { page.select('B'); page.select('A'); }
      else if (change === 'layer') { page.onImportLayer(input('L2Editorial')); page.onImportLayer(input('L1Diplomatic')); }
      else if (change === 'credentials') setApiKey('generated-B');
      else if (change === 'shared authority ABA') {
        // Model another updated tab completing A→B→A before queued storage events.
        localStorage.setItem(ApiKeyStorageKey, 'generated-B');
        localStorage.setItem(CacheAuthorityRevisionStorageKey, 'b'.repeat(32));
        localStorage.setItem(ApiKeyStorageKey, 'generated-A');
      }
      else fixture.destroy();
      file.resolve('line_id,text\nl,generated'); await settle();
      expect(ApiClient.prototype.importLineText).not.toHaveBeenCalled();
    });
  }
  it('submits only the latest selected file with its captured project, layer and credential', async () => {
    const old = deferredFile(); const current = deferredFile();
    page.onCsvFile(old.event); page.onCsvFile(current.event);
    current.resolve('current'); old.resolve('old'); await settle();
    expect(ApiClient.prototype.importLineText).toHaveBeenCalledOnceWith('A', 'current', 'L1Diplomatic', 'generated-A');
  });
  it('ignores an already submitted CSV acknowledgement after navigation without claiming rollback', async () => {
    const file = deferredFile(); page.onCsvFile(file.event); file.resolve('sent'); await settle();
    expect(imports.length).toBe(1); page.select('B');
    imports[0].next({ applied: 1, skipped: 0, rows: [] });
    expect(page.selectedId()).toBe('B'); expect(page.importStatus()).toBe('');
    expect(ApiClient.prototype.loadProjectPageList).toHaveBeenCalledTimes(2);
  });
  it('refreshes the current collection and retains successful import feedback', async () => {
    const file = deferredFile(); page.onCsvFile(file.event); file.resolve('current'); await settle();
    imports[0].next({ applied: 2, skipped: 1, rows: [
      { lineId: 'ln-first', applied: true }, { lineId: '', applied: false }, { lineId: 'ln-second', applied: true },
    ] });
    expect(page.selectedId()).toBe('A'); expect(page.importStatus()).toBe('applied 2, skipped 1');
    expect(ApiClient.prototype.loadProjectPageList).toHaveBeenCalledTimes(2);
  });
  const partialImport = {
    applied: 1, skipped: 2, rows: [
      { lineId: 'ln-saved', applied: true }, { lineId: 'ln-skipped', applied: false }, { lineId: '', applied: false },
    ],
    stopped: true, stopReason: 'write_access_lost', stoppedAtRow: 6, unattempted: 3,
  };
  const partialStatus = 'Import stopped at logical CSV record 6: write access was denied. '
    + '1 applied, 2 skipped, 1 denied, 3 later records unattempted. '
    + 'Keep the original CSV and review saved revisions before submitting any records again.';
  const unavailable = 'Import outcome unavailable. Keep the original CSV and review saved revisions before submitting any records again.';

  for (const [label, result] of [
    ['missing counts', { rows: [] }],
    ['negative count', { applied: -1, skipped: 0, rows: [] }],
    ['missing row summaries', { applied: 1, skipped: 0, rows: [] }],
    ['contradictory row summaries', { applied: 1, skipped: 0, rows: [{ lineId: 'ln-one', applied: false }] }],
    ['impossible partial stop', { ...partialImport, stoppedAtRow: 3 }],
  ] as const) {
    it(`keeps the selected file and does not reprobe on a success response with ${label}`, async () => {
      const value = 'C:/fakepath/generated.csv';
      const target = { value, files: [{ text: () => Promise.resolve('line_id,text\nln-one,reading') }] };
      page.onCsvFile({ target } as unknown as Event); await settle();
      imports[0].next(result);
      imports[0].next(partialImport);
      expect(page.importStatus()).toBe(unavailable);
      expect(target.value).toBe(value);
      expect(ApiClient.prototype.importLineText).toHaveBeenCalledTimes(1);
      expect(ApiClient.prototype.loadProjectPageList).toHaveBeenCalledTimes(1);
    });
  }

  it('accepts the capped fifty-row sample without requiring unseen results', async () => {
    const file = deferredFile(); page.onCsvFile(file.event); file.resolve('current'); await settle();
    const rows = Array.from({ length: 50 }, (_, index) => ({ lineId: `ln-${index}`, applied: true }));
    imports[0].next({ applied: 50, skipped: 2, rows });
    expect(page.importStatus()).toBe('applied 50, skipped 2');
    expect(ApiClient.prototype.loadProjectPageList).toHaveBeenCalledTimes(2);
  });

  it('treats an empty acknowledgement as unknown without throwing or refreshing', async () => {
    const file = deferredFile(); page.onCsvFile(file.event); file.resolve('current'); await settle();
    imports[0].next(null);
    expect(page.importStatus()).toBe(unavailable);
    expect(ApiClient.prototype.loadProjectPageList).toHaveBeenCalledTimes(1);
  });

  for (const [label, finish] of [
    ['network loss', (response: Subject<any>) => response.error({ status: 0 })],
    ['server failure', (response: Subject<any>) => response.error({ status: 502 })],
    ['unreadable success body', (response: Subject<any>) => response.error({ status: 200 })],
    ['completion without any body', (response: Subject<any>) => response.complete()],
  ] as const) {
    it(`keeps outcome unknown after ${label} for an already submitted CSV`, async () => {
      const value = 'C:/fakepath/generated.csv';
      const target = { value, files: [{ text: () => Promise.resolve('line_id,text\nln-one,reading') }] };
      page.onCsvFile({ target } as unknown as Event); await settle();
      finish(imports[0]);
      expect(page.importStatus()).toBe(unavailable);
      expect(target.value).toBe(value);
      expect(ApiClient.prototype.importLineText).toHaveBeenCalledTimes(1);
      expect(ApiClient.prototype.loadProjectPageList).toHaveBeenCalledTimes(1);
    });
  }

  it('still reports a known preflight refusal without refreshing', async () => {
    const file = deferredFile(); page.onCsvFile(file.event); file.resolve('current'); await settle();
    imports[0].error({ status: 422 });
    expect(page.importStatus()).toBe('import failed (header, ids or revision conflict)');
    expect(ApiClient.prototype.loadProjectPageList).toHaveBeenCalledTimes(1);
  });

  it('reports a current partial import with separate counts and leaves the chosen file intact', async () => {
    const value = 'C:/fakepath/generated.csv';
    const source = 'line_id,text\nln-saved,"line one\nline two"';
    const target = { value, files: [{ text: () => Promise.resolve(source) }] };
    page.onCsvFile({ target } as unknown as Event); await settle();
    imports[0].next(partialImport);
    expect(page.importStatus()).toBe(partialStatus);
    expect(target.value).toBe(value);
    expect(target.files.length).toBe(1);
    expect(ApiClient.prototype.importLineText).toHaveBeenCalledOnceWith('A', source, 'L1Diplomatic', 'generated-A');
    expect(ApiClient.prototype.loadProjectPageList).toHaveBeenCalledTimes(1);
  });

  it('does not present malformed partial import counts as a successful import', async () => {
    const file = deferredFile(); page.onCsvFile(file.event); file.resolve('current'); await settle();
    imports[0].next({ ...partialImport, unattempted: -1 });
    expect(page.importStatus()).toBe('Import outcome unavailable. Keep the original CSV and review saved revisions before submitting any records again.');
    expect(ApiClient.prototype.importLineText).toHaveBeenCalledTimes(1);
    expect(ApiClient.prototype.loadProjectPageList).toHaveBeenCalledTimes(1);
  });

  for (const boundary of ['selection', 'layer', 'credentials'] as const) {
    it(`does not publish a late partial result after ${boundary} change`, async () => {
      const file = deferredFile(); page.onCsvFile(file.event); file.resolve('sent'); await settle();
      if (boundary === 'selection') { page.select('B'); page.select('A'); }
      else if (boundary === 'layer') { page.onImportLayer(input('L2Editorial')); page.onImportLayer(input('L1Diplomatic')); }
      else { setApiKey('generated-B'); setApiKey('generated-A'); }
      imports[0].next(partialImport);
      expect(page.importStatus()).toBe('');
      expect(ApiClient.prototype.importLineText).toHaveBeenCalledTimes(1);
    });
  }

  it('conceals published partial feedback when the captured layer changes', async () => {
    const file = deferredFile(); page.onCsvFile(file.event); file.resolve('sent'); await settle();
    imports[0].next(partialImport);
    expect(page.importStatus()).toBe(partialStatus);
    page.onImportLayer(input('L2Editorial')); page.onImportLayer(input('L1Diplomatic'));
    expect(page.importStatus()).toBe('');
  });

  it('reports a current CSV read failure and ignores a stale read failure', async () => {
    const file = deferredFile(); page.onCsvFile(file.event); file.reject(new Error('read')); await settle();
    expect(page.importStatus()).toBe('CSV file could not be read');
    const old = deferredFile(); page.onCsvFile(old.event); page.select('B'); old.reject(new Error('late')); await settle();
    expect(page.importStatus()).toBe('');
  });
  for (const change of ['selection', 'credentials', 'destroy']) {
    it(`does not download an export after ${change} change`, () => {
      const urls = spyOn(URL, 'createObjectURL').and.returnValue('blob:generated');
      const click = spyOn(HTMLAnchorElement.prototype, 'click');
      page.downloadProjectPdf(); page.downloadEdition();
      if (change === 'selection') { page.select('B'); page.select('A'); }
      else if (change === 'credentials') setApiKey('generated-B');
      else fixture.destroy();
      pdf.next(new Blob(['generated'])); html.next('<p>generated</p>');
      expect(urls).not.toHaveBeenCalled(); expect(click).not.toHaveBeenCalled();
    });
  }
  it('downloads current exports using captured request credentials', () => {
    spyOn(URL, 'createObjectURL').and.returnValue('blob:generated');
    const revoke = spyOn(URL, 'revokeObjectURL'); const click = spyOn(HTMLAnchorElement.prototype, 'click');
    page.downloadProjectPdf(); page.downloadEdition();
    pdf.next(new Blob(['generated'])); html.next('<p>generated</p>');
    expect(ApiClient.prototype.projectSearchablePdf).toHaveBeenCalledOnceWith('A', 'generated-A');
    expect(ApiClient.prototype.projectEditionHtml).toHaveBeenCalledOnceWith('A', 'generated-A');
    expect(click).toHaveBeenCalledTimes(2); expect(revoke).toHaveBeenCalledTimes(2);
  });
  it('suppresses list/deep-link and create callbacks after destruction', () => {
    page.create(); fixture.destroy();
    window.history.replaceState(null, '', '/?project=B');
    list.next([{ id: 'B', name: 'late' }]); create.next({ id: 'created-late' });
    expect(page.projects().map((p: any) => p.id)).toEqual(['A', 'B']);
    expect(page.selectedId()).toBe('A'); expect(page.createdId()).toBe('');
  });
});
