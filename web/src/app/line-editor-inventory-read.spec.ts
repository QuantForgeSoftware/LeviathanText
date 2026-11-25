import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ApiClient } from './api-client';
import { LineEditor } from './line-editor';
import { provideWorkspaceTestAccess, TEST_WORKSPACE_SURFACE_ID } from './workspace-testing.fixture.spec';

describe('LineEditor read-safe unavailable optional revision inventory', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => { TestBed.resetTestingModule(); localStorage.clear(); });
  for (const bad of [null, 7]) {
    it(`retains malformed ${String(bad)} inventory without displaying a valid subset or enabling an L2 shortcut`, () => {
      const inventory = [{ id: 'rev-l0', layer: 'L0RawRecognition', text: 'DO NOT DISPLAY MODEL SUBSET' }, bad];
      const api = { line: () => of({ line: 'ln-inventory', diplomatic: 'αβ', history: [{ id: 'rev-l1', text: 'αβ', author: 'generated', at: '' }], revisions: inventory }),
        annotations: () => of([]), providers: () => of({ providers: [] }), addAnnotation: jasmine.createSpy('annotation'), appendRevision: jasmine.createSpy('revision') };
      TestBed.configureTestingModule({ imports: [LineEditor], providers: [provideWorkspaceTestAccess(), { provide: ApiClient, useValue: api }] });
      const fixture = TestBed.createComponent(LineEditor); fixture.componentRef.setInput('surfaceId', TEST_WORKSPACE_SURFACE_ID);
      fixture.componentRef.setInput('lineId', 'ln-inventory'); fixture.componentRef.setInput('authorId', 'generated');
      expect(() => fixture.detectChanges()).not.toThrow(); const editor = fixture.componentInstance as any;
      expect(editor.readableRevisions()).toBeNull(); expect(editor.latestL0()).toBeNull(); expect(editor.knownEmptyAnnotationSource()).toBeFalse();
      expect(fixture.nativeElement.textContent).not.toContain('DO NOT DISPLAY MODEL SUBSET');
      const set = (labelName: string, value: string) => {
        const label = Array.from(fixture.nativeElement.querySelectorAll('.annotation-form label')).find(node => (node as HTMLElement).textContent?.trim().startsWith(labelName)) as HTMLElement;
        const input = label.querySelector('input,select') as HTMLInputElement | HTMLSelectElement; input.value = value;
        input.dispatchEvent(new Event(input instanceof HTMLSelectElement ? 'change' : 'input')); fixture.detectChanges();
      };
      set('Kind', 'Abbreviation'); set('End', '1'); set('Expansion', 'EXP'); set('Note', 'retained unsent'); const before = Object.entries(localStorage);
      editor.addAnnotation(); fixture.detectChanges(); expect(editor.editorialHistoryUnavailable()).toBeTrue();
      expect(api.appendRevision).not.toHaveBeenCalled(); expect(api.addAnnotation).not.toHaveBeenCalled(); expect(editor.formExpansion()).toBe('EXP'); expect(editor.formDescription()).toBe('retained unsent');
      expect(editor.payload().revisions).toBe(inventory); expect(Object.entries(localStorage)).toEqual(before); expect(editor.hasNavigationWork()).toBeTrue(); fixture.destroy();
    });
  }
});
