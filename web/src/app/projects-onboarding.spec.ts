import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ProjectsPage } from './projects-page';
import { TEST_WORKSPACE_OWNER } from './workspace-testing.fixture.spec';

// Real collection selection/HTTP admission: distinguish an empty project from an imported page.
describe('Collection next steps', () => {
  beforeEach(() => {
    history.replaceState(null, '', '/');
    TestBed.configureTestingModule({ imports: [ProjectsPage], providers: [provideHttpClient(), provideHttpClientTesting()] });
  });
  afterEach(() => {
    TestBed.inject(HttpTestingController).verify({ ignoreCancelled: true });
    history.replaceState(null, '', '/');
  });
  it('reports unconfirmed collection creation without presenting an error as a created ID', () => {
    const fixture = TestBed.createComponent(ProjectsPage);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne('/api/v1/me').flush({ authenticated: true, mode: 'account', ...TEST_WORKSPACE_OWNER, name: 'Generated tester', role: 'Reviewer' });
    http.expectOne('/api/v1/projects').flush([]);
    fixture.detectChanges();
    (Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>).find(b => b.textContent?.trim() === 'New collection')!).click();
    http.expectOne(r => r.url === '/api/v1/projects' && r.method === 'POST').flush({}, { status: 500, statusText: 'Fixture failure' });
    fixture.detectChanges();
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Collection creation was not confirmed');
    expect(text).not.toContain('Collection created:');
    expect(text).toContain('before trying again');
    fixture.destroy();
  });
  for (const hasPage of [false, true]) {
    it(`gives an actionable next step for ${hasPage ? 'an imported' : 'an empty'} collection`, () => {
      const fixture = TestBed.createComponent(ProjectsPage);
      const http = TestBed.inject(HttpTestingController);
      const profile = { authenticated: true, mode: 'account', ...TEST_WORKSPACE_OWNER, name: 'Generated tester', role: 'Reviewer' };
      const rows = [{ id: 'col-guide', name: 'Generated guide' }];
      const payload = { id: 'col-guide', name: 'Generated guide', objects: hasPage ? [{ id: 'obj-guide', surfaces: [{ id: 'surf-guide', kind: 'page', lines: [], regions: [], captures: [] }] }] : [] };
      fixture.detectChanges();
      http.expectOne('/api/v1/me').flush(profile);
      http.expectOne('/api/v1/projects').flush(rows);
      fixture.detectChanges();
      (fixture.nativeElement.querySelector('button.link') as HTMLButtonElement).click();
      http.expectOne('/api/v1/me').flush(profile);
      http.expectOne('/api/v1/projects/col-guide').flush(payload);
      http.expectOne('/api/v1/projects').flush(rows);
      http.expectOne('/api/v1/projects/col-guide/stats').flush({ surfaces: hasPage ? 1 : 0, lines: 0, transcribedLines: 0, annotations: 0, flaggedLines: 0 });
      http.expectOne('/api/v1/projects/col-guide/review-summary').flush({ transcribedLines: 0, reviewedLines: 0, doubleReviewedLines: 0, disputedLines: 0, needsAdjudication: 0, lines: [] });
      fixture.detectChanges();
      http.expectOne('/api/v1/sessions').flush([]);
      fixture.detectChanges();
      const text = fixture.nativeElement.textContent as string;
      if (hasPage) {
        expect(text).toContain('Next: open a surface');
        expect(text).not.toContain('This collection has no pages yet');
      } else {
        expect(text).toContain('This collection has no pages yet');
        expect(text).toContain('only updates lines that already exist');
        expect(text).not.toContain('Next: open a surface');
        expect(fixture.nativeElement.querySelector('.next-step[role="status"] a')?.getAttribute('href')).toBe('#collections');
      }
      const search = Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>).find(b => b.textContent?.trim() === 'Search')!;
      expect(search.disabled).toBeTrue(); search.click();
      http.expectNone(r => r.url.includes('/search'));
      fixture.destroy();
    });
  }
});
