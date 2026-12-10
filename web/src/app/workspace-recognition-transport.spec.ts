import { HttpInterceptorFn, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Subject, switchMap, take } from 'rxjs';
import { ApiClient } from './api-client';
import { authInterceptor, setApiKey } from './auth';

describe('workspace recognition transport', () => {
  let client: ApiClient;
  let http: HttpTestingController;
  let release: Subject<void>;

  beforeEach(() => {
    release = new Subject<void>();
    const schedule: HttpInterceptorFn = (request, next) => release.pipe(take(1), switchMap(() => next(request)));
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([schedule, authInterceptor])), provideHttpClientTesting()],
    });
    client = TestBed.inject(ApiClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    setApiKey('');
  });

  it('uses the scoped route with the credential captured for the recognition action', () => {
    const scoped = client.forWorkspaceRequest({ projectId: 'col-owned', credential: 'captured-test-key', current: () => true });
    scoped.recognizeSurface('surf-owned', 'nomikos-greek-calamari').subscribe();
    setApiKey('different-ambient-test-key');
    release.next();
    const request = http.expectOne('/api/v1/projects/col-owned/surfaces/surf-owned/recognize');
    expect(request.request.headers.get('X-Api-Key')).toBe('captured-test-key');
    expect(request.request.body).toEqual({ model: 'nomikos-greek-calamari' });
    request.flush({ lines: 1, skipped: 0, reviewQueue: [] });
  });

  it('preserves the unscoped transport for callers without a workspace project', () => {
    client.recognizeSurface('surf-owned', 'nomikos-greek-calamari').subscribe();
    release.next();
    const request = http.expectOne('/api/v1/surfaces/surf-owned/recognize');
    expect(request.request.method).toBe('POST');
    request.flush({ lines: 1, skipped: 0, reviewQueue: [] });
  });

  it('sends the chosen reading and captured project for New Testament identification', () => {
    const scoped = client.forWorkspaceRequest({ projectId: 'col/owned', credential: 'captured-test-key', current: () => true });
    scoped.identifyNewTestament('surf/owned', 'diplomatic').subscribe();
    setApiKey('different-ambient-test-key');
    release.next();
    const request = http.expectOne('/api/v1/projects/col%2Fowned/surfaces/surf%2Fowned/identify-new-testament');
    expect(request.request.method).toBe('POST');
    expect(request.request.headers.get('X-Api-Key')).toBe('captured-test-key');
    expect(request.request.body).toEqual({ reading: 'diplomatic' });
    request.flush({ reference: 'Greek New Testament reference', reading: 'diplomatic', hasText: false, match: null });
  });

  it('sends a custom GNT as reference content through the project-scoped read-only lookup', () => {
    const reference = { name: 'My edition', tsv: 'John\t1\t1\tλόγος\n' };
    const scoped = client.forWorkspaceRequest({ projectId: 'col-owned', credential: 'captured-test-key', current: () => true });
    scoped.identifyNewTestament('surf-owned', 'raw', reference).subscribe();
    release.next();
    const request = http.expectOne('/api/v1/projects/col-owned/surfaces/surf-owned/identify-new-testament');
    expect(request.request.body).toEqual({ reading: 'raw', reference });
    expect(request.request.headers.get('X-Api-Key')).toBe('captured-test-key');
    request.flush({ reference: reference.name, reading: 'raw', hasText: false, match: null });
  });

  it('drops an undispatched request after its workspace becomes stale', () => {
    let current = true;
    const scoped = client.forWorkspaceRequest({ projectId: 'col-owned', credential: 'local-test-key', current: () => current });
    const completed = jasmine.createSpy('completed');
    scoped.recognizeSurface('surf-owned', 'nomikos-greek-calamari').subscribe({ complete: completed });
    current = false;
    release.next();
    http.expectNone('/api/v1/projects/col-owned/surfaces/surf-owned/recognize');
    expect(completed).toHaveBeenCalled();
  });
});
