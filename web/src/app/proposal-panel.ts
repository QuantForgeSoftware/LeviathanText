/**
 * AI assistance panel (todo Phase 2: candidate readings with opt-in acceptance).
 * The client names a revision + scalar range; the server resolves the evidence and
 * never trusts client-supplied source text. Accepting creates an L2 editorial revision;
 * L1 diplomatic text is untouched (interchange-and-api.md §2.3).
 */
import { Component, input, output, signal, SimpleChanges, Inject, Optional } from '@angular/core';
import { take } from 'rxjs';
import { ApiClient } from './api-client';
import { WORKSPACE_ACCESS, WorkspaceAccess, WorkspaceRequestIntent } from './workspace-access-types';

interface ProviderRow {
  configRef: string;
  settings: {
    modelId: string;
    maxSpendUsd?: number | null;
    maxRequests?: number;
    maxOutputTokens?: number;
  };
}

interface ProposalSource {
  intent: WorkspaceRequestIntent;
  lineId: string;
  revisionId: string;
  range: { start: number; end: number };
  edition: boolean;
}

const ACCEPTANCE_UNKNOWN = 'Acceptance has not been confirmed. The proposal is retained; retry is blocked pending reconciliation.';

export interface ProposalSavedEvent {
  lineId: string;
  sourceRevisionId: string;
  kind: 'editorial' | 'advisory';
}

type AdvisoryAnnotationKind = 'Translation' | 'StructuredExtraction' | 'LexicalAnnotation' | 'MorphologicalAnnotation';

export interface AdvisorySaveIntent {
  readonly token: object;
  readonly proposalId: string;
  readonly lineId: string;
  readonly body: Readonly<{
    kind: AdvisoryAnnotationKind;
    anchoredRevisionId: string;
    range: Readonly<{ start: number; end: number }>;
    alternativeText: string;
    description: string;
  }>;
}

export type AdvisorySaveEvidence = { readonly phase: 'pending'; readonly intent: AdvisorySaveIntent }
  | { readonly phase: 'acknowledged'; readonly token: object; readonly annotationId: string | null }
  | { readonly phase: 'unsent'; readonly token: object }
  | { readonly phase: 'unknown' | 'refused'; readonly token: object };

@Component({
  selector: 'app-proposal-panel',
  standalone: true,
  template: `
    <section [hidden]="!workspaceWritable()" [attr.inert]="workspaceWritable() ? null : ''">
      <h3>AI assistance <small>(opt-in; L1 stays untouched)</small></h3>

      @if (rawRevision()) {
        <div class="edition-draft">
          <h4>Edition draft</h4>
          <button type="button" (click)="proposeEdition(false)" [disabled]="!canProposeEdition()">Preview lowercase draft</button>
          <button type="button" (click)="proposeEdition(true)" [disabled]="!canProposeEdition()">Add word spaces with Neon</button>
          <p class="hint">Word division sends the OCR text to the configured Neon provider.</p>
        </div>
      }
      @if (diplomaticAvailable() && providers().length === 0) {
        <p class="hint">No providers configured on the server (see README: provider configuration).</p>
      } @else if (diplomaticAvailable()) {
        <label>Provider
          <select [disabled]="!workspaceWritable()" [value]="providerRef()" (change)="onProvider($event)">
            @for (provider of providers(); track provider.configRef) {
              <option [value]="provider.configRef">{{ provider.configRef }} ({{ provider.settings.modelId }}{{ providerBudget(provider) }})</option>
            }
          </select>
        </label>
        <label>Task
          <select [disabled]="!workspaceWritable()" [value]="task()" (change)="onTask($event)">
            @for (option of tasks; track option) {
              <option [value]="option">{{ option }}</option>
            }
          </select>
        </label>
        <button type="button" (click)="propose()" [disabled]="busy() || !workspaceWritable() || parentWriteBlocked()">Propose at current revision</button>
      }

      @if (proposal(); as p) {
        <div class="proposal">
          @if (isEditionDraft(p)) {
            <p><b>Original OCR</b> <span class="greek">{{ rawRevision()?.text }}</span></p>
            <p class="hint">Source revision <code>{{ rawRevision()?.id }}</code></p>
            <p><b>Edition draft</b> <span class="greek">{{ textOf(p) }}</span></p>
            <button type="button" (click)="downloadEdition(p)" [disabled]="busy() || !workspaceAvailable()">Download draft JSON</button>
          } @else {
            <p><b>Proposed:</b> <span class="greek">{{ textOf(p) }}</span></p>
          }
          <p class="hint">proposal {{ idOf(p) }} · {{ providerOf(p) }} · {{ statusOf(p) }}</p>
          @if (isAdvisory(p)) {
            <p class="hint">Advisory result only; it cannot replace the witness reading.</p>
            <button type="button" (click)="saveAdvisory(p)" [disabled]="busy() || !workspaceWritable() || parentWriteBlocked()">Save as advisory annotation</button>
          } @else {
            <button type="button" (click)="accept()" [disabled]="busy() || !workspaceWritable() || parentWriteBlocked()">Accept as editorial (L2)</button>
          }
        </div>
      }
      @if (message()) { <p class="hint">{{ message() }}</p> }
    </section>
  `,
  styles: [`
    .greek { font-size: 1.2rem; white-space: pre-wrap; }
    .hint { color: #667; font-size: 0.85rem; }
    .proposal { border: 1px solid #ccd; padding: 0.6rem; margin-top: 0.6rem; }
  `],
})
export class ProposalPanel {
  lineId = input.required<string>();
  revisionId = input.required<string>();
  rangeStart = input.required<number>();
  rangeEnd = input.required<number>();
  rawRevision = input<{ id: string; text: string } | null>(null);
  diplomaticAvailable = input(true);
  writeBlocked = input<boolean | (() => boolean)>(false);
  scopeFenced = input(false);
  savePreflight = input<() => boolean>(() => true);
  protected parentWriteBlocked(): boolean {
    const guard = this.writeBlocked();
    return typeof guard === 'function' ? guard() : guard;
  }
  readonly saved = output<ProposalSavedEvent>();
  readonly mutationPending = output<boolean>();
  readonly advisorySaveEvidence = output<AdvisorySaveEvidence>();
  protected workspaceAvailable(): boolean { return this.access?.isActive() === true; }

  protected workspaceWritable(): boolean {
    return this.workspaceAvailable()
      && ['admin', 'annotator', 'reviewer'].includes(this.access?.state().principal?.role.toLowerCase() ?? '');
  }
  protected readonly tasks = ['candidateReading', 'wordDivision', 'expansion', 'accentuation', 'restoration',
    'translation', 'structuredExtraction', 'lexicalAnnotation', 'morphologicalAnnotation'];
  protected readonly providers = signal<ProviderRow[]>([]);
  protected readonly providerRef = signal('');
  protected readonly task = signal('candidateReading');
  protected readonly proposal = signal<Record<string, unknown> | null>(null);
  protected readonly busy = signal(false);
  protected readonly message = signal('');

  private readonly api: ApiClient;
  private source: ProposalSource | null = null;
  private requestVersion = 0;
  private unsubscribeAccess: (() => void) | null = null;
  private hasPendingMutation = false;
  private initialized = false;

  constructor(api: ApiClient, @Optional() @Inject(WORKSPACE_ACCESS) private readonly access: WorkspaceAccess | null) {
    this.api = api;
    this.unsubscribeAccess = access?.subscribe(state => {
      if (state.status !== 'active' || !this.workspaceWritable()) {
        this.requestVersion++;
        if (!this.hasPendingMutation) this.busy.set(false);
      } else if (this.initialized && this.providers().length === 0) this.loadProviders();
    }) ?? null;
  }

  ngOnChanges(changes: SimpleChanges): void {
    const raw = changes['rawRevision'];
    if (changes['lineId'] || changes['revisionId'] || raw?.previousValue?.id !== raw?.currentValue?.id) {
      if (this.hasPendingMutation) return; // A parent change does not prove a submitted write rolled back.
      this.requestVersion++;
      this.clearProposal();
      this.busy.set(false);
      this.message.set('');
    }
    if (changes['diplomaticAvailable'] && this.initialized && this.providers().length === 0) this.loadProviders();
  }

  ngOnInit(): void { this.initialized = true; this.loadProviders(); }

  private loadProviders(): void {
    if (!this.diplomaticAvailable() || !this.workspaceWritable()) return;
    const intent = this.access?.capture();
    if (!intent) return;
    this.api.forWorkspaceRequest(intent).providers().subscribe({
      next: (response) => {
        if (!intent.current()) return;
        this.providers.set(response.providers ?? []);
        if ((response.providers ?? []).length > 0) this.providerRef.set(response.providers[0].configRef);
      },
      error: () => { if (intent.current()) this.providers.set([]); },
    });
  }

  ngOnDestroy(): void { this.requestVersion++; this.unsubscribeAccess?.(); this.unsubscribeAccess = null; }

  protected providerBudget(provider: ProviderRow): string {
    const parts: string[] = [];
    if (provider.settings.maxSpendUsd != null) parts.push(`$${provider.settings.maxSpendUsd}`);
    if ((provider.settings.maxRequests ?? 0) > 0) parts.push(`${provider.settings.maxRequests} req`);
    return parts.length > 0 ? ` · cap ${parts.join('/')}` : '';
  }

  protected onProvider(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLSelectElement).value = this.providerRef();
      return;
    }
    this.providerRef.set((event.target as HTMLSelectElement).value);
  }

  protected onTask(event: Event): void {
    if (!this.workspaceWritable()) {
      if (event.target) (event.target as HTMLSelectElement).value = this.task();
      return;
    }
    this.task.set((event.target as HTMLSelectElement).value);
  }

  protected propose(): void {
    if (!this.diplomaticAvailable() || !this.workspaceWritable() || this.busy() || this.parentWriteBlocked()) return;
    this.requestProposal(this.revisionId(), { start: this.rangeStart(), end: this.rangeEnd() },
      this.task(), this.providerRef(), 'pilot-v1', false);
  }

  protected canProposeEdition(): boolean {
    return !!this.rawRevision()?.text.trim() && this.workspaceWritable() && !this.busy() && !this.parentWriteBlocked();
  }

  protected proposeEdition(divide: boolean): void {
    const raw = this.rawRevision();
    if (!raw || !this.canProposeEdition()) return;
    this.requestProposal(raw.id, { start: 0, end: Array.from(raw.text).length }, 'editionDraft',
      divide ? 'edition-neon' : 'edition-local',
      divide ? 'greek-lowercase-edition-v1+greek-word-division-v1' : 'greek-lowercase-edition-v1', true);
  }

  private requestProposal(revisionId: string, range: { start: number; end: number }, task: string,
      providerConfigRef: string, promptVersion: string, edition: boolean): void {
    const intent = this.access?.capture();
    if (!intent) return;
    const version = ++this.requestVersion;
    const source: ProposalSource = { intent, lineId: this.lineId(), revisionId, range, edition };
    this.clearProposal();
    this.busy.set(true);
    this.message.set('');
    this.api.forWorkspaceRequest(intent).propose({
      targetRevisionId: source.revisionId,
      range: source.range,
      task,
      providerConfigRef,
      promptVersion,
    }).subscribe({
      next: (result) => {
        if (!this.isCurrentRequest(version, source)) return;
        this.busy.set(false);
        if (this.hasPendingMutation) { this.hasPendingMutation = false; this.mutationPending.emit(false); }
        const failure = (result as { failure?: { reason?: string } }).failure;
        if (failure) {
          this.message.set(`provider failed: ${failure.reason ?? 'unknown'}`);
          this.proposal.set(null);
          return;
        }
        if (!this.matchesSource(result as Record<string, unknown>, source)) {
          this.message.set('proposal source does not match; request a new proposal');
          return;
        }
        this.source = source;
        this.proposal.set(result as Record<string, unknown>);
      },
      error: () => {
        if (!this.isCurrentRequest(version, source)) return;
        this.busy.set(false);
        if (this.hasPendingMutation) { this.hasPendingMutation = false; this.mutationPending.emit(false); }
        this.message.set('proposal request failed (provider error or unknown configuration)');
      },
    });
  }

  protected accept(): void {
    const proposal = this.proposal();
    if (!proposal || !this.canSave(proposal) || !this.savePreflight()()) return;
    const version = this.requestVersion;
    const source = this.source!;
    const proposalId = this.idOf(proposal);
    const task = (proposal['request'] as Record<string, unknown>)['task'];
    this.busy.set(true);
    this.hasPendingMutation = true; this.mutationPending.emit(true);
    if (!this.isCurrentRequest(version, source)) {
      // The parent notification is synchronous. No acceptance was sent.
      this.abortUnsentSave();
      return;
    }
    this.api.forWorkspaceRequest(source.intent).acceptProposal(proposalId, proposal, 'workspace-editor').pipe(take(1)).subscribe({
      next: result => {
        if (!this.isCurrentRequest(version, source)) return;
        if (!this.matchesAcceptance(result, proposalId, task, source)) {
          this.message.set(ACCEPTANCE_UNKNOWN);
          return;
        }
        this.busy.set(false);
        if (this.hasPendingMutation) { this.hasPendingMutation = false; this.mutationPending.emit(false); }
        this.message.set('accepted as L2 editorial revision');
        this.clearProposal();
        this.saved.emit({ lineId: source.lineId, sourceRevisionId: source.revisionId, kind: 'editorial' });
      },
      error: (error: { status?: number }) => {
        if (!this.isCurrentRequest(version, source)) return;
        if (![400, 409, 412, 422].includes(error?.status ?? 0)) {
          this.message.set(ACCEPTANCE_UNKNOWN);
          return;
        }
        this.busy.set(false);
        if (this.hasPendingMutation) { this.hasPendingMutation = false; this.mutationPending.emit(false); }
        this.message.set('acceptance failed (stale target or blocked proposal)');
      },
    });
  }

  protected textOf(proposal: Record<string, unknown>): string {
    return String(proposal['proposedText'] ?? '');
  }

  protected idOf(proposal: Record<string, unknown>): string {
    return String(proposal['id'] ?? '');
  }

  protected providerOf(proposal: Record<string, unknown>): string {
    return `${proposal['providerId'] ?? '?'}/${proposal['modelId'] ?? '?'}`;
  }

  protected isEditionDraft(proposal: Record<string, unknown>): boolean {
    const request = proposal['request'] as Record<string, unknown> | undefined;
    return request?.['task'] === 'editionDraft';
  }

  protected downloadEdition(proposal: Record<string, unknown>): void {
    if (!this.isEditionDraft(proposal) || !this.source || proposal !== this.proposal()
      || !this.isCurrentRequest(this.requestVersion, this.source) || !this.matchesSource(proposal, this.source)) return;
    const content = JSON.stringify({
      schemaVersion: 1,
      projectId: this.source.intent.projectId,
      lineId: this.source.lineId,
      sourceRevisionId: this.source.revisionId,
      proposal,
    }, null, 2) + '\n';
    const url = URL.createObjectURL(new Blob([content], { type: 'application/json' }));
    try {
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = `${this.source.lineId}-edition-draft.json`;
      anchor.click();
    } finally {
      setTimeout(() => URL.revokeObjectURL(url), 0);
    }
  }

  protected isAdvisory(proposal: Record<string, unknown>): boolean {
    const request = proposal['request'] as Record<string, unknown> | undefined;
    const task = String(request?.['task'] ?? '');
    return ['Translation', 'translation', 'StructuredExtraction', 'structuredExtraction',
      'LexicalAnnotation', 'lexicalAnnotation', 'MorphologicalAnnotation',
      'morphologicalAnnotation'].includes(task);
  }

  protected saveAdvisory(proposal: Record<string, unknown>): void {
    const kind = this.advisoryKind(proposal);
    if (!kind || !this.canSave(proposal) || !this.savePreflight()()) return;
    const source = this.source!;
    const version = this.requestVersion;
    const body = Object.freeze({
      kind,
      anchoredRevisionId: source.revisionId,
      range: Object.freeze({ ...source.range }),
      alternativeText: this.textOf(proposal),
      description: `${kind} · ${this.providerOf(proposal)}`,
    });
    const token = Object.freeze({});
    const intent: AdvisorySaveIntent = Object.freeze({
      token, proposalId: this.idOf(proposal), lineId: source.lineId, body,
    });
    this.busy.set(true);
    this.hasPendingMutation = true; this.mutationPending.emit(true);
    if (!this.isCurrentRequest(version, source)) {
      this.abortUnsentSave();
      return;
    }
    this.advisorySaveEvidence.emit({ phase: 'pending', intent });
    if (!this.isCurrentRequest(version, source)) {
      this.advisorySaveEvidence.emit({ phase: 'unsent', token });
      this.abortUnsentSave();
      return;
    }
    this.api.forWorkspaceRequest(source.intent).addAnnotation(intent.lineId, body).subscribe({
      next: result => {
        if (!this.isCurrentRequest(version, source)) return;
        this.advisorySaveEvidence.emit({
          phase: 'acknowledged', token, annotationId: typeof result?.annotationId === 'string' ? result.annotationId : null,
        });
        this.busy.set(false);
        if (this.hasPendingMutation) { this.hasPendingMutation = false; this.mutationPending.emit(false); }
        this.clearProposal();
        this.message.set('advisory result saved as annotation');
        this.saved.emit({ lineId: source.lineId, sourceRevisionId: source.revisionId, kind: 'advisory' });
      },
      error: (error: { status?: number }) => {
        if (!this.isCurrentRequest(version, source)) return;
        if (![400, 409, 412, 422].includes(error?.status ?? 0)) {
          this.advisorySaveEvidence.emit({ phase: 'unknown', token });
          this.message.set('Advisory save has not been confirmed. The proposal is retained; retry is blocked pending reconciliation.');
          return;
        }
        this.advisorySaveEvidence.emit({ phase: 'refused', token });
        this.busy.set(false);
        if (this.hasPendingMutation) { this.hasPendingMutation = false; this.mutationPending.emit(false); }
        if (error.status === 409) {
          this.clearProposal();
          this.message.set('source revision changed; request a new proposal');
        } else this.message.set('could not save advisory result');
      },
    });
  }

  private abortUnsentSave(): void {
    this.clearProposal();
    this.busy.set(false);
    this.hasPendingMutation = false;
    this.mutationPending.emit(false);
  }

  private clearProposal(): void {
    this.proposal.set(null);
    this.source = null;
  }

  private isCurrentRequest(version: number, source: ProposalSource): boolean {
    return !this.scopeFenced() && source.intent.current() && this.workspaceAvailable() && version === this.requestVersion && source.lineId === this.lineId()
      && source.revisionId === (source.edition ? this.rawRevision()?.id : this.revisionId());
  }

  private matchesSource(proposal: Record<string, unknown>, source: ProposalSource): boolean {
    const request = proposal?.['request'] as Record<string, unknown> | undefined;
    const range = request?.['range'] as { start?: number; end?: number } | undefined;
    return request?.['targetRevisionId'] === source.revisionId
      && range?.start === source.range.start && range?.end === source.range.end
      && this.isEditionDraft(proposal) === source.edition;
  }

  private matchesAcceptance(value: unknown, proposalId: string, task: unknown, source: ProposalSource): boolean {
    const result = value as Record<string, unknown> | null | undefined;
    const accepted = result?.['proposal'] as Record<string, unknown> | undefined;
    const request = accepted?.['request'] as Record<string, unknown> | undefined;
    const receipt = result?.['receipt'] as Record<string, unknown> | undefined;
    const range = receipt?.['range'] as { start?: number; end?: number } | undefined;
    const revisionId = result?.['revisionId'];
    return typeof task === 'string' && typeof result?.['alreadyAccepted'] === 'boolean'
      && typeof revisionId === 'string' && /^rev-[A-Za-z0-9_.:-]{1,63}$/.test(revisionId)
      && accepted?.['status'] === 'accepted' && accepted['id'] === proposalId
      && request?.['task'] === task && this.matchesSource(accepted, source)
      && receipt?.['schemaVersion'] === 1 && receipt['projectId'] === source.intent.projectId
      && receipt['lineId'] === source.lineId && receipt['proposalId'] === proposalId
      && receipt['sourceRevisionId'] === source.revisionId && receipt['editorialRevisionId'] === revisionId
      && receipt['task'] === task && range?.start === source.range.start && range?.end === source.range.end;
  }

  private canSave(proposal: Record<string, unknown>): boolean {
    if (!this.workspaceWritable() || this.busy() || this.parentWriteBlocked()) return false;
    if (proposal === this.proposal() && this.source !== null
      && this.isCurrentRequest(this.requestVersion, this.source)
      && this.matchesSource(proposal, this.source)) return true;
    this.clearProposal();
    this.message.set('source revision changed; request a new proposal');
    return false;
  }

  private advisoryKind(proposal: Record<string, unknown>): AdvisoryAnnotationKind | null {
    const request = proposal['request'] as Record<string, unknown> | undefined;
    const task = String(request?.['task'] ?? '');
    switch (task) {
      case 'Translation': case 'translation': return 'Translation';
      case 'StructuredExtraction': case 'structuredExtraction': return 'StructuredExtraction';
      case 'LexicalAnnotation': case 'lexicalAnnotation': return 'LexicalAnnotation';
      case 'MorphologicalAnnotation': case 'morphologicalAnnotation': return 'MorphologicalAnnotation';
      default: return null;
    }
  }

  protected statusOf(proposal: Record<string, unknown>): string {
    return String(proposal['status'] ?? '');
  }
}
