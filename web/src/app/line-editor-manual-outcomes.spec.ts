import { WorkspaceDraftStore } from './workspace-draft-store';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { of, Subject } from 'rxjs';
import { ApiClient } from './api-client';
import { LineEditor } from './line-editor';
import { ProposalPanel } from './proposal-panel';
import { WorkspaceAccess, WorkspaceAccessState } from './workspace-access-types';
import { provideWorkspaceTestAccess, TEST_WORKSPACE_SURFACE_ID, TEST_WORKSPACE_PROJECT_ID, TEST_WORKSPACE_OWNER, readOwnedDraft } from './workspace-testing.fixture.spec';

class ManualTestAccess implements WorkspaceAccess {
  private value: WorkspaceAccessState = { status: 'active', generation: 0, reason: 'generated',
    principal: { mode: 'account', ...TEST_WORKSPACE_OWNER, role: 'Reviewer' } };
  private listeners = new Set<(state: WorkspaceAccessState) => void>();
  state() { return this.value; }
  isActive() { return this.value.status === 'active'; }
  owner() { return this.isActive() ? { ...TEST_WORKSPACE_OWNER } : null; }
  projectId() { return this.isActive() ? TEST_WORKSPACE_PROJECT_ID : null; }
  capture() {
    if (!this.isActive()) return null;
    const generation = this.value.generation;
    return { credential: 'generated-manual-credential', generation, projectId: TEST_WORKSPACE_PROJECT_ID,
      current: () => this.isActive() && this.value.generation === generation };
  }
  subscribe(listener: (state: WorkspaceAccessState) => void) { this.listeners.add(listener); listener(this.value); return () => { this.listeners.delete(listener); }; }
  retry() { this.setActive(true); }
  setActive(active: boolean) {
    this.value = { ...this.value, status: active ? 'active' : 'suspended', generation: this.value.generation + 1 };
    for (const listener of this.listeners) listener(this.value);
  }
}

/** Actual handlers and component composition; generated recording Subjects only. */
describe('Manual editor mutation outcomes and composed write admission', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());

  function setup(editorialText?: string, includeEditorialHistory = true) {
    const access = new ManualTestAccess();
    const annotation = new Subject<any>(), revision = new Subject<any>(), acceptance = new Subject<any>();
    const retraction = new Subject<unknown>();
    const payload = { line: 'ln-manual-outcome', diplomatic: 'ab',
      history: [{ id: 'rev-manual-base', text: 'ab', layer: 'L1Diplomatic', author: 'generated', at: '' }],
      revisions: includeEditorialHistory ? [{ id: 'rev-manual-base', text: 'ab', layer: 'L1Diplomatic', author: 'generated', at: '' },
        ...(editorialText === undefined ? [] : [{ id: 'rev-current-editorial', text: editorialText, layer: 'L2Editorial', author: 'generated', at: '' }])] : undefined };
    const api = {
      line: jasmine.createSpy('line').and.returnValue(of(payload)),
      annotations: jasmine.createSpy('annotations').and.returnValue(of([])), providers: () => of({ providers: [{ configRef: 'generated', settings: { modelId: 'double' } }] }),
      addAnnotation: jasmine.createSpy('addAnnotation').and.returnValue(annotation),
      appendRevision: jasmine.createSpy('appendRevision').and.returnValue(revision),
      retractAnnotation: jasmine.createSpy('retractAnnotation').and.returnValue(retraction),
      setLineOrientation: jasmine.createSpy('orientation').and.returnValue(of({})),
      recordReview: jasmine.createSpy('review').and.returnValue(of({})),
      acceptProposal: jasmine.createSpy('acceptProposal').and.returnValue(acceptance),
      propose: () => of({ id: 'proposal-generated', request: { targetRevisionId: 'rev-manual-base', range: { start: 0, end: 2 }, task: 'candidateReading' },
        proposedText: 'AB', status: 'proposed', providerId: 'double', modelId: 'double' }),
    };
    TestBed.configureTestingModule({ imports: [LineEditor], providers: [provideWorkspaceTestAccess({ access }), { provide: ApiClient, useValue: api }] });
    const create = () => {
      const fixture = TestBed.createComponent(LineEditor);
      fixture.componentRef.setInput('surfaceId', TEST_WORKSPACE_SURFACE_ID);
      fixture.componentRef.setInput('lineId', 'ln-manual-outcome'); fixture.componentRef.setInput('authorId', 'generated'); fixture.detectChanges();
      const editor = fixture.componentInstance as any;
      const offsets = fixture.nativeElement.querySelectorAll('.annotation-form input[inputmode=numeric]') as NodeListOf<HTMLInputElement>;
      offsets[0].value = '0'; offsets[0].dispatchEvent(new Event('input'));
      offsets[1].value = '1'; offsets[1].dispatchEvent(new Event('input'));
      editor.formDescription.set('frozen note');
      const edit = () => { editor.onEdit({ target: { value: 'new ab', selectionStart: 6 } }); fixture.detectChanges(); };
      return { fixture, editor, edit, proposal: fixture.debugElement.query(By.directive(ProposalPanel)).componentInstance as any };
    };
    return { ...create(), create, api, annotation, revision, acceptance, retraction, access, payload };
  }

  for (const status of [0, 500]) {
    it(`retains an unknown annotation after status${status} and refuses repeated dispatch`, () => {
      const s = setup(); s.editor.addAnnotation(); s.annotation.error({ status });
      s.editor.addAnnotation();
      expect(s.api.addAnnotation).toHaveBeenCalledTimes(1);
      expect(s.editor.hasNavigationWork()).toBeTrue();
      expect(s.editor.formDescription()).toBe('frozen note');
    });
  }
  for (const [label, result] of [
    ['null body', null],
    ['missing ID', { anchoredRevisionId: 'rev-manual-base' }],
    ['invalid ID', { annotationId: 'ann-invalid id', anchoredRevisionId: 'rev-manual-base' }],
    ['missing anchor', { annotationId: 'ann-known' }],
    ['different anchor', { annotationId: 'ann-known', anchoredRevisionId: 'rev-different' }],
  ] as const) {
    it(`keeps ordinary Add unknown after a 200 with ${label}`, () => {
      const s = setup();
      const form = s.editor.annotationSnapshot();
      s.editor.addAnnotation();
      const body = s.api.addAnnotation.calls.mostRecent().args[1];
      const reads = s.api.annotations.calls.count();
      s.annotation.next(result);
      const retained = jasmine.objectContaining({
        phase: 'unknown', operation: 'annotation-add', sourceRevisionId: 'rev-manual-base',
        request: body, knownResultId: null,
      });
      expect(s.editor.manualWorkflow()).toEqual(retained);
      expect(s.editor.annotationSnapshot()).toEqual(form);
      const draft = readOwnedDraft('ln-manual-outcome');
      expect(draft?.base).toEqual({ text: 'ab', revisionId: 'rev-manual-base' });
      const packet: unknown = draft?.unconfirmedWrites.find(row => row.kind === 'line-editor-manual-workflow')?.data;
      expect(packet).toEqual(retained);
      expect(s.editor.hasNavigationWork()).toBeTrue();
      s.editor.addAnnotation(); s.editor.discardUnsubmittedForms();
      expect(s.editor.annotationSnapshot()).toEqual(form);
      expect(s.api.addAnnotation).toHaveBeenCalledTimes(1);
      expect(s.api.annotations).toHaveBeenCalledTimes(reads);
    });
  }

  it('refuses orientation and retraction while an L1 write is unresolved', () => {
    const s = setup(); s.edit(); s.editor.save();
    s.editor.applyOrientation(); s.editor.retractAnnotation({ id: 'ann-existing' });
    expect(s.api.setLineOrientation).not.toHaveBeenCalled(); expect(s.api.retractAnnotation).not.toHaveBeenCalled();
  });
  for (const [label, response] of [
    ['null response', null],
    ['missing retraction ID', { annotationId: 'ann-target' }],
    ['malformed retraction ID', { retractionId: 'ar-not-hex', annotationId: 'ann-target' }],
    ['missing target', { retractionId: 'ar-0123456789ab' }],
    ['different target', { retractionId: 'ar-0123456789ab', annotationId: 'ann-other' }],
  ] as const) {
    it(`retains the original retraction as unknown after a 200 with ${label}`, () => {
      const s = setup();
      const target = { id: 'ann-target', kind: 'Unclear', anchoredRevisionId: 'rev-manual-base', range: { start: 0, end: 1 } };
      const reads = s.api.annotations.calls.count();
      s.editor.retractAnnotation(target);
      s.retraction.next(response);
      const expected = jasmine.objectContaining({
        phase: 'unknown', operation: 'annotation-retraction', sourceRevisionId: 'rev-manual-base',
        request: { annotationId: 'ann-target', reviewer: 'generated' }, knownResultId: null,
      });
      expect(s.editor.manualWorkflow()).toEqual(expected);
      const draft = readOwnedDraft('ln-manual-outcome');
      expect(draft?.base).toEqual({ text: 'ab', revisionId: 'rev-manual-base' });
      const packet: unknown = draft?.unconfirmedWrites.find(row => row.kind === 'line-editor-manual-workflow')?.data;
      expect(packet).toEqual(expected);
      expect(s.editor.hasNavigationWork()).toBeTrue();
      s.editor.retractAnnotation(target); s.editor.addAnnotation();
      expect(s.api.retractAnnotation).toHaveBeenCalledOnceWith('ann-target', 'generated');
      expect(s.api.addAnnotation).not.toHaveBeenCalled();
      expect(s.api.annotations).toHaveBeenCalledTimes(reads);
    });
  }

  it('does not submit L1 while a manual annotation is in flight', () => {
    const s = setup(); s.editor.addAnnotation(); s.edit(); s.editor.save();
    expect(s.api.appendRevision).not.toHaveBeenCalled();
    expect(s.editor.text()).toBe('new ab');
  });
  it('keeps a known L2 partial commit locked after link422 without creating another revision', () => {
    const s = setup(); s.editor.formKind.set('Abbreviation'); s.editor.formExpansion.set('EXP');
    s.editor.addAnnotation(); s.revision.next({ revisionId: 'rev-known-partial', surfaceId: TEST_WORKSPACE_SURFACE_ID, layer: 'L2Editorial', merged: false });
    expect(s.api.addAnnotation.calls.mostRecent().args[1].expansionRevisionId).toBe('rev-known-partial');
    s.annotation.error({ status: 422 }); s.editor.addAnnotation();
    expect(s.api.appendRevision).toHaveBeenCalledTimes(1);
    expect(s.editor.hasNavigationWork()).toBeTrue(); expect(s.editor.formExpansion()).toBe('EXP');
  });
  it('blocks L1 dispatch while child proposal acceptance is unresolved', () => {
    const s = setup(); s.proposal.propose(); s.fixture.detectChanges(); s.proposal.accept();
    expect(s.api.acceptProposal).toHaveBeenCalledTimes(1);
    s.editor.onEdit({ target: { value: 'new ab', selectionStart: 6 } }); s.editor.save(); expect(s.api.appendRevision).not.toHaveBeenCalled();
  });
  it('keeps the original pending proposal mounted across a forced line change and ABA', () => {
    const s = setup();
    s.editor.discardUnsubmittedForms();
    expect(s.editor.hasNavigationWork()).toBeFalse();
    s.proposal.propose();
    s.fixture.detectChanges();
    s.proposal.accept();
    const original = s.proposal.proposal();
    expect(s.api.acceptProposal).toHaveBeenCalledOnceWith('proposal-generated', original, 'workspace-editor');
    const reads = s.api.line.calls.count();
    for (const line of ['ln-forced', 'ln-manual-outcome']) {
      s.fixture.componentRef.setInput('lineId', line);
      s.fixture.detectChanges();
      const mounted = s.fixture.debugElement.query(By.directive(ProposalPanel));
      expect(mounted?.componentInstance).toBe(s.proposal);
      expect(s.fixture.nativeElement.querySelector('[data-workspace-line-editor]').hidden).toBeTrue();
    }
    s.acceptance.next({});
    s.proposal.accept();
    expect(s.api.acceptProposal).toHaveBeenCalledTimes(1);
    expect(s.api.line.calls.count()).toBe(reads);
    expect(s.editor.proposalMutationPending()).toBeTrue();
    expect(s.proposal.proposal()).toBe(original);
    s.fixture.destroy();
  });

  it('clears only the unsent proposal acceptance when its pending event revokes access', () => {
    const s = setup();
    s.editor.discardUnsubmittedForms();
    s.proposal.propose();
    expect(s.proposal.proposal()).toBeTruthy();
    const pending: boolean[] = [];
    s.proposal.mutationPending.subscribe((value: boolean) => {
      pending.push(value);
      if (value) s.access.setActive(false);
    });
    s.proposal.accept();
    expect(pending).toEqual([true, false]);
    expect(s.api.acceptProposal).not.toHaveBeenCalled();
    expect(s.editor.proposalMutationPending()).toBeFalse();
    expect(s.proposal.busy()).toBeFalse();
    expect(s.proposal.proposal()).toBeNull();
    expect(s.editor.hasNavigationWork()).toBeFalse();
    s.access.setActive(true);
    expect(s.proposal.proposal()).toBeNull();
    expect(s.api.acceptProposal).not.toHaveBeenCalled();
  });

  function showAdvisory(s: ReturnType<typeof setup>) {
    s.api.propose = () => of({
      id: 'proposal-advisory', request: { targetRevisionId: 'rev-manual-base', range: { start: 0, end: 2 }, task: 'translation' },
      proposedText: '  α\u0313😀  ', status: 'proposed', providerId: 'generated-provider', modelId: 'generated-model',
    });
    s.proposal.propose();
    s.fixture.detectChanges();
  }

  for (const boundary of ['pending notification', 'typed intent notification']) {
    it(`clears the definitely-unsent advisory on revocation during its ${boundary}`, () => {
      const s = setup();
      s.editor.discardUnsubmittedForms();
      showAdvisory(s);
      const original = s.proposal.proposal();
      const journal = Object.entries(localStorage);
      const phases: string[] = [];
      s.proposal.mutationPending.subscribe((pending: boolean) => {
        if (pending && boundary === 'pending notification') s.access.setActive(false);
      });
      s.proposal.advisorySaveEvidence.subscribe((evidence: { phase: string }) => {
        phases.push(evidence.phase);
        if (evidence.phase === 'pending' && boundary === 'typed intent notification') {
          expect(s.editor.mountedAdvisorySave()?.intent.body.alternativeText).toBe(original.proposedText);
          s.access.setActive(false);
          expect(s.editor.mountedAdvisorySave()?.phase).toBe('unknown');
        }
      });
      s.proposal.saveAdvisory(original);
      expect(phases).toEqual(boundary === 'typed intent notification' ? ['pending', 'unsent'] : []);
      expect(s.api.addAnnotation).not.toHaveBeenCalled();
      expect(s.editor.mountedAdvisorySave()).toBeNull();
      expect(s.editor.proposalMutationPending()).toBeFalse();
      expect(s.proposal.busy()).toBeFalse();
      expect(s.proposal.proposal()).toBeNull();
      expect(Object.entries(localStorage)).toEqual(journal);
      s.access.setActive(true);
      expect(s.api.addAnnotation).not.toHaveBeenCalled();
    });
  }

  it('retains the immutable exact advisory request before dispatch and records an acknowledgement across a journal fence', () => {
    const s = setup();
    showAdvisory(s);
    const records = Object.entries(localStorage);
    s.api.addAnnotation.and.callFake((lineId: string, body: unknown) => {
      const pending = s.editor.mountedAdvisorySave();
      expect(pending.phase).toBe('pending');
      expect(pending.intent.lineId).toBe(lineId);
      expect(pending.intent.body).toBe(body);
      return s.annotation;
    });
    s.proposal.saveAdvisory(s.proposal.proposal());
    const pending = s.editor.mountedAdvisorySave();
    s.editor.onAdvisorySaveEvidence({ phase: 'unsent', token: {} });
    expect(s.editor.mountedAdvisorySave()).toBe(pending);
    expect(pending.scope).toEqual({ ...TEST_WORKSPACE_OWNER, projectId: TEST_WORKSPACE_PROJECT_ID,
      surfaceId: TEST_WORKSPACE_SURFACE_ID, lineId: 'ln-manual-outcome', layer: 'L1Diplomatic' });
    expect(pending.intent.proposalId).toBe('proposal-advisory');
    expect(pending.intent.body).toEqual({
      kind: 'Translation', anchoredRevisionId: 'rev-manual-base', range: { start: 0, end: 2 },
      alternativeText: '  α\u0313😀  ', description: 'Translation · generated-provider/generated-model',
    });
    expect(Object.isFrozen(pending.intent.body)).toBeTrue();
    expect(Object.isFrozen(pending.intent.body.range)).toBeTrue();
    expect(JSON.stringify(pending)).not.toContain('generated-manual-credential');
    s.proposal.proposal().proposedText = 'changed after dispatch';
    window.dispatchEvent(new StorageEvent('storage', { key: null, storageArea: localStorage }));
    s.annotation.next({ annotationId: 'ann-advisory' });
    s.editor.onAdvisorySaveEvidence({ phase: 'unsent', token: pending.intent.token });
    expect(s.editor.recoveryAdjudicationRequired()).toBeTrue();
    expect(s.editor.proposalMutationPending()).toBeFalse();
    expect(s.editor.mountedAdvisorySave()).toEqual({ ...pending, phase: 'acknowledged', annotationId: 'ann-advisory' });
    expect(s.editor.mountedAdvisorySave().intent.body.alternativeText).toBe('  α\u0313😀  ');
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('[data-unconfirmed-advisory]')).toBeNull();
    expect(Object.entries(localStorage)).toEqual(records);
    s.fixture.destroy();
  });

  it('creates no mounted advisory evidence or request when journal preflight refuses', () => {
    const s = setup();
    showAdvisory(s);
    s.editor.writeDraft(s.editor.text());
    const [key, raw] = Object.entries(localStorage).find(([name]) => name.startsWith('leviathan:workspace-draft:'))!;
    localStorage.setItem(key, raw + ' ');
    const records = Object.entries(localStorage);
    s.proposal.saveAdvisory(s.proposal.proposal());
    expect(s.editor.mountedAdvisorySave()).toBeNull();
    expect(s.editor.proposalMutationPending()).toBeFalse();
    expect(s.api.addAnnotation).not.toHaveBeenCalled();
    expect(s.editor.recoveryAdjudicationRequired()).toBeTrue();
    expect(Object.entries(localStorage)).toEqual(records);
    s.fixture.destroy();
  });

  it('retains an unknown advisory intent under its original scope after interruption and forced navigation', () => {
    const s = setup();
    showAdvisory(s);
    s.proposal.saveAdvisory(s.proposal.proposal());
    const pending = s.editor.mountedAdvisorySave();
    s.proposal.proposal().proposedText = 'later proposal text';
    const records = Object.entries(localStorage);
    const reads = s.api.line.calls.count();
    s.annotation.error({ status: 500 });
    expect(s.editor.mountedAdvisorySave()).toEqual({ ...pending, phase: 'unknown' });
    s.fixture.detectChanges();
    const evidence = s.fixture.nativeElement.querySelector('[data-unconfirmed-advisory]') as HTMLDetailsElement;
    evidence.open = true;
    expect(evidence.querySelector('[data-submitted-advisory]')?.textContent).toBe('  α\u0313😀  ');
    expect(evidence.textContent).toContain('rev-manual-base');
    expect(evidence.textContent).not.toContain('later proposal text');
    expect(s.api.line.calls.count()).toBe(reads);
    const owner = spyOn(s.access, 'owner').and.returnValue({ ...TEST_WORKSPACE_OWNER, accountId: 'other-account' });
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('[data-unconfirmed-advisory]')).toBeNull();
    owner.and.callThrough();
    s.access.setActive(false);
    s.fixture.componentRef.setInput('lineId', 'ln-forced-advisory');
    s.fixture.detectChanges();
    s.access.setActive(true);
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('[data-workspace-line-editor]').hidden).toBeTrue();
    expect(s.editor.mountedAdvisorySave()).toEqual({ ...pending, phase: 'unknown' });
    expect(s.fixture.nativeElement.querySelector('[data-unconfirmed-advisory]')).toBeNull();
    s.proposal.saveAdvisory(s.proposal.proposal());
    expect(s.api.addAnnotation).toHaveBeenCalledTimes(1);
    expect(Object.entries(localStorage)).toEqual(records);
    s.fixture.destroy();
  });

  it('blocks proposal acceptance while a parent L1 write is unresolved', () => {
    const s = setup(); s.proposal.propose(); s.fixture.detectChanges(); s.edit(); s.editor.save();
    s.proposal.accept(); expect(s.api.acceptProposal).not.toHaveBeenCalled();
  });
  it('retains the original mounted payload when inputs change during a manual request', () => {
    const s = setup(); s.editor.addAnnotation();
    s.fixture.componentRef.setInput('lineId', 'ln-different'); s.fixture.detectChanges();
    expect(s.editor.hasNavigationWork()).toBeTrue(); expect(s.editor.payload()?.line).toBe('ln-manual-outcome');
    expect(s.api.line).toHaveBeenCalledTimes(1);
  });
  it('keeps a recovered unknown workflow blocked instead of repeating the annotation', () => {
    const s = setup(); s.editor.addAnnotation(); s.annotation.error({ status: 500 }); s.fixture.destroy();
    const again = s.create(); again.editor.addAnnotation();
    expect(s.api.addAnnotation).toHaveBeenCalledTimes(1); expect(again.editor.hasNavigationWork()).toBeTrue();
    expect(readOwnedDraft('ln-manual-outcome')?.unconfirmedWrites.length).toBeGreaterThan(0);
    const reads = s.api.line.calls.count();
    again.fixture.componentRef.setInput('lineId', 'ln-different'); again.fixture.detectChanges();
    expect(again.editor.hasNavigationWork()).toBeTrue(); expect(again.editor.payload()?.line).toBe('ln-manual-outcome');
    expect(s.api.line.calls.count()).toBe(reads);
  });
  it('releases an ordinary acknowledged single annotation without changing L1 text', () => {
    const s = setup(); s.editor.addAnnotation(); s.annotation.next({ annotationId: 'ann-known', anchoredRevisionId: 'rev-manual-base' });
    expect(s.editor.hasNavigationWork()).toBeFalse(); expect(s.editor.text()).toBe('ab');
    expect(s.editor.formDescription()).toBe(''); expect(s.api.addAnnotation).toHaveBeenCalledTimes(1);
  });
  for (const timing of ['before preparation', 'after the pending append', 'stable journal'] as const) {
    it(`checks the review correction witness with ${timing}`, () => {
      const s = setup();
      const ack = new Subject<unknown>();
      s.api.recordReview.and.returnValue(ack);
      const input = s.fixture.nativeElement.querySelector('input.greek') as HTMLInputElement;
      const submitted = 'review α\u0313😀';
      input.value = submitted;
      input.dispatchEvent(new Event('input', { bubbles: true }));
      const key = Array.from({ length: localStorage.length }, (_, index) => localStorage.key(index)!)
        .find(candidate => candidate.startsWith('leviathan:workspace-draft:'))!;
      const raw = localStorage.getItem(key)!;
      const change = () => localStorage.setItem(key, raw + ' ');
      const before = localStorage.length;
      if (timing === 'before preparation') change();
      if (timing === 'after the pending append') {
        const store: WorkspaceDraftStore = s.editor.draftStore;
        const save = store.saveWithWitness.bind(store);
        spyOn(store, 'saveWithWitness').and.callFake((...args) => {
          const result = save(...args);
          change();
          return result;
        });
      }
      s.editor.recordReview('correct');
      expect(s.editor.text()).toBe(submitted);
      expect(s.editor.unconfirmedWrite()).toBeFalse();
      expect(localStorage.length).toBe(before + (timing === 'before preparation' ? 0 : 1));
      if (timing === 'stable journal') {
        expect(s.api.recordReview).toHaveBeenCalledOnceWith('ln-manual-outcome', {
          reviewer: 'generated', outcome: 'correct', correctionText: submitted, revisionId: 'rev-manual-base',
        });
        expect(s.editor.savingRevision()).toBeTrue();
        expect(s.editor.recoveryAdjudicationRequired()).toBeFalse();
      } else {
        expect(s.api.recordReview).not.toHaveBeenCalled();
        expect(s.editor.savingRevision()).toBeFalse();
        expect(s.editor.recoveryAdjudicationRequired()).toBeTrue();
        expect(localStorage.getItem(key)).toBe(raw + ' ');
      }
    });
  }

  for (const timing of ['before the acknowledgement', 'after the link preparation append'] as const) {
    it(`keeps the acknowledged L2 revision and skips the annotation link on a raw change ${timing}`, () => {
      const s = setup();
      s.editor.formKind.set('Abbreviation'); s.editor.formExpansion.set('EXP');
      s.editor.addAnnotation();
      const key = Array.from({ length: localStorage.length }, (_, index) => localStorage.key(index)!)
        .find(candidate => candidate.startsWith('leviathan:workspace-draft:'))!;
      const raw = localStorage.getItem(key)!;
      const change = () => localStorage.setItem(key, raw + ' ');
      if (timing === 'before the acknowledgement') change();
      else {
        const store: WorkspaceDraftStore = s.editor.draftStore;
        const save = store.saveWithWitness.bind(store);
        spyOn(store, 'saveWithWitness').and.callFake((...args) => {
          const saved = save(...args);
          if (s.editor.manualWorkflow()?.phase === 'link-pending') change();
          return saved;
        });
      }
      s.revision.next({ revisionId: 'rev-acknowledged-l2', surfaceId: TEST_WORKSPACE_SURFACE_ID, layer: 'L2Editorial', merged: false });
      expect(localStorage.getItem(key)).toBe(raw + ' ');
      expect(s.api.appendRevision).toHaveBeenCalledTimes(1);
      expect(s.api.addAnnotation).not.toHaveBeenCalled();
      expect(s.editor.recoveryAdjudicationRequired()).toBeTrue();
      expect(s.editor.manualWorkflow()).toEqual(jasmine.objectContaining({
        phase: 'partial', knownRevisionId: 'rev-acknowledged-l2', linkAttempted: false, linkAcknowledged: false,
        followup: jasmine.objectContaining({ expansionRevisionId: 'rev-acknowledged-l2', expansionText: 'EXP' }),
      }));
      expect(s.editor.formExpansion()).toBe('EXP');
      expect(s.editor.hasNavigationWork()).toBeTrue();
    });
  }

  it('persists the exact partial workflow and known L2 ID without treating L1 as L2 ancestry', () => {
    const s = setup(); s.editor.formKind.set('Abbreviation'); s.editor.formExpansion.set('EXP');
    s.editor.addAnnotation();
    const beforeAck = readOwnedDraft('ln-manual-outcome')!.unconfirmedWrites[0].data as any;
    expect(beforeAck.followup.expansionRevisionId).toBeNull(); expect(beforeAck.followup.expansionText).toBe('EXP');
    expect(beforeAck.followup.description).toBe('frozen note');
    s.revision.next({ revisionId: 'rev-known-partial', surfaceId: TEST_WORKSPACE_SURFACE_ID, layer: 'L2Editorial', merged: false });
    s.editor.formExpansion.set('NEWER'); s.annotation.error({ status: 422 });
    const snapshot = readOwnedDraft('ln-manual-outcome')!;
    expect(snapshot.base).toEqual({ text: 'ab', revisionId: 'rev-manual-base' });
    const packet = snapshot.unconfirmedWrites.find(record => record.kind === 'line-editor-manual-workflow')!.data as any;
    expect(packet.targetLayer).toBe('L2Editorial'); expect(packet.phase).toBe('partial');
    expect(packet.knownRevisionId).toBe('rev-known-partial');
    expect(packet.linkAttempted).toBeTrue(); expect(packet.linkAcknowledged).toBeFalse(); expect(packet.editorialBase).toEqual({ state: 'known-empty' });
    expect(packet.request).toEqual({ text: 'EXPb', authorId: 'generated', parentRevisionId: null, merge: true });
    expect(packet.followup.expansionText).toBe('EXP'); expect(s.editor.formExpansion()).toBe('NEWER');
  });
  it('persists an interrupted packet only under its original scope and never serializes credentials', () => {
    const s = setup(); s.editor.addAnnotation(); s.access.setActive(false);
    s.fixture.componentRef.setInput('lineId', 'ln-different'); s.fixture.detectChanges();
    s.annotation.next({ annotationId: 'ann-late' }); s.fixture.destroy();
    const original = readOwnedDraft('ln-manual-outcome')!;
    expect(original.unconfirmedWrites.length).toBe(1); expect(original.scope.lineId).toBe('ln-manual-outcome');
    expect(readOwnedDraft('ln-different')).toBeNull();
    const raw = JSON.stringify(original); expect(raw).not.toContain('generated-manual-credential');
    expect((original.unconfirmedWrites[0].data as any).request.description).toBe('frozen note');
  });
  it('retains a mounted unknown operation and warns when persistence fails instead of claiming recovery', () => {
    const s = setup(); const previous = readOwnedDraft('ln-manual-outcome')!;
    spyOn(Storage.prototype, 'setItem').and.throwError('generated storage failure');
    s.editor.addAnnotation(); s.annotation.error({ status: 500 }); s.editor.addAnnotation();
    expect(s.api.addAnnotation).toHaveBeenCalledTimes(1); expect(s.editor.hasNavigationWork()).toBeTrue();
    expect(s.editor.draftPersistenceStatus()).toContain('retained only in this editor');
    expect(readOwnedDraft('ln-manual-outcome')).toEqual(previous);
  });

  for (const operation of ['alternative', 'expansion'] as const) {
    for (const [label, patch] of [
      ['wrong layer', { layer: 'L1Diplomatic' }],
      ['wrong surface', { surfaceId: 'surf-wrong' }],
      ['unexpected merge', { merged: true }],
      ['invalid ID', { revisionId: 'rev-wrong id' }],
    ] as const) {
      it(`keeps the first ${operation} write unknown after a 200 with ${label}`, () => {
        const s = setup();
        if (operation === 'alternative') {
          s.editor.acceptAlternative({ id: 'ann-existing', kind: 'AlternativeReading',
            anchoredRevisionId: 'rev-manual-base', range: { start: 0, end: 1 }, alternativeText: 'EXP' });
        } else {
          s.editor.formKind.set('Abbreviation');
          s.editor.formExpansion.set('EXP');
          s.editor.addAnnotation();
        }
        const response = { revisionId: 'rev-returned', layer: 'L2Editorial',
          surfaceId: TEST_WORKSPACE_SURFACE_ID, merged: false };
        Object.assign(response, patch);
        // Even metadata that names the returned ID cannot supply the missing acknowledgement.
        s.api.line.and.returnValue(of({ ...s.payload, revisions: [...s.payload.revisions!,
          { id: response.revisionId, text: 'EXPb', layer: 'L2Editorial', author: 'generated', at: '' }] }));
        const reads = s.api.line.calls.count();
        s.revision.next(response);
        const expected = jasmine.objectContaining({
          phase: 'unknown', knownRevisionId: null, knownResultId: null,
          linkAttempted: false, linkAcknowledged: false,
          sourceRevisionId: 'rev-manual-base',
          request: { text: 'EXPb', authorId: 'generated', parentRevisionId: null, merge: true },
        });
        expect(s.editor.manualWorkflow()).toEqual(expected);
        const draft = readOwnedDraft('ln-manual-outcome');
        expect(draft?.base).toEqual({ text: 'ab', revisionId: 'rev-manual-base' });
        const packet: unknown = draft?.unconfirmedWrites.find(row => row.kind === 'line-editor-manual-workflow')?.data;
        expect(packet).toEqual(expected);
        expect(s.editor.hasNavigationWork()).toBeTrue();
        if (operation === 'expansion') expect(s.editor.formExpansion()).toBe('EXP');
        expect(s.editor.formDescription()).toBe('frozen note');
        s.editor.addAnnotation(); s.editor.reloadAfterConflict();
        expect(s.api.appendRevision).toHaveBeenCalledTimes(1);
        expect(s.api.addAnnotation).not.toHaveBeenCalled();
        expect(s.api.line).toHaveBeenCalledTimes(reads);
      });
    }
  }

  for (const [label, outcome, response] of [
    ['null decision', 'accept', null],
    ['wrong outcome', 'dispute', { reviewId: 'rv-0123456789ab', outcome: 'Accept', revisionId: 'rev-manual-base', correctedRevisionId: null }],
    ['wrong reviewed revision', 'accept', { reviewId: 'rv-0123456789ab', outcome: 'Accept', revisionId: 'rev-other', correctedRevisionId: null }],
    ['unexpected correction on a decision', 'accept', { reviewId: 'rv-0123456789ab', outcome: 'Accept', revisionId: 'rev-manual-base', correctedRevisionId: 'rev-other' }],
    ['missing correction ID', 'correct', { reviewId: 'rv-0123456789ab', outcome: 'Correct', revisionId: 'rev-manual-base', correctedRevisionId: null }],
    ['reused correction ID', 'correct', { reviewId: 'rv-0123456789ab', outcome: 'Correct', revisionId: 'rev-manual-base', correctedRevisionId: 'rev-manual-base' }],
    ['invalid review ID', 'correct', { reviewId: 'rv-bad id', outcome: 'Correct', revisionId: 'rev-manual-base', correctedRevisionId: 'rev-new' }],
  ] as const) {
    it(`preserves review work as unknown after ${label}`, () => {
      const s = setup();
      const reply = new Subject<unknown>();
      s.api.recordReview.and.returnValue(reply);
      const text = outcome === 'correct' ? 'αβ corrected' : 'ab';
      if (outcome === 'correct') {
        s.editor.onEdit({ target: { value: text, selectionStart: text.length } });
      }
      s.editor.recordReview(outcome);
      const request = { reviewer: 'generated', outcome, correctionText: outcome === 'correct' ? text : null,
        revisionId: 'rev-manual-base' };
      expect(s.api.recordReview).toHaveBeenCalledOnceWith('ln-manual-outcome', request);
      const expectedKind = outcome === 'correct' ? 'line-editor-write' : 'line-editor-manual-workflow';
      const reads = s.api.line.calls.count();
      reply.next(response);
      const draft = readOwnedDraft('ln-manual-outcome');
      expect(draft?.base).toEqual({ text: 'ab', revisionId: 'rev-manual-base' });
      const packet: unknown = draft?.unconfirmedWrites.find(row => row.kind === expectedKind)?.data;
      if (outcome === 'correct') {
        expect(s.editor.unconfirmedWrite()).toBeTrue();
        expect(packet).toEqual({ submitted: text, parentRevisionId: 'rev-manual-base', acknowledged: false });
      } else {
        expect(s.editor.manualWorkflow()?.phase).toBe('unknown');
        expect(packet).toEqual(jasmine.objectContaining({ phase: 'unknown', request, knownResultId: null }));
      }
      expect(s.editor.text()).toBe(text);
      expect(s.editor.hasNavigationWork()).toBeTrue();
      s.editor.recordReview(outcome);
      expect(s.api.recordReview).toHaveBeenCalledTimes(1);
      expect(s.api.line).toHaveBeenCalledTimes(reads);
    });
  }

  const l1Acknowledgement = { revisionId: 'rev-saved', surfaceId: TEST_WORKSPACE_SURFACE_ID,
    layer: 'L1Diplomatic', merged: false };
  for (const [label, result] of [
    ['null response', null],
    ['wrong layer', { ...l1Acknowledgement, layer: 'L2Editorial' }],
    ['wrong surface', { ...l1Acknowledgement, surfaceId: 'surf-other' }],
    ['invalid revision ID', { ...l1Acknowledgement, revisionId: 'rev-invalid id' }],
    ['reused parent', { ...l1Acknowledgement, revisionId: 'rev-manual-base' }],
    ['nonboolean merge', { ...l1Acknowledgement, merged: 'false' }],
  ] as const) {
    it(`retains L1 save as unknown after a 200 with ${label}`, () => {
      const s = setup();
      const submitted = 'first αβ';
      const newer = 'first αβ plus';
      s.editor.onEdit({ target: { value: submitted, selectionStart: submitted.length } });
      s.editor.save();
      s.editor.onEdit({ target: { value: newer, selectionStart: newer.length } });
      const reads = s.api.line.calls.count();
      s.revision.next(result);
      const snapshot = readOwnedDraft('ln-manual-outcome');
      expect(snapshot?.base).toEqual({ text: 'ab', revisionId: 'rev-manual-base' });
      const packet: unknown = snapshot?.unconfirmedWrites.find(row => row.kind === 'line-editor-write')?.data;
      expect(packet).toEqual({ submitted, parentRevisionId: 'rev-manual-base', acknowledged: false });
      expect(s.editor.unconfirmedWrite()).toBeTrue();
      expect(s.editor.text()).toBe(newer);
      expect(s.editor.hasNavigationWork()).toBeTrue();
      s.editor.save();
      expect(s.api.appendRevision).toHaveBeenCalledOnceWith('ln-manual-outcome', 'L1Diplomatic', submitted,
        'generated', 'rev-manual-base', true);
      expect(s.api.line).toHaveBeenCalledTimes(reads);
    });
  }

  for (const merged of [false, true]) {
    it(`uses only the compatible merge acknowledgement for an expected-empty L1 save (${merged})`, () => {
      const s = setup();
      s.editor.discardUnsubmittedForms();
      s.api.line.and.returnValue(of({ ...s.payload, diplomatic: null, currentDiplomaticRevisionId: null,
        history: [], revisions: [] }));
      s.editor.refresh();
      s.editor.onEdit({ target: { value: 'first', selectionStart: 5 } });
      s.editor.save();
      expect(s.api.appendRevision).toHaveBeenCalledOnceWith('ln-manual-outcome', 'L1Diplomatic', 'first',
        'generated', undefined, true);
      const reads = s.api.line.calls.count();
      s.api.line.and.returnValue(of({ ...s.payload, diplomatic: 'first', currentDiplomaticRevisionId: 'rev-saved',
        history: [{ id: 'rev-saved', text: 'first', author: 'generated', at: '' }] }));
      s.revision.next({ ...l1Acknowledgement, merged });
      expect(s.api.line).toHaveBeenCalledTimes(reads + (merged ? 0 : 1));
      expect(s.editor.unconfirmedWrite()).toBe(merged);
      expect(s.editor.text()).toBe('first');
      expect(readOwnedDraft('ln-manual-outcome')?.base.revisionId).toBe(merged ? null : 'rev-saved');
    });
  }

  it('releases a documented single-leg422 request lock while preserving form navigation work', () => {
    const s = setup(); s.editor.addAnnotation(); s.annotation.error({ status: 422 });
    expect(s.editor.manualWorkflow()).toBeNull(); expect(s.editor.hasNavigationWork()).toBeTrue(); expect(s.editor.formDescription()).toBe('frozen note');
    expect(readOwnedDraft('ln-manual-outcome')?.unconfirmedWrites).toEqual([]);
  });
  it('keeps an acknowledged editorial result locked until its fresh layer state is observed', () => {
    const s = setup(); s.editor.formKind.set('Abbreviation'); s.editor.formExpansion.set('EXP'); s.editor.addAnnotation();
    s.revision.next({ revisionId: 'rev-acknowledged-l2', surfaceId: TEST_WORKSPACE_SURFACE_ID, layer: 'L2Editorial', merged: false }); s.annotation.next({ annotationId: 'ann-linked', anchoredRevisionId: 'rev-manual-base' });
    expect(s.editor.hasNavigationWork()).toBeTrue();
    expect(s.api.appendRevision).toHaveBeenCalledTimes(1);
    s.api.line.and.returnValue(of({ ...s.payload, revisions: [...(s.payload.revisions ?? []),
      { id: 'rev-acknowledged-l2', text: 'EXPb', layer: 'L2Editorial', author: 'generated', at: '' }] }));
    s.access.setActive(false); s.access.setActive(true);
    expect(s.editor.hasNavigationWork()).toBeFalse(); expect(s.editor.text()).toBe('ab');
    expect(s.api.appendRevision).toHaveBeenCalledTimes(1); expect(s.api.addAnnotation).toHaveBeenCalledTimes(1);
  });

  for (const [label, response] of [
    ['null response', null],
    ['missing ID', { anchoredRevisionId: 'rev-manual-base' }],
    ['invalid ID', { annotationId: 'ann-bad id', anchoredRevisionId: 'rev-manual-base' }],
    ['missing anchor', { annotationId: 'ann-linked' }],
    ['different anchor', { annotationId: 'ann-linked', anchoredRevisionId: 'rev-other' }],
  ] as const) {
    it(`preserves a partial expansion when the link returns ${label}`, () => {
      const s = setup();
      s.editor.formKind.set('Abbreviation');
      s.editor.formExpansion.set('EXP');
      s.editor.addAnnotation();
      s.revision.next({ revisionId: 'rev-known-partial', surfaceId: TEST_WORKSPACE_SURFACE_ID, layer: 'L2Editorial', merged: false });
      // A fresh L2 read could already see the acknowledged first leg.
      s.api.line.and.returnValue(of({ ...s.payload, revisions: [...s.payload.revisions!,
        { id: 'rev-known-partial', text: 'EXPb', layer: 'L2Editorial', author: 'generated', at: '' }] }));
      const reads = s.api.line.calls.count();
      const request = s.api.addAnnotation.calls.mostRecent().args[1];
      s.annotation.next(response);
      const expected = jasmine.objectContaining({
        phase: 'partial', knownRevisionId: 'rev-known-partial', knownResultId: null,
        linkAttempted: true, linkAcknowledged: false, followup: request,
      });
      expect(s.editor.manualWorkflow()).toEqual(expected);
      const draft = readOwnedDraft('ln-manual-outcome');
      expect(draft?.base).toEqual({ text: 'ab', revisionId: 'rev-manual-base' });
      const packet: unknown = draft?.unconfirmedWrites.find(row => row.kind === 'line-editor-manual-workflow')?.data;
      expect(packet).toEqual(expected);
      expect(s.editor.formExpansion()).toBe('EXP');
      expect(s.editor.formDescription()).toBe('frozen note');
      expect(s.editor.hasNavigationWork()).toBeTrue();
      s.editor.addAnnotation(); s.editor.reloadAfterConflict();
      expect(s.api.appendRevision).toHaveBeenCalledTimes(1);
      expect(s.api.addAnnotation).toHaveBeenCalledTimes(1);
      expect(s.api.line).toHaveBeenCalledTimes(reads);
    });
  }

  it('never lets a duplicate older acknowledgement clear a newer operation form or lock', () => {
    const s = setup(); s.editor.addAnnotation(); s.annotation.next({ annotationId: 'ann-first', anchoredRevisionId: 'rev-manual-base' });
    const second = new Subject<any>(); s.api.addAnnotation.and.returnValue(second);
    s.editor.formDescription.set('second frozen note'); s.editor.addAnnotation();
    s.editor.formDescription.set('newer than second');
    s.annotation.next({ annotationId: 'ann-duplicate-old', anchoredRevisionId: 'rev-manual-base' });
    expect(s.editor.formDescription()).toBe('newer than second'); expect(s.editor.hasNavigationWork()).toBeTrue();
    const packet = readOwnedDraft('ln-manual-outcome')!.unconfirmedWrites[0].data as any;
    expect(packet.request.description).toBe('second frozen note'); expect(s.api.addAnnotation).toHaveBeenCalledTimes(2);
  });
  it('retains both acknowledged IDs after an editorial metadata refresh fails without replay', () => {
    const s = setup(); const fresh = new Subject<any>();
    s.editor.formKind.set('Abbreviation'); s.editor.formExpansion.set('EXP'); s.editor.addAnnotation();
    s.revision.next({ revisionId: 'rev-acknowledged-l2', surfaceId: TEST_WORKSPACE_SURFACE_ID, layer: 'L2Editorial', merged: false }); s.api.line.and.returnValue(fresh);
    s.annotation.next({ annotationId: 'ann-acknowledged-link', anchoredRevisionId: 'rev-manual-base' }); fresh.error({ status: 500 });
    s.editor.addAnnotation(); s.editor.reloadAfterConflict();
    expect(s.editor.hasNavigationWork()).toBeTrue(); expect(s.api.appendRevision).toHaveBeenCalledTimes(1);
    expect(s.api.addAnnotation).toHaveBeenCalledTimes(1); expect(s.api.line).toHaveBeenCalledTimes(2);
    const packet = readOwnedDraft('ln-manual-outcome')!.unconfirmedWrites[0].data as any;
    expect(packet.phase).toBe('acknowledged'); expect(packet.knownRevisionId).toBe('rev-acknowledged-l2');
    expect(packet.knownResultId).toBe('ann-acknowledged-link');
    expect(packet.linkAttempted).toBeTrue(); expect(packet.linkAcknowledged).toBeTrue();
  });
  it('refuses an editorial refresh for a different line even when a matching ID is present', () => {
    const s = setup(); s.editor.formKind.set('Abbreviation'); s.editor.formExpansion.set('EXP'); s.editor.addAnnotation();
    s.revision.next({ revisionId: 'rev-acknowledged-l2', surfaceId: TEST_WORKSPACE_SURFACE_ID, layer: 'L2Editorial', merged: false });
    s.api.line.and.returnValue(of({ ...s.payload, line: 'ln-wrong', revisions: [{ id: 'rev-acknowledged-l2', text: 'WRONG', layer: 'L2Editorial' }] }));
    s.annotation.next({ annotationId: 'ann-acknowledged-link', anchoredRevisionId: 'rev-manual-base' });
    expect(s.editor.hasNavigationWork()).toBeTrue(); expect(s.editor.payload().line).toBe('ln-manual-outcome');
    expect(s.editor.text()).toBe('ab');
  });

  it('keeps the link unsent when access changes during its final preparation', () => {
    const s = setup();
    const originalSet = Storage.prototype.setItem;
    let interrupted = false;
    spyOn(Storage.prototype, 'setItem').and.callFake(function(this: Storage, key, value) {
      if (!interrupted && value.includes('"knownRevisionId":"rev-before-link"') && value.includes('"linkAttempted":true')) {
        interrupted = true;
        s.access.setActive(false);
      }
      if (interrupted) throw new DOMException('Generated storage outage', 'QuotaExceededError');
      originalSet.call(this, key, value);
    });
    s.editor.formKind.set('Abbreviation'); s.editor.formExpansion.set('EXP'); s.editor.addAnnotation();
    s.revision.next({ revisionId: 'rev-before-link', surfaceId: TEST_WORKSPACE_SURFACE_ID, layer: 'L2Editorial', merged: false });
    expect(interrupted).toBeTrue();
    expect(s.api.addAnnotation).not.toHaveBeenCalled();
    expect(s.editor.manualWorkflow()).toEqual(jasmine.objectContaining({ phase: 'partial',
      knownRevisionId: 'rev-before-link', linkAttempted: false, linkAcknowledged: false }));
    const stored = readOwnedDraft('ln-manual-outcome')!.unconfirmedWrites[0].data as Record<string, unknown>;
    expect(stored['knownRevisionId']).toBe('rev-before-link');
    expect(stored['linkAttempted']).toBeFalse();
    expect(s.editor.formExpansion()).toBe('EXP');
    expect(s.editor.hasNavigationWork()).toBeTrue();
  });

  for (const operation of ['annotation-add', 'annotation-retraction']) {
    it(`keeps ${operation} unsent when its preparation loses access and storage`, () => {
      const s = setup();
      const originalSet = Storage.prototype.setItem;
      const storageBefore = Object.entries(localStorage);
      let interrupted = false;
      spyOn(Storage.prototype, 'setItem').and.callFake(function(this: Storage, key, value) {
        if (!interrupted && value.includes(`"operation":"${operation}"`)) {
          interrupted = true;
          s.access.setActive(false);
        }
        if (interrupted) throw new DOMException('Generated storage outage', 'QuotaExceededError');
        originalSet.call(this, key, value);
      });
      if (operation === 'annotation-add') s.editor.addAnnotation();
      else s.editor.retractAnnotation({ id: 'ann-existing' });
      expect(interrupted).toBeTrue();
      expect(s.api.addAnnotation).not.toHaveBeenCalled();
      expect(s.api.retractAnnotation).not.toHaveBeenCalled();
      expect(s.editor.manualWorkflow()).toBeNull();
      expect(s.editor.manualNotice()).not.toContain('may have committed');
      expect(s.editor.formDescription()).toBe('frozen note');
      expect(s.editor.hasNavigationWork()).toBeTrue();
      expect(Object.entries(localStorage)).toEqual(storageBefore);
    });
  }

  for (const operation of ['save', 'review correction']) {
    it(`keeps ${operation} unsent when preparation changes the active access generation`, () => {
      const s = setup();
      s.edit();
      const originalIntent = s.access.capture()!;
      const storageBefore = Object.entries(localStorage);
      const undoBefore = [...s.editor.undoStack()];
      const originalSet = Storage.prototype.setItem;
      let interrupted = false;
      spyOn(Storage.prototype, 'setItem').and.callFake(function(this: Storage, key, value) {
        if (value.includes('"kind":"line-editor-write"')) {
          interrupted = true;
          s.access.setActive(true);
          throw new DOMException('Generated storage outage', 'QuotaExceededError');
        }
        originalSet.call(this, key, value);
      });
      if (operation === 'save') s.editor.save();
      else s.editor.recordReview('correct');
      expect(interrupted).toBeTrue();
      expect(originalIntent.current()).toBeFalse();
      expect(s.access.capture()?.current()).toBeTrue();
      expect(s.api.appendRevision).not.toHaveBeenCalled();
      expect(s.api.recordReview).not.toHaveBeenCalled();
      expect(s.editor.pendingWrite).toBeNull();
      expect(s.editor.unconfirmedWrite()).toBeFalse();
      expect(s.editor.text()).toBe('new ab');
      expect(s.editor.currentRevisionId()).toBe('rev-manual-base');
      expect(s.editor.undoStack()).toEqual(undoBefore);
      expect(Object.entries(localStorage)).toEqual(storageBefore);
    });
  }

  for (const operation of ['alternative', 'expansion']) {
    it(`preserves unrelated current L2 text when a manual ${operation} would replace it`, () => {
      const s = setup('aXb');
      if (operation === 'alternative') s.editor.acceptAlternative({ id: 'ann-existing', kind: 'AlternativeReading',
        anchoredRevisionId: 'rev-manual-base', range: { start: 0, end: 1 }, alternativeText: 'Y' });
      else { s.editor.formKind.set('Abbreviation'); s.editor.formExpansion.set('Y'); s.editor.addAnnotation(); }
      expect(s.api.appendRevision).withContext('shortcut must not drop X; actual generated requests: ' + JSON.stringify(s.api.appendRevision.calls.allArgs())).not.toHaveBeenCalled();
      expect(s.editor.manualNotice()).toContain('aXb'); expect(s.editor.text()).toBe('ab');
    });
  }

  for (const operation of ['alternative', 'expansion']) {
    it(`permits a manual ${operation} when known current L2 equals L1`, () => {
      const s = setup('ab');
      if (operation === 'alternative') s.editor.acceptAlternative({ id: 'ann-existing', kind: 'AlternativeReading',
        anchoredRevisionId: 'rev-manual-base', range: { start: 0, end: 1 }, alternativeText: 'Y' });
      else { s.editor.formKind.set('Abbreviation'); s.editor.formExpansion.set('Y'); s.editor.addAnnotation(); }
      expect(s.api.appendRevision).toHaveBeenCalledTimes(1); expect(s.api.appendRevision.calls.mostRecent().args[2]).toBe('Yb');
      expect(s.api.appendRevision.calls.mostRecent().args[4]).toBe('rev-current-editorial');
      expect(s.api.appendRevision.calls.mostRecent().args[5]).toBeFalse();
    });
    it(`refuses a manual ${operation} with unknown editorial history until a fresh read proves it`, () => {
      const s = setup(undefined, false);
      if (operation === 'alternative') s.editor.acceptAlternative({ id: 'ann-existing', kind: 'AlternativeReading',
        anchoredRevisionId: 'rev-manual-base', range: { start: 0, end: 1 }, alternativeText: 'Y' });
      else { s.editor.formKind.set('Abbreviation'); s.editor.formExpansion.set('Y'); s.editor.addAnnotation(); }
      expect(s.api.appendRevision).not.toHaveBeenCalled(); expect(s.editor.manualNotice()).toContain('unavailable');
      s.api.line.and.returnValue(of({ ...s.payload, revisions: [] })); s.editor.reloadEditorialHistory();
      expect(s.api.appendRevision).not.toHaveBeenCalled(); expect(s.editor.editorialHistoryUnavailable()).toBeFalse();
    });
  }
  it('distinguishes known L2 before link attempt from an attempted unknown link across a boundary', () => {
    const s = setup(); const originalSet = Storage.prototype.setItem; let fenced = false;
    spyOn(Storage.prototype, 'setItem').and.callFake(function(this: Storage, key, value) {
      originalSet.call(this, key, value);
      if (!fenced && value.includes('"knownRevisionId":"rev-before-link"') && value.includes('"linkAttempted":false')) {
        fenced = true; s.access.setActive(false);
      }
    });
    s.editor.formKind.set('Abbreviation'); s.editor.formExpansion.set('EXP'); s.editor.addAnnotation();
    s.revision.next({ revisionId: 'rev-before-link', surfaceId: TEST_WORKSPACE_SURFACE_ID, layer: 'L2Editorial', merged: false });
    expect(fenced).toBeTrue(); expect(s.api.addAnnotation).not.toHaveBeenCalled();
    const packet = readOwnedDraft('ln-manual-outcome')!.unconfirmedWrites[0].data as any;
    expect(packet.knownRevisionId).toBe('rev-before-link'); expect(packet.linkAttempted).toBeFalse();
    expect(packet.linkAcknowledged).toBeFalse(); expect(s.editor.hasNavigationWork()).toBeTrue();
  });

  for (const operation of ['alternative', 'expansion']) {
    it(`uses an atomic expected-empty precondition for the first manual ${operation}`, () => {
      const s = setup();
      if (operation === 'alternative') s.editor.acceptAlternative({ id: 'ann-existing', kind: 'AlternativeReading',
        anchoredRevisionId: 'rev-manual-base', range: { start: 0, end: 1 }, alternativeText: 'Y' });
      else { s.editor.formKind.set('Abbreviation'); s.editor.formExpansion.set('Y'); s.editor.addAnnotation(); }
      expect(s.api.appendRevision).toHaveBeenCalledOnceWith('ln-manual-outcome', 'L2Editorial', 'Yb', 'generated', undefined, true);
      const packet = readOwnedDraft('ln-manual-outcome')!.unconfirmedWrites[0].data as any;
      expect(packet.request.parentRevisionId).toBeNull(); expect(packet.request.merge).toBeTrue();
      s.revision.error({ status: 409 });
      expect(s.api.addAnnotation).not.toHaveBeenCalled(); expect(s.editor.manualWorkflow()).toBeNull(); expect(s.editor.hasNavigationWork()).toBeTrue();
      expect(s.editor.manualNotice()).toContain('refused');
    });
  }

  for (const [label, result] of [
    ['missing line', { direction: 'rtl', script: 'Grek' }],
    ['wrong line', { lineId: 'ln-other', direction: 'rtl', script: 'Grek' }],
    ['wrong direction', { lineId: 'ln-manual-outcome', direction: 'ltr', script: 'Grek' }],
    ['wrong script', { lineId: 'ln-manual-outcome', direction: 'rtl', script: 'Latn' }],
    ['missing script', { lineId: 'ln-manual-outcome', direction: 'rtl' }],
  ] as const) {
    it(`keeps orientation unknown after a 200 with ${label}`, () => {
      const s = setup(); const reply = new Subject<any>(); s.api.setLineOrientation.and.returnValue(reply);
      s.editor.direction.set('rtl'); s.editor.script.set('  Grek  '); s.editor.applyOrientation();
      const reads = s.api.line.calls.count();
      s.editor.onDirection({ target: { value: 'ltr' } });
      s.editor.onScript({ target: { value: ' Latn ' } });
      reply.next(result);
      reply.next({ lineId: 'ln-manual-outcome', direction: 'rtl', script: 'Grek' });
      const retained = jasmine.objectContaining({
        operation: 'orientation', phase: 'unknown', lineId: 'ln-manual-outcome',
        sourceRevisionId: 'rev-manual-base', request: { direction: 'rtl', script: 'Grek' },
      });
      expect(s.editor.manualWorkflow()).toEqual(retained);
      const stored: unknown = readOwnedDraft('ln-manual-outcome')?.unconfirmedWrites[0]?.data;
      expect(stored).toEqual(retained);
      expect(s.editor.direction()).toBe('ltr'); expect(s.editor.script()).toBe(' Latn ');
      expect(s.editor.orientationStatus()).toBe('orientation save not confirmed');
      expect(s.editor.hasNavigationWork()).toBeTrue();
      s.editor.applyOrientation(); s.editor.discardUnsubmittedForms();
      expect(s.editor.script()).toBe(' Latn ');
      expect(s.api.setLineOrientation).toHaveBeenCalledTimes(1);
      expect(s.api.line).toHaveBeenCalledTimes(reads);
    });
  }

  it('acknowledges explicitly cleared direction and script', () => {
    const s = setup(); const reply = new Subject<any>(); s.api.setLineOrientation.and.returnValue(reply);
    s.editor.direction.set(null); s.editor.script.set('  '); s.editor.applyOrientation();
    expect(s.api.setLineOrientation).toHaveBeenCalledOnceWith('ln-manual-outcome', null, null);
    reply.next({ lineId: 'ln-manual-outcome', direction: null, script: null });
    expect(s.editor.manualWorkflow()).toBeNull();
    expect(s.editor.direction()).toBeNull(); expect(s.editor.script()).toBe('');
    expect(s.editor.orientationStatus()).toBe('orientation saved');
  });

  for (const newer of [false, true]) {
    it(`orientation acknowledgement ${newer ? 'preserves newer local fields' : 'normalizes unchanged submitted fields'}`, () => {
      const s = setup(); const reply = new Subject<any>(); s.api.setLineOrientation.and.returnValue(reply);
      s.editor.direction.set('rtl'); s.editor.script.set('  Grek  '); s.editor.applyOrientation();
      expect(s.api.setLineOrientation).toHaveBeenCalledOnceWith('ln-manual-outcome', 'rtl', 'Grek');
      if (newer) {
        s.editor.onDirection({ target: { value: 'ltr' } }); s.editor.onScript({ target: { value: 'Latn' } });
      }
      reply.next({ lineId: 'ln-manual-outcome', direction: 'rtl', script: 'Grek' });
      expect(s.editor.direction()).toBe(newer ? 'ltr' : 'rtl'); expect(s.editor.script()).toBe(newer ? 'Latn' : 'Grek');
      expect(s.editor.manualWorkflow()).toBeNull(); expect(s.editor.hasNavigationWork()).toBeTrue(); // Unsubmitted annotation note/range remain.
      expect(s.editor.text()).toBe('ab');
      expect(s.api.setLineOrientation).toHaveBeenCalledTimes(1);
    });
  }

});
