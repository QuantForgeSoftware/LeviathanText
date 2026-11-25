import { TestBed } from '@angular/core/testing';
import { of, Subject } from 'rxjs';
import { ApiClient } from './api-client';
import { LineEditor } from './line-editor';
import { WorkspaceAccess, WorkspaceAccessState } from './workspace-access-types';
import { provideWorkspaceTestAccess, TEST_WORKSPACE_SURFACE_ID, TEST_WORKSPACE_OWNER, TEST_WORKSPACE_PROJECT_ID, seedOwnedDraft } from './workspace-testing.fixture.spec';

class FormAccess implements WorkspaceAccess {
  private value: WorkspaceAccessState = { status: 'active', generation: 0, reason: 'generated', principal: { mode: 'account', ...TEST_WORKSPACE_OWNER, role: 'Reviewer' } };
  private listeners = new Set<(state: WorkspaceAccessState) => void>();
  state() { return this.value; } isActive() { return this.value.status === 'active'; }
  owner() { return this.isActive() ? TEST_WORKSPACE_OWNER : null; }
  projectId() { return this.isActive() ? TEST_WORKSPACE_PROJECT_ID : null; }
  capture() { const generation = this.value.generation; return this.isActive() ? { credential: 'generated-forms', projectId: TEST_WORKSPACE_PROJECT_ID, generation,
    current: () => this.isActive() && this.value.generation === generation } : null; }
  subscribe(listener: (state: WorkspaceAccessState) => void) { this.listeners.add(listener); listener(this.value); return () => this.listeners.delete(listener); }
  retry() {} setActive(active: boolean) { this.value = { ...this.value, status: active ? 'active' : 'suspended', generation: this.value.generation + 1 }; for (const listener of this.listeners) listener(this.value); }
}

/** Actual component/native DOM events and generated recording doubles only. */
describe('LineEditor preserves mounted unsubmitted forms during navigation', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => { TestBed.resetTestingModule(); localStorage.clear(); });
  function setup(access = new FormAccess()) {
    let sourceRevision: string | null = 'rev-forms', sourceText = 'αβγ';
    const annotation = new Subject<any>(), orientation = new Subject<any>(), revision = new Subject<any>();
    const api = {
      line: jasmine.createSpy('line').and.callFake((line: string) => of({ line, diplomatic: sourceText, direction: 'ltr', script: 'Grek',
        history: sourceRevision === null ? [] : [{ id: sourceRevision, text: sourceText, layer: 'L1Diplomatic', author: 'generated', at: '' }], revisions: [] })),
      annotations: jasmine.createSpy('annotations').and.returnValue(of([])), providers: () => of({ providers: [] }),
      addAnnotation: jasmine.createSpy('addAnnotation').and.returnValue(annotation),
      setLineOrientation: jasmine.createSpy('orientation').and.returnValue(orientation),
      appendRevision: jasmine.createSpy('appendRevision').and.returnValue(revision),
    };
    TestBed.configureTestingModule({ imports: [LineEditor], providers: [provideWorkspaceTestAccess({ access }), { provide: ApiClient, useValue: api }] });
    const fixture = TestBed.createComponent(LineEditor);
    fixture.componentRef.setInput('surfaceId', TEST_WORKSPACE_SURFACE_ID); fixture.componentRef.setInput('lineId', 'ln-forms');
    fixture.componentRef.setInput('authorId', 'generated'); fixture.detectChanges();
    const editor = fixture.componentInstance as any;
    const field = (name: string, section = '.annotation-form'): HTMLInputElement | HTMLSelectElement => {
      const label = Array.from(fixture.nativeElement.querySelectorAll(`${section} label`)).find(node => (node as HTMLElement).textContent?.trim().startsWith(name)) as HTMLElement;
      if (!label) throw new Error(`Missing actual control ${section}/${name}`);
      return label.querySelector('input,select')!;
    };
    const change = (name: string, value: string, section = '.annotation-form') => {
      const input = field(name, section); input.value = value;
      input.dispatchEvent(new Event(input instanceof HTMLSelectElement ? 'change' : 'input', { bubbles: true })); fixture.detectChanges();
    };
    const button = (name: string) => Array.from(fixture.nativeElement.querySelectorAll('button')).find(node => (node as HTMLButtonElement).textContent?.trim() === name) as HTMLButtonElement | undefined;
    const setServer = (revision: string | null, text = sourceText) => { sourceRevision = revision; sourceText = text; };
    return { fixture, editor, api, annotation, orientation, revision, field, change, button, access, setServer };
  }
  for (const [name, value, kind] of [
    ['Kind', 'AlternativeReading', 'Unclear'], ['Start', '1', 'Unclear'], ['End', '2', 'Unclear'], ['Note', 'new note', 'Unclear'],
    ['Alternative', 'ἄ', 'AlternativeReading'], ['Expansion', 'ἄ', 'Abbreviation'], ['Hand label', 'hand beta', 'DifferentHand'],
    ['Sequence group', 'group beta', 'CorrectionSequence'], ['Sequence index', '2', 'CorrectionSequence'], ['Order basis', 'Explicit', 'CorrectionSequence'],
    ['Extent', 'Estimated', 'Lost'], ['Estimated scalars', '4', 'Lost'],
  ]) {
    it(`blocks navigation after native annotation ${name} editing with clean L1`, () => {
      const s = setup();
      if (kind !== 'Unclear') s.change('Kind', kind);
      if (name === 'Estimated scalars') s.change('Extent', 'Estimated');
      s.change(name, value);
      // Reset preparatory kind/extent so each changed field independently
      // preserves its value even when that conditional control is hidden.
      if (kind !== 'Unclear') {
        if (name === 'Estimated scalars') s.change('Extent', 'Unknown');
        s.change('Kind', 'Unclear');
      }
      expect(s.editor.dirty()).toBeFalse(); expect(s.editor.hasNavigationWork()).toBeTrue();
      expect(s.api.addAnnotation).not.toHaveBeenCalled(); expect(s.api.setLineOrientation).not.toHaveBeenCalled(); s.fixture.destroy();
    });
  }
  for (const [name, value] of [['Direction', 'rtl'], ['Script', ' Grek ']]) {
    it(`blocks navigation after native raw orientation ${name} editing`, () => {
      const s = setup(); expect(s.editor.hasNavigationWork()).toBeFalse(); s.change(name, value, '.orientation');
      expect(s.editor.hasNavigationWork()).toBeTrue(); expect(s.api.setLineOrientation).not.toHaveBeenCalled(); s.fixture.destroy();
    });
  }
  it('preserves an unsent note if a caller forcibly changes the line input', () => {
    const s = setup(); s.change('Note', 'retained note'); const reads = s.api.line.calls.count();
    s.fixture.componentRef.setInput('lineId', 'ln-other'); s.fixture.detectChanges();
    expect(s.editor.formDescription()).toBe('retained note'); expect(s.editor.payload()?.line).toBe('ln-forms');
    expect(s.api.line.calls.count()).toBe(reads); expect(s.editor.hasNavigationWork()).toBeTrue(); s.fixture.destroy();
  });
  it('does not mistake caret-only navigation for unsubmitted forms', () => {
    const s = setup(); const input = s.fixture.nativeElement.querySelector('input.greek') as HTMLInputElement;
    input.setSelectionRange(1, 1); input.dispatchEvent(new Event('select')); s.fixture.detectChanges();
    expect(s.editor.hasNavigationWork()).toBeFalse(); expect(s.api.addAnnotation).not.toHaveBeenCalled(); s.fixture.destroy();
  });

  it('returns all fourteen raw values to their baseline without a false navigation guard', () => {
    const s = setup(); const initial = s.editor.annotationSnapshot(), storedBefore = Object.entries(localStorage);
    s.change('Kind', 'CorrectionSequence'); s.change('Start', '1'); s.change('End', '2'); s.change('Note', 'NFD ἄ😀');
    s.change('Hand label', 'β'); s.change('Sequence group', 'group'); s.change('Sequence index', '02'); s.change('Order basis', 'Explicit');
    s.change('Kind', 'AlternativeReading'); s.change('Alternative', 'γ'); s.change('Kind', 'Abbreviation'); s.change('Expansion', 'δ');
    s.change('Kind', 'Lost'); s.change('Extent', 'Estimated'); s.change('Estimated scalars', '4');
    s.change('Direction', 'rtl', '.orientation'); s.change('Script', ' Grek ', '.orientation');
    expect(s.editor.hasNavigationWork()).toBeTrue(); expect(Object.entries(localStorage)).toEqual(storedBefore); s.button('Discard unsubmitted form edits')!.click(); s.fixture.detectChanges();
    expect(s.editor.annotationSnapshot()).toEqual(initial); expect(s.editor.direction()).toBe('ltr'); expect(s.editor.script()).toBe('Grek');
    expect(s.editor.hasNavigationWork()).toBeFalse(); expect(s.api.addAnnotation).not.toHaveBeenCalled(); expect(s.api.setLineOrientation).not.toHaveBeenCalled(); s.fixture.destroy();
  });
  it('removes the guard when native values are explicitly returned to baseline', () => {
    const s = setup(); const emitted: boolean[] = []; s.editor.navigationBlocked.subscribe((value: boolean) => emitted.push(value));
    s.change('Note', 'draft'); s.change('Start', '01'); s.change('Script', ' Grek ', '.orientation'); expect(s.editor.hasNavigationWork()).toBeTrue();
    s.change('Note', ''); s.change('Start', '0'); s.change('Script', 'Grek', '.orientation');
    expect(s.editor.hasNavigationWork()).toBeFalse(); expect(emitted.at(-1)).toBeFalse(); s.fixture.destroy();
  });
  it('does not count correction/history selection alone as form editing', () => {
    const s = setup(); s.editor.selectCorrection(0); s.editor.stepCorrection(1); s.fixture.detectChanges();
    expect(s.editor.hasNavigationWork()).toBeFalse(); s.fixture.destroy();
  });
  for (const token of ['', '-1', '+1', '1.5', '1e2', ' 1 ', '１２', '9007199254740992', '2147483648', '1\u2028', '1\u2029']) {
    it(`retains invalid numeric start token ${JSON.stringify(token)} and refuses annotation dispatch`, () => {
      const s = setup(); s.change('Start', token); s.change('End', '2');
      expect(s.field('Start').value).toBe(token); expect(s.editor.hasNavigationWork()).toBeTrue(); expect(s.button('Add')!.disabled).toBeTrue();
      s.editor.addAnnotation(); expect(s.api.addAnnotation).not.toHaveBeenCalled(); expect(s.fixture.nativeElement.textContent).toContain('Entries are retained only in this open editor'); s.fixture.destroy();
    });
  }
  for (const [field, token, kind] of [['End', '', 'Unclear'], ['Sequence index', '-1', 'CorrectionSequence'], ['Sequence index', '2147483648', 'CorrectionSequence'], ['Estimated scalars', '0', 'Lost'], ['Estimated scalars', '1.5', 'Lost']]) {
    it(`preserves invalid ${field} raw token ${token} without clamping`, () => {
      const s = setup(); s.change('Kind', kind); if (kind === 'Lost') s.change('Extent', 'Estimated'); s.change(field, token);
      expect(s.field(field).value).toBe(token); s.editor.addAnnotation(); expect(s.api.addAnnotation).not.toHaveBeenCalled(); expect(s.editor.hasNavigationWork()).toBeTrue(); s.fixture.destroy();
    });
  }
  it('checkpoints an acknowledged CorrectionSequence snapshot, retaining exact valid numeric token', () => {
    const s = setup(); s.change('Kind', 'CorrectionSequence'); s.change('End', '2'); s.change('Hand label', 'β');
    s.change('Sequence group', 'group'); s.change('Sequence index', '02'); s.change('Order basis', 'Explicit'); s.change('Note', 'note');
    s.button('Add')!.click(); expect(s.api.addAnnotation.calls.mostRecent().args[1].sequenceIndex).toBe(2);
    s.annotation.next({ annotationId: 'ann-forms', anchoredRevisionId: 'rev-forms' }); s.fixture.detectChanges(); expect(s.field('Note').value).toBe('');
    expect(s.field('Sequence index').value).toBe('02'); expect(s.editor.hasNavigationWork()).toBeFalse(); s.fixture.destroy();
  });
  it('an older acknowledgement cannot checkpoint newer raw sequence/range/hand fields', () => {
    const s = setup(); s.change('Kind', 'CorrectionSequence'); s.change('End', '1'); s.change('Hand label', 'old');
    s.change('Sequence group', 'old'); s.change('Sequence index', '1'); s.change('Order basis', 'Explicit'); s.change('Note', 'old'); s.button('Add')!.click();
    const frozen = s.api.addAnnotation.calls.mostRecent().args[1];
    s.change('Start', '1'); s.change('End', '2'); s.change('Hand label', 'new'); s.change('Sequence group', 'new'); s.change('Sequence index', '02'); s.change('Order basis', 'Inferred'); s.change('Note', 'new');
    s.annotation.next({ annotationId: 'ann-forms', anchoredRevisionId: 'rev-forms' }); s.fixture.detectChanges();
    expect(frozen.range).toEqual({ start: 0, end: 1 }); expect(frozen.handLabel).toBe('old'); expect(frozen.sequenceId).toBe('old'); expect(frozen.sequenceIndex).toBe(1);
    for (const [field, value] of [['Start', '1'], ['End', '2'], ['Hand label', 'new'], ['Sequence group', 'new'], ['Sequence index', '02'], ['Note', 'new']]) expect(s.field(field).value).toBe(value);
    expect(s.editor.hasNavigationWork()).toBeTrue(); s.fixture.destroy();
  });
  it('a generic annotation acknowledgement preserves hidden alternative and expansion drafts absent from its payload', () => {
    const s = setup(); s.change('Kind', 'AlternativeReading'); s.change('Alternative', 'unsent alternative');
    s.change('Kind', 'Abbreviation'); s.change('Expansion', 'unsent expansion'); s.change('Kind', 'Unclear'); s.change('End', '1'); s.change('Note', 'sent note');
    s.button('Add')!.click(); const sent = s.api.addAnnotation.calls.mostRecent().args[1]; expect(sent.alternativeText).toBeNull(); expect(sent.expansionText).toBeUndefined();
    s.annotation.next({ annotationId: 'ann-forms', anchoredRevisionId: 'rev-forms' }); s.fixture.detectChanges();
    expect(s.editor.formAlternative()).toBe('unsent alternative'); expect(s.editor.formExpansion()).toBe('unsent expansion'); expect(s.editor.formDescription()).toBe('');
    expect(s.editor.hasNavigationWork()).toBeTrue(); s.fixture.destroy();
  });
  for (const newer of [false, true]) {
    it(`orientation acknowledgement ${newer ? 'preserves newer raw fields and guard' : 'normalizes only exact submitted snapshot'}`, () => {
      const s = setup(); s.change('Direction', 'rtl', '.orientation'); s.change('Script', '  Grek  ', '.orientation'); s.button('Apply orientation')!.click();
      if (newer) { s.change('Direction', 'ltr', '.orientation'); s.change('Script', ' Latn ', '.orientation'); }
      s.orientation.next({ lineId: 'ln-forms', direction: 'rtl', script: 'Grek' }); s.fixture.detectChanges();
      expect(s.field('Script', '.orientation').value).toBe(newer ? ' Latn ' : 'Grek'); expect(s.editor.hasNavigationWork()).toBe(newer); s.fixture.destroy();
    });
  }
  for (const sameText of [false, true]) {
    it(`preserves raw ranges and blocks reanchoring on actual revision change with ${sameText ? 'identical' : 'changed'} text`, () => {
      const s = setup(); s.change('Start', '01'); s.change('End', '2'); s.change('Note', 'old reading');
      s.setServer('rev-new', sameText ? 'αβγ' : 'δαβγ'); s.editor.refresh(); s.fixture.detectChanges();
      expect(s.field('Start').value).toBe('01'); expect(s.field('End').value).toBe('2'); expect(s.button('Add')!.disabled).toBeTrue();
      s.editor.addAnnotation(); expect(s.api.addAnnotation).not.toHaveBeenCalled(); expect(s.fixture.nativeElement.textContent).toContain('older or unknown saved reading');
      s.button('Discard unsubmitted form edits')!.click(); s.fixture.detectChanges(); expect(s.field('Start').value).toBe('0'); expect(s.field('End').value).toBe('0'); expect(s.field('Note').value).toBe('');
      expect(s.editor.hasNavigationWork()).toBeFalse(); s.fixture.destroy();
    });
  }
  it('does not invent an ancestor or unlock a form when the actual source revision is unknown', () => {
    const s = setup(); s.change('Note', 'old reading'); s.setServer(null); s.editor.refresh(); s.fixture.detectChanges();
    expect(s.button('Add')!.disabled).toBeTrue(); expect(s.button('Discard unsubmitted form edits')!.disabled).toBeTrue();
    s.editor.discardUnsubmittedForms(); expect(s.editor.formDescription()).toBe('old reading'); expect(s.editor.hasNavigationWork()).toBeTrue(); s.fixture.destroy();
  });
  it('local form discard preserves unsaved L1, undo and every journal byte', () => {
    const s = setup(); const input = s.fixture.nativeElement.querySelector('input.greek') as HTMLInputElement;
    input.value = 'αβγδ'; input.dispatchEvent(new Event('input')); s.fixture.detectChanges();
    s.change('Note', 'local note'); s.change('Start', '-'); s.change('Script', ' Latn ', '.orientation'); const before = Object.entries(localStorage);
    s.button('Discard unsubmitted form edits')!.click(); s.fixture.detectChanges();
    expect(input.value).toBe('αβγδ'); expect(s.button('Undo')!.disabled).toBeFalse(); expect(Object.entries(localStorage)).toEqual(before);
    expect(s.field('Note').value).toBe(''); expect(s.field('Start').value).toBe('0'); expect(s.editor.hasNavigationWork()).toBeTrue();
    expect(s.api.addAnnotation).not.toHaveBeenCalled(); expect(s.api.appendRevision).not.toHaveBeenCalled(); s.fixture.destroy();
  });
  for (const outcome of ['pending', 'unknown', 'partial', 'l1-pending', 'l1-unknown', 'orientation-pending', 'expansion-first-pending', 'expansion-link-pending', 'expansion-acknowledged', 'proposal-pending']) {
    it(`discard cannot clear fields or unlock ${outcome} mutation evidence`, () => {
      const s = setup(); s.change('Note', 'retained'); s.change('End', '1');
      if (outcome === 'l1-pending' || outcome === 'l1-unknown') { const input = s.fixture.nativeElement.querySelector('input.greek') as HTMLInputElement; input.value = 'changed'; input.dispatchEvent(new Event('input')); s.editor.save(); if (outcome === 'l1-unknown') s.revision.error({ status: 500 }); }
      else if (outcome === 'orientation-pending') { s.change('Script', 'Latn', '.orientation'); s.editor.applyOrientation(); }
      else if (outcome === 'proposal-pending') s.editor.proposalMutationPending.set(true);
      else {
        if (outcome === 'partial' || outcome.startsWith('expansion-')) { s.change('Kind', 'Abbreviation'); s.change('Expansion', 'EXP'); }
        s.editor.addAnnotation();
        if (outcome === 'unknown') s.annotation.error({ status: 500 });
        if (outcome === 'partial' || ['expansion-link-pending', 'expansion-acknowledged'].includes(outcome)) { s.revision.next({ revisionId: 'rev-partial', surfaceId: TEST_WORKSPACE_SURFACE_ID, layer: 'L2Editorial', merged: false }); if (outcome === 'partial') s.annotation.error({ status: 422 }); }
        if (outcome === 'expansion-acknowledged') { s.annotation.next({ annotationId: 'ann-ack', anchoredRevisionId: 'rev-forms' }); s.change('Note', 'newer unsent'); }
      }
      s.fixture.detectChanges(); const snapshot = s.editor.annotationSnapshot(), before = Object.entries(localStorage);
      expect(s.button('Discard unsubmitted form edits')!.disabled).toBeTrue(); s.editor.discardUnsubmittedForms();
      expect(s.editor.annotationSnapshot()).toEqual(snapshot); expect(Object.entries(localStorage)).toEqual(before); expect(s.editor.hasNavigationWork()).toBeTrue(); s.fixture.destroy();
    });
  }
  it('an owner boundary conceals and retains forms and refuses local discard', () => {
    const s = setup(); s.change('Note', 'original owner'); s.change('Script', ' Latn ', '.orientation'); const snapshot = s.editor.annotationSnapshot();
    s.access.setActive(false); s.fixture.detectChanges(); const node = s.fixture.nativeElement.querySelector('[data-workspace-line-editor]') as HTMLElement;
    expect(node.hidden).toBeTrue(); expect(node.inert).toBeTrue(); s.editor.discardUnsubmittedForms(); expect(s.editor.annotationSnapshot()).toEqual(snapshot); expect(s.editor.script()).toBe(' Latn ');
    expect(s.editor.hasNavigationWork()).toBeTrue(); s.access.setActive(true); s.fixture.detectChanges(); expect(s.field('Note').value).toBe('original owner'); s.fixture.destroy();
  });
  it('a changed source stays fenced even after returning to an old acknowledged form baseline', () => {
    const s = setup(); s.change('End', '1'); s.button('Add')!.click(); s.annotation.next({ annotationId: 'ann-first', anchoredRevisionId: 'rev-forms' }); s.fixture.detectChanges();
    expect(s.editor.hasNavigationWork()).toBeFalse(); s.change('Note', 'old reading draft'); s.setServer('rev-new'); s.editor.refresh(); s.fixture.detectChanges();
    s.change('Note', ''); expect(s.editor.hasNavigationWork()).toBeTrue(); expect(s.button('Add')!.disabled).toBeTrue();
    s.setServer('rev-forms'); s.editor.refresh(); s.fixture.detectChanges(); expect(s.button('Add')!.disabled).toBeTrue();
    s.button('Discard unsubmitted form edits')!.click(); s.fixture.detectChanges(); expect(s.field('End').value).toBe('0'); expect(s.editor.hasNavigationWork()).toBeFalse(); s.fixture.destroy();
  });
  it('a documented single-leg refusal permits explicit local form discard without replay', () => {
    const s = setup(); s.change('Note', 'refused'); s.change('End', '1'); s.button('Add')!.click(); s.annotation.error({ status: 422 }); s.fixture.detectChanges();
    const before = Object.entries(localStorage); expect(s.editor.manualWorkflow()).toBeNull(); expect(s.editor.hasNavigationWork()).toBeTrue();
    s.button('Discard unsubmitted form edits')!.click(); s.fixture.detectChanges(); expect(s.editor.hasNavigationWork()).toBeFalse(); expect(Object.entries(localStorage)).toEqual(before);
    expect(s.api.addAnnotation).toHaveBeenCalledTimes(1); s.fixture.destroy();
  });

  it('a Lost acknowledgement preserves newer extent/count/kind values instead of checkpointing them', () => {
    const s = setup(); s.change('Kind', 'Lost'); s.change('Extent', 'Estimated'); s.change('Estimated scalars', '3'); s.change('End', '1'); s.button('Add')!.click();
    const sent = s.api.addAnnotation.calls.mostRecent().args[1]; expect(sent.gapExtent).toBe('Estimated'); expect(sent.estimatedScalarCount).toBe(3);
    s.change('Estimated scalars', '04'); s.change('Extent', 'Known'); s.change('Kind', 'Unclear');
    s.annotation.next({ annotationId: 'ann-lost', anchoredRevisionId: 'rev-forms' }); s.fixture.detectChanges();
    expect(s.field('Kind').value).toBe('Unclear'); expect(s.editor.formGapExtent()).toBe('Known'); expect(s.editor.formEstimatedCountToken()).toBe('04'); expect(s.editor.hasNavigationWork()).toBeTrue(); s.fixture.destroy();
  });
  it('local discard never releases uncertainty recovered from the existing L1 journal', () => {
    seedOwnedDraft('ln-forms', 'αβγ', 'αβγ', { baseRevisionId: 'rev-forms', unconfirmedWrites: [{ version: 1, kind: 'line-editor-write', data: { submittedText: 'αβγ', acknowledged: false } }] });
    const s = setup(); s.change('Note', 'mounted-only'); const before = Object.entries(localStorage);
    expect(s.editor.unconfirmedWrite()).toBeTrue(); expect(s.button('Discard unsubmitted form edits')!.disabled).toBeTrue(); s.editor.discardUnsubmittedForms();
    expect(s.editor.unconfirmedWrite()).toBeTrue(); expect(s.field('Note').value).toBe('mounted-only'); expect(Object.entries(localStorage)).toEqual(before); expect(s.editor.hasNavigationWork()).toBeTrue(); s.fixture.destroy();
  });

  it('does not label newer raw fields unsaved when they exactly equal the acknowledged orientation', () => {
    const s = setup(); s.change('Script', ' Grek ', '.orientation'); s.button('Apply orientation')!.click(); s.change('Script', 'Grek', '.orientation');
    s.orientation.next({ lineId: 'ln-forms', direction: 'ltr', script: 'Grek' }); s.fixture.detectChanges();
    expect(s.field('Script', '.orientation').value).toBe('Grek'); expect(s.editor.hasNavigationWork()).toBeFalse(); expect(s.editor.orientationStatus()).toBe('orientation saved'); s.fixture.destroy();
  });

  it('remembers source ABA observed by manual-workflow resume even after the original acknowledgement releases its lock', () => {
    const s = setup(); s.change('End', '1'); s.change('Note', 'submitted'); s.button('Add')!.click(); s.change('Note', 'newer');
    s.setServer('rev-B'); s.editor.resumeLine(); s.setServer('rev-forms'); s.editor.resumeLine(); s.fixture.detectChanges();
    expect(s.editor.currentRevisionId()).toBe('rev-forms'); expect(s.editor.annotationSourceChanged()).toBeTrue();
    s.annotation.next({ annotationId: 'ann-known', anchoredRevisionId: 'rev-forms' }); s.change('Note', ''); s.fixture.detectChanges();
    expect(s.editor.manualWorkflow()).toBeNull(); expect(s.editor.hasNavigationWork()).toBeTrue(); expect(s.button('Add')!.disabled).toBeTrue();
    s.button('Discard unsubmitted form edits')!.click(); s.fixture.detectChanges(); expect(s.field('End').value).toBe('0'); expect(s.editor.hasNavigationWork()).toBeFalse(); s.fixture.destroy();
  });
  it('remembers source ABA through unconfirmed L1 resume without clearing its unknown write lock', () => {
    const s = setup(); s.change('End', '1'); s.change('Note', 'retained'); const input = s.fixture.nativeElement.querySelector('input.greek') as HTMLInputElement;
    input.value = 'changed text'; input.dispatchEvent(new Event('input')); s.editor.save(); s.revision.error({ status: 500 });
    s.setServer('rev-B'); s.editor.resumeLine(); s.setServer('rev-forms'); s.editor.resumeLine(); s.fixture.detectChanges();
    expect(s.editor.annotationSourceChanged()).toBeTrue(); expect(s.editor.unconfirmedWrite()).toBeTrue();
    const before = Object.entries(localStorage); s.editor.discardUnsubmittedForms(); expect(s.editor.unconfirmedWrite()).toBeTrue(); expect(s.editor.formDescription()).toBe('retained'); expect(Object.entries(localStorage)).toEqual(before); s.fixture.destroy();
  });

});
