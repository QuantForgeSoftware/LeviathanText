import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { LineEditor } from './line-editor';
import { apiKey, authInterceptor, setApiKey } from './auth';
import { WORKSPACE_ACCESS } from './workspace-access-types';
import type { WorkspaceAccess, WorkspaceAccessState, WorkspaceRequestIntent } from './workspace-access-types';
import { TEST_WORKSPACE_OWNER, TEST_WORKSPACE_PROJECT_ID } from './workspace-testing.fixture.spec';

class CropAccess implements WorkspaceAccess {
  private readonly value = signal<WorkspaceAccessState>({ status: 'active', generation: 0, reason: 'generated verified crop scope',
    principal: { mode: 'account', ...TEST_WORKSPACE_OWNER, role: 'Reviewer' } });
  private listeners = new Set<(state: WorkspaceAccessState) => void>();
  state() { return this.value(); }
  isActive() { return this.state().status === 'active'; }
  owner() { return this.isActive() ? { ...TEST_WORKSPACE_OWNER } : null; }
  projectId() { return this.isActive() ? TEST_WORKSPACE_PROJECT_ID : null; }
  capture(): WorkspaceRequestIntent | null {
    if (!this.isActive()) return null;
    const generation = this.state().generation, credential = apiKey();
    return { credential, projectId: TEST_WORKSPACE_PROJECT_ID, generation,
      current: () => this.isActive() && generation === this.state().generation && credential === apiKey() };
  }
  subscribe(listener: (state: WorkspaceAccessState) => void) { this.listeners.add(listener); listener(this.state()); return () => this.listeners.delete(listener); }
  retry() {}
  transition(status: 'active' | 'suspended') {
    this.value.update(old => ({ ...old, status, generation: old.generation + 1 }));
    for (const listener of this.listeners) listener(this.state());
  }
}
const line = 'generated-private-crop-line';
const png = () => new Blob([Uint8Array.from(atob('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO2QNZkAAAAASUVORK5CYII='), value => value.charCodeAt(0))], { type: 'image/png' });

describe('line crop independent credential and blob lifetime boundary', () => {
  let backend: HttpTestingController;
  let parentPreview: string;
  let currentAccess: CropAccess;
  beforeEach(() => {
    localStorage.clear(); setApiKey('generated-crop-key-a'); parentPreview = URL.createObjectURL(png()); currentAccess = new CropAccess();
    TestBed.configureTestingModule({ imports: [LineEditor], providers: [provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(), { provide: WORKSPACE_ACCESS, useValue: currentAccess }] });
    backend = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    for (const request of backend.match(() => true)) if (!request.cancelled) request.flush({});
    backend.verify(); URL.revokeObjectURL(parentPreview); setApiKey(''); localStorage.clear();
  });
  function setup() {
    const access = currentAccess;
    const fixture = TestBed.createComponent(LineEditor); fixture.componentRef.setInput('lineId', line);
    fixture.componentRef.setInput('surfaceId', 'generated-crop-surface'); fixture.componentRef.setInput('authorId', 'generated');
    fixture.componentRef.setInput('imageUrl', parentPreview); fixture.componentRef.setInput('previewLink', parentPreview);
    fixture.detectChanges();
    function metadata(target = line) {
      const payload = { line: target, diplomatic: 'GENERATED SOURCE', history: [{ id: 'generated-crop-parent', text: 'GENERATED SOURCE', author: 'generated', at: '' }] };
      for (const request of backend.match(`/api/v1/projects/${TEST_WORKSPACE_PROJECT_ID}/lines/${target}`))
        if (!request.cancelled) request.flush(payload);
      for (const request of backend.match(`/api/v1/lines/${target}/annotations`)) if (!request.cancelled) request.flush([]);
      fixture.detectChanges();
      for (const request of backend.match('/api/v1/providers')) if (!request.cancelled) request.flush({ providers: [] });
      fixture.detectChanges();
    }
    metadata();
    function crops(target = line): TestRequest[] {
      return backend.match(request => request.url === `/api/v1/projects/${TEST_WORKSPACE_PROJECT_ID}/lines/${target}/crop`);
    }
    return { fixture, access, metadata, crops };
  }

  it('never includes the long-lived credential in the actual line image DOM URL', () => {
    const s = setup();
    for (const request of s.crops()) request.flush(png());
    s.fixture.detectChanges();
    const image = s.fixture.nativeElement.querySelector('img[alt="Line source excerpt"]') as HTMLImageElement | null;
    expect(image).not.toBeNull();
    expect(image?.getAttribute('src') ?? '').not.toContain('api_key=');
    expect(image?.getAttribute('src') ?? '').not.toContain('generated-crop-key-a');
  });

  it('fetches a captured authenticated Blob through the actual client and displays its owned object URL', () => {
    const created = spyOn(URL, 'createObjectURL').and.callThrough(); const s = setup(); const requests = s.crops();
    expect(requests.length).toBe(1);
    for (const request of requests) {
      expect(request.request.responseType).toBe('blob'); expect(request.request.headers.get('X-Api-Key')).toBe('generated-crop-key-a');
      expect(request.request.urlWithParams).not.toContain('api_key'); request.flush(png());
    }
    s.fixture.detectChanges(); const image = s.fixture.nativeElement.querySelector('img[alt="Line source excerpt"]') as HTMLImageElement | null;
    expect(created).toHaveBeenCalledTimes(1); expect(image?.getAttribute('src') ?? '').toMatch(/^blob:/);
    expect(image?.getAttribute('src')).not.toBe(parentPreview);
  });

  it('does not create an object URL for a crop response arriving after suspension', () => {
    const created = spyOn(URL, 'createObjectURL').and.callThrough(); const s = setup(); const requests = s.crops();
    expect(requests.length).toBe(1); s.access.transition('suspended');
    for (const request of requests) if (!request.cancelled) request.flush(png());
    s.fixture.detectChanges(); expect(created).not.toHaveBeenCalled();
  });

  for (const stop of ['suspend', 'destroy'] as const) it(`revokes only its own crop Blob on ${stop}`, () => {
    const revoked = spyOn(URL, 'revokeObjectURL').and.callThrough(); const s = setup(); const requests = s.crops();
    expect(requests.length).toBe(1); for (const request of requests) request.flush(png()); s.fixture.detectChanges();
    const image = s.fixture.nativeElement.querySelector('img[alt="Line source excerpt"]') as HTMLImageElement | null;
    const owned = image?.getAttribute('src') ?? '';
    if (stop === 'suspend') { s.access.transition('suspended'); s.fixture.detectChanges(); } else s.fixture.destroy();
    expect(owned).toMatch(/^blob:/); expect(revoked).toHaveBeenCalledWith(owned); expect(revoked).not.toHaveBeenCalledWith(parentPreview);
  });

  it('reloads the crop with captured rotated credentials even when the line ID stays equal', () => {
    const s = setup(); const first = s.crops(); expect(first.length).toBe(1);
    for (const request of first) request.flush(png()); s.fixture.detectChanges();
    s.access.transition('suspended'); setApiKey('generated-crop-key-b'); s.access.transition('active'); s.metadata();
    const next = s.crops(); expect(next.length).toBe(1);
    for (const request of next) { expect(request.request.headers.get('X-Api-Key')).toBe('generated-crop-key-b'); request.flush(png()); }
    s.fixture.detectChanges();
    expect((s.fixture.nativeElement.querySelector('img') as HTMLImageElement | null)?.getAttribute('src') ?? '').not.toContain('api_key');
    expect((s.fixture.nativeElement.querySelector('a') as HTMLAnchorElement | null)?.getAttribute('href')).toBe(parentPreview);
  });

  it('magnifies and resets the same crop without loading it again or changing the editor', async () => {
    const s = setup();
    const [request] = s.crops();
    request.flush(png());
    s.fixture.detectChanges();
    const host = s.fixture.nativeElement as HTMLElement;
    const source = host.querySelector<HTMLImageElement>('img[alt="Line source excerpt"]')!;
    await source.decode();
    s.fixture.detectChanges();
    const fitWidth = source.clientWidth, original = source.getAttribute('src');
    const zoom = host.querySelector<HTMLButtonElement>('[aria-label="Zoom in on line image"]')!;
    const out = host.querySelector<HTMLButtonElement>('[aria-label="Zoom out of line image"]')!;
    const viewport = host.querySelector<HTMLElement>('[aria-label="Line image scroll area"]')!;
    const magnification = host.querySelector<HTMLOutputElement>('[aria-label="Line image magnification"]')!;
    const fit = [...host.querySelectorAll<HTMLButtonElement>('button')].find(button => button.textContent?.trim() === 'Fit line image')!;

    expect(fitWidth).toBeGreaterThan(0);
    expect(out.disabled).toBeTrue();
    expect(fit.disabled).toBeTrue();
    expect(viewport.hasAttribute('tabindex')).toBeFalse();
    for (const expected of [150, 200, 250, 300]) {
      zoom.click();
      s.fixture.detectChanges();
      expect(magnification.textContent?.trim()).toBe(expected + '%');
    }
    expect(zoom.disabled).toBeTrue();
    expect(viewport.tabIndex).toBe(0);
    expect(source.style.width).toBe(fitWidth * 3 + 'px');
    expect(source.getAttribute('src')).toBe(original);
    expect(s.crops()).toHaveSize(0);
    expect(host.querySelector<HTMLInputElement>('input.greek')?.value).toBe('GENERATED SOURCE');
    expect(s.fixture.componentInstance.hasNavigationWork()).toBeFalse();

    fit.click();
    s.fixture.detectChanges();
    expect(magnification.textContent?.trim()).toBe('100%');
    expect(source.style.width).toBe('');
    expect(viewport.scrollLeft).toBe(0);
    expect(viewport.scrollTop).toBe(0);
    expect(viewport.hasAttribute('tabindex')).toBeFalse();
    expect(s.crops()).toHaveSize(0);
  });

  it('does not present a crop or magnification controls for empty response bytes', () => {
    const created = spyOn(URL, 'createObjectURL').and.callThrough();
    const s = setup();
    const [request] = s.crops();
    request.flush(new Blob([], { type: 'image/png' }));
    s.fixture.detectChanges();
    const host = s.fixture.nativeElement as HTMLElement;
    expect(created).not.toHaveBeenCalled();
    expect(host.querySelector('img[alt="Line source excerpt"]')).toBeNull();
    expect(host.querySelector('[aria-label="Line image zoom"]')).toBeNull();
    expect(host.textContent).toContain('Line source is unavailable.');
    expect(host.querySelector<HTMLInputElement>('input.greek')?.value).toBe('GENERATED SOURCE');
    expect(s.fixture.componentInstance.hasNavigationWork()).toBeFalse();
  });

  it('starts a newly selected line at fit and discards the previous zoomed crop', async () => {
    const s = setup();
    const revoke = spyOn(URL, 'revokeObjectURL').and.callThrough();
    const [oldRequest] = s.crops();
    oldRequest.flush(png());
    s.fixture.detectChanges();
    const host = s.fixture.nativeElement as HTMLElement;
    const oldSource = host.querySelector<HTMLImageElement>('img[alt="Line source excerpt"]')!;
    await oldSource.decode();
    s.fixture.detectChanges();
    const oldUrl = oldSource.src;
    host.querySelector<HTMLButtonElement>('[aria-label="Zoom in on line image"]')!.click();
    s.fixture.detectChanges();
    expect(host.querySelector('[aria-label="Line image magnification"]')?.textContent?.trim()).toBe('150%');

    const next = 'generated-next-crop-line';
    s.fixture.componentRef.setInput('lineId', next);
    s.fixture.detectChanges();
    expect(revoke).toHaveBeenCalledWith(oldUrl);
    expect(host.querySelector('img[alt="Line source excerpt"]')).toBeNull();
    s.metadata(next);
    const [nextRequest] = s.crops(next);
    nextRequest.flush(png());
    s.fixture.detectChanges();
    const newSource = host.querySelector<HTMLImageElement>('img[alt="Line source excerpt"]')!;
    await newSource.decode();
    s.fixture.detectChanges();
    expect(newSource.getAttribute('src')).not.toBe(oldUrl);
    expect(newSource.style.width).toBe('');
    expect(host.querySelector('[aria-label="Line image magnification"]')?.textContent?.trim()).toBe('100%');
  });
});
