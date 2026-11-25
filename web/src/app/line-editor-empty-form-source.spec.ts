import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ApiClient } from './api-client';
import { LineEditor } from './line-editor';
import { provideWorkspaceTestAccess, TEST_WORKSPACE_SURFACE_ID, seedOwnedDraft } from './workspace-testing.fixture.spec';

describe('LineEditor known-empty annotation source versus unknown source', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => { TestBed.resetTestingModule(); localStorage.clear(); });
  function setup(diplomatic: string | null = '', revisions: unknown = []) {
    const api = { line: () => of({ line: 'ln-empty-forms', diplomatic, history: [], revisions }),
      annotations: () => of([]), providers: () => of({ providers: [] }), addAnnotation: jasmine.createSpy('annotation'), appendRevision: jasmine.createSpy('revision') };
    TestBed.configureTestingModule({ imports: [LineEditor], providers: [provideWorkspaceTestAccess(), { provide: ApiClient, useValue: api }] });
    const fixture = TestBed.createComponent(LineEditor); fixture.componentRef.setInput('surfaceId', TEST_WORKSPACE_SURFACE_ID);
    fixture.componentRef.setInput('lineId', 'ln-empty-forms'); fixture.componentRef.setInput('authorId', 'generated'); fixture.detectChanges();
    const editor = fixture.componentInstance as any;
    const label = Array.from(fixture.nativeElement.querySelectorAll('.annotation-form label')).find(node => (node as HTMLElement).textContent?.trim().startsWith('Note')) as HTMLElement;
    const note = label.querySelector('input')!; note.value = 'provably unsent on a fresh empty line'; note.dispatchEvent(new Event('input')); fixture.detectChanges();
    const button = (name: string) => Array.from(fixture.nativeElement.querySelectorAll('button')).find(node => (node as HTMLButtonElement).textContent?.trim() === name) as HTMLButtonElement;
    return { fixture, editor, api, note, button };
  }
  for (const diplomatic of ['', null]) {
    it(`allows explicit local form discard on a known-empty L1 source (${String(diplomatic)}) without inventing an ancestor`, () => {
      const s = setup(diplomatic); const before = Object.entries(localStorage);
      expect(s.editor.currentRevisionId()).toBeNull(); expect(s.button('Add').disabled).toBeTrue(); expect(s.editor.hasNavigationWork()).toBeTrue();
      expect(s.button('Discard unsubmitted form edits').disabled).toBeFalse(); s.button('Discard unsubmitted form edits').click(); s.fixture.detectChanges();
      expect(s.note.value).toBe(''); expect(s.editor.currentRevisionId()).toBeNull(); expect(s.button('Add').disabled).toBeTrue(); expect(s.editor.hasNavigationWork()).toBeFalse();
      expect(Object.entries(localStorage)).toEqual(before); expect(s.api.addAnnotation).not.toHaveBeenCalled(); expect(s.api.appendRevision).not.toHaveBeenCalled(); s.fixture.destroy();
    });
  }
  it('does not infer known-empty L1 from a null revision inventory', () => {
    const s = setup('', null); expect(s.button('Discard unsubmitted form edits').disabled).toBeTrue(); s.editor.discardUnsubmittedForms();
    expect(s.note.value).toContain('provably unsent'); expect(s.editor.hasNavigationWork()).toBeTrue(); s.fixture.destroy();
  });
  it('keeps inconsistent nonempty text without a named revision fenced', () => {
    const s = setup('αβγ'); expect(s.button('Discard unsubmitted form edits').disabled).toBeTrue(); s.editor.discardUnsubmittedForms();
    expect(s.note.value).toContain('provably unsent'); expect(s.editor.hasNavigationWork()).toBeTrue(); s.fixture.destroy();
  });
  it('recognizes a complete L0-only inventory as known absence of L1 without enabling Add', () => {
    const s = setup(null, [{ id: 'rev-raw', layer: 'L0RawRecognition', text: 'model text' }]);
    expect(s.editor.knownEmptyAnnotationSource()).toBeTrue(); s.button('Discard unsubmitted form edits').click(); s.fixture.detectChanges();
    expect(s.editor.currentRevisionId()).toBeNull(); expect(s.button('Add').disabled).toBeTrue(); expect(s.editor.hasNavigationWork()).toBeFalse(); s.fixture.destroy();
  });
  for (const revisions of [[null], [{ id: 'rev-unknown', layer: 'unknown' }], [{ id: 'rev-l1', layer: 'L1Diplomatic', text: '' }]]) {
    it(`does not infer known-empty from an incomplete or contradictory inventory ${JSON.stringify(revisions)}`, () => {
      const s = setup('', revisions); expect(s.editor.knownEmptyAnnotationSource()).toBeFalse(); expect(s.button('Discard unsubmitted form edits').disabled).toBeTrue();
      s.editor.discardUnsubmittedForms(); expect(s.note.value).toContain('provably unsent'); expect(s.editor.hasNavigationWork()).toBeTrue(); s.fixture.destroy();
    });
  }
  it('known-empty metadata never releases an uncertain first L1 write recovered from its journal', () => {
    seedOwnedDraft('ln-empty-forms', '', '', { baseRevisionId: null, unconfirmedWrites: [{ version: 1, kind: 'line-editor-write', data: { submittedText: 'possibly committed', acknowledged: false } }] });
    const s = setup(); const before = Object.entries(localStorage); expect(s.editor.knownEmptyAnnotationSource()).toBeTrue(); expect(s.editor.unconfirmedWrite()).toBeTrue();
    expect(s.button('Discard unsubmitted form edits').disabled).toBeTrue(); s.editor.discardUnsubmittedForms();
    expect(s.editor.unconfirmedWrite()).toBeTrue(); expect(s.editor.currentRevisionId()).toBeNull(); expect(s.note.value).toContain('provably unsent'); expect(Object.entries(localStorage)).toEqual(before);
    expect(s.api.appendRevision).not.toHaveBeenCalled(); s.fixture.destroy();
  });

});
