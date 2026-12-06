/**
 * Surface view: diplomatic text + mandatory loss report (interchange-and-api.md §1.3)
 * with grapheme-aware line rows. Clicking a line shows its scalar span; the display is
 * Unicode-scalar-aware so combining sequences never break (todo Phase 2 gate).
 */
import { Component, computed, effect, signal, OnInit, OnDestroy, OnChanges, SimpleChanges, input, output, viewChild, inject, untracked } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { authorId } from './identity';
import { ApiKeyStorageKey, apiKey, apiKeyRevision, cacheCredentialGeneration } from './auth';
import { cacheAuthorityRevision, ensureCacheAuthorityRevision } from './offline-cache-storage';
import { EMPTY, Subscription, finalize, forkJoin, map, of, switchMap } from 'rxjs';
import { WorkspaceComponentScope, WorkspaceAccessGate, uniqueWorkspaceProject } from './workspace-component-scope';
import { WORKSPACE_ACCESS } from './workspace-access-types';
import type { WorkspaceAccess, WorkspaceAccessState } from './workspace-access-types';
import { ApiClient, CaptureDisplayDescriptor, DiplomaticExport, LayoutDetectionOptions, ProjectPayload, RecognitionModelInfo } from './api-client';
import { LineEditor } from './line-editor';
import { ProposalSavedEvent } from './proposal-panel';
import { DualPane } from './dual-pane';
import { CommittedGeometry, GeometryEditor } from './geometry-editor';
import { SessionPanel } from './session-panel';
import { FragmentPanel } from './fragment-panel';

@Component({
  selector: 'app-surface-view',
  providers: [{ provide: WORKSPACE_ACCESS, useFactory: () => inject(SurfaceView).descendantAccess }],
  standalone: true,
  template: `
    @if (!workspaceAvailable()) { <p role="status">Surface access is paused. Your mounted text and geometry work is retained.</p> }
    @if (exportData(); as data) {
      <section data-workspace-protected [hidden]="!workspaceAvailable()" [attr.inert]="!workspaceAvailable() ? '' : null">
        <h2>Diplomatic text</h2>
        @if (lines().length > 0) {
          <p>Next: select a line below, or click its box on the image. Compare the visible letters with the image before editing. <strong>L1</strong> records visible text; <strong>L2</strong> keeps editorial readings and expansions separate.</p>
        }
        @if (captures().length > 1) {
          <label>View
            <select (change)="onCapture($event)" [disabled]="captureSwitchBlocked()">
              @for (capture of captures(); track capture.id; let index = $index) {
                <option [value]="index" [selected]="index === captureIndex()">view {{ index + 1 }}</option>
              }
            </select>
          </label>
        }
        @if (lines().length === 0) {
          <p class="next-step" role="status">This page has no text lines yet. Ask your project owner to import line layout, or use <strong>Edit geometry / reading order</strong> to add lines if you have editing access. Recognition is optional and requires a model.</p>
        }
        <ol class="lines">
          @for (line of lines(); track $index) {
            <li>
              <span class="greek"
                    [attr.dir]="lineDirection($index) === 'rtl' ? 'rtl' : null"
                    [class.vertical]="isVerticalLine($index)"
                    [attr.title]="lineScript($index) ? 'script: ' + lineScript($index) : null"
                    (click)="select($index)" (keydown.enter)="select($index); $event.preventDefault()" (keydown.space)="select($index); $event.preventDefault()" role="button" tabindex="0">{{ line }}</span>
            </li>
          }
        </ol>
        <p>Selected scalar span: {{ selectedStart() }}–{{ selectedEnd() }} (of {{ totalScalars() }})</p>

        @if (editingLineId() && editorMounted()) {
          <p class="tools">
            <button type="button" (click)="navigateLine(-1)" [disabled]="!hasNeighbour(-1)">← Previous line</button>
            <span class="hint">editing as {{ editorName }}</span>
            <button type="button" (click)="navigateLine(1)" [disabled]="!hasNeighbour(1)">Next line →</button>
          </p>
          <p>Edit <strong>Diplomatic (L1)</strong>, then click <strong>Save revision</strong> and wait for the unsaved indicator to clear. Save before adding annotations or moving to another line. Review decisions require a reviewer account.</p>
          <app-line-editor [lineId]="editingLineId()!" [surfaceId]="surfaceId()" [authorId]="editorName" [imageUrl]="imageLink()" [previewLink]="selectedLineImageLink()" (readingSaved)="onReadingSaved($event)" (navigationBlocked)="lineNavigationBlocked.set($event)" />
          <app-dual-pane [lineId]="editingLineId()!" [imageLink]="selectedLineImageLink()" [refreshToken]="readingRefreshToken()" />
        }

        <p>
          <button type="button" (click)="toggleGeometry()">
            {{ showGeometry() ? 'View only' : 'Edit geometry / reading order' }}
          </button>
          @if (captureDisplay()) {
            <button type="button" (click)="reviewFusedLines()" [disabled]="fusedReviewBusy() || geometryHasNavigationWork()">Review possible fused lines</button>
          }
          @if (workspaceCanEdit() && captureDisplay() && captureIndex() === 0 && lineIdsByIndex().length === 0 && !columnGutterDraft()) {
            <button type="button" (click)="beginColumnGutter()" [disabled]="layoutDetectionBusy() || hasNavigationWork()">Set column gutter</button>
          }
        </p>
        @if (columnGutterDraft(); as gutter) {
          <p class="tools">
            <label>Columns
              <select #columnCount [value]="gutter.positions.length + 1" [disabled]="layoutDetectionBusy()"
                      (change)="setColumnCount(columnCount.value)">
                <option value="2">2</option>
                <option value="3">3</option>
                <option value="4">4</option>
              </select>
            </label>
            @for (position of gutter.positions; track $index) {
              <label>{{ gutter.positions.length === 1 ? 'Gutter x' : 'Gutter ' + ($index + 1) + ' x' }} in source pixels
                <input #gutterField type="number" [min]="gutter.minimum" [max]="gutter.display.sourceWidth - gutter.minimum" step="1"
                       [value]="position ?? ''" [disabled]="layoutDetectionBusy()" (focus)="selectColumnGutter($index)"
                       (input)="updateColumnGutter(gutterField.valueAsNumber, $index)" />
              </label>
            }
            <button type="button" (click)="detectLayout('supplied-gutter')"
                    [disabled]="layoutDetectionBusy() || hasNavigationWork() || validatedColumnGutters() === null">{{
                gutter.positions.length === 1 ? 'Detect using gutter' : 'Detect using gutters' }}</button>
            @if (gutter.positions.length >= 2 && gutter.positions.every(isUnplacedGutter)) {
              <button type="button" (click)="suggestColumnGutters()" [disabled]="suggestingColumnGutters() || layoutDetectionBusy() || hasNavigationWork()">
                {{ suggestingColumnGutters() ? 'Looking for gutters…' : 'Suggest gutters' }}
              </button>
            }
            <button type="button" (click)="cancelColumnGutter()" [disabled]="layoutDetectionBusy()">Cancel gutter</button>
            @if (gutter.positions.length === 1) {
              <span class="hint">Click the gap between the columns to position the guide.</span>
            } @else {
              @if (columnSuggestionStatus()) {
                <span class="hint" role="status">{{ columnSuggestionStatus() }}</span>
              } @else {
                <span class="hint">Click the image to place gutter {{ gutter.active + 1 }}. Place gutters from left to right.</span>
              }
            }
          </p>
        }
        @if (!geometryHasNavigationWork()) {
          @if (fusedReviewStatus()) { <p role="status">{{ fusedReviewStatus() }}</p> }
          @if (fusedReview().length > 0) {
            <ul class="queue" aria-label="Possible fused lines">
              @for (item of fusedReview(); track item.lineId) {
                <li><button type="button" class="link" (click)="selectFusedReviewLine(item.lineId)">Line {{ item.position }}</button></li>
              }
            </ul>
          }
        }
        @if (captures().length > 0) {
          <p role="status">{{ captureStatus() }}</p>
          <button type="button" (click)="retryPreview()">Retry image</button>
        }
        @if (captures().length > 0 || geometryHasNavigationWork()) {
          <app-geometry-editor
            [projectId]="projectId()"
            [surfaceId]="surfaceId()"
            [imageUrl]="imageLink()"
            [readOnly]="!showGeometry() || !captureDisplay()" [structureBlocked]="lineHasNavigationWork() || layoutDetectionBusy()"
            [display]="captureDisplay()"
            [pickingColumnGutter]="columnGutterDraft() !== null" [columnGutters]="visibleColumnGutters()"
            (columnGutterPicked)="placeColumnGutter($event)"
            (captureSwitchBlocked)="captureSwitchBlocked.set($event)"
            (imageFailed)="onPreviewImageFailed()"
            (committedGeometry)="onCommittedGeometry($event)"
            (lineSelected)="selectLineId($event)" />
        }

        @if (presence().length > 0) {
          <p class="hint">Editing now: {{ presence().join(', ') }}</p>
        }
        @if (sessionNode()) {
          <p class="hint">Editing session on {{ sessionNode() }}</p>
        }
        <app-session-panel [surfaceId]="surfaceId()" />

        <p class="hint">
          QA profile {{ qaProfile() }}: {{ qaFlagged() }} flagged line(s)
          @for (issue of qaIssues().slice(0, 3); track $index) {
            · {{ issue.lineId }} [{{ issue.scalarOffset }}] {{ issue.category }}
          }
        </p>

        <p class="tools">
          @if (models().length > 0) {
            <label>Model
              <select (change)="onModel($event)">
                @for (model of models(); track model.name) {
                  <option [value]="model.name" [selected]="model.name === selectedModel()">{{ model.attribution || model.name }}</option>
                }
              </select>
            </label>
            <button type="button" (click)="recognize()" [disabled]="recognizeBusy()">Recognize surface (L0)</button>
            <span class="hint">{{ recognizeStatus() }}</span>
          } @else {
            <span class="hint">No recognition model is configured. You can still edit existing lines, annotate, search and export.</span>
          }
        </p>

        @if (reviewQueue().length > 0) {
          <p class="hint">Review queue (lowest confidence first):</p>
          <ul class="queue">
            @for (entry of reviewQueue().slice(0, 10); track entry.lineId) {
              <li>
                <button type="button" class="link" (click)="selectLineId(entry.lineId)">{{ entry.lineId }}</button>
                @if (entry.emptyOutput) { <span class="hint">empty output</span> }
                @else if (entry.meanConfidence !== null) { <span class="hint">conf {{ entry.meanConfidence | number:'1.2-2' }}</span> }
                @else { <span class="hint">no confidence</span> }
              </li>
            }
          </ul>
        }

        <p>After saving, download an export below. Your browser may ask where to save the file; check its downloads list if no file opens. Read its <strong>Loss report</strong>: text and XML formats may omit information. Keep a <strong>bundle</strong> when you need the native project and its history.</p>
        <p class="tools">
          <button type="button" (click)="downloadTei()">Download TEI/EpiDoc</button>
          <button type="button" (click)="downloadSearchablePdf()">Download searchable PDF</button>
          <button type="button" (click)="downloadWordBoundaries()">Download word boundaries</button>
          <button type="button" (click)="downloadEditionHtml()">Download edition HTML</button>
          <button type="button" (click)="downloadTraining()">Download training JSON</button>
          <button type="button" (click)="detectLayout()" [disabled]="layoutDetectionBusy() || geometryHasNavigationWork()">Detect layout</button>
          @if (workspaceCanEdit() && captureDisplay() && captureIndex() === 0 && lineIdsByIndex().length === 0) {
            <button type="button" (click)="detectLayout('recovery')" [disabled]="layoutDetectionBusy() || hasNavigationWork()">Detect layout with line recovery</button>
            <button type="button" (click)="detectLayout('columns')" [disabled]="layoutDetectionBusy() || hasNavigationWork()">Detect two columns</button>
            <button type="button" (click)="detectLayout('automatic-columns')" [disabled]="layoutDetectionBusy() || hasNavigationWork()">Search for two or four columns</button>
          }
          <button type="button" (click)="downloadBundle()">Download bundle (.zip)</button>
          <span class="hint" role="status">{{ layoutDetectionBusy() ? 'Detecting layout…' : exportStatus() }}</span>
        </p>

        <app-fragment-panel [surfaceId]="surfaceId()" />

        <h3>Loss report <code>{{ data.lossReport.format }}</code></h3>
        @if (data.lossReport.entries.length === 0) {
          <p>Lossless: nothing was dropped.</p>
        } @else {
          <ul>
            @for (entry of data.lossReport.entries; track entry.category) {
              <li><b>{{ entry.category }}</b> ×{{ entry.count }} — {{ entry.description }}</li>
            }
          </ul>
        }
      </section>
    } @else {
      <p>Loading surface…</p>
    }
  `,
  styles: [`
    .greek { font-size: 1.3rem; cursor: pointer; }
    .greek.vertical {
      display: inline-block;
      writing-mode: vertical-rl;
      text-orientation: upright;
      max-height: 12rem;
      line-height: 1.2;
    }
    .lines { line-height: 2; }
  `],
  imports: [LineEditor, DualPane, GeometryEditor, DecimalPipe, SessionPanel, FragmentPanel],
})
export class SurfaceView implements OnDestroy, OnChanges {
  private exportScopeVersion = 0;

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['projectId'] || changes['surfaceId']) {
      this.exportScopeVersion++;
      this.clearFusedReview();
      this.reviewLineSelection.set(null);
      if (this.initialized && this.hasNavigationWork()) this.identityQuarantined.set(true);
      this.identityReady.set(false); this.descendantAccess.refresh();
      if (this.initialized && this.scope.active() && !this.identityQuarantined()) this.loadSurface();
    }
  }
  projectId = input.required<string>();
  surfaceId = input.required<string>();
  focusLineId = input<string>('');
  navigationBlocked = output<boolean>();
  private readonly geometryEditor = viewChild(GeometryEditor);
  private readonly lineEditor = viewChild(LineEditor);
  protected readonly lineNavigationBlocked = signal(false);
  protected readonly identityReady = signal(false);
  protected readonly identityQuarantined = signal(false);
  protected readonly editorMounted = signal(false);
  private validatedProject = '';
  private validatedSurface = '';
  protected lineHasNavigationWork(): boolean { return this.lineNavigationBlocked() || this.lineEditor()?.hasNavigationWork() === true; }
  currentLineId(): string | null { return this.editingLineId(); }
  protected geometryHasNavigationWork(): boolean {
    return this.captureSwitchBlocked() || this.geometryEditor()?.hasNavigationWork() === true;
  }
  hasNavigationWork(): boolean { return this.geometryHasNavigationWork() || this.lineHasNavigationWork(); }
  protected workspaceAvailable(): boolean {
    const allowed = this.scope.active() && this.identityReady() && !this.identityQuarantined()
      && this.validatedProject === this.projectId() && this.validatedSurface === this.surfaceId();
    if (!allowed) this.scope.concealNow();
    return allowed;
  }
  protected workspaceCanEdit(): boolean { return this.workspaceAvailable() && this.scope.mayEdit(); }
  protected selectLineId(id: string): void {
    if (!this.workspaceAvailable() || id === this.editingLineId() || this.hasNavigationWork() || !this.lineIdsByIndex().includes(id)) return;
    this.reviewLineSelection.set(null);
    this.editingLineId.set(id);
  }

  protected readonly exportData = signal<DiplomaticExport | null>(null);
  protected readonly selectedStart = signal(0);
  protected readonly selectedEnd = signal(0);
  protected readonly totalScalars = signal(0);
  protected readonly editingLineId = signal<string | null>(null);
  protected readonly readingRefreshToken = signal(0);
  protected readonly imageLink = signal('');
  protected readonly captureDisplay = signal<CaptureDisplayDescriptor | null>(null);
  private readonly selectedColumnGutter = signal<{
    display: CaptureDisplayDescriptor; positions: (number | null)[]; active: number; minimum: number;
  } | null>(null);
  protected readonly columnGutterDraft = computed(() => {
    const draft = this.selectedColumnGutter();
    return draft && draft.display === this.captureDisplay() && this.captureIndex() === 0 && this.lineIdsByIndex().length === 0
      ? draft : null;
  });
  protected readonly isUnplacedGutter = (position: number | null) => position === null;
  protected readonly suggestingColumnGutters = signal(false);
  protected readonly columnSuggestionStatus = signal('');
  protected readonly visibleColumnGutters = computed(() => {
    const draft = this.columnGutterDraft();
    return draft?.positions.filter((x): x is number => x !== null &&
      x >= draft.minimum && x <= draft.display.sourceWidth - draft.minimum) ?? [];
  });
  protected readonly validatedColumnGutters = computed(() => {
    const draft = this.columnGutterDraft();
    const positions = this.visibleColumnGutters();
    if (!draft || positions.length !== draft.positions.length) return null;
    return positions.every((x, index) => index === 0 || x - positions[index - 1] >= draft.minimum)
      ? positions : null;
  });
  protected readonly captureStatus = signal('');
  protected readonly captureSwitchBlocked = signal(false);
  private readonly previewRetry = signal(0);
  private readonly storageEpoch = signal(0);
  private readonly lineFrames = signal(new Map<string, string>());
  private readonly reviewLineSelection = signal<{ id: string; frame: string } | null>(null);
  protected readonly selectedLineImageLink = computed(() => {
    const descriptor = this.captureDisplay();
    const id = this.editingLineId();
    const reviewed = this.reviewLineSelection();
    const frame = reviewed && reviewed.id === id ? reviewed.frame : this.lineFrames().get(id ?? '');
    return descriptor && frame === descriptor.sourceFrameRef ? this.imageLink() : '';
  });
  private previewRequest: Subscription | null = null;
  private previewGeneration = 0;
  private objectUrl: string | null = null;
  private destroyed = false;
  private readonly storageChanged = (event: StorageEvent) => {
    if (event.key === null || event.key === ApiKeyStorageKey) this.storageEpoch.update(epoch => epoch + 1);
  };
  protected readonly captures = signal<{ id: string; imageLocation?: string }[]>([]);
  protected readonly captureIndex = signal(0);
  protected readonly showGeometry = signal(false);
  protected readonly exportStatus = signal('');
  protected readonly layoutDetectionBusy = signal(false);
  protected readonly qaProfile = signal('');
  protected readonly qaFlagged = signal(0);
  protected readonly qaIssues = signal<{ lineId: string; scalarOffset: number; category: string; scalar: string }[]>([]);
  protected readonly models = signal<RecognitionModelInfo[]>([]);
  protected readonly selectedModel = signal('');
  protected readonly recognizeStatus = signal('');
  protected readonly recognizeBusy = signal(false);
  private recognitionAttempt = 0;
  protected readonly reviewQueue = signal<{ lineId: string; meanConfidence: number | null; emptyOutput: boolean }[]>([]);
  protected readonly fusedReview = signal<{ lineId: string; position: number }[]>([]);
  protected readonly fusedReviewStatus = signal('');
  protected readonly fusedReviewBusy = signal(false);
  private fusedReviewAttempt = 0;
  private fusedReviewRequest: Subscription | null = null;
  protected readonly editorName = authorId();
  protected readonly presence = signal<string[]>([]);
  protected readonly sessionNode = signal('');
  private sessionId: string | null = null;
  private presenceEditor = this.editorName;
  private presenceTimer: ReturnType<typeof setInterval> | null = null;

  protected hasNeighbour(delta: number): boolean {
    const ids = this.lineIdsByIndex();
    const index = ids.indexOf(this.editingLineId() ?? '');
    const target = index + delta;
    return index >= 0 && target >= 0 && target < ids.length;
  }

  protected navigateLine(delta: number): void {
    if (!this.workspaceAvailable() || this.hasNavigationWork()) return;
    const ids = this.lineIdsByIndex();
    const index = ids.indexOf(this.editingLineId() ?? '');
    const target = index + delta;
    if (index >= 0 && target >= 0 && target < ids.length) this.selectLineId(ids[target]);
  }

  protected onReadingSaved(saved: ProposalSavedEvent): void {
    if (!this.workspaceAvailable()) return;
    if (saved.lineId === this.editingLineId()) this.readingRefreshToken.update(token => token + 1);
  }

  protected onModel(event: Event): void {
    if (!this.workspaceAvailable()) { (event.target as HTMLSelectElement).value = this.selectedModel(); return; }
    this.selectedModel.set((event.target as HTMLSelectElement).value);
  }

  protected recognize(): void {
    const intent = this.captureExportIntent();
    if (!intent || !this.workspaceCanEdit() || this.recognizeBusy()) return;
    const model = this.selectedModel();
    if (!model) return;
    const attempt = ++this.recognitionAttempt;
    const current = () => attempt === this.recognitionAttempt && intent.current();
    this.recognizeBusy.set(true);
    this.recognizeStatus.set('recognizing…');
    this.scope.request(this.baseApi, intent.projectId, current).recognizeSurface(intent.surfaceId, model).pipe(
      finalize(() => { if (attempt === this.recognitionAttempt) this.recognizeBusy.set(false); }),
    ).subscribe({
      next: (result) => {
        if (!current()) return;
        this.reviewQueue.set(result.reviewQueue ?? []);
        this.recognizeStatus.set(`${result.lines} line(s) recognized${result.skipped ? `, ${result.skipped} skipped` : ''} (L0)`);
      },
      error: (err: { error?: { message?: string } }) => {
        if (!current()) return;
        this.recognizeStatus.set(err.error?.message || 'recognition failed (model or surface)');
      },
    });
  }
  protected readonly lineIdsByIndex = signal<string[]>([]);
  protected readonly lineOrientations = signal<{ direction?: string | null; script?: string | null }[]>([]);

  protected lineDirection(index: number): string | null {
    return this.lineOrientations()[index]?.direction ?? null;
  }

  protected lineScript(index: number): string | null {
    return this.lineOrientations()[index]?.script ?? null;
  }

  protected isVerticalLine(index: number): boolean {
    return this.lineDirection(index)?.startsWith('vertical') ?? false;
  }

  protected onCapture(event: Event): void {
    if (!this.workspaceAvailable()) { (event.target as HTMLSelectElement).value = String(this.captureIndex()); return; }
    const index = Number((event.target as HTMLSelectElement).value);
    if (this.hasNavigationWork()) { (event.target as HTMLSelectElement).value = String(this.captureIndex()); return; }
    if (Number.isInteger(index) && index >= 0 && index < this.captures().length && index !== this.captureIndex()) {
      this.clearFusedReview();
      this.captureIndex.set(index);
    }
  }

  private clearFusedReview(): void {
    this.fusedReviewAttempt++;
    this.fusedReviewRequest?.unsubscribe();
    this.fusedReviewRequest = null;
    this.fusedReviewBusy.set(false);
    this.fusedReviewStatus.set('');
    this.fusedReview.set([]);
  }

  protected onCommittedGeometry(event: CommittedGeometry): void {
    if (!this.workspaceAvailable() || event.projectId !== this.projectId() || event.surfaceId !== this.surfaceId()
      || event.sourceFrameRef !== this.captureDisplay()?.sourceFrameRef) return;
    this.clearFusedReview();
  }

  protected selectFusedReviewLine(id: string): void {
    const frame = this.captureDisplay()?.sourceFrameRef;
    if (!this.workspaceAvailable() || !frame || this.hasNavigationWork()
      || !this.fusedReview().some(line => line.lineId === id)) return;
    this.reviewLineSelection.set({ id, frame });
    this.editingLineId.set(id);
  }

  protected reviewFusedLines(): void {
    const intent = this.captureExportIntent();
    const frame = this.captureDisplay()?.sourceFrameRef;
    if (!intent || !frame || this.fusedReviewBusy() || this.geometryHasNavigationWork()) return;
    this.clearFusedReview();
    const attempt = this.fusedReviewAttempt;
    const current = () => attempt === this.fusedReviewAttempt && intent.current()
      && frame === this.captureDisplay()?.sourceFrameRef;
    this.fusedReviewBusy.set(true);
    this.fusedReviewRequest = this.api.reviewFusedLines(intent.projectId, intent.surfaceId, frame, intent.credential).pipe(
      switchMap(lines => current() ? this.api.loadProjectFresh(intent.projectId, intent.credential)
        .pipe(map(project => ({ lines, project }))) : EMPTY),
      finalize(() => { if (attempt === this.fusedReviewAttempt) this.fusedReviewBusy.set(false); }),
    ).subscribe({
      next: ({ lines, project }) => {
        if (!current()) return;
        // Diplomatic rows retain the line order from their own export. Validate review rows independently.
        const surface = uniqueWorkspaceProject(project, intent.projectId) ? project.objects
          .flatMap(object => object.surfaces).find(item => item.id === intent.surfaceId) : undefined;
        if (!surface || lines.some(line => {
          const candidate = surface.lines[line.position - 1];
          return candidate?.id !== line.lineId || candidate?.frameRef !== frame;
        })) {
          this.fusedReviewStatus.set('The line layout changed during review. Run the review again.');
          return;
        }
        this.fusedReview.set(lines);
        this.fusedReviewStatus.set(lines.length === 0 ? 'No possible fused lines flagged.' : `${lines.length} possible fused line(s).`);
      },
      error: error => {
        if (!current()) return;
        this.fusedReviewStatus.set(error.error?.message || 'Could not review fused lines for the active capture.');
      },
    });
  }

  protected toggleGeometry(): void {
    if (!this.workspaceAvailable()) return;
    this.showGeometry.update(v => !v);
  }

  /** Capture scope and credential before starting a request. Writes still require edit authority. */
  private captureExportIntent() {
    if (this.destroyed || !this.workspaceAvailable()) return null;
    const authority = ensureCacheAuthorityRevision();
    const projectId = this.projectId();
    const surfaceId = this.surfaceId();
    const scope = this.exportScopeVersion;
    const credential = apiKey();
    const generation = cacheCredentialGeneration();
    return { projectId, surfaceId, credential, current: () => !this.destroyed
      && scope === this.exportScopeVersion && projectId === this.projectId() && surfaceId === this.surfaceId()
      && credential === apiKey() && generation === cacheCredentialGeneration()
      && authority === cacheAuthorityRevision() && this.workspaceAvailable() };
  }

  protected downloadTei(): void {
    const intent = this.captureExportIntent(); if (!intent) return;
    this.api.tei(intent.projectId, intent.surfaceId, intent.credential).subscribe({
      next: xml => {
        if (!intent.current()) return;
        this.download(`${intent.surfaceId}.tei.xml`, xml, 'application/xml');
        this.exportStatus.set('TEI export ready. Check your browser’s downloads.');
      },
      error: () => { if (intent.current()) this.exportStatus.set('TEI export failed'); },
    });
  }

  protected downloadEditionHtml(): void {
    const intent = this.captureExportIntent(); if (!intent) return;
    this.api.editionHtml(intent.projectId, intent.surfaceId, intent.credential).subscribe({
      next: html => {
        if (!intent.current()) return;
        this.download(`${intent.surfaceId}-edition.html`, html, 'text/html');
        this.exportStatus.set('Edition HTML ready. Check your browser’s downloads.');
      },
      error: () => { if (intent.current()) this.exportStatus.set('edition HTML export failed'); },
    });
  }

  protected downloadWordBoundaries(): void {
    const intent = this.captureExportIntent(); if (!intent) return;
    this.api.wordBoundaryCsv(intent.projectId, intent.credential).subscribe({
      next: csv => {
        if (!intent.current()) return;
        this.download(`${intent.surfaceId}-word-boundaries.csv`, csv, 'text/csv');
        this.exportStatus.set('Word boundaries ready. Check your browser’s downloads.');
      },
      error: () => { if (intent.current()) this.exportStatus.set('word-boundary export failed'); },
    });
  }

  protected downloadSearchablePdf(): void {
    const intent = this.captureExportIntent(); if (!intent) return;
    this.api.searchablePdf(intent.projectId, intent.surfaceId, intent.credential).subscribe({
      next: blob => {
        if (!intent.current()) return;
        this.downloadBlob(`${intent.surfaceId}.pdf`, blob);
        this.exportStatus.set('Searchable PDF ready. Check your browser’s downloads.');
      },
      error: () => { if (intent.current()) this.exportStatus.set('searchable PDF export failed'); },
    });
  }

  protected downloadTraining(): void {
    const intent = this.captureExportIntent(); if (!intent) return;
    this.api.trainingExport(intent.projectId, intent.credential).subscribe({
      next: document => {
        if (!intent.current()) return;
        this.download(`${intent.projectId}-training.json`, JSON.stringify(document, null, 2), 'application/json');
        this.exportStatus.set('Training export ready. Check your browser’s downloads.');
      },
      error: () => { if (intent.current()) this.exportStatus.set('training export failed'); },
    });
  }

  protected downloadBundle(): void {
    const intent = this.captureExportIntent(); if (!intent) return;
    this.api.projectBundle(intent.projectId, intent.credential).subscribe({
      next: blob => {
        if (!intent.current()) return;
        this.downloadBlob(`${intent.projectId}.zip`, blob);
        this.exportStatus.set('Bundle ready. Check your browser’s downloads.');
      },
      error: () => { if (intent.current()) this.exportStatus.set('bundle export failed'); },
    });
  }

  protected beginColumnGutter(): void {
    const display = this.captureDisplay();
    if (!display || display.sourceWidth < 2 || this.captureIndex() !== 0 || this.lineIdsByIndex().length > 0
        || !this.workspaceCanEdit() || this.layoutDetectionBusy() || this.hasNavigationWork()) return;
    this.selectedColumnGutter.set({ display, positions: [Math.floor(display.sourceWidth / 2)], active: 0,
      minimum: Math.ceil(display.sourceWidth * .05) });
    this.columnSuggestionStatus.set('');
  }

  protected setColumnCount(value: string): void {
    const draft = this.columnGutterDraft();
    if (!draft || this.layoutDetectionBusy() || !['2', '3', '4'].includes(value)) return;
    this.selectedColumnGutter.set({ ...draft, positions: value === '2' ? [Math.floor(draft.display.sourceWidth / 2)]
      : Array<number | null>(Number(value) - 1).fill(null), active: 0 });
    this.columnSuggestionStatus.set('');
  }

  protected selectColumnGutter(index: number): void {
    const draft = this.columnGutterDraft();
    if (draft && !this.layoutDetectionBusy()) this.selectedColumnGutter.set({ ...draft, active: index });
  }

  protected updateColumnGutter(x: number, index: number): void {
    const draft = this.columnGutterDraft();
    if (!draft || !this.workspaceCanEdit() || this.layoutDetectionBusy()) return;
    this.selectedColumnGutter.set({ ...draft, positions: draft.positions.map((position, i) =>
      i === index ? (Number.isSafeInteger(x) ? x : null) : position) });
    this.columnSuggestionStatus.set('');
  }

  protected placeColumnGutter(x: number): void {
    const draft = this.columnGutterDraft();
    if (!draft || !this.workspaceCanEdit() || this.layoutDetectionBusy()) return;
    this.updateColumnGutter(x, draft.active);
    if (Number.isSafeInteger(x) && x >= draft.minimum && x <= draft.display.sourceWidth - draft.minimum)
      this.selectColumnGutter((draft.active + 1) % draft.positions.length);
  }

  protected cancelColumnGutter(): void { this.selectedColumnGutter.set(null); }

  protected async suggestColumnGutters(): Promise<void> {
    const draft = this.columnGutterDraft();
    const intent = this.captureExportIntent();
    if (!draft || !intent || !this.workspaceCanEdit() || this.hasNavigationWork() || this.suggestingColumnGutters()
        || this.layoutDetectionBusy() || draft.positions.length < 2 || !draft.positions.every(this.isUnplacedGutter)) return;

    const current = () => intent.current() && this.workspaceCanEdit() && !this.hasNavigationWork()
      && !this.layoutDetectionBusy() && draft === this.columnGutterDraft();
    const unavailable = 'Could not find clear gutters. Place the guides manually.';
    this.suggestingColumnGutters.set(true);
    try {
      const { gutterAnalysisWidth, suggestColumnGutterPositions } = await import('./column-gutter-suggestion');
      if (!current()) return;
      const image = this.geometryEditor()?.gutterAnalysisImage(gutterAnalysisWidth);
      const columns = draft.positions.length === 2 ? 3 : 4;
      const positions = image ? suggestColumnGutterPositions(image, draft.display.sourceWidth, columns) : null;
      if (positions === null) {
        this.columnSuggestionStatus.set(unavailable);
        return;
      }
      this.selectedColumnGutter.set({ ...draft, positions });
      this.columnSuggestionStatus.set('Review the suggested positions before detecting lines.');
    } catch {
      if (current()) this.columnSuggestionStatus.set(unavailable);
    } finally {
      this.suggestingColumnGutters.set(false);
    }
  }

  protected detectLayout(mode?: 'recovery' | 'columns' | 'automatic-columns' | 'supplied-gutter'): void {
    const intent = this.captureExportIntent();
    const frame = this.captureDisplay()?.sourceFrameRef;
    if (!intent || !this.workspaceCanEdit() || this.layoutDetectionBusy() || this.hasNavigationWork()) return;
    if (mode && (!frame || this.captureIndex() !== 0 || this.lineIdsByIndex().length > 0)) return;
    let options: LayoutDetectionOptions | undefined = !mode && frame && this.captureIndex() === 0 ? { frameRef: frame } : undefined;
    if (mode && frame) {
      if (mode === 'supplied-gutter') {
        const positions = this.validatedColumnGutters();
        if (positions === null) return;
        options = { mode: 'columns', frameRef: frame,
          ...(positions.length === 1 ? { columnGutterX: positions[0] } : { columnGutters: positions }) };
      } else {
        options = { mode, frameRef: frame };
      }
    }
    const current = () => intent.current() && (!options || frame === this.captureDisplay()?.sourceFrameRef);
    this.layoutDetectionBusy.set(true);
    this.exportStatus.set('');
    this.scope.request(this.baseApi, intent.projectId, current).detectLayout(intent.surfaceId, options, intent.credential).pipe(
      switchMap(result => current() ? forkJoin({
        data: this.api.diplomaticExport(intent.projectId, intent.surfaceId, intent.credential),
        project: this.api.loadProjectFresh(intent.projectId, intent.credential),
      }).pipe(map(refreshed => ({ result, ...refreshed }))) : EMPTY),
      finalize(() => this.layoutDetectionBusy.set(false)),
    ).subscribe({
      next: ({ result, data, project }) => {
        if (!current()) return;
        const surface = uniqueWorkspaceProject(project, intent.projectId) ? project.objects
          .flatMap(object => object.surfaces).find(item => item.id === intent.surfaceId) : undefined;
        if (!surface) {
          this.exportStatus.set('Reload the page to verify the saved layout.');
          return;
        }
        this.setLayoutLines(surface);
        this.exportData.set(data);
        this.totalScalars.set(scalarCount(data.text));
        this.geometryEditor()?.refreshAfterLayout();
        this.clearFusedReview();
        const review = result.linesForReview ?? [];
        this.fusedReview.set(review.filter(line => surface.lines[line.position - 1]?.id === line.lineId
          && surface.lines[line.position - 1]?.frameRef === frame));
        if (result.lineCount > 0) {
          this.cancelColumnGutter();
          this.exportStatus.set(`Detected ${result.lineCount} lines (${result.method}).`);
        } else this.exportStatus.set(mode === 'supplied-gutter' ? 'Adjust the gutters to find lines in each column.'
          : mode === 'columns' ? 'Could not separate two columns. Try a different detection option.'
          : mode === 'automatic-columns' ? 'Could not separate columns. Place the gutters or try ordinary layout detection.'
          : 'No lines detected. Try a different detection option.');
      },
      error: error => {
        if (current()) this.exportStatus.set(error.error?.message || 'Could not confirm layout. Reload the page before retrying.');
      },
    });
  }

  private download(filename: string, content: string, type: string): void {
    this.downloadBlob(filename, new Blob([content], { type }));
  }

  private downloadBlob(filename: string, blob: Blob): void {
    const url = URL.createObjectURL(blob);
    try {
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = filename;
      anchor.click();
    } finally { URL.revokeObjectURL(url); }
  }

  protected readonly lines = computed(() => {
    const text = this.exportData()?.text ?? '';
    return text.length > 0 || this.lineIdsByIndex().length > 0 ? text.split('\n') : [];
  });

  private readonly baseApi: ApiClient;
  private readonly scope: WorkspaceComponentScope;
  readonly descendantAccess: WorkspaceAccessGate;
  private initialized = false;
  private get api(): ApiClient {
    const project = this.projectId(), surface = this.surfaceId(), version = this.exportScopeVersion;
    return this.scope.request(this.baseApi, project, () => this.projectId() === project && this.surfaceId() === surface && version === this.exportScopeVersion && !this.identityQuarantined());
  }
  private onWorkspaceState(state: WorkspaceAccessState): void {
    this.stopPresence(); this.clearPreview();
    if (state.status !== 'active') {
      this.identityReady.set(false); this.descendantAccess.refresh();
      this.sessionId = null; this.sessionNode.set(''); this.recognizeBusy.set(false);
      return;
    }
    if (this.initialized && !this.identityQuarantined()) this.loadSurface();
  }
  private stopPresence(): void {
    if (this.presenceTimer) clearInterval(this.presenceTimer);
    this.presenceTimer = null;
  }
  private startPresence(): void {
    if (!this.workspaceCanEdit()) return;
    this.stopPresence();
    this.api.createSession(this.surfaceId(), 60).subscribe({
      next: session => { if (!this.workspaceCanEdit()) return; this.sessionId = session.id; this.sessionNode.set(session.nodeId); this.heartbeatPresence(); },
      error: () => { if (this.workspaceCanEdit()) this.heartbeatPresence(); },
    });
    this.presenceTimer = setInterval(() => this.heartbeatPresence(), 20_000);
  }

  constructor(api: ApiClient) {
    this.baseApi = api;
    const parent = inject(WORKSPACE_ACCESS, { optional: true, skipSelf: true });
    this.descendantAccess = new WorkspaceAccessGate(parent, () => this.identityReady() && !this.identityQuarantined()
      && this.validatedProject === this.projectId() && this.validatedSurface === this.surfaceId());
    this.scope = new WorkspaceComponentScope(state => this.onWorkspaceState(state), parent);
    globalThis.addEventListener('storage', this.storageChanged);
    effect(() => this.navigationBlocked.emit(this.hasNavigationWork()));
    effect(() => {
      apiKeyRevision(); this.storageEpoch(); this.previewRetry();
      if (this.workspaceAvailable()) this.loadPreview(this.projectId(), this.surfaceId(), this.captures()[this.captureIndex()]);
      else this.clearPreview();
    });
    // Search hits navigate within the already-open surface: react to focus changes.
    effect(() => {
      const focused = this.focusLineId();
      if (focused && this.workspaceAvailable()) untracked(() => this.selectLineId(focused));
    });
  }

  ngOnInit(): void { this.initialized = true; if (this.scope.active()) this.loadSurface(); }

  private loadSurface(): void {
    if (!this.scope.active() || this.identityQuarantined()) return;
    this.clearFusedReview();
    this.api.diplomaticExport(this.projectId(), this.surfaceId())
      .subscribe({
        next: (data) => {
          this.exportData.set(data);
          this.totalScalars.set(scalarCount(data.text));
        },
        error: () => this.exportData.set({ text: '', lossReport: { format: 'unavailable', contractVersion: '-', entries: [] } }),
      });

    this.api.reviewQueue(this.projectId(), this.surfaceId()).subscribe({
      next: (queue) => {
        if (queue.length > 0)
          this.reviewQueue.set(queue.map(e => ({
            lineId: e.lineId, meanConfidence: e.meanConfidence, emptyOutput: e.emptyOutput,
          })));
      },
      error: () => { /* no persisted queue yet */ },
    });

    this.api.models().subscribe({
      next: (list) => {
        this.models.set(list);
        if (list.length > 0) this.selectedModel.set((list.find(model => model.isDefault) ?? list[0]).name);
      },
      error: () => this.models.set([]),
    });

    this.api.profileReport(this.projectId()).subscribe({
      next: (report) => {
        const surface = report.surfaces.find(s => s.surfaceId === this.surfaceId());
        this.qaProfile.set(`${report.profile}@${report.version}`);
        this.qaFlagged.set(surface?.flagged ?? 0);
        this.qaIssues.set(surface?.issues ?? []);
      },
      error: () => this.qaProfile.set('unavailable'),
    });

    // Load the native line identities that correspond to the diplomatic export.
    this.api.loadProjectFresh(this.projectId()).subscribe(payload => {
      if (!uniqueWorkspaceProject(payload, this.projectId())) { this.identityQuarantined.set(true); this.identityReady.set(false); this.descendantAccess.refresh(); this.scope.concealNow(); return; }
      const surface = payload.objects
        .flatMap(o => o.surfaces)
        .find(s => s.id === this.surfaceId());
      if (!surface || this.editingLineId() && !surface.lines.some(line => line.id === this.editingLineId())) {
        this.identityQuarantined.set(true); this.identityReady.set(false); this.descendantAccess.refresh(); this.scope.concealNow(); return;
      }
      this.validatedProject = this.projectId(); this.validatedSurface = this.surfaceId();
      this.setLayoutLines(surface);
      // Captures (views) are listed; the selected view drives overlays and links.
      const captureList = (surface?.captures ?? []).map(c => ({ id: c.id, imageLocation: c.imageLocation }));
      this.captures.set(captureList);
      if (this.captureIndex() >= captureList.length) this.captureIndex.set(0);
      this.identityReady.set(true); this.editorMounted.set(true); this.descendantAccess.refresh(); this.scope.present(true);
      const focused = this.focusLineId(); if (focused && !this.editingLineId()) this.selectLineId(focused);
      this.startPresence();

    });
  }

  private setLayoutLines(surface: ProjectPayload['objects'][number]['surfaces'][number]): void {
    const regionsById = new Map((surface.regions ?? []).map(region => [region.id, region]));
    // Match DiplomaticExport's stable sort and Int32.MaxValue fallback for unranked regions.
    const unranked = 2_147_483_647;
    const ordered = surface.lines
      .map(line => ({ line, region: line.regionId === null ? undefined : regionsById.get(line.regionId) }))
      .sort((a, b) => (a.region?.readingOrderIndex ?? unranked) - (b.region?.readingOrderIndex ?? unranked));
    this.lineIdsByIndex.set(ordered.map(({ line }) => line.id));
    this.lineFrames.set(new Map(surface.lines.filter(line => line.frameRef).map(line => [line.id, line.frameRef!])));
    this.lineOrientations.set(ordered.map(({ line, region }) => ({
      direction: line.direction ?? region?.direction ?? null,
      script: line.script ?? region?.script ?? null,
    })));
  }

  protected retryPreview(): void { if (!this.workspaceAvailable()) return; this.previewRetry.update(value => value + 1); }

  protected onPreviewImageFailed(): void {
    if (!this.workspaceAvailable()) return;
    this.clearPreview();
    this.captureStatus.set('The image could not be displayed. Retry or choose a supported capture.');
  }

  private clearPreview(): number {
    const generation = ++this.previewGeneration;
    this.clearFusedReview();
    this.previewRequest?.unsubscribe(); this.previewRequest = null;
    this.imageLink.set(''); this.captureDisplay.set(null);
    if (this.objectUrl) URL.revokeObjectURL(this.objectUrl);
    this.objectUrl = null;
    return generation;
  }

  private loadPreview(projectId: string, surfaceId: string, capture?: { id: string; imageLocation?: string }): void {
    const generation = this.clearPreview();
    if (!capture || this.destroyed || !this.workspaceAvailable()) { this.captureStatus.set(''); return; }
    const current = () => !this.destroyed && generation === this.previewGeneration;
    this.captureStatus.set('Loading image…');
    if (/^https?:\/\//i.test(capture.imageLocation ?? '')) {
      // Refresh authorization without offline fallback before retaining the old direct-view behavior.
      this.previewRequest = this.api.loadProjectFresh(projectId).subscribe({
        next: payload => {
          if (!current()) return;
          const fresh = payload.objects.flatMap(object => object.surfaces).find(surface => surface.id === surfaceId)
            ?.captures.find(candidate => candidate.id === capture.id)?.imageLocation ?? '';
          if (/^https?:\/\//i.test(fresh)) {
            this.imageLink.set(fresh);
            this.captureStatus.set('Remote image view. Geometry is unavailable until its image frame is verified.');
          } else this.captureStatus.set('The capture changed. Reload this surface.');
        },
        error: () => { if (current()) this.captureStatus.set('Image access denied or unavailable. Check your API key and project access.'); },
      });
      return;
    }
    const api = this.api;
    this.previewRequest = api.captureDisplayPreview(projectId, surfaceId, capture.id).pipe(
      switchMap(preview => {
        if (!current()) return EMPTY;
        const receipt = preview.descriptor ? of(preview.descriptor) : api.captureDisplay(projectId, surfaceId, capture.id);
        return receipt.pipe(switchMap(descriptor => {
          if (!current()) return EMPTY;
          if (!validCaptureDisplay(descriptor, projectId, surfaceId, capture.id)) throw new Error('Invalid display descriptor');
          if (preview.expectedDerivativeId && preview.expectedDerivativeId !== descriptor.derivativeId)
            throw new Error('Invalid capture display identity');
          return preview.blob ? of({ descriptor, blob: preview.blob })
            : api.captureDisplayImage(projectId, surfaceId, capture.id, descriptor.derivativeId)
              .pipe(map(blob => ({ descriptor, blob })));
        }));
      }),
    ).subscribe({
      next: ({ descriptor, blob }) => {
        if (!current()) return;
        if (blob.type !== 'image/png' || blob.size === 0) { this.onPreviewImageFailed(); return; }
        try {
          if (this.objectUrl) URL.revokeObjectURL(this.objectUrl);
          this.objectUrl = URL.createObjectURL(blob);
          this.captureDisplay.set(descriptor); this.imageLink.set(this.objectUrl);
          this.captureStatus.set(descriptor.recordedChecksumStatus === 'unavailable'
            ? 'Image loaded. The import did not record its original checksum; source identity has not been verified against a recorded checksum.' : 'Image loaded.');
        } catch { this.onPreviewImageFailed(); }
      },
      error: error => {
        if (!current()) return;
        this.captureStatus.set(error.status === 401 || error.status === 403
          ? 'Image access denied. Check your API key and project access.'
          : error.status === 412 ? 'The image changed. Retry the preview.'
          : 'Preview unavailable. Choose a supported local PNG or JPEG capture.');
      },
    });
  }

  private heartbeatPresence(): void {
    if (!this.workspaceCanEdit()) return;
    this.api.touchPresence(this.surfaceId(), this.editorName, this.sessionId ?? undefined).subscribe({
      next: result => {
        this.presenceEditor = result.editor ?? this.editorName;
        this.presence.set(result.editors);
      },
      error: () => { /* presence is advisory */ },
    });
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    globalThis.removeEventListener('storage', this.storageChanged);
    this.clearPreview();
    this.stopPresence();
    this.descendantAccess.destroy();
    if (!this.scope.active() || !this.scope.mayEdit()) return;
    this.api.leavePresence(this.surfaceId(), this.presenceEditor).subscribe({
      error: () => { /* presence is advisory */ },
    });
    if (this.sessionId) {
      this.api.revokeSession(this.sessionId).subscribe({
        error: () => { /* sessions are advisory; expiry is the fallback */ },
      });
    }
  }

  protected select(lineIndex: number): void {
    if (!this.workspaceAvailable() || this.hasNavigationWork()) return;
    const lines = this.lines();
    let start = 0;
    for (let i = 0; i < lineIndex; i++) start += scalarCount(lines[i]) + 1; // +1 for the newline
    this.selectedStart.set(start);
    this.selectedEnd.set(start + scalarCount(lines[lineIndex]));
    const id = this.lineIdsByIndex()[lineIndex]; if (id) this.selectLineId(id);
  }
}

function scalarCount(text: string): number {
  let count = 0;
  for (const _ of text) count++;
  return count;
}

export function validCaptureDisplay(value: CaptureDisplayDescriptor, project: string, surface: string, capture: string): boolean {
  return !!value && value.schemaVersion === 1 && value.projectId === project && value.surfaceId === surface
    && value.captureId === capture && typeof value.sourceFrameRef === 'string' && value.sourceFrameRef.length > 0
    && value.orientation === 'raw' && value.mediaType === 'image/png'
    && /^[0-9a-f]{64}$/.test(value.derivativeId)
    && [value.sourceWidth, value.sourceHeight, value.displayWidth, value.displayHeight].every(number => Number.isSafeInteger(number) && number > 0)
    && Number.isFinite(value.scaleX) && value.scaleX > 0 && Number.isFinite(value.scaleY) && value.scaleY > 0
    && Math.abs(value.scaleX - value.displayWidth / value.sourceWidth) < 1e-12
    && Math.abs(value.scaleY - value.displayHeight / value.sourceHeight) < 1e-12;
}
