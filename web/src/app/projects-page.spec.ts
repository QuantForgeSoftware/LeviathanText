import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { ProjectsPage } from './projects-page';
import { TEST_WORKSPACE_OWNER } from './workspace-testing.fixture.spec';
const profile = { authenticated: true, mode: 'account', ...TEST_WORKSPACE_OWNER, name: 'Generated reviewer', role: 'Reviewer' };
const project = { id: 'col-1', name: 'demo', objects: [{ id: 'obj-1', surfaces: [{ id: 'surf-1', kind: 'page', lines: [], regions: [], captures: [] }] }] };
function freshOpen(http: HttpTestingController) {
  http.expectOne('/api/v1/me').flush(profile);
  http.expectOne('/api/v1/projects/col-1').flush(project);
  http.expectOne('/api/v1/projects').flush([{id:'col-1',name:'demo'}]);
}

describe('ProjectsPage (search)', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    window.history.replaceState(null, '', '/');
    await TestBed.configureTestingModule({
      imports: [ProjectsPage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('selects a project, runs a search and renders hits', async () => {
    const fixture = TestBed.createComponent(ProjectsPage);
    fixture.detectChanges();
    http.expectOne('/api/v1/me').flush(profile);
    http.expectOne('/api/v1/projects').flush([{ id: 'col-1', name: 'demo' }]);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.next-step')?.textContent).toContain('choose a collection');

    const projectButton = fixture.nativeElement.querySelector('button.link') as HTMLButtonElement;
    projectButton.click();
    freshOpen(http);
    http.expectOne('/api/v1/projects/col-1/stats').flush({
      objects: 1, surfaces: 1, captures: 1, regions: 1, lines: 1,
      transcribedLines: 1, linesWithL0: 0, l0Revisions: 0, l2Revisions: 0,
      annotations: 0, flaggedLines: 0,
    });
    http.expectOne('/api/v1/projects/col-1/review-summary').flush({
      transcribedLines: 0, reviewedLines: 0, doubleReviewedLines: 0, disputedLines: 0,
      needsAdjudication: 0, lines: [],
    });
    fixture.detectChanges();
    http.expectOne('/api/v1/sessions').flush([]);
    fixture.detectChanges();
    expect(window.location.search).toContain('project=col-1');
    expect(fixture.nativeElement.textContent).toContain('open a surface');

    const input = fixture.nativeElement.querySelector('input[placeholder="word or phrase"]') as HTMLInputElement;
    input.value = 'νθρωπ';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges(); // Apply the empty-query disabled state after typing, as the browser does.
    const searchButton = Array.from(fixture.nativeElement.querySelectorAll('button'))
      .find(b => (b as HTMLButtonElement).textContent?.includes('Search')) as HTMLButtonElement;
    searchButton.click();

    http.expectOne(r => r.url === '/api/v1/projects/col-1/search' && r.params.get('q') === 'νθρωπ')
      .flush({
        query: 'νθρωπ', mode: 'literal', totalHits: 1, truncated: false,
        hits: [{
          surfaceId: 'surf-1', lineId: 'ln-1', revisionId: 'rev-1', layer: 'L1Diplomatic',
          snippet: '…ἄνθρωπος…', match: { start: 2, end: 7 },
        }],
      });
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('ln-1');
    expect(text).toContain('ἄνθρωπος');
    expect(text).toContain('saved revision history');
    expect(text).toContain('revision rev-1');

    const scope = fixture.nativeElement.querySelector('select[aria-label="Search scope"]') as HTMLSelectElement;
    const matchMode = fixture.nativeElement.querySelector('select[aria-label="Search match"]') as HTMLSelectElement;
    expect(scope.value).toBe('all-revisions');
    searchButton.click();
    const earlier = http.expectOne(r => r.url === '/api/v1/projects/col-1/search' && !r.params.has('scope'));

    scope.value = 'current-diplomatic';
    scope.dispatchEvent(new Event('change'));
    matchMode.value = 'base';
    matchMode.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).not.toContain('revision rev-1');
    searchButton.click();
    const current = http.expectOne(r => r.url === '/api/v1/projects/col-1/search'
      && r.params.get('q') === 'νθρωπ' && r.params.get('mode') === 'base'
      && r.params.get('scope') === 'current-diplomatic');
    current.flush({
      query: 'νθρωπ', mode: 'base', totalHits: 1, truncated: false,
      hits: [{
        surfaceId: 'surf-1', lineId: 'ln-1', revisionId: 'rev-current', layer: 'L1Diplomatic',
        snippet: 'Ἄνθρωπος', match: { start: 2, end: 7 },
      }],
    });
    earlier.flush({
      query: 'νθρωπ', mode: 'literal', totalHits: 1, truncated: false,
      hits: [{
        surfaceId: 'surf-1', lineId: 'ln-1', revisionId: 'rev-stale', layer: 'L1Diplomatic',
        snippet: 'Earlier reading', match: { start: 2, end: 7 },
      }],
    });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('revision rev-current');
    expect(fixture.nativeElement.textContent).not.toContain('revision rev-stale');
  });

  it('discovers accessible collections from the landing page and opens the chosen hit in its project', () => {
    const first = { id: 'col-1', name: 'First manuscript' };
    const second = { id: 'col-2', name: 'Second manuscript' };
    const collections = [first, second];
    const fixture = TestBed.createComponent(ProjectsPage);
    fixture.detectChanges();
    http.expectOne('/api/v1/me').flush(profile);
    http.expectOne('/api/v1/projects').flush([first]);
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector('input[aria-label="Search text"]') as HTMLInputElement;
    const search = input.closest('section')!;
    expect(search.querySelector<HTMLSelectElement>('[aria-label="Search scope"]')?.value)
      .toBe('workspace-current-diplomatic');
    input.value = 'λογος';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    Array.from(search.querySelectorAll('button')).find(button => button.textContent?.trim() === 'Search')!.click();
    const hit = { surfaceId: 'surf-1', lineId: 'ln-1', revisionId: 'rev-1', layer: 'l1Diplomatic',
      snippet: 'λόγος', match: { start: 0, end: 5 } };
    http.expectOne(r => r.url === '/api/v1/search/current-diplomatic' && r.params.get('q') === 'λογος')
      .flush({ query: 'λογος', mode: 'literal', totalHits: 2, truncated: false, hits: collections.map(row => ({
        projectId: row.id, projectName: row.name, hit,
      })) });
    fixture.detectChanges();
    const results = Array.from(search.querySelectorAll<HTMLButtonElement>('button.link'));
    expect(results.map(button => button.textContent?.trim())).toEqual([
      'First manuscript · ln-1 · l1Diplomatic', 'Second manuscript · ln-1 · l1Diplomatic',
    ]);

    results[1].click();
    // Membership changed after the landing page list. Confirm it before switching projects.
    http.expectOne('/api/v1/projects').flush(collections);
    http.expectOne('/api/v1/me').flush(profile);
    http.expectOne('/api/v1/projects/col-2').flush({ id: second.id, name: second.name, objects: [{
      id: 'obj-2', surfaces: [{ id: hit.surfaceId, kind: 'page', lines: [{ id: hit.lineId }], regions: [], captures: [] }],
    }] });
    http.expectOne('/api/v1/projects').flush(collections);
    http.expectOne('/api/v1/projects/col-2/stats').flush({});
    http.expectOne('/api/v1/projects/col-2/review-summary').flush({ lines: [] });
    expect(window.location.search).toBe('?project=col-2&surface=surf-1&line=ln-1');
    http.expectNone('/api/v1/projects/col-1');
  });
});

describe('ProjectsPage (deep links)', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    window.history.replaceState(null, '', '/?project=col-1');
    await TestBed.configureTestingModule({
      imports: [ProjectsPage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    window.history.replaceState(null, '', '/');
  });

  it('restores and resolves a project from ?project=', async () => {
    const fixture = TestBed.createComponent(ProjectsPage);
    fixture.detectChanges();
    http.expectOne('/api/v1/me').flush(profile);
    http.expectOne('/api/v1/projects').flush([{ id: 'col-1', name: 'demo' }]);
    fixture.detectChanges();

    freshOpen(http);
    http.expectOne('/api/v1/projects/col-1/stats').flush({
      objects: 0, surfaces: 0, captures: 0, regions: 0, lines: 0,
      transcribedLines: 0, linesWithL0: 0, l0Revisions: 0, l2Revisions: 0,
      annotations: 0, flaggedLines: 0,
    });
    http.expectOne('/api/v1/projects/col-1/review-summary').flush({
      transcribedLines: 0, reviewedLines: 0, doubleReviewedLines: 0, disputedLines: 0,
      needsAdjudication: 0, lines: [],
    });
    fixture.detectChanges();
    http.expectOne('/api/v1/sessions').flush([]);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('demo');
    expect(window.location.search).toContain('project=col-1');
  });
});
