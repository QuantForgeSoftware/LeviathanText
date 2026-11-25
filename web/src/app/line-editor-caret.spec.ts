import { TestBed } from '@angular/core/testing';
import { of, Subject } from 'rxjs';
import { ApiClient } from './api-client';
import { LineEditor } from './line-editor';
import { provideWorkspaceTestAccess, readOwnedDraft, TEST_WORKSPACE_SURFACE_ID } from './workspace-testing.fixture.spec';

describe('LineEditor caret-only annotation targeting', () => {
  const text = 'α😀β\u0313γ';
  beforeEach(() => localStorage.clear());
  afterEach(() => { TestBed.resetTestingModule(); localStorage.clear(); });

  function setup(role: 'Reviewer' | 'Reader' = 'Reviewer', empty = false) {
    const api = {
      line: jasmine.createSpy('line').and.returnValue(of(empty
        ? { line: 'ln-caret', diplomatic: null, currentDiplomaticRevisionId: null, history: [], revisions: [] }
        : { line: 'ln-caret', diplomatic: text, currentDiplomaticRevisionId: 'rev-caret',
            history: [{ id: 'rev-caret', text, author: 'generated' }], revisions: [] })),
      annotations: jasmine.createSpy('annotations').and.returnValue(of([])),
      addAnnotation: jasmine.createSpy('addAnnotation').and.returnValue(of({ annotationId: 'ann-caret', anchoredRevisionId: 'rev-caret' })),
      appendRevision: jasmine.createSpy('appendRevision'),
      providers: () => of({ providers: [] }),
    };
    TestBed.configureTestingModule({ imports: [LineEditor], providers: [
      provideWorkspaceTestAccess({ role }), { provide: ApiClient, useValue: api },
    ] });
    const fixture = TestBed.createComponent(LineEditor);
    fixture.componentRef.setInput('surfaceId', TEST_WORKSPACE_SURFACE_ID);
    fixture.componentRef.setInput('lineId', 'ln-caret');
    fixture.componentRef.setInput('authorId', 'generated'); fixture.detectChanges();
    const input = fixture.nativeElement.querySelector('input.greek') as HTMLInputElement;
    const button = (label: string) => Array.from(fixture.nativeElement.querySelectorAll('button'))
      .find(b => (b as HTMLButtonElement).textContent?.trim() === label) as HTMLButtonElement;
    return { api, fixture, input, button };
  }

  for (const event of ['click', 'keyup', 'select']) {
    it(`targets the scalar under the native caret after ${event}, without a text edit`, () => {
      const s = setup(); const storageBefore = Object.entries(localStorage);
      s.input.setSelectionRange(3, 3);
      s.input.dispatchEvent(new Event(event, { bubbles: true })); s.fixture.detectChanges();
      expect(s.fixture.nativeElement.textContent).toContain('position 2');
      expect(s.button('Undo').disabled).toBeTrue();
      expect(s.button('Save revision').disabled).toBeTrue();
      expect(Object.entries(localStorage)).toEqual(storageBefore);
      s.button('Mark unclear (at caret)').click(); s.fixture.detectChanges();
      expect(s.api.addAnnotation).toHaveBeenCalledWith('ln-caret', jasmine.objectContaining({
        anchoredRevisionId: 'rev-caret', range: { start: 2, end: 3 },
      }));
      expect(s.api.appendRevision).not.toHaveBeenCalled();
    });
  }

  for (const [label, kind] of [['Insert lost gap (position)', 'Lost'], ['Insert word boundary (L2 proposal)', 'WordBoundary']]) {
    it(`targets a moved caret for ${kind} without editing text`, () => {
      const s = setup(); s.input.setSelectionRange(3, 3);
      s.input.dispatchEvent(new Event('select')); s.fixture.detectChanges();
      s.button(label).click(); s.fixture.detectChanges();
      expect(s.api.addAnnotation).toHaveBeenCalledWith('ln-caret', jasmine.objectContaining({
        kind, anchoredRevisionId: 'rev-caret', range: { start: 2, end: 2 },
      }));
      expect(s.api.appendRevision).not.toHaveBeenCalled();
    });
  }

  const unclear = 'Mark unclear (at caret)';
  const lost = 'Insert lost gap (position)';
  const boundary = 'Insert word boundary (L2 proposal)';

  for (const [label, empty, result] of [
    [unclear, false, { annotationId: 'ann-caret', anchoredRevisionId: 'rev-other' }],
    [lost, false, { annotationId: 'ann-caret', anchoredRevisionId: 'rev-other' }],
    [boundary, false, { annotationId: 'ann-caret', anchoredRevisionId: 'rev-other' }],
    [lost, true, { annotationId: 'ann-caret' }],
    [boundary, true, { annotationId: 'ann-caret', anchoredRevisionId: 'wrong-kind' }],
    [unclear, false, { annotationId: 'ann-bad id', anchoredRevisionId: 'rev-caret' }],
  ] as const) {
    it(`keeps ${label} with ${empty ? 'null' : 'named'} anchor unknown after ${JSON.stringify(result)}`, () => {
      const s = setup('Reviewer', empty);
      const response = new Subject<unknown>();
      s.api.addAnnotation.and.returnValue(response);
      const reads = s.api.line.calls.count();
      const expectedAnchor = empty ? null : 'rev-caret';
      s.button(label).click();
      const request = s.api.addAnnotation.calls.mostRecent().args[1];
      expect(request.anchoredRevisionId).toBe(expectedAnchor);
      response.next(result);
      s.fixture.detectChanges();
      const editor = s.fixture.componentInstance as any;
      const expected = jasmine.objectContaining({ phase: 'unknown', sourceRevisionId: expectedAnchor,
        request, knownRevisionId: null, knownResultId: null });
      expect(editor.manualWorkflow()).toEqual(expected);
      const draft = readOwnedDraft('ln-caret');
      expect(draft?.base).toEqual({ revisionId: expectedAnchor, text: empty ? '' : text });
      const packet: unknown = draft?.unconfirmedWrites.find(row => row.kind === 'line-editor-manual-workflow')?.data;
      expect(packet).toEqual(expected);
      s.button(label).click();
      expect(s.api.addAnnotation).toHaveBeenCalledTimes(1);
      expect(s.api.line).toHaveBeenCalledTimes(reads);
      expect(s.input.value).toBe(empty ? '' : text);
    });
  }

  for (const label of [lost, boundary]) {
    it(`preserves a valid server-selected anchor for ${label} on a previously empty line`, () => {
      const s = setup('Reviewer', true);
      const response = new Subject<unknown>();
      s.api.addAnnotation.and.returnValue(response);
      const reads = s.api.line.calls.count();
      s.button(label).click();
      expect(s.api.addAnnotation).toHaveBeenCalledOnceWith('ln-caret', jasmine.objectContaining({ anchoredRevisionId: null }));
      response.next({ annotationId: 'ann-caret', anchoredRevisionId: 'rev-server-selected' });
      s.fixture.detectChanges();
      const editor = s.fixture.componentInstance as any;
      expect(editor.manualWorkflow()).toBeNull();
      expect(s.api.line).toHaveBeenCalledTimes(reads + 1);
      expect(readOwnedDraft('ln-caret')?.base.revisionId).toBeNull();
    });
  }

  it('disables unclear at the end while preserving position-based gap tools', () => {
    const s = setup(); s.input.setSelectionRange(text.length, text.length);
    s.input.dispatchEvent(new Event('select')); s.fixture.detectChanges();
    expect(s.button('Mark unclear (at caret)').disabled).toBeTrue();
    expect(s.button('Insert lost gap (position)').disabled).toBeFalse();
    s.button('Mark unclear (at caret)').click(); expect(s.api.addAnnotation).not.toHaveBeenCalled();
  });

  it('does not turn a read-only caret event into an annotation or draft mutation', () => {
    const s = setup('Reader'); const storageBefore = Object.entries(localStorage);
    s.input.setSelectionRange(3, 3); s.input.dispatchEvent(new Event('click')); s.fixture.detectChanges();
    expect(s.button('Mark unclear (at caret)').disabled).toBeTrue();
    expect(Object.entries(localStorage)).toEqual(storageBefore);
    expect(s.api.addAnnotation).not.toHaveBeenCalled();
    expect(s.fixture.nativeElement.textContent).toContain('reviewer account');
  });
});
