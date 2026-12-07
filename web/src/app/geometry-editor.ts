/**
 * Geometry editor (todo Phase 2 gate: geometry/order correction; manual layout when
 * automatic layout fails). Renders a capture preview with polygon/baseline overlays
 * in the image's natural coordinate frame; drags translate the selected line; region
 * order is editable with up/down; saves go through the geometry API.
 */
import { Component, computed, DestroyRef, effect, ElementRef, inject, input, OnChanges, output, signal, SimpleChanges } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { uniqueWorkspaceProject, WorkspaceComponentScope } from './workspace-component-scope';
import type { WorkspaceAccessState, WorkspaceOwner } from './workspace-access-types';
import { ApiClient, CaptureDisplayDescriptor, GeometryLine, GeometryPoint, GeometryRegion, ProjectPayload } from './api-client';
import type { GeometryOrderRecoveryObservation, GeometryOrderRecoveryStore } from './geometry-order-recovery';
import type { GeometryRegionOrderRecoveryObservation, GeometryRegionOrderRecoveryStore } from './region-order-recovery';
import type { LineGeometryRecoveryObservation, LineGeometryRecoveryStore } from './line-geometry-recovery';
import type { LineCreationRecoveryObservation, LineCreationRecoveryStore } from './line-creation-recovery';
import type { LineRestructureRecoveryObservation, LineRestructureRecoveryStore, LineRestructureRecoverySubmission } from './line-restructure-recovery';
import { validLinePolygonEdit } from './line-polygon-edit';

export type CommittedGeometry = Pick<CaptureDisplayDescriptor, 'projectId' | 'surfaceId' | 'sourceFrameRef'>;

const RECOVERY_STORAGE_PREFIXES = [
  'leviathan:line-geometry-recovery:v1:',
  'leviathan:line-creation-recovery:v1:',
  'leviathan:line-restructure-recovery:v1:',
  'leviathan:geometry-order-recovery:v1:',
  'leviathan:geometry-region-order-recovery:v1:',
] as const;

type VertexKind = 'baseline' | 'polygon';
type GeometryMode = 'move' | 'draw' | 'region' | VertexKind;

const vertexArrows = new Map<string, GeometryPoint>([
  ['ArrowUp', { x: 0, y: -1 }],
  ['ArrowDown', { x: 0, y: 1 }],
  ['ArrowLeft', { x: -1, y: 0 }],
  ['ArrowRight', { x: 1, y: 0 }],
]);
const invalidOutline = 'Outline edges must enclose an area without crossing or doubling back.';

interface DragState {
  lineId: string;
  startX: number;
  startY: number;
  original: GeometryLine;
  mode: 'move' | 'resize' | VertexKind;
  pointIndex: number;
}

interface NewLineDraft {
  display: CaptureDisplayDescriptor;
  polygon: GeometryPoint[];
  baseline: GeometryPoint[];
  expectedLineIds: string[];
  expectedRegionIds: string[];
  regionId?: string;
}

interface OrderRequest {
  readonly owner: Readonly<WorkspaceOwner> | null;
  readonly display: Readonly<CaptureDisplayDescriptor>;
  readonly submitted: readonly string[];
  readonly expected: readonly string[];
}

interface LineOrderRequest extends OrderRequest { readonly regionId: string; }

interface RegionOutlineDraft {
  regionId: string;
  expectedVersion: number;
  expectedPolygon: GeometryPoint[];
  polygon: GeometryPoint[];
}

@Component({
  selector: 'app-geometry-editor',
  standalone: true,
  template: `
    @if (inputQuarantined()) { <p role="status">Geometry work is retained for its original surface. Restore that workspace before continuing.</p> }
    @if (regionOrderEvidence(); as receipt) {
      <details data-region-order-evidence>
        <summary>Unconfirmed reading order request</summary>
        <p>Capture <code>{{ receipt.display.captureId }}</code>, source frame <code>{{ receipt.display.sourceFrameRef }}</code></p>
        <p><strong>Submitted order</strong> <code data-submitted-order>{{ receipt.submitted.join(', ') }}</code></p>
        <p><strong>Expected surface order</strong> <code data-expected-order>{{ receipt.expected.join(', ') }}</code></p>
      </details>
    }
    @if (lineOrderEvidence(); as receipt) {
      <details data-line-order-evidence>
        <summary>Unconfirmed line order request</summary>
        <p>Capture <code>{{ receipt.display.captureId }}</code>, source frame <code>{{ receipt.display.sourceFrameRef }}</code>,
          region <code data-line-order-region>{{ receipt.regionId }}</code></p>
        <p><strong>Submitted line order</strong> <code data-submitted-line-order>{{ receipt.submitted.join(', ') }}</code></p>
        <p><strong>Expected region line order</strong> <code data-expected-line-order>{{ receipt.expected.join(', ') }}</code></p>
      </details>
    }
    <section data-workspace-protected [hidden]="!workspaceAvailable()" [attr.inert]="!workspaceAvailable() ? '' : null">
      <h3>Geometry <small>(source frame: {{ width() }}×{{ height() }})</small></h3>
      @if (unknownOutcome()) { <p role="alert">A write outcome is unconfirmed. Your original-frame work is retained; saving, retrying and discarding remain blocked pending authoritative reconciliation.</p> }
      @if (workingDisplay(); as raster) {
        @if (raster.displayWidth !== raster.sourceWidth || raster.displayHeight !== raster.sourceHeight) {
          <p class="hint">Preview {{ raster.displayWidth }}×{{ raster.displayHeight }} pixels; image coordinates {{ raster.sourceWidth }}×{{ raster.sourceHeight }}.</p>
        }
      }
      @if (mode() === 'region') {
        <p class="hint">Drag a region point or use the arrow keys. Hold Shift to move ten source pixels.</p>
      } @else if (locked()) {
        <p class="hint">Click a line box to open it. Enable geometry editing to change line shapes or baselines.</p>
      } @else if (vertexMode()) {
        <p class="hint">Drag a point or use the arrow keys on it. Hold Shift to move ten source pixels.</p>
      } @else {
        <p class="hint">Click a line, drag to move it, then save.</p>
      }
      @if (locked() && actionStatus()) { <p class="hint" role="status">{{ actionStatus() }}</p> }
      <p class="tools">
        <button type="button" aria-label="Zoom out" (click)="zoomBy(-0.25)">−</button>
        <button type="button" aria-label="Fit page" (click)="fitZoom()">Fit</button>
        <button type="button" aria-label="Zoom in" (click)="zoomBy(0.25)">+</button>
        <span class="hint">{{ (zoom() * 100).toFixed(0) }}%</span>
      </p>

      <div class="scroll">
      <div class="canvas" [style.width.%]="zoom() * 100">
        @if (imageUrl() && (!display() || frameVerified())) {
          @for (url of [imageUrl()]; track url) {
            <img [src]="url" (load)="onImage($event)" (error)="onImageError($event)" alt="surface capture" />
          }
        }
        @if (frameVerified() && rasterLoaded()) {
        <svg
          [attr.viewBox]="'0 0 ' + width() + ' ' + height()"
          [class.picking-gutter]="pickingColumnGutter()"
          preserveAspectRatio="none"
          [attr.role]="(vertexMode() || mode() === 'region') && !locked() ? 'group' : 'img'"
          [attr.aria-label]="layoutPreviewPolygons().length > 0 ? 'Surface capture with proposed line boxes'
            : mode() === 'region' ? 'Surface capture with region outline points'
            : vertexMode() && !locked() ? 'Surface capture with editable ' + vertexLabel().toLowerCase() + ' points' : 'Surface capture with editable line boxes'"
          (pointerdown)="onSvgDown($event)"
          (pointermove)="onMove($event)"
          (pointerup)="onUp()"
          (pointercancel)="onUp()"
          (pointerleave)="onUp()">
          @for (position of columnGutters(); track $index) {
            <line class="column-gutter" [attr.x1]="position" [attr.x2]="position"
                  y1="0" [attr.y2]="height()" vector-effect="non-scaling-stroke" />
          }
          @for (polygon of layoutPreviewPolygons(); track $index) {
            <polygon [attr.points]="polygonPoints({ polygon: polygon })" class="layout-preview" vector-effect="non-scaling-stroke" />
          }
          @if (drawRect(); as rect) {
            <rect [attr.x]="rect.x" [attr.y]="rect.y" [attr.width]="rect.width" [attr.height]="rect.height"
                  class="draft" />
          }
          @if (newLineDraft(); as draft) {
            <polygon [attr.points]="polygonPoints(draft)" class="draft" data-new-line-draft="true" />
          }
          @for (line of lines(); track line.id) {
            <g [attr.data-id]="line.id">
              <polygon
                [attr.points]="polygonPoints(line)"
                [attr.class]="line.id === selectedId() ? 'sel' : ''"
                (pointerdown)="onDown($event, line)" />
              @if (line.baseline.length > 1) {
                <polyline [attr.points]="baselinePoints(line)" class="baseline" />
              }
              @if (line.id === selectedId() && !locked() && mode() === 'move' && line.polygon.length > 0) {
                @for (corner of bboxCorners(line); track $index) {
                  <circle
                    [attr.cx]="corner.x"
                    [attr.cy]="corner.y"
                    r="5"
                    class="handle"
                    (pointerdown)="onResizeDown($event, line, $index)" />
                }
              }
            </g>
          }
          @if (activeVertexKind(); as kind) {
            @if (selectedGeometryLine(); as line) {
              @for (vertex of editableVertices(line, kind); track $index) {
                <circle class="vertex-point" [class.baseline-point]="kind === 'baseline'" [class.outline-point]="kind === 'polygon'"
                        [attr.cx]="vertex.x" [attr.cy]="vertex.y" [attr.r]="vertexHandleRadius()"
                        [class.active-point]="activeVertexPoint() === $index"
                        [attr.aria-label]="vertexLabel() + ' point ' + ($index + 1)" tabindex="0" vector-effect="non-scaling-stroke"
                        (focus)="selectVertex(line.id, $index)"
                        (pointerdown)="onVertexDown($event, line, kind, $index)"
                        (keydown)="onVertexKey($event, line, kind, $index)" />
              }
            }
          }
          @if (regionOutlineDraft(); as outline) {
            <polygon class="region-outline" [attr.points]="polygonPoints(outline)" vector-effect="non-scaling-stroke" />
            @for (vertex of outlineVertices(outline.polygon); track $index) {
              <circle class="vertex-point outline-point" [attr.cx]="vertex.x" [attr.cy]="vertex.y" [attr.r]="vertexHandleRadius()"
                      [attr.aria-label]="'Region outline point ' + ($index + 1)" [attr.tabindex]="canMoveRegionOutline() ? 0 : null"
                      vector-effect="non-scaling-stroke" (pointerdown)="onRegionVertexDown($event, $index)"
                      (keydown)="onRegionVertexKey($event, $index)" />
            }
          }
        </svg>
        }
      </div>
      </div>

      @if (locked() && (dirty() || orderDirty() || lineOrderDirty())) {
        <button type="button" (click)="reset()" [disabled]="unknownOutcome() || savingGeometry() || savingOrder() || savingLineOrder() || changingStructure() || discarding()">Discard geometry and order drafts</button>
      }
      @if (newLineDraft()) {
        <p class="tools">
          <span class="hint">Unsaved new line box retained in its original source frame.</span>
          <button type="button" (click)="retryNewLine()" [disabled]="!canRetryNewLine()">Retry new line</button>
          <button type="button" (click)="discardNewLine()" [disabled]="unknownOutcome() || uncertainStructure() || changingStructure()">Discard new line box</button>
        </p>
      }
      @if (regionOutlineDraft(); as outline) {
        <div class="tools">
          <label>Region outline
            <select [value]="outline.regionId" (change)="onOutlineRegion($event)" [disabled]="hasRegionOutlineWork() || locked()">
              @for (region of outlineRegions(); track region.id) { <option [value]="region.id">{{ region.id }}</option> }
            </select>
          </label>
          <button type="button" (click)="saveRegionOutline()" [disabled]="!canMoveRegionOutline() || !regionOutlineDirty()">Save region outline</button>
          @if (regionOutlinePhase() === 'check') {
            <button type="button" (click)="checkRegionOutline()" [disabled]="!frameVerified() || !rasterLoaded()">Check saved outline</button>
          }
          <button type="button" (click)="closeRegionOutline()" [disabled]="regionOutlineBusy()">{{ regionOutlineDirty() ? 'Discard outline draft' : 'Done' }}</button>
        </div>
        <p class="hint" role="status" data-region-outline-status>{{ regionOutlineStatus() }}</p>
      } @else if (!locked() && !regionOutlineBusy()) {
      <div class="tools">
        <button type="button" (click)="setMode('move')" [disabled]="mode() === 'move'">Move / resize</button>
        <button type="button" (click)="setMode('draw')" [disabled]="mode() === 'draw' || !canCreateNewLine()">Draw new line</button>
        <button type="button" (click)="setMode('baseline')" [disabled]="mode() === 'baseline' || !canAdjustVertices('baseline')">Edit baseline</button>
        <button type="button" (click)="setMode('polygon')" [disabled]="mode() === 'polygon' || !canAdjustVertices('polygon')">Edit outline</button>
        @if (outlineRegions().length > 0) {
          <button type="button" (click)="openRegionOutline()" [disabled]="!canOpenRegionOutline()">Edit region outline</button>
        }
        <button type="button" (click)="saveGeometry()" [disabled]="unknownOutcome() || !selectedDirty() || savingGeometry() || changingStructure()">Save geometry</button>
        <button type="button" (click)="undoGeometry()" [disabled]="history().length === 0 || changingStructure()">Undo edit</button>
        <button type="button" (click)="splitSelected()" [disabled]="unknownOutcome() || !selectedId() || changingStructure()">Split line</button>
        <button type="button" (click)="mergeSelectedWithNext()" [disabled]="unknownOutcome() || !selectedId() || changingStructure()">Merge with next</button>
        <button type="button" (click)="deleteSelected()" [disabled]="unknownOutcome() || !selectedId() || changingStructure()">Delete line</button>
        <button type="button" (click)="reset()" [disabled]="unknownOutcome() || !dirty() || changingStructure()">Reset</button>
        <span class="hint" role="status">{{ dirty() ? 'unsaved geometry' : 'saved' }} {{ actionStatus() }}</span>
      </div>
      @if (activeVertexKind()) {
        <div class="tools">
          <button type="button" (click)="insertVertex()" [disabled]="!canInsertVertex()">Insert point after selected</button>
          <button type="button" (click)="deleteVertex()" [disabled]="!canDeleteVertex()">Remove selected point</button>
        </div>
      }
      }
      @if (regionOutlinePhase() === 'reading' && !regionOutlineDraft()) { <p role="status">Loading current region outlines…</p> }
      @if (recoveryStorageChanged()) {
        <div class="tools">
          <button type="button" data-refresh-recovery-evidence (click)="refreshRecoveryAfterStorageChange()"
            [disabled]="!canRefreshRecoveryEvidence()">Refresh recovery evidence</button>
          <span class="hint">Another tab changed local recovery evidence. Writes stay blocked until a bounded re-inspection succeeds; this is not atomic cross-tab serialization.</span>
        </div>
      }
      @if (recoveryStorageStatus()) { <p class="hint" role="status" data-recovery-storage-status>{{ recoveryStorageStatus() }}</p> }
      @if (canDownloadFullRecoveryEvidence()) {
        <div class="tools">
          <button type="button" data-download-full-recovery-evidence (click)="downloadFullRecoveryEvidence()"
            [disabled]="recoveryCopyBusy()">Download all recovery evidence for this frame</button>
          <span class="hint">Copies every stored record for this exact owner/project/surface/frame, including unselected or deleted targets. Bounded, credential-free and non-replayable.</span>
        </div>
      }
      @if (recoveredLineGeometry().length > 0) {
        <details data-recovered-line-geometry-evidence>
          <summary>Recovered line geometry evidence (read-only)</summary>
          <p class="hint">Line <code>{{ recoveredLineGeometry()[0].scope.lineId }}</code>. Prepared evidence does not prove dispatch or commit. These records provide no replay authority and do not replace a fresh authorized read.</p>
          @for (record of recoveredLineGeometry(); track record.operationId) {
            <details [attr.data-line-geometry-recovery-state]="record.state">
              <summary>{{ record.state }} · line <code>{{ record.scope.lineId }}</code></summary>
              <p>Capture <code>{{ record.scope.captureId }}</code>, source frame <code>{{ record.scope.frameRef }}</code>,
                region <code>{{ record.scope.regionId ?? 'unplaced' }}</code></p>
              <p><strong>Submitted polygon</strong> <code data-recovered-submitted-polygon>{{ geometryPoints(record.submitted.polygon) }}</code></p>
              <p><strong>Submitted baseline</strong> <code data-recovered-submitted-baseline>{{ geometryPoints(record.submitted.baseline) }}</code></p>
              <p><strong>Expected polygon</strong> <code data-recovered-expected-polygon>{{ geometryPoints(record.expected.polygon) }}</code></p>
              <p><strong>Expected baseline</strong> <code data-recovered-expected-baseline>{{ geometryPoints(record.expected.baseline) }}</code></p>
            </details>
          }
        </details>
      }
      @if (lineGeometryRecoveryStatus()) { <p class="hint" role="status">{{ lineGeometryRecoveryStatus() }}</p> }
      @if (recoveredLineCreations().length > 0) {
        <details data-recovered-line-creation-evidence>
          <summary>Recovered new-line evidence (read-only)</summary>
          <p class="hint">Prepared evidence does not prove dispatch or commit. These records provide no replay authority and do not replace a fresh authorized read.</p>
          @for (record of recoveredLineCreations(); track record.operationId) {
            <details [attr.data-line-creation-recovery-state]="record.state">
              <summary>{{ record.state }} · source frame <code>{{ record.scope.frameRef }}</code></summary>
              <p>Capture <code>{{ record.scope.captureId }}</code>, original region <code>{{ record.scope.regionId ?? 'unassociated' }}</code></p>
              <p><strong>Submitted polygon</strong> <code data-recovered-creation-polygon>{{ geometryPoints(record.submitted.polygon) }}</code></p>
              <p><strong>Submitted baseline</strong> <code data-recovered-creation-baseline>{{ geometryPoints(record.submitted.baseline) }}</code></p>
              <p><strong>Expected lines</strong> <code data-recovered-creation-expected-lines>{{ record.expected.lineIds.join(', ') }}</code></p>
              <p><strong>Expected regions</strong> <code data-recovered-creation-expected-regions>{{ record.expected.regionIds.join(', ') }}</code></p>
              @if (record.response) {
                <p><strong>Recorded line</strong> <code data-recovered-creation-line>{{ record.response.lineId }}</code>,
                  region <code data-recovered-creation-region>{{ record.response.regionId ?? 'unassociated' }}</code></p>
              }
            </details>
          }
        </details>
      }
      @if (lineCreationRecoveryStatus()) { <p class="hint" role="status">{{ lineCreationRecoveryStatus() }}</p> }
      @if (recoveredLineRestructures().length > 0) {
        <details data-recovered-line-restructure-evidence>
          <summary>Recovered split/merge evidence (read-only)</summary>
          <p class="hint">Prepared evidence does not prove dispatch or commit. These records provide no replay authority and do not replace a fresh authorized read.</p>
          @for (record of recoveredLineRestructures(); track record.operationId) {
            <details [attr.data-line-restructure-recovery-state]="record.state">
              <summary>{{ record.state }} · {{ record.submitted.kind }}</summary>
              <p>Capture <code>{{ record.scope.captureId }}</code>, source frame <code>{{ record.scope.frameRef }}</code></p>
              @if (record.submitted.kind === 'split') {
                <p>Line <code data-recovered-restructure-line>{{ record.submitted.lineId }}</code>,
                  split Y <code data-recovered-restructure-split-y>{{ record.submitted.splitY }}</code></p>
                <p><strong>Submitted polygon</strong> <code data-recovered-restructure-polygon>{{ geometryPoints(record.submitted.geometry.polygon) }}</code></p>
                <p><strong>Submitted baseline</strong> <code data-recovered-restructure-baseline>{{ geometryPoints(record.submitted.geometry.baseline) }}</code></p>
              } @else {
                <p>Lines <code data-recovered-restructure-first>{{ record.submitted.firstLineId }}</code> +
                  <code data-recovered-restructure-second>{{ record.submitted.secondLineId }}</code></p>
                <p><strong>First polygon</strong> <code data-recovered-restructure-first-polygon>{{ geometryPoints(record.submitted.firstGeometry.polygon) }}</code></p>
                <p><strong>Second polygon</strong> <code data-recovered-restructure-second-polygon>{{ geometryPoints(record.submitted.secondGeometry.polygon) }}</code></p>
              }
              <p><strong>Expected lines</strong> <code data-recovered-restructure-expected-lines>{{ record.expectedLineIds.join(', ') }}</code></p>
              @if (record.response; as response) {
                @if (response.kind === 'split') {
                  <p><strong>Recorded replacements</strong> <code data-recovered-restructure-top>{{ response.topLineId }}</code> +
                    <code data-recovered-restructure-bottom>{{ response.bottomLineId }}</code></p>
                } @else {
                  <p><strong>Recorded line</strong> <code data-recovered-restructure-merged>{{ response.lineId }}</code></p>
                }
              }
            </details>
          }
        </details>
      }
      @if (lineRestructureRecoveryStatus()) { <p class="hint" role="status">{{ lineRestructureRecoveryStatus() }}</p> }
      @if (hasRecoveredEvidence()) {
        <div class="tools">
          <button type="button" data-download-recovery-evidence (click)="downloadRecoveredEvidence()"
            [disabled]="recoveryCopyBusy() || !canDownloadRecoveredEvidence()">Download visible recovery evidence</button>
          <span class="hint">Copies only the read-only records currently visible for this owner and source frame. Pending writes remain unresolved.</span>
        </div>
      }
      @if (recoveryCopyStatus()) { <p class="hint" role="status" data-recovery-copy-status>{{ recoveryCopyStatus() }}</p> }

      @if (!locked() && !canCreateNewLine()) {
        <p class="hint">New lines require a current verified capture preview.</p>
      }
      @if (!locked() && mixedFrames()) {
        <p class="hint">Only geometry in this image frame is shown. Ordering replaces this frame's slots; other frames keep their positions.</p>
      }
      @if (!locked() && mode() !== 'region' && !regionOutlineBusy() && unplaced().length > 0) {
        <h4>Unplaced text lines ({{ unplaced().length }})</h4>
        <p class="hint">Select a line, choose “Draw new line”, then drag its box on the image.</p>
        <ol>
          @for (entry of unplaced(); track entry.lineId) {
            <li>
              <button type="button" class="link" (click)="selectUnplaced(entry.lineId)">
                {{ entry.referenceText || entry.lineId }}
              </button>
            </li>
          }
        </ol>
      }

      @if (!locked() && mode() !== 'region' && !regionOutlineBusy()) {
      <h4>Region order</h4>
      <ol>
        @for (region of regions(); track region.id) {
          <li>
            <code>{{ region.id }}</code>
            <button type="button" aria-label="Move region earlier" (click)="move(region.id, -1)">↑</button>
            <button type="button" aria-label="Move region later" (click)="move(region.id, 1)">↓</button>
          </li>
        }
      </ol>
      <button type="button" (click)="saveOrder()" [disabled]="unknownOutcome() || !orderDirty() || savingOrder() || changingStructure()">Save reading order</button>
      @if (canDownloadRegionOrderDraft()) {
        <button type="button" (click)="downloadRegionOrderDraft()">Download region order draft</button>
      }
      @if (regionDraftCopyStatus()) { <p role="status">{{ regionDraftCopyStatus() }}</p> }
      @if (recoveredRegionOrders().length > 0) {
        <details data-recovered-region-order-evidence>
          <summary>Recovered region order evidence (read-only)</summary>
          <p class="hint">These records preserve the original submitted and expected surface orders. Prepared evidence does not prove dispatch or commit. They provide no replay authority and do not replace a fresh authorized read.</p>
          @for (record of recoveredRegionOrders(); track record.operationId) {
            <details [attr.data-region-order-recovery-state]="record.state">
              <summary>{{ record.state }} · surface <code>{{ record.scope.surfaceId }}</code></summary>
              <p>Capture <code>{{ record.scope.captureId }}</code>, source frame <code>{{ record.scope.frameRef }}</code></p>
              <p><strong>Submitted order</strong> <code data-recovered-region-submitted-order>{{ record.submitted.join(', ') }}</code></p>
              <p><strong>Expected full order</strong> <code data-recovered-region-expected-order>{{ record.expected.join(', ') }}</code></p>
              <p><strong>Recorded result</strong> <code data-recovered-region-result-order>{{ record.resultFull.join(', ') }}</code></p>
            </details>
          }
        </details>
      }
      @if (regionOrderRecoveryStatus()) { <p class="hint" role="status">{{ regionOrderRecoveryStatus() }}</p> }


      <h4>Line order <small>(region {{ activeRegionId() }})</small></h4>
      <label>Region
        <select [value]="activeRegionId()" (change)="onOrderRegion($event)"
          [disabled]="lineOrderDirty() || savingLineOrder() || changingStructure()">
          @for (region of regions(); track region.id) { <option [value]="region.id">{{ region.id }}</option> }
        </select>
      </label>
      <ol>
        @for (line of orderedLines(); track line.id) {
          <li>
            <code>{{ line.id }}</code>
            <button type="button" aria-label="Move line earlier" (click)="moveLine(line.id, -1)">↑</button>
            <button type="button" aria-label="Move line later" (click)="moveLine(line.id, 1)">↓</button>
          </li>
        } @empty {
          <li>No lines in this region.</li>
        }
      </ol>
      <button type="button" (click)="saveLineOrder()" [disabled]="unknownOutcome() || !lineOrderDirty() || savingLineOrder() || changingStructure()">Save line order</button>
      @if (recoveredLineOrders().length > 0) {
        <details data-recovered-line-order-evidence>
          <summary>Recovered line order evidence (read-only)</summary>
          <p class="hint">These records preserve the original submitted and expected orders. Prepared evidence does not prove dispatch or commit. They provide no replay authority and do not replace a fresh authorized read.</p>
          @for (record of recoveredLineOrders(); track record.operationId) {
            <details [attr.data-line-order-recovery-state]="record.state">
              <summary>{{ record.state }} · region <code>{{ record.scope.regionId }}</code></summary>
              <p>Capture <code>{{ record.scope.captureId }}</code>, source frame <code>{{ record.scope.frameRef }}</code></p>
              <p><strong>Submitted order</strong> <code data-recovered-submitted-order>{{ record.submitted.join(', ') }}</code></p>
              <p><strong>Expected full order</strong> <code data-recovered-expected-order>{{ record.expected.join(', ') }}</code></p>
              <p><strong>Recorded result</strong> <code data-recovered-result-order>{{ record.resultFull.join(', ') }}</code></p>
            </details>
          }
        </details>
      }
      @if (lineOrderRecoveryStatus()) { <p class="hint" role="status">{{ lineOrderRecoveryStatus() }}</p> }

      <details>
        <summary>Edit history ({{ historyEdits().length }})</summary>
        <ul>
          @for (edit of historyEdits().slice(-8).reverse(); track edit.id) {
            <li><b>{{ edit.kind }}</b> · {{ edit.author }} · {{ edit.at }}</li>
          } @empty {
            <li>No geometry edits recorded yet.</li>
          }
        </ul>
      </details>
      }
    </section>
  `,
  styles: [`
    .scroll { max-height: 70vh; overflow: auto; border: 1px solid #dde; }
    .canvas { position: relative; }
    .canvas img { width: 100%; display: block; }
    .canvas svg { position: absolute; inset: 0; width: 100%; height: 100%; }
    polygon { fill: rgba(40, 120, 220, 0.15); stroke: #2878dc; stroke-width: 2; cursor: move; }
    polygon.sel { fill: rgba(220, 120, 40, 0.25); stroke: #dc7828; }
    .baseline { fill: none; stroke: #dc3c28; stroke-width: 2; pointer-events: none; }
    .vertex-point { fill: #a92e1e; stroke: #fff; stroke-width: 3; cursor: move; touch-action: none; }
    .vertex-point.outline-point { fill: #155e9f; }
    .vertex-point.active-point { fill: #59348d; }
    .vertex-point:focus { stroke: #59348d; stroke-width: 4; }
    polygon.region-outline { fill: rgba(21, 94, 159, 0.08); stroke: #155e9f; stroke-width: 2; stroke-dasharray: 5 3; pointer-events: none; }
    .handle { fill: #fff; stroke: #dc7828; stroke-width: 2; cursor: nwse-resize; }
    .draft { fill: rgba(40, 160, 80, 0.2); stroke: #28a050; stroke-width: 2; stroke-dasharray: 5 3; pointer-events: none; }
    .column-gutter { stroke: #007461; stroke-width: 2.5; stroke-dasharray: 6 4; pointer-events: none; }
    .layout-preview { fill: rgba(0, 116, 97, .12); stroke: #007461; stroke-dasharray: 5 3; pointer-events: none; }
    .picking-gutter { cursor: crosshair; }
    .link { background: none; border: none; color: #334; cursor: pointer; text-decoration: underline; padding: 0; text-align: left; }
    .tools { margin-top: 0.5rem; display: flex; gap: 0.75rem; align-items: center; }
    .hint { color: #667; font-size: 0.85rem; }
  `],
})
export class GeometryEditor implements OnChanges {
  projectId = input.required<string>();
  surfaceId = input.required<string>();
  imageUrl = input.required<string>();
  readOnly = input(false);
  structureBlocked = input(false);
  display = input<CaptureDisplayDescriptor | null>(null);
  pickingColumnGutter = input(false);
  columnGutters = input<readonly number[]>([]);
  layoutPreviewPolygons = input<readonly GeometryPoint[][]>([]);
  columnGutterPicked = output<number>();
  captureSwitchBlocked = output<boolean>();
  imageFailed = output<void>();
  protected readonly rasterLoaded = signal(false);
  protected readonly mixedFrames = signal(false);
  private readonly activeFrame = signal('');
  protected readonly workingDisplay = signal<CaptureDisplayDescriptor | null>(null);
  private readonly unconfirmedGeometry = signal(new Set<string>());
  protected readonly discarding = signal(false);
  private loadedSurfaceLineIds: string[] = [];
  private loadedSurfaceRegionIds: string[] = [];
  private loadedSurfaceRegionOrder: string[] = [];
  private mountedFrameOwner: WorkspaceOwner | null = null;
  private loadedRegionLineIds = new Map<string, string[]>();
  protected readonly frameVerified = computed(() => {
    const display = this.display();
    const draft = this.newLineDraft();
    return !!display && display.orientation === 'raw' && display.projectId === this.projectId()
      && display.surfaceId === this.surfaceId() && display.sourceFrameRef === this.activeFrame()
      && this.sameDisplay(this.workingDisplay(), display)
      && (!draft || draft.display.derivativeId === display.derivativeId)
      && Number.isSafeInteger(display.sourceWidth) && display.sourceWidth > 0
      && Number.isSafeInteger(display.sourceHeight) && display.sourceHeight > 0;
  });
  protected readonly canCreateNewLine = computed(() => {
    const display = this.display();
    return !!display && this.frameVerified() && this.newLineDraft() === null;
  });
  protected readonly locked = computed(() => !this.workspaceCanEdit() || this.readOnly() || !this.frameVerified() || !this.rasterLoaded() || this.discarding());
  lineSelected = output<string>();
  committedGeometry = output<CommittedGeometry>();

  private emitCommittedGeometry({ projectId, surfaceId, sourceFrameRef }: CommittedGeometry): void {
    this.committedGeometry.emit({ projectId, surfaceId, sourceFrameRef });
  }

  protected readonly lines = signal<GeometryLine[]>([]);
  protected readonly regions = signal<GeometryRegion[]>([]);
  protected readonly outlineRegions = computed(() => this.regions().filter(region => {
    if (!region.polygon) return false;
    const count = this.outlineVertices(region.polygon).length;
    return count >= 3 && count <= 256;
  }));
  protected readonly regionOutlineDraft = signal<RegionOutlineDraft | null>(null);
  protected readonly regionOutlinePhase = signal<'ready' | 'reading' | 'saving' | 'check' | 'stale'>('ready');
  protected readonly regionOutlineStatus = signal('');
  protected readonly regionOutlineBusy = computed(() => this.regionOutlinePhase() === 'reading' || this.regionOutlinePhase() === 'saving');
  protected readonly regionOutlineDirty = computed(() => {
    const draft = this.regionOutlineDraft();
    return !!draft && !this.matchesGeometryPoints(draft.polygon, draft.expectedPolygon);
  });
  protected readonly hasRegionOutlineWork = computed(() => this.regionOutlineDirty() || this.regionOutlinePhase() !== 'ready');
  private regionOutlineDrag: { index: number; origin: GeometryPoint; startX: number; startY: number } | null = null;
  protected readonly selectedId = signal<string | null>(null);
  protected readonly selectedGeometryLine = computed(() => this.lines().find(line => line.id === this.selectedId()));
  protected readonly width = signal(0);
  protected readonly height = signal(0);
  protected readonly newLineDraft = signal<NewLineDraft | null>(null);
  protected readonly dirty = computed(() => this.newLineDraft() !== null || this.unconfirmedGeometry().size > 0 || this.lines().some(line => this.isChanged(line)));
  protected readonly canRetryNewLine = computed(() => {
    const draft = this.newLineDraft(); const display = this.display();
    return !!draft && !!display && !this.locked() && !this.changingStructure() && !this.unknownOutcome() && !this.uncertainStructure() && !this.structureBlocked()
      && !this.savingGeometry() && !this.savingOrder() && !this.savingLineOrder()
      && !this.lines().some(line => this.isChanged(line)) && !this.orderDirty() && !this.lineOrderDirty()
      && draft.display.derivativeId === display.derivativeId && draft.display.captureId === display.captureId
      && draft.display.sourceFrameRef === this.activeFrame();
  });
  protected readonly selectedDirty = computed(() => {
    const selected = this.lines().find(line => line.id === this.selectedId());
    return selected !== undefined && (this.isChanged(selected) || this.unconfirmedGeometry().has(selected.id));
  });
  protected readonly savingGeometry = signal(false);
  protected readonly changingStructure = signal(false);
  protected readonly orderDirty = computed(() => this.regions().map(region => region.id).join('|') !== this.originalOrder().join('|'));
  protected readonly lineOrderDirty = computed(() => this.lineOrder().join('|') !== this.originalLineOrder().join('|'));
  protected readonly savingOrder = signal(false);
  protected readonly savingLineOrder = signal(false);
  protected readonly mode = signal<GeometryMode>('move');
  protected readonly vertexMode = computed(() => {
    const mode = this.mode();
    return mode === 'baseline' || mode === 'polygon' ? mode : null;
  });
  protected readonly activeVertexKind = computed(() => {
    const kind = this.vertexMode();
    return kind && this.canAdjustVertices(kind) ? kind : null;
  });
  protected readonly vertexLabel = computed(() => this.vertexMode() === 'baseline' ? 'Baseline' : 'Outline');
  protected readonly vertexHandleRadius = computed(() => Math.max(5, this.width() / 300));
  private readonly vertexSelection = signal<{ lineId: string; index: number } | null>(null);
  protected readonly activeVertexPoint = computed(() => {
    const active = this.vertexSelection();
    const line = this.selectedGeometryLine();
    const kind = this.activeVertexKind();
    return active && kind && line?.id === active.lineId && active.index < this.editableVertices(line, kind).length
      ? active.index : null;
  });
  protected readonly canInsertVertex = computed(() => {
    const index = this.activeVertexPoint();
    return index !== null && (this.vertexMode() === 'polygon' || index + 1 < (this.selectedGeometryLine()?.baseline.length ?? 0));
  });
  protected readonly canDeleteVertex = computed(() => {
    const kind = this.activeVertexKind();
    const line = this.selectedGeometryLine();
    return kind && line && this.activeVertexPoint() !== null
      && this.editableVertices(line, kind).length > (kind === 'polygon' ? 3 : 2);
  });
  protected readonly drawRect = signal<{ x: number; y: number; width: number; height: number } | null>(null);
  protected readonly actionStatus = signal('');
  protected readonly regionDraftCopyStatus = signal('');
  protected readonly regionOrderRecoveryStatus = signal('');
  protected readonly recoveredRegionOrders = signal<readonly GeometryRegionOrderRecoveryObservation[]>([]);
  protected readonly lineGeometryRecoveryStatus = signal('');
  protected readonly recoveredLineGeometry = signal<readonly LineGeometryRecoveryObservation[]>([]);
  protected readonly lineCreationRecoveryStatus = signal('');
  protected readonly recoveredLineCreations = signal<readonly LineCreationRecoveryObservation[]>([]);
  protected readonly lineRestructureRecoveryStatus = signal('');
  protected readonly recoveredLineRestructures = signal<readonly LineRestructureRecoveryObservation[]>([]);
  protected readonly lineOrderRecoveryStatus = signal('');
  protected readonly recoveredLineOrders = signal<readonly GeometryOrderRecoveryObservation[]>([]);
  protected readonly recoveryCopyBusy = signal(false);
  protected readonly recoveryCopyStatus = signal('');
  protected readonly recoveryStorageChanged = signal(false);
  protected readonly recoveryStorageStatus = signal('');
  protected readonly hasRecoveredEvidence = computed(() => this.recoveredRegionOrders().length > 0
    || this.recoveredLineGeometry().length > 0 || this.recoveredLineCreations().length > 0
    || this.recoveredLineRestructures().length > 0 || this.recoveredLineOrders().length > 0);
  protected readonly zoom = signal(1);
  protected readonly unplaced = signal<{ lineId: string; order: number; referenceText: string }[]>([]);
  protected readonly placingLineId = signal<string | null>(null);
  protected readonly historyEdits = signal<{
    id: string; kind: string; at: string; author: string; lineId?: string; regionId?: string;
  }[]>([]);
  private drawStart: { x: number; y: number } | null = null;
  protected readonly lineOrder = signal<string[]>([]);
  private readonly lineOrderRegionId = signal('');
  protected readonly history = signal<GeometryLine[][]>([]);
  private pendingSnapshot: GeometryLine[] | null = null;
  private readonly original = signal(new Map<string, GeometryLine>());
  private readonly originalOrder = signal<string[]>([]);
  private readonly originalLineOrder = signal<string[]>([]);
  private drag: DragState | null = null;
  private loadGeneration = 0;
  private recoveryStorageGeneration = 0;
  private recoveryCopyAttempt = 0;
  private loadedProjectGeneration = -1;
  private freshLoadPending = false;
  private geometrySaveAttempt = 0;
  private lineCreationAttempt = 0;
  private lineRestructureAttempt = 0;
  private regionOrderAttempt = 0;
  private lineOrderAttempt = 0;
  private historyGeneration = 0;
  private discardGeneration = 0;
  private readonly destroyRef = inject(DestroyRef);
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);

  private readonly baseApi: ApiClient;
  private lineOrderRecovery: GeometryOrderRecoveryStore | null = null;
  private lineOrderRecoveryLoad: Promise<GeometryOrderRecoveryStore> | null = null;
  private regionOrderRecovery: GeometryRegionOrderRecoveryStore | null = null;
  private regionOrderRecoveryLoad: Promise<GeometryRegionOrderRecoveryStore> | null = null;
  private lineGeometryRecovery: LineGeometryRecoveryStore | null = null;
  private lineGeometryRecoveryLoad: Promise<LineGeometryRecoveryStore> | null = null;
  private lineCreationRecovery: LineCreationRecoveryStore | null = null;
  private lineCreationRecoveryLoad: Promise<LineCreationRecoveryStore> | null = null;
  private lineRestructureRecovery: LineRestructureRecoveryStore | null = null;
  private lineRestructureRecoveryLoad: Promise<LineRestructureRecoveryStore> | null = null;
  private readonly scope: WorkspaceComponentScope;
  private initialized = false;
  private scopeVersion = 0;
  protected readonly inputQuarantined = signal(false);
  protected readonly unknownOutcome = signal(false);
  private readonly uncertainOrder = signal(false);
  private readonly uncertainLineOrder = signal(false);
  protected readonly uncertainStructure = signal(false);
  private pendingGeometryWrite: { line: GeometryLine; expected: { polygon: GeometryPoint[]; baseline: GeometryPoint[] }; display: CaptureDisplayDescriptor } | null = null;
  private pendingStructureWrite: unknown = null;
  private pendingOrderWrite: OrderRequest | null = null;
  private readonly unknownRegionOrder = signal<OrderRequest | null>(null);
  private pendingLineOrderWrite: LineOrderRequest | null = null;
  private readonly unknownLineOrder = signal<LineOrderRequest | null>(null);
  private readonly unresolvedWrites: unknown[] = [];
  protected workspaceAvailable(): boolean {
    const active = this.scope.active();
    if (this.inputQuarantined()) this.scope.concealNow();
    return active && !this.inputQuarantined();
  }
  protected workspaceCanEdit(): boolean { return this.workspaceAvailable() && !this.readOnly() && this.scope.mayEdit() && !this.recoveryStorageChanged(); }
  private sameOwner(a: WorkspaceOwner | null | undefined, b: WorkspaceOwner | null | undefined): boolean {
    return !!a && !!b && a.workspaceNamespace === b.workspaceNamespace && a.accountId === b.accountId;
  }
  private recoveredContextCurrent(generation: number, display: CaptureDisplayDescriptor, owner: WorkspaceOwner): boolean {
    return generation === this.loadGeneration && !this.freshLoadPending && this.loadedProjectGeneration === generation
      && this.workspaceAvailable() && this.frameVerified() && this.rasterLoaded()
      && this.sameDisplayEvidence(display, this.display()) && this.sameOwner(owner, this.scope.access?.owner())
      && this.sameOwner(owner, this.mountedFrameOwner);
  }
  private concealRecoveredEvidence(): void {
    this.recoveryCopyAttempt++;
    this.recoveredRegionOrders.set([]); this.recoveredLineGeometry.set([]); this.recoveredLineCreations.set([]);
    this.recoveredLineRestructures.set([]); this.recoveredLineOrders.set([]);
    this.recoveryCopyBusy.set(false); this.recoveryCopyStatus.set('');
  }
  private clearRecoveredEvidence(preserveStatus = false): void {
    this.concealRecoveredEvidence();
    this.recoveryStorageChanged.set(false); this.recoveryStorageStatus.set('');
    if (!preserveStatus) {
      this.regionOrderRecoveryStatus.set(''); this.lineGeometryRecoveryStatus.set('');
      this.lineCreationRecoveryStatus.set(''); this.lineRestructureRecoveryStatus.set(''); this.lineOrderRecoveryStatus.set('');
    }
    this.mountedFrameOwner = null; this.loadedProjectGeneration = -1; this.freshLoadPending = false;
  }
  private get api(): ApiClient {
    const project = this.projectId(), surface = this.surfaceId(), version = this.scopeVersion;
    if (!this.workspaceAvailable()) return this.baseApi.forWorkspaceRequest({ credential: '', current: () => false });
    return this.scope.request(this.baseApi, project, () => this.projectId() === project && this.surfaceId() === surface && this.scopeVersion === version && !this.inputQuarantined());
  }
  private onWorkspaceState(state: WorkspaceAccessState): void {
    this.presentOrderEvidence(false);
    if (state.status !== 'active') {
      this.retainPendingOnBoundary();
      return;
    }
    if (!this.initialized || !this.workspaceAvailable()) return;
    if (!this.frameHasWork()) {
      const display = this.display();
      if (this.validDisplay(display)) this.adoptDisplay(display);
      this.reload();
    } else this.actionStatus.set('Access restored. Your original-frame drafts and unconfirmed writes are retained.');
  }

  private retainPendingOnBoundary(): void {
    this.clearRecoveredEvidence();
    this.regionDraftCopyStatus.set('');
    this.closeGestureForRefresh();
    if (this.pendingGeometryWrite || this.pendingOrderWrite || this.pendingLineOrderWrite || this.pendingStructureWrite) this.unknownOutcome.set(true);
    if (this.pendingGeometryWrite) {
      this.unresolvedWrites.push(this.pendingGeometryWrite);
      const id = this.pendingGeometryWrite.line.id;
      this.unconfirmedGeometry.update(ids => new Set(ids).add(id));
    }
    if (this.savingOrder()) { this.uncertainOrder.set(true); this.retainRegionOrder(true); }
    if (this.savingLineOrder()) { this.uncertainLineOrder.set(true); this.retainLineOrder(true); }
    if (this.pendingStructureWrite) { this.uncertainStructure.set(true); this.unresolvedWrites.push(this.pendingStructureWrite); }
    this.pendingStructureWrite = null;
    this.pendingGeometryWrite = null; this.pendingOrderWrite = null; this.pendingLineOrderWrite = null;
    this.geometrySaveAttempt++; this.lineCreationAttempt++; this.lineRestructureAttempt++; this.regionOrderAttempt++; this.lineOrderAttempt++;
    this.loadGeneration++; this.historyGeneration++; this.discardGeneration++;
    this.savingGeometry.set(false); this.savingOrder.set(false); this.savingLineOrder.set(false);
    this.changingStructure.set(false); this.discarding.set(false); this.rasterLoaded.set(false);
  }

  constructor(api: ApiClient) {
    this.baseApi = api;
    this.scope = new WorkspaceComponentScope(state => this.onWorkspaceState(state));
    if (typeof window !== 'undefined') {
      window.addEventListener('storage', this.onRecoveryStorage);
      this.destroyRef.onDestroy(() => window.removeEventListener('storage', this.onRecoveryStorage));
    }
    effect(() => this.captureSwitchBlocked.emit(this.frameHasWork()));
  }

  private readonly onRecoveryStorage = (event: StorageEvent): void => {
    if (event.storageArea !== localStorage) return;
    if (event.key !== null && !RECOVERY_STORAGE_PREFIXES.some(prefix => event.key!.startsWith(prefix))) return;
    this.recoveryStorageGeneration++;
    this.concealRecoveredEvidence();
    this.regionOrderRecoveryStatus.set(''); this.lineGeometryRecoveryStatus.set('');
    this.lineCreationRecoveryStatus.set(''); this.lineRestructureRecoveryStatus.set(''); this.lineOrderRecoveryStatus.set('');
    this.recoveryStorageChanged.set(true);
    this.recoveryStorageStatus.set('Local recovery evidence changed in another tab. Refresh it before editing or downloading.');
  };

  ngOnChanges(changes: SimpleChanges): void {
    const scopeChanged = !!changes['projectId'] || !!changes['surfaceId'];
    if (scopeChanged || changes['display']) this.presentOrderEvidence(false);
    const scopeChangedWithWork = this.initialized && scopeChanged && this.frameHasWork();
    if (changes['projectId'] || changes['surfaceId']) this.scopeVersion++;
    this.initialized = true;
    if (scopeChangedWithWork) {
      this.inputQuarantined.set(true); this.scope.concealNow();
      if (this.pendingOrderWrite || this.pendingLineOrderWrite) this.retainPendingOnBoundary();
      return;
    }
    if (!this.workspaceAvailable()) return;
    if (changes['imageUrl']) this.rasterLoaded.set(false);
    const display = this.display();
    const valid = this.validDisplay(display);
    if (!scopeChanged && (changes['imageUrl'] || !valid || !this.sameDisplay(this.workingDisplay(), display)))
      this.closeGestureForRefresh();
    if (!scopeChanged && valid && !this.sameDisplay(this.workingDisplay(), display) && (this.frameHasWork() || this.drag !== null)) {
      this.actionStatus.set('The source image changed. Your draft remains in its original frame; explicitly discard or reconcile it before adopting the new source.');
      return;
    }
    if (scopeChanged) {
      this.discardGeneration++; this.discarding.set(false);
      this.adoptDisplay(valid ? display : null); this.clearFrameView(); this.reload();
    } else if (valid && !this.sameDisplay(this.workingDisplay(), display)) {
      this.adoptDisplay(display); this.clearFrameView(); this.reload();
    }
  }

  hasNavigationWork(): boolean { return this.frameHasWork(); }

  private frameHasWork(): boolean {
    return this.dirty() || this.orderDirty() || this.lineOrderDirty() || this.savingGeometry()
      || this.savingOrder() || this.savingLineOrder() || this.changingStructure() || this.discarding() || this.drawRect() !== null
      || this.unknownOutcome() || this.uncertainOrder() || this.uncertainLineOrder() || this.uncertainStructure() || this.hasRegionOutlineWork();
  }

  private validDisplay(display: CaptureDisplayDescriptor | null): display is CaptureDisplayDescriptor {
    return !!display && display.projectId === this.projectId() && display.surfaceId === this.surfaceId()
      && display.orientation === 'raw' && Number.isSafeInteger(display.sourceWidth) && display.sourceWidth > 0
      && Number.isSafeInteger(display.sourceHeight) && display.sourceHeight > 0;
  }

  private sameDisplay(a: CaptureDisplayDescriptor | null, b: CaptureDisplayDescriptor | null): boolean {
    return !!a && !!b && a.projectId === b.projectId && a.surfaceId === b.surfaceId && a.captureId === b.captureId
      && a.sourceFrameRef === b.sourceFrameRef && a.sourceWidth === b.sourceWidth && a.sourceHeight === b.sourceHeight
      && a.derivativeId === b.derivativeId;
  }

  private sameDisplayEvidence(a: CaptureDisplayDescriptor | null, b: CaptureDisplayDescriptor | null): boolean {
    return this.sameDisplay(a, b) && !!a && !!b
      && a.recordedSourceChecksum.algorithm === b.recordedSourceChecksum.algorithm
      && a.recordedSourceChecksum.digest === b.recordedSourceChecksum.digest
      && a.observedSourceChecksum.algorithm === b.observedSourceChecksum.algorithm
      && a.observedSourceChecksum.digest === b.observedSourceChecksum.digest
      && a.displayChecksum.algorithm === b.displayChecksum.algorithm
      && a.displayChecksum.digest === b.displayChecksum.digest;
  }
  private adoptDisplay(display: CaptureDisplayDescriptor | null): void {
    this.workingDisplay.set(display ? { ...display, recordedSourceChecksum: { ...display.recordedSourceChecksum },
      observedSourceChecksum: { ...display.observedSourceChecksum }, displayChecksum: { ...display.displayChecksum } } : null);
    this.activeFrame.set(display?.sourceFrameRef ?? '');
    this.width.set(display?.sourceWidth ?? 0); this.height.set(display?.sourceHeight ?? 0);
  }

  private adoptCurrentDisplayIfIdle(): boolean {
    const display = this.display();
    if (!this.validDisplay(display) || this.sameDisplay(this.workingDisplay(), display) || this.frameHasWork() || this.drag) return false;
    this.adoptDisplay(display); this.clearFrameView(); this.reload(); return true;
  }

  private closeGestureForRefresh(): void {
    this.regionOutlineDrag = null;
    if (this.regionOutlinePhase() === 'saving') this.regionOutlineUnconfirmed();
    if (this.regionOutlinePhase() === 'reading') this.regionOutlinePhase.set(this.regionOutlineDraft() ? 'check' : 'ready');
    if (this.drag && this.pendingSnapshot && JSON.stringify(this.pendingSnapshot) !== JSON.stringify(this.snapshot()))
      this.history.update(stack => [...stack, this.pendingSnapshot!]);
    this.drag = null; this.pendingSnapshot = null;
    const rect = this.drawRect();
    this.drawStart = null; this.drawRect.set(null);
    if (rect && rect.width >= 4 && rect.height >= 4) this.createLine(rect, true);
  }

  private clearFrameView(): void {
    this.clearRecoveredEvidence();
    this.mountedFrameOwner = null;
    this.regionDraftCopyStatus.set('');
    this.regionOrderRecoveryStatus.set('');
    this.recoveredRegionOrders.set([]);
    this.lineGeometryRecoveryStatus.set('');
    this.recoveredLineGeometry.set([]);
    this.lineCreationRecoveryStatus.set('');
    this.recoveredLineCreations.set([]);
    this.lineRestructureRecoveryStatus.set('');
    this.recoveredLineRestructures.set([]);
    this.lineOrderRecoveryStatus.set('');
    this.recoveredLineOrders.set([]);
    this.unknownRegionOrder.set(null);
    this.unknownLineOrder.set(null);
    this.newLineDraft.set(null);
    this.unconfirmedGeometry.set(new Set());
    this.uncertainOrder.set(false); this.uncertainLineOrder.set(false); this.uncertainStructure.set(false); this.pendingStructureWrite = null; this.unresolvedWrites.length = 0;
    this.lines.set([]);
    this.original.set(new Map());
    this.regions.set([]);
    this.regionOutlineDraft.set(null);
    this.regionOutlinePhase.set('ready');
    this.regionOutlineStatus.set('');
    this.originalOrder.set([]);
    this.originalLineOrder.set([]);
    this.lineOrder.set([]);
    this.lineOrderRegionId.set('');
    this.selectedId.set(null);
    this.placingLineId.set(null);
    this.history.set([]);
    this.historyEdits.set([]);
    this.unplaced.set([]);
    this.pendingSnapshot = null;
    this.drag = null;
    this.actionStatus.set('');
    this.changingStructure.set(false);
    this.setMode('move');
  }

  private loadHistory(): void {
    const surfaceId = this.surfaceId();
    const generation = this.loadGeneration;
    const request = ++this.historyGeneration;
    const current = () => generation === this.loadGeneration && request === this.historyGeneration;
    this.api.geometryHistory(surfaceId).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: edits => { if (current()) this.historyEdits.set(edits); },
      error: () => { if (current()) this.historyEdits.set([]); },
    });
    this.api.unplacedLines(surfaceId).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: lines => { if (current()) this.unplaced.set(lines.filter(item => this.lines().some(line => line.id === item.lineId))); },
      error: () => { if (current()) this.unplaced.set([]); },
    });
  }

  protected selectUnplaced(lineId: string): void {
    if (!this.workspaceAvailable()) return;
    if (this.discarding()) return;
    this.placingLineId.set(lineId);
    this.selectedId.set(lineId);
    this.lineGeometryRecoveryStatus.set('');
    this.refreshRecoveredLineGeometry(lineId);
    this.actionStatus.set('draw a box for the selected text line');
    this.setMode('draw');
  }

  private loadFrom(payload: ProjectPayload): void {
    const surface = payload.objects.flatMap(o => o.surfaces).find(s => s.id === this.surfaceId());
    if (!surface) {
      this.freshLoadPending = false; this.loadedProjectGeneration = -1; this.clearRecoveredEvidence();
      if (!this.pendingStructureWrite) this.changingStructure.set(false);
      this.actionStatus.set('surface geometry is unavailable');
      return;
    }
    this.loadedSurfaceLineIds = surface.lines.map(line => line.id);
    this.loadedSurfaceRegionIds = surface.regions.map(region => region.id);
    this.loadedSurfaceRegionOrder = surface.regions.map(region => ({ id: region.id, rank: region.readingOrderIndex ?? null }))
      .sort((a, b) => a.rank === null ? (b.rank === null ? 0 : -1) : b.rank === null ? 1 : a.rank - b.rank).map(region => region.id);
    this.loadedRegionLineIds = new Map(surface.regions.map(region => [region.id,
      surface.lines.filter(line => line.regionId === region.id).map(line => line.id)]));
    if (!this.activeFrame()) {
      this.freshLoadPending = false; this.loadedProjectGeneration = -1; this.clearRecoveredEvidence();
      return;
    }
    const owner = this.scope.access?.projectId() === payload.id && payload.id === this.projectId()
      ? this.scope.access.owner() : null;
    this.mountedFrameOwner = owner ? { workspaceNamespace: owner.workspaceNamespace, accountId: owner.accountId } : null;
    this.freshLoadPending = false;
    this.loadedProjectGeneration = owner ? this.loadGeneration : -1;
    this.mixedFrames.set(surface.lines.some(line => line.frameRef !== this.activeFrame())
      || surface.regions.some(region => region.frameRef !== this.activeFrame()));
    const lines = surface.lines.filter(line => line.frameRef === this.activeFrame()).map(l => ({
      id: l.id,
      regionId: l.regionId,
      frameRef: l.frameRef,
      polygon: ((l as { polygon?: GeometryPoint[] }).polygon ?? []).map(p => ({ ...p })),
      baseline: ((l as { baseline?: GeometryPoint[] }).baseline ?? []).map(p => ({ ...p })),
    }));
    const regions = surface.regions.filter(region => region.frameRef === this.activeFrame()).map(r => ({
      id: r.id,
      frameRef: r.frameRef,
      readingOrderIndex: (r as { readingOrderIndex?: number }).readingOrderIndex ?? null,
      polygon: r.polygon?.map(point => ({ ...point })),
    })).sort((a, b) => a.readingOrderIndex === null ? (b.readingOrderIndex === null ? 0 : -1)
      : b.readingOrderIndex === null ? 1 : a.readingOrderIndex - b.readingOrderIndex);

    this.lines.set(lines);
    this.original.set(new Map(lines.map(line => [line.id, this.clone(line)])));
    this.regions.set(regions);
    this.originalOrder.set(regions.map(r => r.id));
    const firstRegion = regions[0]?.id;
    this.lineOrderRegionId.set(firstRegion ?? '');
    this.lineOrder.set(lines.filter(l => l.regionId === firstRegion).map(l => l.id));
    this.originalLineOrder.set([...this.lineOrder()]);
    this.history.set([]);
    if (this.adoptCurrentDisplayIfIdle()) return;
    this.loadHistory();
    this.refreshRecoveredRegionOrders(false);
    this.refreshRecoveredLineOrders(false);
    this.refreshRecoveredLineCreations(false);
    this.refreshRecoveredLineRestructures(false);
  }

  protected onImage(event: Event): void {
    if (!this.workspaceAvailable()) return;
    const img = event.target as HTMLImageElement;
    if (img.getAttribute('src') !== this.imageUrl()) return;
    const display = this.display();
    if (!display) return; // An unverified remote image has no editable source frame.
    if (img.naturalWidth !== display.displayWidth || img.naturalHeight !== display.displayHeight) {
      this.rasterLoaded.set(false); this.imageFailed.emit(); return;
    }
    this.rasterLoaded.set(true);
    this.refreshRecoveredRegionOrders(false);
    this.refreshRecoveredLineOrders(false);
    this.refreshRecoveredLineCreations(false);
    this.refreshRecoveredLineRestructures(false);
  }

  protected onImageError(event: Event): void {
    if (!this.workspaceAvailable()) return;
    if ((event.target as HTMLImageElement).getAttribute('src') !== this.imageUrl()) return;
    this.rasterLoaded.set(false); this.imageFailed.emit();
  }

  gutterAnalysisImage(width: number): ImageData | null {
    const display = this.display();
    if (!display || !this.workspaceAvailable() || !this.frameVerified() || !this.rasterLoaded()
        || display.sourceWidth < width) return null;
    const image = this.element.nativeElement.querySelector<HTMLImageElement>('img[alt="surface capture"]');
    if (!image || image.getAttribute('src') !== this.imageUrl()
        || image.naturalWidth !== display.displayWidth || image.naturalHeight !== display.displayHeight) return null;

    const height = Math.round(width * display.sourceHeight / display.sourceWidth);
    if (height < 32 || height > 2048) return null;
    const canvas = image.ownerDocument.createElement('canvas');
    canvas.width = width;
    canvas.height = height;
    const ctx = canvas.getContext('2d');
    if (!ctx) return null;
    ctx.imageSmoothingQuality = 'high';
    ctx.drawImage(image, 0, 0, width, height);
    return ctx.getImageData(0, 0, width, height);
  }

  protected geometryPoints(points: readonly GeometryPoint[]): string {
    return points.map(point => `${point.x},${point.y}`).join('; ');
  }

  protected polygonPoints(line: { polygon: GeometryPoint[] }): string {
    return line.polygon.map(p => `${p.x},${p.y}`).join(' ');
  }

  protected baselinePoints(line: { baseline: GeometryPoint[] }): string {
    return line.baseline.map(p => `${p.x},${p.y}`).join(' ');
  }

  protected fitZoom(): void { if (this.workspaceAvailable()) this.zoom.set(1); }
  protected onOrderRegion(event: Event): void {
    const target = event.target as HTMLSelectElement;
    if (!this.workspaceAvailable()) { target.value = this.activeRegionId(); return; }
    this.selectOrderRegion(target.value);
    target.value = this.activeRegionId();
  }

  protected zoomBy(delta: number): void {
    if (!this.workspaceAvailable()) return;
    this.zoom.set(Math.min(4, Math.max(0.5, this.zoom() + delta)));
  }

  protected setMode(mode: GeometryMode): void {
    if (!this.workspaceAvailable()) return;
    this.vertexSelection.set(null);
    this.clearOutlineError();
    this.mode.set(mode);
    this.drawRect.set(null);
    this.drawStart = null;
  }

  protected onSvgDown(event: PointerEvent): void {
    if (this.mode() === 'region' || this.regionOutlineBusy()) return;
    if (this.pickingColumnGutter()) {
      if (this.workspaceAvailable() && this.scope.mayEdit() && !this.recoveryStorageChanged()
          && !this.structureBlocked() && this.frameVerified() && this.rasterLoaded()
          && event.button === 0 && event.target === event.currentTarget) {
        const point = this.dragFor(event);
        if (point) this.columnGutterPicked.emit(Math.round(point.startX));
      }
      return;
    }
    if (!this.workspaceCanEdit()) return;
    if (this.locked() || this.changingStructure() || this.newLineDraft() || this.mode() !== 'draw' || event.target !== event.currentTarget) return;
    const point = this.dragFor(event);
    if (!point) return;
    this.drawStart = { x: point.startX, y: point.startY };
    this.drawRect.set({ x: point.startX, y: point.startY, width: 0, height: 0 });
  }

  protected onDown(event: PointerEvent, line: GeometryLine): void {
    if (!this.workspaceAvailable()) return;
    if (this.changingStructure() || this.mode() === 'region' || this.regionOutlineBusy()) return;
    if (this.newLineDraft()) {
      this.selectedId.set(line.id); // Resolve other retained geometry without discarding the unsent box.
      this.refreshRecoveredLineGeometry(line.id);
      if (this.locked()) this.lineSelected.emit(line.id);
      return;
    }
    if (this.mode() === 'draw') return;
    this.selectedId.set(line.id);
    this.refreshRecoveredLineGeometry(line.id);
    if (this.locked()) {
      this.lineSelected.emit(line.id);
      return;
    }
    if (this.mode() === 'move') this.startDrag(event, line, 'move', -1);
  }

  protected onResizeDown(event: PointerEvent, line: GeometryLine, corner: number): void {
    if (!this.workspaceCanEdit()) return;
    if (this.locked() || this.mode() !== 'move' || this.changingStructure() || this.newLineDraft() || this.regionOutlineBusy()) return;
    event.stopPropagation();
    this.selectedId.set(line.id);
    this.refreshRecoveredLineGeometry(line.id);
    this.startDrag(event, line, 'resize', corner);
  }

  protected canOpenRegionOutline(): boolean {
    return this.workspaceCanEdit() && !this.locked() && !this.structureBlocked() && !this.pickingColumnGutter()
      && !this.frameHasWork() && !this.drag && !this.freshLoadPending && this.outlineRegions().length > 0;
  }

  protected openRegionOutline(): void {
    if (!this.canOpenRegionOutline()) return;
    const preferred = this.selectedGeometryLine()?.regionId ?? this.activeRegionId();
    const region = this.outlineRegions().find(candidate => candidate.id === preferred) ?? this.outlineRegions()[0];
    this.readRegionOutline(region.id);
  }

  protected checkRegionOutline(): void {
    const draft = this.regionOutlineDraft();
    if (draft && this.regionOutlinePhase() === 'check') this.readRegionOutline(draft.regionId, draft);
  }

  private readRegionOutline(regionId: string, pending?: RegionOutlineDraft): void {
    const display = this.workingDisplay();
    if (!display || !this.rasterLoaded() || !this.frameVerified()) return;
    const generation = this.loadGeneration;
    const intent = this.scope.capture(display.projectId, () => generation === this.loadGeneration
      && this.sameDisplayEvidence(display, this.display()) && this.surfaceId() === display.surfaceId);
    if (!intent?.current()) return;
    this.actionStatus.set('');
    this.regionOutlinePhase.set('reading');
    this.baseApi.forWorkspaceRequest(intent).loadProjectFresh(display.projectId, undefined, display.surfaceId).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => {
        if (!intent.current() || this.regionOutlinePhase() !== 'reading') return;
        this.regionOutlinePhase.set(pending ? 'check' : 'ready');
        const message = 'Could not read the current region outline in this capture.';
        if (pending) this.regionOutlineStatus.set(message); else this.actionStatus.set(message);
      }),
    ).subscribe({
      next: payload => {
        if (!intent.current() || this.regionOutlinePhase() !== 'reading') return;
        if (typeof payload?.version !== 'number' || !Number.isSafeInteger(payload.version) || payload.version < 1
            || !uniqueWorkspaceProject(payload, display.projectId)) return;
        const surface = payload.objects.flatMap(object => object.surfaces).find(candidate => candidate.id === display.surfaceId);
        const region = surface?.regions.find(candidate => candidate.id === regionId && candidate.frameRef === display.sourceFrameRef);
        const polygon = region?.polygon;
        if (!polygon || this.outlineVertices(polygon).length < 3 || this.outlineVertices(polygon).length > 256) return;
        if (pending) {
          const observed = payload.version > pending.expectedVersion && this.matchesGeometryPoints(polygon, pending.polygon);
          const unchanged = payload.version === pending.expectedVersion && this.matchesGeometryPoints(polygon, pending.expectedPolygon);
          if (unchanged) {
            this.regionOutlinePhase.set('ready');
            this.regionOutlineStatus.set('The saved outline still matches the original. You can retry this draft.');
            return;
          }
          if (!observed) {
            this.regionOutlinePhase.set('stale');
            this.regionOutlineStatus.set('The project changed. Discard this draft and reopen the current outline to edit it.');
            return;
          }
          this.emitCommittedGeometry(display);
        }
        this.loadFrom(payload);
        this.setMode('region');
        this.setRegionOutline(regionId, polygon, payload.version);
        if (pending) this.regionOutlineStatus.set('The saved outline matches this draft.');
      },
      error: () => {}, // The finalizer retains the draft and reports an unreadable current value.
    });
  }

  protected onOutlineRegion(event: Event): void {
    const select = event.target as HTMLSelectElement;
    const draft = this.regionOutlineDraft();
    if (!draft) return;
    const polygon = this.outlineRegions().find(region => region.id === select.value)?.polygon;
    if (polygon && this.canMoveRegionOutline() && !this.regionOutlineDirty())
      this.setRegionOutline(select.value, polygon, draft.expectedVersion);
    else select.value = draft.regionId;
  }

  private setRegionOutline(regionId: string, polygon: GeometryPoint[], version: number): void {
    this.regionOutlineDraft.set({ regionId, expectedVersion: version, expectedPolygon: polygon, polygon });
    this.regionOutlinePhase.set('ready');
    this.regionOutlineStatus.set('');
  }

  protected closeRegionOutline(): void {
    if (!this.workspaceAvailable() || this.regionOutlineBusy()) return;
    const refresh = this.regionOutlinePhase() !== 'ready';
    this.regionOutlineDraft.set(null);
    this.regionOutlinePhase.set('ready');
    this.regionOutlineStatus.set('');
    this.regionOutlineDrag = null;
    this.setMode('move');
    if (!this.adoptCurrentDisplayIfIdle() && refresh) this.reload();
  }

  protected canMoveRegionOutline(): boolean {
    return this.mode() === 'region' && this.regionOutlinePhase() === 'ready' && !this.locked()
      && !this.structureBlocked() && !this.pickingColumnGutter() && this.sameDisplayEvidence(this.workingDisplay(), this.display());
  }

  protected outlineVertices(polygon: GeometryPoint[]): GeometryPoint[] {
    const first = polygon[0], last = polygon.at(-1);
    return first && last && first.x === last.x && first.y === last.y ? polygon.slice(0, -1) : polygon;
  }

  protected onRegionVertexDown(event: PointerEvent, index: number): void {
    if (event.button !== 0 || this.regionOutlineDrag || !this.workspaceCanEdit() || !this.canMoveRegionOutline()) return;
    const draft = this.regionOutlineDraft(), start = this.dragFor(event);
    const origin = draft?.polygon[index];
    if (!start || !origin) return;
    event.stopPropagation();
    (event.target as Element).setPointerCapture?.(event.pointerId);
    this.regionOutlineDrag = { ...start, index, origin };
  }

  protected onRegionVertexKey(event: KeyboardEvent, index: number): void {
    const direction = vertexArrows.get(event.key);
    if (!direction || event.repeat || event.altKey || event.ctrlKey || event.metaKey || this.regionOutlineDrag
        || !this.workspaceCanEdit() || !this.canMoveRegionOutline()) return;
    const point = this.regionOutlineDraft()?.polygon[index];
    if (!point) return;
    event.preventDefault();
    const step = event.shiftKey ? 10 : 1;
    this.moveRegionVertex(index, point.x + direction.x * step, point.y + direction.y * step);
  }

  private moveRegionVertex(index: number, x: number, y: number): void {
    const draft = this.regionOutlineDraft();
    if (!draft) return;
    const vertices = this.outlineVertices(draft.polygon);
    const moved = { x: Math.max(0, Math.min(this.width(), x)), y: Math.max(0, Math.min(this.height(), y)) };
    const updated = vertices.map((point, i) => i === index ? moved : point);
    if (!validLinePolygonEdit(updated, [(index - 1 + updated.length) % updated.length, index])) {
      this.regionOutlineStatus.set(invalidOutline);
      return;
    }
    const polygon = vertices === draft.polygon ? updated : [...updated, updated[0]];
    this.regionOutlineDraft.set({ ...draft, polygon });
    this.regionOutlineStatus.set(this.regionOutlineDirty() ? 'Unsaved region outline.' : '');
  }

  protected saveRegionOutline(): void {
    const draft = this.regionOutlineDraft(), display = this.workingDisplay();
    if (!draft || !display || this.regionOutlineDrag || !this.workspaceCanEdit() || !this.canMoveRegionOutline() || !this.regionOutlineDirty()) return;
    const intent = this.scope.capture(display.projectId, () => this.regionOutlineDraft() === draft
      && this.sameDisplayEvidence(display, this.display()) && this.surfaceId() === display.surfaceId);
    if (!intent?.current()) return;
    this.regionOutlinePhase.set('saving');
    this.regionOutlineStatus.set('Saving region outline…');
    this.baseApi.forWorkspaceRequest(intent).updateCaptureRegionOutline(display, draft.regionId, draft.polygon,
      draft.expectedPolygon, draft.expectedVersion).pipe(takeUntilDestroyed(this.destroyRef), finalize(() => {
      if (intent.current() && this.regionOutlinePhase() === 'saving') this.regionOutlineUnconfirmed();
    })).subscribe({
      next: receipt => {
        if (!intent.current() || this.regionOutlinePhase() !== 'saving') return;
        if (receipt?.version !== draft.expectedVersion + 1 || receipt.regionId !== draft.regionId
            || receipt.frameRef !== display.sourceFrameRef || !this.matchesGeometryPoints(receipt.polygon, draft.polygon)) return;
        this.regions.update(regions => regions.map(region => region.id === draft.regionId ? { ...region, polygon: draft.polygon } : region));
        this.setRegionOutline(draft.regionId, draft.polygon, receipt.version);
        this.regionOutlineStatus.set('Region outline saved.');
        this.loadHistory();
        this.emitCommittedGeometry(display);
      },
      error: (error) => {
        if (!intent.current() || this.regionOutlinePhase() !== 'saving') return;
        if (error?.status === 409 || error?.status === 412) {
          this.regionOutlinePhase.set('stale');
          this.regionOutlineStatus.set('The workspace changed. Discard this draft and reopen the current outline to edit it.');
        } else if (error?.status === 400 || error?.status === 422) {
          this.regionOutlinePhase.set('ready');
          this.regionOutlineStatus.set(typeof error.error?.message === 'string' ? error.error.message : 'The outline could not be saved. Check its shape and source frame.');
        } else this.regionOutlineUnconfirmed();
      },
    });
  }

  private regionOutlineUnconfirmed(): void {
    this.regionOutlinePhase.set('check');
    this.regionOutlineStatus.set('The save is unconfirmed. Check the saved outline before retrying.');
  }

  protected canAdjustVertices(kind: VertexKind): boolean {
    const line = this.selectedGeometryLine();
    return !!line && this.editableVertices(line, 'polygon').length >= 3 && (kind === 'polygon' || line.baseline.length >= 2)
      && !this.locked() && !this.savingGeometry() && !this.changingStructure() && !this.unknownOutcome()
      && !this.structureBlocked() && !this.newLineDraft() && !this.pickingColumnGutter();
  }

  protected editableVertices(line: GeometryLine, kind: VertexKind): GeometryPoint[] {
    return kind === 'polygon' && this.hasClosingVertex(line) ? line.polygon.slice(0, -1) : line[kind];
  }

  private hasClosingVertex(line: GeometryLine): boolean {
    const start = line.polygon[0], end = line.polygon.at(-1);
    return !!start && !!end && start.x === end.x && start.y === end.y;
  }

  private withVertices(line: GeometryLine, kind: VertexKind, updated: GeometryPoint[]): GeometryLine {
    // PAGE imports may include a repeated first vertex. Keep their stored ring convention.
    const points = kind === 'polygon' && this.hasClosingVertex(line) ? [...updated, updated[0]] : updated;
    return { ...line, [kind]: points };
  }

  protected onVertexDown(event: PointerEvent, line: GeometryLine, kind: VertexKind, pointIndex: number): void {
    if (event.button !== 0 || this.drag || this.activeVertexKind() !== kind || line.id !== this.selectedId()) return;
    event.stopPropagation();
    this.selectVertex(line.id, pointIndex);
    this.startDrag(event, line, kind, pointIndex);
  }

  protected onVertexKey(event: KeyboardEvent, line: GeometryLine, kind: VertexKind, pointIndex: number): void {
    const direction = vertexArrows.get(event.key);
    if (!direction || event.repeat || event.altKey || event.metaKey || event.ctrlKey
        || this.drag || this.activeVertexKind() !== kind || line.id !== this.selectedId()) return;
    event.preventDefault();
    this.selectVertex(line.id, pointIndex);
    const distance = event.shiftKey ? 10 : 1;
    const point = this.editableVertices(line, kind)[pointIndex];
    const next = this.withVertex(line, kind, pointIndex, point.x + direction.x * distance, point.y + direction.y * distance);
    this.recordVertexChange(line, next);
  }

  protected selectVertex(lineId: string, index: number): void {
    if (this.activeVertexKind() && this.selectedId() === lineId)
      this.vertexSelection.set({ lineId, index });
  }

  protected insertVertex(): void {
    if (this.drag || !this.canInsertVertex()) return;
    const kind = this.activeVertexKind();
    const line = this.selectedGeometryLine();
    const index = this.activeVertexPoint();
    if (!kind || !line || index === null) return;
    const points = this.editableVertices(line, kind);
    const first = points[index], second = points[(index + 1) % points.length];
    const middle = { x: (first.x + second.x) / 2, y: (first.y + second.y) / 2 };
    if ((middle.x === first.x && middle.y === first.y) || (middle.x === second.x && middle.y === second.y)) return;
    const updated = [...points.slice(0, index + 1), middle, ...points.slice(index + 1)];
    this.recordVertexChange(line, this.withVertices(line, kind, updated));
    this.vertexSelection.set({ lineId: line.id, index: index + 1 });
  }

  protected deleteVertex(): void {
    if (this.drag || !this.canDeleteVertex()) return;
    const kind = this.activeVertexKind();
    const line = this.selectedGeometryLine();
    const index = this.activeVertexPoint();
    if (!kind || !line || index === null) return;
    const points = this.editableVertices(line, kind);
    const before = points[index - 1], after = points[index + 1];
    if (before && after && before.x === after.x && before.y === after.y) return;
    const updated = points.filter((_, pointIndex) => pointIndex !== index);
    if (kind === 'polygon' && !this.acceptOutline(updated, [(index - 1 + updated.length) % updated.length])) return;
    this.recordVertexChange(line, this.withVertices(line, kind, updated));
    this.vertexSelection.set(null);
  }

  private recordVertexChange(line: GeometryLine, next: GeometryLine): void {
    if (next === line) return;
    const snapshot = this.snapshot();
    this.history.update(stack => [...stack, snapshot]);
    this.lines.update(lines => lines.map(item => item.id === line.id ? next : item));
  }

  private startDrag(event: PointerEvent, line: GeometryLine, mode: DragState['mode'], pointIndex: number): void {
    const point = this.dragFor(event);
    if (!point) return;
    (event.target as Element).setPointerCapture?.(event.pointerId);
    this.pendingSnapshot = this.snapshot();
    this.drag = { ...point, lineId: line.id, original: this.clone(line), mode, pointIndex };
  }

  private withVertex(line: GeometryLine, kind: VertexKind, index: number, x: number, y: number): GeometryLine {
    const moved = { x: Math.max(0, Math.min(this.width(), x)), y: Math.max(0, Math.min(this.height(), y)) };
    const samePoint = (point: GeometryPoint | undefined) => point?.x === moved.x && point?.y === moved.y;
    const points = this.editableVertices(line, kind);
    if (samePoint(points[index])) return line;
    if (kind === 'baseline' && (samePoint(points[index - 1]) || samePoint(points[index + 1]))) return line;
    const updated = points.map((vertex, i) => i === index ? moved : vertex);
    if (kind === 'polygon' && !this.acceptOutline(updated, [(index - 1 + updated.length) % updated.length, index])) return line;
    return this.withVertices(line, kind, updated);
  }

  private acceptOutline(points: GeometryPoint[], changedEdges: number[]): boolean {
    if (!validLinePolygonEdit(points, changedEdges)) {
      this.actionStatus.set(invalidOutline);
      return false;
    }
    this.clearOutlineError();
    return true;
  }

  private clearOutlineError(): void {
    if (this.actionStatus() === invalidOutline) this.actionStatus.set('');
  }

  protected bboxCorners(line: GeometryLine): GeometryPoint[] {
    const b = this.bbox(line);
    return [
      { x: b.left, y: b.top }, { x: b.right, y: b.top },
      { x: b.right, y: b.bottom }, { x: b.left, y: b.bottom },
    ];
  }

  private bbox(line: GeometryLine): { left: number; top: number; right: number; bottom: number } {
    const xs = line.polygon.map(p => p.x), ys = line.polygon.map(p => p.y);
    return { left: Math.min(...xs), top: Math.min(...ys), right: Math.max(...xs), bottom: Math.max(...ys) };
  }

  private clone(line: GeometryLine): GeometryLine {
    return { ...line, polygon: line.polygon.map(p => ({ ...p })), baseline: line.baseline.map(p => ({ ...p })) };
  }

  private isChanged(line: GeometryLine): boolean {
    const original = this.original().get(line.id);
    const equal = (a: GeometryPoint[], b: GeometryPoint[]) =>
      a.length === b.length && a.every((point, index) => point.x === b[index].x && point.y === b[index].y);
    return !original || !equal(line.polygon, original.polygon) || !equal(line.baseline, original.baseline);
  }

  private dragFor(event: PointerEvent): { startX: number; startY: number } | null {
    const svg = (event.target as Element).closest('svg');
    if (!svg) return null;
    // The inverse screen transform accounts for CSS zoom and independent preview axes.
    if (svg.getScreenCTM) {
      const matrix = svg.getScreenCTM();
      if (!matrix) return null;
      try {
        const point = new DOMPoint(event.clientX, event.clientY).matrixTransform(matrix.inverse());
        return Number.isFinite(point.x) && Number.isFinite(point.y) ? { startX: point.x, startY: point.y } : null;
      } catch { return null; }
    }
    // Deterministic geometry-only callers may supply an axis-aligned rectangle.
    const rect = svg.getBoundingClientRect();
    return rect.width > 0 && rect.height > 0 ? {
      startX: ((event.clientX - rect.left) / rect.width) * this.width(),
      startY: ((event.clientY - rect.top) / rect.height) * this.height(),
    } : null;
  }

  protected onMove(event: PointerEvent): void {
    if (!this.workspaceCanEdit()) return;
    if (this.locked() || this.changingStructure()) return;
    if (this.mode() === 'region') {
      const drag = this.regionOutlineDrag;
      const position = drag && this.canMoveRegionOutline() ? this.dragFor(event) : null;
      if (drag && position) this.moveRegionVertex(drag.index, drag.origin.x + Math.round(position.startX - drag.startX),
        drag.origin.y + Math.round(position.startY - drag.startY));
      return;
    }
    if (this.drawStart) {
      const point = this.dragFor(event);
      if (!point) return;
      const x = Math.min(this.drawStart.x, point.startX);
      const y = Math.min(this.drawStart.y, point.startY);
      this.drawRect.set({
        x, y,
        width: Math.abs(point.startX - this.drawStart.x),
        height: Math.abs(point.startY - this.drawStart.y),
      });
      return;
    }
    const drag = this.drag;
    if (!drag) return;
    const kind = drag.mode === 'baseline' || drag.mode === 'polygon' ? drag.mode : null;
    if (kind && this.activeVertexKind() !== kind) return;
    const svg = (event.target as Element).closest('svg');
    if (!svg) return;
    const point = this.dragFor(event); if (!point) return;
    const x = point.startX;
    const y = point.startY;
    const dx = x - drag.startX;
    const dy = y - drag.startY;

    this.lines.update(lines => lines.map(l => {
      if (l.id !== drag.lineId) return l;
      if (kind) {
        const vertex = drag.original[kind][drag.pointIndex];
        return this.withVertex(l, kind, drag.pointIndex, vertex.x + dx, vertex.y + dy);
      }
      if (drag.mode === 'move')
      {
        return {
          ...l,
          polygon: drag.original.polygon.map(p => ({ x: p.x + dx, y: p.y + dy })),
          baseline: drag.original.baseline.map(p => ({ x: p.x + dx, y: p.y + dy })),
        };
      }

      // Resize: drag one corner; the opposite corner stays fixed.
      const corner = drag.pointIndex;
      const corners = this.bboxCorners(drag.original);
      const moving = corners[corner];
      const opposite = corners[(corner + 2) % corners.length];
      const resizeAxis = (position: number, fixed: number, onLowSide: boolean, frameEnd: number) => {
        const limit = Math.max(0, Math.min(frameEnd, fixed + (onLowSide ? -4 : 4)));
        return onLowSide ? Math.max(0, Math.min(position, limit)) : Math.min(frameEnd, Math.max(position, limit));
      };
      const nx = resizeAxis(moving.x + dx, opposite.x, corner === 0 || corner === 3, this.width() - 1);
      const ny = resizeAxis(moving.y + dy, opposite.y, corner === 0 || corner === 1, this.height() - 1);
      const left = Math.min(opposite.x, nx), right = Math.max(opposite.x, nx);
      const top = Math.min(opposite.y, ny), bottom = Math.max(opposite.y, ny);
      return {
        ...l,
        polygon: [
          { x: left, y: top }, { x: right, y: top },
          { x: right, y: bottom }, { x: left, y: bottom },
        ],
        baseline: [{ x: left, y: bottom }, { x: right, y: bottom }],
      };
    }));
  }

  protected onUp(): void {
    this.regionOutlineDrag = null;
    if (!this.workspaceCanEdit()) return;
    if (this.drawStart) {
      const rect = this.drawRect();
      this.drawStart = null;
      this.drawRect.set(null);
      if (rect && rect.width >= 4 && rect.height >= 4) this.createLine(rect);
      return;
    }
    if (this.drag && this.pendingSnapshot
        && JSON.stringify(this.pendingSnapshot) !== JSON.stringify(this.snapshot()))
      this.history.update(stack => [...stack, this.pendingSnapshot!]);
    this.pendingSnapshot = null;
    this.drag = null;
  }

  private async createLine(rect: { x: number; y: number; width: number; height: number }, retainOnly = false): Promise<void> {
    if (!retainOnly && !this.workspaceCanEdit()) return;
    if (this.newLineDraft() || !retainOnly && (this.locked() || this.changingStructure() || this.discarding())) return;
    const right = rect.x + rect.width;
    const bottom = rect.y + rect.height;
    const polygon = [
      { x: rect.x, y: rect.y }, { x: right, y: rect.y },
      { x: right, y: bottom }, { x: rect.x, y: bottom },
    ];
    const baseline = [{ x: rect.x, y: bottom }, { x: right, y: bottom }];
    const placing = this.placingLineId();

    if (placing) {
      const line = this.lines().find(candidate => candidate.id === placing);
      if (!line) return;
      const draft = { ...line, polygon, baseline };
      this.lines.update(lines => lines.map(candidate => candidate.id === placing ? draft : candidate));
      this.selectedId.set(placing);
      if (retainOnly) this.actionStatus.set('The preview refreshed while drawing. Your placement box is retained in its original source frame and has not been submitted.');
      else await this.submitGeometry(draft);
      return;
    }

    const regionId = this.regions().find(region => region.id === this.activeRegionId())?.id ?? this.regions()[0]?.id;
    const display = this.workingDisplay();
    if (!display || !retainOnly && !this.canCreateNewLine()) return;
    if (!retainOnly && !this.beginStructureChange()) return;
    const draft = { display, polygon, baseline, expectedLineIds: [...this.loadedSurfaceLineIds],
      expectedRegionIds: [...this.loadedSurfaceRegionIds], regionId };
    this.newLineDraft.set(draft);
    if (retainOnly) this.actionStatus.set('The preview refreshed while drawing. Your new line box is retained in its original source frame and has not been submitted.');
    else await this.submitNewLine(draft);
  }

  protected async retryNewLine(): Promise<void> {
    if (!this.workspaceCanEdit()) return;
    if (this.unknownOutcome()) { this.actionStatus.set('A previous write is unconfirmed. Its submitted request and draft are retained pending authoritative reconciliation.'); return; }
    if (this.uncertainStructure()) { this.actionStatus.set('The refused structural request is retained. Load current geometry before discarding or retrying.'); return; }
    if (!this.canRetryNewLine() || this.structureBlocked()) return;
    this.changingStructure.set(true);
    await this.submitNewLine(this.newLineDraft()!);
  }

  protected discardNewLine(): void {
    if (!this.workspaceAvailable()) return;
    if (this.changingStructure() || this.discarding() || this.unknownOutcome() || this.uncertainStructure()) return;
    this.newLineDraft.set(null);
    this.actionStatus.set('new line box discarded');
    this.adoptCurrentDisplayIfIdle();
  }

  private async submitNewLine(draft: NewLineDraft): Promise<void> {
    if (!this.workspaceCanEdit() || this.unknownOutcome()) return;
    const attempt = ++this.lineCreationAttempt;
    const generation = this.loadGeneration;
    const scopeVersion = this.scopeVersion;
    const owner = this.scope.access?.owner();
    const current = () => attempt === this.lineCreationAttempt && generation === this.loadGeneration && scopeVersion === this.scopeVersion;
    let dispatched = false;
    try {
      const recovery = await this.loadLineCreationRecovery();
      const liveOwner = this.scope.access?.owner();
      if (!current() || !this.workspaceCanEdit() || this.unknownOutcome() || !this.changingStructure()
        || this.newLineDraft() !== draft || !this.sameDisplayEvidence(draft.display, this.display())
        || !this.sameDisplay(draft.display, this.workingDisplay()) || this.structureBlocked()
        || owner?.workspaceNamespace !== liveOwner?.workspaceNamespace || owner?.accountId !== liveOwner?.accountId
        || !this.matchesOrder(draft.expectedLineIds, this.loadedSurfaceLineIds)
        || !this.matchesOrder(draft.expectedRegionIds, this.loadedSurfaceRegionIds)) {
        if (current()) {
          this.changingStructure.set(false);
          this.lineCreationRecoveryStatus.set('New line changed while preparing recovery; the request was not sent.');
        }
        return;
      }
      const recoveryScope = liveOwner ? recovery.scope(liveOwner, draft.display, draft.regionId ?? null) : null;
      const prepared = recoveryScope ? recovery.prepare(recoveryScope,
        { polygon: draft.polygon, baseline: draft.baseline },
        { lineIds: draft.expectedLineIds, regionIds: draft.expectedRegionIds }) : null;
      if (!current() || !recoveryScope || !prepared?.ok) {
        if (current()) {
          this.changingStructure.set(false);
          this.lineCreationRecoveryStatus.set('New line was not sent because its recovery evidence could not be preserved.');
        }
        return;
      }
      this.lineCreationRecoveryStatus.set('New line intent preserved before dispatch.');
      this.refreshRecoveredLineCreations(false);
      this.pendingStructureWrite = { kind: 'addCaptureLine', draft: JSON.parse(JSON.stringify(draft)) };
      dispatched = true;
      this.api.addCaptureLine(draft.display, draft.polygon, draft.baseline, draft.expectedLineIds, draft.expectedRegionIds, draft.regionId)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
        next: value => {
          if (!current()) return;
          const reply = value as {
            lineId?: unknown; regionId?: unknown; frameRef?: unknown; polygon?: unknown; baseline?: unknown;
          } | null;
          if (!reply || !this.isNewLineId(reply.lineId, draft.expectedLineIds)
            || (draft.regionId === undefined
              ? typeof reply.regionId !== 'string' || !/^reg-[A-Za-z0-9_.:-]{1,63}(?![\s\S])/.test(reply.regionId)
                || draft.expectedRegionIds.includes(reply.regionId)
              : reply.regionId !== draft.regionId)
            || reply.frameRef !== draft.display.sourceFrameRef
            || !this.matchesGeometryPoints(reply.polygon, draft.polygon)
            || !this.matchesGeometryPoints(reply.baseline, draft.baseline)) {
            this.unconfirmedStructureReply(generation);
            return;
          }
          const acknowledged = recovery.acknowledge(prepared.operationId, { lineId: reply.lineId,
            regionId: typeof reply.regionId === 'string' ? reply.regionId : null, frameRef: draft.display.sourceFrameRef,
            polygon: draft.polygon, baseline: draft.baseline });
          this.lineCreationRecoveryStatus.set(acknowledged.ok
            ? 'New line acknowledgement preserved.' : 'New line was added, but its acknowledgement could not be preserved.');
          this.refreshRecoveredLineCreations(false);
          this.pendingStructureWrite = null; this.uncertainStructure.set(false); this.changingStructure.set(false);
          this.newLineDraft.set(null);
          this.actionStatus.set('line added');
          this.emitCommittedGeometry(draft.display);
          this.reload(true);
        },
        error: error => {
          if (!current()) return;
          this.structureError(generation, 'Could not confirm the new line. Your box is retained; check the current surface before retrying.', error);
          this.refreshRecoveredLineCreations(false);
        },
        complete: () => {
          if (current() && this.pendingStructureWrite)
            this.structureError(generation, 'The new line outcome is unconfirmed. Your box is retained pending authoritative reconciliation.', { status: 0 });
        },
      });
    } catch {
      if (current() && this.workspaceAvailable()) {
        this.changingStructure.set(false);
        this.lineCreationRecoveryStatus.set('New line was not sent because its recovery evidence could not be loaded.');
      }
    } finally {
      if (!dispatched && current()) this.changingStructure.set(false);
    }
  }

  protected async splitSelected(): Promise<void> {
    if (!this.workspaceCanEdit()) return;
    const line = this.lines().find(l => l.id === this.selectedId());
    if (!line || line.polygon.length === 0) return;
    const ys = line.polygon.map(p => p.y);
    const middle = (Math.min(...ys) + Math.max(...ys)) / 2;
    if (!this.beginStructureChange()) return;
    await this.submitSplit(line, middle);
  }

  private async submitSplit(line: GeometryLine, middle: number): Promise<void> {
    const display = this.workingDisplay();
    if (!display) { this.changingStructure.set(false); return; }
    const attempt = ++this.lineRestructureAttempt;
    const generation = this.loadGeneration;
    const scopeVersion = this.scopeVersion;
    const owner = this.scope.access?.owner();
    const expectedLineIds = [...this.loadedSurfaceLineIds];
    const submitted: LineRestructureRecoverySubmission = { kind: 'split', lineId: line.id,
      geometry: { polygon: line.polygon, baseline: line.baseline }, splitY: middle };
    const current = () => attempt === this.lineRestructureAttempt && generation === this.loadGeneration && scopeVersion === this.scopeVersion;
    let dispatched = false;
    try {
      const recovery = await this.loadLineRestructureRecovery();
      const liveOwner = this.scope.access?.owner(), currentLine = this.lines().find(candidate => candidate.id === line.id);
      if (!current() || !this.workspaceCanEdit() || this.structureBlocked() || this.selectedId() !== line.id
        || !this.rasterLoaded() || !this.frameVerified() || !this.sameDisplayEvidence(display, this.display()) || !this.sameDisplay(display, this.workingDisplay())
        || owner?.workspaceNamespace !== liveOwner?.workspaceNamespace || owner?.accountId !== liveOwner?.accountId
        || !currentLine || !this.matchesGeometryPoints(currentLine.polygon, line.polygon)
        || !this.matchesGeometryPoints(currentLine.baseline, line.baseline)
        || !this.matchesOrder(this.loadedSurfaceLineIds, expectedLineIds)) {
        if (current()) {
          this.changingStructure.set(false);
          this.lineRestructureRecoveryStatus.set('Split changed while preparing recovery; the request was not sent.');
        }
        return;
      }
      const recoveryScope = liveOwner ? recovery.scope(liveOwner, display) : null;
      const prepared = recoveryScope ? recovery.prepare(recoveryScope, submitted, expectedLineIds) : null;
      if (!current() || !recoveryScope || !prepared?.ok) {
        if (current()) {
          this.changingStructure.set(false);
          this.lineRestructureRecoveryStatus.set('Split was not sent because its recovery evidence could not be preserved.');
        }
        return;
      }
      this.lineRestructureRecoveryStatus.set('Split intent preserved before dispatch.');
      this.refreshRecoveredLineRestructures(false);
      this.pendingStructureWrite = { kind: 'splitLine', line: this.clone(line), middle, projectId: this.projectId(), surfaceId: this.surfaceId() };
      dispatched = true;
      this.api.splitLine(line.id, middle).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: reply => {
          if (!current()) return;
          if (!this.isNewLineId(reply?.topLineId, expectedLineIds)
            || !this.isNewLineId(reply?.bottomLineId, expectedLineIds) || reply.topLineId === reply.bottomLineId) {
            this.unconfirmedStructureReply(generation); this.refreshRecoveredLineRestructures(false); return;
          }
          const acknowledged = recovery.acknowledge(prepared.operationId, { kind: 'split',
            topLineId: reply.topLineId, bottomLineId: reply.bottomLineId });
          this.lineRestructureRecoveryStatus.set(acknowledged.ok
            ? 'Split acknowledgement preserved.' : 'Line was split, but its acknowledgement could not be preserved.');
          this.refreshRecoveredLineRestructures(false);
          this.pendingStructureWrite = null; this.uncertainStructure.set(false); this.changingStructure.set(false);
          this.actionStatus.set('line split'); this.selectedId.set(null);
          this.emitCommittedGeometry(display);
          this.reload(true);
        },
        error: error => {
          if (!current()) return;
          this.structureError(generation, 'split refused (line has transcribed text)', error);
          this.refreshRecoveredLineRestructures(false);
        },
        complete: () => {
          if (current() && this.pendingStructureWrite) {
            this.unconfirmedStructureReply(generation); this.refreshRecoveredLineRestructures(false);
          }
        },
      });
    } catch {
      if (current() && this.workspaceAvailable()) {
        this.changingStructure.set(false);
        this.lineRestructureRecoveryStatus.set('Split was not sent because its recovery evidence could not be loaded.');
      }
    } finally {
      if (!dispatched && current()) this.changingStructure.set(false);
    }
  }

  protected async mergeSelectedWithNext(): Promise<void> {
    if (!this.workspaceCanEdit()) return;
    const selected = this.selectedId();
    if (!selected) return;
    const list = this.lines();
    const index = list.findIndex(l => l.id === selected);
    if (index < 0) return;
    const first = list[index];
    const next = list.slice(index + 1).find(l => l.regionId === first.regionId);
    if (!next) {
      this.actionStatus.set('no following line in this region to merge');
      return;
    }
    if (!this.beginStructureChange()) return;
    await this.submitMerge(first, next);
  }

  private async submitMerge(first: GeometryLine, second: GeometryLine): Promise<void> {
    const display = this.workingDisplay();
    if (!display) { this.changingStructure.set(false); return; }
    const attempt = ++this.lineRestructureAttempt;
    const generation = this.loadGeneration;
    const scopeVersion = this.scopeVersion;
    const owner = this.scope.access?.owner();
    const expectedLineIds = [...this.loadedSurfaceLineIds];
    const submitted: LineRestructureRecoverySubmission = { kind: 'merge', firstLineId: first.id, secondLineId: second.id,
      firstGeometry: { polygon: first.polygon, baseline: first.baseline },
      secondGeometry: { polygon: second.polygon, baseline: second.baseline } };
    const current = () => attempt === this.lineRestructureAttempt && generation === this.loadGeneration && scopeVersion === this.scopeVersion;
    let dispatched = false;
    try {
      const recovery = await this.loadLineRestructureRecovery();
      const liveOwner = this.scope.access?.owner();
      const currentFirst = this.lines().find(candidate => candidate.id === first.id);
      const currentSecond = this.lines().find(candidate => candidate.id === second.id);
      if (!current() || !this.workspaceCanEdit() || this.structureBlocked() || this.selectedId() !== first.id
        || !this.rasterLoaded() || !this.frameVerified() || !this.sameDisplayEvidence(display, this.display()) || !this.sameDisplay(display, this.workingDisplay())
        || owner?.workspaceNamespace !== liveOwner?.workspaceNamespace || owner?.accountId !== liveOwner?.accountId
        || !currentFirst || !currentSecond || !this.matchesGeometryPoints(currentFirst.polygon, first.polygon)
        || !this.matchesGeometryPoints(currentFirst.baseline, first.baseline)
        || !this.matchesGeometryPoints(currentSecond.polygon, second.polygon)
        || !this.matchesGeometryPoints(currentSecond.baseline, second.baseline)
        || !this.matchesOrder(this.loadedSurfaceLineIds, expectedLineIds)) {
        if (current()) {
          this.changingStructure.set(false);
          this.lineRestructureRecoveryStatus.set('Merge changed while preparing recovery; the request was not sent.');
        }
        return;
      }
      const recoveryScope = liveOwner ? recovery.scope(liveOwner, display) : null;
      const prepared = recoveryScope ? recovery.prepare(recoveryScope, submitted, expectedLineIds) : null;
      if (!current() || !recoveryScope || !prepared?.ok) {
        if (current()) {
          this.changingStructure.set(false);
          this.lineRestructureRecoveryStatus.set('Merge was not sent because its recovery evidence could not be preserved.');
        }
        return;
      }
      this.lineRestructureRecoveryStatus.set('Merge intent preserved before dispatch.');
      this.refreshRecoveredLineRestructures(false);
      this.pendingStructureWrite = { kind: 'mergeLines', first: first.id, second: second.id, projectId: this.projectId(), surfaceId: this.surfaceId() };
      dispatched = true;
      this.api.mergeLines(first.id, second.id).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: reply => {
          if (!current()) return;
          if (reply?.lineId !== first.id) {
            this.unconfirmedStructureReply(generation); this.refreshRecoveredLineRestructures(false); return;
          }
          const acknowledged = recovery.acknowledge(prepared.operationId, { kind: 'merge', lineId: first.id });
          this.lineRestructureRecoveryStatus.set(acknowledged.ok
            ? 'Merge acknowledgement preserved.' : 'Lines were merged, but the acknowledgement could not be preserved.');
          this.refreshRecoveredLineRestructures(false);
          this.pendingStructureWrite = null; this.uncertainStructure.set(false); this.changingStructure.set(false);
          this.actionStatus.set('lines merged'); this.selectedId.set(null);
          this.emitCommittedGeometry(display);
          this.reload(true);
        },
        error: error => {
          if (!current()) return;
          this.structureError(generation, 'merge refused (transcribed text or different region)', error);
          this.refreshRecoveredLineRestructures(false);
        },
        complete: () => {
          if (current() && this.pendingStructureWrite) {
            this.unconfirmedStructureReply(generation); this.refreshRecoveredLineRestructures(false);
          }
        },
      });
    } catch {
      if (current() && this.workspaceAvailable()) {
        this.changingStructure.set(false);
        this.lineRestructureRecoveryStatus.set('Merge was not sent because its recovery evidence could not be loaded.');
      }
    } finally {
      if (!dispatched && current()) this.changingStructure.set(false);
    }
  }

  protected deleteSelected(): void {
    if (!this.workspaceCanEdit()) return;
    const id = this.selectedId();
    const display = this.workingDisplay();
    if (!id || !display) return;
    if (!this.beginStructureChange()) return;
    const generation = this.loadGeneration;
    const scopeVersion = this.scopeVersion;
    const current = () => generation === this.loadGeneration && scopeVersion === this.scopeVersion;
    this.pendingStructureWrite = { kind: 'deleteLine', lineId: id, projectId: this.projectId(), surfaceId: this.surfaceId() };
    this.api.deleteLine(id).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        if (!current()) return;
        this.pendingStructureWrite = null; this.uncertainStructure.set(false); this.changingStructure.set(false);
        this.actionStatus.set('line deleted');
        this.selectedId.set(null);
        this.emitCommittedGeometry(display);
        this.reload(true);
      },
      error: error => { if (current()) this.structureError(generation, 'deletion refused (line has transcribed text)', error); },
      complete: () => {
        if (current() && this.pendingStructureWrite) this.unconfirmedStructureReply(generation);
      },
    });
  }

  refreshAfterLayout(): void {
    if (this.workspaceAvailable() && !this.hasNavigationWork()) this.reload();
  }

  private reload(preserveRecoveryStatus = false): void {
    const generation = ++this.loadGeneration;
    this.clearRecoveredEvidence(preserveRecoveryStatus);
    this.freshLoadPending = true;
    this.savingGeometry.set(false);
    this.savingOrder.set(false);
    this.savingLineOrder.set(false);
    this.api.loadProjectFresh(this.projectId(), undefined, this.surfaceId()).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: payload => { if (generation === this.loadGeneration) this.loadFrom(payload); },
      error: () => {
        if (generation !== this.loadGeneration) return;
        this.freshLoadPending = false; this.loadedProjectGeneration = -1; this.clearRecoveredEvidence();
        if (!this.pendingStructureWrite) this.changingStructure.set(false);
        this.actionStatus.set('could not reload geometry');
      },
    });
  }

  private beginStructureChange(): boolean {
    if (!this.workspaceCanEdit() || this.unknownOutcome() || this.structureBlocked() || this.uncertainStructure() || this.locked() || this.changingStructure()
      || this.freshLoadPending || this.loadedProjectGeneration !== this.loadGeneration || !this.mountedFrameOwner
      || this.pendingStructureWrite !== null) return false;
    if (this.dirty() || this.drawStart !== null || this.savingGeometry() || this.orderDirty() || this.lineOrderDirty()
      || this.savingOrder() || this.savingLineOrder()) {
      this.actionStatus.set('Save geometry and order drafts before adding, splitting, merging, or deleting a line.');
      return false;
    }
    this.changingStructure.set(true);
    this.drag = null;
    this.pendingSnapshot = null;
    return true;
  }

  private retainUnknownOutcome(error: unknown): void {
    const status = typeof error === 'object' && error !== null && 'status' in error ? (error as { status: unknown }).status : undefined;
    // Only documented precommit route refusals prove non-publication. Reads,
    // cancellation, timeouts, parse failures and server errors cannot do so.
    if (![400, 409, 412, 422].includes(typeof status === 'number' ? status : 0)) this.unknownOutcome.set(true);
  }

  private isNewLineId(value: unknown, loadedLineIds: string[]): value is string {
    return typeof value === 'string' && /^ln-[A-Za-z0-9_.:-]{1,63}(?![\s\S])/.test(value)
      && !loadedLineIds.includes(value);
  }

  private unconfirmedStructureReply(generation: number): void {
    this.structureError(generation, 'The structural change is unconfirmed. Your submitted request is retained; await authoritative reconciliation before retrying or discarding.');
  }

  private structureError(generation: number, message: string, error?: unknown): void {
    if (generation !== this.loadGeneration) return;
    if (this.pendingStructureWrite) { this.retainUnknownOutcome(error); this.unresolvedWrites.push(this.pendingStructureWrite); this.uncertainStructure.set(true); this.pendingStructureWrite = null; }
    this.changingStructure.set(false);
    this.actionStatus.set(message);
  }

  protected undoGeometry(): void {
    if (!this.workspaceAvailable()) return;
    if (this.changingStructure() || this.discarding()) return;
    const stack = this.history();
    if (stack.length === 0) return;
    this.vertexSelection.set(null);
    this.clearOutlineError();
    this.lines.set(stack[stack.length - 1].map(l => this.clone(l)));
    this.history.set(stack.slice(0, -1));
  }

  private snapshot(): GeometryLine[] {
    return this.lines().map(l => this.clone(l));
  }

  protected async saveGeometry(): Promise<void> {
    if (!this.workspaceCanEdit()) return;
    const line = this.lines().find(candidate => candidate.id === this.selectedId());
    if (line) await this.submitGeometry(line);
  }

  private async submitGeometry(line: GeometryLine): Promise<void> {
    if (!this.workspaceCanEdit()) return;
    const display = this.workingDisplay();
    if (!display || this.unknownOutcome() || this.locked() || this.savingGeometry() || this.savingOrder() || this.savingLineOrder() || this.changingStructure()
      || !this.isChanged(line)) return;
    const original = this.original().get(line.id);
    if (!original) return;
    const submitted = this.clone(line);
    const expectedSource = this.clone(original);
    const expectedGeometry = { polygon: expectedSource.polygon, baseline: expectedSource.baseline };
    const regionId = original.regionId || null;
    const wasUnplaced = expectedGeometry.polygon.length === 0 && expectedGeometry.baseline.length === 0;
    const attempt = ++this.geometrySaveAttempt;
    const generation = this.loadGeneration;
    const scopeVersion = this.scopeVersion;
    const owner = this.scope.access?.owner();
    const current = () => attempt === this.geometrySaveAttempt && generation === this.loadGeneration && scopeVersion === this.scopeVersion;
    this.savingGeometry.set(true);
    this.actionStatus.set('');
    let dispatched = false;
    try {
      const recovery = await this.loadLineGeometryRecovery();
      const liveOwner = this.scope.access?.owner();
      const currentLine = this.lines().find(candidate => candidate.id === line.id);
      const currentOriginal = this.original().get(line.id);
      if (!current() || !this.workspaceCanEdit() || this.selectedId() !== line.id
        || !this.rasterLoaded() || !this.frameVerified() || !this.sameDisplayEvidence(display, this.display()) || !this.sameDisplay(display, this.workingDisplay())
        || owner?.workspaceNamespace !== liveOwner?.workspaceNamespace || owner?.accountId !== liveOwner?.accountId
        || !currentLine || !this.matchesGeometryPoints(currentLine.polygon, submitted.polygon)
        || !this.matchesGeometryPoints(currentLine.baseline, submitted.baseline)
        || !currentOriginal || (currentOriginal.regionId || null) !== regionId
        || !this.matchesGeometryPoints(currentOriginal.polygon, expectedGeometry.polygon)
        || !this.matchesGeometryPoints(currentOriginal.baseline, expectedGeometry.baseline)) {
        if (current()) this.lineGeometryRecoveryStatus.set('Line geometry changed while preparing recovery; the save was not sent.');
        return;
      }
      const recoveryScope = liveOwner ? recovery.scope(liveOwner, display, line.id, regionId) : null;
      const prepared = recoveryScope ? recovery.prepare(recoveryScope,
        { polygon: submitted.polygon, baseline: submitted.baseline }, expectedGeometry) : null;
      if (!current() || !recoveryScope || !prepared?.ok) {
        if (current()) this.lineGeometryRecoveryStatus.set('Line geometry was not sent because its recovery evidence could not be preserved.');
        return;
      }
      this.lineGeometryRecoveryStatus.set('Line geometry intent preserved before dispatch.');
      this.refreshRecoveredLineGeometry(line.id, false);
      this.pendingGeometryWrite = { line: this.clone(submitted), expected: { polygon: expectedGeometry.polygon, baseline: expectedGeometry.baseline }, display: { ...display } };
      dispatched = true;
      const onError = (error: { status?: number }) => {
        if (!current()) return;
        this.retainUnknownOutcome(error);
        if (this.pendingGeometryWrite) this.unresolvedWrites.push(this.pendingGeometryWrite);
        this.pendingGeometryWrite = null; this.savingGeometry.set(false);
        this.unconfirmedGeometry.update(lines => new Set(lines).add(submitted.id));
        this.refreshRecoveredLineGeometry(submitted.id, false);
        this.actionStatus.set(error?.status === 409
          ? 'Line geometry changed on the server. Your draft is still here.'
          : error?.status === 412 ? 'The source image changed. Your draft remains in its original frame; refresh the preview and explicitly discard or reconcile it.'
          : error?.status === 422 ? 'The image assignment or source bounds need correction. Your draft is retained; check the registered line and region before saving.'
          : 'The geometry save is unconfirmed. Your draft is retained; await authoritative reconciliation before retrying or discarding.');
      };
      this.api.updateCaptureLineGeometry(display, line.id, submitted.polygon, submitted.baseline, expectedGeometry)
        .pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: value => {
          if (!current()) return;
          const reply = value as { lineId?: unknown; frameRef?: unknown; polygon?: unknown; baseline?: unknown } | null;
          if (reply?.lineId !== submitted.id || reply?.frameRef !== display.sourceFrameRef
            || !this.matchesGeometryPoints(reply.polygon, submitted.polygon)
            || !this.matchesGeometryPoints(reply.baseline, submitted.baseline)) {
            onError({ status: 0 });
            return;
          }
          this.savingGeometry.set(false); this.pendingGeometryWrite = null;
          const acknowledged = recovery.acknowledge(prepared.operationId, { lineId: submitted.id,
            frameRef: display.sourceFrameRef, polygon: submitted.polygon, baseline: submitted.baseline });
          this.lineGeometryRecoveryStatus.set(acknowledged.ok
            ? 'Line geometry acknowledgement preserved.' : 'Line geometry saved, but its acknowledgement could not be preserved.');
          this.refreshRecoveredLineGeometry(submitted.id, false);
          this.original.update(lines => new Map(lines).set(submitted.id, submitted));
          this.unconfirmedGeometry.update(lines => { const next = new Set(lines); next.delete(submitted.id); return next; });
          if (wasUnplaced) {
            if (this.placingLineId() === submitted.id) this.placingLineId.set(null);
            this.actionStatus.set('text line placed');
            this.loadHistory();
          }
          this.emitCommittedGeometry(display);
          this.adoptCurrentDisplayIfIdle();
        },
        error: onError,
        complete: () => { if (current() && this.pendingGeometryWrite) onError({ status: 0 }); },
      });
    } catch {
      if (current() && this.workspaceAvailable())
        this.lineGeometryRecoveryStatus.set('Line geometry was not sent because its recovery evidence could not be loaded.');
    } finally {
      if (!dispatched && current()) this.savingGeometry.set(false);
    }
  }

  protected reset(): void {
    if (!this.workspaceAvailable()) return;
    if (this.unknownOutcome()) { this.actionStatus.set('A write outcome is unconfirmed. Your draft and submitted request are retained; a fresh read cannot authorize retry or discard.'); return; }
    if (this.changingStructure() || this.savingGeometry() || this.savingOrder() || this.savingLineOrder() || this.discarding()) return;
    const display = this.display();
    if (this.unconfirmedGeometry().size > 0 || this.uncertainOrder() || this.uncertainLineOrder() || this.uncertainStructure() || this.validDisplay(display) && !this.sameDisplay(this.workingDisplay(), display)) {
      this.discardAfterFreshRead(); return;
    }
    this.newLineDraft.set(null);
    this.lines.set([...this.original().values()].map(l => this.clone(l)));
    this.history.set([]);
    const ranks = new Map(this.originalOrder().map((id, index) => [id, index]));
    this.regions.update(regions => [...regions].sort((a, b) => (ranks.get(a.id) ?? 0) - (ranks.get(b.id) ?? 0)));
    this.lineOrder.set([...this.originalLineOrder()]);
    this.drawStart = null; this.drawRect.set(null); this.drag = null; this.pendingSnapshot = null;
  }

  private discardAfterFreshRead(): void {
    const display = this.display();
    if (!this.validDisplay(display)) {
      this.actionStatus.set('Restore access to the capture preview before discarding an unconfirmed save. Your draft is retained.'); return;
    }
    const target = { ...display };
    const generation = ++this.discardGeneration;
    const load = this.loadGeneration;
    this.discarding.set(true);
    const current = () => generation === this.discardGeneration && load === this.loadGeneration;
    this.api.loadProjectFresh(target.projectId, undefined, target.surfaceId).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: payload => {
        if (!current()) return;
        const surfaces = Array.isArray(payload?.objects)
          ? payload.objects.flatMap(object => Array.isArray(object?.surfaces) ? object.surfaces : []).filter(surface => surface?.id === target.surfaceId) : [];
        const surface = surfaces[0];
        if (this.display() !== display || !this.sameDisplay(target, this.display()) || target.projectId !== this.projectId() || target.surfaceId !== this.surfaceId()
          || payload.id !== target.projectId || surfaces.length !== 1 || !Array.isArray(surface?.lines)
          || !Array.isArray(surface?.regions) || !Array.isArray(surface?.captures)
          || surface.lines.some(line => !line || typeof line.id !== 'string' || !Array.isArray(line.polygon ?? []) || !Array.isArray(line.baseline ?? []))
          || surface.regions.some(region => !region || typeof region.id !== 'string')
          || surface.captures.filter(capture => capture?.id === target.captureId).length !== 1) {
          this.discarding.set(false);
          this.actionStatus.set('The current source or geometry could not be confirmed. Your draft is retained.'); return;
        }
        this.discarding.set(false);
        this.adoptDisplay(target); this.clearFrameView(); ++this.loadGeneration; this.loadFrom(payload);
        this.actionStatus.set('Drafts discarded after loading current geometry.');
      },
      error: () => {
        if (!current()) return;
        this.discarding.set(false);
        this.actionStatus.set('Could not load current geometry. Your draft and unconfirmed save are retained.');
      },
    });
  }

  protected move(regionId: string, delta: number): void {
    if (!this.workspaceAvailable()) return;
    if (this.changingStructure() || this.discarding()) return;
    const list = [...this.regions()];
    const index = list.findIndex(r => r.id === regionId);
    const target = index + delta;
    if (index < 0 || target < 0 || target >= list.length) return;
    [list[index], list[target]] = [list[target], list[index]];
    this.regions.set(list);
  }

  private regionDraftOwner(): WorkspaceOwner | null {
    if (this.locked() || !this.orderDirty() || this.unknownOutcome() || this.uncertainOrder() ||
      this.uncertainLineOrder() || this.uncertainStructure() || this.unconfirmedGeometry().size > 0 ||
      this.savingGeometry() || this.savingOrder() || this.savingLineOrder() || this.changingStructure() ||
      this.discarding() || this.drag || this.drawRect() || this.newLineDraft()) return null;
    const access = this.scope.access;
    if (access?.projectId() !== this.projectId()) return null;
    const owner = access?.owner();
    const mounted = this.mountedFrameOwner;
    return owner && mounted && owner.workspaceNamespace === mounted.workspaceNamespace &&
      owner.accountId === mounted.accountId && owner.accountId !== 'usr-local' && owner.accountId !== 'usr-bootstrap'
      ? mounted : null;
  }

  protected canDownloadRegionOrderDraft(): boolean { return this.regionDraftOwner() !== null; }

  protected downloadRegionOrderDraft(): void {
    const owner = this.regionDraftOwner();
    const source = this.display(), mounted = this.workingDisplay();
    if (!owner || !source || !mounted || source.observedSourceChecksum?.algorithm !== 'sha256' ||
      source.displayChecksum?.algorithm !== 'sha256' ||
      source.observedSourceChecksum.algorithm !== mounted.observedSourceChecksum.algorithm ||
      source.observedSourceChecksum.digest !== mounted.observedSourceChecksum.digest ||
      source.displayChecksum.algorithm !== mounted.displayChecksum.algorithm ||
      source.displayChecksum.digest !== mounted.displayChecksum.digest) return;
    const display = {
      ...source,
      observedSourceChecksum: { ...source.observedSourceChecksum },
      displayChecksum: { ...source.displayChecksum },
    };
    const current = () => {
      const live = this.regionDraftOwner(), frame = this.display();
      return live?.accountId === owner.accountId && live.workspaceNamespace === owner.workspaceNamespace &&
        this.sameDisplay(display, frame) && frame?.observedSourceChecksum?.algorithm === display.observedSourceChecksum.algorithm &&
        frame.observedSourceChecksum.digest === display.observedSourceChecksum.digest &&
        frame.displayChecksum?.algorithm === display.displayChecksum.algorithm && frame.displayChecksum.digest === display.displayChecksum.digest;
    };
    const intent = this.scope.capture(display.projectId, current);
    if (!intent?.current()) return;
    const draftOrder = this.regions().map(region => region.id);
    const expectedSurfaceOrder = [...this.loadedSurfaceRegionOrder];
    const validOrder = (order: readonly string[]) => order.length <= 2048 &&
      order.every(id => typeof id === 'string' && id.length > 0 && id.length <= 512) &&
      new Set(order).size === order.length;
    let url: string | null = null;
    try {
      const origin = globalThis.location.origin;
      const checksums = [display.observedSourceChecksum, display.displayChecksum];
      if (!/^https?:\/\//.test(origin) || !validOrder(draftOrder) || !validOrder(expectedSurfaceOrder) ||
        !checksums.every(checksum => checksum.algorithm === 'sha256' && /^[a-f0-9]{64}$/.test(checksum.digest)))
        throw new Error('region draft scope, frame or order');
      const expectedIds = new Set(expectedSurfaceOrder);
      if (!draftOrder.every(id => expectedIds.has(id))) throw new Error('region draft membership');
      const bytes = JSON.stringify({
        format: 'leviathan.region-order-draft', version: 1,
        scope: { origin, workspaceNamespace: owner.workspaceNamespace, accountId: owner.accountId,
          projectId: display.projectId, surfaceId: display.surfaceId },
        frame: { captureId: display.captureId, sourceFrameRef: display.sourceFrameRef, derivativeId: display.derivativeId,
          sourceWidth: display.sourceWidth, sourceHeight: display.sourceHeight,
          observedSourceChecksum: { algorithm: display.observedSourceChecksum.algorithm, digest: display.observedSourceChecksum.digest },
          displayChecksum: { algorithm: display.displayChecksum.algorithm, digest: display.displayChecksum.digest } },
        draftOrder, expectedSurfaceOrder,
      });
      const blob = new Blob([bytes], { type: 'application/json;charset=utf-8' });
      if (blob.size > 64 * 1024) throw new Error('region draft size');
      if (!intent.current()) return;
      url = URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = 'leviathan-region-order-draft.json';
      if (!intent.current()) return;
      anchor.click();
      if (intent.current()) this.regionDraftCopyStatus.set('Region order comparison copy prepared.');
    } catch {
      if (intent.current()) this.regionDraftCopyStatus.set('Region order draft could not be copied.');
    } finally {
      if (url !== null) URL.revokeObjectURL(url);
    }
  }

  protected canRefreshRecoveryEvidence(): boolean {
    const display = this.display(), owner = this.scope.access?.owner();
    return this.recoveryStorageChanged() && !!display && !!owner
      && this.recoveredContextCurrent(this.loadGeneration, display, owner);
  }

  protected async refreshRecoveryAfterStorageChange(): Promise<void> {
    if (!this.canRefreshRecoveryEvidence()) return;
    const generation = this.loadGeneration;
    const storageGeneration = this.recoveryStorageGeneration;
    const display = this.display(), owner = this.scope.access?.owner();
    if (!display || !owner) return;
    this.recoveryStorageStatus.set('Re-inspecting local recovery evidence…');
    const selected = this.selectedId();
    const results = await Promise.all([
      this.refreshRecoveredRegionOrders(false),
      this.refreshRecoveredLineOrders(false),
      this.refreshRecoveredLineCreations(false),
      this.refreshRecoveredLineRestructures(false),
      selected ? this.refreshRecoveredLineGeometry(selected, false) : Promise.resolve(true),
    ]);
    if (!this.recoveredContextCurrent(generation, display, owner)
      || storageGeneration !== this.recoveryStorageGeneration) return;
    if (results.every(Boolean)) {
      this.recoveryStorageChanged.set(false);
      this.recoveryStorageStatus.set('Local recovery evidence re-inspected. Records remain read-only and do not authorize replay.');
    } else {
      this.recoveryStorageStatus.set('Local recovery evidence could not be re-inspected. Writes remain blocked and stored records are retained.');
    }
  }

  protected canDownloadRecoveredEvidence(): boolean {
    const display = this.display(), owner = this.scope.access?.owner();
    return this.hasRecoveredEvidence() && !this.recoveryStorageChanged() && !!display && !!owner
      && this.recoveredContextCurrent(this.loadGeneration, display, owner);
  }

  protected async downloadRecoveredEvidence(): Promise<void> {
    if (this.recoveryCopyBusy() || !this.canDownloadRecoveredEvidence()) return;
    const generation = this.loadGeneration;
    const storageGeneration = this.recoveryStorageGeneration;
    const attempt = ++this.recoveryCopyAttempt;
    const display = this.display(), owner = this.scope.access?.owner();
    if (!display || !owner) return;
    const evidence = {
      lineGeometry: [...this.recoveredLineGeometry()], lineCreations: [...this.recoveredLineCreations()],
      lineRestructures: [...this.recoveredLineRestructures()], regionOrders: [...this.recoveredRegionOrders()],
      lineOrders: [...this.recoveredLineOrders()],
    };
    const current = () => attempt === this.recoveryCopyAttempt
      && storageGeneration === this.recoveryStorageGeneration && !this.recoveryStorageChanged()
      && this.recoveredContextCurrent(generation, display, owner);
    let outcomeRecorded = false;
    this.recoveryCopyBusy.set(true); this.recoveryCopyStatus.set('Preparing read-only recovery evidence…');
    try {
      const { serializeGeometryRecoveryEvidence } = await import('./geometry-recovery-export');
      if (!current()) return;
      const packet = serializeGeometryRecoveryEvidence(evidence);
      let url: string | null = null;
      try {
        const blob = new Blob([packet.json], { type: 'application/json;charset=utf-8' });
        if (!current()) return;
        url = URL.createObjectURL(blob);
        const anchor = document.createElement('a');
        anchor.href = url; anchor.download = 'leviathan-visible-recovery-evidence.json';
        if (!current()) return;
        anchor.click();
        if (current()) {
          this.recoveryCopyStatus.set(`Recovery copy prepared with ${packet.recordCount} read-only records. Pending writes remain unresolved.`);
          outcomeRecorded = true;
        }
      } catch {
        if (current()) {
          this.recoveryCopyStatus.set('Visible recovery evidence could not be copied. Local records are retained.');
          outcomeRecorded = true;
        }
      } finally {
        if (url !== null) URL.revokeObjectURL(url);
      }
    } catch {
      if (current()) {
        this.recoveryCopyStatus.set('Visible recovery evidence could not be prepared. Local records are retained.');
        outcomeRecorded = true;
      }
    } finally {
      if (attempt === this.recoveryCopyAttempt && generation === this.loadGeneration) {
        this.recoveryCopyBusy.set(false);
        if (!outcomeRecorded) this.recoveryCopyStatus.set('Recovery evidence context changed before the copy was prepared. Local records are retained.');
      }
    }
  }

  protected canDownloadFullRecoveryEvidence(): boolean {
    const display = this.display(), owner = this.scope.access?.owner();
    return !this.recoveryStorageChanged() && !!display && !!owner
      && this.recoveredContextCurrent(this.loadGeneration, display, owner);
  }

  protected async downloadFullRecoveryEvidence(): Promise<void> {
    if (this.recoveryCopyBusy() || !this.canDownloadFullRecoveryEvidence()) return;
    const generation = this.loadGeneration;
    const storageGeneration = this.recoveryStorageGeneration;
    const attempt = ++this.recoveryCopyAttempt;
    const display = this.display(), owner = this.scope.access?.owner();
    if (!display || !owner) return;
    const current = () => attempt === this.recoveryCopyAttempt
      && storageGeneration === this.recoveryStorageGeneration && !this.recoveryStorageChanged()
      && this.recoveredContextCurrent(generation, display, owner);
    let outcomeRecorded = false;
    this.recoveryCopyBusy.set(true); this.recoveryCopyStatus.set('Collecting all recovery evidence for this frame…');
    try {
      const [{ collectFullGeometryRecoveryEvidence }, { serializeGeometryRecoveryEvidence }] = await Promise.all([
        import('./geometry-recovery-full-export'), import('./geometry-recovery-export'),
      ]);
      if (!current()) return;
      const collected = collectFullGeometryRecoveryEvidence(localStorage, owner, display, globalThis.location.origin);
      if (!current()) return;
      if (collected.status !== 'ok') {
        this.recoveryCopyStatus.set('Full recovery evidence could not be verified. Local records are retained and nothing was downloaded.');
        outcomeRecorded = true;
        return;
      }
      const packet = serializeGeometryRecoveryEvidence(collected.evidence, new Date().toISOString(), 'full');
      const digest = await globalThis.crypto.subtle.digest('SHA-256', new TextEncoder().encode(packet.json));
      if (!current()) return;
      const sha256 = Array.from(new Uint8Array(digest), value => value.toString(16).padStart(2, '0')).join('');
      let url: string | null = null;
      try {
        const blob = new Blob([packet.json], { type: 'application/json;charset=utf-8' });
        if (!current()) return;
        url = URL.createObjectURL(blob);
        const anchor = document.createElement('a');
        anchor.href = url; anchor.download = 'leviathan-full-recovery-evidence.json';
        if (!current()) return;
        anchor.click();
        if (current()) {
          this.recoveryCopyStatus.set(`Full recovery copy prepared with ${packet.recordCount} records across ${collected.scopeCount} target scopes. SHA-256 ${sha256}. Pending writes remain unresolved.`);
          outcomeRecorded = true;
        }
      } catch {
        if (current()) {
          this.recoveryCopyStatus.set('Full recovery evidence could not be copied. Local records are retained.');
          outcomeRecorded = true;
        }
      } finally {
        if (url !== null) URL.revokeObjectURL(url);
      }
    } catch {
      if (current()) {
        this.recoveryCopyStatus.set('Full recovery evidence could not be prepared. Local records are retained.');
        outcomeRecorded = true;
      }
    } finally {
      if (attempt === this.recoveryCopyAttempt && generation === this.loadGeneration) {
        this.recoveryCopyBusy.set(false);
        if (!outcomeRecorded) this.recoveryCopyStatus.set('Recovery evidence context changed before the full copy was prepared. Local records are retained.');
      }
    }
  }

  protected regionOrderEvidence(): OrderRequest | null {
    const evidence = this.unknownRegionOrder();
    const allowed = this.canPresentOrderEvidence(evidence);
    this.presentOrderEvidence(allowed, 'region');
    return allowed ? evidence : null;
  }

  protected lineOrderEvidence(): LineOrderRequest | null {
    const evidence = this.unknownLineOrder();
    const allowed = this.canPresentOrderEvidence(evidence);
    this.presentOrderEvidence(allowed, 'line');
    return allowed ? evidence : null;
  }

  private canPresentOrderEvidence(evidence: OrderRequest | null): boolean {
    if (!evidence?.owner || !this.sameDisplay(evidence.display, this.display()) ||
      evidence.display.projectId !== this.projectId() || evidence.display.surfaceId !== this.surfaceId() ||
      this.scope.access?.projectId() !== evidence.display.projectId) return false;
    const intent = this.scope.capture(evidence.display.projectId);
    const owner = this.scope.access.owner();
    return owner?.workspaceNamespace === evidence.owner.workspaceNamespace && owner.accountId === evidence.owner.accountId
      && intent?.current() === true;
  }

  private presentOrderEvidence(visible: boolean, kind?: 'region' | 'line'): void {
    const selector = kind ? `[data-${kind}-order-evidence]` : '[data-region-order-evidence], [data-line-order-evidence]';
    for (const node of this.element.nativeElement.querySelectorAll<HTMLElement>(selector)) {
      node.hidden = !visible; node.inert = !visible;
    }
  }

  private retainRegionOrder(unknown: boolean): void {
    const request = this.pendingOrderWrite;
    if (!request) return;
    this.unresolvedWrites.push(request);
    if (unknown && request.owner) this.unknownRegionOrder.set(request);
  }

  private retainLineOrder(unknown: boolean): void {
    const request = this.pendingLineOrderWrite;
    if (!request) return;
    this.unresolvedWrites.push(request);
    if (unknown && request.owner) this.unknownLineOrder.set(request);
  }

  private captureOrderRequest(display: CaptureDisplayDescriptor, submitted: string[], expected: string[]): OrderRequest {
    const owner = this.scope.access?.owner();
    return Object.freeze({
      owner: owner ? Object.freeze({ ...owner }) : null,
      display: Object.freeze({
        ...display,
        recordedSourceChecksum: Object.freeze({ ...display.recordedSourceChecksum }),
        observedSourceChecksum: Object.freeze({ ...display.observedSourceChecksum }),
        displayChecksum: Object.freeze({ ...display.displayChecksum }),
      }),
      submitted: Object.freeze([...submitted]),
      expected: Object.freeze([...expected]),
    });
  }

  protected async saveOrder(): Promise<void> {
    if (!this.workspaceCanEdit()) return;
    const display = this.display();
    if (!display || this.unknownOutcome() || this.locked() || this.savingGeometry() || this.savingOrder() || this.savingLineOrder() || this.changingStructure() || this.newLineDraft() || !this.orderDirty() && !this.uncertainOrder()) return;
    const submitted = this.regions().map(region => region.id);
    const expected = [...this.originalOrder()];
    const expectedFull = [...this.loadedSurfaceRegionOrder];
    const full = this.replaceSlots(expectedFull, expected, submitted);
    const attempt = ++this.regionOrderAttempt;
    const generation = this.loadGeneration;
    const scopeVersion = this.scopeVersion;
    const owner = this.scope.access?.owner();
    const current = () => attempt === this.regionOrderAttempt && generation === this.loadGeneration && scopeVersion === this.scopeVersion;
    this.savingOrder.set(true);
    let dispatched = false;
    try {
      const recovery = await this.loadRegionOrderRecovery();
      const liveOwner = this.scope.access?.owner();
      if (!current() || !this.workspaceCanEdit() || !this.rasterLoaded() || !this.frameVerified() || !this.sameDisplayEvidence(display, this.display())
        || owner?.workspaceNamespace !== liveOwner?.workspaceNamespace || owner?.accountId !== liveOwner?.accountId
        || !this.matchesOrder(this.regions().map(region => region.id), submitted)
        || !this.matchesOrder(this.originalOrder(), expected)
        || !this.matchesOrder(this.loadedSurfaceRegionOrder, expectedFull)) return;
      const recoveryScope = liveOwner ? recovery.scope(liveOwner, display) : null;
      const prepared = recoveryScope ? recovery.prepare(recoveryScope, submitted, expectedFull, full) : null;
      if (!current() || !recoveryScope || !prepared?.ok) {
        if (current()) this.regionOrderRecoveryStatus.set('Region order was not sent because its recovery evidence could not be preserved.');
        return;
      }
      this.regionOrderRecoveryStatus.set('Region order intent preserved before dispatch.');
      this.refreshRecoveredRegionOrders(false);
      this.pendingOrderWrite = this.captureOrderRequest(display, submitted, expectedFull);
      dispatched = true;
      const onError = (error: { status?: number }) => {
        if (!current()) return;
        this.retainUnknownOutcome(error);
        this.retainRegionOrder(this.unknownOutcome());
        this.pendingOrderWrite = null; this.savingOrder.set(false); this.uncertainOrder.set(true);
        this.refreshRecoveredRegionOrders(false);
        this.actionStatus.set(this.unknownOutcome()
          ? 'Reading order save is unconfirmed. Keep this editor open and ask your project owner to check the request.'
          : error?.status === 409
            ? 'Reading order changed elsewhere. Your draft is retained; reload and reconcile before saving.'
            : 'Reading order save was refused. Your draft is retained.');
      };
      this.api.updateCaptureReadingOrder(display, submitted, expectedFull).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: value => {
          if (!current()) return;
          const reply = value as { surfaceId?: unknown; regionIds?: unknown } | null;
          if (reply?.surfaceId !== display.surfaceId || !this.matchesOrder(reply.regionIds, full)) {
            onError({ status: 0 });
            return;
          }
          this.savingOrder.set(false); this.pendingOrderWrite = null; this.uncertainOrder.set(false);
          const acknowledged = recovery.acknowledge(prepared.operationId, { surfaceId: display.surfaceId, regionIds: full });
          this.regionOrderRecoveryStatus.set(acknowledged.ok
            ? 'Region order acknowledgement preserved.' : 'Region order saved, but its acknowledgement could not be preserved.');
          this.refreshRecoveredRegionOrders(false);
          this.originalOrder.set(submitted);
          this.loadedSurfaceRegionOrder = full;
          this.actionStatus.set('reading order saved');
          this.emitCommittedGeometry(display);
        },
        error: onError,
        complete: () => { if (current() && this.pendingOrderWrite) onError({ status: 0 }); },
      });
    } catch {
      if (current() && this.workspaceAvailable())
        this.regionOrderRecoveryStatus.set('Region order was not sent because its recovery evidence could not be loaded.');
    } finally {
      if (!dispatched && current()) this.savingOrder.set(false);
    }
  }

  protected activeRegionId(): string {
    return this.lineOrderRegionId();
  }

  private loadLineGeometryRecovery(): Promise<LineGeometryRecoveryStore> {
    return this.lineGeometryRecoveryLoad ??= import('./line-geometry-recovery')
      .then(module => this.lineGeometryRecovery = new module.LineGeometryRecoveryStore())
      .catch(error => { this.lineGeometryRecoveryLoad = null; throw error; });
  }

  private async refreshRecoveredLineGeometry(lineId = this.selectedId(), clearStatus = true): Promise<boolean> {
    const generation = this.loadGeneration;
    const storageGeneration = this.recoveryStorageGeneration;
    this.recoveredLineGeometry.set([]);
    if (clearStatus) this.lineGeometryRecoveryStatus.set('');
    if (!lineId || !this.workspaceAvailable() || !this.frameVerified() || !this.rasterLoaded()
      || this.freshLoadPending || this.loadedProjectGeneration !== this.loadGeneration || !this.mountedFrameOwner) return false;
    const line = this.lines().find(candidate => candidate.id === lineId);
    const display = this.display(), owner = this.scope.access?.owner();
    if (!line || !display || !owner || this.scope.access?.projectId() !== this.projectId()) return false;
    const regionId = line.regionId || null;
    try {
      const recovery = await this.loadLineGeometryRecovery();
      const current = this.lines().find(candidate => candidate.id === lineId);
      if (!this.recoveredContextCurrent(generation, display, owner)
        || storageGeneration !== this.recoveryStorageGeneration
        || this.selectedId() !== lineId
        || !current || (current.regionId || null) !== regionId) return false;
      const scope = recovery.scope(owner, display, lineId, regionId);
      if (!scope) { if (clearStatus) this.lineGeometryRecoveryStatus.set('Line geometry recovery scope is unavailable.'); return false; }
      const inspected = recovery.inspect(scope);
      if (inspected.status !== 'ok') {
        if (clearStatus) this.lineGeometryRecoveryStatus.set('Stored line geometry evidence could not be verified and was not loaded.');
        return false;
      }
      this.recoveredLineGeometry.set(inspected.records);
      return true;
    } catch {
      if (clearStatus && generation === this.loadGeneration) this.lineGeometryRecoveryStatus.set('Stored line geometry evidence could not be loaded.');
      return false;
    }
  }

  private loadLineCreationRecovery(): Promise<LineCreationRecoveryStore> {
    return this.lineCreationRecoveryLoad ??= import('./line-creation-recovery')
      .then(module => this.lineCreationRecovery = new module.LineCreationRecoveryStore())
      .catch(error => { this.lineCreationRecoveryLoad = null; throw error; });
  }

  private async refreshRecoveredLineCreations(clearStatus = true): Promise<boolean> {
    const generation = this.loadGeneration;
    const storageGeneration = this.recoveryStorageGeneration;
    const regionId = this.activeRegionId();
    this.recoveredLineCreations.set([]);
    if (clearStatus) this.lineCreationRecoveryStatus.set('');
    if (!this.workspaceAvailable() || !this.frameVerified() || !this.rasterLoaded()
      || this.freshLoadPending || this.loadedProjectGeneration !== this.loadGeneration || !this.mountedFrameOwner) return false;
    const display = this.display(), owner = this.scope.access?.owner();
    if (!display || !owner || this.scope.access?.projectId() !== this.projectId()) return false;
    try {
      const recovery = await this.loadLineCreationRecovery();
      if (!this.recoveredContextCurrent(generation, display, owner)
        || storageGeneration !== this.recoveryStorageGeneration || regionId !== this.activeRegionId()) return false;
      const records: LineCreationRecoveryObservation[] = [];
      const scopes = new Set<string | null>([null]);
      if (this.regions().some(region => region.id === regionId)) scopes.add(regionId);
      for (const originalRegion of scopes) {
        const scope = recovery.scope(owner, display, originalRegion);
        if (!scope) { if (clearStatus) this.lineCreationRecoveryStatus.set('New line recovery scope is unavailable.'); return false; }
        const inspected = recovery.inspect(scope);
        if (inspected.status !== 'ok') {
          if (clearStatus) this.lineCreationRecoveryStatus.set('Stored new-line evidence could not be verified and was not loaded.');
          return false;
        }
        records.push(...inspected.records);
      }
      records.sort((a, b) => a.operationId.localeCompare(b.operationId));
      this.recoveredLineCreations.set(records);
      return true;
    } catch {
      if (clearStatus && generation === this.loadGeneration) this.lineCreationRecoveryStatus.set('Stored new-line evidence could not be loaded.');
      return false;
    }
  }

  private loadLineRestructureRecovery(): Promise<LineRestructureRecoveryStore> {
    return this.lineRestructureRecoveryLoad ??= import('./line-restructure-recovery')
      .then(module => this.lineRestructureRecovery = new module.LineRestructureRecoveryStore())
      .catch(error => { this.lineRestructureRecoveryLoad = null; throw error; });
  }

  private async refreshRecoveredLineRestructures(clearStatus = true): Promise<boolean> {
    const generation = this.loadGeneration;
    const storageGeneration = this.recoveryStorageGeneration;
    this.recoveredLineRestructures.set([]);
    if (clearStatus) this.lineRestructureRecoveryStatus.set('');
    if (!this.workspaceAvailable() || !this.frameVerified() || !this.rasterLoaded()
      || this.freshLoadPending || this.loadedProjectGeneration !== this.loadGeneration || !this.mountedFrameOwner) return false;
    const display = this.display(), owner = this.scope.access?.owner();
    if (!display || !owner || this.scope.access?.projectId() !== this.projectId()) return false;
    try {
      const recovery = await this.loadLineRestructureRecovery();
      if (!this.recoveredContextCurrent(generation, display, owner)
        || storageGeneration !== this.recoveryStorageGeneration) return false;
      const scope = recovery.scope(owner, display);
      if (!scope) { if (clearStatus) this.lineRestructureRecoveryStatus.set('Split/merge recovery scope is unavailable.'); return false; }
      const inspected = recovery.inspect(scope);
      if (inspected.status !== 'ok') {
        if (clearStatus) this.lineRestructureRecoveryStatus.set('Stored split/merge evidence could not be verified and was not loaded.');
        return false;
      }
      this.recoveredLineRestructures.set(inspected.records);
      return true;
    } catch {
      if (clearStatus && generation === this.loadGeneration) this.lineRestructureRecoveryStatus.set('Stored split/merge evidence could not be loaded.');
      return false;
    }
  }

  private loadRegionOrderRecovery(): Promise<GeometryRegionOrderRecoveryStore> {
    return this.regionOrderRecoveryLoad ??= import('./region-order-recovery')
      .then(module => this.regionOrderRecovery = new module.GeometryRegionOrderRecoveryStore())
      .catch(error => { this.regionOrderRecoveryLoad = null; throw error; });
  }

  private async refreshRecoveredRegionOrders(clearStatus = true): Promise<boolean> {
    const generation = this.loadGeneration;
    const storageGeneration = this.recoveryStorageGeneration;
    this.recoveredRegionOrders.set([]);
    if (clearStatus) this.regionOrderRecoveryStatus.set('');
    if (!this.workspaceAvailable() || !this.frameVerified() || !this.rasterLoaded()
      || this.freshLoadPending || this.loadedProjectGeneration !== this.loadGeneration || !this.mountedFrameOwner) return false;
    const display = this.display(), owner = this.scope.access?.owner();
    if (!display || !owner || this.scope.access?.projectId() !== this.projectId()) return false;
    try {
      const recovery = await this.loadRegionOrderRecovery();
      if (!this.recoveredContextCurrent(generation, display, owner)
        || storageGeneration !== this.recoveryStorageGeneration) return false;
      const scope = recovery.scope(owner, display);
      if (!scope) { if (clearStatus) this.regionOrderRecoveryStatus.set('Region order recovery scope is unavailable.'); return false; }
      const inspected = recovery.inspect(scope);
      if (inspected.status !== 'ok') {
        if (clearStatus) this.regionOrderRecoveryStatus.set('Stored region order evidence could not be verified and was not loaded.');
        return false;
      }
      const currentRegionIds = new Set(this.regions().map(region => region.id));
      const records = inspected.records.filter(record => record.submitted.every(id => currentRegionIds.has(id)));
      this.recoveredRegionOrders.set(records);
      return true;
    } catch {
      if (clearStatus && generation === this.loadGeneration) this.regionOrderRecoveryStatus.set('Stored region order evidence could not be loaded.');
      return false;
    }
  }

  private loadLineOrderRecovery(): Promise<GeometryOrderRecoveryStore> {
    return this.lineOrderRecoveryLoad ??= import('./geometry-order-recovery')
      .then(module => this.lineOrderRecovery = new module.GeometryOrderRecoveryStore())
      .catch(error => { this.lineOrderRecoveryLoad = null; throw error; });
  }

  private async refreshRecoveredLineOrders(clearStatus = true): Promise<boolean> {
    const generation = this.loadGeneration;
    const storageGeneration = this.recoveryStorageGeneration;
    this.recoveredLineOrders.set([]);
    if (clearStatus) this.lineOrderRecoveryStatus.set('');
    if (!this.workspaceAvailable() || !this.frameVerified() || !this.rasterLoaded()
      || this.freshLoadPending || this.loadedProjectGeneration !== this.loadGeneration || !this.mountedFrameOwner) return false;
    const display = this.display(), owner = this.scope.access?.owner(), regionId = this.activeRegionId();
    if (!display || !owner || this.scope.access?.projectId() !== this.projectId()) return false;
    if (!this.regions().some(region => region.id === regionId)) return true;
    try {
      const recovery = await this.loadLineOrderRecovery();
      if (!this.recoveredContextCurrent(generation, display, owner)
        || storageGeneration !== this.recoveryStorageGeneration || regionId !== this.activeRegionId()) return false;
      const scope = recovery.scope(owner, display, regionId);
      if (!scope) { if (clearStatus) this.lineOrderRecoveryStatus.set('Line order recovery scope is unavailable.'); return false; }
      const inspected = recovery.inspect(scope);
      if (inspected.status !== 'ok') {
        if (clearStatus) this.lineOrderRecoveryStatus.set('Stored line order evidence could not be verified and was not loaded.');
        return false;
      }
      const currentLineIds = new Set(this.lines().map(line => line.id));
      const records = inspected.records.filter(record => record.scope.regionId === regionId
        && record.submitted.every(id => currentLineIds.has(id)));
      this.recoveredLineOrders.set(records);
      return true;
    } catch {
      if (clearStatus && generation === this.loadGeneration) this.lineOrderRecoveryStatus.set('Stored line order evidence could not be loaded.');
      return false;
    }
  }

  protected selectOrderRegion(regionId: string): void {
    if (!this.workspaceAvailable()) return;
    if (this.unknownOutcome() || this.discarding() || this.lineOrderDirty() || this.savingLineOrder() || this.changingStructure()
      || !this.regions().some(region => region.id === regionId)) return;
    this.lineOrderRegionId.set(regionId);
    this.lineOrderRecoveryStatus.set('');
    this.lineCreationRecoveryStatus.set('');
    const lines = this.lines().filter(line => line.regionId === regionId).map(line => line.id);
    this.lineOrder.set(lines); this.originalLineOrder.set([...lines]);
    this.refreshRecoveredRegionOrders();
    this.refreshRecoveredLineOrders();
    this.refreshRecoveredLineCreations();
  }

  private matchesGeometryPoints(value: unknown, expected: GeometryPoint[]): boolean {
    return Array.isArray(value) && value.length === expected.length
      && expected.every(({ x, y }, i) => value[i]?.x === x && value[i]?.y === y);
  }

  private matchesOrder(value: unknown, expected: string[]): boolean {
    return Array.isArray(value) && value.length === expected.length
      && expected.every((id, i) => value[i] === id);
  }

  private replaceSlots(full: string[], selected: string[], replacement: string[]): string[] {
    const targets = new Set(selected); let index = 0;
    return full.map(id => targets.has(id) ? replacement[index++] : id);
  }

  protected orderedLines(): { id: string }[] {
    const ids = this.lineOrder();
    const byId = new Map(this.lines().map(l => [l.id, l]));
    return ids.filter(id => byId.has(id)).map(id => ({ id }));
  }

  protected moveLine(lineId: string, delta: number): void {
    if (!this.workspaceAvailable()) return;
    if (this.changingStructure() || this.discarding()) return;
    const list = [...this.lineOrder()];
    const index = list.indexOf(lineId);
    const target = index + delta;
    if (index < 0 || target < 0 || target >= list.length) return;
    [list[index], list[target]] = [list[target], list[index]];
    this.lineOrder.set(list);
  }

  protected async saveLineOrder(): Promise<void> {
    if (!this.workspaceCanEdit()) return;
    const display = this.display();
    if (!display || this.unknownOutcome() || this.locked() || this.savingGeometry() || this.savingOrder() || this.savingLineOrder() || this.changingStructure() || this.newLineDraft() || !this.lineOrderDirty() && !this.uncertainLineOrder()) return;
    const submitted = [...this.lineOrder()];
    const expected = [...this.originalLineOrder()];
    const regionId = this.activeRegionId();
    const expectedFull = [...(this.loadedRegionLineIds.get(regionId) ?? [])];
    const full = this.replaceSlots(expectedFull, expected, submitted);
    const attempt = ++this.lineOrderAttempt;
    const generation = this.loadGeneration;
    const scopeVersion = this.scopeVersion;
    const owner = this.scope.access?.owner();
    const current = () => attempt === this.lineOrderAttempt && generation === this.loadGeneration && scopeVersion === this.scopeVersion;
    this.savingLineOrder.set(true);
    let dispatched = false;
    try {
      const recovery = await this.loadLineOrderRecovery();
      const liveOwner = this.scope.access?.owner();
      if (!current() || !this.workspaceCanEdit() || !this.rasterLoaded() || !this.frameVerified() || !this.sameDisplayEvidence(display, this.display())
        || owner?.workspaceNamespace !== liveOwner?.workspaceNamespace || owner?.accountId !== liveOwner?.accountId
        || regionId !== this.activeRegionId()
        || !this.matchesOrder(this.lineOrder(), submitted) || !this.matchesOrder(this.originalLineOrder(), expected)
        || !this.matchesOrder(this.loadedRegionLineIds.get(regionId) ?? [], expectedFull)) return;
      const recoveryScope = liveOwner ? recovery.scope(liveOwner, display, regionId) : null;
      const prepared = recoveryScope ? recovery.prepare(recoveryScope, submitted, expectedFull, full) : null;
      if (!current() || !recoveryScope || !prepared?.ok) {
        if (current()) this.lineOrderRecoveryStatus.set('Line order was not sent because its recovery evidence could not be preserved.');
        return;
      }
      this.lineOrderRecoveryStatus.set('Line order intent preserved before dispatch.');
      this.refreshRecoveredLineOrders(false);
      this.pendingLineOrderWrite = Object.freeze({ ...this.captureOrderRequest(display, submitted, expectedFull), regionId });
      dispatched = true;
      const onError = (error: { status?: number }) => {
        if (!current()) return;
        this.retainUnknownOutcome(error);
        this.retainLineOrder(this.unknownOutcome());
        this.pendingLineOrderWrite = null; this.savingLineOrder.set(false); this.uncertainLineOrder.set(true);
        this.refreshRecoveredLineOrders(false);
        this.actionStatus.set(error?.status === 409
          ? 'Line order changed elsewhere. Your draft is retained; reload and reconcile before saving.' : 'Line order save failed; your draft is retained.');
      };
      this.api.updateCaptureLineOrder(display, regionId, submitted, expectedFull).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: value => {
          if (!current()) return;
          const reply = value as { regionId?: unknown; lineIds?: unknown } | null;
          if (reply?.regionId !== regionId || !this.matchesOrder(reply.lineIds, full)) {
            onError({ status: 0 });
            return;
          }
          this.savingLineOrder.set(false); this.pendingLineOrderWrite = null; this.uncertainLineOrder.set(false);
          const acknowledged = recovery.acknowledge(prepared.operationId, { regionId, lineIds: full });
          this.lineOrderRecoveryStatus.set(acknowledged.ok
            ? 'Line order acknowledgement preserved.' : 'Line order saved, but its acknowledgement could not be preserved.');
          this.refreshRecoveredLineOrders(false);
          this.originalLineOrder.set(submitted);
          this.loadedRegionLineIds.set(regionId, full);
          this.loadedSurfaceLineIds = this.replaceSlots(this.loadedSurfaceLineIds, expectedFull, full);
          this.lines.update(lines => {
            const byId = new Map(lines.map(line => [line.id, line]));
            const ids = this.replaceSlots(lines.map(line => line.id), expected, submitted);
            return ids.map(id => byId.get(id)!);
          });
          this.actionStatus.set('line order saved');
          this.emitCommittedGeometry(display);
        },
        error: onError,
        complete: () => { if (current() && this.pendingLineOrderWrite) onError({ status: 0 }); },
      });
    } catch {
      if (current() && this.workspaceAvailable())
        this.lineOrderRecoveryStatus.set('Line order was not sent because its recovery evidence could not be loaded.');
    } finally {
      if (!dispatched && current()) this.savingLineOrder.set(false);
    }
  }
}
