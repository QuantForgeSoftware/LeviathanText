import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { catchError, concatMap, EMPTY, from, map, of, take } from 'rxjs';
import { ApiClient, ProjectPageList } from './api-client';
import { WorkspaceComponentScope } from './workspace-component-scope';
import { presentedObjectPages } from './object-page-order';

@Component({
  selector: 'app-page-thumbnails',
  template: `
    <section data-workspace-protected aria-label="Page thumbnails">
      <div class="tools">
        <button type="button" (click)="move(-1)" [disabled]="pageIndex() === 0">Previous thumbnails</button>
        <span role="status">{{ pageStart() + 1 }}–{{ pageStart() + visiblePages().length }} of {{ pages().length }} pages</span>
        <button type="button" (click)="move(1)" [disabled]="pageStart() + pageSize >= pages().length">Next thumbnails</button>
      </div>
      <ul class="thumbnail-grid" aria-label="Collection pages">
        @for (page of visiblePages(); track page.id) {
          <li>
            <figure>
              @if (images().get(page.id); as url) {
                <img [src]="url" alt="" (error)="imageFailed(page.id, url)" />
              } @else {
                <p class="placeholder">{{ !page.capture || images().has(page.id) ? 'Image preview unavailable' : 'Loading image preview…' }}</p>
              }
            </figure>
            @if (canSelect() && page.batch) {
              <input type="checkbox" [attr.aria-label]="'Select ' + page.label + ' for ' + page.batch"
                [checked]="selected().has(page.id)" [disabled]="selectionBlocked()" (change)="toggle(page.id, $event)" />
            }
            <button type="button" class="link" (click)="open(page.id)" [disabled]="navigationBlocked()">{{ page.label }}</button>
            <small>{{ page.kind }}, {{ page.lineCount }} lines</small>
            @if (results()[page.id]; as result) { <small>{{ result }}</small> }
          </li>
        }
      </ul>
    </section>
  `,
  styles: [
    '.tools { display: flex; flex-wrap: wrap; align-items: center; gap: .6rem; }',
    '.thumbnail-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(9rem, 1fr)); gap: 1rem; list-style: none; padding: 0; }',
    '.thumbnail-grid li { min-width: 0; overflow-wrap: anywhere; }',
    '.thumbnail-grid figure { display: grid; place-items: center; height: 8rem; margin: 0 0 .3rem; background: color-mix(in srgb, currentColor 5%, transparent); }',
    '.thumbnail-grid img { max-width: 100%; max-height: 100%; object-fit: contain; }',
    '.thumbnail-grid small { display: block; }',
    '.placeholder { margin: .4rem; text-align: center; font-size: .85em; }',
  ],
})
export class PageThumbnails {
  readonly project = input.required<ProjectPageList>();
  readonly selected = input.required<ReadonlySet<string>>();
  readonly results = input<Readonly<Record<string, string>>>({});
  readonly canSelect = input(false);
  readonly selectionBlocked = input(false);
  readonly navigationBlocked = input(false);
  readonly selectedChanged = output<{ id: string; event: Event }>();
  readonly pageOpened = output<string>();

  protected readonly pageSize = 12;
  private readonly requestedPage = signal(0);
  protected readonly images = signal<ReadonlyMap<string, string | null>>(new Map());
  protected readonly pages = computed(() => this.project().objects.flatMap(object => presentedObjectPages(object).map(surface => {
    const pdfPage = surface.externalRefs?.['pdf:page'];
    const pdfName = object.metadata?.['pdf:browserFilename'];
    return {
      id: surface.id,
      capture: surface.captures[0],
      label: surface.externalRefs?.['upload:filename'] ??
        (pdfPage && pdfName ? pdfName + ' · page ' + pdfPage : surface.externalRefs?.['iiif:label'] ?? surface.id),
      kind: surface.kind,
      lineCount: surface.lines.length,
      batch: surface.captures[0] && surface.lines.length ? 'OCR' :
        surface.captures[0] && surface.regions.length === 0 ? 'layout' : object.pageOrderEditable ? 'page order' : null,
    };
  })));
  protected readonly pageIndex = computed(() => Math.min(this.requestedPage(), Math.max(0, Math.ceil(this.pages().length / this.pageSize) - 1)));
  protected readonly pageStart = computed(() => this.pageIndex() * this.pageSize);
  protected readonly visiblePages = computed(() => this.pages().slice(this.pageStart(), this.pageStart() + this.pageSize));
  private readonly requests = computed(() => this.visiblePages().flatMap(page => page.capture ? [{
    surface: page.id, capture: page.capture.id, frame: page.capture.frame?.imageRef,
    checksum: page.capture.frame?.imageChecksum?.digest,
  }] : []), {
    equal: (a, b) => a.length === b.length && a.every((item, index) => item.surface === b[index].surface
      && item.capture === b[index].capture && item.frame === b[index].frame && item.checksum === b[index].checksum),
  });

  private readonly scope = new WorkspaceComponentScope(state => {
    if (state.status !== 'active') this.releaseImages();
  });
  private readonly api = inject(ApiClient);

  constructor() {
    effect(onCleanup => {
      const project = this.project().id;
      const requests = this.requests();
      const intent = this.scope.capture(project);
      this.releaseImages();
      if (!intent) return;
      this.scope.present(true);
      const api = this.api.forWorkspaceRequest(intent);
      const stream = from(requests).pipe(concatMap(target => {
        if (!intent.current()) return EMPTY;
        return api.captureThumbnail(project, target.surface, target.capture).pipe(
          take(1),
          map(blob => ({ target, blob: blob.type === 'image/png' && blob.size > 0 && blob.size <= 256 * 1024 ? blob : null })),
          catchError(() => of({ target, blob: null })),
        );
      })).subscribe(({ target, blob }) => {
        if (!intent.current()) return;
        const value = blob ? URL.createObjectURL(blob) : null;
        this.images.update(current => new Map(current).set(target.surface, value));
      });
      onCleanup(() => { stream.unsubscribe(); this.releaseImages(); });
    });
  }

  protected move(delta: -1 | 1): void {
    if (!this.scope.active()) return;
    const next = this.pageIndex() + delta;
    if (next >= 0 && next * this.pageSize < this.pages().length) this.requestedPage.set(next);
  }

  protected toggle(id: string, event: Event): void {
    if (this.scope.mayEdit() && !this.selectionBlocked()) this.selectedChanged.emit({ id, event });
  }

  protected open(id: string): void {
    if (this.scope.active() && !this.navigationBlocked()) this.pageOpened.emit(id);
  }

  protected imageFailed(id: string, url: string): void {
    if (this.images().get(id) !== url) return;
    URL.revokeObjectURL(url);
    this.images.update(current => new Map(current).set(id, null));
  }

  private releaseImages(): void {
    for (const url of untracked(this.images).values()) if (url) URL.revokeObjectURL(url);
    this.images.set(new Map());
  }
}
