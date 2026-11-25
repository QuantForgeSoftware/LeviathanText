import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { ApiClient, CaptureDisplayDescriptor } from './api-client';
import { GeometryEditor } from './geometry-editor';
import { displayFixture, GeneratedPngUrl } from './capture-display.fixture';
import { provideWorkspaceTestAccess, TEST_WORKSPACE_OWNER } from './workspace-testing.fixture.spec';
import { GeometryOrderRecoveryStore } from './geometry-order-recovery';
import { GeometryRegionOrderRecoveryStore } from './region-order-recovery';
import { LineGeometryRecoveryStore } from './line-geometry-recovery';
import { LineCreationRecoveryStore } from './line-creation-recovery';
import { LineRestructureRecoveryStore } from './line-restructure-recovery';
import type { LineRestructureRecoverySubmission } from './line-restructure-recovery';

describe('capture-bound existing geometry source context', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());
  function setup(twoLines = false, twoRegions = false, otherFrame = false, mixedSlots = false) {
    const original = { id: 'ln-one', regionId: 'reg-one', frameRef: 'cap1',
      polygon: [{ x: 100, y: 100 }, { x: 200, y: 100 }, { x: 200, y: 140 }, { x: 100, y: 140 }],
      baseline: [{ x: 100, y: 135 }, { x: 200, y: 135 }] };
    const payload = { id: 'col1', name: 'generated only', objects: [{ id: 'obj1', surfaces: [{ id: 'surf1', kind: 'page',
      captures: [{ id: 'cap1' }], lines: [original], regions: [{ id: 'reg-one', frameRef: 'cap1', readingOrderIndex: 0 }] }] }] };
    if (twoLines) payload.objects[0].surfaces[0].lines.push({ ...original, id: 'ln-two', polygon: original.polygon.map(p => ({ x: p.x, y: p.y + 100 })), baseline: original.baseline.map(p => ({ x: p.x, y: p.y + 100 })) });
    if (twoRegions) payload.objects[0].surfaces[0].regions.push({ id: 'reg-two', frameRef: 'cap1', readingOrderIndex: 1 });
    if (otherFrame) {
      payload.objects[0].surfaces[0].captures.push({ id: 'cap2' });
      payload.objects[0].surfaces[0].regions.push({ id: 'reg-other-frame', frameRef: 'cap2', readingOrderIndex: 2 });
    }
    if (mixedSlots) {
      const surface = payload.objects[0].surfaces[0];
      surface.regions[1].readingOrderIndex = 2;
      surface.regions[2].readingOrderIndex = 1;
      surface.lines.splice(1, 0, { ...original, id: 'ln-off-frame', frameRef: 'cap2' });
    }
    const save = new Subject<unknown>();
    const api = { loadProjectFresh: jasmine.createSpy('fresh load').and.callFake(() => of(payload)), loadProject: jasmine.createSpy('load').and.callFake(() => of(payload)), geometryHistory: () => of([]), unplacedLines: () => of([]),
      updateLineGeometry: jasmine.createSpy('legacy geometry').and.returnValue(save),
      updateCaptureLineGeometry: jasmine.createSpy('capture geometry').and.returnValue(save),
      addCaptureLine: jasmine.createSpy('add').and.returnValue(of({})),
      deleteLine: jasmine.createSpy('delete').and.returnValue(of({})),
      splitLine: jasmine.createSpy('split'), mergeLines: jasmine.createSpy('merge'),
      updateCaptureReadingOrder: jasmine.createSpy('regions').and.returnValue(of({})), updateCaptureLineOrder: jasmine.createSpy('lines').and.returnValue(of({})) };
    TestBed.configureTestingModule({ imports: [GeometryEditor], providers: [{ provide: ApiClient, useValue: api }, provideWorkspaceTestAccess({ projectId: 'col1' })] });
    const fixture = TestBed.createComponent(GeometryEditor);
    fixture.componentRef.setInput('projectId', 'col1'); fixture.componentRef.setInput('surfaceId', 'surf1');
    const descriptor = displayFixture('col1', 'surf1', { sourceWidth: 400, sourceHeight: 300, displayWidth: 400, displayHeight: 300, scaleX: 1, scaleY: 1 });
    const display = (value: CaptureDisplayDescriptor | null, url = GeneratedPngUrl) => {
      fixture.componentRef.setInput('display', value); fixture.componentRef.setInput('imageUrl', value ? url : ''); fixture.detectChanges();
      if (value && fixture.nativeElement.querySelector('img')) {
        const image = fixture.nativeElement.querySelector('img') as HTMLImageElement;
        Object.defineProperty(image, 'naturalWidth', { configurable: true, value: value.displayWidth });
        Object.defineProperty(image, 'naturalHeight', { configurable: true, value: value.displayHeight });
        image.dispatchEvent(new Event('load')); fixture.detectChanges();
      }
    };
    display(descriptor);
    const component = fixture.componentInstance as any;
    const move = (dx: number, index = 0) => {
      const svg = fixture.nativeElement.querySelector('svg') as SVGSVGElement;
      if (!jasmine.isSpy(svg.getScreenCTM)) spyOn(svg, 'getScreenCTM').and.returnValue(new DOMMatrix());
      const pointer = (x: number, y: number) => ({ target: { closest: () => svg }, clientX: x, clientY: y }) as unknown as PointerEvent;
      component.onDown(pointer(100, 100), component.lines()[index]); component.onMove(pointer(100 + dx, 100)); component.onUp(); fixture.detectChanges();
    };
    const acknowledgeGeometry = (reply = save) => {
      const [display, lineId, polygon, baseline] = api.updateCaptureLineGeometry.calls.mostRecent().args;
      reply.next({ lineId, frameRef: display.sourceFrameRef, polygon, baseline });
    };
    return { fixture, component, descriptor, display, move, api, save, original, payload, acknowledgeGeometry };
  }

  it('saves an existing draft with its capture identity and exact expected source geometry', async () => {
    const s = setup(); s.move(10); await s.component.saveGeometry();
    expect(s.api.updateLineGeometry).not.toHaveBeenCalled();
    expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1);
    const args = s.api.updateCaptureLineGeometry.calls.mostRecent().args;
    expect(args[0].derivativeId).toBe(s.descriptor.derivativeId); expect(args[1]).toBe('ln-one');
    expect(args[2][0]).toEqual({ x: 110, y: 100 });
    expect(args[4]).toEqual({ polygon: s.original.polygon, baseline: s.original.baseline });
  });

  for (const defect of ['empty body', 'wrong line', 'wrong frame', 'changed polygon', 'reordered baseline']) {
    it(`retains the exact geometry request after a 2xx acknowledgement with ${defect}`, async () => {
      const s = setup(); s.move(10); await s.component.saveGeometry();
      const [, lineId, polygon, baseline, expected] = s.api.updateCaptureLineGeometry.calls.mostRecent().args;
      const reply = { lineId, frameRef: s.descriptor.sourceFrameRef, polygon, baseline };
      const invalid = defect === 'empty body' ? null
        : defect === 'wrong line' ? { ...reply, lineId: 'ln-other' }
        : defect === 'wrong frame' ? { ...reply, frameRef: 'cap2' }
        : defect === 'changed polygon' ? { ...reply, polygon: expected.polygon }
        : { ...reply, baseline: [...baseline].reverse() };
      const reads = s.api.loadProjectFresh.calls.count();
      s.save.next(invalid);
      expect(s.component.unknownOutcome()).toBeTrue();
      expect(s.component.original().get('ln-one').polygon).toEqual(expected.polygon);
      expect(s.component.lines()[0].polygon).toEqual(polygon);
      expect(s.component.unresolvedWrites).toEqual([jasmine.objectContaining({
        line: jasmine.objectContaining({ id: lineId, polygon, baseline }), expected, display: s.descriptor,
      })]);
      await s.component.saveGeometry(); s.component.reset();
      expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1);
      expect(s.api.loadProjectFresh.calls.count()).toBe(reads);
    });
  }

  it('acknowledges exact submitted geometry by value', async () => {
    const s = setup(); s.move(10); await s.component.saveGeometry();
    const [, lineId, polygon, baseline] = s.api.updateCaptureLineGeometry.calls.mostRecent().args;
    s.save.next(structuredClone({ lineId, frameRef: s.descriptor.sourceFrameRef, polygon, baseline }));
    expect(s.component.unknownOutcome()).toBeFalse();
    expect(s.component.original().get('ln-one').polygon).toEqual(polygon);
    expect(s.component.dirty()).toBeFalse();
  });

  for (const defect of ['wrong scope', 'missing foreign slot', 'moved foreign slot', 'none']) {
    it(`handles a full region order acknowledgement with ${defect}`, async () => {
      const s = setup(true, true, true, true); const pending = new Subject<unknown>();
      s.api.updateCaptureReadingOrder.and.returnValue(pending);
      const expected = ['reg-one', 'reg-other-frame', 'reg-two'];
      const submitted = ['reg-two', 'reg-one'];
      const full = ['reg-two', 'reg-other-frame', 'reg-one'];
      const reads = s.api.loadProjectFresh.calls.count();
      s.component.move('reg-one', 1); await s.component.saveOrder();
      expect(s.api.updateCaptureReadingOrder).toHaveBeenCalledOnceWith(s.descriptor, submitted, expected);
      pending.next({ surfaceId: defect === 'wrong scope' ? 'surf-other' : 'surf1',
        regionIds: defect === 'missing foreign slot' ? submitted
          : defect === 'moved foreign slot' ? [...submitted, 'reg-other-frame'] : full });
      if (defect === 'none') {
        expect(s.component.unknownOutcome()).toBeFalse();
        expect(s.component.loadedSurfaceRegionOrder).toEqual(full);
        expect(s.component.orderDirty()).toBeFalse();
        return;
      }
      expect(s.component.unknownOutcome()).toBeTrue();
      expect(s.component.loadedSurfaceRegionOrder).toEqual(expected);
      expect(s.component.regions().map((region: { id: string }) => region.id)).toEqual(submitted);
      expect(s.component.regionOrderEvidence()).toEqual(jasmine.objectContaining({ expected, submitted }));
      await s.component.saveOrder(); s.component.reset();
      expect(s.api.updateCaptureReadingOrder).toHaveBeenCalledTimes(1);
      expect(s.api.loadProjectFresh.calls.count()).toBe(reads);
    });

    it(`handles a full region line order acknowledgement with ${defect}`, async () => {
      const s = setup(true, true, true, true); const pending = new Subject<unknown>();
      s.api.updateCaptureLineOrder.and.returnValue(pending);
      const expected = ['ln-one', 'ln-off-frame', 'ln-two'];
      const submitted = ['ln-two', 'ln-one'];
      const full = ['ln-two', 'ln-off-frame', 'ln-one'];
      const reads = s.api.loadProjectFresh.calls.count();
      s.component.moveLine('ln-one', 1); await s.component.saveLineOrder();
      expect(s.api.updateCaptureLineOrder).toHaveBeenCalledOnceWith(s.descriptor, 'reg-one', submitted, expected);
      pending.next({ regionId: defect === 'wrong scope' ? 'reg-two' : 'reg-one',
        lineIds: defect === 'missing foreign slot' ? submitted
          : defect === 'moved foreign slot' ? [...submitted, 'ln-off-frame'] : full });
      if (defect === 'none') {
        expect(s.component.unknownOutcome()).toBeFalse();
        expect(s.component.loadedRegionLineIds.get('reg-one')).toEqual(full);
        expect(s.component.lineOrderDirty()).toBeFalse();
        return;
      }
      expect(s.component.unknownOutcome()).toBeTrue();
      expect(s.component.loadedRegionLineIds.get('reg-one')).toEqual(expected);
      expect(s.component.lineOrder()).toEqual(submitted);
      expect(s.component.lineOrderEvidence()).toEqual(jasmine.objectContaining({ regionId: 'reg-one', expected, submitted }));
      await s.component.saveLineOrder(); s.component.reset();
      expect(s.api.updateCaptureLineOrder).toHaveBeenCalledTimes(1);
      expect(s.api.loadProjectFresh.calls.count()).toBe(reads);
    });
  }

  it('retains old draft dimensions and blocks rebinding when same-frame source identity changes', async () => {
    const s = setup(); const initialFreshReads = s.api.loadProjectFresh.calls.count(); s.move(10);
    const changed = { ...s.descriptor, derivativeId: 'e'.repeat(64), sourceWidth: 800, sourceHeight: 600, scaleX: .5, scaleY: .5 };
    s.display(changed, 'blob:generated-replaced');
    expect(s.component.width()).toBe(400); expect(s.component.height()).toBe(300);
    expect(s.component.lines()[0].polygon[0].x).toBe(110); expect(s.component.dirty()).toBeTrue(); expect(s.component.locked()).toBeTrue();
    await s.component.saveGeometry(); expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled(); expect(s.api.updateLineGeometry).not.toHaveBeenCalled();
    s.component.reset(); s.fixture.detectChanges();
    expect(s.component.width()).toBe(800); expect(s.component.height()).toBe(600); expect(s.component.dirty()).toBeFalse();
    expect(s.api.loadProjectFresh).toHaveBeenCalledTimes(initialFreshReads + 1);
  });

  it('retains draft and undo when the same authorized capture returns after the preview is absent', async () => {
    const s = setup(); s.move(10);
    const draft = structuredClone(s.component.lines()), undo = structuredClone(s.component.history());
    const reads = s.api.loadProjectFresh.calls.count();
    const access = s.component.scope.access, state = access.state();
    const active = signal(false);
    spyOn(access, 'isActive').and.callFake(active);
    s.component.onWorkspaceState({ ...state, status: 'suspended', principal: null });
    s.display(null);
    expect(s.component.locked()).toBeTrue();
    s.display({ ...s.descriptor }, 'blob:matching-but-unauthorized');
    await s.component.saveGeometry();
    expect(s.component.locked()).toBeTrue();
    expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled();

    active.set(true);
    s.component.onWorkspaceState(state);
    s.display({ ...s.descriptor, captureId: 'cap2', sourceFrameRef: 'cap2', derivativeId: 'e'.repeat(64) }, 'blob:other-source');
    expect(s.component.locked()).toBeTrue();
    await s.component.saveGeometry();
    expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled();
    expect(s.component.lines()).toEqual(draft);
    expect(s.component.history()).toEqual(undo);

    s.display({ ...s.descriptor }, GeneratedPngUrl);
    expect(s.component.locked()).toBeFalse();
    expect(s.component.lines()).toEqual(draft);
    expect(s.component.history()).toEqual(undo);
    expect(s.component.dirty()).toBeTrue();
    expect(s.api.loadProjectFresh).toHaveBeenCalledTimes(reads);
    expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled();
    expect(s.api.updateLineGeometry).not.toHaveBeenCalled();
    await s.component.saveGeometry();
    expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1);
    expect(s.api.updateCaptureLineGeometry.calls.mostRecent().args[0].derivativeId).toBe(s.descriptor.derivativeId);
    s.fixture.destroy();
  });

  it('an idle changed source drops old undo history before adopting its new frame dimensions', async () => {
    const s = setup(); s.move(10); await s.component.saveGeometry(); s.acknowledgeGeometry(); s.fixture.detectChanges();
    expect(s.component.dirty()).toBeFalse(); expect(s.component.history().length).toBe(1);
    s.display({ ...s.descriptor, derivativeId: 'f'.repeat(64), sourceWidth: 800, sourceHeight: 600, scaleX: .5, scaleY: .5 }, 'blob:generated-new-idle');
    expect(s.component.width()).toBe(800); expect(s.component.history()).toEqual([]);
  });

  it('keeps a no-op local draft blocked without treating equal geometry as rollback', async () => {
    const s = setup(); s.move(10); await s.component.saveGeometry(); s.move(-10); s.save.error({ status: 0 }); s.fixture.detectChanges();
    expect(s.component.lines()[0].polygon[0].x).toBe(100); expect(s.component.dirty()).toBeTrue();
    expect(s.component.selectedDirty()).toBeTrue(); expect(s.component.hasNavigationWork()).toBeTrue();
    await s.component.saveGeometry(); expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1);
    const packet = s.component.unresolvedWrites[0];
    expect(packet.line.polygon[0].x).toBe(110); expect(packet.expected.polygon[0].x).toBe(100);
    expect(packet.display.derivativeId).toBe(s.descriptor.derivativeId);
    expect(s.component.dirty()).toBeTrue(); expect(s.component.hasNavigationWork()).toBeTrue();
  });

  it('does not redispatch a no-op draft after a known geometry refusal', async () => {
    const s = setup(); s.move(10); await s.component.saveGeometry(); s.move(-10); s.save.error({ status: 409 });
    expect(s.component.unknownOutcome()).toBeFalse(); expect(s.component.selectedDirty()).toBeTrue();
    await s.component.saveGeometry();
    expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1); expect(localStorage.length).toBe(1);
    expect(s.component.unresolvedWrites.length).toBe(1);
  });

  it('does not dispatch geometry preparation after the local view-only gate is enabled', async () => {
    const s = setup(); s.move(10);
    let resolve!: (store: LineGeometryRecoveryStore) => void;
    spyOn(s.component, 'loadLineGeometryRecovery').and.returnValue(new Promise<LineGeometryRecoveryStore>(done => { resolve = done; }));
    const saving = s.component.saveGeometry();
    s.fixture.componentRef.setInput('readOnly', true); s.fixture.detectChanges();
    resolve(new LineGeometryRecoveryStore()); await saving;
    expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled(); expect(localStorage.length).toBe(0);
    expect(s.component.savingGeometry()).toBeFalse();
  });

  it('does not dispatch new-line preparation after the local view-only gate is enabled', async () => {
    const s = setup();
    let resolve!: (store: LineCreationRecoveryStore) => void;
    spyOn(s.component, 'loadLineCreationRecovery').and.returnValue(new Promise<LineCreationRecoveryStore>(done => { resolve = done; }));
    const creating = s.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
    s.fixture.componentRef.setInput('readOnly', true); s.fixture.detectChanges();
    resolve(new LineCreationRecoveryStore()); await creating;
    expect(s.api.addCaptureLine).not.toHaveBeenCalled(); expect(localStorage.length).toBe(0);
    expect(s.component.changingStructure()).toBeFalse(); expect(s.component.newLineDraft()).not.toBeNull();
  });

  it('does not dispatch new-line preparation after structural work is blocked', async () => {
    const s = setup();
    let resolve!: (store: LineCreationRecoveryStore) => void;
    spyOn(s.component, 'loadLineCreationRecovery').and.returnValue(new Promise<LineCreationRecoveryStore>(done => { resolve = done; }));
    const creating = s.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
    s.fixture.componentRef.setInput('structureBlocked', true); s.fixture.detectChanges();
    resolve(new LineCreationRecoveryStore()); await creating;
    expect(s.api.addCaptureLine).not.toHaveBeenCalled(); expect(localStorage.length).toBe(0);
    expect(s.component.changingStructure()).toBeFalse(); expect(s.component.newLineDraft()).not.toBeNull();
  });

  it('fences a geometry save that is still preparing when access crosses a boundary', async () => {
    const s = setup(); s.move(10);
    let resolve!: (store: LineGeometryRecoveryStore) => void;
    const loading = new Promise<LineGeometryRecoveryStore>(done => { resolve = done; });
    spyOn(s.component, 'loadLineGeometryRecovery').and.returnValue(loading);
    const saving = s.component.saveGeometry(); expect(s.component.savingGeometry()).toBeTrue();
    const access = s.component.scope.access, state = access.state();
    s.component.onWorkspaceState({ ...state, status: 'suspended', principal: null });
    expect(s.component.savingGeometry()).toBeFalse();
    s.component.onWorkspaceState(state);
    resolve(new LineGeometryRecoveryStore()); await saving;
    expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled(); expect(localStorage.length).toBe(0);
    expect(s.component.savingGeometry()).toBeFalse(); expect(s.component.lines()[0].polygon[0].x).toBe(110);
  });

  it('does not let a stale preparation clear a newer single-flight geometry save', async () => {
    const s = setup(); s.move(10);
    let resolveA!: (store: LineGeometryRecoveryStore) => void;
    let resolveB!: (store: LineGeometryRecoveryStore) => void;
    const a = new Promise<LineGeometryRecoveryStore>(done => { resolveA = done; });
    const b = new Promise<LineGeometryRecoveryStore>(done => { resolveB = done; });
    spyOn(s.component, 'loadLineGeometryRecovery').and.returnValues(a, b);
    const first = s.component.saveGeometry();
    const access = s.component.scope.access, state = access.state();
    s.component.onWorkspaceState({ ...state, status: 'suspended', principal: null });
    s.component.onWorkspaceState(state);
    s.display(s.descriptor);
    const second = s.component.saveGeometry(); resolveB(new LineGeometryRecoveryStore()); await second;
    expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1); expect(s.component.savingGeometry()).toBeTrue();
    resolveA(new LineGeometryRecoveryStore()); await first;
    expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1); expect(s.component.savingGeometry()).toBeTrue();
    s.acknowledgeGeometry(); expect(s.component.savingGeometry()).toBeFalse(); expect(s.component.unknownOutcome()).toBeFalse();
  });

  it('does not dispatch an old-frame geometry save when the display changes during preparation', async () => {
    const s = setup(); s.move(10);
    let resolve!: (store: LineGeometryRecoveryStore) => void;
    spyOn(s.component, 'loadLineGeometryRecovery').and.returnValue(new Promise<LineGeometryRecoveryStore>(done => { resolve = done; }));
    const saving = s.component.saveGeometry();
    s.display({ ...s.descriptor, captureId: 'cap2', sourceFrameRef: 'cap2', derivativeId: 'e'.repeat(64), sourceWidth: 800, sourceHeight: 600 });
    resolve(new LineGeometryRecoveryStore()); await saving;
    expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled(); expect(s.component.savingGeometry()).toBeFalse();
    expect(s.component.lines()[0].polygon[0].x).toBe(110);
  });

  it('treats observable completion without an exact geometry response as unknown', async () => {
    const s = setup(); s.move(10); await s.component.saveGeometry(); s.save.complete();
    expect(s.component.unknownOutcome()).toBeTrue(); expect(s.component.savingGeometry()).toBeFalse();
    expect(s.component.unresolvedWrites.length).toBe(1); expect(localStorage.length).toBe(1);
    await s.component.saveGeometry(); s.component.reset();
    expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1);
  });

  it('makes recovered geometry evidence reachable for an unplaced line without rendering resize handles', async () => {
    const s = setup();
    const empty = { ...s.original, polygon: [], baseline: [] };
    s.component.lines.set([empty]); s.component.original.set(new Map([['ln-one', empty]]));
    s.component.unplaced.set([{ lineId: 'ln-one', order: 0, referenceText: 'unplaced generated line' }]);
    const submitted = { polygon: [{ x: 10, y: 20 }, { x: 30, y: 20 }, { x: 30, y: 40 }], baseline: [{ x: 10, y: 40 }, { x: 30, y: 40 }] };
    const store = new LineGeometryRecoveryStore(localStorage);
    expect(store.prepare(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'ln-one', 'reg-one')!, submitted,
      { polygon: [], baseline: [] }, () => 'unplaced-evidence').ok).toBeTrue();
    await s.component.loadLineGeometryRecovery();
    s.component.selectUnplaced('ln-one'); await s.fixture.whenStable(); s.fixture.detectChanges();
    expect(s.component.selectedId()).toBe('ln-one'); expect(s.component.recoveredLineGeometry().length).toBe(1);
    expect(s.fixture.nativeElement.querySelector('[data-recovered-line-geometry-evidence]')).not.toBeNull();
    expect(s.fixture.nativeElement.querySelectorAll('svg circle.handle').length).toBe(0);
    expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled();
  });

  it('keeps an acknowledgement-preservation warning visible after the evidence refresh', async () => {
    const s = setup(); const pending = new Subject<unknown>(); s.api.updateCaptureLineGeometry.and.returnValue(pending);
    await s.component.loadLineGeometryRecovery();
    const real = Storage.prototype.setItem; let writes = 0;
    spyOn(Storage.prototype, 'setItem').and.callFake(function(this: Storage, key, value) {
      if (++writes === 1) real.call(this, key, value); else throw new Error('generated acknowledgement quota');
    });
    s.move(10); await s.component.saveGeometry();
    expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1);
    s.acknowledgeGeometry(pending); await s.fixture.whenStable(); s.fixture.detectChanges();
    expect(s.component.unknownOutcome()).toBeFalse(); expect(localStorage.length).toBe(1);
    expect(s.component.lineGeometryRecoveryStatus()).toContain('acknowledgement could not be preserved');
    expect(s.fixture.nativeElement.textContent).toContain('acknowledgement could not be preserved');
  });

  it('preserves the saved acknowledgement warning when evidence inspection also fails', async () => {
    const s = setup(); const pending = new Subject<unknown>(); s.api.updateCaptureLineGeometry.and.returnValue(pending);
    const store = await s.component.loadLineGeometryRecovery();
    s.move(10); await s.component.saveGeometry();
    spyOn(store, 'inspect').and.throwError('generated inspection fault');
    s.acknowledgeGeometry(pending); await s.fixture.whenStable();
    expect(s.component.unknownOutcome()).toBeFalse();
    expect(s.component.lineGeometryRecoveryStatus()).toContain('acknowledgement could not be preserved');
  });

  it('requires a successful current read before discarding a definitively refused save', async () => {
    const s = setup(); s.move(10); await s.component.saveGeometry(); s.move(-10); s.save.error({ status: 409 });
    const failed = new Subject<typeof s.payload>(); s.api.loadProjectFresh.and.returnValue(failed);
    s.component.reset(); expect(s.component.discarding()).toBeTrue(); expect(s.component.hasNavigationWork()).toBeTrue();
    failed.error({ status: 403 }); s.fixture.detectChanges();
    expect(s.component.discarding()).toBeFalse(); expect(s.component.dirty()).toBeTrue(); expect(s.component.lines()[0].polygon[0].x).toBe(100);
    expect(s.component.actionStatus()).toContain('retained');
    const fresh = new Subject<typeof s.payload>(); s.api.loadProjectFresh.and.returnValue(fresh); s.component.reset();
    const serverLine = { ...s.original, polygon: s.original.polygon.map(p => ({ x: p.x + 10, y: p.y })) };
    fresh.next({ ...s.payload, objects: [{ ...s.payload.objects[0], surfaces: [{ ...s.payload.objects[0].surfaces[0], lines: [serverLine] }] }] });
    s.fixture.detectChanges(); expect(s.component.dirty()).toBeFalse(); expect(s.component.lines()[0].polygon[0].x).toBe(110);
    expect(s.component.history()).toEqual([]); expect(s.component.hasNavigationWork()).toBeFalse();
  });

  it('acknowledges the submitted geometry while retaining a newer draft in the same source context', async () => {
    const s = setup(); s.move(10); await s.component.saveGeometry(); s.move(-10); s.acknowledgeGeometry(); s.fixture.detectChanges();
    expect(s.component.lines()[0].polygon[0].x).toBe(100); expect(s.component.dirty()).toBeTrue();
    const retry = new Subject<unknown>(); s.api.updateCaptureLineGeometry.and.returnValue(retry); await s.component.saveGeometry();
    const args = s.api.updateCaptureLineGeometry.calls.mostRecent().args;
    expect(args[0].derivativeId).toBe(s.descriptor.derivativeId); expect(args[4].polygon[0].x).toBe(110); expect(args[2][0].x).toBe(100);
  });

  it('does not clear another line uncertainty when a different line save succeeds', async () => {
    const s = setup(true); s.move(10); await s.component.saveGeometry(); s.move(-10); s.save.error({ status: 409 });
    const other = new Subject<unknown>(); s.api.updateCaptureLineGeometry.and.returnValue(other); s.move(10, 1); await s.component.saveGeometry(); s.acknowledgeGeometry(other);
    expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(2);
    expect(s.component.dirty()).toBeTrue(); expect(s.component.hasNavigationWork()).toBeTrue();
    s.component.selectedId.set('ln-one'); expect(s.component.selectedDirty()).toBeTrue();
  });

  it('does not discard on a fresh reply for a source identity that changed while the read was pending', async () => {
    const s = setup(); s.move(10); await s.component.saveGeometry(); s.save.error({ status: 409 });
    const fresh = new Subject<typeof s.payload>(); s.api.loadProjectFresh.and.returnValue(fresh); s.component.reset(); expect(s.component.discarding()).toBeTrue();
    s.display({ ...s.descriptor, derivativeId: 'e'.repeat(64), sourceWidth: 800, sourceHeight: 600 }, 'blob:changed-during-discard');
    fresh.next(s.payload); s.fixture.detectChanges();
    expect(s.component.dirty()).toBeTrue(); expect(s.component.width()).toBe(400); expect(s.component.discarding()).toBeFalse();
    expect(s.component.actionStatus()).toContain('retained'); expect(s.component.hasNavigationWork()).toBeTrue();
  });


  it('does not discard after a same-source authorization observation replaces the pending read context', async () => {
    const s = setup(); s.move(10); await s.component.saveGeometry(); s.save.error({ status: 409 });
    const fresh = new Subject<typeof s.payload>(); s.api.loadProjectFresh.and.returnValue(fresh); s.component.reset(); expect(s.component.discarding()).toBeTrue();
    s.display({ ...s.descriptor }, 'blob:equivalent-after-auth'); fresh.next(s.payload); s.fixture.detectChanges();
    expect(s.component.dirty()).toBeTrue(); expect(s.component.discarding()).toBeFalse();
    expect(s.component.lines()[0].polygon[0].x).toBe(110); expect(s.component.actionStatus()).toContain('retained');
  });


  it('ends a partial move on preview refresh so restored-source hover cannot move the old drag', () => {
    const s = setup(); const svg = { getScreenCTM: () => new DOMMatrix() };
    const pointer = (x: number, y: number) => ({ target: { closest: () => svg }, clientX: x, clientY: y }) as unknown as PointerEvent;
    s.component.onDown(pointer(100, 100), s.component.lines()[0]); s.component.onMove(pointer(110, 100));
    s.display(null); s.display({ ...s.descriptor }, 'blob:restored-after-drag');
    s.component.onMove(pointer(140, 100));
    expect(s.component.lines()[0].polygon[0].x).toBe(110); expect(s.component.history().length).toBe(1);
    expect(s.component.dirty()).toBeTrue(); expect(s.component.hasNavigationWork()).toBeTrue();
    expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled();
  });

  it('retains a usable interrupted draw as an unsent box in its original source identity', () => {
    const s = setup(); const svg = { closest: () => svg, getScreenCTM: () => new DOMMatrix() };
    const pointer = (x: number, y: number) => ({ target: svg, currentTarget: svg, clientX: x, clientY: y }) as unknown as PointerEvent;
    s.component.setMode('draw'); s.component.onSvgDown(pointer(30, 30)); s.component.onMove(pointer(60, 70));
    s.display(null);
    expect(s.component.newLineDraft()).not.toBeNull();
    expect(s.component.newLineDraft()?.polygon[0]).toEqual({ x: 30, y: 30 });
    expect(s.component.newLineDraft()?.display.derivativeId).toBe(s.descriptor.derivativeId);
    expect(s.component.dirty()).toBeTrue(); expect(s.component.hasNavigationWork()).toBeTrue();
    expect(s.api.addCaptureLine).not.toHaveBeenCalled();
  });


  it('lets other existing drafts be confirmed before explicitly retrying an interrupted new box', async () => {
    const s = setup(true); s.move(10); s.move(20, 1);
    const svg = { closest: () => svg, getScreenCTM: () => new DOMMatrix() };
    const pointer = (x: number, y: number) => ({ target: svg, currentTarget: svg, clientX: x, clientY: y }) as unknown as PointerEvent;
    s.component.setMode('draw'); s.component.onSvgDown(pointer(30, 30)); s.component.onMove(pointer(60, 70));
    s.display(null); s.display({ ...s.descriptor }, GeneratedPngUrl);
    expect(s.api.addCaptureLine).not.toHaveBeenCalled(); expect(s.component.canRetryNewLine()).toBeFalse();
    s.api.updateCaptureLineGeometry.and.callFake((display, lineId, polygon, baseline) =>
      of({ lineId, frameRef: display.sourceFrameRef, polygon, baseline }));
    s.component.onDown(pointer(120, 120), s.component.lines()[0]); await s.component.saveGeometry();
    expect(s.component.newLineDraft()).not.toBeNull(); expect(s.component.canRetryNewLine()).toBeFalse();
    s.component.onDown(pointer(120, 220), s.component.lines()[1]); await s.component.saveGeometry();
    expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(2); expect(s.api.addCaptureLine).not.toHaveBeenCalled();
    expect(s.component.newLineDraft()).not.toBeNull(); expect(s.component.canRetryNewLine()).toBeTrue();
    await s.component.retryNewLine(); expect(s.api.addCaptureLine).toHaveBeenCalledTimes(1);
  });

  it('cancels only an empty interrupted draw without leaving navigation blocked', () => {
    const s = setup(); const svg = { closest: () => svg, getScreenCTM: () => new DOMMatrix() };
    const pointer = { target: svg, currentTarget: svg, clientX: 30, clientY: 30 } as unknown as PointerEvent;
    s.component.setMode('draw'); s.component.onSvgDown(pointer); s.display(null);
    expect(s.component.newLineDraft()).toBeNull(); expect(s.component.hasNavigationWork()).toBeFalse();
    expect(s.api.addCaptureLine).not.toHaveBeenCalled();
  });

  for (const status of [0, 500]) {
    it(`does not replay or discard a geometry request with unknown status ${status}`, async () => {
      const s = setup(); s.move(10); await s.component.saveGeometry(); s.save.error({ status });
      const reads = s.api.loadProjectFresh.calls.count();
      await s.component.saveGeometry(); s.component.reset(); s.fixture.detectChanges();
      expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1);
      expect(s.api.loadProjectFresh.calls.count()).toBe(reads);
      expect(s.component.lines()[0].polygon[0].x).toBe(110);
      expect(s.component.hasNavigationWork()).toBeTrue();
      expect(s.component.actionStatus()).toContain('unconfirmed');
    });
  }

  it('keeps an unknown region-order outcome blocked through a fresh-read attempt', async () => {
    const s = setup(false, true); const pending = new Subject<unknown>();
    s.api.updateCaptureReadingOrder.and.returnValue(pending); s.component.move('reg-one', 1);
    await s.component.saveOrder(); pending.error({ status: 503 });
    expect(s.component.actionStatus()).toBe('Reading order save is unconfirmed. Keep this editor open and ask your project owner to check the request.');
    const submitted = s.component.regions().map((region: { id: string }) => region.id);
    const reads = s.api.loadProjectFresh.calls.count();
    await s.component.saveOrder(); s.component.reset();
    expect(s.api.updateCaptureReadingOrder).toHaveBeenCalledTimes(1);
    expect(s.api.loadProjectFresh.calls.count()).toBe(reads);
    expect(s.component.regions().map((region: { id: string }) => region.id)).toEqual(submitted);
    expect(s.component.hasNavigationWork()).toBeTrue();
  });

  it('shows the exact original submitted region order and full expected surface order only to its owner', async () => {
    const s = setup(false, true, true);
    const pending = new Subject<unknown>();
    s.api.updateCaptureReadingOrder.and.returnValue(pending);
    s.component.move('reg-one', 1);
    await s.component.saveOrder();
    expect(s.component.regionOrderEvidence()).toBeNull();
    expect(s.api.updateCaptureReadingOrder).toHaveBeenCalledOnceWith(s.descriptor,
      ['reg-two', 'reg-one'], ['reg-one', 'reg-two', 'reg-other-frame']);
    pending.error({ status: 503 });
    const evidence = s.component.regionOrderEvidence();
    expect(evidence.display.sourceFrameRef).toBe(s.descriptor.sourceFrameRef);
    expect(evidence.display.captureId).toBe(s.descriptor.captureId);
    expect(Object.isFrozen(evidence.submitted)).toBeTrue();
    expect(Object.isFrozen(evidence.expected)).toBeTrue();
    s.component.move('reg-two', 1);
    expect(s.component.regions().map((region: { id: string }) => region.id)).toEqual(['reg-one', 'reg-two']);
    const reads = s.api.loadProjectFresh.calls.count();
    s.fixture.detectChanges();
    const details = s.fixture.nativeElement.querySelector('[data-region-order-evidence]') as HTMLDetailsElement;
    details.open = true;
    expect(details.querySelector('[data-submitted-order]')?.textContent).toBe('reg-two, reg-one');
    expect(details.querySelector('[data-expected-order]')?.textContent).toBe('reg-one, reg-two, reg-other-frame');
    expect(s.api.loadProjectFresh).toHaveBeenCalledTimes(reads);
    expect(s.api.updateCaptureReadingOrder).toHaveBeenCalledTimes(1);
    const access = s.component.scope.access;
    const owner = spyOn(access, 'owner').and.returnValue({ ...evidence.owner, accountId: 'different-account' });
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('[data-region-order-evidence]')).toBeNull();
    owner.and.returnValue(evidence.owner);
    s.fixture.componentRef.setInput('surfaceId', 'forced-other-surface');
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('[data-region-order-evidence]')).toBeNull();
    expect(s.component.hasNavigationWork()).toBeTrue();
    s.fixture.destroy();
  });

  it('retains a dispatched region-order request through access suspension and same-owner return', async () => {
    const s = setup(false, true);
    const pending = new Subject<unknown>();
    s.api.updateCaptureReadingOrder.and.returnValue(pending);
    s.component.move('reg-one', 1);
    await s.component.saveOrder();
    const access = s.component.scope.access;
    const state = access.state();
    const active = spyOn(access, 'isActive').and.returnValue(false);
    s.component.onWorkspaceState({ ...state, status: 'suspended', principal: null });
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('[data-region-order-evidence]')).toBeNull();
    pending.next({});
    active.and.returnValue(true);
    s.component.onWorkspaceState(state);
    s.fixture.detectChanges();
    expect(s.component.regionOrderEvidence()?.submitted).toEqual(['reg-two', 'reg-one']);
    expect(s.component.unknownOutcome()).toBeTrue();
    await s.component.saveOrder();
    expect(s.api.updateCaptureReadingOrder).toHaveBeenCalledTimes(1);
    s.fixture.destroy();
  });

  it('downloads a scoped versioned comparison copy for only a settled local region order edit', async () => {
    const s = setup(false, true, true);
    let copied: Blob | null = null;
    const urls = spyOn(URL, 'createObjectURL').and.callFake(blob => { copied = blob as Blob; return 'blob:region-order-generated'; });
    const revoke = spyOn(URL, 'revokeObjectURL');
    const click = spyOn(HTMLAnchorElement.prototype, 'click').and.callFake(function(this: HTMLAnchorElement) {
      expect(this.download).toBe('leviathan-region-order-draft.json');
      expect(this.href).toBe('blob:region-order-generated');
    });
    const owner = s.component.scope.access.owner();
    const reads = s.api.loadProjectFresh.calls.count();
    s.component.downloadRegionOrderDraft();
    expect(urls).not.toHaveBeenCalled();
    s.component.move('reg-one', 1);
    s.fixture.detectChanges();
    const copy = Array.from(s.fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
      .find(button => button.textContent?.trim() === 'Download region order draft')!;
    copy.click();
    expect(click).toHaveBeenCalledTimes(1);
    expect(revoke).toHaveBeenCalledOnceWith('blob:region-order-generated');
    const captured = copied as unknown as Blob;
    const ownerRead = spyOn(s.component.scope.access, 'owner').and.returnValue({ ...owner, accountId: 'other-account' });
    s.component.downloadRegionOrderDraft();
    expect(click).toHaveBeenCalledTimes(1);
    ownerRead.and.returnValue(owner);
    s.component.savingOrder.set(true);
    s.component.downloadRegionOrderDraft();
    expect(click).toHaveBeenCalledTimes(1);
    s.component.savingOrder.set(false);
    expect(s.component.canDownloadRegionOrderDraft()).toBeTrue();
    urls.and.callFake(() => {
      ownerRead.and.returnValue({ ...owner, accountId: 'other-account' });
      return 'blob:owner-changed';
    });
    s.component.downloadRegionOrderDraft();
    expect(click).toHaveBeenCalledTimes(1);
    expect(urls).toHaveBeenCalledTimes(2);
    expect(revoke).toHaveBeenCalledWith('blob:owner-changed');
    expect(s.api.loadProjectFresh).toHaveBeenCalledTimes(reads);
    expect(s.api.updateCaptureReadingOrder).not.toHaveBeenCalled();
    // The generated preview URL can emit an asynchronous image error.
    // Read the retained Blob only after exercising the synchronous gates.
    expect(JSON.parse(await captured.text())).toEqual({
      format: 'leviathan.region-order-draft', version: 1,
      scope: { origin: location.origin, workspaceNamespace: owner.workspaceNamespace, accountId: owner.accountId,
        projectId: 'col1', surfaceId: 'surf1' },
      frame: { captureId: s.descriptor.captureId, sourceFrameRef: s.descriptor.sourceFrameRef,
        derivativeId: s.descriptor.derivativeId, sourceWidth: 400, sourceHeight: 300,
        observedSourceChecksum: s.descriptor.observedSourceChecksum, displayChecksum: s.descriptor.displayChecksum },
      draftOrder: ['reg-two', 'reg-one'], expectedSurfaceOrder: ['reg-one', 'reg-two', 'reg-other-frame'],
    });
    s.fixture.destroy();
  });

  it('does not display a known region-order refusal as an unknown request', async () => {
    const s = setup(false, true);
    const pending = new Subject<unknown>();
    s.api.updateCaptureReadingOrder.and.returnValue(pending);
    s.component.move('reg-one', 1);
    await s.component.saveOrder();
    pending.error({ status: 409 });
    s.fixture.detectChanges();
    expect(s.component.regionOrderEvidence()).toBeNull();
    expect(s.fixture.nativeElement.querySelector('[data-region-order-evidence]')).toBeNull();
    expect(s.component.unknownOutcome()).toBeFalse();
    expect(s.component.actionStatus()).toContain('Reading order changed elsewhere.');
    expect(s.api.updateCaptureReadingOrder).toHaveBeenCalledTimes(1);
    s.fixture.destroy();
  });

  it('keeps an unknown line-order outcome blocked through region selection and reset', async () => {
    const s = setup(true, true); const pending = new Subject<unknown>();
    s.api.updateCaptureLineOrder.and.returnValue(pending); s.component.moveLine('ln-one', 1);
    await s.component.saveLineOrder(); pending.error({ status: 0 });
    const reads = s.api.loadProjectFresh.calls.count();
    s.component.selectOrderRegion('reg-two'); await s.component.saveLineOrder(); s.component.reset();
    expect(s.api.updateCaptureLineOrder).toHaveBeenCalledTimes(1);
    expect(s.api.loadProjectFresh.calls.count()).toBe(reads);
    expect(s.component.activeRegionId()).toBe('reg-one');
    expect(s.component.hasNavigationWork()).toBeTrue();
  });

  it('retains pending line order only for its exact original scope after a forced surface change', async () => {
    const s = setup(true, true);
    const pending = new Subject<unknown>();
    s.api.updateCaptureLineOrder.and.returnValue(pending);
    s.component.moveLine('ln-one', 1);
    await s.component.saveLineOrder();
    const reads = s.api.loadProjectFresh.calls.count();
    const access = s.component.scope.access;
    const originalOwner = access.owner();
    const owner = spyOn(access, 'owner').and.returnValue(originalOwner);
    const details = () => s.fixture.nativeElement.querySelector('[data-line-order-evidence]') as HTMLDetailsElement | null;
    expect(s.api.updateCaptureLineOrder).toHaveBeenCalledOnceWith(s.descriptor, 'reg-one', ['ln-two', 'ln-one'], ['ln-one', 'ln-two']);
    expect(details()).toBeNull();

    s.fixture.componentRef.setInput('surfaceId', 'forced-other-surface');
    s.fixture.detectChanges();
    expect(s.component.savingLineOrder()).toBeFalse();
    expect(s.component.unknownOutcome()).toBeTrue();
    expect(details()).toBeNull();
    pending.next({});
    expect(s.component.lineOrderDirty()).toBeTrue();

    owner.and.returnValue({ ...originalOwner, accountId: 'different-account' });
    s.fixture.componentRef.setInput('surfaceId', 'surf1');
    s.fixture.detectChanges();
    expect(details()).toBeNull();
    owner.and.returnValue(originalOwner);
    s.display({ ...s.descriptor, captureId: 'cap2', sourceFrameRef: 'cap2', derivativeId: 'e'.repeat(64) });
    expect(details()).toBeNull();
    s.display(s.descriptor);
    const visible = details();
    expect(visible?.querySelector('[data-line-order-region]')?.textContent).toBe('reg-one');
    expect(visible?.querySelector('[data-submitted-line-order]')?.textContent).toBe('ln-two, ln-one');
    expect(visible?.querySelector('[data-expected-line-order]')?.textContent).toBe('ln-one, ln-two');
    expect(s.component.inputQuarantined()).toBeTrue();
    s.component.onWorkspaceState({ ...access.state(), status: 'suspended', principal: null });
    expect(visible?.hidden).toBeTrue();
    expect(visible?.inert).toBeTrue();
    await s.component.saveLineOrder(); s.component.reset();
    expect(s.api.updateCaptureLineOrder).toHaveBeenCalledTimes(1);
    expect(s.api.loadProjectFresh.calls.count()).toBe(reads);
    s.fixture.destroy();
  });

  for (const outcome of ['acknowledged', 'refused']) {
    it(`does not present ${outcome} line order as unknown after forced scope change`, async () => {
      const s = setup(true, true);
      const pending = new Subject<unknown>();
      s.api.updateCaptureLineOrder.and.returnValue(pending);
      s.component.moveLine('ln-one', 1);
      await s.component.saveLineOrder();
      if (outcome === 'acknowledged') pending.next({ regionId: 'reg-one', lineIds: ['ln-two', 'ln-one'] });
      else pending.error({ status: 409 });
      expect(s.component.lineOrderDirty()).toBe(outcome === 'refused');
      s.fixture.componentRef.setInput('surfaceId', 'forced-other-surface');
      s.fixture.detectChanges();
      s.fixture.componentRef.setInput('surfaceId', 'surf1');
      s.fixture.detectChanges();
      expect(s.component.unknownOutcome()).toBeFalse();
      expect(s.fixture.nativeElement.querySelector('[data-line-order-evidence]')).toBeNull();
      expect(s.api.updateCaptureLineOrder).toHaveBeenCalledTimes(1);
      s.fixture.destroy();
    });
  }

  it('retains the exact new-box packet after an unknown structural outcome', async () => {
    const s = setup(); const pending = new Subject<unknown>();
    s.api.addCaptureLine.and.returnValue(pending);
    const draft = { display: s.descriptor, polygon: [{ x: 10, y: 10 }, { x: 30, y: 10 }, { x: 30, y: 30 }],
      baseline: [{ x: 10, y: 25 }, { x: 30, y: 25 }], expectedLineIds: ['ln-one'], expectedRegionIds: ['reg-one'] };
    s.component.newLineDraft.set(draft); s.component.changingStructure.set(true); await s.component.submitNewLine(draft);
    pending.error({ status: 500 }); const reads = s.api.loadProjectFresh.calls.count();
    s.component.discardNewLine(); s.component.reset(); await s.component.retryNewLine();
    expect(s.component.newLineDraft()).toEqual(draft);
    expect(s.api.addCaptureLine).toHaveBeenCalledTimes(1);
    expect(s.api.loadProjectFresh.calls.count()).toBe(reads);
    expect(s.component.hasNavigationWork()).toBeTrue();
  });

  it('keeps a known precommit conflict discardable after a current read', async () => {
    const s = setup(); s.move(10); await s.component.saveGeometry(); s.save.error({ status: 409 });
    const reads = s.api.loadProjectFresh.calls.count(); s.component.reset();
    expect(s.api.loadProjectFresh.calls.count()).toBe(reads + 1);
    expect(s.component.dirty()).toBeFalse(); expect(s.component.hasNavigationWork()).toBeFalse();
  });

  it('does not interleave geometry and order publications while a request is pending', async () => {
    const s = setup(true, true); s.move(10); await s.component.saveGeometry();
    s.component.move('reg-one', 1); await s.component.saveOrder();
    s.component.moveLine('ln-one', 1); await s.component.saveLineOrder();
    expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1);
    expect(s.api.updateCaptureReadingOrder).not.toHaveBeenCalled();
    expect(s.api.updateCaptureLineOrder).not.toHaveBeenCalled();
    s.acknowledgeGeometry(); s.save.complete(); await s.component.saveOrder();
    expect(s.api.updateCaptureReadingOrder).toHaveBeenCalledTimes(1);
  });

  it('retains exact pending region order after forced surface navigation and fences the stale acknowledgement', async () => {
    const s = setup(false, true, true);
    const pending = new Subject<unknown>();
    s.api.updateCaptureReadingOrder.and.returnValue(pending);
    s.component.move('reg-one', 1);
    await s.component.saveOrder();
    const reads = s.api.loadProjectFresh.calls.count();
    const access = s.component.scope.access;
    const originalOwner = access.owner();
    const owner = spyOn(access, 'owner').and.returnValue(originalOwner);
    const details = () => s.fixture.nativeElement.querySelector('[data-region-order-evidence]') as HTMLDetailsElement | null;

    s.fixture.componentRef.setInput('surfaceId', 'forced-other-surface');
    s.fixture.detectChanges();
    expect(s.component.savingOrder()).toBeFalse();
    expect(s.component.unknownOutcome()).toBeTrue();
    expect(details()).toBeNull();
    pending.next({});
    expect(s.component.orderDirty()).toBeTrue();

    owner.and.returnValue({ ...originalOwner, accountId: 'different-account' });
    s.fixture.componentRef.setInput('surfaceId', 'surf1');
    s.fixture.detectChanges();
    expect(details()).toBeNull();
    owner.and.returnValue(originalOwner);
    s.display({ ...s.descriptor, captureId: 'cap2', sourceFrameRef: 'cap2', derivativeId: 'e'.repeat(64) });
    expect(details()).toBeNull();
    s.display(s.descriptor);
    expect(details()?.querySelector('[data-submitted-order]')?.textContent).toBe('reg-two, reg-one');
    expect(details()?.querySelector('[data-expected-order]')?.textContent).toBe('reg-one, reg-two, reg-other-frame');
    expect(s.component.inputQuarantined()).toBeTrue();
    const visible = details();
    s.component.onWorkspaceState({ ...access.state(), status: 'suspended', principal: null });
    expect(visible?.hidden).toBeTrue();
    expect(visible?.inert).toBeTrue();
    await s.component.saveOrder(); s.component.reset();
    expect(s.api.updateCaptureReadingOrder).toHaveBeenCalledTimes(1);
    expect(s.api.loadProjectFresh.calls.count()).toBe(reads);
    s.fixture.destroy();
  });

  for (const defect of ['missing line', 'existing line', 'wrong region', 'wrong frame', 'changed polygon', 'none']) {
    it(`handles an add acknowledgement with ${defect}`, async () => {
      const s = setup(); const pending = new Subject<unknown>();
      s.api.addCaptureLine.and.returnValue(pending);
      await s.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
      const [display, polygon, baseline, expectedLineIds, expectedRegionIds, regionId] =
        s.api.addCaptureLine.calls.mostRecent().args;
      const draft = { display, polygon, baseline, expectedLineIds, expectedRegionIds, regionId };
      const reads = s.api.loadProjectFresh.calls.count();
      const reply = { lineId: defect === 'missing line' ? undefined : defect === 'existing line' ? 'ln-one' : 'ln-new',
        regionId: defect === 'wrong region' ? 'reg-other' : regionId,
        frameRef: defect === 'wrong frame' ? 'cap2' : display.sourceFrameRef,
        polygon: defect === 'changed polygon' ? s.original.polygon : polygon, baseline };
      pending.next(reply);
      if (defect === 'none') {
        expect(s.component.unknownOutcome()).toBeFalse();
        expect(s.component.newLineDraft()).toBeNull();
        expect(s.api.loadProjectFresh.calls.count()).toBe(reads + 1);
        return;
      }
      expect(s.component.unknownOutcome()).toBeTrue();
      expect(s.component.newLineDraft()).toEqual(draft);
      expect(s.component.unresolvedWrites).toEqual([{ kind: 'addCaptureLine', draft }]);
      await s.component.retryNewLine(); s.component.discardNewLine(); s.component.reset();
      expect(s.component.newLineDraft()).toEqual(draft);
      expect(s.api.addCaptureLine).toHaveBeenCalledTimes(1);
      expect(s.api.loadProjectFresh.calls.count()).toBe(reads);
    });
  }

  for (const state of ['prepared', 'acknowledged'] as const) {
    it(`reloads exact ${state} new-line evidence read-only without dispatch`, async () => {
      const first = setup();
      const submitted = { polygon: [{ x: 10, y: 20 }, { x: 40, y: 20 }, { x: 40, y: 60 }, { x: 10, y: 60 }],
        baseline: [{ x: 10, y: 60 }, { x: 40, y: 60 }] };
      const expected = { lineIds: ['ln-one'], regionIds: ['reg-one'] };
      const store = new LineCreationRecoveryStore(localStorage);
      const scope = store.scope(TEST_WORKSPACE_OWNER, first.descriptor, 'reg-one')!;
      expect(store.prepare(scope, submitted, expected, () => 'generated-line-creation').ok).toBeTrue();
      if (state === 'acknowledged') expect(store.acknowledge('generated-line-creation',
        { lineId: 'ln-new', regionId: 'reg-one', frameRef: first.descriptor.sourceFrameRef, ...submitted }).ok).toBeTrue();
      first.fixture.destroy(); TestBed.resetTestingModule();

      const reloaded = setup(); await reloaded.component.refreshRecoveredLineCreations();
      await reloaded.fixture.whenStable(); reloaded.fixture.detectChanges();
      expect(reloaded.api.addCaptureLine).not.toHaveBeenCalled(); expect(reloaded.component.newLineDraft()).toBeNull();
      expect(reloaded.component.recoveredLineCreations()).toEqual([jasmine.objectContaining({
        operationId: 'generated-line-creation', state, submitted, expected,
      })]);
      const details = reloaded.fixture.nativeElement.querySelector('[data-recovered-line-creation-evidence]') as HTMLDetailsElement;
      expect(details?.querySelector('[data-recovered-creation-polygon]')?.textContent).toBe('10,20; 40,20; 40,60; 10,60');
      expect(details?.querySelector('[data-recovered-creation-expected-lines]')?.textContent).toBe('ln-one');
      reloaded.fixture.destroy();
    });
  }

  it('does not hydrate new-line evidence for a changed owner, frame or original region', async () => {
    const first = setup(); const submitted = { polygon: [{ x: 10, y: 20 }, { x: 40, y: 20 }, { x: 40, y: 60 }], baseline: [] };
    const expected = { lineIds: ['ln-one'], regionIds: ['reg-one'] }; const store = new LineCreationRecoveryStore(localStorage);
    store.prepare(store.scope(TEST_WORKSPACE_OWNER, { ...first.descriptor, sourceFrameRef: 'cap2' }, 'reg-one')!, submitted, expected, () => 'wrong-frame');
    store.prepare(store.scope({ ...TEST_WORKSPACE_OWNER, accountId: 'other-account' }, first.descriptor, 'reg-one')!, submitted, expected, () => 'wrong-owner');
    store.prepare(store.scope(TEST_WORKSPACE_OWNER, first.descriptor, 'reg-other')!, submitted, expected, () => 'wrong-region');
    first.fixture.destroy(); TestBed.resetTestingModule();
    const reloaded = setup(); await reloaded.component.refreshRecoveredLineCreations(); await reloaded.fixture.whenStable();
    expect(reloaded.component.recoveredLineCreations()).toEqual([]);
    expect(reloaded.fixture.nativeElement.querySelector('[data-recovered-line-creation-evidence]')).toBeNull();
    reloaded.fixture.destroy();
  });

  it('preserves new-line evidence before dispatch and keeps transport loss unknown and non-replayable', async () => {
    const s = setup(); const pending = new Subject<unknown>(); s.api.addCaptureLine.and.returnValue(pending);
    await s.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
    expect(s.api.addCaptureLine).toHaveBeenCalledTimes(1); expect(localStorage.length).toBe(1);
    const store = new LineCreationRecoveryStore(localStorage);
    expect(store.inspect(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'reg-one')!).records[0].state).toBe('prepared');
    pending.error({ status: 0 });
    expect(s.component.unknownOutcome()).toBeTrue(); expect(s.component.newLineDraft()).not.toBeNull();
    await s.component.retryNewLine(); s.component.discardNewLine(); s.component.reset();
    expect(s.api.addCaptureLine).toHaveBeenCalledTimes(1); expect(s.component.newLineDraft()).not.toBeNull();
  });

  it('blocks new-line dispatch when prepared recovery cannot be persisted', async () => {
    const s = setup(); spyOn(Storage.prototype, 'setItem').and.throwError('generated quota');
    await s.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
    expect(s.api.addCaptureLine).not.toHaveBeenCalled(); expect(s.component.changingStructure()).toBeFalse();
    expect(s.component.newLineDraft()).not.toBeNull(); expect(s.component.lineCreationRecoveryStatus()).toContain('was not sent');
  });

  it('acknowledges a server-generated region without rebinding the original null association', async () => {
    const s = setup(); const pending = new Subject<unknown>(); s.api.addCaptureLine.and.returnValue(pending);
    s.component.regions.set([]); s.component.originalOrder.set([]); s.component.lineOrderRegionId.set('');
    s.component.lineOrder.set([]); s.component.originalLineOrder.set([]);
    await s.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
    const [display, polygon, baseline] = s.api.addCaptureLine.calls.mostRecent().args;
    pending.next({ lineId: 'ln-new', regionId: 'reg-generated', frameRef: display.sourceFrameRef, polygon, baseline });
    const store = new LineCreationRecoveryStore(localStorage);
    const record = store.inspect(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, null)!).records[0];
    expect(record.state).toBe('acknowledged'); expect(record.scope.regionId).toBeNull(); expect(record.response?.regionId).toBe('reg-generated');
  });

  it('treats a generated region already present in the expected inventory as unconfirmed', async () => {
    const s = setup(); const pending = new Subject<unknown>(); s.api.addCaptureLine.and.returnValue(pending);
    s.component.regions.set([]); s.component.originalOrder.set([]); s.component.lineOrderRegionId.set('');
    s.component.lineOrder.set([]); s.component.originalLineOrder.set([]);
    await s.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
    const [display, polygon, baseline] = s.api.addCaptureLine.calls.mostRecent().args;
    pending.next({ lineId: 'ln-new', regionId: 'reg-one', frameRef: display.sourceFrameRef, polygon, baseline });
    expect(s.component.unknownOutcome()).toBeTrue(); expect(s.component.newLineDraft()).not.toBeNull();
    expect(localStorage.length).toBe(1);
  });

  it('refreshes acknowledged new-line evidence after the successful fresh load', async () => {
    const s = setup();
    s.api.addCaptureLine.and.callFake((display, polygon, baseline) =>
      of({ lineId: 'ln-new', regionId: 'reg-one', frameRef: display.sourceFrameRef, polygon, baseline }));
    await s.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
    await s.fixture.whenStable(); s.fixture.detectChanges();
    expect(s.component.recoveredLineCreations().length).toBe(1);
    expect(s.component.recoveredLineCreations()[0].state).toBe('acknowledged');
    expect(s.fixture.nativeElement.querySelector('[data-recovered-line-creation-evidence]')).not.toBeNull();
  });

  it('keeps a new-line acknowledgement-preservation warning visible after evidence refresh', async () => {
    const s = setup(); const pending = new Subject<unknown>(); s.api.addCaptureLine.and.returnValue(pending);
    await s.component.loadLineCreationRecovery();
    const real = Storage.prototype.setItem; let writes = 0;
    spyOn(Storage.prototype, 'setItem').and.callFake(function(this: Storage, key, value) {
      if (++writes === 1) real.call(this, key, value); else throw new Error('generated acknowledgement quota');
    });
    await s.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
    const [display, polygon, baseline] = s.api.addCaptureLine.calls.mostRecent().args;
    pending.next({ lineId: 'ln-new', regionId: 'reg-one', frameRef: display.sourceFrameRef, polygon, baseline });
    await s.fixture.whenStable(); s.fixture.detectChanges();
    expect(s.component.unknownOutcome()).toBeFalse(); expect(s.component.newLineDraft()).toBeNull(); expect(localStorage.length).toBe(1);
    expect(s.component.lineCreationRecoveryStatus()).toContain('acknowledgement could not be preserved');
    expect(s.fixture.nativeElement.textContent).toContain('acknowledgement could not be preserved');
  });

  it('treats new-line completion without an exact response as unknown', async () => {
    const s = setup(); const pending = new Subject<unknown>(); s.api.addCaptureLine.and.returnValue(pending);
    await s.component.createLine({ x: 10, y: 20, width: 30, height: 40 }); pending.complete();
    expect(s.component.unknownOutcome()).toBeTrue(); expect(s.component.changingStructure()).toBeFalse();
    expect(s.component.newLineDraft()).not.toBeNull(); expect(s.component.unresolvedWrites.length).toBe(1);
    await s.component.retryNewLine(); expect(s.api.addCaptureLine).toHaveBeenCalledTimes(1);
  });

  it('fences a new-line request that is still preparing across an access boundary', async () => {
    const s = setup();
    let resolve!: (store: LineCreationRecoveryStore) => void;
    spyOn(s.component, 'loadLineCreationRecovery').and.returnValue(new Promise<LineCreationRecoveryStore>(done => { resolve = done; }));
    const creating = s.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
    const access = s.component.scope.access, state = access.state();
    s.component.onWorkspaceState({ ...state, status: 'suspended', principal: null }); s.component.onWorkspaceState(state);
    s.display(s.descriptor); resolve(new LineCreationRecoveryStore()); await creating;
    expect(s.api.addCaptureLine).not.toHaveBeenCalled(); expect(s.component.changingStructure()).toBeFalse();
    expect(s.component.newLineDraft()).not.toBeNull(); expect(localStorage.length).toBe(0);
  });

  function restructureSubmission(s: any, kind: 'split' | 'merge'): LineRestructureRecoverySubmission {
    const first = s.component.lines()[0], second = s.component.lines()[1];
    const geometry = (line: any) => ({ polygon: line.polygon, baseline: line.baseline });
    return kind === 'split' ? { kind, lineId: first.id, geometry: geometry(first), splitY: 120 }
      : { kind, firstLineId: first.id, secondLineId: second.id, firstGeometry: geometry(first), secondGeometry: geometry(second) };
  }
  function restructureResponse(kind: 'split' | 'merge') {
    return kind === 'split' ? { kind, topLineId: 'ln-top', bottomLineId: 'ln-bottom' } : { kind, lineId: 'ln-one' };
  }
  async function runRestructure(s: any, kind: 'split' | 'merge'): Promise<void> {
    s.component.selectedId.set('ln-one');
    if (kind === 'split') await s.component.splitSelected(); else await s.component.mergeSelectedWithNext();
  }

  it('clears recovered restructure evidence across an account boundary with retained work', async () => {
    const s = setup(true); const submitted = restructureSubmission(s, 'split');
    const store = new LineRestructureRecoveryStore(localStorage);
    expect(store.prepare(store.scope(TEST_WORKSPACE_OWNER, s.descriptor)!, submitted, ['ln-one', 'ln-two'], () => 'owner-boundary').ok).toBeTrue();
    await s.component.refreshRecoveredLineRestructures();
    expect(s.component.recoveredLineRestructures().length).toBe(1);
    s.move(10);
    const access = s.component.scope.access, state = access.state();
    const owner = spyOn(access, 'owner').and.returnValue({ ...TEST_WORKSPACE_OWNER, accountId: 'account-b' });
    s.component.onWorkspaceState({ ...state, status: 'suspended', principal: null });
    s.component.onWorkspaceState({ ...state, principal: { ...state.principal, id: 'account-b' } });
    s.fixture.detectChanges();
    expect(s.component.recoveredLineRestructures()).toEqual([]);
    expect(s.fixture.nativeElement.querySelector('[data-recovered-line-restructure-evidence]')).toBeNull();
    owner.and.returnValue(TEST_WORKSPACE_OWNER);
  });

  it('does not hydrate restructure evidence before a successful fresh payload and clears it on read failure', async () => {
    const s = setup(true); const submitted = restructureSubmission(s, 'split');
    const store = new LineRestructureRecoveryStore(localStorage);
    const changed = { ...s.descriptor, derivativeId: 'e'.repeat(64) };
    expect(store.prepare(store.scope(TEST_WORKSPACE_OWNER, changed)!, submitted, ['ln-one', 'ln-two'], () => 'fresh-load-fence').ok).toBeTrue();
    const pending = new Subject<typeof s.payload>(); s.api.loadProjectFresh.and.returnValue(pending);
    s.display(changed, GeneratedPngUrl);
    expect(s.component.recoveredLineRestructures()).toEqual([]);
    pending.error({ status: 403 }); s.fixture.detectChanges();
    expect(s.component.recoveredLineRestructures()).toEqual([]);
    expect(s.fixture.nativeElement.querySelector('[data-recovered-line-restructure-evidence]')).toBeNull();
  });

  it('blocks structural actions while a fresh geometry read is pending', async () => {
    const s = setup(true); const pending = new Subject<typeof s.payload>(); s.api.loadProjectFresh.and.returnValue(pending);
    s.component.reload(); s.component.selectedId.set('ln-one');
    await s.component.splitSelected(); await s.component.mergeSelectedWithNext();
    expect(s.api.splitLine).not.toHaveBeenCalled(); expect(s.api.mergeLines).not.toHaveBeenCalled();
    pending.next(s.payload); s.fixture.detectChanges();
    expect(s.component.changingStructure()).toBeFalse();
  });

  it('blocks structural actions after a post-write fresh geometry reload fails', async () => {
    const s = setup(true);
    s.api.splitLine.and.returnValue(of(restructureResponse('split')));
    s.api.loadProjectFresh.and.returnValue(throwError(() => ({ status: 503 })));
    s.component.selectedId.set('ln-one'); await s.component.splitSelected();
    expect(s.api.splitLine).toHaveBeenCalledTimes(1);
    expect(s.component.changingStructure()).toBeFalse();
    s.component.selectedId.set('ln-one'); await s.component.splitSelected(); await s.component.mergeSelectedWithNext(); await s.component.deleteSelected();
    expect(s.api.splitLine).toHaveBeenCalledTimes(1); expect(s.api.mergeLines).not.toHaveBeenCalled(); expect(s.api.deleteLine).not.toHaveBeenCalled();
  });

  for (const kind of ['split', 'merge'] as const) {
    for (const state of ['prepared', 'acknowledged'] as const) {
      it(`reloads exact ${state} ${kind} evidence read-only without dispatch`, async () => {
        const first = setup(true); const submitted = restructureSubmission(first, kind);
        const store = new LineRestructureRecoveryStore(localStorage);
        const scope = store.scope(TEST_WORKSPACE_OWNER, first.descriptor)!;
        expect(store.prepare(scope, submitted, first.component.loadedSurfaceLineIds, () => `generated-${kind}`).ok).toBeTrue();
        if (state === 'acknowledged') expect(store.acknowledge(`generated-${kind}`, restructureResponse(kind)).ok).toBeTrue();
        first.fixture.destroy(); TestBed.resetTestingModule();

        const reloaded = setup(true); await reloaded.component.refreshRecoveredLineRestructures();
        await reloaded.fixture.whenStable(); reloaded.fixture.detectChanges();
        expect(reloaded.api.splitLine).not.toHaveBeenCalled(); expect(reloaded.api.mergeLines).not.toHaveBeenCalled();
        expect(reloaded.component.recoveredLineRestructures()).toEqual([jasmine.objectContaining({
          operationId: `generated-${kind}`, state, submitted,
          expectedLineIds: ['ln-one', 'ln-two'],
        })]);
        const details = reloaded.fixture.nativeElement.querySelector('[data-recovered-line-restructure-evidence]') as HTMLDetailsElement;
        expect(details?.querySelector(`[data-recovered-restructure-${kind === 'split' ? 'line' : 'first'}]`)?.textContent).toBe('ln-one');
        reloaded.fixture.destroy();
      });
    }

    it(`does not hydrate ${kind} evidence for a changed owner or frame`, async () => {
      const first = setup(true); const submitted = restructureSubmission(first, kind);
      const store = new LineRestructureRecoveryStore(localStorage);
      store.prepare(store.scope(TEST_WORKSPACE_OWNER, { ...first.descriptor, sourceFrameRef: 'cap2' })!, submitted, ['ln-one', 'ln-two'], () => 'wrong-frame');
      store.prepare(store.scope({ ...TEST_WORKSPACE_OWNER, accountId: 'other-account' }, first.descriptor)!, submitted, ['ln-one', 'ln-two'], () => 'wrong-owner');
      first.fixture.destroy(); TestBed.resetTestingModule();
      const reloaded = setup(true); await reloaded.component.refreshRecoveredLineRestructures(); await reloaded.fixture.whenStable();
      expect(reloaded.component.recoveredLineRestructures()).toEqual([]);
      expect(reloaded.fixture.nativeElement.querySelector('[data-recovered-line-restructure-evidence]')).toBeNull();
      reloaded.fixture.destroy();
    });

    it(`keeps a transport-loss ${kind} outcome prepared, unknown and non-replayable`, async () => {
      const s = setup(true); const pending = new Subject<unknown>();
      if (kind === 'split') s.api.splitLine.and.returnValue(pending); else s.api.mergeLines.and.returnValue(pending);
      await runRestructure(s, kind); pending.error({ status: 0 });
      expect(s.component.unknownOutcome()).toBeTrue(); expect(s.component.changingStructure()).toBeFalse();
      expect(localStorage.length).toBe(1);
      const store = new LineRestructureRecoveryStore(localStorage);
      expect(store.inspect(store.scope(TEST_WORKSPACE_OWNER, s.descriptor)!).records[0].state).toBe('prepared');
      await runRestructure(s, kind);
      expect(kind === 'split' ? s.api.splitLine : s.api.mergeLines).toHaveBeenCalledTimes(1);
    });

    it(`blocks ${kind} dispatch when prepared recovery cannot be persisted`, async () => {
      const s = setup(true); spyOn(Storage.prototype, 'setItem').and.throwError('generated quota');
      await runRestructure(s, kind);
      expect(s.api.splitLine).not.toHaveBeenCalled(); expect(s.api.mergeLines).not.toHaveBeenCalled();
      expect(s.component.changingStructure()).toBeFalse();
      expect(s.component.lineRestructureRecoveryStatus()).toContain('was not sent');
    });

    it(`fences ${kind} preparation across an access boundary`, async () => {
      const s = setup(true);
      let resolve!: (store: LineRestructureRecoveryStore) => void;
      spyOn(s.component, 'loadLineRestructureRecovery').and.returnValue(new Promise<LineRestructureRecoveryStore>(done => { resolve = done; }));
      const pending = runRestructure(s, kind);
      const access = s.component.scope.access, state = access.state();
      s.component.onWorkspaceState({ ...state, status: 'suspended', principal: null }); s.component.onWorkspaceState(state);
      s.display(s.descriptor); resolve(new LineRestructureRecoveryStore()); await pending;
      expect(s.api.splitLine).not.toHaveBeenCalled(); expect(s.api.mergeLines).not.toHaveBeenCalled();
      expect(s.component.changingStructure()).toBeFalse(); expect(localStorage.length).toBe(0);
    });

    it(`does not dispatch ${kind} after the local view-only gate is enabled`, async () => {
      const s = setup(true);
      let resolve!: (store: LineRestructureRecoveryStore) => void;
      spyOn(s.component, 'loadLineRestructureRecovery').and.returnValue(new Promise<LineRestructureRecoveryStore>(done => { resolve = done; }));
      const pending = runRestructure(s, kind);
      s.fixture.componentRef.setInput('readOnly', true); s.fixture.detectChanges();
      resolve(new LineRestructureRecoveryStore()); await pending;
      expect(s.api.splitLine).not.toHaveBeenCalled(); expect(s.api.mergeLines).not.toHaveBeenCalled();
      expect(s.component.changingStructure()).toBeFalse(); expect(localStorage.length).toBe(0);
    });

    it(`does not dispatch ${kind} after structural work is blocked`, async () => {
      const s = setup(true);
      let resolve!: (store: LineRestructureRecoveryStore) => void;
      spyOn(s.component, 'loadLineRestructureRecovery').and.returnValue(new Promise<LineRestructureRecoveryStore>(done => { resolve = done; }));
      const pending = runRestructure(s, kind);
      s.fixture.componentRef.setInput('structureBlocked', true); s.fixture.detectChanges();
      resolve(new LineRestructureRecoveryStore()); await pending;
      expect(s.api.splitLine).not.toHaveBeenCalled(); expect(s.api.mergeLines).not.toHaveBeenCalled();
      expect(s.component.changingStructure()).toBeFalse(); expect(localStorage.length).toBe(0);
    });

    it(`does not dispatch ${kind} when raster verification fails during preparation`, async () => {
      const s = setup(true);
      let resolve!: (store: LineRestructureRecoveryStore) => void;
      spyOn(s.component, 'loadLineRestructureRecovery').and.returnValue(new Promise<LineRestructureRecoveryStore>(done => { resolve = done; }));
      const pending = runRestructure(s, kind);
      (s.fixture.nativeElement.querySelector('img') as HTMLImageElement).dispatchEvent(new Event('error'));
      resolve(new LineRestructureRecoveryStore()); await pending;
      expect(s.api.splitLine).not.toHaveBeenCalled(); expect(s.api.mergeLines).not.toHaveBeenCalled();
      expect(s.component.changingStructure()).toBeFalse(); expect(localStorage.length).toBe(0);
    });

    it(`refreshes acknowledged ${kind} evidence after the successful fresh load`, async () => {
      const s = setup(true);
      if (kind === 'split') s.api.splitLine.and.returnValue(of(restructureResponse(kind)));
      else s.api.mergeLines.and.returnValue(of(restructureResponse(kind)));
      await runRestructure(s, kind); await s.fixture.whenStable(); s.fixture.detectChanges();
      expect(s.component.recoveredLineRestructures().length).toBe(1);
      expect(s.component.recoveredLineRestructures()[0].state).toBe('acknowledged');
      expect(s.fixture.nativeElement.querySelector('[data-recovered-line-restructure-evidence]')).not.toBeNull();
    });

    it(`preserves the ${kind} acknowledgement warning when evidence inspection also fails`, async () => {
      const s = setup(true); const pending = new Subject<unknown>();
      if (kind === 'split') s.api.splitLine.and.returnValue(pending); else s.api.mergeLines.and.returnValue(pending);
      const store = await s.component.loadLineRestructureRecovery();
      await runRestructure(s, kind); spyOn(store, 'inspect').and.throwError('generated inspection fault');
      pending.next(restructureResponse(kind)); await s.fixture.whenStable();
      expect(s.component.unknownOutcome()).toBeFalse();
      expect(s.component.lineRestructureRecoveryStatus()).toContain('acknowledgement could not be preserved');
    });
  }

  for (const [description, reply, accepted] of [
    ['missing bottom', { topLineId: 'ln-top' }, false],
    ['duplicate replacements', { topLineId: 'ln-top', bottomLineId: 'ln-top' }, false],
    ['a loaded replacement', { topLineId: 'ln-top', bottomLineId: 'ln-two' }, false],
    ['two new lines', { topLineId: 'ln-top', bottomLineId: 'ln-bottom' }, true],
  ] as const) {
    it(`handles a split acknowledgement with ${description}`, async () => {
      const s = setup(true); const pending = new Subject<unknown>();
      s.api.splitLine.and.returnValue(pending);
      s.component.selectedId.set('ln-one');
      const reads = s.api.loadProjectFresh.calls.count();
      await s.component.splitSelected();
      expect(s.api.splitLine).toHaveBeenCalledOnceWith('ln-one', 120);
      pending.next(reply);
      expect(s.component.unknownOutcome()).toBe(!accepted);
      if (accepted) {
        expect(s.api.loadProjectFresh.calls.count()).toBe(reads + 1);
        return;
      }
      expect(s.component.selectedId()).toBe('ln-one');
      expect(s.component.unresolvedWrites).toEqual([{ kind: 'splitLine', line: s.original,
        middle: 120, projectId: 'col1', surfaceId: 'surf1' }]);
      await s.component.splitSelected(); s.component.reset();
      expect(s.api.splitLine).toHaveBeenCalledTimes(1);
      expect(s.api.loadProjectFresh.calls.count()).toBe(reads);
    });
  }

  it('treats split completion without replacement IDs as unknown', async () => {
    const s = setup(true); const pending = new Subject<unknown>(); s.api.splitLine.and.returnValue(pending);
    s.component.selectedId.set('ln-one'); await s.component.splitSelected(); pending.complete();
    expect(s.component.unknownOutcome()).toBeTrue(); expect(s.component.changingStructure()).toBeFalse();
    expect(s.component.unresolvedWrites.length).toBe(1);
    await s.component.splitSelected(); expect(s.api.splitLine).toHaveBeenCalledTimes(1);
  });

  it('treats merge completion without a line ID as unknown', async () => {
    const s = setup(true); const pending = new Subject<unknown>(); s.api.mergeLines.and.returnValue(pending);
    s.component.selectedId.set('ln-one'); await s.component.mergeSelectedWithNext(); pending.complete();
    expect(s.component.unknownOutcome()).toBeTrue(); expect(s.component.changingStructure()).toBeFalse();
    expect(s.component.unresolvedWrites.length).toBe(1);
    await s.component.mergeSelectedWithNext(); expect(s.api.mergeLines).toHaveBeenCalledTimes(1);
  });

  for (const lineId of ['ln-one', 'ln-two']) {
    it(`handles a merge acknowledgement naming ${lineId}`, async () => {
      const s = setup(true); const pending = new Subject<unknown>();
      s.api.mergeLines.and.returnValue(pending);
      s.component.selectedId.set('ln-one');
      const reads = s.api.loadProjectFresh.calls.count();
      await s.component.mergeSelectedWithNext();
      expect(s.api.mergeLines).toHaveBeenCalledOnceWith('ln-one', 'ln-two');
      pending.next({ lineId });
      if (lineId === 'ln-one') {
        expect(s.component.unknownOutcome()).toBeFalse();
        expect(s.api.loadProjectFresh.calls.count()).toBe(reads + 1);
        return;
      }
      expect(s.component.unknownOutcome()).toBeTrue();
      expect(s.component.selectedId()).toBe('ln-one');
      expect(s.component.unresolvedWrites).toEqual([{ kind: 'mergeLines', first: 'ln-one', second: 'ln-two',
        projectId: 'col1', surfaceId: 'surf1' }]);
      await s.component.mergeSelectedWithNext(); s.component.reset();
      expect(s.api.mergeLines).toHaveBeenCalledTimes(1);
      expect(s.api.loadProjectFresh.calls.count()).toBe(reads);
    });
  }

  it('shows a refused structural draft as awaiting fresh-read reconciliation', async () => {
    const s = setup(); const pending = new Subject<unknown>(); s.api.addCaptureLine.and.returnValue(pending);
    const draft = { display: s.descriptor, polygon: [{ x: 10, y: 10 }, { x: 30, y: 10 }, { x: 30, y: 30 }],
      baseline: [{ x: 10, y: 25 }, { x: 30, y: 25 }], expectedLineIds: ['ln-one'], expectedRegionIds: ['reg-one'] };
    s.component.newLineDraft.set(draft); s.component.changingStructure.set(true); await s.component.submitNewLine(draft);
    pending.error({ status: 409 }); s.fixture.detectChanges();
    const discard = Array.from(s.fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
      .find(button => button.textContent?.trim() === 'Discard new line box');
    expect(discard?.disabled).toBeTrue(); expect(s.component.unknownOutcome()).toBeFalse();
    s.component.reset(); expect(s.component.newLineDraft()).toBeNull(); expect(s.component.hasNavigationWork()).toBeFalse();
  });

  it('fences region-order preparation across an access boundary', async () => {
    const s = setup(true, true, true, true); s.component.move('reg-one', 1);
    let resolve!: (store: GeometryRegionOrderRecoveryStore) => void;
    spyOn(s.component, 'loadRegionOrderRecovery').and.returnValue(new Promise<GeometryRegionOrderRecoveryStore>(done => { resolve = done; }));
    const saving = s.component.saveOrder(); expect(s.component.savingOrder()).toBeTrue();
    const access = s.component.scope.access, state = access.state();
    s.component.onWorkspaceState({ ...state, status: 'suspended', principal: null }); s.component.onWorkspaceState(state);
    s.display(s.descriptor); resolve(new GeometryRegionOrderRecoveryStore()); await saving;
    expect(s.api.updateCaptureReadingOrder).not.toHaveBeenCalled(); expect(localStorage.length).toBe(0);
    expect(s.component.savingOrder()).toBeFalse();
  });

  it('fences line-order preparation across an access boundary', async () => {
    const s = setup(true, true); s.component.moveLine('ln-one', 1);
    let resolve!: (store: GeometryOrderRecoveryStore) => void;
    spyOn(s.component, 'loadLineOrderRecovery').and.returnValue(new Promise<GeometryOrderRecoveryStore>(done => { resolve = done; }));
    const saving = s.component.saveLineOrder(); expect(s.component.savingLineOrder()).toBeTrue();
    const access = s.component.scope.access, state = access.state();
    s.component.onWorkspaceState({ ...state, status: 'suspended', principal: null }); s.component.onWorkspaceState(state);
    s.display(s.descriptor); resolve(new GeometryOrderRecoveryStore()); await saving;
    expect(s.api.updateCaptureLineOrder).not.toHaveBeenCalled(); expect(localStorage.length).toBe(0);
    expect(s.component.savingLineOrder()).toBeFalse();
  });

  it('treats region-order completion without an exact response as unknown', async () => {
    const s = setup(true, true); const pending = new Subject<unknown>(); s.api.updateCaptureReadingOrder.and.returnValue(pending);
    s.component.move('reg-one', 1); await s.component.saveOrder(); pending.complete();
    expect(s.component.unknownOutcome()).toBeTrue(); expect(s.component.savingOrder()).toBeFalse();
    await s.component.saveOrder(); expect(s.api.updateCaptureReadingOrder).toHaveBeenCalledTimes(1);
  });

  it('treats line-order completion without an exact response as unknown', async () => {
    const s = setup(true, true); const pending = new Subject<unknown>(); s.api.updateCaptureLineOrder.and.returnValue(pending);
    s.component.moveLine('ln-one', 1); await s.component.saveLineOrder(); pending.complete();
    expect(s.component.unknownOutcome()).toBeTrue(); expect(s.component.savingLineOrder()).toBeFalse();
    await s.component.saveLineOrder(); expect(s.api.updateCaptureLineOrder).toHaveBeenCalledTimes(1);
  });

  it('hydrates order evidence when the raster loads before the fresh project payload', async () => {
    const s = setup(true, true, true, true);
    const changed = { ...s.descriptor, derivativeId: 'e'.repeat(64) };
    const regionStore = new GeometryRegionOrderRecoveryStore(localStorage);
    const lineStore = new GeometryOrderRecoveryStore(localStorage);
    expect(regionStore.prepare(regionStore.scope(TEST_WORKSPACE_OWNER, changed)!,
      ['reg-two', 'reg-one'], ['reg-one', 'reg-other-frame', 'reg-two'], ['reg-two', 'reg-other-frame', 'reg-one'],
      () => 'region-before-payload').ok).toBeTrue();
    expect(lineStore.prepare(lineStore.scope(TEST_WORKSPACE_OWNER, changed, 'reg-one')!,
      ['ln-two', 'ln-one'], ['ln-one', 'ln-off-frame', 'ln-two'], ['ln-two', 'ln-off-frame', 'ln-one'],
      () => 'line-before-payload').ok).toBeTrue();
    await s.component.loadRegionOrderRecovery(); await s.component.loadLineOrderRecovery();
    const pending = new Subject<typeof s.payload>(); s.api.loadProjectFresh.and.returnValue(pending);
    s.display(changed, GeneratedPngUrl);
    expect(s.component.recoveredRegionOrders()).toEqual([]); expect(s.component.recoveredLineOrders()).toEqual([]);
    pending.next(s.payload); await s.fixture.whenStable(); s.fixture.detectChanges();
    expect(s.component.recoveredRegionOrders().map((record: { operationId: string }) => record.operationId)).toEqual(['region-before-payload']);
    expect(s.component.recoveredLineOrders().map((record: { operationId: string }) => record.operationId)).toEqual(['line-before-payload']);
  });

  for (const state of ['prepared', 'acknowledged'] as const) {
    it(`reloads exact ${state} line-order evidence read-only without dispatch`, async () => {
      const first = setup(true, true, true, true);
      const store = new GeometryOrderRecoveryStore(localStorage);
      const scope = store.scope(TEST_WORKSPACE_OWNER, first.descriptor, 'reg-one')!;
      const submitted = ['ln-two', 'ln-one'];
      const expected = ['ln-one', 'ln-off-frame', 'ln-two'];
      const result = ['ln-two', 'ln-off-frame', 'ln-one'];
      const saved = store.prepare(scope, submitted, expected, result, () => 'generated-recovery');
      expect(saved.ok).toBeTrue();
      if (state === 'acknowledged') expect(store.acknowledge('generated-recovery', { regionId: 'reg-one', lineIds: result }).ok).toBeTrue();
      first.fixture.destroy(); TestBed.resetTestingModule();

      const reloaded = setup(true, true, true, true);
      await reloaded.component.refreshRecoveredLineOrders();
      await reloaded.fixture.whenStable(); reloaded.fixture.detectChanges();
      expect(reloaded.api.updateCaptureLineOrder).not.toHaveBeenCalled();
      expect(reloaded.component.lineOrder()).toEqual(['ln-one', 'ln-two']);
      expect(reloaded.component.recoveredLineOrders()).toEqual([jasmine.objectContaining({
        operationId: 'generated-recovery', state, submitted, expected, resultFull: result,
      })]);
      const details = reloaded.fixture.nativeElement.querySelector('[data-recovered-line-order-evidence]') as HTMLDetailsElement;
      expect(details?.querySelector('[data-recovered-submitted-order]')?.textContent).toBe('ln-two, ln-one');
      expect(details?.querySelector('[data-recovered-expected-order]')?.textContent).toBe('ln-one, ln-off-frame, ln-two');
      reloaded.fixture.destroy();
    });
  }

  it('does not hydrate recovery evidence for a changed owner or source frame', async () => {
    const first = setup(true, true, true, true);
    const store = new GeometryOrderRecoveryStore(localStorage);
    store.prepare(store.scope(TEST_WORKSPACE_OWNER, { ...first.descriptor, sourceFrameRef: 'cap2', derivativeId: 'e'.repeat(64) }, 'reg-one')!,
      ['ln-two', 'ln-one'], ['ln-one', 'ln-off-frame', 'ln-two'], ['ln-two', 'ln-off-frame', 'ln-one'], () => 'wrong-frame');
    store.prepare(store.scope({ ...TEST_WORKSPACE_OWNER, accountId: 'other-account' }, first.descriptor, 'reg-one')!,
      ['ln-two', 'ln-one'], ['ln-one', 'ln-off-frame', 'ln-two'], ['ln-two', 'ln-off-frame', 'ln-one'], () => 'wrong-owner');
    first.fixture.destroy(); TestBed.resetTestingModule();
    const reloaded = setup(true, true, true, true);
    await reloaded.component.refreshRecoveredLineOrders();
    await reloaded.fixture.whenStable(); reloaded.fixture.detectChanges();
    expect(reloaded.component.recoveredLineOrders()).toEqual([]);
    expect(reloaded.fixture.nativeElement.querySelector('[data-recovered-line-order-evidence]')).toBeNull();
    reloaded.fixture.destroy();
  });

  it('preserves prepared evidence before dispatch and acknowledges only the exact full response', async () => {
    const s = setup(true, true, true, true); const pending = new Subject<unknown>();
    s.api.updateCaptureLineOrder.and.returnValue(pending);
    s.component.moveLine('ln-one', 1); await s.component.saveLineOrder();
    expect(s.api.updateCaptureLineOrder).toHaveBeenCalledTimes(1);
    expect(localStorage.length).toBe(1);
    const store = new GeometryOrderRecoveryStore(localStorage);
    const inspected = store.inspect(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'reg-one')!);
    expect(inspected.records[0].state).toBe('prepared');
    pending.next({ regionId: 'reg-one', lineIds: ['ln-two', 'ln-off-frame', 'ln-one'] });
    expect(localStorage.length).toBe(2);
    expect(store.inspect(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'reg-one')!).records[0].state).toBe('acknowledged');
  });

  it('keeps a transport-loss line-order outcome prepared, unknown and non-replayable', async () => {
    const s = setup(true, true, true, true); const pending = new Subject<unknown>();
    s.api.updateCaptureLineOrder.and.returnValue(pending);
    s.component.moveLine('ln-one', 1); await s.component.saveLineOrder(); pending.error({ status: 0 });
    expect(s.component.unknownOutcome()).toBeTrue(); expect(localStorage.length).toBe(1);
    const store = new GeometryOrderRecoveryStore(localStorage);
    expect(store.inspect(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'reg-one')!).records[0].state).toBe('prepared');
    await s.component.saveLineOrder(); expect(s.api.updateCaptureLineOrder).toHaveBeenCalledTimes(1);
  });

  it('blocks line-order dispatch when prepared recovery cannot be persisted', async () => {
    const s = setup(true, true, true, true);
    spyOn(Storage.prototype, 'setItem').and.throwError('generated quota');
    s.component.moveLine('ln-one', 1); await s.component.saveLineOrder();
    expect(s.api.updateCaptureLineOrder).not.toHaveBeenCalled();
    expect(s.component.lineOrderRecoveryStatus()).toContain('was not sent');
    expect(s.component.lineOrder()).toEqual(['ln-two', 'ln-one']);
  });

  for (const state of ['prepared', 'acknowledged'] as const) {
    it(`reloads exact ${state} region-order evidence read-only without dispatch`, async () => {
      const first = setup(true, true, true, true);
      const store = new GeometryRegionOrderRecoveryStore(localStorage);
      const scope = store.scope(TEST_WORKSPACE_OWNER, first.descriptor)!;
      const submitted = ['reg-two', 'reg-one'];
      const expected = ['reg-one', 'reg-other-frame', 'reg-two'];
      const result = ['reg-two', 'reg-other-frame', 'reg-one'];
      const saved = store.prepare(scope, submitted, expected, result, () => 'generated-region-recovery');
      expect(saved.ok).toBeTrue();
      if (state === 'acknowledged')
        expect(store.acknowledge('generated-region-recovery', { surfaceId: 'surf1', regionIds: result }).ok).toBeTrue();
      first.fixture.destroy(); TestBed.resetTestingModule();

      const reloaded = setup(true, true, true, true);
      await reloaded.component.refreshRecoveredRegionOrders();
      await reloaded.fixture.whenStable(); reloaded.fixture.detectChanges();
      expect(reloaded.api.updateCaptureReadingOrder).not.toHaveBeenCalled();
      expect(reloaded.component.regions().map((region: { id: string }) => region.id)).toEqual(['reg-one', 'reg-two']);
      expect(reloaded.component.recoveredRegionOrders()).toEqual([jasmine.objectContaining({
        operationId: 'generated-region-recovery', state, submitted, expected, resultFull: result,
      })]);
      const details = reloaded.fixture.nativeElement.querySelector('[data-recovered-region-order-evidence]') as HTMLDetailsElement;
      expect(details?.querySelector('[data-recovered-region-submitted-order]')?.textContent).toBe('reg-two, reg-one');
      expect(details?.querySelector('[data-recovered-region-expected-order]')?.textContent).toBe('reg-one, reg-other-frame, reg-two');
      reloaded.fixture.destroy();
    });
  }

  it('does not hydrate region-order recovery evidence for a changed owner or source frame', async () => {
    const first = setup(true, true, true, true);
    const store = new GeometryRegionOrderRecoveryStore(localStorage);
    const submitted = ['reg-two', 'reg-one'];
    const expected = ['reg-one', 'reg-other-frame', 'reg-two'];
    const result = ['reg-two', 'reg-other-frame', 'reg-one'];
    store.prepare(store.scope(TEST_WORKSPACE_OWNER, { ...first.descriptor, sourceFrameRef: 'cap2', derivativeId: 'e'.repeat(64) })!,
      submitted, expected, result, () => 'wrong-frame');
    store.prepare(store.scope({ ...TEST_WORKSPACE_OWNER, accountId: 'other-account' }, first.descriptor)!,
      submitted, expected, result, () => 'wrong-owner');
    first.fixture.destroy(); TestBed.resetTestingModule();
    const reloaded = setup(true, true, true, true);
    await reloaded.component.refreshRecoveredRegionOrders();
    await reloaded.fixture.whenStable(); reloaded.fixture.detectChanges();
    expect(reloaded.component.recoveredRegionOrders()).toEqual([]);
    expect(reloaded.fixture.nativeElement.querySelector('[data-recovered-region-order-evidence]')).toBeNull();
    reloaded.fixture.destroy();
  });

  it('preserves region-order evidence before dispatch and acknowledges only the exact full response', async () => {
    const s = setup(true, true, true, true); const pending = new Subject<unknown>();
    s.api.updateCaptureReadingOrder.and.returnValue(pending);
    s.component.move('reg-one', 1); await s.component.saveOrder();
    expect(s.api.updateCaptureReadingOrder).toHaveBeenCalledTimes(1);
    expect(localStorage.length).toBe(1);
    const store = new GeometryRegionOrderRecoveryStore(localStorage);
    const inspected = store.inspect(store.scope(TEST_WORKSPACE_OWNER, s.descriptor)!);
    expect(inspected.records[0].state).toBe('prepared');
    pending.next({ surfaceId: 'surf1', regionIds: ['reg-two', 'reg-other-frame', 'reg-one'] });
    expect(localStorage.length).toBe(2);
    expect(store.inspect(store.scope(TEST_WORKSPACE_OWNER, s.descriptor)!).records[0].state).toBe('acknowledged');
  });

  it('keeps a transport-loss region-order outcome prepared, unknown and non-replayable', async () => {
    const s = setup(true, true, true, true); const pending = new Subject<unknown>();
    s.api.updateCaptureReadingOrder.and.returnValue(pending);
    s.component.move('reg-one', 1); await s.component.saveOrder(); pending.error({ status: 0 });
    expect(s.component.unknownOutcome()).toBeTrue(); expect(localStorage.length).toBe(1);
    const store = new GeometryRegionOrderRecoveryStore(localStorage);
    expect(store.inspect(store.scope(TEST_WORKSPACE_OWNER, s.descriptor)!).records[0].state).toBe('prepared');
    await s.component.saveOrder(); expect(s.api.updateCaptureReadingOrder).toHaveBeenCalledTimes(1);
  });

  it('blocks region-order dispatch when prepared recovery cannot be persisted', async () => {
    const s = setup(true, true, true, true);
    spyOn(Storage.prototype, 'setItem').and.throwError('generated quota');
    s.component.move('reg-one', 1); await s.component.saveOrder();
    expect(s.api.updateCaptureReadingOrder).not.toHaveBeenCalled();
    expect(s.component.regionOrderRecoveryStatus()).toContain('was not sent');
    expect(s.component.regions().map((region: { id: string }) => region.id)).toEqual(['reg-two', 'reg-one']);
  });

  for (const state of ['prepared', 'acknowledged'] as const) {
    it(`reloads exact ${state} line-geometry evidence read-only without dispatch`, async () => {
      const first = setup(); first.move(10);
      const submitted = structuredClone(first.component.lines()[0]);
      const expected = structuredClone(first.component.original().get('ln-one'));
      const store = new LineGeometryRecoveryStore(localStorage);
      const scope = store.scope(TEST_WORKSPACE_OWNER, first.descriptor, 'ln-one', 'reg-one')!;
      const saved = store.prepare(scope, { polygon: submitted.polygon, baseline: submitted.baseline },
        { polygon: expected.polygon, baseline: expected.baseline }, () => 'generated-geometry-recovery');
      expect(saved.ok).toBeTrue();
      if (state === 'acknowledged')
        expect(store.acknowledge('generated-geometry-recovery', { lineId: 'ln-one', frameRef: first.descriptor.sourceFrameRef,
          polygon: submitted.polygon, baseline: submitted.baseline }).ok).toBeTrue();
      first.fixture.destroy(); TestBed.resetTestingModule();

      const reloaded = setup(); reloaded.component.selectedId.set('ln-one');
      await reloaded.component.refreshRecoveredLineGeometry();
      await reloaded.fixture.whenStable(); reloaded.fixture.detectChanges();
      expect(reloaded.api.updateCaptureLineGeometry).not.toHaveBeenCalled();
      expect(reloaded.component.lines()[0].polygon[0]).toEqual({ x: 100, y: 100 });
      expect(reloaded.component.recoveredLineGeometry()).toEqual([jasmine.objectContaining({
        operationId: 'generated-geometry-recovery', state,
        submitted: { polygon: submitted.polygon, baseline: submitted.baseline },
        expected: { polygon: expected.polygon, baseline: expected.baseline },
      })]);
      const details = reloaded.fixture.nativeElement.querySelector('[data-recovered-line-geometry-evidence]') as HTMLDetailsElement;
      expect(details?.querySelector('[data-recovered-submitted-polygon]')?.textContent).toBe('110,100; 210,100; 210,140; 110,140');
      expect(details?.querySelector('[data-recovered-expected-polygon]')?.textContent).toBe('100,100; 200,100; 200,140; 100,140');
      reloaded.fixture.destroy();
    });
  }

  it('does not hydrate line-geometry recovery evidence for a changed owner, frame, line or region', async () => {
    const first = setup(); first.move(10);
    const submitted = structuredClone(first.component.lines()[0]);
    const expected = structuredClone(first.component.original().get('ln-one'));
    const geometry = { polygon: submitted.polygon, baseline: submitted.baseline };
    const baseline = { polygon: expected.polygon, baseline: expected.baseline };
    const store = new LineGeometryRecoveryStore(localStorage);
    store.prepare(store.scope(TEST_WORKSPACE_OWNER, { ...first.descriptor, sourceFrameRef: 'cap2', derivativeId: 'e'.repeat(64) }, 'ln-one', 'reg-one')!,
      geometry, baseline, () => 'wrong-frame');
    store.prepare(store.scope({ ...TEST_WORKSPACE_OWNER, accountId: 'other-account' }, first.descriptor, 'ln-one', 'reg-one')!,
      geometry, baseline, () => 'wrong-owner');
    store.prepare(store.scope(TEST_WORKSPACE_OWNER, first.descriptor, 'ln-other', 'reg-one')!,
      geometry, baseline, () => 'wrong-line');
    store.prepare(store.scope(TEST_WORKSPACE_OWNER, first.descriptor, 'ln-one', 'reg-other')!,
      geometry, baseline, () => 'wrong-region');
    first.fixture.destroy(); TestBed.resetTestingModule();
    const reloaded = setup(); reloaded.component.selectedId.set('ln-one');
    await reloaded.component.refreshRecoveredLineGeometry();
    await reloaded.fixture.whenStable(); reloaded.fixture.detectChanges();
    expect(reloaded.component.recoveredLineGeometry()).toEqual([]);
    expect(reloaded.fixture.nativeElement.querySelector('[data-recovered-line-geometry-evidence]')).toBeNull();
    reloaded.fixture.destroy();
  });

  it('preserves line-geometry evidence before dispatch and acknowledges only the exact response', async () => {
    const s = setup(); const pending = new Subject<unknown>();
    s.api.updateCaptureLineGeometry.and.returnValue(pending);
    s.move(10); await s.component.saveGeometry();
    expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1); expect(localStorage.length).toBe(1);
    const store = new LineGeometryRecoveryStore(localStorage);
    const scope = store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'ln-one', 'reg-one')!;
    expect(store.inspect(scope).records[0].state).toBe('prepared');
    const [, lineId, polygon, baseline] = s.api.updateCaptureLineGeometry.calls.mostRecent().args;
    pending.next({ lineId, frameRef: s.descriptor.sourceFrameRef, polygon, baseline });
    expect(localStorage.length).toBe(2); expect(store.inspect(scope).records[0].state).toBe('acknowledged');
  });

  it('keeps a transport-loss line-geometry outcome prepared, unknown and non-replayable', async () => {
    const s = setup(); const pending = new Subject<unknown>();
    s.api.updateCaptureLineGeometry.and.returnValue(pending);
    s.move(10); await s.component.saveGeometry(); pending.error({ status: 0 });
    expect(s.component.unknownOutcome()).toBeTrue(); expect(localStorage.length).toBe(1);
    const store = new LineGeometryRecoveryStore(localStorage);
    expect(store.inspect(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'ln-one', 'reg-one')!).records[0].state).toBe('prepared');
    await s.component.saveGeometry(); expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1);
  });

  it('blocks line-geometry dispatch when prepared recovery cannot be persisted', async () => {
    const s = setup();
    spyOn(Storage.prototype, 'setItem').and.throwError('generated quota');
    s.move(10); await s.component.saveGeometry();
    expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled();
    expect(s.component.lineGeometryRecoveryStatus()).toContain('was not sent');
    expect(s.component.lines()[0].polygon[0]).toEqual({ x: 110, y: 100 });
  });

  it('offers no recovery download when no evidence is visible', () => {
    const s = setup(); s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('[data-download-recovery-evidence]')).toBeNull();
    expect(s.component.canDownloadRecoveredEvidence()).toBeFalse();
  });

  it('downloads only visible owner/frame evidence even while the editor is read-only', async () => {
    const s = setup(true, true); s.move(10);
    const submitted = structuredClone(s.component.lines()[0]);
    const expected = structuredClone(s.component.original().get('ln-one'));
    const geometryStore = new LineGeometryRecoveryStore(localStorage);
    expect(geometryStore.prepare(geometryStore.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'ln-one', 'reg-one')!,
      { polygon: submitted.polygon, baseline: submitted.baseline },
      { polygon: expected.polygon, baseline: expected.baseline }, () => 'export-geometry').ok).toBeTrue();
    const regionStore = new GeometryRegionOrderRecoveryStore(localStorage);
    expect(regionStore.prepare(regionStore.scope(TEST_WORKSPACE_OWNER, s.descriptor)!,
      ['reg-two', 'reg-one'], ['reg-one', 'reg-two'], ['reg-two', 'reg-one'], () => 'export-regions').ok).toBeTrue();
    s.component.selectedId.set('ln-one');
    await s.component.refreshRecoveredLineGeometry(); await s.component.refreshRecoveredRegionOrders();
    s.fixture.componentRef.setInput('readOnly', true); s.fixture.detectChanges();
    const button = s.fixture.nativeElement.querySelector('[data-download-recovery-evidence]') as HTMLButtonElement;
    expect(button.disabled).toBeFalse();
    const blobs: Blob[] = [];
    const created = spyOn(URL, 'createObjectURL').and.callFake(blob => { blobs.push(blob as Blob); return 'blob:recovery-export'; });
    const revoked = spyOn(URL, 'revokeObjectURL');
    const clicked = spyOn(HTMLAnchorElement.prototype, 'click');
    await s.component.downloadRecoveredEvidence();
    expect(created).toHaveBeenCalledTimes(1); expect(clicked).toHaveBeenCalledTimes(1);
    expect(revoked).toHaveBeenCalledOnceWith('blob:recovery-export');
    const packet = JSON.parse(await blobs[0].text());
    expect(packet.format).toBe('leviathan.geometry-recovery-evidence');
    expect(packet.records.lineGeometry.map((entry: { operationId: string }) => entry.operationId)).toEqual(['export-geometry']);
    expect(packet.records.regionOrders.map((entry: { operationId: string }) => entry.operationId)).toEqual(['export-regions']);
    expect(packet.records.lineCreations).toEqual([]); expect(packet.records.lineRestructures).toEqual([]); expect(packet.records.lineOrders).toEqual([]);
    expect(packet.records.lineGeometry[0].scope.accountId).toBe(TEST_WORKSPACE_OWNER.accountId);
    expect(s.component.recoveryCopyStatus()).toContain('2 read-only records');
    expect(s.component.recoveryCopyBusy()).toBeFalse();
    expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled(); expect(s.api.updateCaptureReadingOrder).not.toHaveBeenCalled();
  });

  it('does not download after the fresh geometry context becomes stale', async () => {
    const s = setup(); s.move(10);
    const store = new LineGeometryRecoveryStore(localStorage);
    const submitted = structuredClone(s.component.lines()[0]);
    const expected = structuredClone(s.component.original().get('ln-one'));
    expect(store.prepare(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'ln-one', 'reg-one')!,
      { polygon: submitted.polygon, baseline: submitted.baseline },
      { polygon: expected.polygon, baseline: expected.baseline }, () => 'stale-export').ok).toBeTrue();
    s.component.selectedId.set('ln-one'); await s.component.refreshRecoveredLineGeometry(); s.fixture.detectChanges();
    s.component.loadedProjectGeneration = -1; s.fixture.detectChanges();
    const button = s.fixture.nativeElement.querySelector('[data-download-recovery-evidence]') as HTMLButtonElement;
    expect(button.disabled).toBeTrue();
    const created = spyOn(URL, 'createObjectURL');
    await s.component.downloadRecoveredEvidence();
    expect(created).not.toHaveBeenCalled();
  });

  it('rechecks the owner/frame after lazy export serialization before creating a URL', async () => {
    const s = setup(); s.move(10);
    const store = new LineGeometryRecoveryStore(localStorage);
    const submitted = structuredClone(s.component.lines()[0]);
    const expected = structuredClone(s.component.original().get('ln-one'));
    expect(store.prepare(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'ln-one', 'reg-one')!,
      { polygon: submitted.polygon, baseline: submitted.baseline },
      { polygon: expected.polygon, baseline: expected.baseline }, () => 'boundary-export').ok).toBeTrue();
    s.component.selectedId.set('ln-one'); await s.component.refreshRecoveredLineGeometry(); s.fixture.detectChanges();
    let checks = 0;
    spyOn(s.component, 'recoveredContextCurrent').and.callFake(() => ++checks === 1);
    const created = spyOn(URL, 'createObjectURL');
    const revoked = spyOn(URL, 'revokeObjectURL');
    await s.component.downloadRecoveredEvidence();
    expect(checks).toBe(2); expect(created).not.toHaveBeenCalled(); expect(revoked).not.toHaveBeenCalled();
    expect(s.component.recoveryCopyBusy()).toBeFalse();
    expect(s.component.recoveryCopyStatus()).toContain('context changed before the copy was prepared');
    expect(s.component.recoveryCopyStatus()).not.toContain('Preparing');
  });

  it('retains local evidence and clears the busy state when the browser copy fails', async () => {
    const s = setup(); s.move(10);
    const store = new LineGeometryRecoveryStore(localStorage);
    const submitted = structuredClone(s.component.lines()[0]);
    const expected = structuredClone(s.component.original().get('ln-one'));
    expect(store.prepare(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'ln-one', 'reg-one')!,
      { polygon: submitted.polygon, baseline: submitted.baseline },
      { polygon: expected.polygon, baseline: expected.baseline }, () => 'failed-export').ok).toBeTrue();
    s.component.selectedId.set('ln-one'); await s.component.refreshRecoveredLineGeometry(); s.fixture.detectChanges();
    spyOn(URL, 'createObjectURL').and.throwError('generated browser failure');
    await s.component.downloadRecoveredEvidence();
    expect(s.component.recoveryCopyStatus()).toContain('could not be copied');
    expect(s.component.recoveryCopyBusy()).toBeFalse();
    expect(s.component.recoveredLineGeometry().length).toBe(1);
    expect(localStorage.length).toBe(1);
  });

  it('blocks editing and conceals evidence when another tab changes recovery storage', async () => {
    const s = setup(); s.move(10);
    const store = new LineGeometryRecoveryStore(localStorage);
    const submitted = structuredClone(s.component.lines()[0]);
    const expected = structuredClone(s.component.original().get('ln-one'));
    expect(store.prepare(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'ln-one', 'reg-one')!,
      { polygon: submitted.polygon, baseline: submitted.baseline },
      { polygon: expected.polygon, baseline: expected.baseline }, () => 'cross-tab-evidence').ok).toBeTrue();
    s.component.selectedId.set('ln-one'); await s.component.refreshRecoveredLineGeometry(); s.fixture.detectChanges();
    expect(s.component.recoveredLineGeometry().length).toBe(1); expect(s.component.workspaceCanEdit()).toBeTrue();
    window.dispatchEvent(new StorageEvent('storage', { key: 'leviathan:line-geometry-recovery:v1:generated', storageArea: localStorage }));
    s.fixture.detectChanges();
    expect(s.component.recoveryStorageChanged()).toBeTrue();
    expect(s.component.recoveredLineGeometry()).toEqual([]);
    expect(s.component.workspaceCanEdit()).toBeFalse();
    expect(s.component.recoveryStorageStatus()).toContain('another tab');
    const button = s.fixture.nativeElement.querySelector('[data-refresh-recovery-evidence]') as HTMLButtonElement;
    expect(button.disabled).toBeFalse();
    await s.component.splitSelected();
    expect(s.api.splitLine).not.toHaveBeenCalled();
  });

  it('ignores unrelated storage keys and other storage areas', () => {
    const s = setup(); s.fixture.detectChanges();
    window.dispatchEvent(new StorageEvent('storage', { key: 'leviathan:workspace-draft:v1:generated', storageArea: localStorage }));
    window.dispatchEvent(new StorageEvent('storage', { key: 'leviathan:line-geometry-recovery:v1:generated', storageArea: sessionStorage }));
    expect(s.component.recoveryStorageChanged()).toBeFalse();
    expect(s.component.workspaceCanEdit()).toBeTrue();
  });

  it('treats a cross-tab storage clear as a recovery change and resumes editing only after re-inspection', async () => {
    const s = setup(); s.move(10);
    const store = new LineGeometryRecoveryStore(localStorage);
    const submitted = structuredClone(s.component.lines()[0]);
    const expected = structuredClone(s.component.original().get('ln-one'));
    expect(store.prepare(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'ln-one', 'reg-one')!,
      { polygon: submitted.polygon, baseline: submitted.baseline },
      { polygon: expected.polygon, baseline: expected.baseline }, () => 'cross-tab-clear').ok).toBeTrue();
    s.component.selectedId.set('ln-one'); await s.component.refreshRecoveredLineGeometry(); s.fixture.detectChanges();
    window.dispatchEvent(new StorageEvent('storage', { key: null, storageArea: localStorage }));
    expect(s.component.recoveryStorageChanged()).toBeTrue();
    await s.component.refreshRecoveryAfterStorageChange();
    expect(s.component.recoveryStorageChanged()).toBeFalse();
    expect(s.component.recoveredLineGeometry().length).toBe(1);
    expect(s.component.workspaceCanEdit()).toBeTrue();
    expect(s.component.recoveryStorageStatus()).toContain('re-inspected');
  });

  it('keeps writes blocked when cross-tab re-inspection cannot verify stored evidence', async () => {
    const s = setup(); s.fixture.detectChanges();
    window.dispatchEvent(new StorageEvent('storage', { key: 'leviathan:geometry-order-recovery:v1:generated', storageArea: localStorage }));
    spyOn(s.component, 'refreshRecoveredRegionOrders').and.resolveTo(false);
    await s.component.refreshRecoveryAfterStorageChange();
    expect(s.component.recoveryStorageChanged()).toBeTrue();
    expect(s.component.workspaceCanEdit()).toBeFalse();
    expect(s.component.recoveryStorageStatus()).toContain('could not be re-inspected');
  });

  it('does not clear the cross-tab block when storage changes again during re-inspection', async () => {
    const s = setup(); s.fixture.detectChanges();
    window.dispatchEvent(new StorageEvent('storage', { key: 'leviathan:geometry-order-recovery:v1:first', storageArea: localStorage }));
    let resolve!: (value: boolean) => void;
    spyOn(s.component, 'refreshRecoveredRegionOrders').and.returnValue(new Promise<boolean>(done => { resolve = done; }));
    const pending = s.component.refreshRecoveryAfterStorageChange();
    window.dispatchEvent(new StorageEvent('storage', { key: 'leviathan:geometry-order-recovery:v1:second', storageArea: localStorage }));
    resolve(true); await pending;
    expect(s.component.recoveryStorageChanged()).toBeTrue();
    expect(s.component.workspaceCanEdit()).toBeFalse();
    expect(s.component.recoveryStorageStatus()).toContain('another tab');
  });

  it('does not download a pre-event snapshot after successful cross-tab re-inspection', async () => {
    const s = setup(); s.move(10);
    const store = new LineGeometryRecoveryStore(localStorage);
    const submitted = structuredClone(s.component.lines()[0]);
    const expected = structuredClone(s.component.original().get('ln-one'));
    expect(store.prepare(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'ln-one', 'reg-one')!,
      { polygon: submitted.polygon, baseline: submitted.baseline },
      { polygon: expected.polygon, baseline: expected.baseline }, () => 'stale-download').ok).toBeTrue();
    s.component.selectedId.set('ln-one'); await s.component.refreshRecoveredLineGeometry(); s.fixture.detectChanges();
    let checks = 0;
    spyOn(s.component, 'recoveredContextCurrent').and.callFake(() => {
      checks++;
      if (checks === 2) {
        window.dispatchEvent(new StorageEvent('storage', { key: 'leviathan:line-geometry-recovery:v1:changed', storageArea: localStorage }));
        s.component.recoveryStorageChanged.set(false); // Simulate a successful re-inspection before the old import resolves.
      }
      return true;
    });
    const created = spyOn(URL, 'createObjectURL');
    await s.component.downloadRecoveredEvidence();
    expect(checks).toBe(2); expect(created).not.toHaveBeenCalled();
    expect(s.component.recoveryCopyStatus()).not.toContain('Preparing');
  });

  it('does not let a stale download clear a newer copy busy state or status', async () => {
    const s = setup(); s.move(10);
    const store = new LineGeometryRecoveryStore(localStorage);
    const submitted = structuredClone(s.component.lines()[0]);
    const expected = structuredClone(s.component.original().get('ln-one'));
    expect(store.prepare(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'ln-one', 'reg-one')!,
      { polygon: submitted.polygon, baseline: submitted.baseline },
      { polygon: expected.polygon, baseline: expected.baseline }, () => 'overlapping-download').ok).toBeTrue();
    s.component.selectedId.set('ln-one'); await s.component.refreshRecoveredLineGeometry(); s.fixture.detectChanges();
    let checks = 0;
    spyOn(s.component, 'recoveredContextCurrent').and.callFake(() => {
      checks++;
      if (checks === 2) {
        s.component.recoveryCopyAttempt++;
        s.component.recoveryCopyBusy.set(true); s.component.recoveryCopyStatus.set('newer copy in progress');
      }
      return true;
    });
    const created = spyOn(URL, 'createObjectURL');
    await s.component.downloadRecoveredEvidence();
    expect(created).not.toHaveBeenCalled();
    expect(s.component.recoveryCopyBusy()).toBeTrue();
    expect(s.component.recoveryCopyStatus()).toBe('newer copy in progress');
  });

  it('exports every exact-frame recovery target even when none is currently visible', async () => {
    const s = setup(); const store = new LineGeometryRecoveryStore(localStorage);
    const expected = { polygon: s.original.polygon, baseline: s.original.baseline };
    const submitted = { polygon: s.original.polygon.map((point: { x: number; y: number }) => ({ x: point.x + 10, y: point.y })), baseline: s.original.baseline };
    expect(store.prepare(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'ln-one', 'reg-one')!, submitted, expected, () => 'full-one').ok).toBeTrue();
    expect(store.prepare(store.scope(TEST_WORKSPACE_OWNER, s.descriptor, 'ln-deleted', null)!, submitted, expected, () => 'full-deleted').ok).toBeTrue();
    expect(store.prepare(store.scope({ ...TEST_WORKSPACE_OWNER, accountId: 'usr-other' }, s.descriptor, 'ln-one', 'reg-one')!, submitted, expected, () => 'full-foreign').ok).toBeTrue();
    s.component.selectedId.set(null); s.fixture.componentRef.setInput('readOnly', true); s.fixture.detectChanges();
    expect(s.component.recoveredLineGeometry()).toEqual([]);
    const button = s.fixture.nativeElement.querySelector('[data-download-full-recovery-evidence]') as HTMLButtonElement;
    expect(button.disabled).toBeFalse();
    const blobs: Blob[] = [];
    const created = spyOn(URL, 'createObjectURL').and.callFake(blob => { blobs.push(blob as Blob); return 'blob:full-recovery'; });
    const revoked = spyOn(URL, 'revokeObjectURL'); const clicked = spyOn(HTMLAnchorElement.prototype, 'click');
    await s.component.downloadFullRecoveryEvidence();
    expect(created).toHaveBeenCalledTimes(1); expect(clicked).toHaveBeenCalledTimes(1);
    expect(revoked).toHaveBeenCalledOnceWith('blob:full-recovery');
    const packet = JSON.parse(await blobs[0].text());
    expect(packet.format).toBe('leviathan.geometry-recovery-full-export');
    expect(packet.records.lineGeometry.map((record: { operationId: string }) => record.operationId).sort()).toEqual(['full-deleted', 'full-one']);
    expect(s.component.recoveryCopyStatus()).toContain('2 records across 2 target scopes');
    expect(s.component.recoveryCopyStatus()).toMatch(/SHA-256 [a-f0-9]{64}/);
    expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled();
  });

  it('does not download full recovery evidence when a stored key cannot be verified', async () => {
    const s = setup(); localStorage.setItem('leviathan:line-geometry-recovery:v1:malformed', '{}'); s.fixture.detectChanges();
    const created = spyOn(URL, 'createObjectURL');
    await s.component.downloadFullRecoveryEvidence();
    expect(created).not.toHaveBeenCalled();
    expect(s.component.recoveryCopyStatus()).toContain('could not be verified');
    expect(s.component.recoveryCopyBusy()).toBeFalse();
  });

  it('does not finish a full export after a cross-tab change during lazy collection', async () => {
    const s = setup(); s.fixture.detectChanges();
    const digest = globalThis.crypto.subtle.digest.bind(globalThis.crypto.subtle);
    spyOn(globalThis.crypto.subtle, 'digest').and.callFake(async (...args: Parameters<SubtleCrypto['digest']>) => {
      window.dispatchEvent(new StorageEvent('storage', { key: 'leviathan:line-geometry-recovery:v1:changed', storageArea: localStorage }));
      return digest(...args);
    });
    const created = spyOn(URL, 'createObjectURL');
    await s.component.downloadFullRecoveryEvidence();
    expect(created).not.toHaveBeenCalled();
    expect(s.component.recoveryCopyStatus()).not.toContain('Collecting');
  });

});
