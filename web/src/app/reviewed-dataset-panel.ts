import { Component, computed, inject, input, signal } from '@angular/core';
import { defaultIfEmpty, finalize, take } from 'rxjs';
import { ApiClient, type ProjectPageList } from './api-client';
import { WorkspaceComponentScope } from './workspace-component-scope';

type Partition = 'train' | 'dev';

@Component({
  selector: 'app-reviewed-dataset-panel',
  template: `
    <details data-workspace-protected data-workspace-role="annotator,reviewer,admin">
      <summary>Prepare reviewed training data</summary>
      <p>Choose training and development objects. Keep pages of the same physical witness together.</p>
      @for (group of groups(); track group.object.id) {
        <p>
          <label>{{ group.name }} · {{ group.pages.length }} selected
            <select [value]="assignments().get(group.object.id) ?? ''" [disabled]="blocked() || busy()"
              (change)="choose(group.object.id, $event)">
              <option value="">Choose a split</option>
              <option value="train">Training</option>
              <option value="dev">Development</option>
            </select>
          </label>
        </p>
      }
      <button type="button" [disabled]="blocked() || busy() || !targets()" (click)="download()">
        Download reviewed dataset
      </button>
      <p role="status">{{ message() || guidance() }}</p>
    </details>
  `,
})
export class ReviewedDatasetPanel {
  readonly project = input.required<ProjectPageList>();
  readonly selected = input.required<ReadonlySet<string>>();
  readonly blocked = input(false);

  private readonly api = inject(ApiClient);
  private readonly chosen = signal<{ project: string; splits: ReadonlyMap<string, Partition> }>({ project: '', splits: new Map() });
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  private readonly scope = new WorkspaceComponentScope(state => {
    if (state.status !== 'active') {
      this.chosen.set({ project: '', splits: new Map() });
      this.message.set('');
      this.busy.set(false);
    }
  });
  protected readonly assignments = computed(() => {
    const state = this.chosen();
    return state.project === this.project().id ? state.splits : new Map<string, Partition>();
  });
  protected readonly groups = computed(() => this.project().objects.flatMap(object => {
    const pages = object.surfaces.filter(page => this.selected().has(page.id));
    const first = pages[0];
    return first ? [{ object, pages, name: object.metadata?.['pdf:browserFilename']
      ?? first.externalRefs?.['iiif:label'] ?? first.externalRefs?.['upload:filename'] ?? object.id }] : [];
  }));
  protected readonly targets = computed(() => {
    const selected = this.selected();
    if (selected.size < 2 || selected.size > 12 || this.groups().length < 2) return null;
    const splits = this.assignments();
    const partitions = new Set<Partition>();
    const targets: string[] = [];
    for (const { object, pages } of this.groups()) {
      const split = splits.get(object.id);
      if (!split) return null;
      partitions.add(split);
      for (const page of pages) {
        const capture = page.captures[0];
        const frame = capture?.frame;
        const checksum = frame?.imageChecksum;
        if (!page.lines.length || !frame?.imageRef || typeof checksum?.algorithm !== 'string'
            || checksum.algorithm.toLowerCase() !== 'sha256' || typeof checksum.digest !== 'string'
            || !/^[a-f0-9]{64}$/i.test(checksum.digest)) return null;
        targets.push([split, object.id, page.id, capture.id, frame.imageRef, checksum.digest.toLowerCase()].join('~'));
      }
    }
    return partitions.size === 2 && targets.length === selected.size ? targets : null;
  });
  protected readonly guidance = computed(() => this.targets() ? ''
    : 'Select 2 to 12 prepared pages with verified source checksums and assign both splits.');

  protected choose(objectId: string, event: Event): void {
    if (this.blocked() || this.busy() || !this.scope.mayEdit()) return;
    const split = (event.target as HTMLSelectElement).value;
    const assignments = new Map(this.assignments());
    if (split === 'train' || split === 'dev') assignments.set(objectId, split);
    else assignments.delete(objectId);
    this.chosen.set({ project: this.project().id, splits: assignments });
    this.message.set('');
  }

  protected download(): void {
    const project = this.project(), targets = this.targets(), intent = this.scope.capture(project.id);
    if (this.blocked() || this.busy() || !this.scope.mayEdit() || !targets || !intent
        || !Number.isSafeInteger(project.version) || project.version! < 1) return;
    const current = () => intent.current() && this.project() === project && this.targets() === targets && !this.blocked();
    this.scope.present(true);
    this.busy.set(true);
    this.message.set('Preparing reviewed dataset…');
    const fallback = 'Could not prepare the reviewed dataset. Check the selected pages, saved reviews and local sources.';
    this.api.forWorkspaceRequest({ ...intent, current }).reviewedDatasetZip(project.id, project.version!, targets).pipe(
      take(1), defaultIfEmpty(null),
      finalize(() => { if (intent.current()) this.busy.set(false); }),
    ).subscribe({
      next: archive => {
        if (!current()) {
          if (intent.current()) this.message.set('The selection changed. Review the pages and try again.');
          return;
        }
        if (!archive || archive.type !== 'application/zip' || archive.size === 0 || archive.size > 64 * 1024 * 1024) {
          this.message.set(fallback); return;
        }
        const href = URL.createObjectURL(archive);
        try {
          const anchor = document.createElement('a');
          anchor.href = href;
          anchor.download = project.id + '-reviewed-dataset.zip';
          anchor.click();
          this.message.set('Reviewed dataset ready. Check your browser’s downloads.');
        } finally { URL.revokeObjectURL(href); }
      },
      error: async error => {
        if (!current()) return;
        this.message.set(error?.status === 412 ? 'The collection changed. Reload the selected pages and try again.' : fallback);
        const detail = error?.error;
        if (error?.status !== 422 || !(detail instanceof Blob) || detail.size > 16384) return;
        try {
          const parsed = JSON.parse(await detail.text());
          if (current() && typeof parsed.message === 'string') this.message.set(parsed.message);
        } catch { /* retain the existing status for a malformed response */ }
      },
    });
  }
}
