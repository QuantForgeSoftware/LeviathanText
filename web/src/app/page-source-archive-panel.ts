import { Component, DestroyRef, inject, input, OnChanges, output, signal, SimpleChanges } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { defaultIfEmpty, finalize, map, of, switchMap, take } from 'rxjs';
import { ApiClient, PageSourceArchivePreview, PageSourceArchiveReceipt, ProjectPageList } from './api-client';
import { uniqueWorkspaceProject, WorkspaceComponentScope } from './workspace-component-scope';

@Component({
  selector: 'app-page-source-archive-panel',
  standalone: true,
  template: `
    <details data-workspace-protected data-workspace-role="annotator,reviewer,admin">
      <summary>Import PAGE and images ZIP</summary>
      <p>Choose a LeviathanText PAGE and images ZIP or an eScriptorium PAGE export with images. Include up to 12 pages.</p>
      <label>PAGE and images ZIP
        <input type="file" accept=".zip,application/zip" (change)="choose($event)" [disabled]="blocked() || busy()" />
      </label>
      @if (message()) { <p role="status">{{ message() }}</p> }
      @if (selection(); as admitted) {
        <p>{{ admitted.file.name }} · {{ admitted.preview.format === 'escriptorium-page' ? 'eScriptorium PAGE' : 'LeviathanText PAGE' }}</p>
        <table>
          <thead><tr><th scope="col">Page order</th><th scope="col">Image filename</th><th scope="col">PAGE member</th><th scope="col">Source pixels</th><th scope="col">Lines</th></tr></thead>
          <tbody>
            @for (page of admitted.preview.pages; track page.position) {
              <tr>
                <th scope="row">{{ page.position }}</th><td>{{ page.imageFilename }}</td><td>{{ page.pageMember }}</td>
                <td>{{ page.width }} × {{ page.height }}</td><td>{{ page.lineCount }}</td>
              </tr>
              @if (page.issues.length > 0) {
                <tr><td colspan="5">
                  <details><summary>PAGE notes for {{ page.imageFilename }}</summary>
                    <ul>@for (issue of page.issues; track $index) { <li>{{ issue.count }} · {{ issue.description }}</li> }</ul>
                  </details>
                </td></tr>
              }
            }
          </tbody>
        </table>
        <button type="button" (click)="confirm()" [disabled]="blocked() || busy()">Import {{ admitted.preview.pages.length }} {{ admitted.preview.pages.length === 1 ? 'page' : 'pages' }}</button>
      }
    </details>
  `,
  styles: [`
    table { border-collapse: collapse; margin: .5rem 0; }
    th, td { text-align: left; padding: .25rem .5rem; border-bottom: 1px solid #d9dce1; }
  `],
})
export class PageSourceArchivePanel implements OnChanges {
  readonly projectId = input.required<string>();
  readonly blocked = input(false);
  readonly imported = output<ProjectPageList>();
  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);
  private generation = 0;
  protected readonly selection = signal<{ file: File; preview: PageSourceArchivePreview } | null>(null);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  private readonly scope = new WorkspaceComponentScope(state => { if (state.status !== 'active') this.clear(); });

  ngOnChanges(changes: SimpleChanges): void { if (changes['projectId']) this.clear(); }

  protected choose(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.item(0);
    input.value = '';
    if (!file || !this.canStart()) return;
    this.selection.set(null);
    if (file.size === 0 || file.size > 64 * 1024 * 1024) { this.message.set('Choose a nonempty PAGE and images ZIP up to 64 MiB.'); return; }
    const intent = this.intent();
    if (!intent?.current()) return;
    this.busy.set(true);
    this.message.set('Checking the source images, PAGE geometry and page order…');
    this.api.forWorkspaceRequest(intent).previewPageSourceArchive(intent.projectId, file).pipe(
      take(1), defaultIfEmpty(null), takeUntilDestroyed(this.destroyRef), finalize(() => { if (intent.current()) this.busy.set(false); }),
    ).subscribe({
      next: preview => {
        if (!intent.current()) return;
        if (!validPreview(preview)) { this.message.set('Could not confirm the archive preview. Choose the file again.'); return; }
        this.selection.set({ file, preview });
        this.message.set('Review the page order and image pairings before importing.');
      },
      error: error => { if (intent.current()) this.message.set(errorMessage(error, 'Could not preview the PAGE and images ZIP.')); },
    });
  }

  protected confirm(): void {
    const selection = this.selection();
    if (!selection || !this.canStart()) return;
    const intent = this.intent();
    if (!intent?.current()) return;
    const api = this.api.forWorkspaceRequest(intent);
    this.busy.set(true);
    this.message.set('Importing the approved pages together…');
    const unconfirmed = 'Import could not be confirmed. Retry the same archive to check the saved result.';
    api.uploadPageSourceArchive(intent.projectId, selection.file, selection.preview.archiveSha256).pipe(
      take(1), switchMap(receipt => {
        if (!intent.current() || !matchesPreview(selection.preview, receipt)) return of(null);
        return api.loadProjectPageList(intent.projectId).pipe(take(1), map(project =>
          matchesProject(intent.projectId, project, receipt) ? { project, receipt } : null));
      }), defaultIfEmpty(null), takeUntilDestroyed(this.destroyRef), finalize(() => { if (intent.current()) this.busy.set(false); }),
    ).subscribe({
      next: result => {
        if (!intent.current()) return;
        if (!result) { this.message.set(unconfirmed); return; }
        this.selection.set(null);
        this.imported.emit(result.project);
        this.message.set(result.receipt.reused ? 'This exact archive is already in the collection.'
          : `Added ${result.receipt.pages.length} ${result.receipt.pages.length === 1 ? 'page' : 'pages'} from the ZIP.`);
      },
      error: error => { if (intent.current()) this.message.set(errorMessage(error, unconfirmed)); },
    });
  }

  private canStart(): boolean { return this.scope.mayEdit() && !this.blocked() && !this.busy(); }

  private intent() {
    const project = this.projectId(), generation = ++this.generation;
    return this.scope.capture(project, () => project === this.projectId() && generation === this.generation);
  }

  private clear(): void {
    this.generation++;
    this.selection.set(null);
    this.busy.set(false);
    this.message.set('');
  }
}

const sha256 = /^[a-f0-9]{64}$/;

function validPreview(value: PageSourceArchivePreview | null): value is PageSourceArchivePreview {
  return !!value && sha256.test(value.archiveSha256) && sha256.test(value.manifestSha256)
    && (value.format === 'leviathan-page' || value.format === 'escriptorium-page')
    && Array.isArray(value.pages) && value.pages.length >= 1 && value.pages.length <= 12
    && value.pages.every((page, index) => page && page.position === index + 1 && !!page.imageFilename && !!page.pageMember
      && [page.width, page.height, page.lineCount].every(number => Number.isSafeInteger(number) && number > 0)
      && sha256.test(page.imageSha256) && sha256.test(page.pageMemberSha256) && Array.isArray(page.issues));
}

function matchesPreview(preview: PageSourceArchivePreview, receipt: PageSourceArchiveReceipt): boolean {
  return !!receipt && receipt.archiveSha256 === preview.archiveSha256 && receipt.manifestSha256 === preview.manifestSha256
    && Number.isSafeInteger(receipt.version) && receipt.version > 0 && typeof receipt.reused === 'boolean'
    && Array.isArray(receipt.pages) && receipt.pages.length === preview.pages.length
    && receipt.pages.every((page, i) => page && page.position === i + 1 && !!page.objectId && !!page.surfaceId && !!page.captureId
      && page.imageFilename === preview.pages[i].imageFilename && page.imageSha256 === preview.pages[i].imageSha256);
}

function matchesProject(projectId: string, project: ProjectPageList, receipt: PageSourceArchiveReceipt): boolean {
  if (!uniqueWorkspaceProject(project, projectId) || (project.version ?? 0) < receipt.version) return false;
  const ids = new Set(receipt.pages.map(page => page.objectId));
  const imported = project.objects.filter(object => ids.has(object.id));
  return imported.length === receipt.pages.length && imported.every((object, index) => {
    const row = receipt.pages[index], [surface] = object.surfaces;
    const capture = surface?.captures[0];
    return row.objectId === object.id && object.surfaces.length === 1 && surface.id === row.surfaceId
      && surface.externalRefs?.['upload:filename'] === row.imageFilename && surface.captures.length === 1
      && capture?.id === row.captureId && capture.frame?.imageRef === row.captureId
      && capture.frame.imageChecksum?.algorithm === 'sha256' && capture.frame.imageChecksum.digest === row.imageSha256;
  });
}

function errorMessage(error: { status?: number; error?: { message?: unknown } } | null, fallback: string): string {
  if (error?.status === 413) return 'Choose a PAGE and images ZIP up to 64 MiB.';
  return [400, 409, 412, 415, 422].includes(error?.status ?? 0) && typeof error?.error?.message === 'string'
    ? error.error.message : fallback;
}
