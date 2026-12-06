import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ApiClient } from './api-client';
import { authInterceptor, setApiKey } from './auth';

describe('workspace review transport', () => {
  beforeEach(() => TestBed.configureTestingModule({
    providers: [provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting()],
  }));
  afterEach(() => {
    TestBed.inject(HttpTestingController).verify();
    setApiKey('');
  });

  for (const outcome of ['accept', 'dispute', 'correct'] as const) {
    it(`sends ${outcome} with the captured project, key and revision`, () => {
      const client = TestBed.inject(ApiClient).forWorkspaceRequest({
        projectId: 'col-source', credential: 'generated-reviewer-key', current: () => true,
      });
      const body = { reviewer: 'usr-reviewer', outcome, correctionText: outcome === 'correct' ? 'ἀκριβές' : null,
        revisionId: 'rev-open' };
      setApiKey('different-ambient-key');
      client.recordReview('ln-source', body).subscribe();
      const request = TestBed.inject(HttpTestingController).expectOne('/api/v1/projects/col-source/lines/ln-source/review');
      expect(request.request.method).toBe('POST');
      expect(request.request.headers.get('X-Api-Key')).toBe('generated-reviewer-key');
      expect(request.request.body).toEqual(body);
      request.flush({ reviewId: 'rv-review', outcome, revisionId: body.revisionId, correctedRevisionId: null });
    });
  }

  it('retains the original review route outside the project workspace', () => {
    TestBed.inject(ApiClient).recordReview('ln-source', { reviewer: 'local', outcome: 'accept' }).subscribe();
    const request = TestBed.inject(HttpTestingController).expectOne('/api/v1/lines/ln-source/review');
    request.flush({ reviewId: 'rv-review', outcome: 'Accept', revisionId: 'rev-open', correctedRevisionId: null });
  });
});
