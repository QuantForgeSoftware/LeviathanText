/**
 * Line editor (todo Phase 2): polytonic editing with grapheme-safe input, uncertainty
 * and gap annotation tools, and revision-based undo (every edit creates a revision;
 * undo restores the previous revision's text as a NEW revision — history is never
 * deleted). The L2 layer is written separately from L1; the surface view shows both.
 */
import { Component, computed, input, output, signal, SimpleChanges, Inject, Optional, effect, inject, ElementRef, Injector, afterNextRender } from '@angular/core';
import { catchError, EMPTY, filter, MonoTypeOperatorFunction, Subject, Subscription, take, takeUntil, throwError } from 'rxjs';
import { ApiClient, AnnotationView, LinePayload, currentDiplomaticReading } from './api-client';
import { applyScalarEdit, confidenceSegments, markSegments, scalarCount, scalarOffsetFromUtf16 } from './text-utils';
import { ProposalPanel, ProposalSavedEvent, type AdvisorySaveEvidence, type AdvisorySaveIntent } from './proposal-panel';
import { mergeText } from './text-merge';
import { WORKSPACE_ACCESS, WorkspaceAccess, WorkspaceAccessState, WorkspaceDraftHandle, WorkspaceDraftScope, WorkspaceDraftSnapshot, WorkspaceOpaqueRecord, WorkspaceJson } from './workspace-access-types';
import { WorkspaceDraftLimits, WorkspaceDraftStore, type WorkspaceDraftWitness } from './workspace-draft-store';
import { WorkspaceRecoveryDownload } from './workspace-recovery-download';
import { emptyAnnotationForm, formInteger, MountedAnnotationForm, MountedOrientationForm, readableRevisionInventory, sameAnnotationForm, sameOrientationForm } from './mounted-editor-form';
import { GreekCharacterPalette } from './greek-character-palette';
import type { GreekPaletteEntry } from './greek-palette-preset';

interface ManualWorkflow {
  token: number;
  operation: string;
  phase: 'pending' | 'unknown' | 'partial' | 'link-pending' | 'acknowledged';
  lineId: string;
  surfaceId: string;
  targetLayer: string;
  sourceRevisionId: string | null;
  request: WorkspaceJson;
  followup: WorkspaceJson;
  editorialBase: WorkspaceJson;
  knownRevisionId: string | null;
  knownResultId: string | null;
  linkAttempted: boolean;
  linkAcknowledged: boolean;
}

interface UndoStack {
  text: string;
  revisionId: string | null;
}

const readingSizes = [100, 125, 150, 175, 200];
const readingTypefaces = [
  { id: 'default', label: 'Default' }, { id: 'serif', label: 'Serif' },
  { id: 'sans', label: 'Sans-serif' }, { id: 'mono', label: 'Monospace' },
] as const;
type MappedGreekMode = 'off' | 'draft' | 'save-and-next';

@Component({
  selector: 'app-line-editor',
  standalone: true,
  imports: [ProposalPanel, WorkspaceRecoveryDownload, GreekCharacterPalette],
  template: `
    @if (!workspaceAvailable()) { <p role="status">Editor suspended. Your mounted work is retained.</p> }
    @if (retainedMountedDraft(); as draft) {
      <details data-retained-mounted-draft>
        <summary>{{ draft.submission ? 'Retained L1 submission' : 'Retained local text' }}</summary>
        @if (draft.text !== null) {
          @if (draft.submission) { <p>Current mounted text</p> }
          <pre data-retained-mounted-text>{{ draft.text }}</pre>
        }
        @if (draft.submission; as submission) {
          <p data-retained-submitted-status>{{ submission.acknowledged
            ? 'Save acknowledged. The current line has not been confirmed.' : 'Save outcome unconfirmed.' }}</p>
          <p>Submitted parent <code data-retained-submitted-parent>{{ submission.parentRevisionId ?? 'no saved parent' }}</code></p>
          <p>Submitted text</p>
          <pre data-retained-submitted-text>{{ submission.text }}</pre>
        }
      </details>
    }
    <div data-workspace-line-editor [hidden]="!workspaceAvailable()" [attr.inert]="workspaceAvailable() ? null : ''">
    @if (!workspaceWritable() && !recoveryAdjudicationRequired()) { <p role="status">Read-only access. Your mounted draft is retained.</p> }
    @if (recoveryAdjudicationRequired()) {
      <p role="alert">Local recovery records need review. Their bytes are preserved and new writes are blocked on this line.</p>
    }
    @if (draftPersistenceStatus()) { <p role="status">{{ draftPersistenceStatus() }}</p> }
    @if (draftRecordCount() !== null) {
      <p class="hint">Local recovery last verified {{ draftRecordCount() }} of {{ draftRecordLimit }} records.
        Byte limits and browser quota can prevent saving sooner.</p>
    }
    @if (manualNotice()) {
      <p role="alert">{{ manualNotice() }}
        @if (editorialHistoryUnavailable()) { <button type="button" (click)="reloadEditorialHistory()" [disabled]="!mutationAllowed()">Reload current layers</button> }
      </p>
    }
    @if (unconfirmedWrite()) { <p role="alert">A submitted write has not been confirmed. Your draft and its base are retained; new writes remain blocked pending authoritative reconciliation.</p> }
    @if (unconfirmedAdvisoryIntent(); as intent) {
      <details data-unconfirmed-advisory>
        <summary>Unconfirmed advisory request</summary>
        <p>Proposal <code>{{ intent.proposalId }}</code>, revision <code>{{ intent.body.anchoredRevisionId }}</code>,
          positions {{ intent.body.range.start }}–{{ intent.body.range.end }}</p>
        <p>Submitted {{ intent.body.kind }} text</p>
        <pre data-submitted-advisory>{{ intent.body.alternativeText }}</pre>
      </details>
    }
    @if (loadFailed()) {
      <p role="alert">Could not load this line. <button type="button" (click)="retryLoad()">Retry loading</button></p>
    }
    @if (payload(); as data) {
      <section [style.--line-reading-scale]="readingSize() / 100"
               [attr.data-reading-typeface]="readingTypeface() === 'default' ? null : readingTypeface()">
        <h3>Line <code>{{ data.line }}</code></h3>
        @if (imageUrl()) {
          <figure class="source-excerpt">
            @if (cropUrl(); as source) {
              <div class="source-viewport" #cropViewport role="region" aria-label="Line image scroll area"
                   [class.source-viewport-zoomed]="cropZoom() > 1" [attr.tabindex]="cropZoom() > 1 ? 0 : null">
                <img #cropImage [src]="source" alt="Line source excerpt" [style.width.px]="cropWidth()"
                     (load)="confirmCropImage(source, cropImage)" (error)="rejectCropImage(source)" />
              </div>
              <div class="tools source-zoom" role="group" aria-label="Line image zoom">
                <button type="button" aria-label="Zoom out of line image"
                        [disabled]="!cropReady() || cropZoom() <= 1" (click)="zoomCrop(cropImage, cropViewport, -0.5)">−</button>
                <button type="button" [disabled]="!cropReady() || cropZoom() <= 1" (click)="fitCrop(cropViewport)">Fit line image</button>
                <button type="button" aria-label="Zoom in on line image"
                        [disabled]="!cropReady() || cropZoom() >= 3" (click)="zoomCrop(cropImage, cropViewport, 0.5)">+</button>
                <output class="hint" aria-label="Line image magnification">{{ cropZoom() * 100 }}%</output>
              </div>
            }
            @if (cropStatus()) { <figcaption role="status">{{ cropStatus() }}</figcaption> }
            @if (previewLink() ?? imageUrl()) {
              <figcaption class="hint"><a [href]="previewLink() ?? imageUrl()" target="_blank" rel="noopener">Open capture preview</a></figcaption>
            }
          </figure>
        }

        <label>Diplomatic (L1)
          <input #diplomaticInput [readOnly]="!workspaceWritable()" class="greek" [attr.dir]="direction() === 'rtl' ? 'rtl' : null"
                 [value]="text()" (input)="onEdit($event)" (keydown)="onKeydown($event)"
                 (click)="onCaret($event)" (keyup)="onCaret($event)" (select)="onCaret($event)" spellcheck="false" />
        </label>
        @if (workspaceWritable() && supportsGreekPalette && directGreekKeys()) {
          <div class="tools" role="group" aria-label="Direct Greek mapping keys">
            <button type="button" [attr.aria-pressed]="mappedGreekMode() === 'draft'"
                    (click)="toggleMappedGreekMode('draft', diplomaticInput)">Mapped keys insert into draft</button>
            <button type="button" [attr.aria-pressed]="mappedGreekMode() === 'save-and-next'"
                    (click)="toggleMappedGreekMode('save-and-next', diplomaticInput)">Mapped keys save and advance</button>
          </div>
          @if (mappedGreekMode() !== 'off') {
            <p class="hint" role="status" data-greek-key-mode>Using {{ directGreekKeys() }}
              {{ mappedGreekMode() === 'draft' ? 'inserts into this draft.' : 'saves the changed line and advances.' }} Press Escape to exit.</p>
          }
          @if (mappedGreekNotice()) { <p role="status">{{ mappedGreekNotice() }}</p> }
        }
        @if (workspaceWritable() && supportsGreekPalette) {
          <app-greek-character-palette [customEntries]="customGreekEntries()"
              (customEntriesChange)="setCustomGreekEntries($event)" (characterChosen)="insertGreekCharacter(diplomaticInput, $event)" />
        }
        <details class="reading-appearance">
          <summary>Reading appearance</summary>
          <div class="tools">
            <label>Text size
              <select (change)="changeReadingSize($event)">
                @for (size of readingSizes; track size) { <option [value]="size" [selected]="size === readingSize()">{{ size }}%</option> }
              </select>
            </label>
            <label>Typeface
              <select (change)="changeReadingTypeface($event)">
                @for (typeface of readingTypefaces; track typeface.id) {
                  <option [value]="typeface.id" [selected]="typeface.id === readingTypeface()">{{ typeface.label }}</option>
                }
              </select>
            </label>
          </div>
        </details>
        @if (draftRestored()) {
          <p class="hint">Unsaved draft restored after reload (⌘/Ctrl+S saves, ⌘/Ctrl+Z undoes).</p>
        }
        @if (conflict()) {
          <p class="conflict">
            Your draft needs comparison with the latest saved reading before it can be saved.
            @if (latestUnavailable()) { Latest saved reading could not be loaded. Reload latest before comparing. }
            @else { Latest saved reading: <span class="greek">{{ payload()?.diplomatic ?? '' }}</span> }
            <button type="button" (click)="reloadAfterConflict()">Reload latest</button>
            <button type="button" (click)="keepDraftAfterCompare()" [disabled]="!mutationAllowed() || (savingRevision() || latestUnavailable())">Keep my draft as replacement</button>
            <button type="button" (click)="useLatestSavedText()" [disabled]="!mutationAllowed() || (savingRevision() || latestUnavailable())">Use latest saved text</button>
          </p>
        }
        @if (latestL0(); as l0) {
          <p class="l0" aria-label="model output">
            <span class="hint">L0 raw (may be stale):</span>
            @for (segment of l0Segments(); track $index) {
              <span [class]="segment.level ? 'conf-' + segment.level : ''">{{ segment.text }}</span>
            }
          </p>
        }
        <p class="marked" aria-label="marked text">
          @for (segment of markedSegments(); track $index) {
            <span [class]="segment.kind ? 'mark-' + segment.kind : ''">{{ segment.text }}</span>
          }
        </p>

        <p class="hint">To mark a letter, first save the text, then place the cursor immediately before it and choose <strong>Mark unclear (at caret)</strong>. Gap and word-boundary shortcuts use the same cursor position.</p>
        <div class="tools">
          <button type="button" (click)="markUnclear()" [disabled]="!mutationAllowed() || (conflict() || dirty() || savingRevision() || text().length === 0 || caret() >= scalarTotal())">Mark unclear (at caret)</button>
          <button type="button" (click)="markLost()" [disabled]="!mutationAllowed() || (conflict() || dirty() || savingRevision())">Insert lost gap (position)</button>
          <button type="button" (click)="markWordBoundary()" [disabled]="!mutationAllowed() || (conflict() || dirty() || savingRevision())">Insert word boundary (L2 proposal)</button>
          <span class="hint" role="status">position {{ caret() }} (scalars: {{ scalarTotal() }})</span>
          <button type="button" (click)="copyLatestL0()" [disabled]="!workspaceWritable() || (!latestL0())">Copy latest L0</button>
        </div>

        <div class="tools revision-actions">
          <button type="button" (click)="undo()" [disabled]="!workspaceWritable() || (!canUndo())">Undo</button>
          <button type="button" (click)="save()" [disabled]="!canSaveRevision()">Save revision</button>
          @if (nextLineId()) {
            <button type="button" (click)="save(true)" [disabled]="!canSaveRevision()"
                    aria-keyshortcuts="Control+Enter Meta+Enter">Save and next</button>
            <kbd class="hint" aria-hidden="true">Ctrl/⌘+Enter</kbd>
          }
          <button type="button" (click)="useLatestSavedText()" [disabled]="!mutationAllowed() || (!dirty() || savingRevision() || latestUnavailable())">Discard text draft</button>
          @if (savingRevision()) { <span role="status">Saving; wait for confirmation.</span> }
          @else if (dirty()) { <span role="status">unsaved</span> }
          @else if (!unconfirmedWrite() && !manualWorkflow() && !conflict() && !latestUnavailable()) {
            <span role="status">Text matches the loaded revision.</span>
          }
        </div>

        <fieldset class="orientation">
          <legend>Direction and script</legend>
          <label>Direction
            <select [value]="direction() ?? ''" (change)="onDirection($event)">
              <option value="">inherit / undeclared</option>
              <option value="ltr">left-to-right</option>
              <option value="rtl">right-to-left</option>
              <option value="verticalTopToBottom">vertical, top-to-bottom</option>
              <option value="verticalBottomToTop">vertical, bottom-to-top</option>
            </select>
          </label>
          <label>Script <input [readOnly]="!workspaceWritable()" [value]="script()" (input)="onScript($event)" placeholder="Grek" /></label>
          <button type="button" (click)="applyOrientation()" [disabled]="!mutationAllowed()">Apply orientation</button>
          <span class="hint" role="status">{{ orientationStatus() }}</span>
        </fieldset>

        <fieldset class="annotation-form">
          <legend>Add annotation</legend>
          <p class="hint">For a span, enter Start and End positions: Start includes the character, End stops before the next character. Positions count Unicode characters (scalars), starting at 0; combining marks count separately. For example, Start 0 and End 1 covers the first character. Add a note, then choose <strong>Add</strong>. Save text changes first.</p>
          <label>Kind
            <select [value]="formKind()" (change)="onKind($event)">
              @for (kind of annotationKinds; track kind) { <option [value]="kind">{{ kind }}</option> }
            </select>
          </label>
          <label>Start <input [readOnly]="!workspaceWritable()" type="text" inputmode="numeric" [value]="formStartToken()" (input)="onStart($event)" /></label>
          <label>End <input [readOnly]="!workspaceWritable()" type="text" inputmode="numeric" [value]="formEndToken()" (input)="onEnd($event)" /></label>
          @if (formKind() === 'Lost') {
            <label>Extent
              <select [value]="formGapExtent()" (change)="onGapExtent($event)">
                <option value="Unknown">Unknown</option>
                <option value="Known">Known</option>
                <option value="Estimated">Estimated</option>
              </select>
            </label>
            @if (formGapExtent() === 'Estimated') {
              <label>Estimated scalars
                <input [readOnly]="!workspaceWritable()" type="text" inputmode="numeric" [value]="formEstimatedCountToken()" (input)="onEstimatedCount($event)" />
              </label>
            }
          }
          @if (formKind() === 'AlternativeReading') {
            <label>Alternative <input [readOnly]="!workspaceWritable()" [value]="formAlternative()" (input)="onAlternative($event)" /></label>
          }
          @if (formKind() === 'Abbreviation') {
            <label>Expansion <input [readOnly]="!workspaceWritable()" placeholder="expanded text" [value]="formExpansion()" (input)="onExpansion($event)" /></label>
            <span class="hint">Creates an L2 revision; L1 stays unchanged.</span>
          }
          @if (formKind() === 'DifferentHand' || formKind() === 'CorrectionSequence') {
            <label>Hand label
              <input [readOnly]="!workspaceWritable()" [value]="formHandLabel()" (input)="onHandLabel($event)" placeholder="unattributed or hand ID" />
            </label>
          }
          @if (formKind() === 'CorrectionSequence') {
            <label>Sequence group
              <input [readOnly]="!workspaceWritable()" [value]="formSequenceId()" (input)="onSequenceId($event)" placeholder="e.g. main" />
            </label>
            <label>Sequence index
              <input [readOnly]="!workspaceWritable()" type="text" inputmode="numeric" [value]="formSequenceIndexToken()" (input)="onSequenceIndex($event)" />
            </label>
            <label>Order basis
              <select [value]="formOrderBasis()" (change)="onOrderBasis($event)">
                <option value="Unknown">unknown</option>
                <option value="Explicit">explicit</option>
                <option value="Inferred">inferred</option>
              </select>
            </label>
          }
          <label>Note <input [readOnly]="!workspaceWritable()" [value]="formDescription()" (input)="onDescription($event)" /></label>
          <button type="button" (click)="addAnnotation()" [disabled]="!mutationAllowed() || (!canAnnotate())">Add</button>
        </fieldset>
        @if (hasUnsubmittedFormWork()) {
          <p class="hint" role="status">Form changes are retained only in this open editor. Only unsent edits can be added, applied or discarded; pending results remain unresolved.</p>
          <button type="button" (click)="discardUnsubmittedForms()" [disabled]="!canDiscardUnsubmittedForms()">Discard unsubmitted form edits</button>
        }
        @if (annotationSourceChanged()) {
          @if (knownEmptyAnnotationSource()) {
            <p role="status">This line has no saved Diplomatic (L1) reading. Save a reading before adding an annotation, or discard only the unsent form edits to leave. Form changes remain only in this open editor.</p>
          } @else {
            <p role="status">The annotation form belongs to an older or unknown saved reading. Its fields remain only in this open editor; discard and re-enter them against the current reading before adding.</p>
          }
        }
        @if (!annotationNumbersValid()) {
          <p role="status">Annotation positions and counts need whole numbers in their allowed ranges. Entries are retained only in this open editor.</p>
        }

        <details>
          <summary>History ({{ history().length }})</summary>
          <ul>
            @for (rev of history(); track rev.id) {
              <li><code>{{ rev.id }}</code> {{ rev.author }}: {{ rev.text }}</li>
            }
          </ul>
        </details>

        <details open>
          <summary>Annotations ({{ annotations().length }})</summary>
          <ul>
            @for (annotation of annotations(); track annotation.id) {
              <li>
                <b>{{ annotation.kind }}</b>
                [{{ annotation.range.start }}, {{ annotation.range.end }})
                @if (annotation.handLabel) { — hand/sequence: {{ annotation.handLabel }} }
                @if (annotation.description) { — {{ annotation.description }} }
                @if (annotation.alternativeText) {
                  — alt: {{ annotation.alternativeText }}
                  @if (!isAdvisory(annotation) && isCurrentAnnotation(annotation)) {
                    <button type="button" (click)="acceptAlternative(annotation)" [disabled]="!mutationAllowed()">Accept as L2</button>
                  }
                }
                @if (annotation.expansionText) {
                  — expansion: {{ annotation.expansionText }}
                }
                @if (annotation.sequenceId || annotation.sequenceIndex !== undefined) {
                  — sequence: {{ annotation.sequenceId || 'ungrouped' }} / {{ annotation.sequenceIndex ?? '?' }} ({{ annotation.orderBasis || 'unknown' }})
                }
                <button type="button" (click)="retractAnnotation(annotation)" [disabled]="!mutationAllowed()">Retract</button>
              </li>
            } @empty {
              <li>No annotations on this line.</li>
            }
          </ul>
        </details>

        @if (correctionEvents().length > 0) {
          <details open>
            <summary>Correction sequence ({{ correctionEvents().length }})</summary>
            <div class="tools">
              <button type="button" (click)="stepCorrection(-1)" [disabled]="selectedCorrection() <= 0">Previous</button>
              <button type="button" (click)="stepCorrection(1)" [disabled]="selectedCorrection() >= correctionEvents().length - 1">Next</button>
            </div>
            <ol>
              @for (event of correctionEvents(); track event.annotation.id; let i = $index) {
                <li [class.selected]="selectedCorrection() === i">
                  <button type="button" (click)="selectCorrection(i)">{{ event.label }}</button>
                  <span>[{{ event.annotation.range.start }}, {{ event.annotation.range.end }})</span>
                  @if (event.annotation.handLabel) { — hand: {{ event.annotation.handLabel }} }
                  @if (event.annotation.description) { — {{ event.annotation.description }} }
                </li>
              }
            </ol>
            @if (selectedCorrectionEvent(); as event) {
              <p class="hint">Selected intervention spans scalars {{ event.annotation.range.start }}–{{ event.annotation.range.end }}. No text is reconstructed from the sequence.</p>
            }
          </details>
        }

        <details open>
          <summary>Reviews ({{ reviews().length }})</summary>
          <ul>
            @for (review of reviews(); track review.id) {
              <li>
                <b>{{ review.outcome }}</b> · {{ review.reviewer }}
                @if (review.note) { — {{ review.note }} }
              </li>
            } @empty {
              <li>No reviews yet (double review: one accept/dispute per reviewer).</li>
            }
          </ul>
          @if (!workspaceCanReview()) { <p class="hint">Review decisions require a reviewer account. You can continue reading or ask your project owner for a review.</p> }
          <div class="tools">
            <button type="button" (click)="recordReview('accept')" [disabled]="!workspaceCanReview() || !mutationAllowed() || (!currentRevision() || dirty() || savingRevision() || conflict())">Accept</button>
            <button type="button" (click)="recordReview('dispute')" [disabled]="!workspaceCanReview() || !mutationAllowed() || (!currentRevision() || dirty() || savingRevision() || conflict())">Dispute</button>
            <button type="button" (click)="recordReview('correct')" [disabled]="!workspaceCanReview() || !mutationAllowed() || (!currentRevision() || savingRevision() || conflict())">Correct with current text</button>
            <span class="hint">reviewer: {{ authorId() }}</span>
          </div>
        </details>

        @if (proposalRevision() || latestL0()) {
          <app-proposal-panel
            [writeBlocked]="proposalWriteBlocked"
            [savePreflight]="proposalSavePreflight"
            [scopeFenced]="scopeQuarantined()"
            [lineId]="data.line"
            [revisionId]="proposalRevision()?.id ?? ''"
            [diplomaticAvailable]="proposalRevision() !== null"
            [rawRevision]="latestL0()"
            [rangeStart]="0"
            [rangeEnd]="scalarCountOf(proposalRevision()?.text ?? '')"
            (advisorySaveEvidence)="onAdvisorySaveEvidence($event)"
            (saved)="onProposalSaved($event)" (mutationPending)="proposalMutationPending.set($event)" />
        }
      </section>
    } @else {
      <p>Editor offline.</p>
    }
    <app-workspace-recovery-download [lineId]="lineId()" [surfaceId]="surfaceId()" />
    </div>
  `,
  styles: [`
    .greek, .marked { font-size: calc(1.3rem * var(--line-reading-scale)); }
    input.greek { width: 24rem; }
    .marked { line-height: 1.6; overflow-wrap: anywhere; }
    .mark-unclear { text-decoration: underline dotted #b36b00; background: rgba(255, 200, 0, 0.12); }
    .mark-lost { outline: 1px dashed #a33; background: rgba(255, 0, 0, 0.08); }
    .mark-supplied { color: #345; font-style: italic; text-decoration: overline; }
    .mark-alternative { text-decoration: underline double #47a; }
    .mark-erased { text-decoration: line-through #888; }
    .l0 { font-size: calc(1.15rem * var(--line-reading-scale)); line-height: 1.5; overflow-wrap: anywhere; }
    [data-reading-typeface='serif'] { --line-reading-font: Georgia, 'Times New Roman', serif; }
    [data-reading-typeface='sans'] { --line-reading-font: 'Helvetica Neue', 'Segoe UI', system-ui, sans-serif; }
    [data-reading-typeface='mono'] { --line-reading-font: Menlo, Consolas, ui-monospace, monospace; }
    [data-reading-typeface] :is(.greek, .marked, .l0) { font-family: var(--line-reading-font); }
    .reading-appearance { width: fit-content; max-width: 100%; box-sizing: border-box; }
    .conf-high { color: #2f6f3e; }
    .conf-medium { color: #9a6a00; }
    .conf-low { color: #b3261e; background: rgba(179, 38, 30, 0.08); }
    .tools { margin-top: 0.4rem; display: flex; gap: 0.5rem; align-items: center; }
    .revision-actions { flex-wrap: wrap; }
    .orientation { margin-top: 0.5rem; display: flex; gap: 0.5rem; align-items: center; flex-wrap: wrap; }
    .hint { color: #667; font-size: 0.85rem; }
    .conflict { background: #fff4d6; padding: 0.4rem; }
    .source-excerpt { margin: 0.4rem 0; }
    .source-viewport { overflow: auto; max-width: 100%; max-height: 18rem; }
    .source-viewport img { display: block; max-width: 100%; max-height: 8rem; border: 1px solid #ccd; }
    .source-viewport-zoomed img { max-width: none; max-height: none; height: auto; }
    .source-zoom { flex-wrap: wrap; }
    li.selected { background: #e8f0fe; outline: 1px solid #47a; }
  `],
})
export class LineEditor {
  readonly readingSaved = output<ProposalSavedEvent>();
  readonly diplomaticReconciled = output<string>();
  readonly reviewRecorded = output<string>();
  readonly saveAndAdvanceConfirmed = output<{ lineId: string; nextLineId: string }>();
  lineId = input.required<string>();
  surfaceId = input<string>('');
  nextLineId = input<string | null>(null);
  readonly navigationBlocked = output<boolean>();
  hasNavigationWork(): boolean { return this.dirty() || this.savingRevision() || this.pendingWrite !== null || this.unconfirmedWrite() || this.proposalMutationPending() || this.manualWorkflow() !== null || this.hasUnsubmittedFormWork(); }
  authorId = input.required<string>();
  imageUrl = input<string>('');
  previewLink = input<string | undefined>(undefined);

  protected readonly cropUrl = signal<string | null>(null);
  protected readonly cropStatus = signal('');
  protected readonly cropReady = signal(false);
  private readonly zoomedCrop = signal<{ fitWidth: number; scale: number } | null>(null);
  protected readonly cropZoom = computed(() => this.zoomedCrop()?.scale ?? 1);
  protected readonly cropWidth = computed(() => {
    const view = this.zoomedCrop();
    return view ? view.fitWidth * view.scale : null;
  });
  private cropRequest: Subscription | null = null;
  private cropVersion = 0;
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private nextDiplomaticFocus: string | null = null;
  protected readonly supportsGreekPalette = typeof Intl.Segmenter === 'function';
  protected readonly customGreekEntries = signal<readonly GreekPaletteEntry[]>([]);
  protected readonly directGreekKeys = computed(() => this.customGreekEntries().filter(entry => entry.key.length === 1)
    .map(entry => entry.key).join(', '));
  protected readonly mappedGreekMode = signal<MappedGreekMode>('off');
  protected readonly mappedGreekNotice = signal('');
  protected readonly readingSizes = readingSizes;
  protected readonly readingTypefaces = readingTypefaces;
  protected readonly readingSize = signal(100);
  protected readonly readingTypeface = signal<(typeof readingTypefaces)[number]['id']>('default');
  protected readonly payload = signal<LinePayload | null>(null);
  protected readonly text = signal('');
  protected readonly caret = signal(0);
  protected readonly history = signal<LinePayload['history']>([]);
  protected readonly annotations = signal<AnnotationView[]>([]);
  protected readonly direction = signal<string | null>(null);
  protected readonly script = signal('');
  protected readonly orientationStatus = signal('');
  protected readonly conflict = signal(false);
  protected readonly savingRevision = signal(false);
  protected readonly latestUnavailable = signal(false);
  private readonly diplomaticUnavailable = signal(false);
  protected readonly loadFailed = signal(false);
  private readonly undoStack = signal<UndoStack[]>([]);
  protected readonly proposalMutationPending = signal(false);
  private readonly mountedAdvisorySave = signal<Readonly<{
    scope: Readonly<WorkspaceDraftScope>;
    intent: AdvisorySaveIntent;
    phase: AdvisorySaveEvidence['phase'];
    annotationId: string | null;
  }> | null>(null);
  private readonly lineChanged = new Subject<void>();
  private lineVersion = 0;
  private refreshVersion = 0;
  private annotationVersion = 0;
  private writeVersion = 0;
  private pendingWrite: number | null = null;
  private draftBaseText: string | null = null;
  private draftBaseRevisionId: string | null = null;
  private draftHandle: WorkspaceDraftHandle | undefined;
  private draftWitness: WorkspaceDraftWitness | undefined;
  private draftWitnessChanged = false;
  private readonly draftStore = new WorkspaceDraftStore();
  protected readonly draftPersistenceStatus = signal('');
  protected readonly draftRecordCount = signal<number | null>(null);
  protected readonly draftRecordLimit = WorkspaceDraftLimits.recordsPerScope;
  protected readonly recoveryAdjudicationRequired = signal(false);
  private observedRecoveryScope: WorkspaceDraftScope | null = null;
  private readonly onRecoveryStorage = (event: StorageEvent): void => {
    const scope = this.observedRecoveryScope;
    if (!scope || this.recoveryAdjudicationRequired()
      || !this.draftStore.observesStorageChange(scope, event.storageArea, event.key)) return;
    this.fenceObservedRecovery();
  };
  private fenceObservedRecovery(): void {
    this.clearMappedGreekMode();
    this.recoveryAdjudicationRequired.set(true);
    this.draftRecordCount.set(null);
    this.draftPersistenceStatus.set('');
    this.retainManualOnBoundary();
    if (this.pendingWrite !== null) {
      // Unsubscribing stops stale continuations, not the dispatched server write.
      this.unconfirmedWrite.set(!this.pendingAcknowledged);
      this.latestUnavailable.set(true);
    }
    this.lineVersion++; this.refreshVersion++; this.annotationVersion++;
    this.lineChanged.next();
  }
  protected readonly unconfirmedWrite = signal(false);
  protected readonly scopeQuarantined = signal(false);
  protected readonly manualNotice = signal('');
  protected readonly editorialHistoryUnavailable = signal(false);
  protected readonly manualWorkflow = signal<ManualWorkflow | null>(null);
  private manualVersion = 0;
  private manualRecovery: { scope: WorkspaceDraftScope; base: { text: string; revisionId: string | null } } | null = null;

  protected readonly proposalWriteBlocked = (): boolean => {
    return this.scopeQuarantined() || this.recoveryAdjudicationRequired() || this.diplomaticUnavailable() || this.hasUnsettledWrite();
  };
  private hasUnsettledWrite(): boolean {
    return this.savingRevision() || this.pendingWrite !== null || this.unconfirmedWrite() || this.manualWorkflow() !== null;
  }
  protected readonly proposalSavePreflight = (): boolean => this.draftWritePreflight();

  private draftWritePreflight(): boolean {
    if (!this.observedDraftChange()) return true;
    this.fenceObservedRecovery();
    return false;
  }
  protected mutationAllowed(): boolean {
    return this.workspaceWritable() && !this.proposalWriteBlocked() && !this.proposalMutationPending();
  }

  private draftPersistenceUnverified(): boolean {
    return this.draftWitnessChanged || this.draftPersistenceStatus() !== '';
  }

  protected retainedMountedDraft(): {
    text: string | null;
    submission: { text: string; parentRevisionId: string | null; acknowledged: boolean } | null;
  } | null {
    const original = this.observedRecoveryScope;
    const dirty = this.dirty();
    const submission = this.pendingWrite === null ? null : this.pendingSubmission;
    if (!this.scopeQuarantined() || !original || (!dirty && !submission) || !this.draftPersistenceUnverified() ||
      this.payload()?.line !== original.lineId || this.access?.isActive() !== true) {
      this.presentRetainedDraft(false);
      return null;
    }
    const current = this.draftScope(), intent = this.access.capture();
    const allowed = !!current && intent?.projectId === original.projectId && intent.current() &&
      this.sameDraftScope(current, original);
    this.presentRetainedDraft(allowed);
    return allowed ? {
      text: dirty ? this.text() : null,
      submission: submission ? { ...submission, acknowledged: this.pendingAcknowledged } : null,
    } : null;
  }

  private presentRetainedDraft(visible: boolean): void {
    const node = this.element.nativeElement.querySelector<HTMLElement>('[data-retained-mounted-draft]');
    if (node) { node.hidden = !visible; node.inert = !visible; }
  }

  protected workspaceAvailable(): boolean {
    const active = this.access?.isActive() === true && !this.scopeQuarantined();
    if (!active) this.presentEditor(false);
    return active;
  }
  private presentEditor(active: boolean): void {
    const node = this.element.nativeElement.querySelector<HTMLElement>('[data-workspace-line-editor]');
    if (node) { node.hidden = !active; node.inert = !active; }
  }
  private clearCrop(): void {
    this.cropVersion++;
    const request = this.cropRequest; this.cropRequest = null; request?.unsubscribe();
    this.cropReady.set(false); this.zoomedCrop.set(null);
    const url = this.cropUrl(); this.cropUrl.set(null);
    if (url) URL.revokeObjectURL(url);
  }
  protected confirmCropImage(source: string, image: HTMLImageElement): void {
    if (source === this.cropUrl() && this.workspaceAvailable() && image.naturalWidth > 0) this.cropReady.set(true);
  }
  protected rejectCropImage(source: string): void {
    if (source !== this.cropUrl() || !this.workspaceAvailable()) return;
    this.clearCrop();
    this.cropStatus.set('Line source is unavailable.');
  }
  protected fitCrop(viewport: HTMLElement): void {
    if (!this.workspaceAvailable() || !this.cropReady()) return;
    this.zoomedCrop.set(null);
    viewport.scrollLeft = 0;
    viewport.scrollTop = 0;
  }
  protected zoomCrop(image: HTMLImageElement, viewport: HTMLElement, delta: number): void {
    if (!this.workspaceAvailable() || !this.cropReady() || image.getAttribute('src') !== this.cropUrl()) return;
    const zoom = Math.max(1, Math.min(3, this.cropZoom() + delta));
    if (zoom === 1) { this.fitCrop(viewport); return; }
    const fitWidth = this.zoomedCrop()?.fitWidth ?? image.clientWidth;
    if (fitWidth > 0) this.zoomedCrop.set({ fitWidth, scale: zoom });
  }
  private refreshCrop(): void {
    this.clearCrop();
    if (!this.workspaceAvailable() || !this.imageUrl() || this.payload()?.line !== this.lineId()) return;
    const intent = this.access?.capture(); if (!intent) return;
    const line = this.lineId(), surface = this.surfaceId(), version = this.cropVersion;
    const current = () => version === this.cropVersion && intent.current()
      && line === this.lineId() && surface === this.surfaceId() && this.workspaceAvailable();
    this.cropStatus.set('Loading line source…');
    this.cropRequest = this.api.forWorkspaceRequest(intent).lineCrop(line).subscribe({
      next: blob => {
        if (!current()) return;
        if (blob.size === 0) { this.cropStatus.set('Line source is unavailable.'); return; }
        try {
          const url = URL.createObjectURL(blob);
          if (!current()) { URL.revokeObjectURL(url); return; }
          const old = this.cropUrl(); this.cropUrl.set(url); if (old) URL.revokeObjectURL(old);
          this.cropStatus.set('');
        } catch { if (current()) this.cropStatus.set('Line source is unavailable.'); }
      },
      error: () => { if (current()) this.cropStatus.set('Line source is unavailable.'); },
    });
  }
  private workspaceCanEdit(): boolean {
    return this.workspaceAvailable()
      && ['admin', 'annotator', 'reviewer'].includes(this.access?.state().principal?.role.toLowerCase() ?? '');
  }
  protected workspaceWritable(): boolean {
    return this.workspaceCanEdit() && !this.recoveryAdjudicationRequired() && !this.diplomaticUnavailable();
  }
  protected workspaceCanReview(): boolean {
    return this.workspaceAvailable()
      && ['admin', 'reviewer'].includes(this.access?.state().principal?.role.toLowerCase() ?? '');
  }
  private initialized = false;
  private previouslyActive = false;
  private unsubscribeAccess: (() => void) | null = null;
  private recoveredUnconfirmedWrites: readonly WorkspaceOpaqueRecord[] = [];
  private pendingAcknowledged = false;
  private pendingSubmission: { text: string; parentRevisionId: string | null } | null = null;

  constructor(api: ApiClient, @Optional() @Inject(WORKSPACE_ACCESS) private readonly access: WorkspaceAccess | null) {
    this.api = api;
    effect(() => this.navigationBlocked.emit(this.hasNavigationWork()));
    this.unsubscribeAccess = access?.subscribe(state => this.onWorkspaceAccess(state)) ?? null;
    globalThis.addEventListener('storage', this.onRecoveryStorage);
  }

  private requestApi(): ApiClient | null {
    const intent = this.access?.capture();
    return intent ? this.api.forWorkspaceRequest(intent) : null;
  }

  private onWorkspaceAccess(state: WorkspaceAccessState): void {
    this.presentRetainedDraft(false);
    const active = state.status === 'active' && this.workspaceAvailable();
    if (!active || !['admin', 'annotator', 'reviewer'].includes(state.principal?.role.toLowerCase() ?? '')) {
      this.customGreekEntries.set([]);
      this.clearMappedGreekMode();
    }
    if (!active) {
      this.resetReadingAppearance();
      this.retainUnresolvedAdvisorySave();
      this.draftRecordCount.set(null);
      this.presentEditor(false); this.clearCrop(); this.knownEmptySource.set(false);
      this.lineVersion++; this.refreshVersion++; this.annotationVersion++;
      this.retainManualOnBoundary();
      this.lineChanged.next();
      if (this.pendingWrite !== null) {
        this.unconfirmedWrite.set(!this.pendingAcknowledged);
        this.latestUnavailable.set(true);
      }
    } else if (this.initialized && !this.previouslyActive) {
      this.presentEditor(true);
      if (this.payload()?.line === this.lineId()) this.resumeLine();
      else this.loadLine();
    }
    this.previouslyActive = active;
  }

  private resumeLine(): void {
    if (this.recoveryAdjudicationRequired()) return;
    const request = ++this.refreshVersion;
    this.requestApi()?.lineFresh(this.lineId()).pipe(this.forCurrentLine()).subscribe({
      next: data => {
        if (data.line !== this.lineId() || request !== this.refreshVersion || !this.verifyDiplomaticReading(data)) return;
        if (!this.draftWritePreflight()) return;
        if (this.manualWorkflow()) {
          const workflow = this.manualWorkflow()!;
          if (workflow.phase === 'acknowledged' && this.hasAcknowledgedEditorial(data, workflow)) {
            this.reconcile(data, this.draftBaseText); this.finishManual(workflow.token); this.loadAnnotations();
          } else {
            this.admitFreshPayload(data); this.writeDraft(this.text());
          }
          this.refreshCrop(); return;
        }
        if (this.unconfirmedWrite() || (this.pendingWrite !== null && !this.pendingAcknowledged)) {
          // A fresh read cannot prove an in-flight write rolled back or did not commit.
          this.admitFreshPayload(data);
          this.latestUnavailable.set(false); this.unconfirmedWrite.set(true);
          this.writeDraft(this.text()); this.refreshCrop(); return;
        }
        this.reconcile(data, this.draftBaseText, this.pendingAcknowledged ? this.pendingSubmission?.text : undefined);
        if (this.pendingWrite !== null) this.endWrite(this.pendingWrite);
        this.refreshCrop(); this.loadAnnotations();
      },
      error: () => this.latestUnavailable.set(true),
    });
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['surfaceId']) {
      this.customGreekEntries.set([]);
      this.clearMappedGreekMode();
      this.resetReadingAppearance();
    }
    if (!changes['lineId'] && !changes['surfaceId']) {
      if (changes['imageUrl']) this.refreshCrop();
      return;
    }
    if (this.nextDiplomaticFocus !== this.lineId()) this.nextDiplomaticFocus = null;
    this.presentRetainedDraft(false);
    if (this.scopeQuarantined() || (this.initialized && (this.manualWorkflow() !== null || this.hasUnsubmittedFormWork()
      || this.proposalMutationPending() || this.recoveredUnconfirmedWrites.some(record => record.kind === 'line-editor-manual-workflow')
      || (this.dirty() || this.pendingWrite !== null) && this.draftPersistenceUnverified()
      || this.recoveryAdjudicationRequired() && this.hasNavigationWork()))
      || (this.initialized && changes['surfaceId'] && !changes['lineId'])) {
      // A surface-only change cannot reassign this loaded line or its draft.
      // Keep the old mounted copy and fence ABA completions, including a pending initial read.
      this.clearMappedGreekMode();
      this.scopeQuarantined.set(true); this.retainUnresolvedAdvisorySave();
      this.draftRecordCount.set(null); this.presentEditor(false); this.clearCrop();
      this.lineVersion++; this.refreshVersion++; this.annotationVersion++;
      this.retainManualOnBoundary();
      this.lineChanged.next();
      if (this.pendingWrite !== null) {
        this.unconfirmedWrite.set(!this.pendingAcknowledged); this.latestUnavailable.set(true);
      }
      return;
    }
    if (!changes['lineId']) return;
    this.initialized = true; this.clearCrop();
    this.draftHandle = undefined;
    this.mountedAdvisorySave.set(null);
    this.setDraftWitness(undefined);
    this.draftWitnessChanged = false;
    this.observedRecoveryScope = null;
    this.recoveryAdjudicationRequired.set(false);
    this.draftPersistenceStatus.set('');
    this.recoveredUnconfirmedWrites = [];
    this.lineVersion++;
    this.refreshVersion++;
    this.pendingWrite = null;
    this.draftBaseText = null;
    this.draftBaseRevisionId = null;
    this.pendingAcknowledged = false;
    this.pendingSubmission = null;
    this.unconfirmedWrite.set(false);
    this.lineChanged.next();
    this.savingRevision.set(false);
    this.latestUnavailable.set(false);
    this.diplomaticUnavailable.set(false);
    this.payload.set(null);
    this.history.set([]);
    this.annotations.set([]);
    this.text.set('');
    this.caret.set(0);
    this.direction.set(null);
    this.script.set('');
    this.orientationStatus.set('');
    this.conflict.set(false);
    this.undoStack.set([]);
    this.draftRestored.set(false);
    this.restoreAnnotationForm(emptyAnnotationForm);
    this.annotationBaseline.set({ ...emptyAnnotationForm });
    this.orientationBaseline.set({ direction: null, script: '' });
    this.annotationSourceRevision.set(null); this.annotationSourceFenced.set(false); this.knownEmptySource.set(false);
    this.selectedCorrection.set(0);
    this.loadLine();
  }

  protected retryLoad(): void {
    if (!this.workspaceAvailable()) return;
    if (!this.isLoadedLine()) this.loadLine();
  }

  private loadLine(): void {
    this.loadFailed.set(false);
    this.requestApi()?.lineFresh(this.lineId()).pipe(this.forCurrentLine()).subscribe({
      next: (data) => {
        if (data.line !== this.lineId() || !this.verifyDiplomaticReading(data)) return;
        this.admitFreshPayload(data);
        this.direction.set(data.direction ?? null);
        this.script.set(data.script ?? '');
        this.orientationBaseline.set(this.orientationSnapshot());
        this.annotationSourceRevision.set(this.currentRevisionId());

        // A recovery record carries its ancestor atomically; legacy text needs comparison.
        const draft = this.readDraft();
        const serverText = data.diplomatic ?? '';
        this.draftBaseText = draft === null ? serverText : draft.base;
        this.draftBaseRevisionId = draft === null ? this.currentRevisionId() : draft.baseRevisionId;
        this.text.set(draft?.text ?? serverText);
        this.refreshCrop();
        this.restoreDiplomaticFocus(data.line);
        if (this.unconfirmedWrite()) {
          this.conflict.set(true); this.latestUnavailable.set(false);
          this.draftRestored.set(true);
          // Matching current text is not a receipt for this particular request.
          // Preserve the recorded ancestor and undo until the write is adjudicated.
          return;
        }
        this.reconcile(data, this.draftBaseText);
        this.draftRestored.set(this.text() !== serverText);
        this.loadAnnotations();
      },
      error: () => { this.loadFailed.set(true); },
    });
  }

  retainDiplomaticFocus(nextLineId: string): void {
    const field = this.element.nativeElement.querySelector<HTMLInputElement>('input.greek');
    if (field && field.ownerDocument.activeElement === field) this.nextDiplomaticFocus = nextLineId;
  }

  private restoreDiplomaticFocus(lineId: string): void {
    if (this.nextDiplomaticFocus !== lineId) return;
    this.nextDiplomaticFocus = null;
    const version = this.lineVersion;
    afterNextRender(() => {
      if (version !== this.lineVersion || !this.workspaceWritable() || this.unconfirmedWrite()) return;
      const field = this.element.nativeElement.querySelector<HTMLInputElement>('input.greek');
      if (field?.isConnected && field.ownerDocument.activeElement === field.ownerDocument.body) field.focus();
    }, { injector: this.injector });
  }

  ngOnDestroy(): void {
    globalThis.removeEventListener('storage', this.onRecoveryStorage);
    this.retainManualOnBoundary();
    this.clearCrop();
    this.unsubscribeAccess?.(); this.unsubscribeAccess = null;
    this.lineVersion++;
    this.lineChanged.next();
    this.lineChanged.complete();
  }

  /** Reads and mutation completions belong to the view that initiated them. A server
   * may already have committed a cancelled write; its response must not affect a new line. */
  private forCurrentLine<T>(): MonoTypeOperatorFunction<T> {
    const line = this.lineId();
    const surface = this.surfaceId();
    const version = this.lineVersion;
    const intent = this.access?.capture();
    const current = () => intent?.current() === true && line === this.lineId() && surface === this.surfaceId() && version === this.lineVersion;
    return source => source.pipe(
      takeUntil(this.lineChanged),
      filter(current),
      catchError(error => current() ? throwError(() => error) : EMPTY),
    );
  }

  private isLoadedLine(): boolean { return this.workspaceAvailable() && this.payload()?.line === this.lineId(); }

  protected readonly draftRestored = signal(false);

  protected readonly annotationKinds = [
    'Unclear', 'Illegible', 'Lost', 'SuppliedEditorial', 'AlternativeReading',
    'Erased', 'Added', 'Overwritten', 'DifferentHand', 'CorrectionSequence',
    'GlyphForm', 'Sign', 'UnidentifiedMark', 'UnannotatedRegion', 'Abbreviation', 'WordBoundary',
  ];
  private readonly rawStart = signal('0');
  private readonly rawEnd = signal('0');
  private readonly rawSequenceIndex = signal('');
  private readonly rawEstimatedCount = signal('1');
  protected readonly formKind = signal('Unclear');
  protected readonly formStart = computed(() => formInteger(this.rawStart()) ?? Number.NaN);
  protected readonly formEnd = computed(() => formInteger(this.rawEnd()) ?? Number.NaN);
  protected readonly formDescription = signal('');
  protected readonly formAlternative = signal('');
  protected readonly formHandLabel = signal('');
  protected readonly formExpansion = signal('');
  protected readonly formSequenceId = signal('');
  protected readonly formSequenceIndex = computed(() => this.rawSequenceIndex() === '' ? null : formInteger(this.rawSequenceIndex()));
  protected readonly formOrderBasis = signal('Unknown');
  protected readonly selectedCorrection = signal(0);
  protected readonly formGapExtent = signal('Unknown');
  protected readonly formEstimatedCount = computed(() => formInteger(this.rawEstimatedCount(), 1) ?? Number.NaN);

  private readonly annotationBaseline = signal<MountedAnnotationForm>({ ...emptyAnnotationForm });
  private readonly orientationBaseline = signal<MountedOrientationForm>({ direction: null, script: '' });
  private readonly annotationSourceRevision = signal<string | null>(null);
  private readonly annotationSourceFenced = signal(false);
  private readonly knownEmptySource = signal(false);
  protected readonly readableRevisions = computed(() => readableRevisionInventory(this.payload()?.revisions));

  protected formStartToken(): string { return this.rawStart(); }
  protected formEndToken(): string { return this.rawEnd(); }
  protected formSequenceIndexToken(): string { return this.rawSequenceIndex(); }
  protected formEstimatedCountToken(): string { return this.rawEstimatedCount(); }
  private annotationSnapshot(): MountedAnnotationForm {
    return { kind: this.formKind(), start: this.formStartToken(), end: this.formEndToken(), description: this.formDescription(),
      alternative: this.formAlternative(), expansion: this.formExpansion(), handLabel: this.formHandLabel(), sequenceId: this.formSequenceId(),
      sequenceIndex: this.formSequenceIndexToken(), orderBasis: this.formOrderBasis(), gapExtent: this.formGapExtent(), estimatedCount: this.formEstimatedCountToken() };
  }
  private orientationSnapshot(): MountedOrientationForm { return { direction: this.direction(), script: this.script() }; }
  private annotationFormDirty(): boolean { return !sameAnnotationForm(this.annotationSnapshot(), this.annotationBaseline()); }
  protected hasUnsubmittedFormWork(): boolean {
    return this.annotationFormDirty() || this.annotationSourceFenced() || !sameOrientationForm(this.orientationSnapshot(), this.orientationBaseline());
  }
  private beforeAnnotationEdit(): void {
    if (!this.annotationFormDirty() && !this.annotationSourceFenced()) this.annotationSourceRevision.set(this.currentRevisionId());
  }
  protected annotationSourceChanged(): boolean {
    return this.annotationSourceFenced() || this.annotationFormDirty() && (this.annotationSourceRevision() === null || this.annotationSourceRevision() !== this.currentRevisionId());
  }
  protected annotationNumbersValid(): boolean {
    const start = formInteger(this.formStartToken()), end = formInteger(this.formEndToken());
    return start !== null && end !== null && start <= end && end <= this.scalarTotal()
      && (this.formKind() !== 'CorrectionSequence' || this.formSequenceIndexToken() === '' || formInteger(this.formSequenceIndexToken()) !== null)
      && (this.formKind() !== 'Lost' || this.formGapExtent() !== 'Estimated' || formInteger(this.formEstimatedCountToken(), 1) !== null);
  }
  private restoreAnnotationForm(form: Readonly<MountedAnnotationForm>): void {
    this.formKind.set(form.kind); this.formDescription.set(form.description); this.formAlternative.set(form.alternative);
    this.formExpansion.set(form.expansion); this.formHandLabel.set(form.handLabel); this.formSequenceId.set(form.sequenceId);
    this.formOrderBasis.set(form.orderBasis); this.formGapExtent.set(form.gapExtent);
    this.rawStart.set(form.start);
    this.rawEnd.set(form.end);
    this.rawSequenceIndex.set(form.sequenceIndex);
    this.rawEstimatedCount.set(form.estimatedCount);
  }
  protected knownEmptyAnnotationSource(): boolean { return this.knownEmptySource() && this.currentRevisionId() === null; }
  private verifyDiplomaticReading(data: LinePayload): boolean {
    if (currentDiplomaticReading(data) !== undefined) return true;
    this.diplomaticUnavailable.set(true);
    this.latestUnavailable.set(true);
    if (this.payload() === null) this.loadFailed.set(true);
    else this.conflict.set(true);
    return false;
  }

  /** Every caller admits a fresh, current-intent response. Remember observed
   * source changes synchronously, including unsettled resume branches. */
  private admitFreshPayload(data: LinePayload): void {
    const previousRevision = this.currentRevisionId(), preserveForm = this.annotationFormDirty() || this.annotationSourceFenced();
    this.diplomaticUnavailable.set(false);
    this.payload.set(data); this.history.set([...data.history]);
    const inventory = this.readableRevisions();
    this.knownEmptySource.set((data.diplomatic === null || data.diplomatic === '') && Array.isArray(data.history) && data.history.length === 0
      && inventory !== null && !inventory.some(revision => revision.layer === 'L1Diplomatic' || revision.layer === 'l1Diplomatic'));
    if (preserveForm && (this.annotationSourceRevision() === null || this.annotationSourceRevision() !== this.currentRevisionId())) this.annotationSourceFenced.set(true);
    if (!preserveForm && previousRevision !== this.currentRevisionId()) this.resetOffsets();
  }
  protected canDiscardUnsubmittedForms(): boolean {
    return this.isLoadedLine() && this.workspaceCanEdit() && !this.hasUnsettledWrite()
      && !this.proposalMutationPending() && this.recoveredUnconfirmedWrites.length === 0
      && ((!this.annotationFormDirty() && !this.annotationSourceFenced()) || this.currentRevisionId() !== null || this.knownEmptyAnnotationSource());
  }
  protected discardUnsubmittedForms(): void {
    if (!this.canDiscardUnsubmittedForms()) return;
    const baseline = this.annotationSourceChanged() || this.knownEmptyAnnotationSource() ? { ...emptyAnnotationForm } : this.annotationBaseline();
    this.restoreAnnotationForm(baseline); this.annotationBaseline.set({ ...baseline });
    this.annotationSourceRevision.set(this.currentRevisionId()); this.annotationSourceFenced.set(false);
    const orientation = this.orientationBaseline(); this.direction.set(orientation.direction); this.script.set(orientation.script);
  }
  private acknowledgeAnnotationForm(submitted: MountedAnnotationForm, fields: readonly (keyof MountedAnnotationForm)[]): void {
    const baseline = { ...this.annotationBaseline() }, current = this.annotationSnapshot();
    for (const field of fields) baseline[field] = submitted[field];
    for (const field of ['description', 'alternative', 'expansion'] as const) {
      if (!fields.includes(field)) continue;
      baseline[field] = '';
      if (current[field] === submitted[field]) {
        if (field === 'description') this.formDescription.set('');
        else if (field === 'alternative') this.formAlternative.set('');
        else this.formExpansion.set('');
      }
    }
    this.annotationBaseline.set(baseline);
  }
  protected readonly canAnnotate = computed(() =>
    !this.conflict() && !this.dirty() && !this.savingRevision() && this.manualWorkflow() === null && !this.proposalMutationPending()
      && this.currentRevisionId() !== null && !this.annotationSourceChanged() && this.annotationNumbersValid());

  protected readonly correctionEvents = computed(() => {
    const events = this.annotations()
      .filter(annotation => annotation.kind === 'CorrectionSequence' || annotation.kind === 'correctionSequence')
      .map((annotation, creationIndex) => ({
        annotation,
        creationIndex,
        group: annotation.sequenceId || 'ungrouped',
        index: annotation.sequenceIndex ?? Number.MAX_SAFE_INTEGER,
        label: annotation.sequenceId
          ? `${annotation.sequenceId} / ${annotation.sequenceIndex ?? '?'}`
          : 'ungrouped',
      }));
    return events.sort((a, b) =>
      a.group.localeCompare(b.group)
      || a.index - b.index
      || a.creationIndex - b.creationIndex);
  });

  protected readonly selectedCorrectionEvent = computed(() => {
    const events = this.correctionEvents();
    return events.length === 0 ? null : events[Math.min(this.selectedCorrection(), events.length - 1)];
  });

  protected selectCorrection(index: number): void {
    if (!this.workspaceAvailable()) return;
    this.selectedCorrection.set(index);
  }

  protected stepCorrection(delta: number): void {
    if (!this.workspaceAvailable()) return;
    const next = this.selectedCorrection() + delta;
    if (next >= 0 && next < this.correctionEvents().length) this.selectedCorrection.set(next);
  }

  private readonly api: ApiClient;

  protected onDirection(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.direction() ?? '';
      return;
    }
    const value = (event.target as HTMLSelectElement).value;
    this.direction.set(value || null);
  }

  protected onScript(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.script();
      return;
    }
    this.script.set((event.target as HTMLInputElement).value);
  }

  protected applyOrientation(): void {
    if (!this.mutationAllowed()) return;
    if (!this.isLoadedLine()) return;
    const lineId = this.lineId();
    const submittedDirection = this.direction(), submittedScript = this.script();
    const body = { direction: submittedDirection, script: submittedScript.trim() || null };
    const mutation = this.startManual('orientation', 'L1Diplomatic', body);
    if (!mutation) return;
    mutation.api.setLineOrientation(lineId, body.direction, body.script).pipe(this.forManual(mutation.token)).subscribe({
      next: (result) => {
        if (result?.lineId !== lineId || result.direction !== body.direction || result.script !== body.script) {
          this.failManual(mutation.token, { status: 0 });
          this.orientationStatus.set('orientation save not confirmed');
          return;
        }
        const sameDirection = this.direction() === submittedDirection, sameScript = this.script() === submittedScript;
        if (sameDirection) this.direction.set(result.direction ?? null);
        if (sameScript) this.script.set(result.script ?? '');
        this.orientationBaseline.set({ direction: result.direction ?? null, script: result.script ?? '' });
        this.orientationStatus.set(sameOrientationForm(this.orientationSnapshot(), this.orientationBaseline())
          ? 'orientation saved' : 'submitted orientation saved; newer field edits remain unsaved');
        this.finishManual(mutation.token);
      },
      error: error => { this.failManual(mutation.token, error); this.orientationStatus.set('orientation save not confirmed'); },
    });
  }

  protected onKind(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.formKind();
      return;
    }
    this.beforeAnnotationEdit();
    this.formKind.set((event.target as HTMLSelectElement).value);
  }

  protected onStart(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.formStartToken();
      return;
    }
    this.beforeAnnotationEdit();
    const raw = (event.target as HTMLInputElement).value; this.rawStart.set(raw);
  }

  protected onEnd(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.formEndToken();
      return;
    }
    this.beforeAnnotationEdit();
    const raw = (event.target as HTMLInputElement).value; this.rawEnd.set(raw);
  }

  protected onDescription(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.formDescription();
      return;
    }
    this.beforeAnnotationEdit();
    this.formDescription.set((event.target as HTMLInputElement).value);
  }

  protected onAlternative(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.formAlternative();
      return;
    }
    this.beforeAnnotationEdit();
    this.formAlternative.set((event.target as HTMLInputElement).value);
  }

  protected onHandLabel(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.formHandLabel();
      return;
    }
    this.beforeAnnotationEdit();
    this.formHandLabel.set((event.target as HTMLInputElement).value);
  }

  protected onExpansion(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.formExpansion();
      return;
    }
    this.beforeAnnotationEdit();
    this.formExpansion.set((event.target as HTMLInputElement).value);
  }

  protected onSequenceId(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.formSequenceId();
      return;
    }
    this.beforeAnnotationEdit();
    this.formSequenceId.set((event.target as HTMLInputElement).value);
  }

  protected onSequenceIndex(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.formSequenceIndexToken();
      return;
    }
    this.beforeAnnotationEdit();
    const value = (event.target as HTMLInputElement).value;
    this.rawSequenceIndex.set(value);
  }

  protected onOrderBasis(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.formOrderBasis();
      return;
    }
    this.beforeAnnotationEdit();
    this.formOrderBasis.set((event.target as HTMLSelectElement).value);
  }

  protected onGapExtent(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.formGapExtent();
      return;
    }
    this.beforeAnnotationEdit();
    this.formGapExtent.set((event.target as HTMLSelectElement).value);
  }

  protected onEstimatedCount(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLInputElement).value = this.formEstimatedCountToken();
      return;
    }
    this.beforeAnnotationEdit();
    const raw = (event.target as HTMLInputElement).value; this.rawEstimatedCount.set(raw);
  }

  protected retractAnnotation(annotation: AnnotationView): void {
    if (!this.mutationAllowed()) return;
    if (!this.isLoadedLine()) return;
    const annotationId = annotation.id;
    const reviewer = this.authorId();
    const mutation = this.startManual('annotation-retraction', 'L1Diplomatic', { annotationId, reviewer });
    if (!mutation) return;
    mutation.api.retractAnnotation(annotationId, reviewer).pipe(this.forManual(mutation.token)).subscribe({
      next: result => {
        if (result?.annotationId !== annotationId || typeof result.retractionId !== 'string'
          || !/^ar-[a-f0-9]{12}$/u.test(result.retractionId)) {
          this.failManual(mutation.token, { status: 0 });
          return;
        }
        this.finishManual(mutation.token);
        this.loadAnnotations();
      },
      error: error => this.failManual(mutation.token, error),
    });
  }

  protected isAdvisory(annotation: AnnotationView): boolean {
    return ['Translation', 'translation', 'StructuredExtraction', 'structuredExtraction',
      'LexicalAnnotation', 'lexicalAnnotation', 'MorphologicalAnnotation',
      'morphologicalAnnotation'].includes(annotation.kind);
  }

  protected isCurrentAnnotation(annotation: AnnotationView): boolean {
    const current = this.currentRevision();
    return !this.conflict() && !this.savingRevision() && current !== null && annotation.anchoredRevisionId === current.id
      && this.text() === current.text;
  }

  /** Compose an L2 editorial revision from the current L1 text and an alternative span. */
  protected acceptAlternative(annotation: AnnotationView): void {
    if (!this.mutationAllowed()) return;
    if (this.isAdvisory(annotation) || !this.isCurrentAnnotation(annotation)) return;
    const alternative = annotation.alternativeText;
    if (!alternative || !this.editorialShortcutAllowed()) return;
    // Editorial revisions have their own chain; an L1 parent is invalid for this write.
    const parent = [...(this.readableRevisions() ?? [])].reverse()
      .find(revision => revision.layer === 'L2Editorial' || revision.layer === 'l2Editorial')?.id;
    const composed = applyScalarEdit(this.text(), annotation.range.start, annotation.range.end, alternative);
    // merge=true with a null parent is the server's atomic expected-empty guard.
    // A known parent uses strict append; never merge a span whose offsets we recorded directly.
    const expectEmpty = parent === undefined;
    const mutation = this.startManual('editorial-alternative', 'L2Editorial',
      { text: composed, authorId: this.authorId(), parentRevisionId: parent ?? null, merge: expectEmpty });
    if (!mutation) return;
    mutation.api.appendRevision(this.lineId(), 'L2Editorial', composed, this.authorId(), parent, expectEmpty)
      .pipe(this.forManual(mutation.token)).subscribe({
        next: result => {
          const revisionId = this.confirmEditorialRevision(mutation.token, result);
          if (revisionId !== null) this.acknowledgeEditorial(mutation.token, revisionId);
        },
        error: error => this.failManual(mutation.token, error),
      });
  }

  protected addAnnotation(): void {
    if (!this.mutationAllowed()) return;
    if (!this.isLoadedLine() || !this.canAnnotate()) return;
    const kind = this.formKind();
    if (kind === 'Abbreviation') {
      this.addExpansion();
      return;
    }
    const submittedForm = this.annotationSnapshot();
    const submittedFields: (keyof MountedAnnotationForm)[] = ['kind', 'start', 'end', 'description'];
    if (kind === 'AlternativeReading') submittedFields.push('alternative');
    if (kind === 'DifferentHand' || kind === 'CorrectionSequence') submittedFields.push('handLabel');
    if (kind === 'CorrectionSequence') submittedFields.push('sequenceId', 'sequenceIndex', 'orderBasis');
    if (kind === 'Lost') { submittedFields.push('gapExtent'); if (this.formGapExtent() === 'Estimated') submittedFields.push('estimatedCount'); }
    const body = {
      kind,
      anchoredRevisionId: this.currentRevisionId(),
      range: { start: this.formStart(), end: this.formEnd() },
      description: this.formDescription() || null,
      alternativeText: kind === 'AlternativeReading' ? this.formAlternative() || null : null,
      handLabel: kind === 'DifferentHand' || kind === 'CorrectionSequence' ? this.formHandLabel() || null : null,
      gapExtent: kind === 'Lost' ? this.formGapExtent() : null,
      estimatedScalarCount: kind === 'Lost' && this.formGapExtent() === 'Estimated' ? this.formEstimatedCount() : null,
      sequenceId: kind === 'CorrectionSequence' ? this.formSequenceId() || null : null,
      sequenceIndex: kind === 'CorrectionSequence' ? this.formSequenceIndex() : null,
      orderBasis: kind === 'CorrectionSequence' ? this.formOrderBasis() : null,
    };
    const mutation = this.startManual('annotation-add', 'L1Diplomatic', body);
    if (!mutation) return;
    mutation.api.addAnnotation(this.lineId(), body).pipe(this.forManual(mutation.token)).subscribe({
      next: result => {
        if (this.annotationAcknowledgementId(result, body.anchoredRevisionId) === null) {
          this.failManual(mutation.token, { status: 0 });
          return;
        }
        this.finishManual(mutation.token);
        this.acknowledgeAnnotationForm(submittedForm, submittedFields);
        this.loadAnnotations();
      },
      error: error => this.failManual(mutation.token, error),
    });
  }

  /** Create an L2 expansion revision first, then a reversible L1→L2 annotation link. */
  private addExpansion(): void {
    const submittedForm = this.annotationSnapshot();
    const expansionInput = this.formExpansion();
    const expansion = expansionInput.trim();
    const start = this.formStart(), end = this.formEnd();
    if (!expansion || start >= end || !this.editorialShortcutAllowed()) return;
    const composed = applyScalarEdit(this.text(), start, end, expansion);
    const sourceRevision = this.currentRevisionId();
    const descriptionInput = this.formDescription();
    const description = descriptionInput || null;
    // L2 has its own chain; do not name the L1 revision as its parent.
    const followup = { kind: 'Abbreviation', anchoredRevisionId: sourceRevision, range: { start, end },
      expansionText: expansion, expansionRevisionId: null,
      expansionRange: { start, end: start + scalarCount(expansion) }, description };
    const parent = [...(this.readableRevisions() ?? [])].reverse()
      .find(revision => revision.layer === 'L2Editorial' || revision.layer === 'l2Editorial')?.id;
    const expectEmpty = parent === undefined;
    const mutation = this.startManual('abbreviation-expansion', 'L2Editorial',
      { text: composed, authorId: this.authorId(), parentRevisionId: parent ?? null, merge: expectEmpty }, followup);
    if (!mutation) return;
    mutation.api.appendRevision(this.lineId(), 'L2Editorial', composed, this.authorId(), parent, expectEmpty)
      .pipe(this.forManual(mutation.token)).subscribe({
        next: result => {
          const revisionId = this.confirmEditorialRevision(mutation.token, result);
          if (revisionId === null) return;
          const body = { ...followup, expansionRevisionId: revisionId };
          this.updateManual(mutation.token, { phase: 'partial', knownRevisionId: revisionId, followup: this.jsonSnapshot(body) });
          if (!mutation.current()) { this.retainManualOnBoundary(); return; }
          if (this.observedDraftChange()) {
            this.fenceObservedRecovery();
            return;
          }
          this.updateManual(mutation.token, { phase: 'link-pending', linkAttempted: true });
          if (!mutation.current()) {
            // Preparation can invalidate the captured request before it is sent.
            // Keep the known revision and correct only the mounted link state.
            const workflow = this.manualWorkflow();
            if (workflow?.token === mutation.token)
              this.manualWorkflow.set({ ...workflow, phase: 'partial', linkAttempted: false });
            return;
          }
          if (this.observedDraftChange()) {
            // The revision is acknowledged and the link has not been sent.
            // Any preparatory journal append remains available for recovery.
            this.updateManual(mutation.token, { phase: 'partial', linkAttempted: false });
            this.fenceObservedRecovery();
            return;
          }
          mutation.api.addAnnotation(this.lineId(), body).pipe(this.forManual(mutation.token)).subscribe({
            next: result => {
              const resultId = this.annotationAcknowledgementId(result, body.anchoredRevisionId);
              if (resultId === null) {
                this.failManual(mutation.token, { status: 0 });
                return;
              }
              this.updateManual(mutation.token, { knownResultId: resultId, linkAcknowledged: true });
              this.acknowledgeAnnotationForm(submittedForm, ['kind', 'start', 'end', 'description', 'expansion']);
              this.acknowledgeEditorial(mutation.token, revisionId);
            },
            error: error => this.failManual(mutation.token, error),
          });
        },
        error: error => this.failManual(mutation.token, error),
      });
  }

  protected readonly reviews = computed(() => this.payload()?.reviews ?? []);

  protected recordReview(outcome: 'accept' | 'correct' | 'dispute'): void {
    if (!this.workspaceCanReview() || !this.mutationAllowed()) return;
    if (!this.isLoadedLine() || !this.currentRevision() || this.savingRevision() || this.conflict()
      || (outcome !== 'correct' && this.dirty())) return;
    const submitted = this.text();
    const body = {
      reviewer: this.authorId(),
      outcome,
      correctionText: outcome === 'correct' ? submitted : null,
      revisionId: this.currentRevisionId(),
    };
    const prepared = outcome === 'correct' ? this.prepareDiplomaticWrite(submitted, body.revisionId) : undefined;
    if (prepared === null) return;
    const write = prepared?.write;
    const manual = prepared ? null : this.startManual('review-' + outcome, 'L1Diplomatic', body);
    (prepared?.api ?? manual?.api)?.recordReview(this.lineId(), body).pipe(this.forCurrentLine(),
      filter(() => !manual || this.manualWorkflow()?.token === manual.token), take(1)).subscribe({
      next: result => {
        const expectedOutcome = { accept: 'Accept', dispute: 'Dispute', correct: 'Correct' }[outcome];
        const corrected = result?.correctedRevisionId;
        const correctionMatches = outcome === 'correct'
          ? typeof corrected === 'string' && /^rev-[A-Za-z0-9_.:-]{1,63}$/u.test(corrected) && corrected !== body.revisionId
          : corrected === null;
        if (typeof result?.reviewId !== 'string' || !/^rv-[a-f0-9]{12}$/u.test(result.reviewId)
          || result.outcome !== expectedOutcome || result.revisionId !== body.revisionId || !correctionMatches) {
          if (write !== undefined) this.failWrite(write, { status: 0 });
          else if (manual) this.failManual(manual.token, { status: 0 });
          return;
        }
        if (manual) {
          this.finishManual(manual.token);
          this.reviewRecorded.emit(this.lineId());
        }
        this.refresh(write === undefined ? undefined : { write, submitted });
      },
      error: (error: { status?: number }) => {
        if (write !== undefined) this.failWrite(write, error);
        else if (manual) this.failManual(manual.token, error);
      },
    });
  }

  protected readonly latestL0 = computed(() => {
    const revisions = this.readableRevisions();
    if (revisions === null) return null;
    return [...revisions].reverse().find(r => (r.layer === 'L0RawRecognition' || r.layer === 'l0RawRecognition')) ?? null;
  });

  protected copyLatestL0(): void {
    if (!this.workspaceWritable()) return;
    if (!this.isLoadedLine()) return;
    const l0 = this.latestL0();
    if (!l0) return;
    // Copy only: the model output becomes L1 only after a human saves a revision.
    this.text.set(l0.text);
    this.caret.set(scalarCount(l0.text));
    this.writeDraft(l0.text);
  }

  protected readonly l0Segments = computed(() => {
    const l0 = this.latestL0();
    if (!l0) return [];
    const spans = (l0.graphemeConfidences ?? [])
      .filter(s => typeof s.confidence === 'object' && s.confidence !== null && (s.confidence as { value: number }).value !== undefined
        && !Number.isNaN((s.confidence as { value: number }).value))
      .map(s => ({ start: s.start, end: s.end, value: (s.confidence as { value: number }).value }));
    return confidenceSegments(l0.text, spans);
  });

  protected readonly markedSegments = computed(() =>
    markSegments(this.text(), this.annotations().filter(a => this.isCurrentAnnotation(a))
      .map(a => ({ start: a.range.start, end: a.range.end, kind: a.kind }))));

  private readonly admittedDiplomatic = computed(() => {
    const payload = this.payload();
    return payload === null ? null : currentDiplomaticReading(payload) ?? null;
  });

  protected readonly currentRevision = computed(() =>
    this.payload()?.line === this.lineId() && !this.diplomaticUnavailable() ? this.admittedDiplomatic() : null);

  protected proposalRevision() {
    return this.currentRevision() ?? (this.proposalMutationPending() && (this.scopeQuarantined() || this.diplomaticUnavailable())
      ? this.admittedDiplomatic() : null);
  }

  protected scalarCountOf(text: string): number { return scalarCount(text); }

  protected changeReadingSize(event: Event): void {
    const size = Number((event.target as HTMLSelectElement).value);
    if (this.workspaceAvailable() && readingSizes.includes(size)) this.readingSize.set(size);
  }

  protected changeReadingTypeface(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const typeface = readingTypefaces.find(option => option.id === value);
    if (this.workspaceAvailable() && typeface) this.readingTypeface.set(typeface.id);
  }

  private resetReadingAppearance(): void {
    this.readingSize.set(100);
    this.readingTypeface.set('default');
  }

  protected setCustomGreekEntries(entries: readonly GreekPaletteEntry[]): void {
    if (this.workspaceWritable() && this.isLoadedLine()) {
      this.clearMappedGreekMode();
      this.customGreekEntries.set(entries);
    }
  }

  protected toggleMappedGreekMode(mode: Exclude<MappedGreekMode, 'off'>, field: HTMLInputElement): void {
    if (!this.isLoadedLine() || !this.workspaceWritable() || !this.directGreekKeys()) return;
    if (mode === this.mappedGreekMode()) { this.clearMappedGreekMode(); return; }
    if (mode === 'save-and-next' && !this.readyForMappedSave()) {
      this.mappedGreekNotice.set('Mapped save and advance needs a clean, saved reading and a next line.');
      return;
    }
    this.mappedGreekMode.set(mode);
    this.mappedGreekNotice.set('');
    field.focus();
  }

  private clearMappedGreekMode(): void {
    this.mappedGreekMode.set('off');
    this.mappedGreekNotice.set('');
  }

  private readyForMappedSave(): boolean {
    return this.isLoadedLine() && this.currentRevisionId() !== null && this.mutationAllowed() && !this.hasNavigationWork()
      && !this.conflict() && !this.latestUnavailable() && !!this.nextLineId() && this.draftWritePreflight();
  }

  private handleMappedGreekKey(event: KeyboardEvent): boolean {
    const mode = this.mappedGreekMode();
    if (mode === 'off' || event.altKey || event.shiftKey || event.ctrlKey || event.metaKey) return false;
    if (event.key === 'Escape') { this.clearMappedGreekMode(); event.preventDefault(); return true; }
    const field = event.target;
    if (!(field instanceof HTMLInputElement) || field.readOnly || event.key.length !== 1) return false;
    const mapping = this.customGreekEntries().find(entry => entry.key === event.key);
    if (!mapping) return false;
    event.preventDefault();
    if (event.repeat) return true;
    if (mode === 'save-and-next' && !this.readyForMappedSave()) {
      this.mappedGreekNotice.set('This line needs attention before a mapped save. Review the draft or turn off mapped keys.');
      return true;
    }
    this.mappedGreekNotice.set('');
    const before = this.text();
    this.insertGreekCharacter(field, mapping.text);
    if (mode === 'save-and-next' && this.text() !== before) this.save(true, false);
    return true;
  }

  protected insertGreekCharacter(field: HTMLInputElement, character: string): void {
    if (!this.workspaceWritable() || !this.isLoadedLine() || field.value !== this.text()) return;
    let start = field.selectionStart ?? field.value.length;
    let end = field.selectionEnd ?? start;
    const caretOnly = start === end;
    const segments = new Intl.Segmenter(undefined, { granularity: 'grapheme' }).segment(field.value);
    const startSegment = segments.containing(start);
    if (startSegment && start > startSegment.index)
      start = caretOnly ? startSegment.index + startSegment.segment.length : startSegment.index;
    const endSegment = segments.containing(end);
    if (endSegment && end > endSegment.index) end = endSegment.index + endSegment.segment.length;
    field.setRangeText(character, start, end, 'end');
    field.focus();
    field.dispatchEvent(new Event('input', { bubbles: true }));
  }

  protected onEdit(event: Event): void {
    if (!this.workspaceWritable()) {
      const input = event.target as HTMLInputElement | null;
      if (input) {
        input.value = this.text();
        const offset = Array.from(this.text()).slice(0, this.caret()).join('').length;
        input.setSelectionRange?.(offset, offset);
      }
      return;
    }
    if (!this.isLoadedLine()) return;
    const input = event.target as HTMLInputElement;
    const previous = this.text();
    this.undoStack.update(stack => [...stack, { text: previous, revisionId: this.currentRevisionId() }]);
    this.text.set(input.value);
    // Caret position measured in scalars (grapheme-safe currency) from the UTF-16 index.
    this.caret.set(scalarOffsetFromUtf16(input.value, input.selectionStart ?? 0));
    this.writeDraft(input.value);
  }

  protected onCaret(event: Event): void {
    // Native selection movement is navigation, never a text edit or journal append.
    if (!this.isLoadedLine()) return;
    const input = event.target;
    if (!(input instanceof HTMLInputElement) || input.value !== this.text()) return;
    this.caret.set(scalarOffsetFromUtf16(input.value, input.selectionStart ?? 0));
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.isComposing || event.keyCode === 229) return;
    const modifier = event.metaKey || event.ctrlKey;
    if (!this.workspaceWritable()) {
      // Active readers use the native read-only field for selection, copy and Tab navigation.
      if (!this.workspaceAvailable() || modifier && ['s', 'z'].includes(event.key.toLowerCase())) event.preventDefault();
      return;
    }
    if (this.handleMappedGreekKey(event)) return;
    if (!modifier) return;
    if (event.key === 'Enter' && !event.altKey && !event.shiftKey && !event.repeat && this.nextLineId() && this.canSaveRevision()) {
      event.preventDefault();
      this.save(true);
    } else if (event.key === 's') {
      event.preventDefault();
      if (this.dirty()) this.save();
    } else if (event.key === 'z') {
      event.preventDefault();
      this.undo();
    }
  }

  protected readonly dirty = computed(() =>
    (this.payload()?.diplomatic ?? '') !== this.text());

  protected readonly scalarTotal = computed(() => scalarCount(this.text()));

  protected readonly canUndo = computed(() => this.undoStack().length > 0);

  protected markUnclear(): void {
    if (!this.mutationAllowed()) return;
    if (!this.isLoadedLine() || this.conflict() || this.dirty() || this.savingRevision()) return;
    const start = this.caret();
    const end = Math.min(start + 1, this.scalarTotal());
    if (start >= end) return;
    const body = {
      kind: 'Unclear',
      anchoredRevisionId: this.currentRevisionId(), // binds server-side to the current revision
      range: { start, end },
    };
    this.submitAnnotationShortcut('annotation-shortcut', body);
  }

  protected markWordBoundary(): void {
    if (!this.mutationAllowed()) return;
    if (!this.isLoadedLine() || this.conflict() || this.dirty() || this.savingRevision()) return;
    const position = this.caret();
    const body = {
      kind: 'WordBoundary',
      anchoredRevisionId: this.currentRevisionId(),
      range: { start: position, end: position },
      description: 'L2 word-division proposal',
    };
    this.submitAnnotationShortcut('annotation-shortcut', body);
  }

  protected markLost(): void {
    if (!this.mutationAllowed()) return;
    if (!this.isLoadedLine() || this.conflict() || this.dirty() || this.savingRevision()) return;
    const body = {
      kind: 'Lost',
      anchoredRevisionId: this.currentRevisionId(),
      range: { start: this.caret(), end: this.caret() },
      gapExtent: 'Unknown',
    };
    this.submitAnnotationShortcut('annotation-lost', body);
  }

  private submitAnnotationShortcut(operation: 'annotation-shortcut' | 'annotation-lost',
    body: { anchoredRevisionId: string | null }): void {
    const mutation = this.startManual(operation, 'L1Diplomatic', body);
    if (!mutation) return;
    mutation.api.addAnnotation(this.lineId(), body).pipe(this.forManual(mutation.token)).subscribe({
      next: result => {
        if (this.annotationAcknowledgementId(result, body.anchoredRevisionId) === null) {
          this.failManual(mutation.token, { status: 0 });
          return;
        }
        this.finishManual(mutation.token);
        this.refresh();
      },
      error: error => this.failManual(mutation.token, error),
    });
  }

  protected undo(): void {
    if (!this.workspaceWritable()) return;
    const stack = this.undoStack();
    if (stack.length === 0) return;
    const previous = stack[stack.length - 1];
    this.undoStack.set(stack.slice(0, -1));
    this.text.set(previous.text);
    this.writeDraft(previous.text);
  }

  protected canSaveRevision(): boolean {
    return this.mutationAllowed() && this.dirty() && !this.savingRevision() && !this.conflict() && !this.unconfirmedWrite();
  }

  protected save(advance = false, merge = true): void {
    if (!this.isLoadedLine() || !this.canSaveRevision()) return;
    const nextLineId = this.nextLineId();
    if (advance && !nextLineId) return;
    const parent = this.currentRevisionId();
    const surface = this.surfaceId();
    const submitted = this.text();
    const prepared = this.prepareDiplomaticWrite(submitted, parent);
    if (prepared === null) return;
    const { write, api } = prepared;
    api.appendRevision(this.lineId(), 'L1Diplomatic', submitted, this.authorId(), parent ?? undefined, merge)
      .pipe(this.forCurrentLine()).subscribe({
        next: result => {
          const revisionId = result?.revisionId;
          if (typeof revisionId !== 'string' || !/^rev-[A-Za-z0-9_.:-]{1,63}$/u.test(revisionId)
            || revisionId === parent || result.surfaceId !== surface || result.layer !== 'L1Diplomatic'
            || typeof result.merged !== 'boolean' || (parent === null && result.merged)) {
            this.failWrite(write, { status: 0 });
            return;
          }
          const next = advance && nextLineId && !result.merged ? { nextLineId, revisionId } : undefined;
          this.refresh({ write, submitted, next });
        },
        error: (error: { status?: number }) => this.failWrite(write, error),
      });
  }

  /** A new parent is usable only after the existing draft is safely reconciled. */
  protected reloadAfterConflict(): void {
    if (!this.workspaceAvailable()) return;
    if (this.diplomaticUnavailable() && (this.pendingAcknowledged || this.manualWorkflow()?.phase === 'acknowledged')) {
      this.resumeLine();
    } else if (!this.savingRevision()) this.refresh();
  }

  protected keepDraftAfterCompare(): void {
    if (!this.mutationAllowed()) return;
    if (!this.isLoadedLine() || this.savingRevision() || this.latestUnavailable()) return;
    if (!this.draftWritePreflight()) return;
    this.draftBaseText = this.payload()?.diplomatic ?? '';
    this.draftBaseRevisionId = this.currentRevisionId();
    this.conflict.set(false);
    this.undoStack.set([]);
    this.writeDraft(this.text());
  }

  protected useLatestSavedText(): void {
    if (!this.mutationAllowed()) return;
    if (!this.isLoadedLine() || this.savingRevision() || this.latestUnavailable()) return;
    if (!this.draftWritePreflight()) return;
    this.draftBaseText = this.payload()?.diplomatic ?? '';
    this.draftBaseRevisionId = this.currentRevisionId();
    this.text.set(this.draftBaseText);
    this.conflict.set(false);
    this.undoStack.set([]);
    this.resetOffsets();
    this.clearDraft();
  }

  private currentRevisionId(): string | null {
    return this.currentRevision()?.id ?? null;
  }

  protected onAdvisorySaveEvidence(evidence: AdvisorySaveEvidence): void {
    if (evidence.phase === 'unsent') {
      // The child proves this exact token never reached dispatch. Retraction
      // of that private marker is safe even if the scope is now suspended.
      const mounted = this.mountedAdvisorySave();
      if (mounted?.intent.token === evidence.token && (mounted.phase === 'pending' || mounted.phase === 'unknown'))
        this.mountedAdvisorySave.set(null);
      return;
    }
    const scope = this.draftScope();
    if (!scope || !this.workspaceAvailable() || !this.isLoadedLine()) return;
    if (evidence.phase === 'pending') {
      if (evidence.intent.lineId !== scope.lineId || evidence.intent.body.anchoredRevisionId !== this.currentRevisionId()) return;
      this.mountedAdvisorySave.set(Object.freeze({
        scope: Object.freeze(scope), intent: evidence.intent, phase: 'pending', annotationId: null,
      }));
      return;
    }
    const mounted = this.mountedAdvisorySave();
    if (!mounted || mounted.phase !== 'pending' || mounted.intent.token !== evidence.token ||
      !this.sameDraftScope(scope, mounted.scope)) return;
    this.mountedAdvisorySave.set(Object.freeze({
      ...mounted, phase: evidence.phase, annotationId: evidence.phase === 'acknowledged' ? evidence.annotationId : null,
    }));
  }

  protected unconfirmedAdvisoryIntent(): AdvisorySaveIntent | null {
    const mounted = this.mountedAdvisorySave();
    if (mounted?.phase !== 'unknown' || !this.workspaceAvailable() || !this.isLoadedLine()) return null;
    const scope = this.draftScope();
    return scope && this.sameDraftScope(scope, mounted.scope) ? mounted.intent : null;
  }

  private sameDraftScope(a: WorkspaceDraftScope, b: Readonly<WorkspaceDraftScope>): boolean {
    return a.workspaceNamespace === b.workspaceNamespace && a.accountId === b.accountId &&
      a.projectId === b.projectId && a.surfaceId === b.surfaceId && a.lineId === b.lineId && a.layer === b.layer;
  }

  private retainUnresolvedAdvisorySave(): void {
    const mounted = this.mountedAdvisorySave();
    if (mounted?.phase === 'pending') this.mountedAdvisorySave.set(Object.freeze({ ...mounted, phase: 'unknown' }));
  }

  protected onProposalSaved(saved: ProposalSavedEvent): void {
    if (!this.workspaceAvailable() || this.recoveryAdjudicationRequired()) return;
    if (!this.isLoadedLine() || saved.lineId !== this.lineId()
      || (saved.sourceRevisionId !== this.currentRevisionId()
        && !(saved.kind === 'editorial' && saved.sourceRevisionId === this.latestL0()?.id))) return;
    // Existing reconciliation preserves dirty L1 text and refuses to acknowledge an
    // unrelated pending L1 write. The sibling pane can still reload persisted readings.
    this.refresh();
    this.readingSaved.emit(saved);
  }

  private draftScope(): WorkspaceDraftScope | null {
    const owner = this.access?.owner();
    const projectId = this.access?.projectId();
    const surfaceId = this.surfaceId();
    return owner && projectId && surfaceId ? { ...owner, projectId, surfaceId,
      lineId: this.lineId(), layer: 'L1Diplomatic' } : null;
  }

  private readDraft(): { text: string; base: string; baseRevisionId: string | null } | null {
    const scope = this.draftScope();
    if (!scope) {
      this.draftPersistenceStatus.set('Owner-scoped recovery is unavailable. Keep this editor open until your work is saved. Existing ownerless recovery bytes are preserved.');
      return null;
    }
    this.observedRecoveryScope = { ...scope };
    const { result, witness } = this.draftStore.loadWithWitness(scope);
    this.setDraftWitness(witness);
    if (result.status === 'found') {
      this.draftHandle = result.handle;
      const undo = result.snapshot.undo;
      if (undo?.kind === 'line-editor-undo' && Array.isArray(undo.data)
        && undo.data.every(entry => typeof entry === 'object' && entry !== null && !Array.isArray(entry)
          && typeof entry['text'] === 'string' && (entry['revisionId'] === null || typeof entry['revisionId'] === 'string'))) {
        this.undoStack.set(undo.data.map(entry => ({ text: (entry as { text: string }).text,
          revisionId: (entry as { revisionId: string | null }).revisionId })));
      }
      this.recoveredUnconfirmedWrites = result.snapshot.unconfirmedWrites;
      if (this.recoveredUnconfirmedWrites.length > 0) {
        // Recovery cannot turn an unconfirmed request into a known rollback.
        this.unconfirmedWrite.set(true); this.savingRevision.set(true);
        if (this.recoveredUnconfirmedWrites.some(record => record.kind === 'line-editor-manual-workflow'))
          this.manualNotice.set('Recovered manual workflow is unresolved. Its original payload is retained; all writes remain blocked without replay.');
      }
      this.draftPersistenceStatus.set('');
      return { text: result.snapshot.draftText, base: result.snapshot.base.text,
        baseRevisionId: result.snapshot.base.revisionId };
    }
    if (result.status === 'ambiguous' || result.status === 'invalid') {
      // Do not choose a tip or infer that every retained record is settled.
      // Navigation remains available because no mounted edit was adopted.
      this.recoveryAdjudicationRequired.set(true);
      this.draftPersistenceStatus.set('');
    } else if (result.status !== 'missing')
      this.draftPersistenceStatus.set('Recovery records need explicit adjudication. Their bytes are preserved; this editor has not adopted them.');
    return null;
  }

  private setDraftWitness(witness: WorkspaceDraftWitness | undefined): void {
    this.draftWitness = witness;
    this.draftRecordCount.set(witness ? this.draftStore.witnessRecordCount(witness) : null);
  }

  private observedDraftChange(): boolean {
    if (this.draftWitnessChanged) return true;
    if (this.draftWitness) {
      const observation = this.draftStore.recheckWitness(this.draftWitness);
      this.draftWitnessChanged = observation === 'changed';
      this.draftRecordCount.set(observation === 'same' ? this.draftStore.witnessRecordCount(this.draftWitness) : null);
    } else {
      const scope = this.observedRecoveryScope;
      const current = this.draftScope();
      if (scope && current && (Object.keys(scope) as (keyof WorkspaceDraftScope)[])
        .every(key => scope[key] === current[key])) {
        const { result, witness } = this.draftStore.loadWithWitness(scope);
        if (result.status === 'missing') this.setDraftWitness(witness);
        else if (result.status !== 'unavailable') this.draftWitnessChanged = true;
      }
    }
    return this.draftWitnessChanged;
  }

  private writeDraft(text: string): void {
    if (this.recoveryAdjudicationRequired() || this.draftWitnessChanged) return;
    const scope = this.manualRecovery?.scope ?? this.draftScope();
    const base = this.manualRecovery?.base ?? (this.draftBaseText === null ? null : { text: this.draftBaseText, revisionId: this.draftBaseRevisionId });
    if (!scope || base === null) {
      this.draftPersistenceStatus.set('Recovery could not be persisted with a verified owner and base. Your mounted draft is retained; keep this editor open.');
      return;
    }
    if (!this.draftWitness && this.observedRecoveryScope) {
      if (this.observedDraftChange()) {
        if (this.pendingWrite === null && this.manualWorkflow() === null) this.fenceObservedRecovery();
        return;
      }
      if (!this.draftWitness) {
        this.draftPersistenceStatus.set('Recovery persistence is unavailable. Your mounted draft is retained; keep this editor open until your work is safely saved.');
        return;
      }
    }
    const snapshot: WorkspaceDraftSnapshot = { schemaVersion: 1, scope,
      base, draftText: text,
      frame: null, undo: { version: 1, kind: 'line-editor-undo', data: this.undoStack().map(entry => ({ ...entry })) },
      geometry: null, readingOrder: null,
      unconfirmedWrites: [ ...this.recoveredUnconfirmedWrites,
        ...(this.manualWorkflow() ? [{ version: 1 as const, kind: 'line-editor-manual-workflow', data: this.jsonSnapshot(this.manualWorkflow()) }] : []),
        ...(this.pendingWrite !== null ? [{ version: 1 as const, kind: 'line-editor-write',
          data: { submitted: this.pendingSubmission?.text ?? null,
            parentRevisionId: this.pendingSubmission?.parentRevisionId ?? null, acknowledged: this.pendingAcknowledged } }] : []),
      ],
    };
    const witnessed = this.draftWitness
      ? this.draftStore.saveWithWitness(snapshot, this.draftWitness, this.draftHandle)
      : null;
    const result = witnessed?.result ?? this.draftStore.save(snapshot, this.draftHandle);
    if (witnessed?.witness) this.setDraftWitness(witnessed.witness);
    if (witnessed && !result.ok) {
      if (result.reason === 'journal-witness-changed') {
        this.draftWitnessChanged = true;
        this.draftRecordCount.set(null);
      }
      else this.observedDraftChange();
    }
    if (result.ok) { this.draftHandle = result.handle; this.draftPersistenceStatus.set(''); }
    else if (result.reason === 'journal-full' || result.reason === 'record-too-large') {
      const reason = result.reason === 'journal-full' ? 'Local recovery reached its record or byte limit.' : 'This local recovery record exceeds the byte limit.';
      this.draftPersistenceStatus.set(reason + ' Your latest draft is retained in this editor. Keep it open until your work is safely saved.');
    } else this.draftPersistenceStatus.set('Recovery persistence failed. Your mounted draft is retained; any unresolved operation is retained only in this editor. Keep it open until your work is safely saved.');
  }

  private clearDraft(): void {
    // Publish a resolved owner-scoped snapshot. Old generations and legacy bytes
    // remain available for explicit recovery; this operation never deletes them.
    this.writeDraft(this.text());
    this.draftRestored.set(false);
  }

  private editorialShortcutAllowed(): boolean {
    const revisions = this.readableRevisions();
    if (revisions === null) {
      this.editorialHistoryUnavailable.set(true);
      this.manualNotice.set('Editorial history is unavailable. Reload current layers before using this shortcut; no replacement was submitted.');
      return false;
    }
    this.editorialHistoryUnavailable.set(false);
    const current = [...revisions].reverse().find(revision => revision.layer === 'L2Editorial' || revision.layer === 'l2Editorial');
    if (current && current.text !== (this.payload()?.diplomatic ?? '')) {
      this.manualNotice.set(`Current editorial text is retained: ${current.text}. This shortcut would replace it; anchored layer reconciliation is required.`);
      return false;
    }
    return true;
  }
  protected reloadEditorialHistory(): void {
    if (!this.mutationAllowed()) return;
    this.refresh();
  }

  private forManual<T>(token: number): MonoTypeOperatorFunction<T> {
    return source => source.pipe(this.forCurrentLine(), filter(() => this.manualWorkflow()?.token === token), take(1));
  }

  private jsonSnapshot(value: unknown): WorkspaceJson { return JSON.parse(JSON.stringify(value)) as WorkspaceJson; }

  private startManual(operation: string, targetLayer: string, request: unknown, followup: unknown = null) {
    if (!this.mutationAllowed() || !this.isLoadedLine()) return null;
    const intent = this.access?.capture();
    if (!intent) return null;
    const lineVersion = this.lineVersion;
    if (this.observedDraftChange()) {
      this.fenceObservedRecovery();
      return null;
    }
    const scope = this.draftScope();
    if (scope && this.draftBaseText !== null)
      this.manualRecovery = { scope: { ...scope }, base: { text: this.draftBaseText, revisionId: this.draftBaseRevisionId } };
    const inventory = this.readableRevisions();
    const editorial = [...(inventory ?? [])].reverse().find(revision =>
      revision.layer === 'L2Editorial' || revision.layer === 'l2Editorial');
    const token = ++this.manualVersion;
    this.manualWorkflow.set({ token, operation, phase: 'pending', lineId: this.lineId(), surfaceId: this.surfaceId(),
      targetLayer, sourceRevisionId: this.currentRevisionId(), request: this.jsonSnapshot(request), followup: this.jsonSnapshot(followup),
      editorialBase: editorial ? { state: 'known', revisionId: editorial.id, text: editorial.text }
        : inventory === null ? { state: 'unknown' } : { state: 'known-empty' },
      knownRevisionId: null, knownResultId: null, linkAttempted: false, linkAcknowledged: false });
    this.manualNotice.set('Manual request pending. Its original payload is retained; other writes and navigation are blocked.');
    this.writeDraft(this.text());
    const journalChanged = this.observedDraftChange();
    if (journalChanged || !intent.current() || lineVersion !== this.lineVersion) {
      // The caller has not dispatched. Keep the form and any journal bytes
      // already appended, but discard the unsent in-memory operation.
      if (this.manualWorkflow()?.token === token) {
        this.manualWorkflow.set(null);
        this.manualRecovery = null;
        this.manualNotice.set('');
      }
      if (journalChanged) this.fenceObservedRecovery();
      return null;
    }
    return { token, api: this.api.forWorkspaceRequest(intent), current: intent.current };
  }

  private updateManual(token: number, changes: Partial<ManualWorkflow>): void {
    const current = this.manualWorkflow();
    if (!current || current.token !== token) return;
    this.manualWorkflow.set({ ...current, ...changes }); this.writeDraft(this.text());
  }
  private retainManualOnBoundary(): void {
    const current = this.manualWorkflow();
    if (!current) return;
    const phase = current.phase === 'acknowledged' ? 'acknowledged' : current.knownRevisionId ? 'partial' : 'unknown';
    this.updateManual(current.token, { phase });
    this.manualNotice.set(current.knownRevisionId
      ? `Manual workflow remains unresolved after L2 ${current.knownRevisionId}. Do not repeat either request.`
      : 'Manual request was interrupted and may have committed. Its original payload is retained; retry is blocked.');
  }
  private failManual(token: number, error: { status?: number }): void {
    const current = this.manualWorkflow();
    if (!current || current.token !== token) return;
    if (current.knownRevisionId) {
      this.updateManual(token, { phase: 'partial' });
      this.manualNotice.set(`L2 ${current.knownRevisionId} was acknowledged but the workflow is incomplete. Both requests remain blocked.`);
    } else if ([400, 409, 412, 422].includes(error?.status ?? 0)) {
      this.finishManual(token);
      this.manualNotice.set('Manual request was refused. The submitted form is retained.');
    } else {
      this.updateManual(token, { phase: 'unknown' });
      this.manualNotice.set('Manual request has not been confirmed and may have committed. Its original payload is retained; retry is blocked.');
    }
  }
  private finishManual(token: number): void {
    if (this.manualWorkflow()?.token !== token) return;
    this.manualWorkflow.set(null); this.manualRecovery = null; this.manualNotice.set(''); this.writeDraft(this.text());
  }
  private annotationAcknowledgementId(result: unknown, anchor: string | null): string | null {
    const reply = result as { annotationId?: unknown; anchoredRevisionId?: unknown } | null;
    const id = reply?.annotationId;
    const returnedAnchor = reply?.anchoredRevisionId;
    const anchorMatches = anchor === null
      ? typeof returnedAnchor === 'string' && /^rev-[A-Za-z0-9_.:-]{1,63}$/u.test(returnedAnchor)
      : returnedAnchor === anchor;
    return typeof id === 'string' && /^ann-[A-Za-z0-9_.:-]{1,63}$/u.test(id)
      && anchorMatches ? id : null;
  }
  private confirmEditorialRevision(token: number, result: unknown): string | null {
    const workflow = this.manualWorkflow();
    if (!workflow || workflow.token !== token) return null;
    const reply = result as { revisionId?: unknown; surfaceId?: unknown; layer?: unknown; merged?: unknown } | null;
    const id = reply?.revisionId;
    if (typeof id !== 'string' || !/^rev-[A-Za-z0-9_.:-]{1,63}$/u.test(id)
      || reply?.surfaceId !== workflow.surfaceId || reply.layer !== 'L2Editorial' || reply.merged !== false) {
      this.failManual(token, { status: 0 });
      return null;
    }
    return id;
  }
  private hasAcknowledgedEditorial(data: LinePayload, workflow: ManualWorkflow): boolean {
    return data.line === workflow.lineId && !!workflow.knownRevisionId && (readableRevisionInventory(data.revisions) ?? []).some(revision =>
      revision.id === workflow.knownRevisionId && (revision.layer === 'L2Editorial' || revision.layer === 'l2Editorial'));
  }
  private acknowledgeEditorial(token: number, revisionId: string): void {
    if (this.manualWorkflow()?.token !== token) return;
    if (typeof revisionId !== 'string' || !revisionId) { this.failManual(token, { status: 0 }); return; }
    this.updateManual(token, { phase: 'acknowledged', knownRevisionId: revisionId });
    this.manualNotice.set(`L2 ${revisionId} was acknowledged. Waiting for its current saved parent; do not submit again.`);
    if (!this.draftWritePreflight()) return;
    this.requestApi()?.lineFresh(this.lineId()).pipe(this.forManual(token)).subscribe({
      next: data => {
        const workflow = this.manualWorkflow();
        if (!workflow || workflow.token !== token || data.line !== this.lineId()
          || !this.verifyDiplomaticReading(data) || !this.hasAcknowledgedEditorial(data, workflow)) return;
        if (!this.draftWritePreflight()) return;
        this.reconcile(data, this.draftBaseText); this.finishManual(token); this.loadAnnotations();
      },
      error: () => { /* An acknowledged write is not undone by a metadata-read failure. */ },
    });
  }

  private prepareDiplomaticWrite(submitted: string, parent: string | null) {
    const intent = this.access?.capture();
    if (!intent) return null;
    const lineVersion = this.lineVersion;
    if (this.observedDraftChange()) {
      this.fenceObservedRecovery();
      return null;
    }
    const write = this.beginWrite();
    this.pendingSubmission = { text: submitted, parentRevisionId: parent };
    this.writeDraft(this.text());
    const journalChanged = this.observedDraftChange();
    if (journalChanged || !intent.current() || lineVersion !== this.lineVersion) {
      // This intent is still local. Discard only its pending marker and keep
      // the mounted submission text for adjudication.
      if (this.pendingWrite === write) {
        this.pendingWrite = null;
        this.pendingSubmission = null;
        this.pendingAcknowledged = false;
        this.unconfirmedWrite.set(false);
        this.savingRevision.set(false);
      }
      if (journalChanged) this.fenceObservedRecovery();
      return null;
    }
    return { write, api: this.api.forWorkspaceRequest(intent) };
  }

  private beginWrite(): number {
    const write = ++this.writeVersion;
    this.pendingWrite = write;
    this.pendingAcknowledged = false;
    this.unconfirmedWrite.set(false);
    this.refreshVersion++; // Any older metadata read belongs to the previous parent.
    this.savingRevision.set(true);
    return write;
  }

  private failWrite(write: number, error: { status?: number }): void {
    if (this.pendingWrite !== write) return;
    this.clearMappedGreekMode();
    // These route-contract refusals reject the write. Transport loss, timeouts,
    // parse failures and server errors cannot establish whether it committed.
    if ([400, 409, 412, 422].includes(error?.status ?? 0)) {
      this.endWrite(write);
      if (error.status === 409) { this.conflict.set(true); this.latestUnavailable.set(true); }
      return;
    }
    this.unconfirmedWrite.set(true); this.latestUnavailable.set(true);
    this.savingRevision.set(true); this.writeDraft(this.text());
  }

  private endWrite(write: number): void {
    if (this.pendingWrite !== write) return;
    this.pendingWrite = null;
    this.pendingSubmission = null;
    this.pendingAcknowledged = false;
    this.unconfirmedWrite.set(false);
    this.savingRevision.set(false);
    this.writeDraft(this.text());
  }

  private resetOffsets(): void {
    this.caret.set(0);
    if (!this.annotationFormDirty() && !this.annotationSourceFenced()) {
      this.rawStart.set('0'); this.rawEnd.set('0');
      this.annotationBaseline.update(baseline => ({ ...baseline, start: '0', end: '0' }));
      this.annotationSourceRevision.set(this.currentRevisionId());
    }
  }

  private reconcile(data: LinePayload, base: string | null, mergePivot?: string): void {
    const remote = data.diplomatic ?? '';
    const previousSaved = this.payload()?.diplomatic ?? '';
    const previousText = this.text();
    const pivot = mergePivot ?? base;
    const result = pivot === null && previousText !== remote
      ? { success: false, text: previousText }
      : mergeText(pivot ?? remote, previousText, remote);
    this.admitFreshPayload(data);
    this.latestUnavailable.set(false);
    this.conflict.set(!result.success);
    if (result.success) {
      this.draftBaseText = remote;
      this.draftBaseRevisionId = this.currentRevisionId();
      this.text.set(result.text);
      if (previousSaved !== remote || previousText !== result.text) {
        this.undoStack.set([]);
        this.resetOffsets();
      }
      if (result.text === remote) this.clearDraft();
      else this.writeDraft(result.text);
    } else {
      // Keep the ancestor: naming the newest parent without reconciling loses edits.
      this.draftBaseText = base;
      this.writeDraft(previousText);
    }
  }

  private refresh(acknowledgement?: { write: number; submitted: string; next?: { nextLineId: string; revisionId: string } }): void {
    if (this.recoveryAdjudicationRequired() || this.manualWorkflow() !== null || this.recoveredUnconfirmedWrites.length > 0) return;
    if (acknowledgement) {
      if (this.pendingWrite !== acknowledgement.write) return;
      this.pendingAcknowledged = true;
      // The submitted value is a transient merge pivot, not an actual loaded
      // ancestor. Keep the recorded base text and revision paired until fresh data.
      this.writeDraft(this.text());
      if (!this.draftWritePreflight()) return;
    } else if (this.pendingWrite !== null) return;
    const request = ++this.refreshVersion;
    this.requestApi()?.lineFresh(this.lineId()).pipe(this.forCurrentLine()).subscribe({
      next: data => {
        if (data.line !== this.lineId() || request !== this.refreshVersion || !this.verifyDiplomaticReading(data)) return;
        if (!this.draftWritePreflight()) return;
        this.reconcile(data, this.draftBaseText, acknowledgement?.submitted);
        if (this.editorialHistoryUnavailable() && readableRevisionInventory(data.revisions) !== null) {
          this.editorialHistoryUnavailable.set(false); this.manualNotice.set('');
        }
        if (acknowledgement) {
          this.endWrite(acknowledgement.write);
          this.diplomaticReconciled.emit(data.line);
        }
        this.loadAnnotations();
        const next = acknowledgement?.next;
        if (next && next.nextLineId === this.nextLineId() && this.currentRevisionId() === next.revisionId
            && data.diplomatic === acknowledgement?.submitted && !this.conflict() && !this.hasNavigationWork()
            && !this.recoveryAdjudicationRequired())
          this.saveAndAdvanceConfirmed.emit({ lineId: data.line, nextLineId: next.nextLineId });
      },
      error: () => {
        if (request !== this.refreshVersion) return;
        if (acknowledgement) {
          if (!this.draftWritePreflight()) return;
          this.endWrite(acknowledgement.write);
          this.conflict.set(true);
          this.latestUnavailable.set(true);
        }
        // Keep the draft and its base; a successful write still needs its new parent.
      },
    });
  }

  private loadAnnotations(): void {
    const request = ++this.annotationVersion;
    this.requestApi()?.annotations(this.lineId()).pipe(this.forCurrentLine()).subscribe({
      next: list => { if (request === this.annotationVersion) this.annotations.set(list); },
      error: () => { if (request === this.annotationVersion) this.annotations.set([]); },
    });
  }
}
