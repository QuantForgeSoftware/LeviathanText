import { TestBed } from '@angular/core/testing';
import { of, Subject } from 'rxjs';
import { ApiClient, CaptureDisplayDescriptor, GeometryRegion } from './api-client';
import { GeometryEditor } from './geometry-editor';
import { displayFixture, GeneratedPngUrl } from './capture-display.fixture';
import { provideWorkspaceTestAccess } from './workspace-testing.fixture.spec';

describe('GeometryEditor verified raw display frame', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());
  function setup(regionMode: 'mixed' | 'other-only' | 'none' = 'mixed', delayReloads = false, closedOutline = false, regionOutlines = false) {
    const first = { id: 'ln-first', regionId: 'reg-first', frameRef: 'cap1', polygon: [{ x: 100, y: 100 }, { x: 200, y: 100 }, { x: 200, y: 200 }, { x: 100, y: 200 }], baseline: [{ x: 100, y: 190 }, { x: 200, y: 190 }] };
    if (closedOutline) first.polygon.push({ ...first.polygon[0] });
    const other = { ...first, id: 'ln-other', regionId: 'reg-other', frameRef: 'cap2' };
    const polygon = [{ x: 80, y: 80 }, { x: 220, y: 80 }, { x: 220, y: 220 }, { x: 80, y: 220 }, { x: 80, y: 80 }];
    const regions: GeometryRegion[] = [
      { id: 'reg-first', frameRef: 'cap1', readingOrderIndex: 0, polygon: regionOutlines ? polygon : undefined },
      { id: 'reg-other', frameRef: 'cap2', readingOrderIndex: 1, polygon: regionOutlines ? polygon : undefined },
    ];
    const payload = { id: 'col1', name: 'generated', version: 24, objects: [{ id: 'obj1', surfaces: [{ id: 'surf1', kind: 'page', captures: [{ id: 'cap1' }, { id: 'cap2' }], lines: [first, other], regions }] }] };
    if (regionMode !== 'mixed') {
      payload.objects[0].surfaces[0].regions = regionMode === 'none' ? [] : [payload.objects[0].surfaces[0].regions[1]];
      payload.objects[0].surfaces[0].lines = regionMode === 'none' ? [] : [other];
    }
    let loadCount = 0;
    const pendingReads: Subject<typeof payload>[] = [];
    const api = {
      loadProject: () => of(payload),
      loadProjectFresh: () => {
        if (++loadCount > 1 && delayReloads) { const reply = new Subject<typeof payload>(); pendingReads.push(reply); return reply; }
        return of(payload);
      }, geometryHistory: () => of([]), unplacedLines: () => of([]),
      updateCaptureLineGeometry: jasmine.createSpy('geometry').and.returnValue(of({})),
      updateCaptureRegionOutline: jasmine.createSpy('region outline'),
      addCaptureLine: jasmine.createSpy('addCaptureLine').and.callFake((display, polygon, baseline, _lineIds, _regionIds, regionId) =>
        of({ lineId: 'ln-new', regionId: regionId ?? 'reg-new', frameRef: display.sourceFrameRef, polygon, baseline })),
      updateCaptureReadingOrder: jasmine.createSpy('order').and.returnValue(of({})), updateCaptureLineOrder: jasmine.createSpy('lineOrder').and.returnValue(of({})),
    };
    TestBed.configureTestingModule({ imports: [GeometryEditor], providers: [{ provide: ApiClient, useValue: api }, provideWorkspaceTestAccess({ projectId: 'col1' })] });
    const fixture = TestBed.createComponent(GeometryEditor);
    const descriptor = displayFixture('col1', 'surf1', { sourceWidth: 3001, sourceHeight: 2000, displayWidth: 2048, displayHeight: 1364, scaleX: 2048 / 3001, scaleY: 1364 / 2000 });
    fixture.componentRef.setInput('projectId', 'col1'); fixture.componentRef.setInput('surfaceId', 'surf1');
    const loadImage = (display: CaptureDisplayDescriptor = descriptor, url = GeneratedPngUrl) => {
      fixture.componentRef.setInput('display', display); fixture.componentRef.setInput('imageUrl', url); fixture.detectChanges();
      const image = fixture.nativeElement.querySelector('img') as HTMLImageElement;
      if (image) {
        Object.defineProperty(image, 'naturalWidth', { configurable: true, value: display.displayWidth });
        Object.defineProperty(image, 'naturalHeight', { configurable: true, value: display.displayHeight });
        image.dispatchEvent(new Event('load')); fixture.detectChanges();
      }
      return image;
    };
    const image = loadImage(); const component = fixture.componentInstance as any;
    return { fixture, component, api, descriptor, first, other, payload, loadImage, image, pendingReads, polygon };
  }

  it('moves region vertices in the registered frame, then verifies an unacknowledged save before releasing the draft', () => {
    const s = setup('mixed', false, false, true);
    const root = s.fixture.nativeElement as HTMLElement;
    const button = (label: string) => [...root.querySelectorAll('button')].find(candidate => candidate.textContent?.trim() === label)!;
    button('Edit region outline').click(); s.fixture.detectChanges();
    expect([...root.querySelectorAll('label select option')].map(option => option.textContent?.trim())).toEqual(['reg-first']);
    expect(root.querySelector('[aria-label="Region outline point 5"]')).toBeNull();
    const point = root.querySelector<SVGCircleElement>('[aria-label="Region outline point 1"]')!;
    point.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp', shiftKey: true, bubbles: true, cancelable: true }));
    s.fixture.detectChanges();
    expect(point.getAttribute('cy')).toBe('70');
    const svg = root.querySelector<SVGSVGElement>('svg')!;
    spyOn(svg, 'getScreenCTM').and.returnValue(new DOMMatrix([2, 0, 0, 4, 17, 29]));
    spyOn(point, 'setPointerCapture');
    const drag = (type: string, x: number) => point.dispatchEvent(new PointerEvent(type, {
      pointerId: 2, button: 0, bubbles: true, clientX: 2 * x + 17, clientY: 4 * 70 + 29,
    }));
    drag('pointerdown', 80); drag('pointermove', 81); drag('pointerup', 81); s.fixture.detectChanges();
    const moved = { x: 81, y: 70 };
    const expected = [moved, ...s.polygon.slice(1, -1), moved];
    expect(s.component.hasNavigationWork()).toBeTrue();
    expect(s.component.lines()[0].polygon).toEqual(s.first.polygon);
    const lost = new Subject<unknown>();
    s.api.updateCaptureRegionOutline.and.returnValue(lost);
    button('Save region outline').click(); lost.error({ status: 0 }); s.fixture.detectChanges();
    expect(s.api.updateCaptureRegionOutline).toHaveBeenCalledOnceWith(s.descriptor, 'reg-first', expected, s.polygon, 24);
    expect(button('Save region outline').disabled).toBeTrue();
    expect(s.component.hasNavigationWork()).toBeTrue();
    s.payload.version = 25;
    s.payload.objects[0].surfaces[0].regions[0].polygon = expected;
    button('Check saved outline').click(); s.fixture.detectChanges();
    expect(root.querySelector('[data-region-outline-status]')?.textContent).toContain('matches this draft');
    expect(s.component.hasNavigationWork()).toBeFalse();
    expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled();
  });

  it('keeps the region draft on a stale write and leaves other frames read-only', () => {
    const s = setup('mixed', false, false, true);
    const root = s.fixture.nativeElement as HTMLElement;
    const button = (label: string) => [...root.querySelectorAll('button')].find(candidate => candidate.textContent?.trim() === label);
    button('Edit region outline')!.click(); s.fixture.detectChanges();
    root.querySelector('[aria-label="Region outline point 1"]')!.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'ArrowUp', bubbles: true, cancelable: true }));
    s.fixture.detectChanges();
    const conflict = new Subject<unknown>();
    s.api.updateCaptureRegionOutline.and.returnValue(conflict);
    button('Save region outline')!.click(); conflict.error({ status: 409 }); s.fixture.detectChanges();
    expect(button('Save region outline')!.disabled).toBeTrue();
    expect(s.component.hasNavigationWork()).toBeTrue();
    expect(root.querySelector('[aria-label="Region outline point 1"]')?.getAttribute('cy')).toBe('79');
    s.fixture.componentRef.setInput('readOnly', true); s.fixture.detectChanges();
    expect(root.querySelector('[aria-label="Region outline point 1"]')?.getAttribute('tabindex')).toBeNull();
    expect(root.querySelector('[data-id="ln-other"]')).toBeNull();
    button('Discard outline draft')!.click(); s.fixture.detectChanges();
    expect(button('Edit region outline')).toBeUndefined();
    expect(s.component.hasNavigationWork()).toBeFalse();
  });

  it('uses raw source viewBox and independent rounded-axis mapping rather than preview natural dimensions', () => {
    const s = setup(); const svg = s.fixture.nativeElement.querySelector('svg') as SVGSVGElement;
    expect(svg.getAttribute('viewBox')).toBe('0 0 3001 2000'); expect(svg.getAttribute('preserveAspectRatio')).toBe('none');
    expect(s.component.width()).toBe(3001); expect(s.component.height()).toBe(2000);
    expect(s.component.lines().map((line: { id: string }) => line.id)).toEqual(['ln-first']);
    expect(s.fixture.nativeElement.querySelector('[data-id="ln-other"]')).toBeNull();
    expect(Array.from(s.fixture.nativeElement.querySelectorAll('h4') as NodeListOf<HTMLElement>).some(heading => heading.textContent === 'Region order')).toBeTrue();
    const matrix = new DOMMatrix([s.descriptor.scaleX, 0, 0, s.descriptor.scaleY, 17, 29]);
    spyOn(svg, 'getScreenCTM').and.returnValue(matrix);
    const pointer = (x: number, y: number) => ({ target: { closest: () => svg }, clientX: x * s.descriptor.scaleX + 17, clientY: y * s.descriptor.scaleY + 29 }) as unknown as PointerEvent;
    s.component.onDown(pointer(100, 100), s.component.lines()[0]); s.component.onMove(pointer(111.5, 109.25)); s.component.onUp();
    expect(s.component.lines()[0].polygon[0].x).toBeCloseTo(111.5, 8); expect(s.component.lines()[0].polygon[0].y).toBeCloseTo(109.25, 8);
    expect(s.first.polygon[0]).toEqual({ x: 100, y: 100 });
  });

  it('moves one baseline vertex in raw coordinates at zoom, without changing the line outline or frame', async () => {
    const s = setup();
    const root = s.fixture.nativeElement as HTMLElement;
    s.component.selectedId.set(s.first.id);
    s.fixture.detectChanges();
    const edit = [...root.querySelectorAll('button')].find(button => button.textContent?.trim() === 'Edit baseline')!;
    edit.click(); s.fixture.detectChanges();
    const svg = root.querySelector('svg')!;
    const handle = svg.querySelector<SVGCircleElement>('[aria-label="Baseline point 1"]')!;
    spyOn(svg, 'getScreenCTM').and.returnValue(new DOMMatrix([2, 0, 0, 4, 17, 29]));
    spyOn(handle, 'setPointerCapture');
    const move = (type: string, x: number, y: number) => handle.dispatchEvent(new PointerEvent(type, {
      pointerId: 2, button: 0, bubbles: true, clientX: 2 * x + 17, clientY: 4 * y + 29,
    }));

    move('pointerdown', 100, 190);
    move('pointermove', 111.5, 187.25);
    move('pointerup', 111.5, 187.25);
    s.fixture.detectChanges();
    const dragged = [{ x: 111.5, y: 187.25 }, s.first.baseline[1]];
    expect(s.component.lines()[0].baseline).toEqual(dragged);
    expect(s.component.lines()[0].polygon).toEqual(s.first.polygon);

    handle.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp', shiftKey: true, bubbles: true, cancelable: true }));
    s.fixture.detectChanges();
    expect(s.component.lines()[0].baseline[0]).toEqual({ x: 111.5, y: 177.25 });
    [...root.querySelectorAll('button')].find(button => button.textContent?.trim() === 'Undo edit')!.click();
    s.fixture.detectChanges();
    expect(s.component.lines()[0].baseline).toEqual(dragged);

    const insert = [...root.querySelectorAll('button')].find(button => button.textContent?.trim() === 'Insert point after selected')!;
    const remove = [...root.querySelectorAll('button')].find(button => button.textContent?.trim() === 'Remove selected point')!;
    handle.dispatchEvent(new FocusEvent('focus'));
    s.fixture.detectChanges();
    expect(remove.disabled).toBeTrue();
    insert.click(); s.fixture.detectChanges();
    expect(s.component.lines()[0].baseline).toEqual([dragged[0], { x: 155.75, y: 188.625 }, dragged[1]]);
    expect(remove.disabled).toBeFalse();
    remove.click(); s.fixture.detectChanges();
    expect(s.component.lines()[0].baseline).toEqual(dragged);

    await s.component.saveGeometry();
    const [descriptor, line, polygon, baseline, expected] = s.api.updateCaptureLineGeometry.calls.mostRecent().args;
    expect(descriptor.sourceFrameRef).toBe(s.first.frameRef);
    expect(line).toBe(s.first.id);
    expect(polygon).toEqual(s.first.polygon);
    expect(baseline).toEqual(dragged);
    expect(expected).toEqual({ polygon: s.first.polygon, baseline: s.first.baseline });
    expect(s.other.baseline).toEqual(s.first.baseline);
  });

  it('edits a line outline at zoom, rejects a crossing, and saves the original baseline unchanged', async () => {
    const s = setup();
    const root = s.fixture.nativeElement as HTMLElement;
    const button = (label: string) => [...root.querySelectorAll('button')].find(b => b.textContent?.trim() === label)!;
    const handles = () => [...root.querySelectorAll<SVGCircleElement>('.outline-point')];
    s.component.selectedId.set(s.first.id);
    s.fixture.detectChanges();
    button('Edit outline').click();
    s.fixture.detectChanges();
    const svg = root.querySelector('svg')!;
    spyOn(svg, 'getScreenCTM').and.returnValue(new DOMMatrix([2, 0, 0, 4, 17, 29]));
    const handle = handles()[0];
    spyOn(handle, 'setPointerCapture');
    const move = (type: string, x: number, y: number) => handle.dispatchEvent(new PointerEvent(type, {
      pointerId: 4, button: 0, bubbles: true, clientX: 2 * x + 17, clientY: 4 * y + 29,
    }));
    move('pointerdown', 100, 100);
    move('pointermove', 120, 220);
    s.fixture.detectChanges();
    expect(s.component.lines()[0].polygon).toEqual(s.first.polygon);
    expect(root.textContent).toContain('Outline edges must enclose an area');
    move('pointermove', 111.5, 108.25);
    move('pointerup', 111.5, 108.25);
    s.fixture.detectChanges();
    const moved = [{ x: 111.5, y: 108.25 }, ...s.first.polygon.slice(1)];
    expect(s.component.lines()[0].polygon).toEqual(moved);
    expect(root.textContent).not.toContain('Outline edges must enclose an area');

    handles()[3].dispatchEvent(new FocusEvent('focus'));
    s.fixture.detectChanges();
    button('Insert point after selected').click();
    s.fixture.detectChanges();
    expect(handles().length).toBe(5);
    expect(s.component.lines()[0].polygon[4]).toEqual({ x: 105.75, y: 154.125 });
    handles()[4].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true, cancelable: true }));
    s.fixture.detectChanges();
    expect(s.component.lines()[0].polygon[4]).toEqual({ x: 106.75, y: 154.125 });
    button('Undo edit').click();
    s.fixture.detectChanges();
    handles()[4].dispatchEvent(new FocusEvent('focus'));
    s.fixture.detectChanges();
    button('Remove selected point').click();
    s.fixture.detectChanges();
    expect(s.component.lines()[0].polygon).toEqual(moved);
    expect(s.component.lines()[0].baseline).toEqual(s.first.baseline);
    expect(s.api.updateCaptureLineGeometry).not.toHaveBeenCalled();

    await s.component.saveGeometry();
    const [descriptor, line, polygon, baseline, expected] = s.api.updateCaptureLineGeometry.calls.mostRecent().args;
    expect(descriptor.sourceFrameRef).toBe(s.first.frameRef);
    expect(line).toBe(s.first.id);
    expect(polygon).toEqual(moved);
    expect(baseline).toEqual(s.first.baseline);
    expect(expected).toEqual({ polygon: s.first.polygon, baseline: s.first.baseline });
  });

  it('keeps a closing point on imported rings without presenting a duplicate outline handle', async () => {
    const s = setup('mixed', false, true);
    const root = s.fixture.nativeElement as HTMLElement;
    s.component.selectedId.set(s.first.id);
    s.fixture.detectChanges();
    [...root.querySelectorAll('button')].find(b => b.textContent?.trim() === 'Edit outline')!.click();
    s.fixture.detectChanges();
    const points = root.querySelectorAll<SVGCircleElement>('.outline-point');
    expect(points.length).toBe(4);
    points[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true, cancelable: true }));
    s.fixture.detectChanges();
    const updated = [{ x: 101, y: 100 }, ...s.first.polygon.slice(1, -1), { x: 101, y: 100 }];
    expect(s.component.lines()[0].polygon).toEqual(updated);
    await s.component.saveGeometry();
    const [, , polygon, baseline, expected] = s.api.updateCaptureLineGeometry.calls.mostRecent().args;
    expect(polygon).toEqual(updated);
    expect(baseline).toEqual(s.first.baseline);
    expect(expected.polygon).toEqual(s.first.polygon);
  });

  it('creates and edits compatible secondary geometry with complete global-order expectations', async () => {
    const s = setup(); s.loadImage({ ...s.descriptor, captureId: 'cap2', sourceFrameRef: 'cap2' }, GeneratedPngUrl);
    expect(s.component.lines().map((line: { id: string }) => line.id)).toEqual(['ln-other']);
    await s.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
    expect(s.api.addCaptureLine.calls.mostRecent().args[0].captureId).toBe('cap2');
    expect(s.api.addCaptureLine.calls.mostRecent().args[5]).toBe('reg-other');
    const line = s.component.lines()[0]; const draft = { ...line, polygon: line.polygon.map((point: { x: number; y: number }) => ({ ...point, x: point.x + 5 })) };
    s.component.lines.set([draft]); s.component.selectedId.set(line.id); await s.component.saveGeometry();
    expect(s.api.updateCaptureLineGeometry).toHaveBeenCalledTimes(1);
    expect(s.api.updateCaptureLineGeometry.calls.mostRecent().args[0].captureId).toBe('cap2');
    expect(s.api.updateCaptureLineGeometry.calls.mostRecent().args[1]).toBe('ln-other');
    expect(s.api.updateCaptureLineGeometry.calls.mostRecent().args[1]).toBe('ln-other');
    await s.component.saveOrder(); await s.component.saveLineOrder(); expect(s.api.updateCaptureReadingOrder).not.toHaveBeenCalled(); expect(s.api.updateCaptureLineOrder).not.toHaveBeenCalled();
  });

  it('preserves drafts across same-frame preview refresh and allows explicit discard when preview authorization fails', () => {
    const s = setup(); const changed = { ...s.component.lines()[0], polygon: s.first.polygon.map(point => ({ ...point, x: point.x + 5 })) };
    s.component.lines.set([changed]); s.fixture.detectChanges();
    s.fixture.componentRef.setInput('display', null); s.fixture.componentRef.setInput('imageUrl', ''); s.fixture.detectChanges();
    expect(s.fixture.nativeElement.querySelector('svg')).toBeNull(); expect(s.component.lines()[0].polygon[0].x).toBe(105);
    expect(s.component.width()).toBe(3001); expect(s.component.height()).toBe(2000);
    s.loadImage({ ...s.descriptor }, 'blob:generated-refreshed'); expect(s.component.lines()[0].polygon[0].x).toBe(105);
    s.fixture.componentRef.setInput('display', null); s.fixture.componentRef.setInput('imageUrl', ''); s.fixture.detectChanges();
    const discard = Array.from(s.fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>).find(button => button.textContent?.includes('Discard geometry'))!;
    expect(discard.disabled).toBeFalse(); discard.click(); s.fixture.detectChanges(); expect(s.component.dirty()).toBeFalse();
    expect(s.component.lines()[0].polygon[0]).toEqual({ x: 100, y: 100 });
  });

  it('requests a new primary-frame region when only secondary regions exist', async () => {
    const s = setup('other-only'); await s.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
    expect(s.api.addCaptureLine.calls.mostRecent().args[0].captureId).toBe('cap1');
    expect(s.api.addCaptureLine.calls.mostRecent().args[5]).toBeUndefined();
    expect(s.api.addCaptureLine.calls.mostRecent().args[4]).toEqual(['reg-other']);
  });

  it('passes an explicit compatible region and supports a primary capture with no lines or regions', async () => {
    const s = setup(); await s.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
    expect(s.api.addCaptureLine.calls.mostRecent().args[5]).toBe('reg-first');
    expect(s.api.addCaptureLine.calls.mostRecent().args[3]).toEqual(['ln-first', 'ln-other']);
    expect(s.api.addCaptureLine.calls.mostRecent().args[4]).toEqual(['reg-first', 'reg-other']);
    s.fixture.destroy(); TestBed.resetTestingModule();
    const empty = setup('none'); await empty.component.createLine({ x: 10, y: 20, width: 30, height: 40 });
    expect(empty.api.addCaptureLine).toHaveBeenCalled(); expect(empty.api.addCaptureLine.calls.mostRecent().args[5]).toBeUndefined();
  });

  it('retains a refused secondary box and blocks retry until its structural receipt is reconciled', async () => {
    const s = setup(); s.loadImage({ ...s.descriptor, captureId: 'cap2', sourceFrameRef: 'cap2' }, GeneratedPngUrl);
    const reply = new Subject<{ lineId: string }>(); s.api.addCaptureLine.and.returnValue(reply);
    await s.component.createLine({ x: 10.25, y: 20.5, width: 30, height: 40 });
    expect(s.component.changingStructure()).toBeTrue();
    reply.error({ status: 409 }); s.fixture.detectChanges();
    expect(s.component.newLineDraft().polygon[0]).toEqual({ x: 10.25, y: 20.5 });
    expect(s.component.dirty()).toBeTrue(); expect(s.component.hasNavigationWork()).toBeTrue();
    const retained = structuredClone(s.component.newLineDraft());
    const pending = structuredClone(s.component.unresolvedWrites);
    expect(pending.length).toBe(1); expect(pending[0].kind).toBe('addCaptureLine');
    expect(pending[0].draft).toEqual(retained);
    expect(s.component.canRetryNewLine()).toBeFalse();
    await s.component.retryNewLine(); expect(s.api.addCaptureLine).toHaveBeenCalledTimes(1);
    expect(s.component.newLineDraft()).toEqual(retained); expect(s.component.unresolvedWrites).toEqual(pending);
    expect(s.fixture.nativeElement.querySelector('[data-new-line-draft]')).not.toBeNull();
    s.loadImage({ ...s.descriptor, captureId: 'cap2', sourceFrameRef: 'cap2', derivativeId: 'd'.repeat(64) }, 'blob:changed');
    expect(s.component.canRetryNewLine()).toBeFalse();
    await s.component.retryNewLine(); expect(s.api.addCaptureLine).toHaveBeenCalledTimes(1);
    expect(s.component.newLineDraft()).toEqual(retained); expect(s.component.unresolvedWrites).toEqual(pending);
    s.component.discardNewLine(); expect(s.component.newLineDraft()).toEqual(retained); expect(s.component.dirty()).toBeTrue();
    expect(s.component.unresolvedWrites).toEqual(pending); expect(s.component.hasNavigationWork()).toBeTrue();
  });

  it('retains exact source coordinates and structural expectations without duplicating an unconfirmed add', async () => {
    const s = setup(); const reply = new Subject<{ lineId: string }>(); s.api.addCaptureLine.and.returnValue(reply);
    await s.component.createLine({ x: 1.5, y: 2.25, width: 30, height: 40 }); reply.error({ status: 503 });
    const originalArgs = s.api.addCaptureLine.calls.mostRecent().args;
    s.api.addCaptureLine.and.returnValue(of({ lineId: 'new' })); await s.component.retryNewLine();
    expect(s.api.addCaptureLine).toHaveBeenCalledTimes(1);
    expect(s.api.addCaptureLine.calls.mostRecent().args).toEqual(originalArgs);
    const retained = s.component.newLineDraft();
    expect(retained.display).toEqual(originalArgs[0]); expect(retained.polygon).toEqual(originalArgs[1]);
    expect(retained.baseline).toEqual(originalArgs[2]); expect(retained.expectedLineIds).toEqual(originalArgs[3]);
    expect(retained.expectedRegionIds).toEqual(originalArgs[4]); expect(retained.regionId).toEqual(originalArgs[5]);
    expect(s.component.dirty()).toBeTrue(); expect(s.component.hasNavigationWork()).toBeTrue();
  });

  it('sends full mixed-frame order snapshots and preserves off-frame slots after a successful line reorder', async () => {
    const s = setup(); const surface = s.payload.objects[0].surfaces[0];
    surface.regions.push({ id: 'reg-third', frameRef: 'cap1', readingOrderIndex: 2 });
    const offFrame = { ...s.other, id: 'ln-off-frame', regionId: 'reg-first' };
    const next = { ...s.first, id: 'ln-next' };
    surface.lines = [s.first, s.other, offFrame, next]; s.component.reload(); s.fixture.detectChanges();
    s.api.updateCaptureReadingOrder.and.returnValue(of({ surfaceId: 'surf1', regionIds: ['reg-third', 'reg-other', 'reg-first'] }));
    s.api.updateCaptureLineOrder.and.returnValue(of({ regionId: 'reg-first', lineIds: ['ln-next', 'ln-off-frame', 'ln-first'] }));
    s.component.move('reg-first', 1); await s.component.saveOrder();
    expect(s.api.updateCaptureReadingOrder.calls.mostRecent().args).toEqual([
      s.descriptor, ['reg-third', 'reg-first'], ['reg-first', 'reg-other', 'reg-third'],
    ]);
    s.component.moveLine('ln-first', 1); await s.component.saveLineOrder();
    expect(s.api.updateCaptureLineOrder.calls.mostRecent().args).toEqual([
      s.descriptor, 'reg-first', ['ln-next', 'ln-first'], ['ln-first', 'ln-off-frame', 'ln-next'],
    ]);
    s.component.selectOrderRegion('reg-third'); s.component.selectOrderRegion('reg-first');
    expect(s.component.lineOrder()).toEqual(['ln-next', 'ln-first']);
    await s.component.createLine({ x: 1, y: 2, width: 30, height: 40 });
    expect(s.api.addCaptureLine.calls.mostRecent().args[3]).toEqual(['ln-next', 'ln-other', 'ln-off-frame', 'ln-first']);
  });

  it('keeps a refused mixed-frame ordering draft and original full expectations', async () => {
    const s = setup(); const surface = s.payload.objects[0].surfaces[0];
    surface.regions.push({ id: 'reg-third', frameRef: 'cap1', readingOrderIndex: 2 });
    s.component.reload(); const reply = new Subject<unknown>(); s.api.updateCaptureReadingOrder.and.returnValue(reply);
    s.component.move('reg-first', 1); await s.component.saveOrder(); reply.error({ status: 409 });
    expect(s.component.orderDirty()).toBeTrue(); expect(s.component.hasNavigationWork()).toBeTrue();
    s.api.updateCaptureReadingOrder.and.returnValue(of({ surfaceId: 'surf1', regionIds: ['reg-third', 'reg-other', 'reg-first'] }));
    await s.component.saveOrder();
    expect(s.api.updateCaptureReadingOrder.calls.mostRecent().args[2]).toEqual(['reg-first', 'reg-other', 'reg-third']);
    expect(s.component.orderDirty()).toBeFalse();
  });

  it('ignores an old-frame geometry read after switching frames and creating a new draft', () => {
    const s = setup('mixed', true); s.component.reload();
    s.loadImage({ ...s.descriptor, captureId: 'cap2', sourceFrameRef: 'cap2' }, 'blob:generated-next');
    expect(s.pendingReads.length).toBe(2); s.pendingReads[1].next(s.payload); s.fixture.detectChanges();
    const line = s.component.lines()[0]; s.component.lines.set([{ ...line, polygon: line.polygon.map((point: { x: number; y: number }) => ({ ...point, x: point.x + 5 })) }]);
    s.pendingReads[0].next(s.payload); s.fixture.detectChanges();
    expect(s.component.lines()[0].id).toBe('ln-other'); expect(s.component.lines()[0].polygon[0].x).toBe(105); expect(s.component.dirty()).toBeTrue();
  });

  it('adopts a changed frame after explicitly discarding a blocked draft without needing a second descriptor', () => {
    const s = setup(); const line = s.component.lines()[0];
    s.component.lines.set([{ ...line, polygon: line.polygon.map((point: { x: number; y: number }) => ({ ...point, x: point.x + 5 })) }]);
    s.fixture.detectChanges();
    s.loadImage({ ...s.descriptor, captureId: 'cap2', sourceFrameRef: 'cap2' }, 'blob:generated-frame-changed');
    expect(s.component.frameVerified()).toBeFalse(); expect(s.component.lines()[0].polygon[0].x).toBe(105);
    s.component.reset(); s.fixture.detectChanges();
    // The changed-source raster is withheld until adoption; its load needs no second descriptor request.
    const adoptedImage = s.fixture.nativeElement.querySelector('img') as HTMLImageElement;
    const adoptedDisplay = s.component.display() as CaptureDisplayDescriptor;
    Object.defineProperty(adoptedImage, 'naturalWidth', { configurable: true, value: adoptedDisplay.displayWidth });
    Object.defineProperty(adoptedImage, 'naturalHeight', { configurable: true, value: adoptedDisplay.displayHeight });
    adoptedImage.dispatchEvent(new Event('load')); s.fixture.detectChanges();
    expect(s.component.frameVerified()).toBeTrue(); expect(s.component.lines()[0].id).toBe('ln-other');
    expect(s.fixture.nativeElement.querySelector('svg')).not.toBeNull();
  });

  it('hides overlays after decode/dimension failures without replacing known source dimensions by1×1', () => {
    const s = setup(); let failures = 0; s.fixture.componentInstance.imageFailed.subscribe(() => failures++);
    Object.defineProperty(s.image, 'naturalWidth', { configurable: true, value: 0 }); s.image.dispatchEvent(new Event('load')); s.fixture.detectChanges();
    expect(failures).toBe(1); expect(s.fixture.nativeElement.querySelector('svg')).toBeNull();
    expect(s.component.width()).toBe(3001); expect(s.component.height()).toBe(2000); expect(s.component.locked()).toBeTrue();
  });
});
