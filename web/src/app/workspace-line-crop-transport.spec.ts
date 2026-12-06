import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ApiClient } from './api-client';
import { authInterceptor, setApiKey } from './auth';

describe('workspace line crop transport', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting()],
    });
  });
  afterEach(() => {
    TestBed.inject(HttpTestingController).verify();
    setApiKey('');
  });

  it('fetches the project excerpt as an uncached blob under the captured credential', () => {
    const client = TestBed.inject(ApiClient);
    const http = TestBed.inject(HttpTestingController);
    const scoped = client.forWorkspaceRequest({ projectId: 'col-source', credential: 'generated-crop-key', current: () => true });
    setApiKey('different-ambient-test-key');
    const received = jasmine.createSpy('received');
    scoped.lineCrop('ln-source').subscribe(received);
    const request = http.expectOne('/api/v1/projects/col-source/lines/ln-source/crop');
    expect(request.request.headers.get('X-Api-Key')).toBe('generated-crop-key');
    expect(request.request.headers.get('Cache-Control')).toBe('no-cache, no-store');
    expect(request.request.responseType).toBe('blob');
    const png = new Blob(['test source excerpt'], { type: 'image/png' });
    request.flush(png);
    expect(received).toHaveBeenCalledWith(png);
  });

  it('preserves the legacy line excerpt route outside the project workspace', () => {
    TestBed.inject(ApiClient).lineCrop('ln-source').subscribe();
    const request = TestBed.inject(HttpTestingController).expectOne('/api/v1/lines/ln-source/crop');
    expect(request.request.responseType).toBe('blob');
    request.flush(new Blob([], { type: 'image/png' }));
  });
});
