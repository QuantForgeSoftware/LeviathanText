import { provideWorkspaceTestAccess, readOwnedDraft, TEST_WORKSPACE_OWNER } from './workspace-testing.fixture.spec';
import { TestBed } from '@angular/core/testing';
import { of, Subject } from 'rxjs';
import { ApiClient, ProjectPayload, RecognitionModelInfo } from './api-client';
import { SurfaceView } from './surface-view';
import type { WorkspaceAccess, WorkspaceAccessState } from './workspace-access-types';

describe('SurfaceView native AI save refresh', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());

  type Layout = Pick<ProjectPayload['objects'][number]['surfaces'][number], 'lines' | 'regions'> & { text: string };

  function setup(models: RecognitionModelInfo[] = [], initialLineIds = ['ln-first', 'ln-second'],
    initialLayout?: Layout, access?: WorkspaceAccess) {
    const acceptance = new Subject<unknown>();
    const advisory = new Subject<unknown>();
    const revisionSave = new Subject<{ revisionId: string }>();
    const fusedReview = new Subject<{ lineId: string; position: number }[]>();
    const detectedLayout = new Subject<{ lineCount: number; method: string; linesForReview?: { lineId: string; position: number }[] }>();
    let lineIds = initialLineIds;
    let layout = initialLayout;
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
        text: layout?.text ?? (lineIds.length === 0 ? '' : 'αβ\nζη'),
        lossReport: { format: 'text', contractVersion: 'fixture', entries: [] },
      }),
      reviewQueue: () => of([]), models: () => of(models), profileReport: () => of({ profile: 'fixture', version: '1', surfaces: [] }),
      reviewFusedLines: jasmine.createSpy('reviewFusedLines').and.returnValue(fusedReview),
      detectLayout: jasmine.createSpy('detectLayout').and.returnValue(detectedLayout),
      forWorkspaceRequest: jasmine.createSpy('forWorkspaceRequest'),
      recognizeSurface: jasmine.createSpy('recognizeSurface').and.returnValue(of({ lines: 1, skipped: 0, reviewQueue: [] })),
      loadProjectFresh: jasmine.createSpy('loadProjectFresh').and.callFake(() => of({
        id: 'col-fixture', name: 'fixture', objects: [{ id: 'obj-fixture', surfaces: [{
          id: 'surf-fixture', kind: 'page', captures: [], regions: layout?.regions ?? [{ id: 'reg-fixture' }],
          lines: layout?.lines ?? lineIds.map(id => ({ id, regionId: 'reg-fixture', frameRef: 'cap-fixture' })),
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
    api.forWorkspaceRequest.and.returnValue(api);
    TestBed.configureTestingModule({ imports: [SurfaceView], providers: [provideWorkspaceTestAccess({ projectId: 'col-fixture', access }), { provide: ApiClient, useValue: api }] });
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
      setLayout: (value: Layout) => { layout = value; },
      setEditorial: (text: string) => { editorial = text; }, setAnnotations: (value: typeof annotations) => { annotations = value; } };
  }

  function nativeLine(id: string, regionId: string | null): Layout['lines'][number] {
    return { id, regionId, frameRef: 'cap-fixture', polygon: [], baseline: [] };
  }

  function twoRegions(reversed: boolean): Layout {
    return {
      text: reversed ? 'ζη\nαβ' : 'αβ\nζη',
      regions: [
        { id: 'reg-left', readingOrderIndex: reversed ? 1 : 0, direction: 'vertical-rl', script: 'Grek' },
        { id: 'reg-right', readingOrderIndex: reversed ? 0 : 1, direction: 'rtl', script: 'Syrc' },
      ],
      lines: [nativeLine('ln-first', 'reg-left'), nativeLine('ln-second', 'reg-right')],
    };
  }

  function diplomaticRows(s: ReturnType<typeof setup>): HTMLElement[] {
    return [...(s.fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('.lines .greek')];
  }

  it('opens the manuscript line shown after a region reorder and validates review positions in stored order', () => {
    const s = setup([], [], twoRegions(true));
    const [first, second] = diplomaticRows(s);
    expect(first.textContent).toBe('ζη');
    expect(first.getAttribute('dir')).toBe('rtl');
    expect(first.title).toBe('script: Syrc');
    expect(second.classList.contains('vertical')).toBeTrue();
    first.click();
    s.fixture.detectChanges();
    expect(s.fixture.componentInstance.currentLineId()).toBe('ln-second');
    expect(s.editorText()).toBe('ζη');
    second.click();
    s.fixture.detectChanges();
    expect(s.editorText()).toBe('αβ');

    showCapture(s);
    s.click('p', 'Review possible fused lines');
    s.fusedReview.next([{ lineId: 'ln-second', position: 2 }]);
    s.fusedReview.complete();
    s.fixture.detectChanges();
    s.click('[aria-label="Possible fused lines"]', 'Line 2');
    expect(s.fixture.componentInstance.currentLineId()).toBe('ln-second');
  });

  it('keeps stored-order ties, including unknown and unranked regions', () => {
    const s = setup([], [], {
      text: 'ranked B\nranked A\nno rank\nunknown region\nexplicit max rank\nno region',
      regions: [
        { id: 'reg-a', readingOrderIndex: 0 }, { id: 'reg-b', readingOrderIndex: 0 },
        { id: 'reg-unranked', readingOrderIndex: null }, { id: 'reg-last', readingOrderIndex: 2_147_483_647 },
      ],
      lines: [nativeLine('ln-unranked', 'reg-unranked'), nativeLine('ln-second', 'reg-b'),
        nativeLine('ln-unknown', 'reg-missing'), nativeLine('ln-last', 'reg-last'),
        nativeLine('ln-first', 'reg-a'), nativeLine('ln-none', null)],
    });
    const surface = s.fixture.componentInstance;
    expect(surface['lineIdsByIndex']()).toEqual(['ln-second', 'ln-first', 'ln-unranked', 'ln-unknown', 'ln-last', 'ln-none']);
    diplomaticRows(s)[3].click();
    s.fixture.detectChanges();
    expect(surface.currentLineId()).toBe('ln-unknown');
  });

  it('refreshes the mounted diplomatic order without moving a draft to a different manuscript line', () => {
    const states = new Subject<WorkspaceAccessState>();
    const projectId = 'col-fixture';
    const active: WorkspaceAccessState = { status: 'active', generation: 0, reason: 'test',
      principal: { mode: 'account', ...TEST_WORKSPACE_OWNER, role: 'Reviewer' } };
    let state = active;
    const access: WorkspaceAccess = {
      state: () => state, isActive: () => state.status === 'active', owner: () => TEST_WORKSPACE_OWNER,
      projectId: () => projectId, retry: () => {},
      capture: () => {
        const { status, generation } = state;
        return status === 'active' ? { credential: 'test', projectId, generation,
          current: () => state.status === 'active' && state.generation === generation } : null;
      },
      subscribe: listener => { listener(state); const sub = states.subscribe(listener); return () => sub.unsubscribe(); },
    };
    const s = setup([], [], twoRegions(false), access);
    const surface = s.fixture.componentInstance;
    const originalEditor = s.fixture.nativeElement.querySelector('app-line-editor');
    s.edit('αβε');
    state = { status: 'suspended', generation: 1, reason: 'test', principal: null };
    states.next(state);
    s.fixture.detectChanges();
    s.setLayout(twoRegions(true));
    state = { ...active, generation: 2 };
    states.next(state);
    s.fixture.detectChanges();

    expect(s.api.loadProjectFresh).toHaveBeenCalledTimes(2);
    expect(diplomaticRows(s).map(row => row.textContent)).toEqual(['ζη', 'αβ']);
    expect(surface['lineIdsByIndex']()).toEqual(['ln-second', 'ln-first']);
    expect(s.fixture.nativeElement.querySelector('app-line-editor')).toBe(originalEditor);
    diplomaticRows(s)[0].click();
    s.fixture.detectChanges();
    expect(surface.currentLineId()).toBe('ln-first');
    expect(s.editorText()).toBe('αβε');
    expect(readOwnedDraft('ln-first', { projectId, surfaceId: 'surf-fixture' })?.draftText).toBe('αβε');
  });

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
      expect(s.api.detectLayout.calls.mostRecent().args.slice(0, 2)).toEqual([
        'surf-fixture', { mode: 'recovery', frameRef: 'cap-fixture' },
      ]);
      if (switchFrame) surface['captureDisplay'].set({ ...frame, sourceFrameRef: 'cap-other' });
      s.setLineIds(['ln-first']);
      s.detectedLayout.next({ lineCount: 1, method: 'fixture', linesForReview: [{ lineId: 'ln-first', position: 1 }] });
      s.detectedLayout.complete();
      s.fixture.detectChanges();
      expect(surface['lineIdsByIndex']()).toEqual(switchFrame ? [] : ['ln-first']);
      expect(surface['fusedReview']().length).toBe(switchFrame ? 0 : 1);
    });
  }

  it('allows a new layout attempt when the primary capture has no clear two-column split', () => {
    const s = setup([], []);
    showCapture(s);
    const action = s.button('p', 'Detect two columns');
    action.click();
    s.fixture.detectChanges();
    expect(action.disabled).toBeTrue();
    expect(s.api.detectLayout.calls.mostRecent().args.slice(0, 2)).toEqual([
      'surf-fixture', { mode: 'columns', frameRef: 'cap-fixture' },
    ]);
    s.detectedLayout.next({ lineCount: 0, method: 'fixture' });
    s.detectedLayout.complete();
    s.fixture.detectChanges();
    expect(s.fixture.componentInstance['lineIdsByIndex']()).toEqual([]);
    expect(s.fixture.componentInstance['exportStatus']()).toContain('Could not separate two columns');
    expect(action.disabled).toBeFalse();
  });

  it('submits an edited source-pixel gutter on the verified primary capture and allows an adjustment after abstention', () => {
    const s = setup([], []);
    showCapture(s);
    s.click('p', 'Set column gutter');
    const input = s.fixture.nativeElement.querySelector('input[type=number]') as HTMLInputElement;
    expect(input.valueAsNumber).toBe(50);
    input.value = '1';
    input.dispatchEvent(new Event('input'));
    s.fixture.detectChanges();
    expect(s.button('p', 'Detect using gutter').disabled).toBeTrue();

    input.value = '63';
    input.dispatchEvent(new Event('input'));
    s.fixture.detectChanges();
    s.click('p', 'Detect using gutter');
    expect(s.api.detectLayout.calls.mostRecent().args.slice(0, 2)).toEqual([
      'surf-fixture', { mode: 'columns', frameRef: 'cap-fixture', columnGutterX: 63 },
    ]);
    s.detectedLayout.next({ lineCount: 0, method: 'fixture-supplied-gutter' });
    s.detectedLayout.complete();
    s.fixture.detectChanges();
    expect(s.fixture.componentInstance['exportStatus']()).toContain('Adjust the gutter');
    expect(s.button('p', 'Detect using gutter').disabled).toBeFalse();
  });

  it('clears a gutter prepared on a different capture', () => {
    const s = setup([], []);
    const frame = showCapture(s);
    s.click('p', 'Set column gutter');
    const surface = s.fixture.componentInstance;
    expect(surface['columnGutterDraft']()?.positions).toEqual([50]);
    surface['captureDisplay'].set({ ...frame, sourceFrameRef: 'cap-other' });
    s.fixture.detectChanges();
    expect(surface['columnGutterDraft']()).toBeNull();
    expect(s.api.detectLayout).not.toHaveBeenCalled();
  });

  it('requires spaced source gutters in left-to-right order before submitting a four-column layout', () => {
    const s = setup([], []);
    showCapture(s);
    s.click('p', 'Set column gutter');
    const count = s.fixture.nativeElement.querySelector('label select') as HTMLSelectElement;
    count.value = '4';
    count.dispatchEvent(new Event('change'));
    s.fixture.detectChanges();

    const surface = s.fixture.componentInstance;
    surface['placeColumnGutter'](22);
    surface['placeColumnGutter'](47);
    surface['placeColumnGutter'](44);
    s.fixture.detectChanges();
    expect(s.button('p', 'Detect using gutters').disabled).toBeTrue();
    expect(s.api.detectLayout).not.toHaveBeenCalled();

    const fields = s.fixture.nativeElement.querySelectorAll('input[type=number]') as NodeListOf<HTMLInputElement>;
    expect(Array.from(fields, field => field.valueAsNumber)).toEqual([22, 47, 44]);
    fields[2].value = '79';
    fields[2].dispatchEvent(new Event('input'));
    s.fixture.detectChanges();
    s.click('p', 'Detect using gutters');
    expect(s.api.detectLayout.calls.mostRecent().args.slice(0, 2)).toEqual([
      'surf-fixture', { mode: 'columns', frameRef: 'cap-fixture', columnGutters: [22, 47, 79] },
    ]);
  });

  it('keeps a manual gutter placed while the optional suggestion is loading', async () => {
    const s = setup([], []);
    showCapture(s);
    const surface = s.fixture.componentInstance;
    surface['beginColumnGutter']();
    surface['setColumnCount']('4');
    s.fixture.detectChanges();
    const readImage = jasmine.createSpy('gutterAnalysisImage');
    spyOn<any>(surface, 'geometryEditor').and.returnValue({ gutterAnalysisImage: readImage, hasNavigationWork: () => false });

    const suggestion = surface['suggestColumnGutters']();
    surface['placeColumnGutter'](23);
    await suggestion;

    expect(readImage).not.toHaveBeenCalled();
    expect(surface['columnGutterDraft']()?.positions).toEqual([23, null, null]);
    expect(s.api.detectLayout).not.toHaveBeenCalled();
  });

  it('offers two editable suggestions for three columns and submits them only on confirmation', async () => {
    const s = setup([], []);
    const frame = showCapture(s);
    const surface = s.fixture.componentInstance;
    surface['captureDisplay'].set({ ...frame, sourceWidth: 1200 });
    const image = new ImageData(480, 520);
    image.data.fill(255);
    for (let y = 50; y < 470; y++) {
      if (y % 15 >= 6) continue;
      for (const left of [27, 176, 325]) {
        for (let x = left; x < left + 123; x++) {
          const pixel = (y * image.width + x) * 4;
          image.data.fill(0, pixel, pixel + 3);
        }
      }
    }
    const editor = { gutterAnalysisImage: () => image, hasNavigationWork: () => false };
    spyOn<any>(surface, 'geometryEditor').and.returnValue(editor);

    surface['beginColumnGutter']();
    surface['setColumnCount']('3');
    s.fixture.detectChanges();
    expect(s.button('p', 'Suggest gutters').disabled).toBeFalse();
    await surface['suggestColumnGutters']();
    s.fixture.detectChanges();
    const positions = surface['validatedColumnGutters']();
    expect(positions?.length).toBe(2);
    expect(s.api.detectLayout).not.toHaveBeenCalled();

    s.click('p', 'Detect using gutters');
    expect(s.api.detectLayout.calls.mostRecent().args.slice(0, 2)).toEqual([
      'surf-fixture', { mode: 'columns', frameRef: 'cap-fixture', columnGutters: positions! },
    ]);
  });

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
    s.api.forWorkspaceRequest.calls.reset();
    s.click('p.tools', 'Recognize surface');
    expect(s.api.forWorkspaceRequest).toHaveBeenCalledWith(jasmine.objectContaining({
      projectId: 'col-fixture', credential: 'generated-test-credential',
    }));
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
