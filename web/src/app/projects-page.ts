import { Component, computed, OnDestroy, signal, viewChild, inject, effect, ElementRef, untracked } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { apiKey, apiKeyRevision, ApiKeyStorageKey, cacheCredentialGeneration } from './auth';
import { cacheAuthorityRevision, ensureCacheAuthorityRevision, CacheAuthorityRevisionStorageKey, clearCache } from './offline-cache-storage';
import { WorkspaceAccessCoordinator } from './workspace-access';
import { WORKSPACE_ACCESS } from './workspace-access-types';
import type { WorkspaceAccessState, WorkspaceRequestIntent } from './workspace-access-types';
import { persistedAccountFromFreshProfile, persistedWorkspaceOwnerFromFreshProfile } from './principal-profile';
import type { PrincipalProfile, WorkspaceOwner } from './principal-profile';
import { WorkspaceComponentScope, uniqueWorkspaceProject } from './workspace-component-scope';
import { catchError, concatMap, defaultIfEmpty, EMPTY, exhaustMap, finalize, from, map, of, Subscription, switchMap, take, takeWhile, timeout, timer, toArray } from 'rxjs';
import { ApiClient, IiifManifestPreview, JobSummary, LayoutProfile, LineTextImportResult, NamedLayoutPage, PageLayoutZipTarget, PdfUploadReceipt, ProjectPageList, RecognitionModelInfo } from './api-client';
import type { SearchHit, SearchScope } from './api-client';
import { SurfaceView } from './surface-view';
import type { PageLayoutAttached } from './surface-view';
import { ProjectMembersPanel } from './project-members-panel';
import { SessionsAdminPanel } from './sessions-admin-panel';
import { ModelRegistryPanel } from './model-registry-panel';
import { ProjectHealthPanel } from './project-health-panel';
import { PageThumbnails } from './page-thumbnails';
import { ObjectPageOrder, expectedPageMove, presentedObjectPages } from './object-page-order';
import type { ObjectPageMove } from './object-page-order';
import { ReviewedDatasetPanel } from './reviewed-dataset-panel';
import { PageSourceArchivePanel } from './page-source-archive-panel';

interface ProjectRow {
  id: string;
  name: string;
}

type WorkspaceSearchScope = SearchScope | 'workspace-current-diplomatic';
type PresentedSearchHit = SearchHit & { projectId?: string; projectName?: string };

interface ImageUploadOutcome {
  filename: string;
  receipt?: PdfUploadReceipt;
  issue?: string;
}

interface IiifUploadState {
  readonly current: () => boolean;
  readonly file: File;
  readonly busy: boolean;
  readonly message: string;
  readonly preview?: IiifManifestPreview;
}

const importGuidance = 'Keep the original CSV and review saved revisions before submitting any records again.';
const importUnavailable = `Import outcome unavailable. ${importGuidance}`;

function importAcknowledgement(value: unknown): LineTextImportResult | null {
  if (!value || typeof value !== 'object') return null;
  const r = value as Partial<LineTextImportResult>;
  const count = (n: unknown): n is number => typeof n === 'number' && Number.isSafeInteger(n) && n >= 0;
  if (!count(r.applied) || !count(r.skipped) || !Array.isArray(r.rows)) return null;
  const total = r.applied + r.skipped;
  if (!count(total) || r.rows.length !== Math.min(total, 50)) return null;
  let appliedInSample = 0;
  for (const row of r.rows) {
    if (!row || typeof row.lineId !== 'string' || typeof row.applied !== 'boolean') return null;
    if (row.applied) appliedInSample++;
  }
  if (appliedInSample > r.applied || r.rows.length - appliedInSample > r.skipped) return null;
  if ('stopped' in r || 'stopReason' in r || 'stoppedAtRow' in r || 'unattempted' in r) {
    if (r.stopped !== true || r.stopReason !== 'write_access_lost' || r.applied === 0
      || !count(r.stoppedAtRow) || r.stoppedAtRow < total + 2 || !count(r.unattempted)) return null;
  }
  return r as LineTextImportResult;
}

/**
 * Workspace landing page: collection list (project-plan §4 web workspace). Operates against
 * the versioned REST contract; when the API is offline the page degrades gracefully.
 */
@Component({
  selector: 'app-projects-page',
  providers: [{ provide: WORKSPACE_ACCESS, useFactory: () => inject(ProjectsPage).workspaceAccess }],
  standalone: true,
  template: `
    @if (!collectionsAvailable() || selectedId() && !workspaceAvailable()) {
      <p role="status">{{ accessMessage() }}</p>
      <p class="hint">First <a href="#sign-in">sign in above</a>, then retry. If this workspace belongs to another account, restore that account; do not clear its drafts.</p>
      <button type="button" (click)="retryAccess()">Retry access</button>
    }
    <section id="collections" data-workspace-protected data-workspace-collections [hidden]="!collectionsAvailable()" [attr.inert]="!collectionsAvailable() ? '' : null">
      <h2>Collections</h2>
      <p class="next-step">Next: choose a collection from the list. It contains your pages, images and transcriptions. For a first test, choose the sample collection supplied by your project owner. <strong>New collection</strong> starts an empty project; it does not import pages.</p>
      <button type="button" (click)="create()">New collection</button>
      @if (creationError()) { <p role="alert">{{ creationError() }}</p> }
      @if (createdId()) { <p role="status">Collection created: <code>{{ createdId() }}</code>. Choose it below to add pages.</p> }
      <ul>
        @for (project of projects(); track project.id) {
          <li>
            <button type="button" class="link" (click)="select(project.id)" [disabled]="navigationBlocked()">{{ project.name }}</button>
            <code>{{ project.id }}</code>
          </li>
        } @empty {
          <li>No collections available. Ask your project owner to import sample pages or grant you access; create a collection if your role permits.</li>
        }
      </ul>
    </section>

    @if (selected(); as project) {
      @if (payload(selectedId()!); as payload) {
        <section data-workspace-protected [hidden]="!workspaceAvailable()" [attr.inert]="!workspaceAvailable() ? '' : null">
          <h2>{{ payload.name }}</h2>
          @if (surfaceIds().length === 0) {
            <p class="next-step" role="status">This collection has no pages yet.
              {{ mayEditSelectedProject() ? 'Upload page images or a PDF.' : 'Choose another collection or ask an editor to add pages.' }}
            </p>
          } @else {
            <p class="next-step">Next: open a <strong>surface</strong> in the list below to see its image and lines. You can also search saved text in this collection.</p>
          }
          @if (mayEditSelectedProject()) {
            <div data-workspace-protected data-workspace-role="annotator,reviewer,admin" class="tools">
              <label>Upload page images
                <input type="file" multiple accept=".jpg,.jpeg,.png,image/jpeg,image/png" (change)="uploadCaptures($event)" [disabled]="imageUploadBusy() || navigationBlocked()" />
              </label>
              <label>Upload a PDF
                <input type="file" accept=".pdf,application/pdf" (change)="uploadCaptures($event, true)"
                  [disabled]="imageUploadBusy() || navigationBlocked()" />
              </label>
              <span class="hint" role="status">{{ imageUploadMessage() }}</span>
            </div>
            @if (imageUploadIssues().length > 0) {
              <ul class="hint">
                @for (file of imageUploadIssues(); track $index) {
                  <li>{{ file.filename }} · {{ file.issue }}</li>
                }
              </ul>
            }
            <app-page-source-archive-panel [projectId]="selectedId()!" [blocked]="imageUploadBusy() || navigationBlocked()"
              (imported)="applyPageSourceArchive($event)" />
          }
          @if (mayImportIiif()) {
            <details data-workspace-protected data-workspace-role="admin">
              <summary>Import IIIF manifest</summary>
              <label>Manifest file
                <input type="file" accept=".json,application/json,application/ld+json" (change)="previewIiif($event)"
                  [disabled]="iiifUpload()?.busy || navigationBlocked()" />
              </label>
              @if (iiifUpload(); as upload) {
                <p class="hint" role="status">{{ upload.message }}</p>
                @if (upload.preview; as manifest) {
                  <p>{{ manifest.manifestLabel || upload.file.name }} · {{ manifest.pages.length }} pages</p>
                  @if (manifest.rightsStatement) { <p>{{ manifest.rightsStatement }}</p> }
                  @if (manifest.rightsUri) { <p class="hint">{{ manifest.rightsUri }}</p> }
                  @if (manifest.warnings.length) {
                    <ul class="hint">@for (warning of manifest.warnings; track $index) { <li>{{ warning }}</li> }</ul>
                  }
                  <details>
                    <summary>Page order</summary>
                    <ol>
                      @for (page of manifest.pages; track $index) {
                        <li>{{ page.canvasLabel || page.canvasId }}</li>
                      }
                    </ol>
                  </details>
                  <button type="button" (click)="importIiif()" [disabled]="upload.busy || navigationBlocked()">Import manuscript pages</button>
                }
              }
            </details>
          }
          <p class="tools">
            <button type="button" (click)="downloadEdition()">Download edition HTML</button>
            <button type="button" (click)="downloadProjectPdf()">Download searchable PDF</button>
            <span class="hint" role="status">{{ editionStatus() }}</span>
          </p>
          @if (stats(); as s) {
            <p class="hint">
              {{ s.surfaces }} surface(s) · {{ s.lines }} line(s), {{ s.transcribedLines }} transcribed ·
              {{ s.annotations }} annotation(s) · {{ s.flaggedLines }} flagged by profile QA
            </p>
          }
          <details class="bulk">
            <summary>Import line text (CSV)</summary>
            <p class="hint">Header must contain <code>line_id,text</code>. Rows become normal revisions.</p>
            <div class="tools">
              <label>CSV file <input type="file" accept=".csv,text/csv" (change)="onCsvFile($event)" /></label>
              <select [value]="importLayer()" (change)="onImportLayer($event)">
                <option value="L1Diplomatic">L1 diplomatic</option>
                <option value="L2Editorial">L2 editorial</option>
              </select>
              <span class="hint" role="status">{{ importStatus() }}</span>
            </div>
          </details>

          @if (review(); as r) {
            <p class="hint">
              Review: {{ r.reviewedLines }}/{{ r.transcribedLines }} reviewed ·
              {{ r.doubleReviewedLines }} double-reviewed · {{ r.disputedLines }} disputed ·
              {{ r.acceptedLines ?? 0 }} accepted · {{ r.correctedLines ?? 0 }} corrected ·
              <b>{{ r.needsAdjudication }}</b> need adjudication
              <button type="button" (click)="downloadAdjudication()">Download adjudication CSV</button>
            </p>
            @if (r.needsAdjudication > 0) {
              <ul aria-label="Lines requiring adjudication">
                @for (entry of adjudicationLines(); track entry.lineId) {
                  <li>
                    <button type="button" class="link" (click)="openReviewLine(entry)">
                      {{ entry.lineId }}
                    </button>
                    <span class="hint">{{ entry.reviewers.join(', ') }} → {{ entry.outcomes.join(', ') }} · {{ entry.text }}</span>
                  </li>
                }
              </ul>
              @if (r.needsAdjudication > adjudicationPreviewSize) {
                <button type="button" (click)="toggleAdjudication()" [attr.aria-expanded]="showAllAdjudication()">
                  @if (showAllAdjudication()) { Show first {{ adjudicationPreviewSize }} adjudication entries }
                  @else { Show all {{ r.needsAdjudication }} adjudication entries }
                </button>
              }
            }
          }
          <app-sessions-admin-panel />
          @defer {
            <app-project-health-panel [projectId]="selectedId()!" />
            <app-project-members-panel [projectId]="selectedId()!" />
            <app-model-registry-panel />
          }
          @if (mayEditSelectedProject() && surfaceIds().length > 0) {
            <div class="tools">
              @if (layoutJobPages().length > 1) {
                <button type="button" (click)="toggleAllJobPages(false)" [disabled]="pageJobBusy() || pageOrderBusy() || navigationBlocked()">
                  {{ layoutSelection().length === layoutJobPages().length ? 'Clear layout selection' : 'Select all pages without layout' }}
                </button>
              }
              <button type="button" (click)="queuePageSelection(false)"
                [disabled]="layoutSelection().length === 0 || pageJobBusy() || pageOrderBusy() || navigationBlocked()">
                Queue layout for selected pages
              </button>
              <label><input type="checkbox" [checked]="batchColumnSearch()" [disabled]="pageJobBusy()"
                (change)="setBatchColumnSearch($event)" /> Search for writing columns</label>
              <span class="hint" role="status">{{ pageJobMessage() }}</span>
            </div>
            @if (layoutSelection().length) {
              <details>
                <summary>Named layout for selected pages</summary>
                <div class="tools">
                  <button type="button" (click)="loadBatchLayoutProfiles()"
                    [disabled]="!namedLayoutTargets() || loadingBatchProfiles() || pageJobBusy() || navigationBlocked()">
                    Load layout profiles for selection
                  </button>
                  @if (availableBatchProfiles().length) {
                    <label>Layout profile
                      <select #batchProfile [value]="batchProfileName()" [disabled]="pageJobBusy()"
                        (change)="batchProfileName.set(batchProfile.value)">
                        <option value="">Choose a profile</option>
                        @for (profile of availableBatchProfiles(); track profile.name) {
                          <option [value]="profile.name">{{ profile.label }}</option>
                        }
                      </select>
                    </label>
                    <button type="button" (click)="queueNamedLayoutSelection()"
                      [disabled]="!batchProfileName() || pageJobBusy() || pageOrderBusy() || navigationBlocked()">
                      Queue named layout
                    </button>
                  }
                  <span class="hint" role="status">{{ batchProfileStatus() }}</span>
                </div>
              </details>
            }
            @if (preparedJobPages().length > 0) {
              <details (toggle)="loadPageModels($event)">
                <summary>Local OCR for selected pages</summary>
                <div class="tools">
                  @if (preparedJobPages().length > 1) {
                    <button type="button" (click)="toggleAllJobPages(true)" [disabled]="pageJobBusy() || pageOrderBusy() || navigationBlocked()">
                      {{ recognitionSelection().length === preparedJobPages().length ? 'Clear OCR selection' : 'Select all pages with lines' }}
                    </button>
                  }
                  <label>Recognition model
                    <select [value]="pageModel()" (change)="selectPageModel($event)" [disabled]="pageJobBusy()">
                      <option value="">Choose a local model</option>
                      @for (model of pageModels(); track model.name) { <option [value]="model.name">{{ model.name }}</option> }
                    </select>
                  </label>
                  <button type="button" (click)="queuePageSelection(true)"
                    [disabled]="recognitionSelection().length === 0 || !pageModel() || pageJobBusy() || pageOrderBusy() || navigationBlocked()">
                    Queue local OCR
                  </button>
                  <span class="hint" role="status">{{ pageModelMessage() }}</span>
                </div>
              </details>
            }
            @if (recognitionSelection().length > 0) {
              <p class="tools">
                <button type="button" (click)="downloadSelectedPageLayouts()" [disabled]="pageLayoutZipBusy() || navigationBlocked()">
                  Download selected PAGE ZIP
                </button>
                <button type="button" (click)="downloadSelectedPageLayouts(true)" [disabled]="pageLayoutZipBusy() || navigationBlocked()">
                  Download selected PAGE and images
                </button>
                <span class="hint" role="status">{{ pageLayoutZipStatus() }}</span>
              </p>
            }
          }
          @if (mayEditSelectedProject() && hasPageOrderOptions()) {
            <app-object-page-order [project]="payload" [selected]="jobPageIds()" [status]="pageOrderStatus()"
              [blocked]="pageOrderBusy() || pageJobBusy() || navigationBlocked()" (move)="moveObjectPages($event)" />
          }
          @if (mayEditSelectedProject() && jobPageIds().size >= 2) {
            <app-reviewed-dataset-panel [project]="payload" [selected]="jobPageIds()"
              [blocked]="pageOrderBusy() || pageJobBusy() || navigationBlocked()" />
          }
          @if (hasPageThumbnails()) {
            <button type="button" (click)="togglePageThumbnails()" [attr.aria-expanded]="showPageThumbnails()"
              [disabled]="navigationBlocked()">
              {{ showPageThumbnails() ? 'Show text list' : 'Show page thumbnails' }}
            </button>
          }
          @if (showPageThumbnails() && hasPageThumbnails()) {
            @defer (on immediate) {
              <app-page-thumbnails [project]="payload" [selected]="jobPageIds()" [canSelect]="mayEditSelectedProject()"
                [results]="pageJobResults()" [selectionBlocked]="pageJobBusy() || pageOrderBusy() || navigationBlocked()"
                [navigationBlocked]="navigationBlocked()"
                (selectedChanged)="toggleJobPage($event.id, $event.event)" (pageOpened)="openSurface($event)" />
            } @placeholder {
              <p role="status">Loading page thumbnails…</p>
            } @error {
              <p role="status">Thumbnails could not open. Choose Show text list to select pages.</p>
            }
          } @else {
            <ul>
              @for (object of payload.objects; track object.id) {
                @for (surface of presentedPages(object); track surface.id) {
                  @let pdfPage = surface.externalRefs?.['pdf:page'];
                  @let pdfName = object.metadata?.['pdf:browserFilename'];
                  @let filename = surface.externalRefs?.['upload:filename'] ??
                    (pdfPage && pdfName ? pdfName + ' · page ' + pdfPage : surface.externalRefs?.['iiif:label']);
                  <li>
                    @let ocr = surface.captures.length > 0 && surface.lines.length > 0;
                    @let layout = surface.captures.length > 0 && surface.regions.length === 0;
                    @if (mayEditSelectedProject() && (ocr || layout || object.pageOrderEditable)) {
                      <input type="checkbox"
                        [attr.aria-label]="'Select ' + (filename ?? surface.id) + (ocr ? ' for OCR' : layout ? ' for layout' : ' for page order')"
                        [checked]="jobPageIds().has(surface.id)" [disabled]="pageJobBusy() || pageOrderBusy() || navigationBlocked()"
                        (change)="toggleJobPage(surface.id, $event)" />
                    }
                    <button type="button" class="link" (click)="openSurface(surface.id)">
                      {{ filename ?? 'surface ' + surface.id }} ({{ surface.kind }}, {{ surface.lines.length }} lines)
                    </button>
                    @if (pageJobResults()[surface.id]; as result) {
                      <span class="hint"> {{ result }}</span>
                    }
                  </li>
                }
              }
            </ul>
          }
        </section>
      }
    }

    @if (selectedId() || projects().length) {
      <section data-workspace-protected [hidden]="!searchAvailable()" [attr.inert]="!searchAvailable() ? '' : null">
        <h3>Search</h3>
        @if (selectedId()) { <p class="hint">Search saved revision history or current diplomatic readings.</p> }
        <div class="tools">
          <input [value]="query()" (input)="onQuery($event)" placeholder="word or phrase" aria-label="Search text" />
          <select aria-label="Search match" [value]="searchMode()" (change)="onMode($event)">
            <option value="literal">literal (marks significant)</option>
            <option value="base">base (ignore marks/case)</option>
          </select>
          <select aria-label="Search scope" [value]="effectiveSearchScope()" (change)="onSearchScope($event)">
            @if (selectedId()) {
              <option value="all-revisions">All saved revisions</option>
              <option value="current-diplomatic">Current diplomatic readings</option>
            }
            <option value="workspace-current-diplomatic">Current diplomatic readings across collections</option>
          </select>
          <button type="button" (click)="runSearch()" [disabled]="!query().trim()">Search</button>
          <span class="hint">{{ searchStatus() }}</span>
        </div>
        <ul>
          @for (hit of searchHits(); track [hit.projectId, hit.surfaceId, hit.revisionId, hit.match.start].join('|')) {
            <li>
              <button type="button" class="link" (click)="openHit(hit)">
                @if (hit.projectName) { {{ hit.projectName }} · }{{ hit.lineId }} · {{ hit.layer }}
              </button>
              <span class="hint">[{{ hit.match.start }}..{{ hit.match.end }}] {{ hit.snippet }} · revision <code>{{ hit.revisionId }}</code></span>
            </li>
          } @empty {
            <li class="hint">No results to show. Enter a word and click Search; if nothing matches, try base mode.</li>
          }
        </ul>
      </section>
    }

    @if (openSurfaceId()) {
      <div data-workspace-protected [hidden]="!workspaceAvailable()" [attr.inert]="!workspaceAvailable() ? '' : null">
      <p class="tools">
        <button type="button" (click)="navigateSurface(-1)" [disabled]="navigationBlocked() || !hasSurfaceNeighbour(-1)">← Previous surface</button>
        <button type="button" (click)="navigateSurface(1)" [disabled]="navigationBlocked() || !hasSurfaceNeighbour(1)">Next surface →</button>
      </p>
      @if (navigationBlocked()) { <p role="status">Save or resolve text, unsent form edits, geometry and order work before changing lines, surfaces or collections.</p> }
      @for (viewKey of [selectedId() + '|' + openSurfaceId() + '|' + layoutViewVersion()]; track viewKey) {
        @defer (on immediate) {
          <app-surface-view #surfaceEditor [projectId]="selectedId()!" [surfaceId]="openSurfaceId()!" [focusLineId]="focusLineId()"
            (reviewStateChanged)="refreshReview()" (pageLayoutAttached)="applyPageLayoutAttachment($event)"
            (navigationBlocked)="navigationBlocked.set($event)" />
        } @placeholder {
          <p role="status">Opening surface…</p>
        } @error {
          <p role="status">The surface editor could not load. Reload the workspace to try again.</p>
        }
      }
      </div>
    }
  `,
  styles: [`
    .link { background: none; border: none; color: #334; cursor: pointer; text-decoration: underline; padding: 0; }
    .tools { display: flex; gap: 0.5rem; align-items: center; }
    .hint { color: #667; font-size: 0.85rem; }
    li { margin: 0.2rem 0; }
  `],
  imports: [SurfaceView, ProjectMembersPanel, SessionsAdminPanel, ModelRegistryPanel, ProjectHealthPanel, PageThumbnails, ObjectPageOrder, ReviewedDatasetPanel, PageSourceArchivePanel],
})
export class ProjectsPage implements OnDestroy {
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  private selectionVersion = 0;
  private searchVersion = 0;
  private importVersion = 0;
  private layerVersion = 0;
  private destroyed = false;

  private globalEpoch = 0;
  private bootstrapVersion = 0;
  private globalReady = signal(false);
  private globalAdmission: WorkspaceRequestIntent | null = null;
  private globalAnchor: { owner: WorkspaceOwner | null; mode: string | undefined; accountId: string | null; scope: WorkspaceRequestIntent | null } | null = null;
  private globalOwnerlessLost = false;
  private globalProfile: PrincipalProfile | null = null;
  private pendingOpen: { projectId: string; surfaceId: string; lineId: string } | null = null;
  private bootstrapRequest: Subscription | null = null;
  readonly workspaceAccess: WorkspaceAccessCoordinator<ProjectPageList>;
  private readonly scope: WorkspaceComponentScope;
  protected readonly accessMessage = signal('Checking current access…');
  private readonly storageChanged = (event: StorageEvent) => {
    if (event.key === null || event.key === ApiKeyStorageKey || event.key === CacheAuthorityRevisionStorageKey) this.retryAccess();
  };
  private captureGlobal(): WorkspaceRequestIntent {
    const authority = ensureCacheAuthorityRevision(), credential = apiKey(), generation = cacheCredentialGeneration();
    const epoch = this.globalEpoch, selection = this.selectionVersion;
    return { credential, projectId: '', generation, current: () => !this.destroyed && epoch === this.globalEpoch
      && selection === this.selectionVersion && credential === apiKey() && generation === cacheCredentialGeneration()
      && authority === cacheAuthorityRevision() };
  }
  private captureIntent() {
    const intent = this.workspaceAccess.capture(), projectId = this.selectedId(), selection = this.selectionVersion;
    return intent && intent.projectId === projectId ? { ...intent, projectId,
      current: () => !this.destroyed && selection === this.selectionVersion && projectId === this.selectedId() && intent.current() }
      : { credential: '', projectId: null, generation: -1, current: () => false };
  }
  protected workspaceAvailable(): boolean { return this.workspaceAccess.isActive() && this.workspaceAccess.projectId() === this.selectedId(); }
  protected collectionsAvailable(): boolean {
    const active = this.globalReady() && (this.selectedId() ? this.workspaceAvailable() : this.globalAdmission?.current() === true);
    if (!active) this.concealCollections();
    return active;
  }
  private concealCollections(): void {
    const node = this.element.nativeElement.querySelector<HTMLElement>('[data-workspace-collections]');
    if (node) { node.hidden = true; node.inert = true; }
  }
  private canEditCollections(): boolean {
    if (!this.collectionsAvailable()) return false;
    const role = this.selectedId() ? this.workspaceAccess.state().principal?.role : this.globalProfile?.role;
    return ['annotator','reviewer','admin'].includes(role?.toLowerCase() ?? '');
  }
  private onAccessState(state: WorkspaceAccessState): void {
    if (this.destroyed) return;
    if (state.status !== 'active') {
      this.resetPageSelection();
      if (state.reason !== 'checking-access') {
        this.globalEpoch++; this.globalAdmission = null; this.globalReady.set(false);
        this.globalOwnerlessLost = true;
        if (this.globalAnchor) this.globalAnchor.scope = null;
        this.searchVersion++; this.importVersion++;
      }
      this.accessMessage.set(state.status === 'quarantined'
        ? 'This preserved workspace belongs to the original account. Restore that account to recover its work. Opening another account here is unavailable until recovery is resolved.'
        : 'Workspace access is paused. Restore the original account and connection, then retry. Mounted work remains here.');
      return;
    }
    this.globalReady.set(false); this.concealCollections();
    this.refreshCollections(); this.refreshSummary();
    const pending = this.pendingOpen; this.pendingOpen = null;
    if (pending?.projectId === this.selectedId()) this.openSurface(pending.surfaceId, pending.lineId);
  }
  protected retryAccess(): void {
    if (this.destroyed) return;
    if (this.selectedId()) this.workspaceAccess.retry(); else this.bootstrapCollections();
  }
  private bootstrapCollections(): void {
    const continuity = this.captureGlobal(), version = ++this.bootstrapVersion;
    const intent = { ...continuity, current: () => version === this.bootstrapVersion && continuity.current() };
    this.bootstrapRequest?.unsubscribe();
    this.clearSearch(); this.globalReady.set(false); this.accessMessage.set('Checking current access…');
    this.bootstrapRequest = this.baseApi.forWorkspaceRequest(intent).me(intent.credential).subscribe({
      next: profile => {
        if (!intent.current()) return;
        const mode = profile.mode, accountId = persistedAccountFromFreshProfile(profile);
        if (!(mode === 'account' && accountId !== null || mode === 'local' && profile.authenticated === false || mode === 'bootstrap' && profile.authenticated === true)) {
          if (this.globalAnchor) this.globalOwnerlessLost = true;
          this.accessMessage.set('The current account could not be confirmed.'); return;
        }
        const owner = persistedWorkspaceOwnerFromFreshProfile(profile), anchor = this.globalAnchor;
        if (anchor) {
          const same = anchor.owner !== null && owner !== null && anchor.owner.accountId === owner.accountId && anchor.owner.workspaceNamespace === owner.workspaceNamespace;
          const initial = anchor.owner === null && owner === null && !this.globalOwnerlessLost && anchor.scope?.current() === true && anchor.mode === mode && anchor.accountId === accountId;
          if (!same && !initial) { this.globalOwnerlessLost = true; this.accessMessage.set('Restore the original account. This mounted workspace cannot transfer its retained work to another owner.'); return; }
        }
        this.globalProfile = profile; this.globalAdmission = intent;
        this.fetchCollections(intent, true);
      },
      error: () => { if (this.globalAnchor) this.globalOwnerlessLost = true; this.accessMessage.set('Current access could not be checked. Restore the original account and connection, then retry.'); },
    });
  }
  private fetchCollections(intent: WorkspaceRequestIntent, restore: boolean, onApplied?: () => void): void {
    this.baseApi.forWorkspaceRequest(intent).listProjectsFresh().subscribe({
      next: rows => {
        if (!intent.current()) return;
        if (!Array.isArray(rows) || rows.some(row => !row || typeof row.id !== 'string' || typeof row.name !== 'string') || new Set(rows.map(row => row.id)).size !== rows.length) {
          if (this.globalAnchor) this.globalOwnerlessLost = true;
          this.globalReady.set(false); this.accessMessage.set('The current collection list could not be confirmed.'); return;
        }
        if (!this.globalAnchor && this.globalProfile) {
          const profile = this.globalProfile, owner = persistedWorkspaceOwnerFromFreshProfile(profile);
          this.globalAnchor = { owner, mode: profile.mode, accountId: persistedAccountFromFreshProfile(profile), scope: owner ? null : this.captureGlobal() };
        }
        this.projects.set(rows); this.globalReady.set(true); this.scope.present(true);
        if (restore) this.restoreDeepLink(rows);
        onApplied?.();
      },
      error: () => { if (this.globalAnchor) this.globalOwnerlessLost = true; this.globalReady.set(false); this.accessMessage.set('The current collection list is unavailable. Retained work has not been discarded.'); },
    });
  }
  private refreshCollections(): void {
    const intent = this.workspaceAccess.capture();
    if (intent) this.fetchCollections(intent, false);
  }
  private refreshSummary(): void {
    const intent = this.captureIntent(); if (!intent.projectId) return;
    this.api.stats(intent.projectId, intent.credential).subscribe({ next: counts => { if (intent.current()) this.stats.set(counts); } });
    this.refreshReview();
  }
  private reviewLoadVersion = 0;
  protected refreshReview(): void {
    const intent = this.captureIntent();
    if (!intent.projectId) return;
    if (this.searchScope() !== 'all-revisions') this.clearSearch();
    const version = ++this.reviewLoadVersion;
    this.api.reviewSummary(intent.projectId, intent.credential).subscribe({
      next: review => { if (intent.current() && version === this.reviewLoadVersion) this.review.set(review); },
      error: () => { /* retain the last authorized review summary */ },
    });
  }
  ngOnDestroy(): void {
    this.destroyed = true; this.bootstrapRequest?.unsubscribe(); this.pageJobPolling?.unsubscribe(); this.workspaceAccess.destroy();
    globalThis.removeEventListener('storage', this.storageChanged);
  }

  private clearSearch(): void {
    this.searchVersion++;
    this.searchHits.set([]);
    this.searchStatus.set('');
  }
  private readonly baseApi: ApiClient;
  private get api(): ApiClient { const intent = this.captureIntent(); return this.baseApi.forWorkspaceRequest(intent); }
  protected readonly projects = signal<ProjectRow[]>([]);
  protected readonly createdId = signal('');
  protected readonly creationError = signal('');
  protected readonly selectedId = signal<string | null>(null);
  protected readonly editionStatus = signal('');
  protected readonly selected = computed(() =>
    this.projects().find(p => p.id === this.selectedId()) ?? null);
  protected readonly payloads = signal<Record<string, ProjectPageList>>({});
  protected readonly openSurfaceId = signal<string | null>(null);
  protected readonly navigationBlocked = signal(false);
  private readonly activeSurface = viewChild<SurfaceView>('surfaceEditor');
  private navigationIsBlocked(): boolean { return this.navigationBlocked() || this.activeSurface()?.hasNavigationWork() === true; }
  protected readonly stats = signal<{
    surfaces: number; lines: number; transcribedLines: number; annotations: number; flaggedLines: number;
  } | null>(null);
  protected readonly importLayer = signal<'L1Diplomatic' | 'L2Editorial'>('L1Diplomatic');
  private readonly imageUpload = signal<{
    current: () => boolean; busy: boolean; message: string; issues: readonly ImageUploadOutcome[];
  } | null>(null);
  protected readonly imageUploadBusy = computed(() => {
    const state = this.imageUpload();
    return state?.current() === true && state.busy;
  });
  protected readonly imageUploadMessage = computed(() => {
    const state = this.imageUpload();
    return state?.current() === true ? state.message : '';
  });
  protected readonly imageUploadIssues = computed(() => {
    const state = this.imageUpload();
    return state?.current() === true ? state.issues : [];
  });

  protected mayEditSelectedProject(): boolean { return this.scope.mayEdit(); }
  protected mayImportIiif(): boolean { return this.scope.role('admin'); }

  private readonly iiifUploadState = signal<IiifUploadState | null>(null);
  protected readonly iiifUpload = computed(() => {
    const state = this.iiifUploadState();
    return state?.current() === true ? state : null;
  });

  protected readonly selectedJobPages = signal<string[]>([]);
  protected readonly pageOrderBusy = signal(false);
  protected readonly pageOrderStatus = signal('');
  protected readonly hasPageOrderOptions = computed(() =>
    this.payloads()[this.selectedId() ?? '']?.objects.some(object => object.pageOrderEditable || object.pageOrderProtected) === true);
  protected readonly presentedPages = presentedObjectPages;
  protected readonly pageJobBusy = signal(false);
  protected readonly pageJobMessage = signal('');
  protected readonly pageJobResults = signal<Record<string, string>>({});
  protected readonly pageLayoutZipBusy = signal(false);
  protected readonly pageLayoutZipStatus = signal('');
  private pageLayoutZipAttempt = 0;
  protected readonly layoutViewVersion = signal(0);
  protected readonly pageModels = signal<RecognitionModelInfo[]>([]);
  protected readonly pageModel = signal('');
  protected readonly pageModelMessage = signal('');
  protected readonly batchColumnSearch = signal(false);
  private readonly batchProfileCatalog = signal<{ targets: string; profiles: LayoutProfile[] } | null>(null);
  protected readonly batchProfileName = signal('');
  protected readonly loadingBatchProfiles = signal(false);
  private readonly batchProfileFeedback = signal('');
  protected readonly showPageThumbnails = signal(false);
  protected readonly hasPageThumbnails = computed(() => this.jobPages().some(page => page.captures.length > 0));
  protected readonly jobPageIds = computed(() => new Set(this.selectedJobPages()));
  private readonly jobPages = computed(() =>
    this.payloads()[this.selectedId() ?? '']?.objects.flatMap(object => [...presentedObjectPages(object)]) ?? []);
  protected readonly preparedJobPages = computed(() => this.jobPages().filter(page => page.captures.length > 0 && page.lines.length > 0));
  protected readonly layoutJobPages = computed(() => this.jobPages().filter(page =>
    page.captures.length > 0 && page.regions.length === 0 && page.lines.length === 0));
  protected readonly layoutSelection = computed(() => this.layoutJobPages().filter(page => this.jobPageIds().has(page.id)).map(page => page.id));
  protected readonly recognitionSelection = computed(() => this.preparedJobPages()
    .filter(page => this.jobPageIds().has(page.id)).map(page => page.id));
  protected readonly namedLayoutTargets = computed(() => {
    const selected = this.selectedJobPages();
    const available = new Set(this.layoutSelection());
    const pages = this.jobPages().filter(page => selected.includes(page.id));
    const kind = pages[0]?.kind?.toLowerCase();
    if (!pages.length || pages.length > 12 || pages.length !== selected.length || pages.some(page => !available.has(page.id))
        || !kind || !pages.every(page => page.kind?.toLowerCase() === kind)) return null;
    const targets: NamedLayoutPage[] = [];
    for (const page of pages) {
      const capture = page.captures[0], frame = capture?.frame;
      const digest = frame?.imageChecksum;
      if (!frame?.imageRef || typeof digest?.algorithm !== 'string' || digest.algorithm.toLowerCase() !== 'sha256'
          || typeof digest.digest !== 'string' || !/^[a-f0-9]{64}$/i.test(digest.digest)) return null;
      targets.push({ surfaceId: page.id, captureId: capture.id, frameRef: frame.imageRef, sha256: digest.digest.toLowerCase() });
    }
    return { kind, pages: targets, key: JSON.stringify([kind, targets]) };
  });
  protected readonly availableBatchProfiles = computed(() => {
    const saved = this.batchProfileCatalog();
    return saved?.targets === this.namedLayoutTargets()?.key ? saved?.profiles ?? [] : [];
  });
  protected readonly batchProfileStatus = computed(() => this.namedLayoutTargets() ? this.batchProfileFeedback()
    : 'Select up to 12 blank pages of one kind with verified local captures.');
  private pageJobReceipt: { selection: string; key: string } | null = null;
  private pageJobPolling: Subscription | null = null;

  private resetPageSelection(): void {
    this.pageJobPolling?.unsubscribe();
    this.pageJobReceipt = null;
    this.pageJobBusy.set(false);
    this.pageOrderBusy.set(false);
    this.pageOrderStatus.set('');
    this.selectedJobPages.set([]);
    this.pageJobMessage.set('');
    this.pageJobResults.set({});
    this.pageLayoutZipAttempt++;
    this.pageLayoutZipBusy.set(false);
    this.pageLayoutZipStatus.set('');
    this.pageModels.set([]);
    this.pageModel.set('');
    this.pageModelMessage.set('');
    this.batchColumnSearch.set(false);
    this.batchProfileCatalog.set(null);
    this.batchProfileName.set('');
    this.batchProfileFeedback.set('');
    this.loadingBatchProfiles.set(false);
    this.showPageThumbnails.set(false);
  }

  protected togglePageThumbnails(): void {
    if (this.scope.active() && !this.navigationIsBlocked()) this.showPageThumbnails.update(visible => !visible);
  }

  protected loadPageModels(event: Event): void {
    if (!(event.target as HTMLDetailsElement).open || !this.scope.mayEdit() || this.pageModels().length > 0) return;
    const intent = this.captureIntent();
    this.baseApi.forWorkspaceRequest(intent).models().pipe(take(1)).subscribe({
      next: models => {
        if (!intent.current()) return;
        const local = Array.isArray(models) ? models.filter(model => model && typeof model.name === 'string' && model.hosted !== true) : [];
        this.pageModels.set(local);
        this.pageModelMessage.set(local.length === 0 ? 'No local recognition model is configured.' : '');
      },
      error: () => { if (intent.current()) this.pageModelMessage.set('Could not load local recognition models.'); },
    });
  }

  protected selectPageModel(event: Event): void {
    const selected = (event.target as HTMLSelectElement).value;
    if (!this.pageJobBusy() && this.scope.mayEdit()) this.pageModel.set(selected);
  }

  protected setBatchColumnSearch(event: Event): void {
    if (!this.pageJobBusy() && this.scope.mayEdit())
      this.batchColumnSearch.set((event.target as HTMLInputElement).checked);
  }

  protected toggleJobPage(id: string, event: Event): void {
    if (!this.mayEditSelectedProject() || this.navigationIsBlocked() || this.pageJobBusy() || this.pageOrderBusy()) return;
    const enabled = (event.target as HTMLInputElement).checked;
    this.selectedJobPages.update(current => enabled ? [...new Set([...current, id])] : current.filter(value => value !== id));
  }

  protected applyPageLayoutAttachment(event: PageLayoutAttached): void {
    const intent = this.captureIntent();
    const projectId = intent.projectId;
    if (!projectId || !intent.current() || !this.scope.mayEdit() || this.openSurfaceId() !== event.surfaceId
        || !uniqueWorkspaceProject(event.project, projectId) || event.project.version === undefined) return;
    const current = this.payloads()[projectId];
    if (!current || (current.version !== undefined && current.version > event.project.version)) return;
    const intendedSurface = (project: ProjectPageList) => project.objects.find(object => object.id === event.objectId)
      ?.surfaces.find(surface => surface.id === event.surfaceId
        && surface.captures[0]?.id === event.captureId && surface.captures[0]?.frame?.imageRef === event.frameRef);
    const older = intendedSurface(current);
    const attached = intendedSurface(event.project);
    if (!older || !attached?.lines.length) return;
    this.payloads.update(payloads => ({ ...payloads, [projectId]: event.project }));
    if (!older.lines.length) this.selectedJobPages.update(ids => ids.filter(id => id !== event.surfaceId));
  }

  protected toggleAllJobPages(recognition: boolean): void {
    if (!this.mayEditSelectedProject() || this.navigationIsBlocked() || this.pageJobBusy() || this.pageOrderBusy()) return;
    const pages = recognition ? this.preparedJobPages() : this.layoutJobPages();
    const eligible = new Set(pages.map(page => page.id));
    const allSelected = pages.every(page => this.jobPageIds().has(page.id));
    this.selectedJobPages.update(current => allSelected
      ? current.filter(page => !eligible.has(page)) : [...new Set([...current, ...eligible])]);
  }

  protected moveObjectPages(move: ObjectPageMove): void {
    const intent = this.captureIntent();
    const projectId = intent.projectId;
    if (!projectId || !intent.current() || !this.scope.mayEdit() || this.navigationIsBlocked()
        || this.pageOrderBusy() || this.pageJobBusy()) return;
    const displayed = this.payloads()[projectId];
    const owner = displayed?.objects.find(object => object.id === move.objectId);
    if (!owner || !displayed.version) return;
    const selected = this.jobPageIds();
    const expected = expectedPageMove(owner, selected, move.beforeSurfaceId);
    if (!expected) return;
    const sameOrder = (ids: readonly string[]) => ids.length === expected.length && ids.every((id, i) => id === expected[i]);
    const changed = !sameOrder(presentedObjectPages(owner).map(page => page.id));
    const scoped = this.baseApi.forWorkspaceRequest(intent);
    const unknown = 'The save outcome could not be confirmed. Check the current page order before retrying.';
    const stale = 'Pages changed in this collection. Review the latest order.';
    this.pageOrderBusy.set(true);
    this.pageOrderStatus.set('Saving page order…');
    scoped.moveObjectPages(projectId, owner.id, displayed.version, [...selected], move.beforeSurfaceId).pipe(
      take(1), defaultIfEmpty(null),
      map(reply => reply?.objectId === owner.id && reply.version === displayed.version! + (changed ? 1 : 0)
        && reply.changed === changed && Array.isArray(reply.surfaceIds) && sameOrder(reply.surfaceIds) ? '' : unknown),
      catchError(error => of(error.status === 412 ? stale : unknown)),
      switchMap(message => intent.current() ? scoped.loadProjectPageList(projectId).pipe(
        take(1), defaultIfEmpty(null),
        map(project => ({ message, project })),
        catchError(() => of({ message: message || unknown, project: null })),
      ) : EMPTY),
      finalize(() => { if (intent.current()) this.pageOrderBusy.set(false); }),
    ).subscribe(({ message, project }) => {
      if (!intent.current()) return;
      const currentVersion = this.payloads()[projectId]?.version ?? 0;
      if (!project || !uniqueWorkspaceProject(project, projectId) || (project.version ?? 0) < currentVersion) {
        this.pageOrderStatus.set(message || unknown);
        return;
      }
      this.payloads.update(current => ({ ...current, [projectId]: project }));
      const updated = project.objects.find(object => object.id === owner.id);
      this.pageOrderStatus.set(message || (updated && sameOrder(presentedObjectPages(updated).map(page => page.id))
        ? changed ? 'Page order saved.' : 'Pages are already in that order.' : stale));
    });
  }

  protected downloadSelectedPageLayouts(includeSources = false): void {
    const intent = this.captureIntent();
    const projectId = intent.projectId;
    if (!projectId || !intent.current() || !this.scope.mayEdit() || this.navigationIsBlocked() || this.pageLayoutZipBusy()) return;
    const selection = this.selectedJobPages();
    const published = this.payloads()[projectId];
    const targets = this.selectedPageLayoutTargets(published, selection, includeSources);
    if (selection.length === 0 || selection.length > 12 || targets.length !== selection.length) {
      this.pageLayoutZipStatus.set(includeSources ? 'Select up to 12 pages with saved layout and verified source checksums.'
        : 'Select up to 12 pages with saved layout and a registered source.');
      return;
    }
    const attempt = ++this.pageLayoutZipAttempt;
    const current = () => attempt === this.pageLayoutZipAttempt && intent.current()
      && selection === this.selectedJobPages() && !this.navigationIsBlocked();
    const api = this.baseApi.forWorkspaceRequest({ ...intent, current });
    this.pageLayoutZipBusy.set(true);
    const preparing = includeSources ? 'Preparing PAGE and images…' : 'Preparing PAGE ZIP…';
    this.pageLayoutZipStatus.set(preparing);
    const changed = 'The selected pages changed. Review the selection and try again.';
    const failed = includeSources
      ? 'Could not prepare PAGE and images. Choose fewer pages with local, verified PNG or JPEG sources and distinct filenames.'
      : 'Could not prepare the selected PAGE ZIP. Check that each page has layout and a distinct registered image filename. Export older PDFs separately if their page filenames match.';
    api.loadProjectPageList(projectId).pipe(
      take(1),
      switchMap(project => {
        if (!current()) return EMPTY;
        const updated = uniqueWorkspaceProject(project, projectId) ? this.selectedPageLayoutTargets(project, selection, includeSources) : [];
        if (project.version === undefined || updated.length !== targets.length
            || updated.some((item, i) => item.surfaceId !== targets[i].surfaceId || item.captureId !== targets[i].captureId
              || item.frameRef !== targets[i].frameRef || item.sourceSha256 !== targets[i].sourceSha256)) {
          this.pageLayoutZipStatus.set(changed);
          return EMPTY;
        }
        return includeSources ? api.selectedPageSourcesZip(projectId, project.version, targets)
          : api.selectedPageLayoutZip(projectId, project.version, targets);
      }),
      finalize(() => {
        if (attempt !== this.pageLayoutZipAttempt) return;
        this.pageLayoutZipBusy.set(false);
        if (intent.current() && this.pageLayoutZipStatus() === preparing) this.pageLayoutZipStatus.set(changed);
      }),
    ).subscribe({
      next: archive => {
        if (!current()) return;
        if (archive.type !== 'application/zip' || archive.size === 0 || archive.size > (includeSources ? 64 : 12) * 1024 * 1024) {
          this.pageLayoutZipStatus.set(failed);
          return;
        }
        const url = URL.createObjectURL(archive);
        try {
          const link = document.createElement('a');
          link.href = url;
          link.download = projectId + (includeSources ? '-page-sources.zip' : '-page-layout.zip');
          link.click();
          this.pageLayoutZipStatus.set(includeSources ? 'PAGE and images ZIP ready. Check your browser’s downloads.'
            : 'Selected PAGE ZIP ready. Check your browser’s downloads.');
        } finally { URL.revokeObjectURL(url); }
      },
      error: error => { if (current()) this.pageLayoutZipStatus.set(error.status === 412 ? changed : failed); },
    });
  }

  private selectedPageLayoutTargets(project: ProjectPageList | undefined, selection: readonly string[],
                                    includeSources: boolean): (PageLayoutZipTarget & { sourceSha256?: string })[] {
    if (!project) return [];
    const chosen = new Set(selection);
    return project.objects.flatMap(object => [...presentedObjectPages(object)]).flatMap(surface => {
      const capture = surface.captures[0];
      const frameRef = capture?.frame?.imageRef;
      if (!chosen.has(surface.id) || !surface.lines.length || !frameRef) return [];
      const checksum = capture.frame?.imageChecksum;
      if (includeSources && !(typeof checksum?.algorithm === 'string' && checksum.algorithm.toLowerCase() === 'sha256'
        && typeof checksum.digest === 'string' && /^[a-f0-9]{64}$/i.test(checksum.digest))) return [];
      return [{ surfaceId: surface.id, captureId: capture.id, frameRef,
        ...(includeSources && checksum ? { sourceSha256: checksum.digest.toLowerCase() } : {}) }];
    });
  }

  protected loadBatchLayoutProfiles(): void {
    const targets = this.namedLayoutTargets();
    const intent = this.captureIntent();
    if (!targets || !intent.projectId || !intent.current() || !this.scope.mayEdit()
        || this.pageJobBusy() || this.navigationIsBlocked() || this.loadingBatchProfiles()) return;
    const current = () => intent.current() && this.namedLayoutTargets()?.key === targets.key && !this.navigationIsBlocked();
    this.batchProfileCatalog.set(null);
    this.batchProfileName.set('');
    this.batchProfileFeedback.set('');
    this.loadingBatchProfiles.set(true);
    this.baseApi.forWorkspaceRequest({ ...intent, current })
      .listLayoutProfiles(intent.projectId, targets.pages[0].surfaceId, intent.credential).pipe(
        timeout(15_000), take(1), finalize(() => { if (intent.current()) this.loadingBatchProfiles.set(false); }),
      ).subscribe({
        next: profiles => {
          if (!current()) return;
          const admitted = Array.isArray(profiles) ? profiles.filter(profile => profile && typeof profile.name === 'string'
            && typeof profile.label === 'string' && typeof profile.version === 'string' && /^[a-f0-9]{64}$/i.test(profile.version)) : [];
          this.batchProfileCatalog.set({ targets: targets.key, profiles: admitted });
          if (!admitted.length) this.batchProfileFeedback.set('No named layout profile is installed for the selected kind.');
        },
        error: () => { if (current()) this.batchProfileFeedback.set('Could not load layout profiles for this selection.'); },
      });
  }

  protected queueNamedLayoutSelection(): void {
    const profile = this.availableBatchProfiles().find(option => option.name === this.batchProfileName());
    if (profile) this.queuePageSelection(false, profile);
  }

  protected queuePageSelection(recognition: boolean, profile?: LayoutProfile): void {
    const intent = this.captureIntent();
    const projectId = intent.projectId;
    const surfaces = recognition ? this.recognitionSelection() : this.layoutSelection();
    const packageName = recognition ? this.pageModel() : undefined;
    const targets = profile ? this.namedLayoutTargets() : null;
    const searchColumns = !profile && !recognition && this.batchColumnSearch();
    const description = recognition ? 'OCR' : 'Layout';
    if (!projectId || !intent.current() || surfaces.length === 0 || this.navigationIsBlocked()
      || this.pageJobBusy() || this.pageOrderBusy() || !this.scope.mayEdit()
      || profile && (!targets || !this.availableBatchProfiles().includes(profile))
      || recognition && !this.pageModels().some(model => model.name === packageName)) return;
    const selection = profile ? JSON.stringify([profile.name, profile.version, targets!.key])
      : JSON.stringify([packageName, searchColumns, surfaces]);
    if (this.pageJobReceipt?.selection !== selection) this.pageJobReceipt = { selection, key: globalThis.crypto.randomUUID() };
    this.pageJobBusy.set(true);
    this.pageJobResults.set({});
    this.pageJobMessage.set(`Queuing ${description.toLowerCase()}…`);
    const scoped = this.baseApi.forWorkspaceRequest(intent);
    const onFailure = (message: string) => {
      if (!intent.current()) return;
      this.pageJobBusy.set(false);
      this.pageJobMessage.set(message);
    };
    const applyStatus = (job: JobSummary) => {
      if (!intent.current()) return;
      if (!this.publishPageJobStatus(job, recognition)) {
        onFailure('Check Jobs for the saved job status.');
        return;
      }
      if (this.pageJobBusy()) return;
      scoped.loadProjectPageList(projectId).pipe(take(1)).subscribe({
        next: project => {
          if (!intent.current() || !uniqueWorkspaceProject(project, projectId)) return;
          this.payloads.update(value => ({ ...value, [projectId]: project }));
          const open = this.openSurfaceId();
          if (open && surfaces.includes(open) && !this.navigationIsBlocked()) this.layoutViewVersion.update(value => value + 1);
          this.refreshSummary();
        },
        error: () => onFailure('The job finished. Reopen the collection to refresh its pages.'),
      });
    };
    (profile && targets
      ? scoped.queueNamedLayout(projectId, this.pageJobReceipt.key, targets.kind, profile, targets.pages)
      : scoped.queuePageJob(projectId, surfaces, this.pageJobReceipt.key, packageName, searchColumns))
      .pipe(take(1), defaultIfEmpty(null)).subscribe({
      next: job => {
        if (!intent.current()) return;
        if (!job || !this.publishPageJobStatus(job, recognition)) {
          onFailure('The job could not be confirmed. Retry the same selection.');
          return;
        }
        this.selectedJobPages.update(pages => pages.filter(id => !surfaces.includes(id)));
        this.pageJobReceipt = null;
        this.pageJobPolling?.unsubscribe();
        if (!this.pageJobBusy()) { applyStatus(job); return; }
        this.pageJobPolling = timer(1500, 1500).pipe(
          takeWhile(() => intent.current() && this.pageJobBusy()),
          exhaustMap(() => scoped.jobSnapshot(job.id)),
        ).subscribe({
          next: status => {
            if (status?.id === job.id) applyStatus(status);
            else onFailure('Check Jobs for the saved job status.');
          },
          error: () => onFailure('Check Jobs for the saved job status.'),
        });
      },
      error: error => {
        const message = profile && [409, 412].includes(error?.status) && typeof error?.error?.message === 'string'
          ? error.error.message : 'The job could not be confirmed. Retry the same selection.';
        onFailure(message);
      },
    });
  }

  private publishPageJobStatus(job: JobSummary, recognition: boolean): boolean {
    if (job?.type !== (recognition ? 'recognize.project' : 'layout.project')
      || typeof job.id !== 'string' || typeof job.status !== 'string') return false;
    const status = job.status.toLowerCase();
    if (!['pending', 'running', 'succeeded', 'failed', 'cancelled'].includes(status)) return false;
    const description = recognition ? 'OCR' : 'Layout';
    const outcomes: Record<string, string> = {};
    for (const result of job.outputs ?? []) {
      if (result.artifact.algorithm !== (recognition ? 'recognition-page' : 'layout-page')) continue;
      const value = result.artifact.digest;
      if (value === 'lines=0' || value === 'no-lines') outcomes[result.entity] = 'No lines available';
      else if (/^lines=\d+$/.test(value)) outcomes[result.entity] = `${description} saved (${value.slice(6)} lines)`;
      else if (value === 'already-has-layout') outcomes[result.entity] = 'Existing layout kept';
      else if (value === 'layout-model-unavailable') outcomes[result.entity] = 'No learned layout model on the worker';
      else if (value === 'layout-profile-changed') outcomes[result.entity] = 'The worker layout profile changed or is unavailable';
      else if (value === 'source-changed' || value === 'capture-unavailable' || value === 'geometry-changed')
        outcomes[result.entity] = 'Source or layout changed';
      else if (value === 'project-conflict') outcomes[result.entity] = 'Collection changed during the job. Select this page and retry.';
      else if (value === 'failed') outcomes[result.entity] = `${description} failed`;
    }
    this.pageJobResults.set(outcomes);
    this.pageJobBusy.set(status === 'pending' || status === 'running');
    this.pageJobMessage.set(`${description} job ${status === 'succeeded' ? 'finished' : status}.`);
    return true;
  }

  protected uploadCaptures(event: Event, pdf = false): void {
    const input = event.target as HTMLInputElement;
    const files = Array.from(input.files ?? []);
    input.value = '';
    if (files.length === 0 || !this.mayEditSelectedProject() || this.imageUploadBusy() || this.navigationIsBlocked()) return;
    const intent = this.captureIntent();
    const projectId = intent.projectId;
    if (!projectId || !intent.current()) return;
    const show = (busy: boolean, message: string, issues: readonly ImageUploadOutcome[] = []) =>
      this.imageUpload.set({ current: intent.current, busy, message, issues });
    const scoped = this.baseApi.forWorkspaceRequest(intent);
    const unavailable = 'Upload could not be confirmed. Check the collection or retry the same file.';
    from(files).pipe(
      concatMap((file, index) => {
        if (!intent.current()) return EMPTY;
        show(true, pdf ? 'Uploading and rendering PDF pages…'
          : files.length === 1 ? 'Uploading page image…' : `Uploading image ${index + 1} of ${files.length}…`);
        const filename = file.name;
        const missing: ImageUploadOutcome = { filename, issue: unavailable };
        if (file.size > (pdf ? 64 : 16) * 1024 * 1024)
          return of<ImageUploadOutcome>({ filename, issue: pdf ? 'Choose a PDF up to 64 MiB.' : 'Choose an image up to 16 MiB.' });
        const upload = pdf ? scoped.uploadProjectPdf(projectId, file) : scoped.uploadProjectImage(projectId, file).pipe(
          map(receipt => receipt && { objectId: receipt.objectId, reused: receipt.reused,
            pages: [{ surfaceId: receipt.surfaceId, captureId: receipt.captureId }] }),
        );
        return upload.pipe(
          take(1),
          map((receipt): ImageUploadOutcome => receipt && typeof receipt.objectId === 'string'
            && Array.isArray(receipt.pages) && receipt.pages.length > 0
            && receipt.pages.every(page => page && typeof page.surfaceId === 'string' && typeof page.captureId === 'string')
            && new Set(receipt.pages.map(page => page.surfaceId)).size === receipt.pages.length
            && typeof receipt.reused === 'boolean' ? { filename, receipt } : missing),
          defaultIfEmpty(missing),
          catchError((error: { status?: number; error?: { code?: unknown; message?: unknown } } | null) => {
            const status = error?.status;
            const sourceUnavailable = status === 409 && error?.error?.code === 'saved_capture_unavailable';
            const issue = (sourceUnavailable || status === 422) && typeof error?.error?.message === 'string'
              ? error.error.message
              : status === 422 || status === 415
                ? (pdf ? 'Choose a readable PDF.' : 'Choose a readable JPEG or PNG page image.')
                : status === 413 ? 'The file exceeds the upload size limit.' : unavailable;
            return of<ImageUploadOutcome>({ filename, issue });
          }),
        );
      }),
      toArray(),
      switchMap(outcomes => {
        if (!intent.current()) return EMPTY;
        if (!outcomes.some(outcome => outcome.receipt)) return of({ outcomes, project: null });
        return scoped.loadProjectPageList(projectId).pipe(take(1), defaultIfEmpty(null),
          map(project => ({ outcomes, project })), catchError(() => of({ outcomes, project: null })));
      }),
    ).subscribe({
      next: ({ outcomes, project }) => {
        if (!intent.current()) return;
        const known = project && uniqueWorkspaceProject(project, projectId) ? project : null;
        const confirmed = new Set(outcomes.filter(({ receipt }) => {
          if (!receipt || !known) return false;
          const object = known.objects.find(item => item.id === receipt.objectId);
          if (!object) return false;
          const matches = (surface: typeof object.surfaces[number], page: PdfUploadReceipt['pages'][number]) =>
            surface.id === page.surfaceId && surface.captures.some(capture => capture.id === page.captureId);
          if (!pdf) return object.surfaces.some(surface => matches(surface, receipt.pages[0]));
          return object.surfaces.length === receipt.pages.length
            && object.surfaces.every((surface, index) => matches(surface, receipt.pages[index]));
        }));
        if (known && confirmed.size > 0) {
          this.payloads.update(payloads => ({ ...payloads, [projectId]: known }));
          this.refreshSummary();
        }
        const issues = outcomes.filter(outcome => !confirmed.has(outcome))
          .map(outcome => ({ ...outcome, issue: outcome.issue ?? unavailable }));
        const reused = [...confirmed].filter(outcome => outcome.receipt?.reused === true).length;
        if (pdf) {
          const count = outcomes[0].receipt?.pages.length ?? 0;
          show(false, issues[0]?.issue ?? (reused ? 'This PDF is already in the collection.'
            : `Added ${count} ${count === 1 ? 'page' : 'pages'} from the PDF.`));
          return;
        }
        if (files.length === 1) {
          show(false, issues[0]?.issue ?? (reused ? 'This image is already in the collection.' : 'Page image uploaded.'));
          return;
        }
        const added = confirmed.size - reused;
        const messages = [
          `Added ${added} ${added === 1 ? 'page' : 'pages'}.`,
          ...(reused ? [`${reused} already in the collection.`] : []),
          ...(issues.length ? [`${issues.length} ${issues.length === 1 ? 'upload needs' : 'uploads need'} attention.`] : []),
        ];
        show(false, messages.join(' '), issues);
      },
    });
  }

  protected applyPageSourceArchive(project: ProjectPageList): void {
    if (!this.mayEditSelectedProject() || project.id !== this.selectedId()) return;
    this.payloads.update(current => (current[project.id]?.version ?? 0) > (project.version ?? 0)
      ? current : { ...current, [project.id]: project });
    this.refreshSummary();
  }

  protected previewIiif(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.item(0);
    input.value = '';
    if (!file || !this.mayImportIiif() || this.iiifUpload()?.busy || this.navigationIsBlocked()) return;
    const intent = this.captureIntent();
    if (!intent.projectId || !intent.current()) return;
    const state = { current: intent.current, file, busy: true, message: 'Reading IIIF manifest…' };
    const show = (message: string, preview?: IiifManifestPreview) => {
      if (intent.current()) this.iiifUploadState.set({ ...state, busy: false, message, preview });
    };
    if (file.size > 2 * 1024 * 1024) { show('Choose a IIIF manifest up to 2 MiB.'); return; }
    this.iiifUploadState.set(state);
    this.baseApi.forWorkspaceRequest(intent).previewIiifManifest(intent.projectId, file).pipe(take(1)).subscribe({
      next: preview => {
        if (!preview || typeof preview.manifestSha256 !== 'string' || !/^[a-f0-9]{64}$/.test(preview.manifestSha256)
          || !Array.isArray(preview.pages) || preview.pages.length === 0
          || !preview.pages.every(page => page && typeof page.canvasId === 'string')
          || !Array.isArray(preview.warnings) || !preview.warnings.every(warning => typeof warning === 'string')) {
          show('Could not read the IIIF preview. Choose the file again.');
          return;
        }
        show('Review the page order before importing.', preview);
      },
      error: error => show(this.iiifUploadError(error, 'Could not read the IIIF preview. Choose the file again.')),
    });
  }

  protected importIiif(): void {
    const upload = this.iiifUpload();
    if (!upload?.preview || upload.busy || !this.mayImportIiif() || this.navigationIsBlocked()) return;
    const intent = this.captureIntent();
    const projectId = intent.projectId;
    if (!projectId || !intent.current()) return;
    const digest = upload.preview.manifestSha256, pageCount = upload.preview.pages.length;
    const scoped = this.baseApi.forWorkspaceRequest(intent);
    const show = (message: string) => {
      if (intent.current()) this.iiifUploadState.set({ current: intent.current, file: upload.file, busy: false, message });
    };
    const unknown = 'Import could not be confirmed. Check the collection or retry the same manifest file.';
    this.iiifUploadState.set({ ...upload, current: intent.current, busy: true, message: 'Importing manuscript pages…' });
    scoped.uploadIiifManifest(projectId, upload.file, digest).pipe(take(1), switchMap(receipt => {
      if (!intent.current()) return EMPTY;
      if (!receipt || receipt.manifestSha256 !== digest || typeof receipt.objectId !== 'string'
        || typeof receipt.reused !== 'boolean'
        || !Array.isArray(receipt.pages) || receipt.pages.length !== pageCount
        || !receipt.pages.every(page => page && typeof page.surfaceId === 'string' && typeof page.captureId === 'string'))
        return of(null);
      return scoped.loadProjectPageList(projectId).pipe(take(1), defaultIfEmpty(null), map(project => {
        if (!project || !uniqueWorkspaceProject(project, projectId)) return null;
        const object = project.objects.find(item => item.id === receipt.objectId);
        return object?.surfaces.length === pageCount && object.surfaces.every((surface, index) =>
          surface.id === receipt.pages[index].surfaceId && surface.captures[0]?.id === receipt.pages[index].captureId)
          ? { project, reused: receipt.reused } : null;
      }), catchError(() => of(null)));
    })).subscribe({
      next: confirmed => {
        if (!intent.current()) return;
        if (!confirmed) { show(unknown); return; }
        this.payloads.update(payloads => ({ ...payloads, [projectId]: confirmed.project }));
        this.refreshSummary();
        show(confirmed.reused ? 'This IIIF manifest is already in the collection.'
          : `Added ${pageCount} ${pageCount === 1 ? 'page' : 'pages'} from the IIIF manifest.`);
      },
      error: error => show(this.iiifUploadError(error, unknown)),
    });
  }

  private iiifUploadError(error: { status?: number; error?: { code?: unknown; message?: unknown } } | null, fallback: string): string {
    if (error?.status === 413) return 'Choose a IIIF manifest up to 2 MiB.';
    const unavailableReceipt = error?.status === 409 && error.error?.code === 'iiif_receipt_unavailable';
    return (unavailableReceipt || [400, 412, 415, 422].includes(error?.status ?? 0))
      && typeof error?.error?.message === 'string' ? error.error.message : fallback;
  }

  private readonly importFeedback = signal('');
  private readonly partialImportFeedback = signal<{ current: () => boolean; text: string } | null>(null);
  protected readonly importStatus = computed(() => {
    const partial = this.partialImportFeedback();
    if (partial) return partial.current() ? partial.text : '';
    return this.importFeedback();
  });

  protected onImportLayer(event: Event): void {
    if (!(this.workspaceAvailable() && this.scope.mayEdit())) { (event.target as HTMLInputElement).value = this.importLayer(); return; }
    this.layerVersion++;
    this.partialImportFeedback.set(null);
    this.importLayer.set((event.target as HTMLSelectElement).value as 'L1Diplomatic' | 'L2Editorial');
  }

  protected onCsvFile(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (!this.workspaceAvailable() || !this.scope.mayEdit() || this.navigationIsBlocked()) { input.value = ''; return; }
    const file = input.files?.[0];
    const intent = this.captureIntent();
    if (!file || !intent.projectId || this.destroyed) return;
    const projectId = intent.projectId;
    const layer = this.importLayer();
    const layerVersion = this.layerVersion;
    const version = ++this.importVersion;
    this.partialImportFeedback.set(null);
    const current = () => intent.current() && version === this.importVersion
      && layerVersion === this.layerVersion && layer === this.importLayer();
    const showIncomplete = (text: string) => {
      this.importFeedback.set('');
      this.partialImportFeedback.set({ current, text });
    };
    file.text().then(text => {
      if (!current()) return;
      this.baseApi.forWorkspaceRequest(intent).importLineText(projectId, text, layer, intent.credential)
        .pipe(take(1), defaultIfEmpty(null)).subscribe({
        next: (reply) => {
          if (!current()) return;
          const result = importAcknowledgement(reply);
          if (!result || result.stopped) {
            const text = result?.stopped
              ? `Import stopped at logical CSV record ${result.stoppedAtRow}: write access was denied. `
                + `${result.applied} applied, ${result.skipped} skipped, 1 denied, ${result.unattempted} later records unattempted. `
                + importGuidance
              : importUnavailable;
            showIncomplete(text);
            return;
          }
          this.workspaceAccess.retry();
          this.importFeedback.set(`applied ${result.applied}, skipped ${result.skipped}`);
        },
        error: (error: { status?: number } | null) => {
          if (!current()) return;
          if ([400, 401, 403, 404, 422].includes(error?.status ?? 0))
            this.importFeedback.set('import failed (header, ids or revision conflict)');
          else showIncomplete(importUnavailable);
        },
      });
    }).catch(() => { if (current()) this.importFeedback.set('CSV file could not be read'); });
  }

  protected readonly review = signal<{
    transcribedLines: number;
    reviewedLines: number;
    doubleReviewedLines: number;
    disputedLines: number;
    acceptedLines?: number;
    correctedLines?: number;
    needsAdjudication: number;
    lines: {
      lineId: string; surfaceId: string; text: string; decisions: number;
      reviewers: string[]; outcomes: string[]; latestOutcome: string | null;
      doubleReviewed: boolean; needsAdjudication: boolean;
    }[];
  } | null>(null);
  protected readonly adjudicationPreviewSize = 10;
  protected readonly showAllAdjudication = signal(false);
  protected readonly focusLineId = signal('');
  protected readonly query = signal('');
  protected readonly searchMode = signal<'literal' | 'base'>('literal');
  protected readonly searchScope = signal<WorkspaceSearchScope>('all-revisions');
  protected readonly effectiveSearchScope = computed<WorkspaceSearchScope>(() =>
    this.selectedId() ? this.searchScope() : 'workspace-current-diplomatic');
  protected readonly searchStatus = signal('');
  protected readonly searchHits = signal<PresentedSearchHit[]>([]);

  protected searchAvailable(): boolean {
    return this.selectedId() ? this.workspaceAvailable() : this.collectionsAvailable();
  }

  protected onQuery(event: Event): void {
    if (!this.searchAvailable()) { (event.target as HTMLInputElement).value = this.query(); return; }
    this.clearSearch();
    this.query.set((event.target as HTMLInputElement).value);
  }

  protected onMode(event: Event): void {
    if (!this.searchAvailable()) { (event.target as HTMLInputElement).value = this.searchMode(); return; }
    this.clearSearch();
    this.searchMode.set((event.target as HTMLSelectElement).value as 'literal' | 'base');
  }

  protected onSearchScope(event: Event): void {
    const select = event.target as HTMLSelectElement;
    if (!this.searchAvailable()) { select.value = this.effectiveSearchScope(); return; }
    this.clearSearch();
    this.searchScope.set(select.value as WorkspaceSearchScope);
  }

  protected runSearch(): void {
    if (!this.searchAvailable()) return;
    const query = this.query().trim();
    const intent = this.selectedId() ? this.captureIntent() : this.globalAdmission;
    if (!query || !intent?.current() || this.destroyed) return;
    const mode = this.searchMode();
    const scope = this.effectiveSearchScope();
    if (scope !== 'workspace-current-diplomatic' && !intent.projectId) return;
    const version = ++this.searchVersion;
    const current = () => intent.current() && version === this.searchVersion
      && query === this.query().trim() && mode === this.searchMode() && scope === this.effectiveSearchScope();
    const client = this.baseApi.forWorkspaceRequest({ ...intent, current });
    const request = scope === 'workspace-current-diplomatic'
      ? client.searchWorkspace(query, mode).pipe(map(result => ({ ...result,
        hits: result.hits.map(({ projectId, projectName, hit }) => ({ ...hit, projectId, projectName })),
      })))
      : client.search(intent.projectId!, query, mode, intent.credential, scope);
    request.subscribe({
      next: (result) => {
        if (!current()) return;
        this.searchHits.set(result.hits);
        this.searchStatus.set(`${result.totalHits} hit(s)${result.truncated ? ' (truncated)' : ''}`);
      },
      error: () => {
        if (!current()) return;
        this.searchHits.set([]);
        this.searchStatus.set('search failed');
      },
    });
  }

  protected openHit(hit: { surfaceId: string; lineId: string; projectId?: string }): void {
    const projectId = hit.projectId;
    const selected = this.selectedId();
    if (!projectId || projectId === selected) {
      this.openSurface(hit.surfaceId, hit.lineId);
      return;
    }
    if (!this.collectionsAvailable() || this.navigationIsBlocked()) return;
    const open = () => {
      if (this.navigationIsBlocked()) return;
      if (!this.projects().some(project => project.id === projectId)) {
        this.clearSearch();
        this.searchStatus.set('This collection is no longer available.');
        return;
      }
      this.pendingOpen = { projectId, surfaceId: hit.surfaceId, lineId: hit.lineId };
      this.select(projectId);
      if (this.selectedId() !== projectId) this.pendingOpen = null;
    };
    if (this.projects().some(project => project.id === projectId)) {
      open();
      return;
    }

    // A fresh search can find a collection granted after the displayed list was loaded.
    const intent = selected ? this.workspaceAccess.capture() : this.globalAdmission;
    if (!intent?.current() || (selected && intent.projectId !== selected)) return;
    const version = this.searchVersion;
    this.fetchCollections({ ...intent, current: () => intent.current() && selected === this.selectedId()
      && version === this.searchVersion }, false, open);
  }

  protected adjudicationLines(): {
    lineId: string; surfaceId: string; text: string; reviewers: string[]; outcomes: string[];
  }[] {
    const rows = (this.review()?.lines ?? []).filter(line => line.needsAdjudication);
    return this.showAllAdjudication() ? rows : rows.slice(0, this.adjudicationPreviewSize);
  }

  protected toggleAdjudication(): void {
    if (this.workspaceAvailable()) this.showAllAdjudication.update(value => !value);
  }

  protected openReviewLine(entry: { surfaceId: string; lineId: string }): void {
    this.openHit(entry);
  }

  protected downloadAdjudication(): void {
    if (!this.workspaceAvailable()) return;
    const intent = this.captureIntent();
    const projectId = intent.projectId;
    if (!projectId || this.destroyed) return;
    this.api.adjudicationCsv(projectId, intent.credential).subscribe({
      next: csv => {
        if (!intent.current()) return;
        const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv' }));
        try {
          const anchor = document.createElement('a');
          anchor.href = url;
          anchor.download = `${projectId}-adjudication.csv`;
          anchor.click();
          this.editionStatus.set('adjudication CSV downloaded');
        } finally { URL.revokeObjectURL(url); }
      },
      error: () => { if (intent.current()) this.editionStatus.set('adjudication CSV export failed'); },
    });
  }

  constructor(http: HttpClient) {
    this.baseApi = new ApiClient(http);
    ensureCacheAuthorityRevision();
    this.workspaceAccess = new WorkspaceAccessCoordinator({ api: {
      me: credential => this.baseApi.me(credential),
      loadProjectFresh: (id, credential) => this.baseApi.loadProjectPageList(id, credential),
    },
      readScope: () => ({ credential: apiKey(), localGeneration: cacheCredentialGeneration(), authorityRevision: cacheAuthorityRevision() }),
      onDenied: () => clearCache(),
      onConfirmed: payload => {
        const id = this.selectedId();
        if (!id || !uniqueWorkspaceProject(payload, id)) throw new Error('Ambiguous native identity');
        this.payloads.update(map => ({ ...map, [id]: payload }));
      },
    });
    this.scope = new WorkspaceComponentScope(state => this.onAccessState(state), this.workspaceAccess);
    globalThis.addEventListener('storage', this.storageChanged);
    this.bootstrapCollections();
    let initial = true;
    effect(() => { apiKeyRevision(); if (initial) { initial = false; return; } untracked(() => this.retryAccess()); });
  }

  protected create(): void {
    if (this.destroyed || !this.canEditCollections()) return;
    const intent = this.selectedId() ? this.workspaceAccess.capture() : this.globalAdmission;
    if (!intent || !intent.current()) return;
    this.baseApi.forWorkspaceRequest(intent).createProject('workspace-collection-' + (this.projects().length + 1), intent.credential)
      .subscribe({ next: project => { if (intent.current()) { this.creationError.set(''); this.createdId.set(project.id); this.fetchCollections(intent, false); } },
        error: () => { if (intent.current()) { this.createdId.set(''); this.creationError.set('Collection creation was not confirmed. Check your connection and account access; ask your project owner to check the collection list before trying again.'); } } });
  }

  protected select(id: string): void {
    if (this.destroyed || !this.collectionsAvailable() || this.navigationIsBlocked() || !this.projects().some(project => project.id === id)) return;
    if (this.pendingOpen?.projectId !== id) this.pendingOpen = null;
    this.selectionVersion++; this.clearSearch(); this.resetPageSelection();
    this.importFeedback.set(''); this.partialImportFeedback.set(null); this.editionStatus.set('');
    if (id !== this.selectedId()) { this.openSurfaceId.set(null); this.focusLineId.set(''); }
    this.selectedId.set(id); this.stats.set(null); this.review.set(null); this.showAllAdjudication.set(false); this.syncUrl(id);
    this.workspaceAccess.open(id);
  }

  protected downloadProjectPdf(): void {
    if (!this.workspaceAvailable()) return;
    const intent = this.captureIntent();
    const projectId = intent.projectId;
    if (!projectId || this.destroyed) return;
    this.api.projectSearchablePdf(projectId, intent.credential).subscribe({
      next: blob => {
        if (!intent.current()) return;
        const url = URL.createObjectURL(blob);
        try {
          const anchor = document.createElement('a');
          anchor.href = url;
          anchor.download = `${projectId}.pdf`;
          anchor.click();
          this.editionStatus.set('searchable PDF downloaded');
        } finally { URL.revokeObjectURL(url); }
      },
      error: () => { if (intent.current()) this.editionStatus.set('searchable PDF export failed'); },
    });
  }

  protected downloadEdition(): void {
    if (!this.workspaceAvailable()) return;
    const intent = this.captureIntent();
    const projectId = intent.projectId;
    if (!projectId || this.destroyed) return;
    this.api.projectEditionHtml(projectId, intent.credential).subscribe({
      next: html => {
        if (!intent.current()) return;
        const url = URL.createObjectURL(new Blob([html], { type: 'text/html' }));
        try {
          const anchor = document.createElement('a');
          anchor.href = url;
          anchor.download = `${projectId}-edition.html`;
          anchor.click();
          this.editionStatus.set('edition HTML downloaded');
        } finally { URL.revokeObjectURL(url); }
      },
      error: () => { if (intent.current()) this.editionStatus.set('edition HTML export failed'); },
    });
  }

  protected openSurface(surfaceId: string, lineId = ''): void {
    if (this.destroyed || !this.workspaceAvailable()) return;
    if (this.navigationIsBlocked() && (surfaceId !== this.openSurfaceId() || !!lineId && lineId !== this.activeSurface()?.currentLineId())) return;
    const project = this.payloads()[this.selectedId()!];
    const surface = project?.objects.flatMap(object => object.surfaces).find(surface => surface.id === surfaceId);
    if (!surface || lineId && !surface.lines.some(line => line.id === lineId)) return;
    this.openSurfaceId.set(surfaceId);
    this.focusLineId.set(lineId);
    if (this.selectedId()) this.syncUrl(this.selectedId()!, surfaceId, lineId);
  }

  /** Restore `?project=&surface=&line=` without adding a history entry. */
  private restoreDeepLink(rows: ProjectRow[]): void {
    if (typeof window === 'undefined') return;
    const params = new URLSearchParams(window.location.search);
    const project = params.get('project');
    if (!project || !rows.some(p => p.id === project)) return;
    const surface = params.get('surface');
    this.pendingOpen = surface ? { projectId: project, surfaceId: surface, lineId: params.get('line') ?? '' } : null;
    this.select(project);
  }

  private syncUrl(projectId: string, surfaceId?: string, lineId?: string): void {
    if (typeof window === 'undefined') return;
    const params = new URLSearchParams();
    params.set('project', projectId);
    if (surfaceId) params.set('surface', surfaceId);
    if (lineId) params.set('line', lineId);
    window.history.replaceState(null, '', `${window.location.pathname}?${params.toString()}`);
  }

  protected surfaceIds(): string[] {
    const project = this.selectedId() ? this.payloads()[this.selectedId()!] : undefined;
    return project?.objects.flatMap(object => object.surfaces.map(surface => surface.id)) ?? [];
  }

  protected hasSurfaceNeighbour(delta: number): boolean {
    const ids = this.surfaceIds();
    const index = ids.indexOf(this.openSurfaceId() ?? '');
    const target = index + delta;
    return index >= 0 && target >= 0 && target < ids.length;
  }

  protected navigateSurface(delta: number): void {
    const ids = this.surfaceIds();
    const index = ids.indexOf(this.openSurfaceId() ?? '');
    const target = index + delta;
    if (index >= 0 && target >= 0 && target < ids.length) this.openSurface(ids[target]);
  }

  protected payload(id: string): ProjectPageList | undefined {
    return this.payloads()[id];
  }
}
