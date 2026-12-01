import { provideWorkspaceTestAccess } from './workspace-testing.fixture.spec';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { ApiClient } from './api-client';
import { ProposalPanel } from './proposal-panel';

const advisory = () => ({
  id: 'prop-review', request: { targetRevisionId: 'rev-source', range: { start: 0, end: 2 }, task: 'translation' },
  proposedText: '  λόγος — translation  ', providerId: 'test-provider', modelId: 'test-model', status: 'proposed',
});

function button(fixture: ComponentFixture<ProposalPanel>, label: string): HTMLButtonElement | undefined {
  return Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
    .find(item => item.textContent?.includes(label));
}

function setup(projectId?: string, requestedTask = 'translation') {
  const response = new Subject<ReturnType<typeof advisory>>();
  const addAnnotation = jasmine.createSpy('addAnnotation').and.returnValue(of({ annotationId: 'ann-saved' }));
  const acceptProposal = jasmine.createSpy('acceptProposal').and.returnValue(of({}));
  const propose = jasmine.createSpy('propose').and.returnValue(response);
  TestBed.configureTestingModule({ imports: [ProposalPanel], providers: [provideWorkspaceTestAccess({ projectId }), { provide: ApiClient, useValue: {
    providers: () => of({ providers: [{ configRef: 'test', settings: { modelId: 'test-model' } }] }),
    propose, addAnnotation, acceptProposal,
  } }] });
  const fixture = TestBed.createComponent(ProposalPanel);
  fixture.componentRef.setInput('lineId', 'ln-source');
  fixture.componentRef.setInput('revisionId', 'rev-source');
  fixture.componentRef.setInput('rangeStart', 0);
  fixture.componentRef.setInput('rangeEnd', 2);
  fixture.detectChanges();
  const task = Array.from(fixture.nativeElement.querySelectorAll('select') as NodeListOf<HTMLSelectElement>)
    .find(select => select.querySelector('option[value="translation"]'))!;
  task.value = requestedTask;
  task.dispatchEvent(new Event('change'));
  button(fixture, 'Propose')!.click();
  return { fixture, response, addAnnotation, acceptProposal, propose };
}

describe('ProposalPanel advisory source anchors', () => {
  it('saves the original revision and range even if the selection changes, preserving provider output', () => {
    const { fixture, response, addAnnotation } = setup();
    response.next(advisory());
    fixture.componentRef.setInput('rangeStart', 1);
    fixture.componentRef.setInput('rangeEnd', 3);
    fixture.detectChanges();
    button(fixture, 'Save as advisory')!.click();
    expect(addAnnotation.calls.mostRecent().args).toEqual(['ln-source', {
      kind: 'Translation', anchoredRevisionId: 'rev-source', range: { start: 0, end: 2 },
      alternativeText: advisory().proposedText, description: 'Translation · test-provider/test-model',
    }]);
    fixture.detectChanges();
    expect(button(fixture, 'Save as advisory')).toBeUndefined();
  });

  for (const input of ['lineId', 'revisionId']) {
    it(`discards an in-flight response after ${input} changes`, () => {
      const { fixture, response, addAnnotation } = setup();
      fixture.componentRef.setInput(input, 'different-target');
      fixture.detectChanges();
      response.next(advisory());
      fixture.detectChanges();
      expect(button(fixture, 'Save as advisory')).toBeUndefined();
      expect(addAnnotation).not.toHaveBeenCalled();
    });

    it(`clears an already displayed proposal after ${input} changes`, () => {
      const { fixture, response, addAnnotation } = setup();
      response.next(advisory());
      fixture.detectChanges();
      expect(button(fixture, 'Save as advisory')).toBeDefined();
      fixture.componentRef.setInput(input, 'different-target');
      fixture.detectChanges();
      expect(button(fixture, 'Save as advisory')).toBeUndefined();
      expect(addAnnotation).not.toHaveBeenCalled();
    });
  }

  it('rejects a response whose target revision differs from the requested source', () => {
    const { fixture, response, addAnnotation } = setup();
    response.next({ ...advisory(), request: { ...advisory().request, targetRevisionId: 'rev-other' } });
    fixture.detectChanges();
    expect(button(fixture, 'Save as advisory')).toBeUndefined();
    expect(addAnnotation).not.toHaveBeenCalled();
  });

  it('rejects a response whose range differs from the requested source', () => {
    const { fixture, response, addAnnotation } = setup();
    response.next({ ...advisory(), request: { ...advisory().request, range: { start: 0, end: 1 } } });
    fixture.detectChanges();
    expect(button(fixture, 'Save as advisory')).toBeUndefined();
    expect(addAnnotation).not.toHaveBeenCalled();
  });

  it('clears a proposal rejected by the server as stale rather than rebinding it', () => {
    const { fixture, response, addAnnotation } = setup();
    addAnnotation.and.returnValue(throwError(() => ({ status: 409, error: { code: 'staleAnnotationAnchor' } })));
    response.next(advisory());
    fixture.detectChanges();
    button(fixture, 'Save as advisory')!.click();
    fixture.detectChanges();
    expect(button(fixture, 'Save as advisory')).toBeUndefined();
    expect(fixture.nativeElement.textContent).toContain('new proposal');
    expect(addAnnotation).toHaveBeenCalledTimes(1);
  });
});

describe('ProposalPanel edition drafts', () => {
  it('previews and exports the latest raw source, then discards a superseded result', async () => {
    const response = new Subject<unknown>();
    const propose = jasmine.createSpy('propose').and.returnValue(response);
    TestBed.configureTestingModule({ imports: [ProposalPanel], providers: [provideWorkspaceTestAccess(), {
      provide: ApiClient, useValue: { providers: () => of({ providers: [] }), propose },
    }] });
    const fixture = TestBed.createComponent(ProposalPanel);
    fixture.componentRef.setInput('lineId', 'ln-edition');
    fixture.componentRef.setInput('revisionId', '');
    fixture.componentRef.setInput('rangeStart', 0);
    fixture.componentRef.setInput('rangeEnd', 0);
    fixture.componentRef.setInput('diplomaticAvailable', false);
    fixture.componentRef.setInput('rawRevision', { id: 'rev-raw', text: '𐅀ΟΣ' });
    fixture.detectChanges();
    button(fixture, 'Preview lowercase draft')!.click();
    const request = {
      targetRevisionId: 'rev-raw', range: { start: 0, end: 3 }, task: 'editionDraft',
      providerConfigRef: 'edition-local', promptVersion: 'greek-lowercase-edition-v1',
    };
    expect(propose.calls.mostRecent().args).toEqual([request]);
    response.next({ id: 'prop-edition', request, proposedText: '𐅀ος', status: 'proposed' });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('𐅀ΟΣ');
    expect(fixture.nativeElement.textContent).toContain('𐅀ος');
    let downloaded: Blob | undefined;
    spyOn(URL, 'createObjectURL').and.callFake(value => {
      downloaded = value as Blob;
      return 'blob:edition-preview';
    });
    spyOn(HTMLAnchorElement.prototype, 'click').and.stub();
    button(fixture, 'Download draft JSON')!.click();
    const receipt = JSON.parse(await downloaded!.text());
    expect(receipt.lineId).toBe('ln-edition');
    expect(receipt.sourceRevisionId).toBe('rev-raw');
    expect(receipt.proposal.request).toEqual(request);
    expect(receipt.proposal.proposedText).toBe('𐅀ος');
    fixture.componentRef.setInput('rawRevision', { id: 'rev-new-raw', text: 'ΚΑΙ' });
    fixture.detectChanges();
    response.next({ id: 'prop-edition', request, proposedText: '𐅀ος', status: 'proposed' });
    fixture.detectChanges();
    expect(button(fixture, 'Download draft JSON')).toBeUndefined();
  });
});

describe('ProposalPanel save dispatch preflight', () => {
  for (const action of ['accept', 'saveAdvisory'] as const) {
    it(`refuses ${action} before marking pending, keeping the proposal mounted`, () => {
      const { fixture, response, addAnnotation, acceptProposal, propose } = setup();
      const panel = fixture.componentInstance as any;
      const pending = jasmine.createSpy('mutationPending');
      panel.mutationPending.subscribe(pending);
      const preflight = jasmine.createSpy('savePreflight').and.returnValue(false);
      fixture.componentRef.setInput('savePreflight', preflight);
      response.next(advisory());
      fixture.detectChanges();
      expect(preflight).not.toHaveBeenCalled();
      expect(propose).toHaveBeenCalledTimes(1);
      panel[action](panel.proposal());
      expect(preflight).toHaveBeenCalledTimes(1);
      expect(addAnnotation).not.toHaveBeenCalled();
      expect(acceptProposal).not.toHaveBeenCalled();
      expect(pending).not.toHaveBeenCalled();
      expect(panel.proposal()).toEqual(advisory());
    });
  }

  it('does not recheck or suppress a save acknowledgement after dispatch', () => {
    const { fixture, response, addAnnotation } = setup();
    const ack = new Subject<{ annotationId: string }>();
    addAnnotation.and.returnValue(ack);
    const preflight = jasmine.createSpy('savePreflight').and.returnValue(true);
    fixture.componentRef.setInput('savePreflight', preflight);
    const panel = fixture.componentInstance;
    const saved = jasmine.createSpy('saved');
    panel.saved.subscribe(saved);
    response.next(advisory());
    fixture.detectChanges();
    button(fixture, 'Save as advisory')!.click();
    preflight.and.returnValue(false);
    ack.next({ annotationId: 'generated-ack' });
    expect(preflight).toHaveBeenCalledTimes(1);
    expect(addAnnotation).toHaveBeenCalledTimes(1);
    expect(saved).toHaveBeenCalledTimes(1);
  });
});

describe('ProposalPanel acceptance acknowledgement', () => {
  const issued = {
    id: 'prop-review', request: { targetRevisionId: 'rev-source', range: { start: 0, end: 2 }, task: 'candidateReading' },
    proposedText: 'λόγος', providerId: 'test-provider', modelId: 'test-model', status: 'proposed',
  };

  function acknowledgement(alreadyAccepted = false) {
    return {
      proposal: { ...issued, status: 'accepted' }, revisionId: 'rev-editorial', alreadyAccepted,
      receipt: { schemaVersion: 1, projectId: 'col-generated', lineId: 'ln-source', proposalId: issued.id,
        sourceRevisionId: 'rev-source', editorialRevisionId: 'rev-editorial', task: issued.request.task,
        range: issued.request.range, acceptor: { id: 'previous-reviewer', isModel: false } },
    };
  }

  function submit() {
    const ack = new Subject<unknown>();
    const { fixture, response, acceptProposal } = setup('col-generated', 'candidateReading');
    acceptProposal.and.returnValue(ack);
    const panel = fixture.componentInstance;
    const saved = jasmine.createSpy('saved');
    const pending = jasmine.createSpy('pending');
    panel.saved.subscribe(saved); panel.mutationPending.subscribe(pending);
    response.next(issued); fixture.detectChanges();
    button(fixture, 'Accept')!.click();
    expect(acceptProposal).toHaveBeenCalledOnceWith(issued.id, issued, 'workspace-editor');
    return { fixture, ack, panel: panel as any, acceptProposal, saved, pending };
  }

  const contradictions: [string, (receipt: ReturnType<typeof acknowledgement>) => unknown][] = [
    ['null', () => null],
    ['empty', () => ({})],
    ['failure envelope', () => ({ failure: { code: 'generated' } })],
    ['status', ack => ({ ...ack, proposal: { ...ack.proposal, status: 'proposed' } })],
    ['proposal ID', ack => ({ ...ack, proposal: { ...ack.proposal, id: 'prop-other' } })],
    ['proposal source', ack => ({ ...ack, proposal: { ...ack.proposal,
      request: { ...ack.proposal.request, targetRevisionId: 'rev-other' } } })],
    ['proposal task', ack => ({ ...ack, proposal: { ...ack.proposal,
      request: { ...ack.proposal.request, task: 'restoration' } } })],
    ['proposal range', ack => ({ ...ack, proposal: { ...ack.proposal,
      request: { ...ack.proposal.request, range: { start: 0, end: 1 } } } })],
    ['receipt schema', ack => ({ ...ack, receipt: { ...ack.receipt, schemaVersion: 2 } })],
    ['receipt proposal', ack => ({ ...ack, receipt: { ...ack.receipt, proposalId: 'prop-other' } })],
    ['receipt project', ack => ({ ...ack, receipt: { ...ack.receipt, projectId: 'col-other' } })],
    ['receipt line', ack => ({ ...ack, receipt: { ...ack.receipt, lineId: 'ln-other' } })],
    ['receipt source', ack => ({ ...ack, receipt: { ...ack.receipt, sourceRevisionId: 'rev-other' } })],
    ['receipt task', ack => ({ ...ack, receipt: { ...ack.receipt, task: 'restoration' } })],
    ['receipt range', ack => ({ ...ack, receipt: { ...ack.receipt, range: { start: 0, end: 1 } } })],
    ['editorial identity mismatch', ack => ({ ...ack, receipt: { ...ack.receipt, editorialRevisionId: 'rev-other' } })],
    ['editorial identity kind', ack => ({ ...ack, revisionId: 'ln-other',
      receipt: { ...ack.receipt, editorialRevisionId: 'ln-other' } })],
    ['repeat marker', ack => ({ ...ack, alreadyAccepted: 'true' })],
  ];

  for (const [label, malformed] of contradictions) {
    it(`retains and locks the exact dispatched proposal for contradictory ${label}`, () => {
      const { fixture, ack, panel, acceptProposal, saved, pending } = submit();
      const original = panel.proposal();
      ack.next(malformed(acknowledgement()));
      ack.next(acknowledgement());
      ack.complete();
      fixture.detectChanges();
      expect(panel.proposal()).toBe(original);
      expect(panel.busy()).toBeTrue();
      expect(pending.calls.allArgs()).toEqual([[true]]);
      expect(saved).not.toHaveBeenCalled();
      expect(fixture.nativeElement.textContent).toContain('Acceptance has not been confirmed');
      expect(button(fixture, 'Accept')?.disabled).toBeTrue();
      panel.accept();
      expect(acceptProposal).toHaveBeenCalledTimes(1);
    });
  }

  for (const repeat of [false, true]) {
    it(`releases a matching current acknowledgement with alreadyAccepted=${repeat}`, () => {
      const { ack, panel, saved, pending } = submit();
      ack.next(acknowledgement(repeat)); ack.complete();
      expect(panel.proposal()).toBeNull();
      expect(panel.busy()).toBeFalse();
      expect(pending.calls.allArgs()).toEqual([[true], [false]]);
      expect(saved).toHaveBeenCalledOnceWith({ lineId: 'ln-source', sourceRevisionId: 'rev-source', kind: 'editorial' });
    });
  }
});
