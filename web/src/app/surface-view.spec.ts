import { provideWorkspaceTestAccess, readOwnedDraft, TEST_WORKSPACE_OWNER } from './workspace-testing.fixture.spec';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { NEVER, of, Subject, throwError } from 'rxjs';
import { ApiClient, DiplomaticExport, ProjectPayload, RecognitionModelInfo } from './api-client';
import type { NewTestamentIdentification } from './api-client';
import { setApiKey } from './auth';
import { LineEditor } from './line-editor';
import { SurfaceView } from './surface-view';
import type { WorkspaceAccess, WorkspaceAccessState } from './workspace-access-types';

describe('SurfaceView native AI save refresh', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());

  type Layout = Pick<ProjectPayload['objects'][number]['surfaces'][number], 'lines' | 'regions'> & { text: string };
  type QueueEntry = { lineId: string; emptyOutput: boolean; meanConfidence: number | null };

  function setup(models: RecognitionModelInfo[] = [], initialLineIds = ['ln-first', 'ln-second'],
    initialLayout?: Layout, access?: WorkspaceAccess, initialQueue: QueueEntry[] = []) {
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
      diplomaticExport: jasmine.createSpy('diplomaticExport').and.callFake(() => of({
        text: layout?.text ?? (lineIds.length === 0 ? '' : 'αβ\nζη'),
        lossReport: { format: 'text', contractVersion: 'fixture', entries: [] },
      })),
      reviewQueue: jasmine.createSpy('reviewQueue').and.returnValue(of(initialQueue)),
      models: () => of(models), profileReport: () => of({ profile: 'fixture', version: '1', surfaces: [] }),
      reviewFusedLines: jasmine.createSpy('reviewFusedLines').and.returnValue(fusedReview),
      detectLayout: jasmine.createSpy('detectLayout').and.returnValue(detectedLayout),
      captureDisplayPreview: () => NEVER,
      standardPageLayout: jasmine.createSpy('standardPageLayout'),
      forWorkspaceRequest: jasmine.createSpy('forWorkspaceRequest'),
      recognizeSurface: jasmine.createSpy('recognizeSurface').and.returnValue(of({ lines: 1, skipped: 0, reviewQueue: [] })),
      identifyNewTestament: jasmine.createSpy('identifyNewTestament'),
      saveProjectGntReference: jasmine.createSpy('saveProjectGntReference'),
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

  it('initializes from the exact surface and uses the owning object count for PAGE attachment', () => {
    const s = setup([], []);
    const surface = s.fixture.componentInstance;
    expect(s.api.loadProjectFresh).toHaveBeenCalledOnceWith('col-fixture', undefined, 'surf-fixture');

    const read = (surfaceCount?: number, attachment?: string) => {
      s.api.loadProjectFresh.and.returnValue(of({ id: 'col-fixture', name: 'fixture', objects: [{
        id: 'obj-fixture', surfaceCount, metadata: attachment ? { 'page:sourceSha256': attachment } : {}, surfaces: [{
          id: 'surf-fixture', kind: 'page', lines: [], regions: [], captures: [{ id: 'cap-fixture' }],
          externalRefs: { 'upload:filename': 'source.png' },
        }],
      }] }));
      surface['loadSurface']();
      return surface['pageImportSource']();
    };

    expect(read(2)).toBeNull();
    expect(read(1, 'a'.repeat(64))).toBeNull();
    expect(read(1)).toBe('source.png');
    expect(read()).toBe('source.png');
  });

  it('refreshes the registered PAGE filename from the saved layout without another read', () => {
    const s = setup([], []);
    const surface = s.fixture.componentInstance;
    showCapture(s);
    surface['detectLayout']('automatic-columns');

    s.api.loadProjectFresh.and.returnValue(of({
      id: 'col-fixture', name: 'fixture', registeredPageLayoutFilename: 'source.png',
      objects: [{ id: 'obj-fixture', surfaces: [{ id: 'surf-fixture', kind: 'page', captures: [{ id: 'cap-fixture' }],
        regions: [{ id: 'reg-fixture' }], lines: [nativeLine('ln-first', 'reg-fixture')] }] }],
    }));
    s.detectedLayout.next({ lineCount: 1, method: 'fixture-three-columns' });
    s.detectedLayout.complete();

    expect(s.api.loadProjectFresh).toHaveBeenCalledTimes(2);
    expect(s.api.loadProjectFresh.calls.mostRecent().args[2]).toBe('surf-fixture');
    expect(surface['registeredPageLayoutFilename']()).toBe('source.png');
    expect(s.api.standardPageLayout).not.toHaveBeenCalled();
  });

  it('shows registered PAGE download only for the confirmed primary name and sends no request until clicked', () => {
    setApiKey('fixture-page-reader');
    const s = setup([], ['ln-first']);
    const surface = s.fixture.componentInstance;
    const filename = 'ἄν + 24.png';
    const quick = () => [...(s.fixture.nativeElement as HTMLElement).querySelectorAll('button')]
      .find(button => button.textContent?.trim() === `Download PAGE XML using ${filename}`);
    const read = (suggestion: string | null) => {
      s.api.loadProjectFresh.and.returnValue(of({
        id: 'col-fixture', name: 'fixture', registeredPageLayoutFilename: suggestion, objects: [{
          id: 'obj-fixture', surfaces: [{
            id: 'surf-fixture', kind: 'page', lines: [nativeLine('ln-first', 'reg-fixture')], regions: [{ id: 'reg-fixture' }],
            captures: [{ id: 'cap-fixture', frame: { imageRef: 'cap-fixture' } },
              { id: 'cap-alternate', frame: { imageRef: 'cap-alternate' } }],
            externalRefs: { 'upload:filename': filename },
          }],
        }],
      }));
      surface['loadSurface'](); s.fixture.detectChanges();
    };

    read(null);
    expect(quick()).toBeUndefined();
    read(filename);
    expect(quick()).toBeDefined();
    expect(s.api.standardPageLayout).not.toHaveBeenCalled();
    const receipt = new Subject<string>();
    s.api.standardPageLayout.and.returnValue(receipt);
    quick()!.click();
    expect(s.api.standardPageLayout).toHaveBeenCalledOnceWith(
      'col-fixture', 'surf-fixture', 'cap-fixture', 'cap-fixture', filename, 'fixture-page-reader', true);
    receipt.error({ status: 412 });
    s.fixture.detectChanges();
    expect(quick()).toBeUndefined();
    expect(s.fixture.nativeElement.textContent).toContain('Use the receiving image name for PAGE export');

    read(filename);
    surface['onCapture']({ target: { value: '1' } } as unknown as Event);
    s.fixture.detectChanges();
    expect(quick()).toBeUndefined();
    expect(s.api.standardPageLayout).toHaveBeenCalledTimes(1);
    setApiKey('');
  });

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

  it('refreshes confirmed text rows and selects their exact identities after a concurrent reordering', () => {
    const s = setup([], [], twoRegions(false));
    const editor = s.fixture.debugElement.query(By.directive(LineEditor)).componentInstance as LineEditor;
    const older = new Subject<DiplomaticExport>();
    const newer = new Subject<DiplomaticExport>();
    s.api.diplomaticExport.and.returnValues(older, newer);
    editor.diplomaticReconciled.emit('ln-first');
    editor.diplomaticReconciled.emit('ln-first');
    const lossReport = { format: 'text', contractVersion: 'fixture', entries: [] };
    newer.next({ text: 'ζη\nαβ\nν', lossReport, rows: [{ lineId: 'ln-second', text: 'ζη' }, { lineId: 'ln-first', text: 'αβ\nν' }] });
    older.next({ text: 'αβ\nζη', lossReport, rows: [{ lineId: 'ln-first', text: 'αβ' }, { lineId: 'ln-second', text: 'ζη' }] });
    s.fixture.detectChanges();
    const [first, second] = diplomaticRows(s);
    expect(diplomaticRows(s).map(row => row.textContent)).toEqual(['ζη', 'αβ\nν']);
    expect(first.getAttribute('dir')).toBe('rtl');
    expect(second.classList.contains('vertical')).toBeTrue();
    first.click(); s.fixture.detectChanges();
    expect(s.fixture.componentInstance.currentLineId()).toBe('ln-second');
    second.click(); s.fixture.detectChanges();
    expect(s.fixture.componentInstance.currentLineId()).toBe('ln-first');
  });

  it('keeps the mounted rows when an older server replies to a save with unbound plain text', () => {
    const s = setup([], [], twoRegions(false));
    const editor = s.fixture.debugElement.query(By.directive(LineEditor)).componentInstance as LineEditor;
    s.api.diplomaticExport.and.returnValue(of({ text: 'unbound\ntext', lossReport: { format: 'text', contractVersion: 'fixture', entries: [] } }));
    editor.diplomaticReconciled.emit('ln-first'); s.fixture.detectChanges();
    expect(diplomaticRows(s).map(row => row.textContent)).toEqual(['αβ', 'ζη']);
  });

  function rankedReviewEntries() {
    return Array.from({ length: 24 }, (_, rank) => ({ lineId: `ln-${rank + 1}`, emptyOutput: rank === 0, meanConfidence: rank / 24 }));
  }

  function queueButtons(s: ReturnType<typeof setup>): HTMLButtonElement[] {
    return [...(s.fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('ul[aria-label="OCR review queue"] button')];
  }

  it('preserves the first ten ranks by default and opens any persisted rank without rereading', () => {
    const ranks = rankedReviewEntries();
    const s = setup([], ranks.map(entry => entry.lineId), undefined, undefined, ranks);
    expect(queueButtons(s).map(button => button.textContent?.trim())).toEqual(ranks.slice(0, 10).map(entry => entry.lineId));
    s.click(':scope', 'Show all 24 review candidates');
    expect(queueButtons(s).map(button => button.textContent?.trim())).toEqual(ranks.map(entry => entry.lineId));
    queueButtons(s)[23].click(); s.fixture.detectChanges();
    expect(s.fixture.componentInstance.currentLineId()).toBe(ranks[23].lineId);
    s.click(':scope', 'Show first 10 review candidates');
    expect(queueButtons(s).length).toBe(10);
    expect(s.api.reviewQueue).toHaveBeenCalledOnceWith('col-fixture', 'surf-fixture');
  });

  it('filters by confirmed saved diplomatic text and preserves the original OCR ranking', () => {
    const ranks = rankedReviewEntries();
    const s = setup([], ranks.map(entry => entry.lineId), undefined, undefined, ranks);
    s.fixture.componentRef.setInput('focusLineId', ranks[0].lineId);
    s.fixture.detectChanges();
    const editor = s.fixture.debugElement.query(By.directive(LineEditor)).componentInstance as LineEditor;
    const visible = () => queueButtons(s).map(button => button.textContent?.trim());
    const lossReport = { format: 'text', contractVersion: 'fixture', entries: [] };
    const savedExample = {
      text: '', lossReport,
      rows: ranks.map((entry, index) => ({ lineId: entry.lineId, text: '', hasSavedText: index % 2 === 1 })),
    };
    const refresh = new Subject<DiplomaticExport>();
    s.api.diplomaticExport.and.returnValues(of(savedExample), refresh);
    editor.diplomaticReconciled.emit(ranks[0].lineId);
    s.fixture.detectChanges();
    const labels = s.fixture.nativeElement.querySelectorAll('label') as NodeListOf<HTMLLabelElement>;
    const filterLabel = [...labels].find(label => label.textContent?.includes('Only lines without saved diplomatic text'));
    const toggle = filterLabel!.querySelector('input')!;
    const pending = ranks.filter((_, index) => index % 2 === 0).map(entry => entry.lineId);

    toggle.click(); s.fixture.detectChanges();
    expect(visible()).toEqual(pending.slice(0, 10));
    s.click(':scope', 'Show all 12 review candidates');
    expect(visible()).toEqual(pending);
    editor.diplomaticReconciled.emit(ranks[0].lineId);
    s.fixture.detectChanges();
    expect(visible()).toEqual(pending);
    refresh.next({ ...savedExample, rows: savedExample.rows.map((row, index) => index === 0
      ? { ...row, hasSavedText: true } : row) });
    refresh.complete(); s.fixture.detectChanges();
    expect(visible()).toEqual(pending.slice(1));
    toggle.click(); s.fixture.detectChanges();
    expect(visible()).toEqual(ranks.map(entry => entry.lineId));
    expect(s.api.reviewQueue).toHaveBeenCalledTimes(1);
  });

  it('advances in the opted-in review order after the confirmed current row leaves the filtered queue', () => {
    const storedOrder = ['ln-first', 'ln-second', 'ln-third', 'ln-fourth'];
    const rankOrder = ['ln-first', 'ln-third', 'ln-fourth', 'ln-second'];
    const s = setup([], storedOrder, undefined, undefined,
      rankOrder.map((lineId, rank) => ({ lineId, meanConfidence: rank / 4, emptyOutput: false })));
    const editor = s.fixture.debugElement.query(By.directive(LineEditor)).componentInstance as LineEditor;
    const root = s.fixture.nativeElement as HTMLElement;
    const inputFor = (labelText: string) => [...root.querySelectorAll('label')]
      .find(label => label.textContent?.includes(labelText))!.querySelector('input')!;
    const overview = (currentSaved: boolean): DiplomaticExport => ({
      text: '', lossReport: { format: 'text', contractVersion: 'fixture', entries: [] },
      rows: storedOrder.map(lineId => ({ lineId, text: '', hasSavedText: lineId === 'ln-third' || (currentSaved && lineId === 'ln-first') })),
    });
    s.api.diplomaticExport.and.returnValues(of(overview(false)), of(overview(true)));
    editor.diplomaticReconciled.emit('ln-first');
    s.fixture.detectChanges();
    expect(editor.nextLineId()).toBe('ln-second');
    inputFor('Only lines without saved diplomatic text').click();
    inputFor('Navigate in OCR review order').click();
    s.fixture.detectChanges();
    expect(editor.nextLineId()).toBe('ln-fourth');

    editor.diplomaticReconciled.emit('ln-first');
    s.fixture.detectChanges();
    expect(queueButtons(s).map(button => button.textContent?.trim())).toEqual(['ln-fourth', 'ln-second']);
    editor.saveAndAdvanceConfirmed.emit({ lineId: 'ln-first', nextLineId: 'ln-second' });
    expect(s.fixture.componentInstance.currentLineId()).toBe('ln-first');
    editor.saveAndAdvanceConfirmed.emit({ lineId: 'ln-first', nextLineId: 'ln-fourth' });
    s.fixture.detectChanges();
    expect(s.fixture.componentInstance.currentLineId()).toBe('ln-fourth');
    expect(editor.nextLineId()).toBe('ln-second');
  });

  it('requires the complete read after recognition, keeps the preview on failure and retries', () => {
    const ranks = rankedReviewEntries();
    const s = setup([{ name: 'generated' } as RecognitionModelInfo], ranks.map(entry => entry.lineId));
    s.api.recognizeSurface.and.returnValue(of({ lines: 24, skipped: 0, reviewQueue: ranks.slice(0, 20) }));
    s.api.reviewQueue.and.returnValues(throwError(() => ({ status: 500 })), of(ranks));
    s.click(':scope', 'Recognize surface (L0)');
    s.click(':scope', 'Load complete review queue');
    expect(s.fixture.nativeElement.textContent).toContain('The complete review queue could not be loaded.');
    expect(queueButtons(s).length).toBe(10);
    s.click(':scope', 'Load complete review queue');
    expect(queueButtons(s).map(button => button.textContent?.trim())).toEqual(ranks.map(entry => entry.lineId));
    expect(s.api.recognizeSurface).toHaveBeenCalledTimes(1);
    expect(s.api.reviewQueue).toHaveBeenCalledTimes(3);
  });

  it('discards a previously requested complete queue when a new recognition replaces its preview', () => {
    const ranks = rankedReviewEntries();
    const s = setup([{ name: 'generated' } as RecognitionModelInfo], ranks.map(entry => entry.lineId));
    const previous = new Subject<QueueEntry[]>();
    s.api.recognizeSurface.and.returnValues(of({ lines: 24, skipped: 0, reviewQueue: ranks.slice(0, 20) }),
      of({ lines: 24, skipped: 0, reviewQueue: [...ranks].reverse().slice(0, 20) }));
    s.api.reviewQueue.and.returnValue(previous);
    s.click(':scope', 'Recognize surface (L0)');
    s.click(':scope', 'Load complete review queue');
    s.click(':scope', 'Recognize surface (L0)');
    previous.next(ranks); previous.complete(); s.fixture.detectChanges();
    expect(queueButtons(s).map(button => button.textContent?.trim())).toEqual([...ranks].reverse().slice(0, 10).map(entry => entry.lineId));
    expect(s.button(':scope', 'Load complete review queue')).toBeDefined();
  });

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

  it('uses the requested layer and shows identification and textual variants without changing the saved reading', () => {
    const s = setup();
    const panel = s.fixture.nativeElement.querySelector('.new-testament') as HTMLDetailsElement;
    expect(panel.open).toBeFalse();
    expect(s.api.identifyNewTestament).not.toHaveBeenCalled();
    const select = panel.querySelector('select')!;
    panel.open = true;
    select.value = 'raw';
    select.dispatchEvent(new Event('change'));
    s.api.identifyNewTestament.and.returnValue(of<NewTestamentIdentification>({
      reference: 'Greek New Testament reference', reading: 'raw', hasText: true, analyzedLines: 1, totalLines: 2,
      match: { start: 'John 1:1', end: 'John 1:2', similarity: 0.89, referenceExcerpt: 'Ἐν ἀρχῇ ἦν ὁ λόγος', variants: [
        { kind: 'substitution', observed: 'λόγος', reference: 'θεός', observedStart: 0, observedEnd: 5 },
        { kind: 'addition', observed: 'καὶ', reference: '', observedStart: 6, observedEnd: 9 },
        { kind: 'omission', observed: '', reference: 'ἦν', observedStart: 9, observedEnd: 9 },
      ] },
    }));
    s.click('.new-testament', 'Find passage');
    expect(s.api.identifyNewTestament).toHaveBeenCalledOnceWith('surf-fixture', 'raw');
    expect(panel.textContent).toMatch(/Likely passage\s+John 1:1\s*–\s*John 1:2/);
    expect(panel.textContent).toContain('89% text similarity');
    expect(panel.textContent).toContain('Greek New Testament reference');
    expect(panel.textContent).toContain('Compared 1 of 2 surface lines');
    expect(panel.textContent).toContain('Ἐν ἀρχῇ ἦν ὁ λόγος');
    expect([...panel.querySelectorAll('tbody tr')].map(row => row.textContent!.trim().replace(/\s+/g, ' '))).toEqual([
      jasmine.stringMatching(/substitution\s*λόγος\s*θεός/),
      jasmine.stringMatching(/addition\s*καὶ\s*Absent/),
      jasmine.stringMatching(/omission\s*Absent\s*ἦν/),
    ]);
    expect(s.editorText()).toBe('αβ');
    expect(s.api.appendRevision).not.toHaveBeenCalled();
    expect(s.api.recognizeSurface).not.toHaveBeenCalled();
  });

  it('distinguishes missing diplomatic text from a reading with no reliable passage', () => {
    const s = setup();
    const reading = { reference: 'Greek New Testament reference', reading: 'diplomatic', totalLines: 2, match: null };
    s.api.identifyNewTestament.and.returnValues(of({ ...reading, hasText: false, analyzedLines: 0 }), of({ ...reading, hasText: true, analyzedLines: 2 }));
    s.click('.new-testament', 'Find passage');
    const panel = s.fixture.nativeElement.querySelector('.new-testament') as HTMLDetailsElement;
    expect(s.api.identifyNewTestament).toHaveBeenCalledWith('surf-fixture', 'diplomatic');
    expect(panel.textContent).toContain('The selected layer has no saved text on this surface.');
    s.click('.new-testament', 'Find passage');
    expect(panel.textContent).toContain('No reliable passage match for the selected reading.');
  });

  it('does not show a stale passage response after the selected layer changes', () => {
    const s = setup();
    const pending = new Subject<NewTestamentIdentification>();
    s.api.identifyNewTestament.and.returnValue(pending);
    s.click('.new-testament', 'Find passage');
    expect(s.button('.new-testament', 'Find passage').disabled).toBeTrue();
    const panel = s.fixture.nativeElement.querySelector('.new-testament') as HTMLDetailsElement;
    const select = panel.querySelector('select')!;
    select.value = 'raw';
    select.dispatchEvent(new Event('change'));
    pending.next({ reference: 'Greek New Testament reference', reading: 'diplomatic', hasText: true, analyzedLines: 2, totalLines: 2,
      match: { start: 'John 1:1', end: 'John 1:1', similarity: 1, variants: [] } });
    pending.complete();
    s.fixture.detectChanges();
    expect(s.button('.new-testament', 'Find passage').disabled).toBeFalse();
    expect(panel.textContent).not.toContain('John 1:1');
  });

  async function chooseGnt(s: ReturnType<typeof setup>, file: File, name = 'Controlled GNT') {
    const panel = s.fixture.nativeElement.querySelector('.new-testament') as HTMLElement;
    const base = panel.querySelector('select:has(option[value="custom"])') as HTMLSelectElement;
    base.value = 'custom'; base.dispatchEvent(new Event('change')); s.fixture.detectChanges();
    const edition = panel.querySelector('input[maxlength="200"]') as HTMLInputElement;
    edition.value = name; edition.dispatchEvent(new Event('input'));
    const input = panel.querySelector('input[type="file"]') as HTMLInputElement;
    Object.defineProperty(input, 'files', { configurable: true, value: [file] });
    await (s.fixture.componentInstance as unknown as { loadNewTestamentReference(event: Event): Promise<void> })
      .loadNewTestamentReference({ target: input } as unknown as Event);
    s.fixture.detectChanges();
    return { panel, base, edition };
  }

  it('saves a named project reference and looks up the page without reuploading it', async () => {
    const s = setup();
    const tsv = 'John\t1\t18\tΘεὸν οὐδεὶς ἑώρακε πώποτε\n';
    const { panel } = await chooseGnt(s, new File([tsv], 'comparison.tsv'));
    const gntReference = { name: 'Controlled GNT', sha256: 'fixture-checksum', verseCount: 1 };
    s.api.saveProjectGntReference.and.returnValue(of({ gntReference }));
    s.click('.new-testament', 'Save project GNT base text');
    expect(s.api.saveProjectGntReference).toHaveBeenCalledOnceWith('col-fixture', { name: 'Controlled GNT', tsv }, null);
    expect(panel.textContent).toContain('Project GNT base text: Controlled GNT');
    expect(panel.textContent).not.toContain('comparison.tsv');
    s.api.identifyNewTestament.and.returnValue(of({ reference: 'Controlled GNT', referenceSha256: gntReference.sha256,
      referenceVerses: 1, projectGntReference: gntReference, reading: 'diplomatic', hasText: true,
      analyzedLines: 1, totalLines: 2, match: { start: 'John 1:18', end: 'John 1:18', similarity: 1, variants: [] } }));
    s.click('.new-testament', 'Find passage');
    expect(s.api.identifyNewTestament).toHaveBeenCalledOnceWith('surf-fixture', 'diplomatic');
    expect(panel.textContent).toContain(gntReference.sha256);
    expect(s.editorText()).toBe('αβ');
    expect(s.api.appendRevision).not.toHaveBeenCalled();
  });

  it('refuses oversized and invalid UTF-8 files and requires an edition name before lookup', async () => {
    const s = setup();
    const huge = new File(['x'], 'large.tsv'); Object.defineProperty(huge, 'size', { value: 4 * 1024 * 1024 + 1 });
    const { panel } = await chooseGnt(s, huge);
    expect(panel.textContent).toContain('at most 4 MiB');
    expect(s.button('.new-testament', 'Save project GNT base text').disabled).toBeTrue();
    await chooseGnt(s, new File([new Uint8Array([255])], 'invalid.tsv'));
    expect(s.button('.new-testament', 'Save project GNT base text').disabled).toBeTrue();
    await chooseGnt(s, new File(['John\t1\t1\tλόγος\n'], 'valid.tsv'), '');
    expect(s.button('.new-testament', 'Save project GNT base text').disabled).toBeTrue();
    expect(s.api.saveProjectGntReference).not.toHaveBeenCalled();
  });

  it('discards a pending GNT file load when the reference choice changes', async () => {
    const s = setup();
    let release!: (value: ArrayBuffer) => void;
    const file = new File(['test'], 'stale.tsv');
    spyOn(file, 'arrayBuffer').and.returnValue(new Promise<ArrayBuffer>(resolve => release = resolve));
    const loading = chooseGnt(s, file);
    const panel = s.fixture.nativeElement.querySelector('.new-testament') as HTMLElement;
    const base = panel.querySelector('select:has(option[value="custom"])') as HTMLSelectElement;
    base.value = 'bundled'; base.dispatchEvent(new Event('change'));
    release(new TextEncoder().encode('John\t1\t1\tλόγος\n').buffer);
    await loading;
    expect(panel.textContent).not.toContain('stale.tsv');
    expect(s.button('.new-testament', 'Find passage').disabled).toBeFalse();
  });

  it('clears the custom GNT file and name when the surface changes', async () => {
    const s = setup();
    await chooseGnt(s, new File(['John\t1\t1\tλόγος\n'], 'private-reference.tsv'));
    s.fixture.componentRef.setInput('surfaceId', 'another-surface'); s.fixture.detectChanges();
    const component = s.fixture.componentInstance as unknown as { newTestamentBase(): string; newTestamentReferenceName(): string; newTestamentReferenceFile(): unknown };
    expect(component.newTestamentBase()).toBe('bundled');
    expect(component.newTestamentReferenceName()).toBe('');
    expect(component.newTestamentReferenceFile()).toBeNull();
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
