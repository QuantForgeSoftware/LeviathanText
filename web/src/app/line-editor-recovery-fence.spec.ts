import { By } from '@angular/platform-browser';
import { ProposalPanel } from './proposal-panel';
import { WorkspaceDraftStore } from './workspace-draft-store';
import { TestBed } from '@angular/core/testing';
import { NEVER, of, Subject } from 'rxjs';
import { ApiClient } from './api-client';
import { LineEditor } from './line-editor';

const l1Ack = (revisionId: string) => ({
  revisionId, surfaceId: TEST_WORKSPACE_SURFACE_ID, layer: 'L1Diplomatic', merged: false,
});
import {
  provideWorkspaceTestAccess, seedOwnedDraft, TEST_WORKSPACE_SURFACE_ID,
} from './workspace-testing.fixture.spec';

describe('Observed owned recovery ambiguity in LineEditor', () => {
  const line = 'ln-generated-recovery-fence';
  const base = 'αβγ';
  const revision = 'rev-generated-recovery-fence';

  beforeEach(() => localStorage.clear());
  afterEach(() => { TestBed.resetTestingModule(); localStorage.clear(); });

  function storageEvidence(): [string, string | null][] {
    return Array.from({ length: localStorage.length }, (_, i) => {
      const key = localStorage.key(i)!;
      return [key, localStorage.getItem(key)] as [string, string | null];
    }).sort(([left], [right]) => left.localeCompare(right));
  }

  function setup() {
    const api = {
      line: jasmine.createSpy('line').and.callFake((id: string) => of({
        line: id, diplomatic: base,
        history: [{ id: revision, text: base, layer: 'L1Diplomatic', author: 'generated', at: '' }],
        revisions: [],
      })),
      annotations: jasmine.createSpy('annotations').and.returnValue(of([])),
      providers: () => of({ providers: [] }),
      appendRevision: jasmine.createSpy('appendRevision').and.returnValue(NEVER),
      addAnnotation: jasmine.createSpy('addAnnotation').and.returnValue(NEVER),
      setLineOrientation: jasmine.createSpy('setLineOrientation').and.returnValue(NEVER),
    };
    TestBed.configureTestingModule({ imports: [LineEditor], providers: [
      provideWorkspaceTestAccess(), { provide: ApiClient, useValue: api },
    ] });
    const fixture = TestBed.createComponent(LineEditor);
    fixture.componentRef.setInput('lineId', line);
    fixture.componentRef.setInput('surfaceId', TEST_WORKSPACE_SURFACE_ID);
    fixture.componentRef.setInput('authorId', 'generated');
    fixture.detectChanges();
    const editor = fixture.componentInstance as any;
    const button = (label: string) => Array.from(fixture.nativeElement.querySelectorAll('button')).find(
      node => (node as HTMLButtonElement).textContent?.trim() === label) as HTMLButtonElement;
    return { fixture, editor, api, button };
  }

  function seedProblem(mode: string) {
    const root = seedOwnedDraft(line, 'root text', base, { baseRevisionId: revision });
    const prefix = root.storageKey.slice(0, -root.recordId.length);
    if (mode === 'competing tips') {
      seedOwnedDraft(line, 'first tip', base, { baseRevisionId: revision });
      const original = JSON.parse(root.raw);
      original.snapshot.unconfirmedWrites = [{ version: 1, kind: 'line-editor-write', data: { submitted: 'unknown', acknowledged: false } }];
      localStorage.setItem(prefix + 'second-tip', JSON.stringify({ ...original, recordId: 'second-tip', parentRecordId: root.recordId }));
    } else if (mode === 'missing ancestor') {
      localStorage.setItem(root.storageKey, JSON.stringify({ ...JSON.parse(root.raw), parentRecordId: 'missing' }));
    } else {
      localStorage.setItem(root.storageKey, '{bad retained recovery');
    }
  }

  function storageEvent(key: string | null, storageArea = localStorage, oldValue = 'earlier', newValue = 'later') {
    window.dispatchEvent(new StorageEvent('storage', { key, storageArea, oldValue, newValue }));
  }

  for (const mode of ['competing tips', 'missing ancestor', 'invalid record']) {
    it(`blocks new writes with ${mode} without adopting or changing evidence`, () => {
      seedProblem(mode);
      const before = storageEvidence();
      const s = setup();
      const text = s.fixture.nativeElement.querySelector('input.greek') as HTMLInputElement;
      s.editor.markUnclear();
      s.editor.applyOrientation();
      text.value = 'must not submit';
      text.dispatchEvent(new Event('input', { bubbles: true }));
      s.editor.save();
      s.fixture.detectChanges();

      expect(s.api.addAnnotation).not.toHaveBeenCalled();
      expect(s.api.setLineOrientation).not.toHaveBeenCalled();
      expect(s.api.appendRevision).not.toHaveBeenCalled();
      expect(s.editor.proposalWriteBlocked()).toBeTrue();
      expect(s.editor.hasNavigationWork()).toBeFalse();
      expect(s.editor.text()).toBe(base);
      expect(text.readOnly).toBeTrue();
      expect(s.button('Download local recovery history')).toBeTruthy();
      expect(s.fixture.nativeElement.textContent).toContain('new writes are blocked');
      expect(storageEvidence()).toEqual(before);
      s.fixture.destroy();
    });
  }

  it('allows a different line to load and edit without clearing the blocked line history', () => {
    seedProblem('competing tips');
    const before = storageEvidence();
    const s = setup();
    expect(s.editor.hasNavigationWork()).toBeFalse();
    s.fixture.componentRef.setInput('lineId', 'ln-generated-other');
    s.fixture.detectChanges();
    expect(s.editor.proposalWriteBlocked()).toBeFalse();
    expect(s.editor.workspaceWritable()).toBeTrue();
    expect(s.editor.payload()?.line).toBe('ln-generated-other');
    for (const [key, raw] of before) expect(localStorage.getItem(key)).toBe(raw);
    s.fixture.destroy();
  });

  it('allows native read-only keyboard navigation and copy while fencing save and undo', () => {
    seedProblem('competing tips');
    const s = setup();
    const input = s.fixture.nativeElement.querySelector('input.greek') as HTMLInputElement;
    for (const [key, ctrlKey, blocked] of [
      ['Tab', false, false], ['ArrowLeft', false, false], ['c', true, false],
      ['s', true, true], ['z', true, true],
    ] as const) {
      const event = new KeyboardEvent('keydown', { key, ctrlKey, bubbles: true, cancelable: true });
      input.dispatchEvent(event);
      expect(event.defaultPrevented).withContext(key).toBe(blocked);
    }
    input.setSelectionRange(2, 2);
    input.dispatchEvent(new Event('select'));
    expect(s.editor.caret()).toBe(2);
    expect(s.api.appendRevision).not.toHaveBeenCalled();
    s.fixture.destroy();
  });

  it('keeps a unique owned draft editable and preserves normal save dispatch', () => {
    seedOwnedDraft(line, base + 'δ', base, { baseRevisionId: revision });
    const s = setup();
    expect(s.editor.text()).toBe(base + 'δ');
    expect(s.editor.proposalWriteBlocked()).toBeFalse();
    s.editor.save();
    expect(s.api.appendRevision).toHaveBeenCalledOnceWith(line, 'L1Diplomatic', base + 'δ', 'generated', revision, true);
    s.fixture.destroy();
  });

  it('fences only exact-area and exact-scope events and keeps observed ABA fenced', () => {
    const s = setup();
    const current = storageEvidence().find(([key]) => key.startsWith('leviathan:workspace-draft:'))!;
    storageEvent('leviathan:draft:unrelated');
    storageEvent(current[0], sessionStorage);
    expect(s.editor.proposalWriteBlocked()).toBeFalse();
    const note = Array.from(s.fixture.nativeElement.querySelectorAll('.annotation-form label')).find(
      item => (item as HTMLElement).textContent?.trim().startsWith('Note')) as HTMLElement;
    const field = note.querySelector('input')!;
    field.value = 'mounted exact note α\u0313';
    field.dispatchEvent(new Event('input', { bubbles: true }));
    const before = storageEvidence();
    storageEvent(current[0]);
    storageEvent(current[0], localStorage, 'later', 'earlier');
    s.editor.markUnclear();
    s.fixture.detectChanges();

    expect(s.editor.proposalWriteBlocked()).toBeTrue();
    expect(s.api.addAnnotation).not.toHaveBeenCalled();
    expect(s.editor.formDescription()).toBe('mounted exact note α\u0313');
    expect(s.editor.hasNavigationWork()).toBeTrue();
    expect(storageEvidence()).toEqual(before);
    s.fixture.destroy();
  });

  it('keeps a submitted revision unresolved when a late acknowledgement follows the observed change', () => {
    const s = setup();
    const ack = new Subject<any>();
    s.api.appendRevision.and.returnValue(ack);
    const input = s.fixture.nativeElement.querySelector('input.greek') as HTMLInputElement;
    input.value = 'submitted α\u0313😀';
    input.dispatchEvent(new Event('input', { bubbles: true }));
    s.editor.save();
    expect(s.api.appendRevision).toHaveBeenCalledTimes(1);
    const before = storageEvidence(), reads = s.api.line.calls.count();
    storageEvent(before[0][0]);
    ack.next(l1Ack('rev-late'));
    s.editor.save();
    s.fixture.detectChanges();

    expect(s.api.line.calls.count()).toBe(reads);
    expect(s.api.appendRevision).toHaveBeenCalledTimes(1);
    expect(s.editor.unconfirmedWrite()).toBeTrue();
    expect(s.editor.hasNavigationWork()).toBeTrue();
    expect(s.editor.text()).toBe('submitted α\u0313😀');
    expect(storageEvidence()).toEqual(before);
    s.fixture.componentRef.setInput('lineId', 'ln-forced-after-dispatch');
    s.fixture.detectChanges();
    expect(s.editor.unconfirmedWrite()).toBeTrue();
    expect(s.editor.text()).toBe('submitted α\u0313😀');
    expect(s.api.line.calls.count()).toBe(reads);
    s.fixture.destroy();
  });

  it('a storage clear fences the mounted line without trapping a clean editor or its next line', () => {
    const s = setup();
    const oldKey = storageEvidence()[0][0];
    storageEvent(null);
    expect(s.editor.proposalWriteBlocked()).toBeTrue();
    expect(s.editor.hasNavigationWork()).toBeFalse();
    s.fixture.componentRef.setInput('lineId', 'ln-after-storage-fence');
    s.fixture.detectChanges();
    storageEvent(oldKey);
    expect(s.editor.proposalWriteBlocked()).toBeFalse();
    expect(s.editor.workspaceWritable()).toBeTrue();
    s.fixture.destroy();
  });
  function edit(s: ReturnType<typeof setup>, text: string) {
    const input = s.fixture.nativeElement.querySelector('input.greek') as HTMLInputElement;
    input.value = text;
    input.dispatchEvent(new Event('input', { bubbles: true }));
  }

  it('blocks L1 dispatch on a raw ancestor change before any storage event', () => {
    const first = seedOwnedDraft(line, base, base, { baseRevisionId: revision });
    const s = setup();
    edit(s, 'mounted α\u0313');
    localStorage.setItem(first.storageKey, first.raw + ' ');
    const before = storageEvidence();
    s.editor.save();
    expect(s.api.appendRevision).not.toHaveBeenCalled();
    expect(s.editor.proposalWriteBlocked()).toBeTrue();
    expect(s.editor.unconfirmedWrite()).toBeFalse();
    expect(s.editor.text()).toBe('mounted α\u0313');
    expect(storageEvidence()).toEqual(before);
    s.fixture.destroy();
  });

  for (const action of ['useLatestSavedText', 'keepDraftAfterCompare'] as const) {
    it(`preserves mounted text and undo when ${action} observes a raw change before an event`, () => {
      const first = seedOwnedDraft(line, base, base, { baseRevisionId: revision });
      const s = setup();
      edit(s, 'mounted α\u0313😀');
      s.editor.conflict.set(true);
      const undo = s.editor.undoStack().map((entry: object) => ({ ...entry }));
      expect(undo.length).toBeGreaterThan(0);
      localStorage.setItem(first.storageKey, first.raw + ' ');
      const before = storageEvidence();
      s.editor[action]();
      expect(s.editor.recoveryAdjudicationRequired()).toBeTrue();
      expect(s.editor.text()).toBe('mounted α\u0313😀');
      expect(s.editor.undoStack()).toEqual(undo);
      expect(s.editor.conflict()).toBeTrue();
      expect(s.editor.unconfirmedWrite()).toBeFalse();
      expect(s.api.appendRevision).not.toHaveBeenCalled();
      expect(storageEvidence()).toEqual(before);
      s.fixture.destroy();
    });
  }

  function freshPayload(text: string) {
    return { line, diplomatic: text,
      history: [{ id: 'rev-later', text, layer: 'L1Diplomatic', author: 'generated', at: '' }],
      revisions: [] };
  }

  it('fences a delayed fresh read before reconciling against a changed journal', () => {
    const first = seedOwnedDraft(line, base, base, { baseRevisionId: revision });
    const s = setup();
    edit(s, 'δ' + base);
    const response = new Subject<ReturnType<typeof freshPayload>>();
    s.api.line.and.returnValue(response);
    s.editor.reloadAfterConflict();
    expect(s.api.line.calls.count()).toBe(2);
    localStorage.setItem(first.storageKey, first.raw + ' ');
    const before = storageEvidence(), undo = s.editor.undoStack();
    response.next(freshPayload(base + 'ζ'));
    expect(s.editor.recoveryAdjudicationRequired()).toBeTrue();
    expect(s.editor.text()).toBe('δ' + base);
    expect(s.editor.undoStack()).toBe(undo);
    expect(s.editor.draftBaseRevisionId).toBe(revision);
    expect(s.editor.unconfirmedWrite()).toBeFalse();
    expect(storageEvidence()).toEqual(before);
    s.fixture.destroy();
  });

  it('retains the observed write acknowledgement when its later read sees a changed journal', () => {
    const first = seedOwnedDraft(line, base, base, { baseRevisionId: revision });
    const s = setup();
    const submitted = 'mounted α\u0313😀';
    edit(s, submitted);
    const ack = new Subject<{ revisionId: string }>();
    s.api.appendRevision.and.returnValue(ack);
    s.editor.save();
    const response = new Subject<ReturnType<typeof freshPayload>>();
    s.api.line.and.returnValue(response);
    ack.next(l1Ack('rev-ack'));
    expect(s.editor.pendingAcknowledged).toBeTrue();
    const pending = s.editor.pendingWrite;
    expect(pending).not.toBeNull();
    localStorage.setItem(first.storageKey, first.raw + ' ');
    const before = storageEvidence();
    response.next(freshPayload(submitted + 'ζ'));
    expect(s.editor.recoveryAdjudicationRequired()).toBeTrue();
    expect(s.editor.pendingWrite).toBe(pending);
    expect(s.editor.pendingAcknowledged).toBeTrue();
    expect(s.editor.unconfirmedWrite()).toBeFalse();
    expect(s.editor.text()).toBe(submitted);
    expect(s.editor.draftBaseRevisionId).toBe(revision);
    expect(s.api.appendRevision).toHaveBeenCalledTimes(1);
    expect(storageEvidence()).toEqual(before);
    s.fixture.destroy();
  });

  it('advances the witness over ordinary own drafts and dispatches L1 once', () => {
    const s = setup();
    edit(s, 'first α\u0313');
    edit(s, 'second α\u0313');
    const before = storageEvidence().length;
    s.editor.save();
    expect(s.api.appendRevision).toHaveBeenCalledOnceWith(line, 'L1Diplomatic', 'second α\u0313', 'generated', revision, true);
    expect(storageEvidence().length).toBe(before + 1);
    expect(s.editor.recoveryAdjudicationRequired()).toBeFalse();
    s.fixture.destroy();
  });

  it('wires the proposal save preflight to the mounted journal without a storage event', () => {
    const first = seedOwnedDraft(line, base, base, { baseRevisionId: revision });
    const s = setup();
    const panel = s.fixture.debugElement.query(By.directive(ProposalPanel)).componentInstance as ProposalPanel;
    expect(panel.savePreflight()()).toBeTrue();
    localStorage.setItem(first.storageKey, first.raw + ' ');
    const before = storageEvidence();
    expect(panel.savePreflight()()).toBeFalse();
    expect(s.editor.proposalWriteBlocked()).toBeTrue();
    expect(s.editor.proposalMutationPending()).toBeFalse();
    expect(storageEvidence()).toEqual(before);
    s.fixture.destroy();
  });

  it('keeps the mounted manual form and blocks its first request before a delayed storage event', () => {
    const first = seedOwnedDraft(line, base, base, { baseRevisionId: revision });
    const s = setup();
    const note = Array.from(s.fixture.nativeElement.querySelectorAll('.annotation-form label')).find(
      item => (item as HTMLElement).textContent?.trim().startsWith('Note')) as HTMLElement;
    const field = note.querySelector('input')!;
    field.value = 'manual α\u0313😀';
    field.dispatchEvent(new Event('input', { bubbles: true }));
    localStorage.setItem(first.storageKey, first.raw + ' ');
    const before = storageEvidence();
    s.editor.markUnclear();
    expect(s.api.addAnnotation).not.toHaveBeenCalled();
    expect(s.editor.manualWorkflow()).toBeNull();
    expect(s.editor.formDescription()).toBe('manual α\u0313😀');
    expect(s.editor.recoveryAdjudicationRequired()).toBeTrue();
    expect(storageEvidence()).toEqual(before);
    s.fixture.destroy();
  });

  it('allows the first manual request after stable own draft and pending appends', () => {
    const s = setup();
    edit(s, 'mounted α\u0313');
    edit(s, base);
    const input = s.fixture.nativeElement.querySelector('input.greek') as HTMLInputElement;
    input.setSelectionRange(0, 0);
    input.dispatchEvent(new Event('select', { bubbles: true }));
    const before = storageEvidence().length;
    s.editor.markUnclear();
    expect(s.api.addAnnotation).toHaveBeenCalledTimes(1);
    expect(s.editor.manualWorkflow()?.phase).toBe('pending');
    expect(s.editor.recoveryAdjudicationRequired()).toBeFalse();
    expect(storageEvidence().length).toBe(before + 1);
    s.fixture.destroy();
  });

  it('clears only the unsent manual marker if the journal changes after its pending append', () => {
    const first = seedOwnedDraft(line, base, base, { baseRevisionId: revision });
    const s = setup();
    const store: WorkspaceDraftStore = s.editor.draftStore;
    const save = store.saveWithWitness.bind(store);
    spyOn(store, 'saveWithWitness').and.callFake((...args) => {
      const saved = save(...args);
      localStorage.setItem(first.storageKey, first.raw + ' ');
      return saved;
    });
    const before = storageEvidence().length;
    s.editor.markUnclear();
    expect(s.api.addAnnotation).not.toHaveBeenCalled();
    expect(s.editor.manualWorkflow()).toBeNull();
    expect(s.editor.recoveryAdjudicationRequired()).toBeTrue();
    const after = storageEvidence();
    expect(after.length).toBe(before + 1);
    expect(after.some(([, raw]) => raw?.includes('line-editor-manual-workflow'))).toBeTrue();
    s.fixture.destroy();
  });

  it('acquires the first witness when initially unavailable storage becomes readable and empty', () => {
    const length = spyOnProperty(Storage.prototype, 'length', 'get').and.throwError('generated storage outage');
    const s = setup();
    expect(s.editor.draftWitness).toBeUndefined();
    length.and.callThrough();
    expect(storageEvidence()).toEqual([]);
    edit(s, 'mounted α\u0313');
    expect(s.editor.draftWitness).toBeDefined();
    const [[key, raw]] = storageEvidence();
    localStorage.setItem(key, raw! + ' ');
    const before = storageEvidence();
    s.editor.save();
    expect(s.api.appendRevision).not.toHaveBeenCalled();
    expect(s.editor.recoveryAdjudicationRequired()).toBeTrue();
    expect(s.editor.text()).toBe('mounted α\u0313');
    expect(storageEvidence()).toEqual(before);
    s.fixture.destroy();
  });

  for (const state of ['healthy existing record', 'malformed existing record'] as const) {
    it(`fences initially unread ${state} after storage recovers without adopting or publishing`, () => {
      const first = seedOwnedDraft(line, 'previously unread', base, { baseRevisionId: revision });
      if (state === 'malformed existing record') localStorage.setItem(first.storageKey, '{malformed');
      const before = storageEvidence();
      const length = spyOnProperty(Storage.prototype, 'length', 'get').and.throwError('generated storage outage');
      const s = setup();
      expect(s.editor.text()).toBe(base);
      expect(s.editor.draftWitness).toBeUndefined();
      length.and.callThrough();
      edit(s, 'mounted α\u0313');
      s.editor.save();
      expect(s.api.appendRevision).not.toHaveBeenCalled();
      expect(s.editor.recoveryAdjudicationRequired()).toBeTrue();
      expect(s.editor.text()).toBe('mounted α\u0313');
      expect(storageEvidence()).toEqual(before);
      s.fixture.destroy();
    });
  }

  for (const [reason, message] of [
    ['journal-full', 'Local recovery reached its record or byte limit.'],
    ['record-too-large', 'This local recovery record exceeds the byte limit.'],
  ] as const) {
    it(`reports ${reason} as a local persistence issue while retaining mounted text`, () => {
      const s = setup();
      const store: WorkspaceDraftStore = s.editor.draftStore;
      spyOn(store, 'saveWithWitness').and.returnValue({ result: { ok: false, reason } });
      edit(s, 'mounted α\u0313');
      expect(s.editor.draftPersistenceStatus()).toContain(message);
      expect(s.editor.draftRecordCount()).toBe(storageEvidence().length);
      expect(s.editor.text()).toBe('mounted α\u0313');
      expect(s.editor.proposalWriteBlocked()).toBeFalse();
      storageEvent(null);
      expect(s.editor.draftRecordCount()).toBeNull();
      s.fixture.destroy();
    });
  }

  it('hides occupancy after a witness recheck reports unavailable', () => {
    const s = setup();
    expect(s.editor.draftRecordCount()).toBe(storageEvidence().length);
    const store: WorkspaceDraftStore = s.editor.draftStore;
    spyOn(store, 'recheckWitness').and.returnValue('unavailable');
    const panel = s.fixture.debugElement.query(By.directive(ProposalPanel)).componentInstance as ProposalPanel;
    expect(panel.savePreflight()()).toBeTrue();
    expect(s.editor.draftRecordCount()).toBeNull();
    s.fixture.destroy();
  });

  function formField(s: ReturnType<typeof setup>, selector: string, label: string): HTMLInputElement {
    const labels = Array.from(s.fixture.nativeElement.querySelectorAll(`${selector} label`)) as HTMLElement[];
    return labels.find(field => field.textContent?.trim().startsWith(label))!.querySelector('input')!;
  }

  function changeField(field: HTMLInputElement, value: string): void {
    field.value = value;
    field.dispatchEvent(new Event('input', { bubbles: true }));
  }

  it('allows explicit discard of only definitely-unsent forms under the observed journal fence', () => {
    const s = setup();
    const note = formField(s, '.annotation-form', 'Note');
    const start = formField(s, '.annotation-form', 'Start');
    const script = formField(s, '.orientation', 'Script');
    changeField(note, 'mounted α\u0313😀');
    changeField(start, '01');
    changeField(script, '  Grek  ');
    const before = storageEvidence();
    const undo = s.editor.undoStack();
    storageEvent(before[0][0]);
    s.fixture.detectChanges();
    changeField(note, 'refused note');
    changeField(start, '99');
    changeField(script, 'Latn');
    expect([note.value, start.value, script.value]).toEqual(['mounted α\u0313😀', '01', '  Grek  ']);
    expect(s.editor.hasNavigationWork()).toBeTrue();
    const discard = s.button('Discard unsubmitted form edits');
    expect(discard.disabled).toBeFalse();
    discard.click();
    s.fixture.detectChanges();
    expect([note.value, start.value, script.value]).toEqual(['', '0', '']);
    expect(s.editor.text()).toBe(base);
    expect(s.editor.undoStack()).toBe(undo);
    expect(s.editor.hasNavigationWork()).toBeFalse();
    expect(s.editor.recoveryAdjudicationRequired()).toBeTrue();
    expect(s.api.addAnnotation).not.toHaveBeenCalled();
    expect(s.api.setLineOrientation).not.toHaveBeenCalled();
    expect(storageEvidence()).toEqual(before);
    s.fixture.destroy();
  });

  it('keeps discard blocked when an already-dispatched manual request becomes unknown', () => {
    const s = setup();
    const note = formField(s, '.annotation-form', 'Note');
    changeField(note, 'keep unsent note');
    s.editor.markUnclear();
    expect(s.api.addAnnotation).toHaveBeenCalledTimes(1);
    const before = storageEvidence();
    storageEvent(before[0][0]);
    s.fixture.detectChanges();
    expect(s.editor.manualWorkflow()?.phase).toBe('unknown');
    expect(s.button('Discard unsubmitted form edits').disabled).toBeTrue();
    s.editor.discardUnsubmittedForms();
    expect(s.editor.formDescription()).toBe('keep unsent note');
    expect(s.editor.hasNavigationWork()).toBeTrue();
    expect(s.editor.recoveryAdjudicationRequired()).toBeTrue();
    expect(storageEvidence()).toEqual(before);
    s.fixture.destroy();
  });

  it('keeps a mounted-only L1 edit when a forced line input follows a failed draft append', () => {
    const s = setup();
    const store: WorkspaceDraftStore = s.editor.draftStore;
    spyOn(store, 'saveWithWitness').and.returnValue({ result: { ok: false, reason: 'storage-or-serialization-failed' } });
    const before = storageEvidence(), reads = s.api.line.calls.count();
    edit(s, 'mounted only α\u0313😀');
    const undo = s.editor.undoStack();
    expect(s.editor.draftPersistenceStatus()).toContain('Recovery persistence failed');
    expect(s.editor.recoveryAdjudicationRequired()).toBeFalse();
    s.fixture.componentRef.setInput('lineId', 'ln-forced-after-persistence-failure');
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('[data-workspace-line-editor]').hidden).toBeTrue();
    expect(s.editor.text()).toBe('mounted only α\u0313😀');
    expect(s.editor.undoStack()).toBe(undo);
    expect(s.editor.hasNavigationWork()).toBeTrue();
    expect(s.api.line.calls.count()).toBe(reads);
    expect(storageEvidence()).toEqual(before);
    s.fixture.destroy();
  });

  it('allows only the verified original scope to inspect quarantined mounted text after a line ABA', () => {
    const s = setup();
    const store: WorkspaceDraftStore = s.editor.draftStore;
    spyOn(store, 'saveWithWitness').and.returnValue({ result: { ok: false, reason: 'storage-or-serialization-failed' } });
    const before = storageEvidence();
    const lateRead = new Subject<unknown>();
    s.api.line.and.returnValue(lateRead);
    s.editor.refresh();
    const reads = s.api.line.calls.count();
    const text = '  local α\u0313😀  ';
    edit(s, text);
    const undo = s.editor.undoStack();
    const view = () => s.fixture.nativeElement.querySelector('[data-retained-mounted-draft]') as HTMLDetailsElement | null;
    s.fixture.componentRef.setInput('lineId', 'ln-forced-unrelated');
    s.fixture.detectChanges();
    expect(view()).toBeNull();
    lateRead.next({ line, diplomatic: 'stale response', history: [] });
    const access = s.editor.access;
    const owner = access.owner();
    const ownerRead = spyOn(access, 'owner').and.returnValue({ ...owner, accountId: 'other-generated-owner' });
    s.fixture.componentRef.setInput('lineId', line);
    s.fixture.detectChanges();
    expect(view()).toBeNull();
    ownerRead.and.returnValue(owner);
    s.fixture.componentRef.setInput('surfaceId', 'surf-unrelated');
    s.fixture.detectChanges();
    expect(view()).toBeNull();
    s.fixture.componentRef.setInput('surfaceId', TEST_WORKSPACE_SURFACE_ID);
    s.fixture.detectChanges();
    expect(view()?.querySelector('[data-retained-mounted-text]')?.textContent).toBe(text);
    expect(s.fixture.nativeElement.querySelector('[data-workspace-line-editor]').hidden).toBeTrue();
    expect(s.editor.workspaceWritable()).toBeFalse();
    expect(s.editor.undoStack()).toBe(undo);
    s.editor.save();
    expect(s.api.appendRevision).not.toHaveBeenCalled();
    expect(s.api.line.calls.count()).toBe(reads);
    expect(storageEvidence()).toEqual(before);
    s.fixture.destroy();
  });

  it('conceals retained text synchronously and restores its read-only view after same-tick authorization ABA', () => {
    const s = setup();
    const store: WorkspaceDraftStore = s.editor.draftStore;
    spyOn(store, 'saveWithWitness').and.returnValue({ result: { ok: false, reason: 'storage-or-serialization-failed' } });
    const before = storageEvidence(), reads = s.api.line.calls.count();
    const text = 'retained α\u0313😀';
    edit(s, text);
    s.fixture.componentRef.setInput('lineId', 'ln-forced-before-suspension');
    s.fixture.detectChanges();
    s.fixture.componentRef.setInput('lineId', line);
    s.fixture.detectChanges();
    const details = s.fixture.nativeElement.querySelector('[data-retained-mounted-draft]') as HTMLDetailsElement;
    details.open = true;
    expect(details.hidden).toBeFalse();
    const access = s.editor.access, activeState = access.state();
    const active = spyOn(access, 'isActive').and.returnValue(false);
    s.editor.onWorkspaceAccess({ ...activeState, status: 'suspended', principal: null });
    expect(details.hidden).toBeTrue();
    expect(details.inert).toBeTrue();
    active.and.returnValue(true);
    s.editor.onWorkspaceAccess(activeState);
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('[data-retained-mounted-draft]')).toBe(details);
    expect(details.hidden).toBeFalse();
    expect(details.inert).toBeFalse();
    expect(details.querySelector('[data-retained-mounted-text]')?.textContent).toBe(text);
    s.fixture.componentRef.setInput('surfaceId', 'surf-forced-before-render');
    s.editor.ngOnChanges({ surfaceId: {} });
    expect(details.hidden).toBeTrue();
    expect(details.inert).toBeTrue();
    s.fixture.componentRef.setInput('surfaceId', TEST_WORKSPACE_SURFACE_ID);
    s.fixture.detectChanges();
    expect(details.hidden).toBeFalse();
    expect(details.inert).toBeFalse();
    expect(s.editor.workspaceWritable()).toBeFalse();
    expect(s.api.line.calls.count()).toBe(reads);
    expect(storageEvidence()).toEqual(before);
    s.fixture.destroy();
  });

  for (const acknowledged of [false, true]) {
    it(`retains a mounted-only ${acknowledged ? 'acknowledged' : 'unconfirmed'} L1 submission after the visible text returns to base`, () => {
      const s = setup();
      const store: WorkspaceDraftStore = s.editor.draftStore;
      spyOn(store, 'saveWithWitness').and.returnValue({ result: { ok: false, reason: 'storage-or-serialization-failed' } });
      const ack = new Subject<{ revisionId: string }>();
      const fresh = new Subject<unknown>();
      s.api.appendRevision.and.returnValue(ack);
      const before = storageEvidence();
      edit(s, 'original submission α\u0313😀');
      s.editor.save();
      expect(s.api.appendRevision).toHaveBeenCalledTimes(1);
      edit(s, base);
      expect(s.editor.dirty()).toBeFalse();
      expect(s.editor.draftPersistenceStatus()).toContain('Recovery persistence failed');
      if (acknowledged) {
        s.api.line.and.returnValue(fresh);
        ack.next(l1Ack('rev-acknowledged-revision'));
      }
      const submission = s.editor.pendingSubmission;
      const reads = s.api.line.calls.count();
      expect(s.editor.pendingAcknowledged).toBe(acknowledged);
      const view = () => s.fixture.nativeElement.querySelector('[data-retained-mounted-draft]') as HTMLDetailsElement | null;
      s.fixture.componentRef.setInput('lineId', 'ln-forced-pending-mounted');
      s.fixture.detectChanges();
      expect(view()).toBeNull();
      const access = s.editor.access, owner = access.owner();
      const ownerRead = spyOn(access, 'owner').and.returnValue({ ...owner, accountId: 'other-generated-owner' });
      s.fixture.componentRef.setInput('lineId', line);
      s.fixture.detectChanges();
      expect(view()).toBeNull();
      ownerRead.and.returnValue(owner);
      s.fixture.detectChanges();
      const details = view();
      expect(details?.querySelector('[data-retained-submitted-text]')?.textContent).toBe(submission.text);
      expect(details?.querySelector('[data-retained-submitted-parent]')?.textContent).toBe(revision);
      expect(details?.querySelector('[data-retained-submitted-status]')?.textContent).toBe(
        acknowledged ? 'Save acknowledged. The current line has not been confirmed.' : 'Save outcome unconfirmed.');
      expect(details?.querySelector('[data-retained-mounted-text]')).toBeNull();
      if (details) {
        const state = access.state();
        const active = spyOn(access, 'isActive').and.returnValue(false);
        s.editor.onWorkspaceAccess({ ...state, status: 'suspended', principal: null });
        expect(details.hidden).toBeTrue();
        expect(details.inert).toBeTrue();
        active.and.returnValue(true);
        s.editor.onWorkspaceAccess(state);
        s.fixture.detectChanges();
        expect(view()).toBe(details);
        expect(details.hidden).toBeFalse();
        expect(details.inert).toBeFalse();
      }
      if (!acknowledged) ack.next({ revisionId: 'late-revision' });
      fresh.next({ line, diplomatic: 'late reading', history: [] });
      expect(s.fixture.nativeElement.querySelector('[data-workspace-line-editor]').hidden).toBeTrue();
      expect(s.editor.pendingSubmission).toBe(submission);
      expect(s.editor.pendingSubmission?.text).toBe('original submission α\u0313😀');
      expect(s.editor.pendingAcknowledged).toBe(acknowledged);
      expect(s.editor.unconfirmedWrite()).toBe(!acknowledged);
      expect(s.editor.text()).toBe(base);
      expect(s.editor.hasNavigationWork()).toBeTrue();
      expect(s.api.line.calls.count()).toBe(reads);
      expect(storageEvidence()).toEqual(before);
      s.fixture.destroy();
    });
  }

});
