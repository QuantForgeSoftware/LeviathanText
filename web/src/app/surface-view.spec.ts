import { provideWorkspaceTestAccess, readOwnedDraft } from './workspace-testing.fixture.spec';
import { TestBed } from '@angular/core/testing';
import { of, Subject } from 'rxjs';
import { ApiClient, RecognitionModelInfo } from './api-client';
import { SurfaceView } from './surface-view';

describe('SurfaceView native AI save refresh', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());

  function setup(models: RecognitionModelInfo[] = [], initialLineIds = ['ln-first', 'ln-second']) {
    const acceptance = new Subject<unknown>();
    const advisory = new Subject<unknown>();
    const revisionSave = new Subject<{ revisionId: string }>();
    const fusedReview = new Subject<{ lineId: string; position: number }[]>();
    const detectedLayout = new Subject<{ lineCount: number; method: string; linesForReview: { lineId: string; position: number }[] }>();
    let lineIds = initialLineIds;
    let editorial = 'αδ';
    let annotations: { id: string; kind: string; anchoredRevisionId: string; range: { start: number; end: number }; alternativeText?: string }[] = [];
    const payload = (line: string) => {
      const text = line === 'ln-first' ? 'αβ' : 'ζη';
      return { line, diplomatic: text, history: [{ id: 'rev-' + line, text, author: 'fixture', at: '' }] };
    };
    const api = {
      createSession: () => of({ id: 'session-fixture', nodeId: 'node-fixture' }),
      touchPresence: () => of({ editor: 'fixture', editors: [] }),
      leavePresence: () => of({}), revokeSession: () => of({}), sessions: () => of([]), surfaceFragments: () => of([]),
      diplomaticExport: () => of({
        text: lineIds.length === 0 ? '' : 'αβ\nζη',
        lossReport: { format: 'text', contractVersion: 'fixture', entries: [] },
      }),
      reviewQueue: () => of([]), models: () => of(models), profileReport: () => of({ profile: 'fixture', version: '1', surfaces: [] }),
      reviewFusedLines: jasmine.createSpy('reviewFusedLines').and.returnValue(fusedReview),
      detectLayout: jasmine.createSpy('detectLayout').and.returnValue(detectedLayout),
      recognizeSurface: jasmine.createSpy('recognizeSurface').and.returnValue(of({ lines: 1, skipped: 0, reviewQueue: [] })),
      loadProjectFresh: jasmine.createSpy('loadProjectFresh').and.callFake(() => of({
        id: 'col-fixture', name: 'fixture', objects: [{ id: 'obj-fixture', surfaces: [{
          id: 'surf-fixture', kind: 'page', captures: [], regions: [{ id: 'reg-fixture' }],
          lines: lineIds.map(id => ({ id, regionId: 'reg-fixture', frameRef: 'cap-fixture' })),
        }] }],
      })),
      line: jasmine.createSpy('line').and.callFake((line: string) => of(payload(line))),
      annotations: jasmine.createSpy('annotations').and.callFake(() => of(annotations)),
      lineLayerHistory: jasmine.createSpy('lineLayerHistory').and.callFake((line: string) => of([
        { id: 'l2-' + line, layer: 'L2Editorial', text: line === 'ln-first' ? editorial : 'ζηθ', author: 'fixture', at: '' },
      ])),
      providers: () => of({ providers: [{ configRef: 'generated', settings: { modelId: 'fixture' } }] }),
      propose: jasmine.createSpy('propose').and.callFake((request: unknown) => of({
        id: 'prop-fixture', request, proposedText: 'αΩ', providerId: 'generated', modelId: 'fixture', status: 'proposed',
      })),
      acceptProposal: jasmine.createSpy('acceptProposal').and.returnValue(acceptance),
      addAnnotation: jasmine.createSpy('addAnnotation').and.returnValue(advisory),
      appendRevision: jasmine.createSpy('appendRevision').and.returnValue(revisionSave),
    };
    TestBed.configureTestingModule({ imports: [SurfaceView], providers: [provideWorkspaceTestAccess({ projectId: 'col-fixture' }), { provide: ApiClient, useValue: api }] });
    const fixture = TestBed.createComponent(SurfaceView);
    fixture.componentRef.setInput('projectId', 'col-fixture'); fixture.componentRef.setInput('surfaceId', 'surf-fixture');
    fixture.componentRef.setInput('focusLineId', 'ln-first'); fixture.detectChanges();
    const button = (scope: string, label: string) => Array.from(fixture.nativeElement.querySelectorAll(`${scope} button`) as NodeListOf<HTMLButtonElement>)
      .find(item => item.textContent?.includes(label))!;
    const click = (scope: string, label: string) => { button(scope, label).click(); fixture.detectChanges(); };
    const propose = (task?: string) => {
      if (task) {
        const select = Array.from(fixture.nativeElement.querySelectorAll('app-proposal-panel select') as NodeListOf<HTMLSelectElement>)
          .find(element => element.querySelector('option[value="translation"]'))!;
        select.value = task; select.dispatchEvent(new Event('change')); fixture.detectChanges();
      }
      click('app-proposal-panel', 'Propose');
    };
    const edit = (text: string) => {
      const input = fixture.nativeElement.querySelector('app-line-editor input.greek') as HTMLInputElement;
      input.value = text; input.dispatchEvent(new Event('input')); fixture.detectChanges();
    };
    const editorText = () => (fixture.nativeElement.querySelector('app-line-editor input.greek') as HTMLInputElement).value;
    const paneText = () => (fixture.nativeElement.querySelectorAll('app-dual-pane .pane')[1] as HTMLElement).querySelector('.greek')?.textContent;
    const acknowledgeAcceptance = () => {
      const proposal = api.acceptProposal.calls.mostRecent().args[1] as {
        id: string; request: { targetRevisionId: string; range: { start: number; end: number }; task: string };
      };
      acceptance.next({
        proposal: { ...proposal, status: 'accepted' }, revisionId: 'rev-new-l2', alreadyAccepted: false,
        receipt: { schemaVersion: 1, projectId: 'col-fixture', lineId: 'ln-first', proposalId: proposal.id,
          sourceRevisionId: proposal.request.targetRevisionId, editorialRevisionId: 'rev-new-l2',
          range: proposal.request.range, task: proposal.request.task },
      });
    };
    return { fixture, api, acceptance, advisory, revisionSave, fusedReview, detectedLayout, propose, edit, editorText, paneText, button, click, acknowledgeAcceptance,
      setLineIds: (ids: string[]) => { lineIds = ids; },
      setEditorial: (text: string) => { editorial = text; }, setAnnotations: (value: typeof annotations) => { annotations = value; } };
  }

  function showCapture(s: ReturnType<typeof setup>) {
    const checksum = { algorithm: 'sha256' as const, digest: 'a'.repeat(64) };
    const frame = {
      schemaVersion: 1 as const, projectId: 'col-fixture', surfaceId: 'surf-fixture',
      captureId: 'cap-fixture', sourceFrameRef: 'cap-fixture', recordedSourceChecksum: checksum,
      recordedChecksumStatus: 'verified' as const, observedSourceChecksum: checksum,
      sourceWidth: 100, sourceHeight: 100, displayWidth: 100, displayHeight: 100, scaleX: 1, scaleY: 1,
      orientation: 'raw' as const, mediaType: 'image/png' as const, derivativeId: 'der-fixture',
      displayChecksum: checksum,
    };
    s.fixture.componentInstance['captureDisplay'].set(frame);
    s.fixture.detectChanges();
    return frame;
  }

  for (const switchFrame of [false, true]) {
    it(`handles optional line recovery on a fresh page${switchFrame ? ' after changing capture' : ''}`, () => {
      const s = setup([], []);
      const surface = s.fixture.componentInstance;
      const frame = showCapture(s);
      const content = s.fixture.nativeElement as HTMLElement;
      expect(content.querySelector('.next-step')?.textContent).toContain('This page has no text lines yet.');
      expect(content.querySelector('.lines')?.children.length).toBe(0);
      const action = s.button('p', 'Detect layout with line recovery');
      action.click();
      s.fixture.detectChanges();
      expect(action.disabled).toBeTrue();
      expect(s.api.detectLayout.calls.mostRecent().args.slice(0, 2)).toEqual(['surf-fixture', 'cap-fixture']);
      if (switchFrame) surface['captureDisplay'].set({ ...frame, sourceFrameRef: 'cap-other' });
      s.setLineIds(['ln-first']);
      s.detectedLayout.next({ lineCount: 1, method: 'fixture', linesForReview: [{ lineId: 'ln-first', position: 1 }] });
      s.detectedLayout.complete();
      s.fixture.detectChanges();
      expect(surface['lineIdsByIndex']()).toEqual(switchFrame ? [] : ['ln-first']);
      expect(surface['fusedReview']().length).toBe(switchFrame ? 0 : 1);
    });
  }

  for (const switchFrame of [false, true]) {
    it(`handles fused-line review on the requested capture${switchFrame ? ' after a frame change' : ''}`, () => {
      const s = setup();
      const surface = s.fixture.componentInstance;
      const frame = showCapture(s);
      s.click('p', 'Review possible fused lines');
      expect(s.api.reviewFusedLines.calls.mostRecent().args.slice(0, 3))
        .toEqual(['col-fixture', 'surf-fixture', 'cap-fixture']);
      if (switchFrame) surface['captureDisplay'].set({ ...frame, sourceFrameRef: 'cap-other' });
      s.fusedReview.next([{ lineId: 'ln-second', position: 2 }]);
      s.fixture.detectChanges();
      const list = s.fixture.nativeElement.querySelector('[aria-label="Possible fused lines"]');
      if (switchFrame) {
        expect(list).toBeNull();
      } else {
        (list.querySelector('button') as HTMLButtonElement).click();
        s.fixture.detectChanges();
        expect(s.editorText()).toBe('ζη');
      }
    });
  }

  it('invalidates only the matching geometry review and preserves the open text draft', () => {
    const s = setup();
    const surface = s.fixture.componentInstance;
    const frame = showCapture(s);
    s.click('p', 'Review possible fused lines');
    s.fusedReview.next([{ lineId: 'ln-second', position: 2 }]);
    s.fusedReview.complete();
    s.fixture.detectChanges();
    s.edit('αβε');
    surface['onCommittedGeometry']({ ...frame, sourceFrameRef: 'cap-other' });
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('[aria-label="Possible fused lines"]')).not.toBeNull();

    surface['onCommittedGeometry'](frame);
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('[aria-label="Possible fused lines"]')).toBeNull();
    expect(s.editorText()).toBe('αβε');
    expect(surface.currentLineId()).toBe('ln-first');
    expect(s.api.loadProjectFresh).toHaveBeenCalledTimes(2);
  });

  it('drops a response started before a geometry commit and accepts a new id from the fresh line order', () => {
    const s = setup();
    const surface = s.fixture.componentInstance;
    const frame = showCapture(s);
    s.click('p', 'Review possible fused lines');
    surface['onCommittedGeometry'](frame);
    s.setLineIds(['ln-first', 'ln-split', 'ln-second']);
    s.fusedReview.next([{ lineId: 'ln-second', position: 2 }]);
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('[aria-label="Possible fused lines"]')).toBeNull();
    expect(s.api.loadProjectFresh).toHaveBeenCalledTimes(1);

    const refreshed = new Subject<{ lineId: string; position: number }[]>();
    s.api.reviewFusedLines.and.returnValue(refreshed);
    s.click('p', 'Review possible fused lines');
    refreshed.next([{ lineId: 'ln-split', position: 2 }]);
    refreshed.complete();
    s.fixture.detectChanges();
    const list = s.fixture.nativeElement.querySelector('[aria-label="Possible fused lines"]');
    (list.querySelector('button') as HTMLButtonElement).click();
    s.fixture.detectChanges();
    expect(surface.currentLineId()).toBe('ln-split');
    expect(surface['lineIdsByIndex']()).toEqual(['ln-first', 'ln-second']);
  });

  it('rejects a review when its positions disagree with the fresh surface order', () => {
    const s = setup();
    showCapture(s);
    s.setLineIds(['ln-first', 'ln-split', 'ln-second']);
    s.click('p', 'Review possible fused lines');
    s.fusedReview.next([{ lineId: 'ln-second', position: 2 }]);
    s.fusedReview.complete();
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('[aria-label="Possible fused lines"]')).toBeNull();
    expect(s.fixture.nativeElement.textContent).toContain('The line layout changed during review.');
  });

  it('shows and uses the preferred recognizer and honors a manual switch to a local model', () => {
    const s = setup([
      { name: 'nomikos-greek-calamari', hasManifest: true },
      { name: 'gemini-4-neon', hasManifest: false, isDefault: true, hosted: true, attribution: 'Gemini 4 Neon (Google via OpenCode Console)' },
    ]);
    const select = s.fixture.nativeElement.querySelector('p.tools select') as HTMLSelectElement;
    expect(select.selectedOptions[0].textContent).toContain('OpenCode Console');
    s.click('p.tools', 'Recognize surface');
    expect(s.api.recognizeSurface).toHaveBeenCalledWith('surf-fixture', 'gemini-4-neon');
    select.value = 'nomikos-greek-calamari';
    select.dispatchEvent(new Event('change'));
    s.click('p.tools', 'Recognize surface');
    expect(s.api.recognizeSurface).toHaveBeenCalledWith('surf-fixture', 'nomikos-greek-calamari');
  });

  for (const key of ['Enter', ' ']) {
    it(`opens a line with the keyboard (${key}) and preserves a dirty line on further navigation`, () => {
      const s = setup();
      const rows = s.fixture.nativeElement.querySelectorAll('.lines [role="button"]') as NodeListOf<HTMLElement>;
      rows[1].dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
      s.fixture.detectChanges();
      expect(s.editorText()).toBe('ζη');
      s.edit('ζηθ');
      const calls = s.api.line.calls.count();
      rows[0].dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
      s.fixture.detectChanges();
      expect(s.editorText()).toBe('ζηθ');
      expect(s.api.line.calls.count()).toBe(calls);
    });
  }

  it('shows newly accepted editorial text on the current line without navigation or clearing its L1 draft', () => {
    const s = setup();
    expect(s.paneText()).toBe('αδ');
    s.propose(); s.click('app-proposal-panel', 'Accept'); s.edit('αβε');
    s.setEditorial('αΩ'); s.acknowledgeAcceptance(); s.fixture.detectChanges();
    expect(s.paneText()).toBe('αΩ');
    expect(s.editorText()).toBe('αβε');
    expect(readOwnedDraft('ln-first', { projectId: 'col-fixture', surfaceId: 'surf-fixture' })?.draftText).toBe('αβε');
    expect(localStorage.getItem('leviathan:draft:ln-first')).toBeNull();
    expect(s.button('app-line-editor', 'Save revision').disabled).toBeFalse();
  });

  it('refreshes saved advisory annotations while retaining an unsaved diplomatic draft', () => {
    const s = setup();
    s.propose('translation'); s.click('app-proposal-panel', 'Save as advisory'); s.edit('αβε');
    const reads = s.api.lineLayerHistory.calls.count();
    s.setAnnotations([{ id: 'ann-translation', kind: 'Translation', anchoredRevisionId: 'rev-ln-first',
      range: { start: 0, end: 2 }, alternativeText: 'generated translation' }]);
    s.advisory.next({ id: 'ann-translation' }); s.fixture.detectChanges();
    expect(s.api.lineLayerHistory.calls.count()).toBe(reads + 1);
    expect(s.fixture.nativeElement.querySelector('app-line-editor').textContent).toContain('generated translation');
    expect(s.editorText()).toBe('αβε');
    expect(s.paneText()).toBe('αδ');
  });

  it('blocks an interleaved L1 write until the editorial acceptance is acknowledged', () => {
    const s = setup();
    s.propose(); s.click('app-proposal-panel', 'Accept'); s.edit('αβε');
    s.click('app-line-editor', 'Save revision');
    expect(s.api.appendRevision).not.toHaveBeenCalled();
    const reads = s.api.line.calls.count();
    s.setEditorial('αΩ'); s.acknowledgeAcceptance(); s.fixture.detectChanges();
    expect(s.api.line.calls.count()).toBe(reads + 2); // Both editor and read-only pane can refresh after the serialized acceptance.
    expect(s.paneText()).toBe('αΩ');
    expect(s.editorText()).toBe('αβε');
    expect(readOwnedDraft('ln-first', { projectId: 'col-fixture', surfaceId: 'surf-fixture' })?.draftText).toBe('αβε');
    expect(localStorage.getItem('leviathan:draft:ln-first')).toBeNull();
    expect(s.button('app-line-editor', 'Save revision').disabled).toBeFalse();
    s.click('app-line-editor', 'Save revision');
    expect(s.api.appendRevision).toHaveBeenCalledTimes(1);
    expect(s.button('app-line-editor', 'Save revision').disabled).toBeTrue();
  });

  for (const advisory of [false, true]) {
    it(`does not notify readers after a failed ${advisory ? 'advisory' : 'editorial'} write`, () => {
      const s = setup();
      s.propose(advisory ? 'translation' : undefined);
      s.click('app-proposal-panel', advisory ? 'Save as advisory' : 'Accept');
      const reads = s.api.lineLayerHistory.calls.count();
      s.setEditorial('αΩ');
      (advisory ? s.advisory : s.acceptance).error({ status: 422 }); s.fixture.detectChanges();
      expect(s.api.lineLayerHistory.calls.count()).toBe(reads);
      expect(s.paneText()).toBe('αδ');
      expect(s.fixture.nativeElement.querySelector('app-proposal-panel').textContent)
        .toContain(advisory ? 'could not save advisory result' : 'acceptance failed');
    });
  }

  for (const returnToFirst of [false, true]) {
    it(`retains the pending acceptance on attempted navigation${returnToFirst ? ' away and back' : ''}`, () => {
      const s = setup();
      s.propose(); s.click('app-proposal-panel', 'Accept');
      s.fixture.componentRef.setInput('focusLineId', 'ln-second'); s.fixture.detectChanges();
      if (returnToFirst) { s.fixture.componentRef.setInput('focusLineId', 'ln-first'); s.fixture.detectChanges(); }
      expect(s.paneText()).toBe('αδ');
      expect(s.editorText()).toBe('αβ');
      expect(s.button('app-proposal-panel', 'Accept').disabled).toBeTrue();
      const reads = s.api.lineLayerHistory.calls.count();
      s.setEditorial('αΩ'); s.acknowledgeAcceptance(); s.fixture.detectChanges();
      expect(s.api.line.calls.allArgs().every(args => args[0] === 'ln-first')).toBeTrue();
      expect(s.api.lineLayerHistory.calls.count()).toBe(reads + 1);
      expect(s.paneText()).toBe('αΩ');
      expect(s.editorText()).toBe('αβ');
    });
  }

  it('allows a fresh focus navigation when the current line has no pending work', () => {
    const s = setup();
    s.fixture.componentRef.setInput('focusLineId', 'ln-second'); s.fixture.detectChanges();
    expect(s.editorText()).toBe('ζη');
    expect(s.paneText()).toBe('ζηθ');
    expect(s.api.line.calls.allArgs().some(args => args[0] === 'ln-second')).toBeTrue();
  });

  it('invalidates pending success notifications when the view is destroyed', () => {
    const s = setup();
    s.propose(); s.click('app-proposal-panel', 'Accept');
    const reads = s.api.line.calls.count();
    s.fixture.destroy(); s.acceptance.next({});
    expect(s.api.line.calls.count()).toBe(reads);
  });
});
