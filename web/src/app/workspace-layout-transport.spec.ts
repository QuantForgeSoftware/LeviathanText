import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ApiClient, LayoutDetectionOptions } from './api-client';
import { authInterceptor, setApiKey } from './auth';

describe('workspace layout transport', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting()],
    });
  });
  afterEach(() => {
    TestBed.inject(HttpTestingController).verify();
    setApiKey('');
  });

  const cases: { title: string; options: LayoutDetectionOptions; params: Record<string, string[]> }[] = [
    { title: 'ordinary layout', options: { frameRef: 'cap-source' }, params: { frameRef: ['cap-source'] } },
    { title: 'required two columns', options: { mode: 'columns', frameRef: 'cap-source' },
      params: { columns: ['true'], requireColumnSplit: ['true'], frameRef: ['cap-source'] } },
    { title: 'automatic column search', options: { mode: 'automatic-columns', frameRef: 'cap-source' },
      params: { columns: ['true'], checkThreeColumns: ['true'], checkFourColumns: ['true'], frameRef: ['cap-source'] } },
    { title: 'automatic column search with contrast normalization', options: { mode: 'contrast-columns', frameRef: 'cap-source' },
      params: { columns: ['true'], checkThreeColumns: ['true'], checkFourColumns: ['true'], frameRef: ['cap-source'],
        normalizeLayoutContrast: ['true'] } },
    { title: 'read-only column preview', options: { mode: 'contrast-columns', frameRef: 'cap-source', preview: true },
      params: { columns: ['true'], checkThreeColumns: ['true'], checkFourColumns: ['true'], frameRef: ['cap-source'],
        normalizeLayoutContrast: ['true'], preview: ['true'] } },
    { title: 'one supplied gutter', options: { mode: 'columns', frameRef: 'cap-source', columnGutterX: 55 },
      params: { columns: ['true'], requireColumnSplit: ['true'], frameRef: ['cap-source'], columnGutterX: ['55'] } },
    { title: 'four supplied columns', options: { mode: 'columns', frameRef: 'cap-source', columnGutters: [55, 115, 179] },
      params: { columns: ['true'], requireColumnSplit: ['true'], frameRef: ['cap-source'], columnGutters: ['55', '115', '179'] } },
    { title: 'line recovery', options: { mode: 'recovery', frameRef: 'cap-source' },
      params: { recoverMissingLines: ['true'], frameRef: ['cap-source'] } },
  ];
  for (const {title, options, params} of cases) {
    it(`preserves the ${title} options under the captured project and credential`, () => {
      const client = TestBed.inject(ApiClient);
      const http = TestBed.inject(HttpTestingController);
      const scoped = client.forWorkspaceRequest({
        projectId: 'col-source', credential: 'generated-layout-key', current: () => true,
      });
      setApiKey('different-ambient-layout-key');
      scoped.detectLayout('surf-source', options).subscribe();
      const request = http.expectOne(r => r.url === '/api/v1/projects/col-source/surfaces/surf-source/detect-layout');
      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual({});
      expect(request.request.headers.get('X-Api-Key')).toBe('generated-layout-key');
      expect(request.request.params.keys().sort()).toEqual(Object.keys(params).sort());
      for (const [key, values] of Object.entries(params)) expect(request.request.params.getAll(key)).toEqual(values);
      request.flush({ lineCount: 0, method: 'fixture' });
    });
  }

  it('keeps the surface-only route when the caller has no project context', () => {
    TestBed.inject(ApiClient).detectLayout('surf-source').subscribe();
    const request = TestBed.inject(HttpTestingController).expectOne('/api/v1/surfaces/surf-source/detect-layout');
    expect(request.request.params.keys()).toEqual([]);
    request.flush({ lineCount: 0, method: 'fixture' });
  });
});
