import { TestBed } from '@angular/core/testing';
import { NEVER, of, Subject } from 'rxjs';
import { ApiClient } from './api-client';
import { DualPane } from './dual-pane';
import { LineEditor } from './line-editor';
import { provideWorkspaceTestAccess, TEST_WORKSPACE_SURFACE_ID } from './workspace-testing.fixture.spec';

describe('Authoritative diplomatic pointer', () => {
  const line = 'ln-current-pointer';
  const a = { id: 'ra', text: 'αβγ', author: '', at: '1' };
  const b = { id: 'rb', text: 'βγα', author: '', at: '2' };
  const base = { line, diplomatic: a.text, history: [a, b], revisions: [] };

  beforeEach(() => localStorage.clear());
  afterEach(() => { TestBed.resetTestingModule(); localStorage.clear(); });

  function editorFor(data: object) {
    const responses = new Subject<object>();
    const api = {
      lineFresh: jasmine.createSpy().and.returnValues(of(data), responses),
      annotations: () => of([]),
      providers: () => of({ providers: [] }),
      appendRevision: jasmine.createSpy().and.returnValue(NEVER),
      addAnnotation: jasmine.createSpy().and.returnValue(NEVER),
      setLineOrientation: jasmine.createSpy().and.returnValue(NEVER),
    };
    TestBed.configureTestingModule({ imports: [LineEditor], providers: [
      provideWorkspaceTestAccess(), { provide: ApiClient, useValue: api },
    ] });
    const fixture = TestBed.createComponent(LineEditor);
    fixture.componentRef.setInput('lineId', line);
    fixture.componentRef.setInput('surfaceId', TEST_WORKSPACE_SURFACE_ID);
    fixture.componentRef.setInput('authorId', 'generated');
    fixture.detectChanges();
    return { fixture, editor: fixture.componentInstance as any, api, responses };
  }

  it('selects A for initial base, displayed revision, proposal and exact append parent while retaining chronological history', () => {
    const { editor, api } = editorFor({ ...base, currentDiplomaticRevisionId: a.id });
    expect(editor.draftBaseRevisionId).toBe(a.id);
    expect(editor.currentRevision().id).toBe(a.id);
    expect(editor.proposalRevision().id).toBe(a.id);
    expect(editor.annotationSourceRevision()).toBe(a.id);
    expect(editor.history()).toEqual([a, b]);
    editor.text.set('δαβγ');
    editor.save();
    expect(api.appendRevision.calls.mostRecent()?.args[4]).toBe(a.id);
  });

  it('reconciles a fresh response using its named base and retains the original selection while quarantined', () => {
    const { fixture, editor, responses } = editorFor({ ...base, currentDiplomaticRevisionId: a.id });
    editor.refresh();
    responses.next({ ...base, currentDiplomaticRevisionId: a.id });
    expect(editor.draftBaseRevisionId).toBe(a.id);
    editor.proposalMutationPending.set(true);
    fixture.componentRef.setInput('lineId', 'ln-other');
    fixture.detectChanges();
    expect(editor.currentRevision()).toBeNull();
    expect(editor.proposalRevision().id).toBe(a.id);
    expect(editor.proposalWriteBlocked()).toBeTrue();
  });

  it('preserves explicit null with audit history and legacy omission separately', () => {
    const { editor, responses } = editorFor({ ...base, diplomatic: null, currentDiplomaticRevisionId: null });
    expect(editor.currentRevision()).toBeNull();
    expect(editor.draftBaseRevisionId).toBeNull();
    expect(editor.text()).toBe('');
    editor.refresh();
    responses.next({ ...base, diplomatic: b.text });
    expect(editor.currentRevision().id).toBe(b.id);
    expect(editor.draftBaseRevisionId).toBe(b.id);
  });

  for (const invalid of [
    { currentDiplomaticRevisionId: 'missing' },
    { currentDiplomaticRevisionId: 12 },
    { currentDiplomaticRevisionId: '' },
    { currentDiplomaticRevisionId: null },
    { currentDiplomaticRevisionId: b.id },
    { currentDiplomaticRevisionId: a.id, history: [a, a, b] },
  ]) {
    it(`refuses mutation for contradictory explicit reading ${JSON.stringify(invalid)}`, () => {
      const { editor, api } = editorFor({ ...base, ...invalid });
      expect(editor.currentRevision()).toBeNull();
      expect(editor.loadFailed()).toBeTrue();
      editor.text.set('untrusted edit');
      editor.save();
      editor.applyOrientation();
      expect(api.appendRevision).not.toHaveBeenCalled();
      expect(api.setLineOrientation).not.toHaveBeenCalled();
    });
  }

  it('keeps mounted text and blocks writes after an invalid refresh', () => {
    const { editor, api, responses } = editorFor({ ...base, currentDiplomaticRevisionId: a.id });
    editor.text.set('δαβγ');
    editor.refresh();
    responses.next({ ...base, currentDiplomaticRevisionId: 'missing' });
    expect(editor.text()).toBe('δαβγ');
    expect(editor.draftBaseRevisionId).toBe(a.id);
    expect(editor.latestUnavailable()).toBeTrue();
    editor.save();
    expect(api.appendRevision).not.toHaveBeenCalled();
  });

  it('keeps an acknowledged submission after contradictory evidence and retries only its read', () => {
    const { editor, api, responses } = editorFor({ ...base, currentDiplomaticRevisionId: a.id });
    api.appendRevision.and.returnValue(of({ revisionId: 'rev-c', surfaceId: TEST_WORKSPACE_SURFACE_ID, layer: 'L1Diplomatic', merged: false }));
    editor.text.set('δαβγ');
    editor.save();
    responses.next({ ...base, currentDiplomaticRevisionId: 'missing' });
    expect(editor.pendingAcknowledged).toBeTrue();
    expect(editor.pendingSubmission).toEqual({ text: 'δαβγ', parentRevisionId: a.id });
    expect(editor.savingRevision()).toBeTrue();

    const saved = { ...a, id: 'rev-c', text: 'δαβγ' };
    api.lineFresh.and.returnValue(of({ ...base, diplomatic: saved.text, history: [a, b, saved], currentDiplomaticRevisionId: saved.id }));
    editor.reloadAfterConflict();
    expect(api.appendRevision).toHaveBeenCalledTimes(1);
    expect(api.lineFresh).toHaveBeenCalledTimes(3);
    expect(editor.savingRevision()).toBeFalse();
    expect(editor.currentRevision().id).toBe(saved.id);
    expect(editor.draftBaseRevisionId).toBe(saved.id);
  });

  it('uses the selected L1 annotation boundaries while keeping the independent L2 policy', () => {
    const api = {
      lineFresh: () => of({ ...base, currentDiplomaticRevisionId: a.id }),
      lineLayerHistory: () => of([{ ...b, id: 'l2', text: a.text }]),
      annotations: () => of([
        { kind: 'WordBoundary', anchoredRevisionId: a.id, range: { start: 1 } },
        { kind: 'WordBoundary', anchoredRevisionId: b.id, range: { start: 2 } },
      ]),
    };
    TestBed.configureTestingModule({ imports: [DualPane], providers: [
      provideWorkspaceTestAccess(), { provide: ApiClient, useValue: api },
    ] });
    const fixture = TestBed.createComponent(DualPane);
    fixture.componentRef.setInput('lineId', line);
    fixture.componentRef.setInput('imageLink', '');
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.pane .boundary')?.textContent).toBe('α·βγ');
    expect(fixture.nativeElement.querySelectorAll('.pane')[1].querySelector('.greek').textContent).toBe(a.text);
  });
});
