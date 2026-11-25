import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { App } from './app';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
  });

  it('should render the workspace title', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('h1')?.textContent).toContain('LeviathanText');
  });

  it('puts sign-in before protected collections and links the first steps to real sections', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges(); await fixture.whenStable(); fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const auth = root.querySelector('#sign-in')!;
    const collections = root.querySelector('#collections')!;
    expect(auth.compareDocumentPosition(collections) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    for (const id of ['sign-in', 'collections', 'jobs', 'experiment-runs']) {
      expect(root.querySelector(`.getting-started a[href="#${id}"]`)).toBeTruthy();
      expect(root.querySelectorAll(`#${id}`).length).toBe(1);
    }
    expect(auth.textContent).toContain('not a file path');
    expect(root.querySelector('.getting-started')?.textContent).toContain('keep this tab open');
  });

  it('scrolls help links without navigating away from an open project query', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges(); await fixture.whenStable(); fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const section = root.querySelector('#jobs') as HTMLElement;
    const scroll = spyOn(section, 'scrollIntoView');
    const url = window.location.href;
    const event = new MouseEvent('click', { bubbles: true, cancelable: true, button: 0 });
    root.querySelector('a[href="#jobs"]')!.dispatchEvent(event);
    expect(event.defaultPrevented).toBeTrue();
    expect(scroll).toHaveBeenCalled();
    expect(window.location.href).toBe(url);
  });

  it('renders the polytonic fixture texts without breaking combining sequences', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges(); await fixture.whenStable(); fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;
    const greekCells = Array.from(compiled.querySelectorAll('.greek'));
    const texts = greekCells.map((cell) => cell.textContent ?? '');
    expect(texts.some((t) => t.includes('ἄνθρωπος'))).toBeTrue();
    expect(texts.some((t) => t.includes('ΕΑΝΤΙϹΑΛΛΟΓΡΑΦΗ'))).toBeTrue();
    expect(texts.some((t) => t.includes('Κ\u0305\u03F2\u0305'))).toBeTrue();
  });

  it('keeps help anchors and the rendering diagnostic eager while secondary panels are deferred', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('app-auth-panel')).not.toBeNull();
    expect(root.querySelector('app-projects-page')).not.toBeNull();
    expect(root.querySelector('app-rendering-check')).not.toBeNull();
    expect(root.querySelector('#jobs')).not.toBeNull();
    expect(root.querySelector('#experiment-runs')).not.toBeNull();
  });
});
