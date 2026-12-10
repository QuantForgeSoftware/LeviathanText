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
import { EMPTY, Subscription, catchError, defer, finalize, forkJoin, map, of, switchMap, throwError, timeout } from 'rxjs';
import { WorkspaceComponentScope, WorkspaceAccessGate, uniqueWorkspaceProject } from './workspace-component-scope';
import { WORKSPACE_ACCESS } from './workspace-access-types';
import type { WorkspaceAccess, WorkspaceAccessState } from './workspace-access-types';
import { ApiClient, CaptureDisplayDescriptor, DiplomaticExport, GeometryPoint, LayoutDetectionOptions, LayoutProfile, PageUploadIssue, ProjectPayload, RecognitionModelInfo } from './api-client';
import type { NewTestamentIdentification, NewTestamentReading, ProjectGntReference } from './api-client';
import { changedDiplomaticRows, confirmDiplomaticBatch, orderedSurfaceLines, previewDiplomaticBatch } from './diplomatic-batch';
import type { DiplomaticBatchPreview } from './diplomatic-batch';
import { LineEditor } from './line-editor';
import { ProposalSavedEvent } from './proposal-panel';
import { DualPane } from './dual-pane';
import { CommittedGeometry, GeometryEditor } from './geometry-editor';
import { SessionPanel } from './session-panel';
import { FragmentPanel } from './fragment-panel';
import { WitnessAlignmentPanel } from './witness-alignment-panel';

export interface PageLayoutAttached {
  project: ProjectPayload;
  objectId: string;
  surfaceId: string;
  captureId: string;
  frameRef: string;
}

type ColumnPreviewMode = 'automatic-columns' | 'contrast-columns';

interface ColumnPreview {
  mode: ColumnPreviewMode;
  label: string;
  polygons: GeometryPoint[][];
}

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
            <select (change)="onCapture($event)" [disabled]="captureSwitchBlocked() || batchOpen()">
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

        @if (captureDisplay(); as witnessSource) {
          @if (witnessSource.recordedChecksumStatus === 'verified' && witnessSource.projectId === projectId()
              && witnessSource.surfaceId === surfaceId() && lineIdsByIndex().length > 0 && imageLink()) {
            <app-witness-alignment [display]="witnessSource" [imageUrl]="imageLink()" />
          }
        }

        @if (canBeginDiplomaticBatch() && !batchOpen()) {
          <button type="button" (click)="beginDiplomaticBatch()" [disabled]="hasNavigationWork()">Paste line readings</button>
        }
        @if (batchOpen()) {
          <fieldset [disabled]="batchBusy() || !workspaceCanEdit()">
            <legend>Paste diplomatic readings (L1)</legend>
            <label>Starting line <input #batchStartField type="number" min="1" [max]="lineIdsByIndex().length" [value]="batchStart()"
              (input)="updateBatchStart(batchStartField.valueAsNumber)" /></label>
            <label>One reading per line <textarea #batchText rows="5" [value]="batchDraft()" (input)="updateBatchDraft(batchText.value)"></textarea></label>
            <p class="tools">
              <button type="button" (click)="previewBatch()" [disabled]="!batchDraft() || !captureDisplay()">Preview readings</button>
              <button type="button" (click)="cancelDiplomaticBatch()">Close paste editor</button>
            </p>
            @if (batchPreview(); as preview) {
              <table class="batch-readings">
                <thead><tr><th scope="col">Line</th><th scope="col">Saved reading</th><th scope="col">Proposed reading</th></tr></thead>
                <tbody>
                  @for (row of preview.rows; track row.lineId) {
                    <tr><th scope="row">{{ row.position }}</th>
                      <td>{{ row.before === null ? 'No saved reading' : row.before || 'Empty reading' }}</td>
                      <td>{{ row.text || 'Empty reading' }}</td></tr>
                  }
                </tbody>
              </table>
              <button type="button" (click)="saveBatch()" [disabled]="batchChangedCount() === 0 || !captureDisplay()">
                Save {{ batchChangedCount() }} diplomatic readings
              </button>
            }
          </fieldset>
        }
        @if (batchStatus()) { <p role="status">{{ batchStatus() }}</p> }

        @if (editingLineId() && editorMounted()) {
          <p class="tools">
            <button type="button" (click)="navigateLine(-1)" [disabled]="!neighbourLine(-1)">← {{ followRankedReview() ? 'Previous review line' : 'Previous line' }}</button>
            <span class="hint">editing as {{ editorName }}</span>
            <button type="button" (click)="navigateLine(1)" [disabled]="!neighbourLine(1)">{{ followRankedReview() ? 'Next review line' : 'Next line' }} →</button>
          </p>
          <p>Edit <strong>Diplomatic (L1)</strong>, then choose <strong>Save revision</strong> or <strong>Save and next</strong>. Save before adding annotations or moving to another line. Review decisions require a reviewer account.</p>
          <app-line-editor [lineId]="editingLineId()!" [surfaceId]="surfaceId()" [nextLineId]="neighbourLine(1)" [authorId]="editorName" [imageUrl]="imageLink()" [previewLink]="selectedLineImageLink()" (readingSaved)="onReadingSaved($event)" (diplomaticReconciled)="onDiplomaticReconciled($event)" (reviewRecorded)="onReviewRecorded($event)" (saveAndAdvanceConfirmed)="onSaveAndAdvance($event)" (navigationBlocked)="lineNavigationBlocked.set($event)" />
          <app-dual-pane [lineId]="editingLineId()!" [imageLink]="selectedLineImageLink()" [refreshToken]="readingRefreshToken()" />
        }

        <p>
          <button type="button" (click)="toggleGeometry()" [disabled]="batchOpen()">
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
        @if (workspaceCanEdit() && captureDisplay() && captureIndex() === 0 && lineIdsByIndex().length === 0) {
          @if (currentColumnPreview(); as preview) {
            <div class="tools">
              <label>Column layout preview
                <select #previewChoice [value]="columnPreviewMode()" (change)="selectColumnPreview(previewChoice.value)">
                  @for (choice of currentColumnPreviews(); track choice.mode) {
                    <option [value]="choice.mode" [selected]="choice.mode === columnPreviewMode()">{{ choice.label }} · {{ choice.polygons.length }} lines</option>
                  }
                </select>
              </label>
              <button type="button" (click)="detectLayout(preview.mode)"
                [disabled]="preview.polygons.length === 0 || layoutDetectionBusy() || hasNavigationWork()">Save this layout</button>
              <button type="button" (click)="closeColumnPreviews()">Close layout preview</button>
            </div>
          } @else {
            <button type="button" (click)="compareColumnLayouts()" [disabled]="layoutDetectionBusy() || hasNavigationWork() || !!columnGutterDraft()">Compare column layouts</button>
          }
          @if (columnPreviewStatus()) { <p role="status">{{ columnPreviewStatus() }}</p> }
        }
        @if (captures().length > 0 || geometryHasNavigationWork()) {
          <app-geometry-editor
            [projectId]="projectId()"
            [surfaceId]="surfaceId()"
            [imageUrl]="imageLink()"
            [readOnly]="!showGeometry() || !captureDisplay()" [structureBlocked]="lineHasNavigationWork() || layoutDetectionBusy() || pageImportBusy()"
            [display]="captureDisplay()"
            [pickingColumnGutter]="columnGutterDraft() !== null" [columnGutters]="visibleColumnGutters()"
            [layoutPreviewPolygons]="currentProfilePreview()?.polygons ?? currentColumnPreview()?.polygons ?? []"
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
                @if (!selectedModel()) { <option value="" selected>Choose a model</option> }
                @for (model of models(); track model.name) {
                  <option [value]="model.name" [selected]="model.name === selectedModel()">{{ model.attribution || model.name }}</option>
                }
              </select>
            </label>
            <button type="button" (click)="recognize()" [disabled]="recognizeBusy() || !selectedModel()">Recognize surface (L0)</button>
            <span class="hint">{{ recognizeStatus() }}</span>
          } @else {
            <span class="hint">No recognition model is configured. You can still edit existing lines, annotate, search and export.</span>
          }
        </p>

        <details class="new-testament">
          <summary>Identify a New Testament passage</summary>
          <p>Use this for a surface believed to contain Greek New Testament text.</p>
          <label>Reading to compare
            <select #passageReading [value]="newTestamentReading()" (change)="selectNewTestamentReading(passageReading.value)">
              <option value="diplomatic">Saved diplomatic text (L1)</option>
              <option value="raw">Saved OCR text (L0)</option>
            </select>
          </label>
          <p>Project GNT base text: {{ savedGntReference()?.name ?? 'Bundled Patriarchal GNT' }}</p>
          @if (workspaceCanEdit()) {
            <details>
              <summary>Change project GNT base text</summary>
              <fieldset [disabled]="newTestamentSaving()">
                <label>GNT base text
                  <select #gntBase [value]="newTestamentBase()" (change)="selectNewTestamentBase(gntBase.value)">
                    <option value="bundled">Bundled Patriarchal GNT</option>
                    <option value="custom">Use my GNT reference</option>
                  </select>
                </label>
                @if (newTestamentBase() === 'custom') {
                  <label>Reference edition name
                    <input #gntName type="text" maxlength="200" [value]="newTestamentReferenceName()"
                           (input)="setNewTestamentReferenceName(gntName.value)" placeholder="Edition and version" />
                  </label>
                  <label>GNT reference file
                    <input type="file" accept=".tsv,.txt,text/plain" (change)="loadNewTestamentReference($event)" />
                  </label>
                  <p class="hint">Use UTF-8 TSV with book, chapter, verse and Greek text, no header, up to 4 MiB.
                    Use NT book codes such as Matt, John or 1Cor. Keep locations unique and ordered within each book.</p>
                  @if (newTestamentReferenceLoading()) { <p role="status">Loading GNT reference…</p> }
                  @if (newTestamentReferenceFile(); as file) { <p>Selected reference: {{ file.filename }}</p> }
                }
                <p>Saving applies this reference to all manuscript pages in the project.</p>
                <button type="button" (click)="saveNewTestamentReference()"
                        [disabled]="!newTestamentReferenceReady() || newTestamentBusy()">Save project GNT base text</button>
              </fieldset>
            </details>
          }
          <button type="button" (click)="identifyNewTestament()"
                  [disabled]="newTestamentBusy() || newTestamentSaving() || (newTestamentReading() === 'raw' && recognizeBusy())">Find passage</button>
          @if (newTestamentBusy()) { <p role="status">Comparing the selected reading…</p> }
          @else if (newTestamentStatus()) { <p role="status">{{ newTestamentStatus() }}</p> }
          @if (newTestamentResult(); as result) {
            <p>Reference edition {{ result.reference }}@if (result.referenceVerses) { · {{ result.referenceVerses }} reference verses }</p>
            @if (result.referenceSha256) {
              <details><summary>Reference identity</summary><p class="reference-digest">SHA-256 {{ result.referenceSha256 }}</p></details>
            }
            @if (result.hasText && result.analyzedLines < result.totalLines) {
              <p>Compared {{ result.analyzedLines }} of {{ result.totalLines }} surface lines from the selected layer.</p>
            }
            @if (result.match; as match) {
              <p role="status"><strong>Likely passage</strong> {{ match.start }}@if (match.end !== match.start) { – {{ match.end }} }
                <span class="hint">({{ match.similarity * 100 | number:'1.0-0' }}% text similarity)</span>
              </p>
              @if (match.referenceExcerpt) {
                <details>
                  <summary>Reference excerpt</summary>
                  <p lang="grc">{{ match.referenceExcerpt }}</p>
                </details>
              }
              @if (match.variants.length) {
                <h3>Possible textual variants</h3>
                <p>Verify these differences against the manuscript image.</p>
                <table class="batch-readings">
                  <thead><tr><th scope="col">Difference</th><th scope="col">Saved reading</th><th scope="col">Reference reading</th></tr></thead>
                  <tbody>
                    @for (variant of match.variants; track $index) {
                      <tr><th scope="row">{{ variant.kind }}</th>
                        <td>@if (variant.observed) { <span lang="grc">{{ variant.observed }}</span> } @else { Absent }</td>
                        <td>@if (variant.reference) { <span lang="grc">{{ variant.reference }}</span> } @else { Absent }</td></tr>
                    }
                  </tbody>
                </table>
              } @else { <p>No differences flagged.</p> }
            } @else {
              <p role="status">{{ result.hasText ? 'No reliable passage match for the selected reading.' : 'The selected layer has no saved text on this surface.' }}</p>
            }
          }
        </details>

        @if (reviewQueue().length > 0 || reviewQueueCompleteness() !== 'complete') {
          <p class="hint">OCR review queue, lowest confidence first</p>
          @if (canFilterReviewQueue()) {
            <label>
              <input type="checkbox" [checked]="untranscribedReviewOnly()" (change)="setUntranscribedReviewOnly($event)" />
              Only lines without saved diplomatic text
            </label>
          }
          @if (reviewQueueCompleteness() === 'complete' && reviewQueue().length > 0 && workspaceCanEdit()) {
            <label>
              <input type="checkbox" [checked]="followRankedReview()" [disabled]="hasNavigationWork()"
                     (change)="setFollowRankedReview($event)" />
              Navigate in OCR review order
            </label>
          }
          @if (untranscribedReviewOnly() && filteredReviewQueue().length === 0 && reviewQueueCompleteness() === 'complete') {
            <p role="status">Every OCR candidate has saved diplomatic text.</p>
          }
          <ul class="queue" aria-label="OCR review queue">
            @for (entry of displayedReviewQueue(); track entry.lineId) {
              <li>
                <button type="button" class="link" (click)="selectLineId(entry.lineId)">{{ entry.lineId }}</button>
                @if (entry.emptyOutput) { <span class="hint">empty output</span> }
                @else if (entry.meanConfidence !== null) { <span class="hint">conf {{ entry.meanConfidence | number:'1.2-2' }}</span> }
                @else { <span class="hint">no confidence</span> }
              </li>
            }
          </ul>
          @if (filteredReviewQueue().length > reviewQueuePreviewSize || reviewQueueCompleteness() !== 'complete' || showAllReviewCandidates()) {
            <button type="button" (click)="toggleCompleteReviewQueue()" [attr.aria-expanded]="showAllReviewCandidates()"
                    [disabled]="reviewQueueCompleteness() === 'loading'">
              @if (showAllReviewCandidates()) { Show first {{ reviewQueuePreviewSize }} review candidates }
              @else if (reviewQueueCompleteness() === 'loading') { Loading review queue… }
              @else if (reviewQueueCompleteness() !== 'complete') { Load complete review queue }
              @else { Show all {{ filteredReviewQueue().length }} review candidates }
            </button>
          }
          @if (reviewQueueCompleteness() === 'failed') {
            <p role="status">The complete review queue could not be loaded. You can retry.</p>
          }
        }

        @if (workspaceCanEdit() && pageImportFilename(); as filename) {
          <details>
            <summary>Upload PAGE XML</summary>
            <p>Attach existing line geometry and text to <strong>{{ filename }}</strong>. Use the same image filename and pixel dimensions in PAGE.</p>
            <form class="tools" (submit)="$event.preventDefault(); uploadPageXml(pageSource.files?.item(0) ?? null)">
              <label>PAGE XML file <input #pageSource type="file" accept=".xml,application/xml,text/xml" required [disabled]="pageImportBusy()" /></label>
              <button type="submit" [disabled]="layoutDetectionBusy() || hasNavigationWork() || !!columnGutterDraft()">Attach PAGE layout</button>
            </form>
          </details>
        }
        @if (pageImportIssues().length > 0) {
          <details>
            <summary>PAGE import report</summary>
            <ul>
              @for (issue of pageImportIssues(); track $index) {
                <li><b>{{ issue.element }}</b> ×{{ issue.count }} — {{ issue.description }}</li>
              }
            </ul>
          </details>
        }
        <p>After saving, download an export below. Your browser may ask where to save the file; check its downloads list if no file opens. Read its <strong>Loss report</strong>: text and XML formats may omit information. Keep a <strong>bundle</strong> when you need the native project and its history.</p>
        @if (captureIndex() === 0 && captures()[0]?.frameRef) {
          @if (registeredPageLayoutFilename(); as filename) {
            <button type="button" (click)="downloadPageLayout(filename, undefined, true)"
                    [disabled]="pageLayoutBusy() || hasNavigationWork()">
              Download PAGE XML using {{ filename }}
            </button>
          }
          <details>
            <summary>{{ registeredPageLayoutFilename() ? 'Download PAGE layout with a different image name' : 'Download PAGE layout' }}</summary>
            <p>Upload the primary source image to the receiving document first. PAGE includes layout and saved diplomatic text (L1).</p>
            <form class="tools" (submit)="$event.preventDefault(); downloadPageLayout(pageImageFilename.value)">
              <label>Registered image filename
                <input #pageImageFilename type="text" required maxlength="255" autocomplete="off" />
              </label>
              <button type="submit" [disabled]="pageLayoutBusy() || hasNavigationWork()">Download PAGE XML</button>
            </form>
          </details>
          @if (machinePageImport()) {
            <details (toggle)="refreshMachinePageModels($event)">
              <summary>Download machine PAGE for eScriptorium</summary>
              <p>Use the unchanged imported PAGE layout. In eScriptorium, import into a new transcription with override cleared.</p>
              <form class="tools" (submit)="$event.preventDefault(); downloadPageLayout(machineImageFilename.value, machineModel.value)">
                <label>Stored model
                  <select #machineModel required>
                    <option value="">Choose a stored model</option>
                    @for (identity of machinePageModels(); track identity) { <option [value]="identity">{{ identity }}</option> }
                  </select>
                </label>
                <label>Registered image filename
                  <input #machineImageFilename type="text" required maxlength="255" autocomplete="off" />
                </label>
                <button type="submit" [disabled]="pageLayoutBusy() || hasNavigationWork() || machinePageModels().length === 0">Download machine PAGE XML</button>
              </form>
            </details>
          }
        }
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
            <button type="button" (click)="detectLayout('automatic-columns')" [disabled]="layoutDetectionBusy() || hasNavigationWork()">Search for writing columns</button>
            <button type="button" (click)="detectLayout('contrast-columns')" [disabled]="layoutDetectionBusy() || hasNavigationWork()">Search columns with improved contrast</button>
          }
          <button type="button" (click)="downloadBundle()">Download bundle (.zip)</button>
          <span class="hint" role="status">{{ layoutDetectionBusy() ? 'Detecting layout…' : exportStatus() }}</span>
        </p>
        @if (workspaceCanEdit() && captureDisplay() && captureIndex() === 0 && lineIdsByIndex().length === 0) {
          <div class="tools">
            <button type="button" (click)="loadLayoutProfiles()" [disabled]="loadingLayoutProfiles() || layoutDetectionBusy()">
              {{ currentLayoutProfiles().length ? 'Refresh layout profiles' : 'Load installed layout profiles' }}
            </button>
            @if (currentLayoutProfiles().length) {
              <label>Layout profile
                <select #layoutProfile [value]="layoutProfileName()" (change)="selectLayoutProfile(layoutProfile.value)">
                  <option value="">Choose a profile</option>
                  @for (profile of currentLayoutProfiles(); track profile.name) {
                    <option [value]="profile.name" [selected]="profile.name === layoutProfileName()">{{ profile.label }}</option>
                  }
                </select>
              </label>
              <button type="button" (click)="previewLayoutProfile()"
                      [disabled]="!layoutProfileName() || layoutDetectionBusy() || hasNavigationWork()">Preview profile layout</button>
              @if (currentProfilePreview(); as choice) {
                <span>{{ choice.polygons.length }} proposed lines</span>
                <button type="button" (click)="detectLayout(undefined, choice.profile)"
                        [disabled]="layoutDetectionBusy() || hasNavigationWork()">Save profile layout</button>
                <button type="button" (click)="profilePreview.set(null)">Close profile preview</button>
              }
            }
            @if (layoutProfileStatus()) { <span role="status">{{ layoutProfileStatus() }}</span> }
          </div>
        }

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
    .lines .greek { white-space: pre-wrap; }
    .greek.vertical {
      display: inline-block;
      writing-mode: vertical-rl;
      text-orientation: upright;
      max-height: 12rem;
      line-height: 1.2;
    }
    .lines { line-height: 2; }
    .batch-readings { text-align: start; margin-bottom: .55rem; }
    .batch-readings td { white-space: pre-wrap; overflow-wrap: anywhere; padding-inline: .75rem; }
    .new-testament { margin-block: .65rem; }
    .new-testament label { display: block; margin-block: .45rem; }
    .reference-digest { overflow-wrap: anywhere; }
  `],
  imports: [LineEditor, DualPane, GeometryEditor, DecimalPipe, SessionPanel, FragmentPanel, WitnessAlignmentPanel],
})
export class SurfaceView implements OnDestroy, OnChanges {
  private exportScopeVersion = 0;
  private diplomaticLoadVersion = 0;

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['projectId'] || changes['surfaceId']) {
      this.exportScopeVersion++;
      this.diplomaticLoadVersion++;
      this.clearFusedReview();
      this.clearNewTestament();
      this.savedGntReference.set(null);
      this.newTestamentSaving.set(false);
      this.resetNewTestamentReference();
      this.resetLayoutProfiles();
      this.reviewQueueLoadVersion++;
      this.reviewQueue.set([]);
      this.reviewQueueCompleteness.set('complete');
      this.showAllReviewCandidates.set(false);
      this.untranscribedReviewOnly.set(false);
      this.followRankedReview.set(false);
      this.machinePageImport.set(false);
      this.machinePageModels.set([]);
      this.pageImportSource.set(null);
      this.registeredPageLayoutFilename.set(null);
      this.pageImportIssues.set([]);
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
  readonly reviewStateChanged = output<void>();
  readonly pageLayoutAttached = output<PageLayoutAttached>();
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
    return this.pageImportBusy() || this.captureSwitchBlocked() || this.geometryEditor()?.hasNavigationWork() === true;
  }
  hasNavigationWork(): boolean { return this.geometryHasNavigationWork() || this.lineHasNavigationWork() || this.batchOpen(); }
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
  protected readonly batchOpen = signal(false);
  protected readonly batchBusy = signal(false);
  protected readonly batchDraft = signal('');
  protected readonly batchStart = signal(1);
  protected readonly batchStatus = signal('');
  protected readonly batchPreview = signal<DiplomaticBatchPreview | null>(null);
  private batchFrame: CaptureDisplayDescriptor | null = null;
  protected readonly batchChangedCount = computed(() => {
    const preview = this.batchPreview();
    return preview ? changedDiplomaticRows(preview).length : 0;
  });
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
  protected readonly captures = signal<{ id: string; imageLocation?: string; frameRef?: string }[]>([]);
  protected readonly captureIndex = signal(0);
  protected readonly showGeometry = signal(false);
  protected readonly exportStatus = signal('');
  protected readonly pageLayoutBusy = signal(false);
  protected readonly registeredPageLayoutFilename = signal<string | null>(null);
  protected readonly pageImportBusy = signal(false);
  private readonly pageImportSource = signal<string | null>(null);
  protected readonly pageImportIssues = signal<PageUploadIssue[]>([]);
  protected readonly pageImportFilename = computed(() => this.captureIndex() === 0
    && this.captureDisplay()?.recordedChecksumStatus === 'verified' ? this.pageImportSource() : null);
  protected readonly machinePageImport = signal(false);
  protected readonly machinePageModels = signal<string[]>([]);
  protected readonly layoutDetectionBusy = signal(false);
  private readonly columnPreviews = signal<{ display: CaptureDisplayDescriptor; values: ColumnPreview[] } | null>(null);
  protected readonly columnPreviewStatus = signal('');
  protected readonly columnPreviewMode = signal<ColumnPreviewMode>('automatic-columns');
  protected readonly currentColumnPreviews = computed(() => {
    const previews = this.columnPreviews();
    return previews && previews.display === this.captureDisplay() && this.captureIndex() === 0
      && this.lineIdsByIndex().length === 0 && this.workspaceCanEdit() ? previews.values : [];
  });
  protected readonly currentColumnPreview = computed(() =>
    this.currentColumnPreviews().find(choice => choice.mode === this.columnPreviewMode()) ?? null);
  private readonly layoutProfiles = signal<{ display: CaptureDisplayDescriptor; options: LayoutProfile[] } | null>(null);
  protected readonly layoutProfileName = signal('');
  protected readonly loadingLayoutProfiles = signal(false);
  protected readonly layoutProfileStatus = signal('');
  protected readonly profilePreview = signal<{
    display: CaptureDisplayDescriptor; profile: LayoutProfile; digest: string; polygons: GeometryPoint[][];
  } | null>(null);
  protected readonly currentLayoutProfiles = computed(() => {
    const result = this.layoutProfiles();
    return result && result.display === this.captureDisplay() && this.captureIndex() === 0 && this.workspaceCanEdit()
      ? result.options : [];
  });
  protected readonly currentProfilePreview = computed(() => {
    const preview = this.profilePreview();
    return preview && preview.display === this.captureDisplay() && this.lineIdsByIndex().length === 0
      && this.currentLayoutProfiles().includes(preview.profile) ? preview : null;
  });
  protected readonly qaProfile = signal('');
  protected readonly qaFlagged = signal(0);
  protected readonly qaIssues = signal<{ lineId: string; scalarOffset: number; category: string; scalar: string }[]>([]);
  protected readonly models = signal<RecognitionModelInfo[]>([]);
  protected readonly selectedModel = signal('');
  protected readonly recognizeStatus = signal('');
  protected readonly recognizeBusy = signal(false);
  private recognitionAttempt = 0;
  protected readonly newTestamentReading = signal<NewTestamentReading>('diplomatic');
  protected readonly newTestamentBusy = signal(false);
  protected readonly newTestamentStatus = signal('');
  protected readonly newTestamentResult = signal<NewTestamentIdentification | null>(null);
  protected readonly savedGntReference = signal<ProjectGntReference | null>(null);
  protected readonly newTestamentSaving = signal(false);
  protected readonly newTestamentBase = signal<'bundled' | 'custom'>('bundled');
  protected readonly newTestamentReferenceName = signal('');
  protected readonly newTestamentReferenceFile = signal<{ filename: string; tsv: string } | null>(null);
  protected readonly newTestamentReferenceLoading = signal(false);
  protected readonly newTestamentReferenceReady = computed(() => this.newTestamentBase() === 'bundled'
    || (!!this.newTestamentReferenceFile() && !this.newTestamentReferenceLoading()
      && this.newTestamentReferenceName().trim().length > 0
      && this.newTestamentReferenceName().length <= 200 && !/[\u0000-\u001f\u007f-\u009f]/.test(this.newTestamentReferenceName())));
  private newTestamentReferenceAttempt = 0;
  private newTestamentRequest: Subscription | null = null;
  protected readonly reviewQueuePreviewSize = 10;
  protected readonly reviewQueue = signal<{ lineId: string; meanConfidence: number | null; emptyOutput: boolean }[]>([]);
  protected readonly reviewQueueCompleteness = signal<'complete' | 'preview' | 'loading' | 'failed'>('complete');
  protected readonly showAllReviewCandidates = signal(false);
  protected readonly untranscribedReviewOnly = signal(false);
  protected readonly followRankedReview = signal(false);
  protected readonly canFilterReviewQueue = computed(() => {
    const rows = this.exportData()?.rows;
    return !!rows?.length && rows.every(row => typeof row.hasSavedText === 'boolean');
  });
  protected readonly filteredReviewQueue = computed(() => {
    const queue = this.reviewQueue();
    if (!this.untranscribedReviewOnly() || !this.canFilterReviewQueue()) return queue;
    const saved = new Set(this.exportData()?.rows?.filter(row => row.hasSavedText).map(row => row.lineId));
    return queue.filter(entry => !saved.has(entry.lineId));
  });
  private readonly reviewIdsToNavigate = computed(() => {
    const available = new Set(this.lineIdsByIndex());
    return new Set(this.filteredReviewQueue().map(entry => entry.lineId).filter(lineId => available.has(lineId)));
  });
  protected readonly displayedReviewQueue = computed(() => this.showAllReviewCandidates()
    ? this.filteredReviewQueue() : this.filteredReviewQueue().slice(0, this.reviewQueuePreviewSize));
  private reviewQueueLoadVersion = 0;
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

  protected neighbourLine(delta: -1 | 1): string | null {
    if (this.followRankedReview()) {
      if (this.reviewQueueCompleteness() !== 'complete') return null;
      const queue = this.reviewQueue();
      const rank = queue.findIndex(entry => entry.lineId === this.editingLineId());
      const selectable = this.reviewIdsToNavigate();
      // The current row can disappear from the filtered queue after a save. Its
      // original rank still determines where advancing should resume.
      for (let offset = rank + delta; offset >= 0 && offset < queue.length; offset += delta) {
        const candidate = queue[offset].lineId;
        if (selectable.has(candidate)) return candidate;
      }
      return null;
    }
    const ids = this.displayedLineIds();
    const index = ids.indexOf(this.editingLineId() ?? '');
    return index < 0 ? null : ids[index + delta] ?? null;
  }

  protected navigateLine(delta: -1 | 1): void {
    if (!this.workspaceAvailable() || this.hasNavigationWork()) return;
    const target = this.neighbourLine(delta);
    if (target) this.selectLineId(target);
  }

  protected onSaveAndAdvance(confirmed: { lineId: string; nextLineId: string }): void {
    const editor = this.lineEditor();
    if (!this.workspaceAvailable() || confirmed.lineId !== this.editingLineId()
        || confirmed.nextLineId !== this.neighbourLine(1) || editor?.hasNavigationWork() !== false) return;
    // The child's synchronous confirmation can precede its navigation-blocked effect.
    this.lineNavigationBlocked.set(false);
    this.selectLineId(confirmed.nextLineId);
    if (this.editingLineId() === confirmed.nextLineId) editor.retainDiplomaticFocus(confirmed.nextLineId);
  }

  protected onReadingSaved(saved: ProposalSavedEvent): void {
    if (!this.workspaceAvailable()) return;
    if (saved.lineId === this.editingLineId()) this.readingRefreshToken.update(token => token + 1);
  }

  protected onDiplomaticReconciled(lineId: string): void {
    if (!this.workspaceAvailable() || lineId !== this.editingLineId()) return;
    this.loadDiplomaticOverview(true);
    this.reviewStateChanged.emit();
  }

  protected onReviewRecorded(lineId: string): void {
    if (this.workspaceAvailable() && lineId === this.editingLineId()) this.reviewStateChanged.emit();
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
        if (this.newTestamentReading() === 'raw') this.clearNewTestament();
        this.reviewQueueLoadVersion++;
        this.reviewQueue.set(result.reviewQueue ?? []);
        this.reviewQueueCompleteness.set('preview');
        this.showAllReviewCandidates.set(false);
        this.followRankedReview.set(false);
        this.recognizeStatus.set(`${result.lines} line(s) recognized${result.skipped ? `, ${result.skipped} skipped` : ''} (L0)`);
      },
      error: (err: { error?: { message?: string } }) => {
        if (!current()) return;
        this.recognizeStatus.set(err.error?.message || 'recognition failed (model or surface)');
      },
    });
  }

  protected selectNewTestamentReading(reading: string): void {
    if (!this.workspaceAvailable() || (reading !== 'diplomatic' && reading !== 'raw')) return;
    if (reading === this.newTestamentReading()) return;
    this.clearNewTestament();
    this.newTestamentReading.set(reading);
  }

  protected identifyNewTestament(): void {
    const intent = this.captureExportIntent();
    const reading = this.newTestamentReading();
    if (!intent || this.newTestamentBusy() || this.newTestamentSaving() || (reading === 'raw' && this.recognizeBusy())) return;
    this.clearNewTestament();
    this.newTestamentBusy.set(true);
    const api = this.scope.request(this.baseApi, intent.projectId, intent.current);
    this.newTestamentRequest = api.identifyNewTestament(intent.surfaceId, reading)
      .pipe(finalize(() => this.newTestamentBusy.set(false))).subscribe({
        next: result => {
          if (!intent.current()) return;
          if (result.reading !== reading) {
            this.newTestamentStatus.set('The returned passage does not match the selected reading.');
            return;
          }
          if (result.projectGntReference !== undefined) this.savedGntReference.set(result.projectGntReference);
          this.newTestamentResult.set(result);
        },
        error: error => {
          if (intent.current()) this.newTestamentStatus.set(error.error?.message || 'Could not identify a New Testament passage.');
        },
      });
  }

  protected selectNewTestamentBase(value: string): void {
    if (!this.workspaceAvailable() || (value !== 'bundled' && value !== 'custom') || value === this.newTestamentBase()) return;
    this.clearNewTestament();
    this.resetNewTestamentReference();
    this.newTestamentBase.set(value);
  }

  protected setNewTestamentReferenceName(value: string): void {
    if (!this.workspaceAvailable()) return;
    this.clearNewTestament();
    this.newTestamentReferenceName.set(value);
  }

  protected async loadNewTestamentReference(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    const intent = this.captureExportIntent();
    if (!intent || this.newTestamentBase() !== 'custom') return;
    const attempt = ++this.newTestamentReferenceAttempt;
    this.clearNewTestament();
    this.newTestamentReferenceFile.set(null);
    this.newTestamentReferenceLoading.set(!!file);
    if (!file) return;
    const current = () => attempt === this.newTestamentReferenceAttempt && intent.current() && this.newTestamentBase() === 'custom';
    try {
      if (file.size > 4 * 1024 * 1024) throw new Error('Use a GNT reference of at most 4 MiB.');
      const bytes = await file.arrayBuffer();
      if (!current()) return;
      const tsv = new TextDecoder('utf-8', { fatal: true, ignoreBOM: true }).decode(bytes);
      if (!tsv.trim()) throw new Error('The GNT reference contains no verses.');
      this.newTestamentReferenceFile.set({ filename: file.name, tsv });
    } catch (error) {
      if (current()) this.newTestamentStatus.set(error instanceof Error ? error.message : 'Could not read the UTF-8 GNT reference.');
    } finally {
      if (attempt === this.newTestamentReferenceAttempt) this.newTestamentReferenceLoading.set(false);
    }
  }

  protected saveNewTestamentReference(): void {
    const intent = this.captureExportIntent();
    if (!intent || !this.workspaceCanEdit() || !this.newTestamentReferenceReady()
      || this.newTestamentSaving() || this.newTestamentBusy()) return;
    const file = this.newTestamentReferenceFile();
    const reference = this.newTestamentBase() === 'custom' && file
      ? { name: this.newTestamentReferenceName().trim(), tsv: file.tsv } : null;
    this.clearNewTestament();
    this.newTestamentSaving.set(true);
    this.scope.request(this.baseApi, intent.projectId, intent.current)
      .saveProjectGntReference(intent.projectId, reference, this.savedGntReference())
      .pipe(finalize(() => { if (intent.current()) this.newTestamentSaving.set(false); })).subscribe({
        next: result => {
          if (!intent.current()) return;
          this.savedGntReference.set(result.gntReference);
          this.resetNewTestamentReference();
          this.newTestamentStatus.set('Project GNT base text saved.');
        },
        error: error => {
          if (intent.current()) this.newTestamentStatus.set(error.error?.message || 'Could not save the project GNT base text.');
        },
      });
  }

  private resetNewTestamentReference(): void {
    this.newTestamentReferenceAttempt++;
    this.newTestamentReferenceLoading.set(false);
    this.newTestamentReferenceFile.set(null);
    this.newTestamentReferenceName.set('');
    this.newTestamentBase.set(this.savedGntReference() ? 'custom' : 'bundled');
  }

  private clearNewTestament(): void {
    this.newTestamentRequest?.unsubscribe();
    this.newTestamentRequest = null;
    this.newTestamentResult.set(null);
    this.newTestamentStatus.set('');
  }

  protected toggleCompleteReviewQueue(): void {
    if (!this.workspaceAvailable()) return;
    const completeness = this.reviewQueueCompleteness();
    if (completeness === 'complete') this.showAllReviewCandidates.update(value => !value);
    else if (completeness !== 'loading') this.loadReviewQueue(true);
  }

  protected setUntranscribedReviewOnly(event: Event): void {
    if (this.workspaceAvailable() && this.canFilterReviewQueue())
      this.untranscribedReviewOnly.set((event.target as HTMLInputElement).checked);
  }

  protected setFollowRankedReview(event: Event): void {
    if (this.workspaceCanEdit() && !this.hasNavigationWork() && this.reviewQueueCompleteness() === 'complete')
      this.followRankedReview.set((event.target as HTMLInputElement).checked);
  }

  private loadReviewQueue(open = false, api = this.api): void {
    const version = ++this.reviewQueueLoadVersion;
    if (open) this.reviewQueueCompleteness.set('loading');
    api.reviewQueue(this.projectId(), this.surfaceId()).pipe(finalize(() => {
      if (version === this.reviewQueueLoadVersion && this.reviewQueueCompleteness() === 'loading')
        this.reviewQueueCompleteness.set('preview');
    })).subscribe({
      next: queue => {
        if (version !== this.reviewQueueLoadVersion) return;
        this.reviewQueue.set(queue.map(({ lineId, meanConfidence, emptyOutput }) => ({ lineId, meanConfidence, emptyOutput })));
        this.reviewQueueCompleteness.set('complete');
        if (open) this.showAllReviewCandidates.set(true);
      },
      error: () => {
        if (open && version === this.reviewQueueLoadVersion) this.reviewQueueCompleteness.set('failed');
      },
    });
  }

  protected readonly lineIdsByIndex = signal<string[]>([]);
  private readonly displayedLineIds = computed(() => this.exportData()?.rows?.map(row => row.lineId) ?? this.lineIdsByIndex());
  private readonly lineOrientations = signal(new Map<string, { direction: string | null; script: string | null }>());

  protected lineDirection(index: number): string | null {
    return this.lineOrientations().get(this.displayedLineIds()[index])?.direction ?? null;
  }

  protected lineScript(index: number): string | null {
    return this.lineOrientations().get(this.displayedLineIds()[index])?.script ?? null;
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
    this.clearNewTestament();
    this.pageImportSource.set(null);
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
    if (!this.workspaceAvailable() || this.batchOpen()) return;
    this.showGeometry.update(v => !v);
  }

  protected canBeginDiplomaticBatch(): boolean {
    return this.workspaceCanEdit() && this.captureIndex() === 0 && this.lineIdsByIndex().length > 0
      && this.captureDisplay()?.recordedChecksumStatus === 'verified';
  }

  protected beginDiplomaticBatch(): void {
    if (!this.canBeginDiplomaticBatch() || this.hasNavigationWork()) return;
    this.batchStart.set(Math.max(1, this.lineIdsByIndex().indexOf(this.editingLineId() ?? '') + 1));
    this.editingLineId.set(null);
    this.showGeometry.set(false);
    this.batchStatus.set('');
    this.batchOpen.set(true);
  }

  protected cancelDiplomaticBatch(): void {
    if (this.workspaceCanEdit() && !this.batchBusy()) {
      this.closeDiplomaticBatch();
      this.batchStatus.set('');
    }
  }

  private closeDiplomaticBatch(): void {
    this.batchDraft.set('');
    this.batchPreview.set(null);
    this.batchFrame = null;
    this.batchOpen.set(false);
  }

  protected updateBatchStart(start: number): void {
    if (!this.workspaceCanEdit() || !this.batchOpen() || this.batchBusy()) return;
    this.batchStart.set(start);
    this.batchPreview.set(null);
    this.batchStatus.set('');
  }

  protected updateBatchDraft(text: string): void {
    if (!this.workspaceCanEdit() || !this.batchOpen() || this.batchBusy()) return;
    this.batchDraft.set(text);
    this.batchPreview.set(null);
    this.batchStatus.set('');
  }

  private batchIntent() {
    const scope = this.captureExportIntent();
    const frame = this.captureDisplay();
    if (!scope || !frame || !this.batchOpen() || this.batchBusy() || !this.canBeginDiplomaticBatch()) return null;
    const current = () => scope.current() && this.workspaceCanEdit() && this.batchOpen()
      && this.captureDisplay()?.derivativeId === frame.derivativeId;
    return { ...scope, frame, current, api: this.scope.request(this.baseApi, scope.projectId, current) };
  }

  protected previewBatch(): void {
    const intent = this.batchIntent();
    if (!intent) return;
    const raw = this.batchDraft();
    const start = this.batchStart() - 1;
    const readings = raw.replace(/\r\n/g, '\n').replace(/\n$/, '').split('\n');
    const mounted = this.lineIdsByIndex();
    if (!raw || !Number.isInteger(start) || start < 0 || start + readings.length > mounted.length ||
        readings.length > 64 || readings.some(text => text.length > 4096 || text.includes('\r'))) {
      this.batchStatus.set('Choose a starting line and paste up to 64 readings that fit this page.');
      return;
    }
    this.batchPreview.set(null);
    this.batchStatus.set('Loading current readings…');
    this.batchBusy.set(true);
    intent.api.loadProjectFresh(intent.projectId, intent.credential, intent.surfaceId).pipe(
      timeout(12000),
      map(payload => {
        if (!uniqueWorkspaceProject(payload, intent.projectId)) throw new Error('The current page identity needs confirmation.');
        return previewDiplomaticBatch(payload, intent.frame, mounted, start, readings);
      }),
      finalize(() => this.batchBusy.set(false)),
    ).subscribe({
      next: preview => {
        if (!intent.current()) return;
        this.batchFrame = intent.frame;
        this.batchPreview.set(preview);
        this.batchStatus.set(this.batchChangedCount() ? 'Review the proposed readings before saving.' : 'The pasted readings match the current readings.');
      },
      error: error => {
        if (intent.current()) this.batchStatus.set(error instanceof Error ? error.message : 'Refresh the current page before previewing.');
      },
    });
  }

  protected saveBatch(): void {
    const intent = this.batchIntent();
    const preview = this.batchPreview();
    if (!intent || !preview || this.batchFrame?.derivativeId !== intent.frame.derivativeId || !this.batchChangedCount()) return;
    const rows = preview.rows.map(({ lineId, parentRevisionId, text }) => ({ lineId, parentRevisionId, text }));
    this.batchBusy.set(true);
    this.batchStatus.set('Saving and checking the current readings…');
    intent.api.appendDiplomaticBatch(intent.projectId, intent.surfaceId, intent.frame.sourceFrameRef,
      intent.frame.observedSourceChecksum.digest, preview.version, rows, this.editorName).pipe(
      timeout(12000),
      catchError(error => error?.name === 'TimeoutError' || error?.status === 0 || error?.status >= 500 ? of(null) : throwError(() => error)),
      switchMap(receipt => intent.api.loadProjectFresh(intent.projectId, intent.credential, intent.surfaceId).pipe(
        timeout(12000),
        map(payload => {
          if (!uniqueWorkspaceProject(payload, intent.projectId)) throw new Error('The current page identity needs confirmation.');
          return confirmDiplomaticBatch(payload, intent.frame, preview, receipt);
        }),
      )),
      finalize(() => this.batchBusy.set(false)),
    ).subscribe({
      next: count => {
        if (!intent.current()) return;
        this.closeDiplomaticBatch();
        this.loadDiplomaticOverview(true);
        this.loadReviewQueue();
        this.reviewStateChanged.emit();
        this.batchStatus.set(`Confirmed ${count} saved diplomatic ${count === 1 ? 'reading' : 'readings'}.`);
      },
      error: error => {
        if (!intent.current()) return;
        this.batchPreview.set(null);
        this.batchStatus.set(error.status === 409 ? 'The page changed. Preview the current readings again.'
          : 'The save outcome requires confirmation. Preview the current readings again.');
      },
    });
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

  protected downloadPageLayout(imageFilename: string, rawModel?: string, requireRegisteredName = false): void {
    const intent = this.captureExportIntent();
    const capture = this.captures()[0];
    if (!intent || !capture?.frameRef || this.captureIndex() !== 0 || this.hasNavigationWork()
        || this.pageLayoutBusy() || !imageFilename.trim() || imageFilename.length > 255) return;
    if (requireRegisteredName && this.registeredPageLayoutFilename() !== imageFilename) return;
    if (rawModel !== undefined && (!this.machinePageImport() || !this.machinePageModels().includes(rawModel))) return;

    const current = () => intent.current() && this.captureIndex() === 0 && this.captures()[0] === capture
      && !this.hasNavigationWork();
    this.exportStatus.set('');
    this.pageLayoutBusy.set(true);
    const request = rawModel === undefined
      ? this.api.standardPageLayout(intent.projectId, intent.surfaceId, capture.id, capture.frameRef, imageFilename,
          intent.credential, requireRegisteredName)
      : this.api.machinePageLayout(intent.projectId, intent.surfaceId, capture.id, capture.frameRef, imageFilename, rawModel, intent.credential);
    request.pipe(finalize(() => this.pageLayoutBusy.set(false))).subscribe({
      next: xml => {
        if (!current()) return;
        const suffix = rawModel === undefined ? '.page.xml' : '.machine.page.xml';
        this.download(`${intent.surfaceId}${suffix}`, xml, 'application/xml');
        this.exportStatus.set(rawModel === undefined ? 'PAGE layout ready. Check your browser’s downloads.'
          : 'Machine PAGE ready. Check your browser’s downloads.');
      },
      error: error => {
        if (!current()) return;
        if (requireRegisteredName && error.status === 412) {
          this.registeredPageLayoutFilename.set(null);
          this.exportStatus.set('The registered image name changed. Use the receiving image name for PAGE export.');
          return;
        }
        this.exportStatus.set(error.status === 400 ? 'Enter the registered image filename without a directory.'
          : rawModel === undefined ? 'PAGE layout export failed. Check that the saved layout uses the primary source image.'
            : 'Machine PAGE export failed. Check that the imported PAGE geometry and the selected model readings are still available.');
      },
    });
  }

  protected uploadPageXml(file: File | null): void {
    const intent = this.captureExportIntent();
    const display = this.captureDisplay();
    if (!file || !intent || !display || !this.workspaceCanEdit() || !this.pageImportFilename() || this.layoutDetectionBusy()
        || this.hasNavigationWork() || this.columnGutterDraft()) return;
    if (file.size === 0 || file.size > 2 * 1024 * 1024) {
      this.exportStatus.set('Choose a nonempty PAGE XML file up to 2 MiB.');
      return;
    }

    const current = () => intent.current() && this.workspaceCanEdit() && this.captureIndex() === 0
      && this.captureDisplay() === display;
    const scoped = this.scope.request(this.baseApi, intent.projectId, current);
    this.pageImportBusy.set(true);
    this.pageImportIssues.set([]);
    this.exportStatus.set('Attaching PAGE XML…');
    const unconfirmed = 'Reload the page to verify whether PAGE was attached.';
    scoped.uploadCapturePage(display, file).pipe(
      map(receipt => ({ receipt, recovered: false })),
      catchError(error => {
        if (error.status !== 0) return throwError(() => error);
        return defer(() => this.pageAttachmentSha256(file)).pipe(switchMap(attachmentSha256 => {
          if (!current()) return EMPTY;
          const confirmation = attachmentSha256
            ? scoped.confirmCapturePage(display, file.name, attachmentSha256).pipe(
                map(receipt => receipt?.attachmentSha256 === attachmentSha256 ? receipt : null))
            : of(null);
          return confirmation.pipe(map(receipt => ({ receipt, recovered: true })));
        }));
      }),
      switchMap(({ receipt, recovered }) => {
        if (!current()) return EMPTY;
        if (!receipt || receipt.surfaceId !== intent.surfaceId || receipt.captureId !== display.captureId
            || receipt.frameRef !== display.sourceFrameRef || !Number.isSafeInteger(receipt.version)
            || !Number.isSafeInteger(receipt.lineCount) || receipt.lineCount < 1
            || !Number.isSafeInteger(receipt.regionCount) || receipt.regionCount < 1
            || !/^[0-9a-f]{64}$/.test(receipt.attachmentSha256) || !Array.isArray(receipt.issues)) {
          this.exportStatus.set(recovered && !receipt ? unconfirmed + ' If the page is still blank, try again.' : unconfirmed);
          return EMPTY;
        }
        const overview = scoped.diplomaticExport(intent.projectId, intent.surfaceId, intent.credential);
        const project = scoped.loadProjectFresh(intent.projectId, intent.credential);
        const confirmed = recovered
          ? overview.pipe(switchMap(data => project.pipe(map(project => ({ data, project })))))
          : forkJoin({ project, data: overview });
        return confirmed.pipe(map(value => ({ receipt, recovered, ...value })));
      }),
      finalize(() => this.pageImportBusy.set(false)),
    ).subscribe({
      next: ({ receipt, recovered, data, project }) => {
        if (!current()) return;
        const owner = uniqueWorkspaceProject(project, intent.projectId) && project.version !== undefined
          && (recovered ? project.version === receipt.version : project.version >= receipt.version)
          ? project.objects.find(object => object.id === receipt.objectId) : undefined;
        const surface = owner?.surfaces[0];
        const exactIds = new Set(data.rows?.map(row => row.lineId));
        if (owner?.metadata?.['page:sourceSha256'] !== receipt.attachmentSha256 || !surface || surface.id !== intent.surfaceId
            || surface.captures[0]?.id !== display.captureId || surface.captures[0]?.frame?.imageRef !== display.sourceFrameRef
            || surface.lines.length !== receipt.lineCount || surface.regions.length !== receipt.regionCount
            || data.rows?.length !== receipt.lineCount || exactIds.size !== receipt.lineCount
            || surface.lines.some(line => !exactIds.has(line.id) || line.frameRef !== display.sourceFrameRef)) {
          this.exportStatus.set(unconfirmed);
          return;
        }
        this.setLayoutLines(surface);
        this.setMachinePageContext(project, surface.id);
        this.diplomaticLoadVersion++;
        this.exportData.set(data);
        this.totalScalars.set(scalarCount(data.text));
        this.geometryEditor()?.refreshAfterLayout();
        this.clearFusedReview();
        this.pageImportIssues.set(receipt.issues);
        this.exportStatus.set(`Attached ${receipt.lineCount} lines from PAGE.`);
        this.pageLayoutAttached.emit({ project, objectId: receipt.objectId, surfaceId: intent.surfaceId,
          captureId: display.captureId, frameRef: display.sourceFrameRef });
        if (surface.revisions?.some(revision => revision.layer === 'l0RawRecognition' && revision.author.isModel)) {
          this.reviewQueueCompleteness.set('preview');
          this.loadReviewQueue(false, scoped);
        }
      },
      error: error => {
        if (!current()) return;
        this.exportStatus.set(error.status === 413 ? 'Choose a PAGE XML file up to 2 MiB.'
          : error.error?.message || unconfirmed);
      },
    });
  }

  private async pageAttachmentSha256(file: File): Promise<string | null> {
    try {
      const bytes = new Uint8Array(await file.arrayBuffer());
      // The upload reader strips a leading UTF-8 BOM before storing the attachment.
      const start = bytes[0] === 0xef && bytes[1] === 0xbb && bytes[2] === 0xbf ? 3 : 0;
      const digest = await globalThis.crypto.subtle.digest('SHA-256', bytes.subarray(start));
      return Array.from(new Uint8Array(digest), value => value.toString(16).padStart(2, '0')).join('');
    } catch { return null; }
  }

  protected refreshMachinePageModels(event: Event): void {
    if (!(event.currentTarget as HTMLDetailsElement).open || this.captureIndex() !== 0) return;
    const intent = this.captureExportIntent();
    if (!intent) return;
    this.api.loadProjectFresh(intent.projectId, intent.credential).subscribe({
      next: project => {
        if (intent.current() && uniqueWorkspaceProject(project, intent.projectId)) this.setMachinePageContext(project, intent.surfaceId);
      },
      error: () => { if (intent.current()) this.exportStatus.set('Stored machine models could not be refreshed.'); },
    });
  }

  private setMachinePageContext(project: ProjectPayload, surfaceId: string): void {
    const owner = project.objects.find(object => object.surfaces.some(surface => surface.id === surfaceId));
    const surface = owner?.surfaces.find(item => item.id === surfaceId);
    const imported = !!owner?.metadata?.['page:sourceSha256'];
    this.machinePageImport.set(imported);
    const lines = new Set(surface?.lines.map(line => line.id));
    const models = imported ? (surface?.revisions ?? []).filter(revision => revision.layer === 'l0RawRecognition'
      && revision.author.isModel && lines.has(revision.scopeId)).map(revision => revision.author.modelIdentity)
      .filter((identity): identity is string => !!identity) : [];
    this.machinePageModels.set([...new Set(models)].sort());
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

  protected compareColumnLayouts(): void {
    const intent = this.captureExportIntent();
    const display = this.captureDisplay();
    if (!intent || !display || this.captureIndex() !== 0 || this.lineIdsByIndex().length !== 0
        || !this.workspaceCanEdit() || this.layoutDetectionBusy() || this.hasNavigationWork() || this.columnGutterDraft()) return;
    const current = () => intent.current() && this.workspaceCanEdit() && this.captureDisplay() === display;
    const request = (mode: ColumnPreviewMode, label: string) => this.scope.request(this.baseApi, intent.projectId, current)
      .detectLayout(intent.surfaceId, { mode, frameRef: display.sourceFrameRef, preview: true }, intent.credential)
      .pipe(map(result => {
        const polygons = result.previewPolygons;
        if (!polygons || polygons.length !== result.lineCount || result.surfaceId !== intent.surfaceId
            || result.frameRef !== display.sourceFrameRef)
          throw new Error('The layout preview did not match this capture.');
        return { mode, label, polygons };
      }));
    this.profilePreview.set(null);
    this.layoutDetectionBusy.set(true);
    this.columnPreviewStatus.set('Preparing both column layouts…');
    forkJoin([request('automatic-columns', 'Original contrast'), request('contrast-columns', 'Improved contrast')])
      .pipe(finalize(() => this.layoutDetectionBusy.set(false)))
      .subscribe({
        next: values => {
          if (!current()) return;
          this.columnPreviews.set({ display, values });
          this.columnPreviewMode.set(values[0].polygons.length ? 'automatic-columns' : 'contrast-columns');
          this.columnPreviewStatus.set('');
        },
        error: error => {
          if (current()) this.columnPreviewStatus.set(error.error?.message || error.message || 'Could not prepare layout previews.');
        },
      });
  }

  protected selectColumnPreview(mode: string): void {
    if (mode === 'automatic-columns' || mode === 'contrast-columns') this.columnPreviewMode.set(mode);
  }

  protected closeColumnPreviews(): void {
    this.columnPreviews.set(null);
    this.columnPreviewStatus.set('');
  }

  private resetLayoutProfiles(): void {
    this.layoutProfiles.set(null);
    this.layoutProfileName.set('');
    this.profilePreview.set(null);
    this.layoutProfileStatus.set('');
  }

  protected loadLayoutProfiles(): void {
    const intent = this.captureExportIntent();
    const display = this.captureDisplay();
    if (!intent || !display || this.captureIndex() !== 0 || !this.workspaceCanEdit() || this.loadingLayoutProfiles()) return;
    const current = () => intent.current() && this.captureDisplay() === display && this.captureIndex() === 0
      && this.workspaceCanEdit();
    this.resetLayoutProfiles();
    this.loadingLayoutProfiles.set(true);
    this.scope.request(this.baseApi, intent.projectId, current)
      .listLayoutProfiles(intent.projectId, intent.surfaceId, intent.credential)
      .pipe(timeout(15000), finalize(() => this.loadingLayoutProfiles.set(false)))
      .subscribe({
        next: options => {
          if (!current()) return;
          this.layoutProfiles.set({ display, options });
          if (!options.length) this.layoutProfileStatus.set('No layout profiles are installed for this page type.');
        },
        error: error => {
          if (current()) this.layoutProfileStatus.set(error.error?.message || 'Could not load layout profiles.');
        },
      });
  }

  protected selectLayoutProfile(name: string): void {
    this.profilePreview.set(null);
    this.layoutProfileStatus.set('');
    this.layoutProfileName.set(this.currentLayoutProfiles().some(profile => profile.name === name) ? name : '');
  }

  protected previewLayoutProfile(): void {
    const intent = this.captureExportIntent();
    const display = this.captureDisplay();
    const profile = this.currentLayoutProfiles().find(choice => choice.name === this.layoutProfileName());
    if (!intent || !display || !profile || this.layoutDetectionBusy() || this.hasNavigationWork()
        || this.lineIdsByIndex().length) return;
    const current = () => intent.current() && this.captureDisplay() === display && this.workspaceCanEdit()
      && this.currentLayoutProfiles().includes(profile) && this.layoutProfileName() === profile.name
      && this.lineIdsByIndex().length === 0;
    this.closeColumnPreviews();
    this.profilePreview.set(null);
    this.layoutProfileStatus.set('Preparing layout preview…');
    this.layoutDetectionBusy.set(true);
    this.scope.request(this.baseApi, intent.projectId, current)
      .detectLayout(intent.surfaceId, {
        frameRef: display.sourceFrameRef, profile: { ...profile, sourceSha256: display.observedSourceChecksum.digest }, preview: true,
      }, intent.credential)
      .pipe(finalize(() => this.layoutDetectionBusy.set(false)))
      .subscribe({
        next: response => {
          if (!current()) return;
          const polygons = response.previewPolygons;
          const digest = response.layoutPreviewSha256;
          if (response.surfaceId !== intent.surfaceId || response.frameRef !== display.sourceFrameRef
              || response.layoutProfile?.name !== profile.name || response.layoutProfile.version !== profile.version
              || !digest || !/^[0-9a-f]{64}$/.test(digest)
              || !Array.isArray(polygons) || response.lineCount !== polygons.length
              || polygons.some(polygon => !Array.isArray(polygon) || polygon.length < 3
                || polygon.some(point => !Number.isFinite(point.x) || !Number.isFinite(point.y)))) {
            this.layoutProfileStatus.set('Could not verify the layout preview for this image.');
          } else if (polygons.length === 0) {
            this.layoutProfileStatus.set('This profile found no lines on the page.');
          } else {
            this.profilePreview.set({ display, profile, digest, polygons });
            this.layoutProfileStatus.set('');
          }
        },
        error: error => {
          if (current()) this.layoutProfileStatus.set(error.error?.message || 'Could not prepare the layout preview.');
        },
      });
  }

  protected detectLayout(mode?: LayoutDetectionOptions['mode'] | 'supplied-gutter', profile?: LayoutProfile): void {
    const intent = this.captureExportIntent();
    const frame = this.captureDisplay()?.sourceFrameRef;
    if (!intent || !this.workspaceCanEdit() || this.layoutDetectionBusy() || this.hasNavigationWork()) return;
    const preview = profile ? this.currentProfilePreview() : null;
    if (profile && (!preview || preview.profile !== profile || !frame)) return;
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
    if (profile && frame && preview) options = { frameRef: frame, profile: {
      ...profile, sourceSha256: preview.display.observedSourceChecksum.digest, previewSha256: preview.digest,
    } };
    const current = () => intent.current() && (!options || frame === this.captureDisplay()?.sourceFrameRef);
    this.closeColumnPreviews();
    this.profilePreview.set(null);
    this.layoutDetectionBusy.set(true);
    this.exportStatus.set('');
    this.scope.request(this.baseApi, intent.projectId, current).detectLayout(intent.surfaceId, options, intent.credential).pipe(
      switchMap(result => current() ? forkJoin({
        data: this.api.diplomaticExport(intent.projectId, intent.surfaceId, intent.credential),
        project: this.api.loadProjectFresh(intent.projectId, intent.credential, intent.surfaceId),
      }).pipe(map(refreshed => ({ result, ...refreshed }))) : EMPTY),
      finalize(() => this.layoutDetectionBusy.set(false)),
    ).subscribe({
      next: ({ result, data, project }) => {
        if (!current()) return;
        if (profile && (result.layoutProfile?.name !== profile.name || result.layoutProfile.version !== profile.version
            || result.frameRef !== frame || result.layoutPreviewSha256 !== preview?.digest)) {
          this.exportStatus.set('Reload the page to verify the saved profile layout.');
          return;
        }
        const surface = uniqueWorkspaceProject(project, intent.projectId) ? project.objects
          .flatMap(object => object.surfaces).find(item => item.id === intent.surfaceId) : undefined;
        if (!surface) {
          this.exportStatus.set('Reload the page to verify the saved layout.');
          return;
        }
        this.setLayoutLines(surface);
        this.registeredPageLayoutFilename.set(project.registeredPageLayoutFilename ?? null);
        this.diplomaticLoadVersion++;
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
          : mode === 'automatic-columns' || mode === 'contrast-columns' ? 'Could not separate columns. Place the gutters or try ordinary layout detection.'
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
    const rows = this.exportData()?.rows;
    if (rows) return rows.map(row => row.text);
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
    this.clearNewTestament();
    this.savedGntReference.set(null);
    this.newTestamentSaving.set(false);
    this.resetNewTestamentReference();
    if (state.status !== 'active') {
      this.identityReady.set(false); this.descendantAccess.refresh();
      this.sessionId = null; this.sessionNode.set(''); this.recognizeBusy.set(false);
      this.untranscribedReviewOnly.set(false);
      this.followRankedReview.set(false);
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

  private loadDiplomaticOverview(refresh = false): void {
    if (refresh && this.newTestamentReading() === 'diplomatic') this.clearNewTestament();
    const version = ++this.diplomaticLoadVersion;
    const current = () => !this.destroyed && version === this.diplomaticLoadVersion;
    this.api.diplomaticExport(this.projectId(), this.surfaceId()).subscribe({
      next: data => {
        if (!current() || (refresh && !data.rows)) return;
        this.exportData.set(data);
        this.totalScalars.set(scalarCount(data.text));
      },
      error: () => {
        if (current() && !refresh) this.exportData.set({ text: '', lossReport: { format: 'unavailable', contractVersion: '-', entries: [] } });
      },
    });
  }

  private loadSurface(): void {
    if (!this.scope.active() || this.identityQuarantined()) return;
    this.clearFusedReview();
    this.loadDiplomaticOverview();
    this.loadReviewQueue();

    this.api.models().subscribe({
      next: (list) => {
        this.models.set(list);
        const ordinary = list.filter(model => !model.trainingReceiptSha256);
        this.selectedModel.set((ordinary.find(model => model.isDefault) ?? ordinary[0])?.name ?? '');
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

    // The scoped response checks collection identity and carries this page's native data.
    this.api.loadProjectFresh(this.projectId(), undefined, this.surfaceId()).subscribe({ next: payload => {
      if (!uniqueWorkspaceProject(payload, this.projectId())) { this.quarantineSurfaceIdentity(); return; }
      const surface = payload.objects
        .flatMap(o => o.surfaces)
        .find(s => s.id === this.surfaceId());
      if (!surface || this.editingLineId() && !surface.lines.some(line => line.id === this.editingLineId())) {
        this.quarantineSurfaceIdentity(); return;
      }
      this.savedGntReference.set(payload.gntReference ?? null);
      this.resetNewTestamentReference();
      this.validatedProject = this.projectId(); this.validatedSurface = this.surfaceId();
      this.setLayoutLines(surface);
      this.registeredPageLayoutFilename.set(payload.registeredPageLayoutFilename ?? null);
      this.setMachinePageContext(payload, surface.id);
      const owner = payload.objects.find(object => object.surfaces.some(item => item.id === surface.id));
      this.pageImportSource.set((owner?.surfaceCount ?? owner?.surfaces.length) === 1 && surface.captures.length === 1
        && surface.lines.length === 0 && (surface.regions?.length ?? 0) === 0 && (surface.revisions?.length ?? 0) === 0
        && !owner?.metadata?.['page:sourceSha256'] ? surface.externalRefs?.['upload:filename'] ?? null : null);
      // Captures (views) are listed; the selected view drives overlays and links.
      const captureList = (surface?.captures ?? []).map(c => ({ id: c.id, imageLocation: c.imageLocation, frameRef: c.frame?.imageRef }));
      this.captures.set(captureList);
      if (this.captureIndex() >= captureList.length) this.captureIndex.set(0);
      this.identityReady.set(true); this.editorMounted.set(true); this.descendantAccess.refresh(); this.scope.present(true);
      const focused = this.focusLineId(); if (focused && !this.editingLineId()) this.selectLineId(focused);
      this.startPresence();

    }, error: error => {
      if (error.status === 409) this.quarantineSurfaceIdentity();
      else {
        this.identityReady.set(false);
        this.descendantAccess.refresh();
        this.scope.concealNow();
      }
    } });
  }

  private quarantineSurfaceIdentity(): void {
    this.identityQuarantined.set(true);
    this.identityReady.set(false);
    this.descendantAccess.refresh();
    this.scope.concealNow();
  }

  private setLayoutLines(surface: ProjectPayload['objects'][number]['surfaces'][number]): void {
    this.clearNewTestament();
    if (surface.lines.length > 0 || (surface.regions?.length ?? 0) > 0) this.pageImportSource.set(null);
    const ordered = orderedSurfaceLines(surface);
    this.lineIdsByIndex.set(ordered.map(({ line }) => line.id));
    this.lineFrames.set(new Map(surface.lines.filter(line => line.frameRef).map(line => [line.id, line.frameRef!])));
    this.lineOrientations.set(new Map(ordered.map(({ line, region }) => [line.id, {
      direction: line.direction ?? region?.direction ?? null,
      script: line.script ?? region?.script ?? null,
    }])));
  }

  protected retryPreview(): void { if (!this.workspaceAvailable()) return; this.previewRetry.update(value => value + 1); }

  protected onPreviewImageFailed(): void {
    if (!this.workspaceAvailable()) return;
    this.clearPreview();
    this.captureStatus.set('The image could not be displayed. Retry or choose a supported capture.');
  }

  private clearPreview(): number {
    const generation = ++this.previewGeneration;
    this.closeColumnPreviews();
    this.resetLayoutProfiles();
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
    this.clearNewTestament();
    this.resetNewTestamentReference();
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
    const id = this.displayedLineIds()[lineIndex];
    if (id === undefined || lineIndex >= lines.length) return;
    let start = 0;
    for (let i = 0; i < lineIndex; i++) start += scalarCount(lines[i]) + 1; // +1 for the newline
    this.selectedStart.set(start);
    this.selectedEnd.set(start + scalarCount(lines[lineIndex]));
    this.selectLineId(id);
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
