import { Component, computed, input, output, signal } from '@angular/core';
import type { ProjectPageList } from './api-client';

type ObjectPages = ProjectPageList['objects'][number];
type Page = ObjectPages['surfaces'][number];

export function presentedObjectPages(object: ObjectPages): readonly Page[] {
  const order = object.pagePresentationOrder;
  if (!Array.isArray(order) || order.length !== object.surfaces.length || new Set(order).size !== order.length)
    return object.surfaces;
  const byId = new Map(object.surfaces.map(surface => [surface.id, surface]));
  return order.every(id => byId.has(id)) ? order.map(id => byId.get(id)!) : object.surfaces;
}

export function expectedPageMove(object: ObjectPages, selected: ReadonlySet<string>, before: string | null): string[] | null {
  if (object.pageOrderEditable !== true || selected.size === 0) return null;
  const pages = presentedObjectPages(object).map(page => page.id);
  const moving = pages.filter(id => selected.has(id));
  const remaining = pages.filter(id => !selected.has(id));
  const at = before === null ? remaining.length : remaining.indexOf(before);
  if (moving.length !== selected.size || remaining.length === 0 || at < 0) return null;
  return [...remaining.slice(0, at), ...moving, ...remaining.slice(at)];
}

export interface ObjectPageMove {
  objectId: string;
  beforeSurfaceId: string | null;
}

@Component({
  selector: 'app-object-page-order',
  template: `
    <details data-workspace-protected data-workspace-role="annotator,reviewer,admin">
      <summary>Change collection page order</summary>
      @if (owner(); as document) {
        @if (document.pageOrderProtected) {
          <p>This IIIF document keeps the publisher's page order.</p>
        } @else if (document.pageOrderEditable && destinations().length) {
          <p>Move {{ selected().size }} selected {{ selected().size === 1 ? 'page' : 'pages' }} in this document.</p>
          <div class="tools">
            <button type="button" [disabled]="blocked()" (click)="request(destinations()[0].id)">Move to top</button>
            <button type="button" [disabled]="blocked()" (click)="request(null)">Move to bottom</button>
            <label>Insert before
              <select [disabled]="blocked()" [value]="destination()" (change)="choose($event)">
                <option value="">Choose a page</option>
                @for (page of destinations(); track page.id) {
                  <option [value]="page.id">{{ label(document, page) }}</option>
                }
              </select>
            </label>
            <button type="button" [disabled]="blocked() || !destination()" (click)="request(destination())">Move before page</button>
          </div>
        } @else {
          <p>Choose some pages in one multi-page document and leave at least one as a destination.</p>
        }
      } @else {
        <p>Choose pages in one multi-page document. IIIF imports keep their publisher order.</p>
      }
      <p role="status">{{ status() }}</p>
    </details>
  `,
  styles: [`.tools { display: flex; flex-wrap: wrap; gap: .6rem; align-items: center; }`],
})
export class ObjectPageOrder {
  readonly project = input.required<ProjectPageList>();
  readonly selected = input.required<ReadonlySet<string>>();
  readonly blocked = input(false);
  readonly status = input('');
  readonly move = output<ObjectPageMove>();

  private readonly chosenDestination = signal('');
  protected readonly owner = computed(() => {
    if (this.selected().size === 0) return null;
    return this.project().objects.find(object =>
      object.surfaces.filter(page => this.selected().has(page.id)).length === this.selected().size) ?? null;
  });
  protected readonly destinations = computed(() => {
    const document = this.owner();
    return document ? presentedObjectPages(document).filter(page => !this.selected().has(page.id)) : [];
  });
  protected readonly destination = computed(() => this.destinations().some(page => page.id === this.chosenDestination())
    ? this.chosenDestination() : '');

  protected choose(event: Event): void { this.chosenDestination.set((event.target as HTMLSelectElement).value); }

  protected request(beforeSurfaceId: string | null): void {
    const document = this.owner();
    if (this.blocked() || document?.pageOrderEditable !== true
        || beforeSurfaceId !== null && !this.destinations().some(page => page.id === beforeSurfaceId)) return;
    this.move.emit({ objectId: document.id, beforeSurfaceId });
  }

  protected label(document: ObjectPages, page: Page): string {
    const source = page.externalRefs?.['pdf:page'];
    const filename = document.metadata?.['pdf:browserFilename'];
    return page.externalRefs?.['upload:filename'] ?? (source && filename ? `${filename} · page ${source}` : page.id);
  }
}
