import { Component, effect, Inject, input, Optional, signal } from '@angular/core';
import { EMPTY, Subscription, switchMap, take, timeout } from 'rxjs';
import { ApiClient, ProjectPayload } from './api-client';
import { persistedWorkspaceOwnerFromFreshProfile } from './principal-profile';
import { notifyWorkspaceBoundary } from './workspace-access';
import { WORKSPACE_ACCESS, WorkspaceAccess, WorkspaceDraftScope } from './workspace-access-types';
import { uniqueWorkspaceProject } from './workspace-component-scope';
import { WorkspaceDraftStore } from './workspace-draft-store';

/** A user-initiated preservation copy. It never resolves, imports or replays a write. */
@Component({
  selector: 'app-workspace-recovery-download',
  standalone: true,
  template: `
    @if (available()) {
      <section aria-label="Local recovery history">
        <button type="button" (click)="download()" [disabled]="busy()">Download local recovery history</button>
        <span class="hint">Copies stored local history, excluding changes held only in this editor. Pending saves remain unresolved.</span>
        @if (status()) { <p role="status">{{ status() }}</p> }
      </section>
    }
  `,
})
export class WorkspaceRecoveryDownload {
  readonly lineId = input.required<string>();
  readonly surfaceId = input.required<string>();
  protected readonly busy = signal(false);
  protected readonly status = signal('');
  private readonly store = new WorkspaceDraftStore();
  private alive = true;
  private version = 0;
  private request: Subscription | null = null;
  private readonly unsubscribe: (() => void) | undefined;

  constructor(private readonly api: ApiClient,
    @Optional() @Inject(WORKSPACE_ACCESS) private readonly access: WorkspaceAccess | null) {
    this.unsubscribe = access?.subscribe(() => this.reset());
    effect(() => { this.lineId(); this.surfaceId(); this.reset(); });
  }

  private scope(): WorkspaceDraftScope | null {
    if (!this.alive || this.access?.isActive() !== true) return null;
    const owner = this.access.owner(), projectId = this.access.projectId();
    if (!owner || !projectId || !this.lineId() || !this.surfaceId()
      || owner.accountId === 'usr-local' || owner.accountId === 'usr-bootstrap') return null;
    return { ...owner, projectId, surfaceId: this.surfaceId(), lineId: this.lineId(), layer: 'L1Diplomatic' };
  }
  protected available(): boolean { return this.scope() !== null; }
  private sameScope(a: WorkspaceDraftScope | null, b: WorkspaceDraftScope): boolean {
    return a !== null && a.workspaceNamespace === b.workspaceNamespace && a.accountId === b.accountId
      && a.projectId === b.projectId && a.surfaceId === b.surfaceId && a.lineId === b.lineId && a.layer === b.layer;
  }
  private reset(): void {
    this.version++;
    const old = this.request; this.request = null; old?.unsubscribe();
    this.busy.set(false); this.status.set('');
  }
  private targetExists(project: ProjectPayload, scope: WorkspaceDraftScope): boolean {
    return uniqueWorkspaceProject(project, scope.projectId) && project.objects.some(object =>
      object.surfaces.some(surface => surface.id === scope.surfaceId && surface.lines.some(line => line.id === scope.lineId)));
  }

  protected download(): void {
    if (this.busy()) return;
    const scope = this.scope(), intent = this.access?.capture();
    if (!scope || !intent || intent.projectId !== scope.projectId) return;
    this.reset(); const version = this.version;
    const current = () => this.alive && version === this.version && intent.current() && this.sameScope(this.scope(), scope);
    const api = this.api.forWorkspaceRequest({ ...intent, current });
    this.busy.set(true); this.status.set('Checking current access…');
    this.request = api.me().pipe(take(1), switchMap(profile => {
      if (!current()) return EMPTY;
      const owner = persistedWorkspaceOwnerFromFreshProfile(profile);
      if (!owner || owner.accountId !== scope.accountId || owner.workspaceNamespace !== scope.workspaceNamespace) {
        this.reset();
        // Every listener is notified before any listener failure is rethrown.
        // This component also invalidates its own captured continuation above.
        try { notifyWorkspaceBoundary('authorization-denied'); } catch { /* Remain locally fenced. */ }
        return EMPTY;
      }
      return api.loadProjectFresh(scope.projectId).pipe(take(1));
    }), timeout(15000)).subscribe({
      next: project => {
        if (!current()) return;
        if (!this.targetExists(project, scope)) {
          this.status.set('Current line access could not be verified. Local records are retained.'); return;
        }
        const result = this.store.exportRecovery(scope);
        if (!current()) return;
        if (!result.ok) { this.status.set('Recovery history could not be copied. Local records are retained.'); return; }
        let url: string | null = null;
        try {
          const blob = new Blob([result.json], { type: 'application/json;charset=utf-8' });
          if (!current()) return;
          url = URL.createObjectURL(blob);
          if (!current()) return;
          const anchor = document.createElement('a');
          anchor.href = url; anchor.download = 'leviathan-recovery-history.json';
          if (!current()) return;
          anchor.click();
          if (current()) this.status.set(`Recovery copy prepared with ${result.recordCount} local records. Pending saves remain unresolved.`);
        } catch {
          if (current()) this.status.set('Recovery history could not be downloaded. Local records are retained.');
        } finally {
          // No owned URL crosses an async continuation or remains after this action.
          if (url !== null) URL.revokeObjectURL(url);
        }
      },
      error: () => {
        if (current()) { this.busy.set(false); this.status.set('Current access could not be checked. Local records are retained.'); }
      },
      complete: () => { if (current()) this.busy.set(false); },
    });
  }
  ngOnDestroy(): void { this.alive = false; this.unsubscribe?.(); this.reset(); }
}
