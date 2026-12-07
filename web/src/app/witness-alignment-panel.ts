import { afterNextRender, Component, computed, DestroyRef, ElementRef, inject, Injector, input, OnChanges, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { ApiClient, CaptureDisplayDescriptor } from './api-client';
import { uniqueWorkspaceProject, WorkspaceComponentScope } from './workspace-component-scope';
import { alignWitness, decodeWitnessText, maxWitnessBytes, witnessPage, WitnessPage } from './witness-alignment';
import { suggestWitnessPairs } from './witness-close-alignment';

@Component({
  selector: 'app-witness-alignment',
  standalone: true,
  template: `
    <details data-workspace-protected [hidden]="!available()" [attr.inert]="available() ? null : ''" (toggle)="onToggle($event)">
      <summary>Align a reference text</summary>
      <p>Choose a local UTF-8 file with one reference reading per line. The preview compares exact text in page order and keeps case, punctuation, accents, and spaces.</p>
      <label>Reference text file <input type="file" accept=".txt,text/plain" (change)="chooseFile($event)" /></label>
      <button type="button" (click)="preview()" [disabled]="!reference() || busy()">Preview alignment</button>
      @if (message()) { <p role="status">{{ message() }}</p> }
      @if (page(); as saved) {
        <label>Saved readings
          <select (change)="chooseTrack($event)">
            @for (track of saved.tracks; track $index) { <option [value]="$index" [selected]="$index === trackIndex()">{{ track.label }}</option> }
          </select>
        </label>
        <label class="close-option">
          <input type="checkbox" [checked]="closeMatchesEnabled()" (change)="chooseCloseMatches($event)" /> Suggest close matches
        </label>
        @if (results(); as result) {
          @if (closeMatchesEnabled()) {
            <p>Possible pairs use text similarity, including a comparison without combining marks and spaces. Check them against the manuscript.</p>
          }
          @if (result.limited) { <p role="status">Close matching reached its work limit. The exact alignment is shown.</p> }
          <p role="status" data-witness-summary>Exact pairs {{ result.paired }} ·
            @if (closeMatchesEnabled()) { Possible pairs {{ result.approximate }} · }
            Ambiguous reference lines {{ result.ambiguous }} · Unmatched reference lines {{ result.unmatched }}</p>
          @if (selectedCrop(); as crop) {
            <figure tabindex="-1" [attr.data-witness-line-id]="crop.id">
              <figcaption>Crop of page line {{ crop.position }}</figcaption>
              <svg [attr.viewBox]="crop.crop" role="img" [attr.aria-label]="'Manuscript crop of page line ' + crop.position">
                <image [attr.href]="imageUrl()" [attr.width]="display().sourceWidth" [attr.height]="display().sourceHeight" preserveAspectRatio="none" />
              </svg>
              <button type="button" (click)="closeCrop()">Close crop</button>
            </figure>
          }
          <table aria-label="Reference line alignment">
            <thead><tr><th scope="col">Reference line</th><th scope="col">Reference text</th><th scope="col">Page line</th><th scope="col">Saved reading</th></tr></thead>
            <tbody>
              @for (row of result.reference; track $index) {
                <tr [attr.data-reference-line]="$index + 1" [attr.data-witness-state]="row.approximate ? 'approximate' : row.pair !== null ? 'paired' : row.ambiguous ? 'ambiguous' : 'unmatched'">
                  <th scope="row">{{ $index + 1 }}</th>
                  <td class="reading" dir="auto">{{ reference()?.[$index] || ' ' }}</td>
                  @if (row.pair !== null) {
                    <td>{{ row.pair + 1 }}
                      @if (row.approximate) { <strong class="possible">Possible match</strong> }
                      @if (saved.lines[row.pair].crop) {
                        <button type="button" (click)="viewCrop(saved.lines[row.pair].id)" [attr.aria-label]="'View crop of page line ' + (row.pair + 1)">Crop</button>
                      }
                    </td>
                    <td class="reading" dir="auto">{{ saved.tracks[trackIndex()].readings[row.pair] }}</td>
                  } @else {
                    <td colspan="2">{{ row.ambiguous ? 'Ambiguous in page order' : 'Unmatched' }}</td>
                  }
                </tr>
              }
            </tbody>
          </table>
          @if (result.paired + result.approximate < saved.lines.length) {
            <details>
              <summary>Unpaired page lines ({{ saved.lines.length - result.paired - result.approximate }})</summary>
              <table aria-label="Unpaired saved page lines">
                <thead><tr><th scope="col">Page line</th><th scope="col">Saved reading</th><th scope="col">Alignment</th></tr></thead>
                <tbody>
                  @for (row of result.saved; track row.id) {
                    @if (row.pair === null) {
                      <tr [attr.data-witness-state]="row.ambiguous ? 'ambiguous' : 'unmatched'">
                        <th scope="row">{{ $index + 1 }}
                          @if (saved.lines[$index].crop) {
                            <button type="button" (click)="viewCrop(row.id)" [attr.aria-label]="'View crop of page line ' + ($index + 1)">Crop</button>
                          }
                        </th>
                        <td class="reading" dir="auto">{{ saved.tracks[trackIndex()].readings[$index] ?? 'No saved reading' }}</td>
                        <td>{{ row.ambiguous ? 'Ambiguous in page order' : 'Unmatched' }}</td>
                      </tr>
                    }
                  }
                </tbody>
              </table>
            </details>
          }
          <p class="snapshot">Project version {{ saved.version }}</p>
        }
      }
    </details>
  `,
  styles: [`
    :host { display: block; margin: 1rem 0; }
    label { display: inline-block; margin-right: .5rem; }
    label:has(select) { display: block; margin-top: .8rem; }
    .close-option { margin-top: .5rem; }
    .possible { display: block; }
    table { border-collapse: collapse; width: 100%; margin-block: .6rem; }
    th, td { padding: .3rem .5rem; border-bottom: 1px solid #d9dce1; text-align: left; vertical-align: top; }
    .reading { overflow-wrap: anywhere; white-space: pre-wrap; }
    figure { margin: 0 0 .6rem; }
    figure svg { display: block; overflow: hidden; width: min(100%, 35rem); max-height: 12rem; }
    .snapshot { font-size: .85rem; }
  `],
})
export class WitnessAlignmentPanel implements OnChanges {
  readonly display = input.required<CaptureDisplayDescriptor>();
  readonly imageUrl = input.required<string>();
  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private attempt = 0;
  protected readonly reference = signal<string[] | null>(null);
  protected readonly page = signal<WitnessPage | null>(null);
  protected readonly trackIndex = signal(0);
  protected readonly closeMatchesEnabled = signal(false);
  private readonly cropLineId = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  private readonly scope = new WorkspaceComponentScope(() => this.clear());
  protected readonly results = computed(() => {
    const reference = this.reference(), page = this.page();
    const track = page?.tracks[this.trackIndex()];
    if (!reference || !page || !track) return null;
    const exact = alignWitness(reference, track.readings);
    const close = this.closeMatchesEnabled() ? suggestWitnessPairs(reference, track.readings, exact) : null;
    const displayRows = (rows: typeof exact.reference, proposals?: NonNullable<typeof close>['reference']) =>
      rows.map((row, i) => {
        const proposal = proposals?.[i];
        const pair = row.pair ?? proposal?.pair ?? null;
        return { pair, approximate: row.pair === null && pair !== null,
          ambiguous: pair === null && (row.candidates > 0 || proposal?.possible === true) };
      });
    const referenceRows = displayRows(exact.reference, close?.reference);
    const saved = displayRows(exact.saved, close?.saved).map((line, i) => ({ ...line, id: page.lines[i].id }));
    const approximate = close?.paired ?? 0;
    const ambiguous = referenceRows.filter(row => row.ambiguous).length;
    return { reference: referenceRows, saved, paired: exact.paired, approximate, ambiguous, limited: close?.limited ?? false,
      unmatched: reference.length - exact.paired - approximate - ambiguous };
  });
  protected readonly selectedCrop = computed(() => {
    const lines = this.page()?.lines ?? [];
    const i = lines.findIndex(line => line.id === this.cropLineId());
    return i >= 0 && lines[i].crop ? { ...lines[i], position: i + 1 } : null;
  });

  protected available(): boolean {
    return this.scope.active() && this.display().recordedChecksumStatus === 'verified' && this.imageUrl().startsWith('blob:');
  }

  ngOnChanges(): void { this.clear(); }

  protected onToggle(event: Event): void {
    if (!(event.currentTarget as HTMLDetailsElement).open) this.clear();
  }

  protected async chooseFile(event: Event): Promise<void> {
    const field = event.target as HTMLInputElement;
    const file = field.files?.[0];
    field.value = '';
    if (!file || !this.available()) return;
    this.clear();
    if (file.size > maxWitnessBytes) { this.message.set('Choose a UTF-8 text file up to 64 KiB.'); return; }
    const intent = this.intent();
    if (!intent?.current()) return;
    this.busy.set(true);
    try {
      const buffer = await file.arrayBuffer();
      if (!intent.current()) return;
      const lines = decodeWitnessText(buffer);
      this.reference.set(lines);
      this.message.set(`${lines.length} reference lines ready.`);
    } catch (error) {
      if (intent.current()) this.message.set(error instanceof Error ? error.message : 'Could not read the reference file.');
    } finally {
      if (intent.current()) this.busy.set(false);
    }
  }

  protected preview(): void {
    if (!this.available() || !this.reference() || this.busy()) return;
    const display = this.display(), intent = this.intent();
    if (!intent?.current()) return;
    this.busy.set(true);
    this.message.set('Reading the current saved page…');
    this.cropLineId.set(null);
    this.page.set(null);
    this.api.forWorkspaceRequest(intent).loadProjectFresh(display.projectId, undefined, display.surfaceId).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => { if (intent.current()) this.busy.set(false); }),
    ).subscribe({
      next: project => {
        if (!intent.current()) return;
        try {
          if (!uniqueWorkspaceProject(project, display.projectId)) throw new Error('The saved page identity needs confirmation.');
          const page = witnessPage(project, display);
          this.trackIndex.set(page.tracks[0].readings.some(reading => reading?.trim()) || page.tracks.length === 1 ? 0 : 1);
          this.page.set(page);
          this.message.set('');
        } catch (error) {
          this.message.set(error instanceof Error ? error.message : 'The saved readings could not be confirmed.');
        }
      },
      error: () => { if (intent.current()) this.message.set('The saved readings could not be loaded.'); },
      complete: () => {
        if (intent.current() && this.message() === 'Reading the current saved page…')
          this.message.set('The saved readings could not be loaded.');
      },
    });
  }

  protected chooseTrack(event: Event): void {
    if (!this.available()) return;
    const index = Number((event.target as HTMLSelectElement).value);
    if (Number.isInteger(index) && this.page()?.tracks[index]) {
      this.cropLineId.set(null);
      this.trackIndex.set(index);
    }
  }

  protected chooseCloseMatches(event: Event): void {
    const option = event.target as HTMLInputElement;
    if (!this.available() || !this.page()) { option.checked = false; return; }
    this.cropLineId.set(null);
    this.closeMatchesEnabled.set(option.checked);
  }

  protected viewCrop(id: string): void {
    if (!this.available() || !this.page()?.lines.some(line => line.id === id && line.crop)) return;
    this.cropLineId.set(id);
    afterNextRender(() => {
      if (this.available() && this.cropLineId() === id) this.element.nativeElement.querySelector('figure')?.focus();
    }, { injector: this.injector });
  }

  protected closeCrop(): void {
    if (!this.available()) return;
    const position = this.selectedCrop()?.position;
    this.cropLineId.set(null);
    if (position) this.element.nativeElement.querySelector<HTMLButtonElement>(`button[aria-label="View crop of page line ${position}"]`)?.focus();
  }

  private intent() {
    const display = this.display(), imageUrl = this.imageUrl(), attempt = ++this.attempt;
    return this.scope.capture(display.projectId, () => this.attempt === attempt && this.display() === display && this.imageUrl() === imageUrl);
  }

  private clear(): void {
    this.attempt++;
    this.reference.set(null);
    this.page.set(null);
    this.trackIndex.set(0);
    this.closeMatchesEnabled.set(false);
    this.cropLineId.set(null);
    this.busy.set(false);
    this.message.set('');
  }
}
