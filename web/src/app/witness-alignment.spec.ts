import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { displayFixture } from './capture-display.fixture';
import { ApiClient, ProjectPayload } from './api-client';
import { alignWitness, decodeWitnessText, maxWitnessBytes, witnessPage } from './witness-alignment';
import { WitnessAlignmentPanel } from './witness-alignment-panel';
import { provideWorkspaceTestAccess, TEST_WORKSPACE_OWNER } from './workspace-testing.fixture.spec';
import type { WorkspaceAccess, WorkspaceAccessState } from './workspace-access-types';

describe('reference text and monotone witness alignment', () => {
  const encode = (value: string) => new TextEncoder().encode(value).buffer as ArrayBuffer;

  it('reads UTF-8 line endings while preserving spaces, internal empty rows and the original Unicode text', () => {
    expect(decodeWitnessText(encode('\ufeff  ἀ , \r\n\r\nβ\rσ\n'))).toEqual(['  ἀ , ', '', 'β', 'σ']);
    expect(() => decodeWitnessText(new Uint8Array([0xc0, 0x80]).buffer)).toThrowError(/UTF-8/);
    expect(() => decodeWitnessText(encode('α\0β'))).toThrowError(/plain text/);
    expect(() => decodeWitnessText(encode(' \n\t'))).toThrowError(/nonblank/);
    expect(() => decodeWitnessText(new ArrayBuffer(maxWitnessBytes + 1))).toThrowError(/64 KiB/);
    expect(() => decodeWitnessText(encode('α\n'.repeat(257)))).toThrowError(/256 reference lines/);
    expect(() => decodeWitnessText(encode('α'.repeat(2049)))).toThrowError(/2,048/);
  });

  it('pairs canonical equivalents and keeps accents, case, punctuation and whitespace significant', () => {
    const result = alignWitness(['ἀ', 'Β', 'γ.', 'δ', ' ε', '', '   '], ['ἀ', 'β', 'γ', 'δ́', 'ε', '', '   ']);
    expect(result.paired).toBe(1);
    expect(result.reference.map(row => row.pair)).toEqual([0, null, null, null, null, null, null]);
    expect(result.saved.map(row => row.candidates)).toEqual([1, 0, 0, 0, 0, 0, 0]);
  });

  it('can resolve ordered repeats while withholding positions that have multiple valid monotone choices', () => {
    const left = ['first', 'repeat', 'repeat', 'last', 'absent'];
    const unresolved = alignWitness(left, ['first', 'repeat', 'last', null]);
    expect(unresolved.reference).toEqual([
      { pair: 0, candidates: 1 }, { pair: null, candidates: 1 }, { pair: null, candidates: 1 },
      { pair: 2, candidates: 1 }, { pair: null, candidates: 0 },
    ]);
    expect(unresolved.saved[1]).toEqual({ pair: null, candidates: 2 });
    const resolved = alignWitness(left, ['first', 'repeat', 'repeat', 'last']);
    expect(resolved.reference.map(row => row.pair)).toEqual([0, 1, 2, 3, null]);
    expect(alignWitness(['a', 'b'], ['b', 'a']).paired).toBe(0);
  });

  it('identifies exactly the pairs present in every optimal alignment for all binary sequences through four rows', () => {
    const samples: string[][] = [[]];
    for (let length = 1; length <= 4; length++) {
      for (let mask = 0; mask < 2 ** length; mask++)
        samples.push(Array.from({ length }, (_, i) => mask & 2 ** i ? 'a' : 'b'));
    }
    for (const left of samples) {
      for (const right of samples) {
        const longest: string[][] = [];
        let length = -1;
        function enumerate(prefix: string[], first: number, second: number): void {
          if (prefix.length > length) { length = prefix.length; longest.length = 0; }
          if (prefix.length === length) longest.push(prefix);
          for (let i = first; i < left.length; i++)
            for (let j = second; j < right.length; j++)
              if (left[i] === right[j]) enumerate([...prefix, `${i},${j}`], i + 1, j + 1);
        }
        enumerate([], 0, 0);
        const every = longest[0].filter(pair => longest.every(chain => chain.includes(pair)));
        const some = [...new Set(longest.flat())];
        const result = alignWitness(left, right);
        expect(result.reference.flatMap(({ pair }, i) => pair === null ? [] : [`${i},${pair}`])).toEqual(every);
        expect(result.reference.map(row => row.candidates)).toEqual(left.map((_, i) => some.filter(pair => pair.startsWith(`${i},`)).length));
      }
    }
  });
});

function witnessFixture() {
  const display = displayFixture('col1', 'surf1', { sourceWidth: 50, sourceHeight: 40, recordedChecksumStatus: 'verified',
    recordedSourceChecksum: { algorithm: 'sha256', digest: 'a'.repeat(64) } });
  const imageChecksum = { ...display.observedSourceChecksum };
  const shape = (id: string, regionId: string, left: number, frameRef = display.sourceFrameRef) => ({
    id, frameRef, regionId,
    polygon: [{ x: left, y: 3 }, { x: left + 8, y: 3 }, { x: left + 8, y: 12 }, { x: left, y: 12 }], baseline: [],
  });
  const page: ProjectPayload = { id: 'col1', name: 'generated', version: 42, objects: [{ id: 'obj1', surfaces: [{
    id: 'surf1', kind: 'page', captures: [{ id: display.captureId, frame: { imageRef: display.sourceFrameRef, imageChecksum } }],
    regions: [{ id: 'reg-right', readingOrderIndex: 2 }, { id: 'reg-left', readingOrderIndex: 1 }],
    lines: [shape('ln-second', 'reg-right', 20), { ...shape('ln-first', 'reg-left', 10), diplomaticRevisionId: 'current-l1' },
      shape('ln-other', 'reg-left', 5, 'other-frame')],
    revisions: [
      { id: 'current-l1', scopeId: 'ln-first', layer: 'l1Diplomatic', text: 'ἀλφα', author: { isModel: false } },
      { id: 'old-l1', scopeId: 'ln-first', layer: 'l1Diplomatic', text: 'other', author: { isModel: false } },
      { id: 'new-raw', scopeId: 'ln-first', layer: 'l0RawRecognition', text: 'β', createdAt: '2026-12-06T01:00:00.0050002-06:00', author: { isModel: true, modelIdentity: 'saved-model@v1' } },
      { id: 'old-raw', scopeId: 'ln-first', layer: 'l0RawRecognition', text: 'γ', createdAt: '2026-12-06T07:00:00.0050001Z', author: { isModel: true, modelIdentity: 'saved-model@v1' } },
      { id: 'off-frame', scopeId: 'ln-other', layer: 'l0RawRecognition', text: 'δ', createdAt: '2026-12-06T00:00:00Z', author: { isModel: true, modelIdentity: 'off-frame' } },
    ],
  }] }] };
  return { display, page };
}

describe('reading tracks on a verified capture', () => {
  it('selects the declared L1 and latest exact L0 model reading in saved physical order', () => {
    const { display, page } = witnessFixture();
    const { lines, tracks } = witnessPage(page, display);
    expect(lines).toEqual([{ id: 'ln-first', crop: '6 0 16 16' }, { id: 'ln-second', crop: '16 0 16 16' }]);
    expect(tracks).toEqual([
      { label: 'Diplomatic (L1)', readings: ['ἀλφα', null] }, { label: 'OCR (L0) · saved-model@v1', readings: ['β', null] },
    ]);
  });

  it('refuses unrelated frames and source bytes and treats an ambiguous diplomatic identity as missing', () => {
    const { display, page } = witnessFixture();
    expect(() => witnessPage(page, { ...display, sourceFrameRef: 'other-frame' })).toThrowError(/verified capture/);
    expect(() => witnessPage(page, { ...display, observedSourceChecksum: { algorithm: 'sha256', digest: '0'.repeat(64) } }))
      .toThrowError(/verified capture/);
    page.objects[0].surfaces[0].revisions!.push({ ...page.objects[0].surfaces[0].revisions![0] });
    expect(witnessPage(page, display).tracks[0].readings).toEqual([null, null]);
  });
});

describe('read-only witness alignment panel', () => {
  function setup() {
    const { display, page } = witnessFixture();
    const stored = new Subject<ProjectPayload>();
    const api = { loadProjectFresh: jasmine.createSpy('current page').and.returnValue(stored) };
    let state: WorkspaceAccessState = { status: 'active', generation: 1, reason: 'generated reader',
      principal: { ...TEST_WORKSPACE_OWNER, mode: 'account', role: 'Reader' } };
    const listeners = new Set<(value: WorkspaceAccessState) => void>();
    const access: WorkspaceAccess = {
      state: () => state, isActive: () => state.status === 'active',
      capture: () => state.status !== 'active' ? null : { credential: 'generated', projectId: page.id, generation: 1,
        current: () => state.status === 'active' },
      subscribe: listener => { listeners.add(listener); listener(state); return () => listeners.delete(listener); },
      owner: () => TEST_WORKSPACE_OWNER, projectId: () => page.id, retry: () => {},
    };
    TestBed.configureTestingModule({ imports: [WitnessAlignmentPanel], providers: [
      { provide: ApiClient, useValue: api }, provideWorkspaceTestAccess({ access }),
    ] });
    const fixture = TestBed.createComponent(WitnessAlignmentPanel);
    fixture.componentRef.setInput('display', display);
    fixture.componentRef.setInput('imageUrl', 'blob:generated-verified-image');
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    root.querySelector('details')!.open = true;
    const choose = async (file: File) => {
      const target = root.querySelector<HTMLInputElement>('input[type=file]')!;
      const data = new DataTransfer(); data.items.add(file); target.files = data.files;
      await (fixture.componentInstance as any).chooseFile({ target } as unknown as Event);
      fixture.detectChanges();
    };
    const revoke = () => {
      state = { status: 'denied', generation: 2, reason: 'generated removal', principal: null };
      listeners.forEach(listener => listener(state));
      fixture.detectChanges();
    };
    const preview = () => root.querySelector<HTMLButtonElement>('input + button, label + button')!.click();
    return { fixture, root, api, display, page, stored, choose, preview, revoke };
  }

  it('reads the local file by choice, fetches one scoped page and on demand crops the matching stable line from the displayed image', async () => {
    const t = setup();
    await t.choose(new File(['ἀλφα\nmissing'], 'test.txt'));
    expect(t.api.loadProjectFresh).not.toHaveBeenCalled();
    t.preview();
    expect(t.api.loadProjectFresh).toHaveBeenCalledOnceWith('col1', undefined, 'surf1');
    t.stored.next(t.page); t.stored.complete(); t.fixture.detectChanges();
    expect(t.root.querySelector('[data-witness-summary]')?.textContent?.replace(/\s+/g, ' ')).toContain('Exact pairs 1 · Ambiguous reference lines 0 · Unmatched reference lines 1');
    t.root.querySelector<HTMLButtonElement>('[aria-label="View crop of page line 1"]')!.click(); t.fixture.detectChanges();
    expect(t.root.querySelector('figure')?.getAttribute('data-witness-line-id')).toBe('ln-first');
    expect(t.root.querySelector('figure svg')?.getAttribute('viewBox')).toBe('6 0 16 16');
    expect(t.root.querySelector('figure image')?.getAttribute('href')).toBe('blob:generated-verified-image');
    expect(t.api.loadProjectFresh).toHaveBeenCalledTimes(1);
    const choice = t.root.querySelector('select')!;
    choice.value = '1'; choice.dispatchEvent(new Event('change')); t.fixture.detectChanges();
    expect(t.root.querySelector('figure')).toBeNull();
    expect(t.root.querySelector('[data-witness-summary]')?.textContent).toContain('Exact pairs 0');
    t.fixture.componentRef.setInput('display', { ...t.display, derivativeId: 'e'.repeat(64) }); t.fixture.detectChanges();
    expect(t.root.querySelector('[data-witness-summary]')).toBeNull();
    expect(t.root.textContent).not.toContain('ἀλφα');
  });

  it('clears pending reference and preview evidence when reader access ends', async () => {
    const t = setup();
    await t.choose(new File(['ἀλφα'], 'test.txt'));
    t.preview();
    t.revoke();
    t.stored.next(t.page); t.stored.complete(); t.fixture.detectChanges();
    const protectedView = t.root.querySelector('details')!;
    expect(protectedView.hidden).toBeTrue();
    expect(protectedView.inert).toBeTrue();
    expect(t.root.querySelector('[data-witness-summary]')).toBeNull();
    t.preview();
    expect(t.api.loadProjectFresh).toHaveBeenCalledTimes(1);
  });

  it('requires explicit close matching and clears its proposal and crop after access ends', async () => {
    const t = setup();
    t.page.objects[0].surfaces[0].revisions![0].text = 'κελευσον με ἐλθειν προς σε';
    await t.choose(new File(['κελευσον με ελθειν προς σα'], 'test.txt'));
    t.preview();
    t.stored.next(t.page); t.stored.complete(); t.fixture.detectChanges();
    const option = t.root.querySelector<HTMLInputElement>('.close-option input')!;
    expect(option.checked).toBeFalse();
    expect(t.root.querySelector('[data-witness-state="approximate"]')).toBeNull();
    option.click(); t.fixture.detectChanges();
    const row = t.root.querySelector<HTMLElement>('[data-witness-state="approximate"]')!;
    expect(row.textContent).toContain('Possible match');
    expect(row.textContent).toContain('κελευσον με ελθειν προς σα');
    expect(row.textContent).toContain('κελευσον με ἐλθειν προς σε');
    row.querySelector('button')!.click(); t.fixture.detectChanges();
    expect(t.root.querySelector('figure')?.getAttribute('data-witness-line-id')).toBe('ln-first');
    expect(t.api.loadProjectFresh).toHaveBeenCalledTimes(1);
    t.revoke();
    expect(t.root.querySelector('[data-witness-state="approximate"]')).toBeNull();
    expect(t.root.querySelector('figure')).toBeNull();
  });
});
