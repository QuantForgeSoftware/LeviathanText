import { AfterViewInit, Component, computed, input, output, signal } from '@angular/core';
import { describeGreekPalettePreset, GreekPaletteEntry, greekPaletteEntry, MAX_GREEK_PALETTE_ENTRIES,
  MAX_GREEK_PRESET_BYTES, parseGreekPalettePreset } from './greek-palette-preset';
import { WorkspaceComponentScope } from './workspace-component-scope';

const letters = [...'αεηιουωρΑΕΗΙΟΥΩΡ'];

interface Mark {
  text: string;
  name: string;
}

const noMark: Mark = { text: '', name: '' };
const smooth: Mark = { text: '\u0313', name: 'smooth breathing' };
const rough: Mark = { text: '\u0314', name: 'rough breathing' };
const diaeresis: Mark = { text: '\u0308', name: 'diaeresis' };
const acute: Mark = { text: '\u0301', name: 'acute' };
const grave: Mark = { text: '\u0300', name: 'grave' };
const circumflex: Mark = { text: '\u0342', name: 'circumflex' };
const subscript: Mark = { text: '\u0345', name: 'iota subscript' };

@Component({
  selector: 'app-greek-character-palette',
  template: `
    <details data-workspace-protected data-workspace-role="annotator,reviewer,admin">
      <summary>Greek characters</summary>
      @if (customEntries().length > 0) {
        <div class="characters" role="group" aria-label="Custom Greek mappings">
          @for (entry of customEntries(); track entry.key) {
            <button type="button" [attr.aria-label]="'Insert custom mapping ' + entry.key"
                    (click)="insert(entry.text)">{{ entry.text }} <kbd>{{ entry.key }}</kbd></button>
          }
        </div>
        <label>Custom mapping key
          <input #keyEntry type="text" maxlength="16" autocomplete="off" spellcheck="false" (keydown)="insertKey(keyEntry, $event)" />
        </label>
        <button type="button" class="action" (click)="insertKey(keyEntry)">Insert mapping</button>
      }
      @if (feedback()) { <p role="status">{{ feedback() }}</p> }
      <details class="custom-settings">
        <summary>Manage custom Greek mappings</summary>
        <p>Custom mappings stay in this editor. Download a preset to use them again.</p>
        <div class="mapping-controls">
          <label>New or replacement key
            <input #mappingKey type="text" maxlength="16" autocomplete="off" spellcheck="false" />
          </label>
          <label>Greek text to insert
            <input #mappingText type="text" maxlength="48" autocomplete="off" spellcheck="false" />
          </label>
          <button class="action" type="button" [disabled]="readingFile()" (click)="setMapping(mappingKey, mappingText)">Set mapping</button>
        </div>
        @if (customEntries().length > 0) {
          <ul>
            @for (entry of customEntries(); track entry.key) {
              <li><kbd>{{ entry.key }}</kbd> {{ entry.text }}
                <button type="button" class="action" [disabled]="readingFile()" [attr.aria-label]="'Remove ' + entry.key + ' mapping'"
                        (click)="removeMapping(entry.key)">Remove</button>
              </li>
            }
          </ul>
          <button type="button" class="action" [disabled]="readingFile()" (click)="downloadPreset()">Download Greek preset</button>
        }
        <label>Load Greek preset (replaces custom mappings)
          <input type="file" accept=".json,application/json" [disabled]="readingFile()" (change)="loadPreset($event)" />
        </label>
      </details>
      <label>Base letter
        <select [value]="letter()" (change)="chooseLetter($event)">
          @for (item of letters; track item) { <option [value]="item">{{ item }}</option> }
        </select>
      </label>
      <div class="characters" role="group" aria-label="Polytonic letters">
        @for (item of variations(); track item.text) {
          <button type="button" [attr.aria-label]="item.name" [title]="item.name"
                  (click)="insert(item.text)">{{ item.text }}</button>
        }
      </div>
      <div class="characters" role="group" aria-label="Greek letters and punctuation">
        @for (item of symbols; track item.text) {
          <button type="button" [attr.aria-label]="item.name" [title]="item.name"
                  (click)="insert(item.text)">{{ item.text }}</button>
        }
      </div>
    </details>
  `,
  styles: [`
    details { margin-block: .45rem; }
    summary { width: fit-content; cursor: pointer; }
    label { display: inline-block; margin-block: .5rem .15rem; }
    .characters { display: flex; flex-wrap: wrap; gap: .3rem; margin-block: .35rem; }
    button { min-width: 2.1rem; min-height: 2.1rem; font-size: 1.15rem; }
    button.action, kbd { font-size: .85rem; }
    .mapping-controls { display: flex; align-items: end; gap: .5rem; flex-wrap: wrap; }
    .mapping-controls label { display: grid; }
    .custom-settings ul { padding-inline-start: 1.25rem; }
  `],
})
export class GreekCharacterPalette implements AfterViewInit {
  readonly characterChosen = output<string>();
  readonly customEntries = input<readonly GreekPaletteEntry[]>([]);
  readonly customEntriesChange = output<readonly GreekPaletteEntry[]>();
  protected readonly feedback = signal('');
  protected readonly readingFile = signal(false);
  private readonly scope = new WorkspaceComponentScope(state => {
    this.readingFile.set(false);
    if (state.status !== 'active') this.feedback.set('');
  });
  ngAfterViewInit(): void { this.scope.present(this.scope.mayEdit()); }
  protected readonly letters = letters;
  protected readonly letter = signal('α');
  protected readonly symbols: readonly Mark[] = [
    { text: 'ϲ', name: 'Small lunate sigma' },
    { text: 'Ϲ', name: 'Capital lunate sigma' },
    { text: 'ϝ', name: 'Small digamma' },
    { text: 'ϛ', name: 'Small stigma' },
    { text: 'ϟ', name: 'Small koppa' },
    { text: 'ϡ', name: 'Small sampi' },
    { text: '\u0387', name: 'Greek ano teleia' },
    { text: '\u037e', name: 'Greek question mark' },
  ];

  protected readonly variations = computed(() => {
    const base = this.letter();
    const lower = base.toLowerCase();
    const forms = [noMark];
    if (base !== 'Υ' && base !== 'Ρ') forms.push(smooth);
    forms.push(rough);
    if (lower === 'ι' || lower === 'υ') forms.push(diaeresis);
    const accents = lower === 'ρ' ? [noMark] : [noMark, acute, grave];
    if ('αηιυω'.includes(lower)) accents.push(circumflex);
    const endings = 'αηω'.includes(lower) ? [noMark, subscript] : [noMark];
    return forms.flatMap(form => accents.flatMap(accent => endings.map(ending => {
      const marks = [form, accent, ending];
      const names = marks.filter(mark => mark.name).map(mark => mark.name);
      return {
        text: base + marks.map(mark => mark.text).join(''),
        name: names.length === 0 ? base : `${base} with ${names.join(', ')}`,
      };
    })));
  });

  protected chooseLetter(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    if (letters.includes(value)) this.letter.set(value);
  }

  protected insert(text: string): void {
    if (!this.scope.mayEdit()) return;
    this.feedback.set('');
    this.characterChosen.emit(text);
  }

  protected insertKey(field: HTMLInputElement, event?: KeyboardEvent): void {
    if (event && (event.key !== 'Enter' || event.isComposing || event.keyCode === 229 || event.repeat
      || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey)) return;
    if (!this.scope.mayEdit()) return;
    event?.preventDefault();
    const entry = this.customEntries().find(item => item.key === field.value.trim().toLowerCase());
    if (!entry) { this.feedback.set('Enter a key from the custom Greek mappings.'); return; }
    field.value = '';
    this.insert(entry.text);
  }

  protected setMapping(key: HTMLInputElement, text: HTMLInputElement): void {
    if (!this.scope.mayEdit() || this.readingFile()) return;
    const entry = greekPaletteEntry(key.value.trim().toLowerCase(), text.value);
    if (!entry) {
      this.feedback.set('Use a key of 1–16 Latin letters, digits or hyphens and up to 24 Greek characters, marks or punctuation.');
      return;
    }
    const current = this.customEntries();
    const replaces = current.some(item => item.key === entry.key);
    if (!replaces && current.length >= MAX_GREEK_PALETTE_ENTRIES) {
      this.feedback.set(`Replace or remove a mapping before adding to the ${MAX_GREEK_PALETTE_ENTRIES}-mapping preset.`);
      return;
    }
    this.customEntriesChange.emit(replaces ? current.map(item => item.key === entry.key ? entry : item) : [...current, entry]);
    this.feedback.set(`Set custom mapping ${entry.key}.`);
    key.value = ''; text.value = '';
  }

  protected removeMapping(key: string): void {
    if (!this.scope.mayEdit() || this.readingFile()) return;
    this.customEntriesChange.emit(this.customEntries().filter(item => item.key !== key));
    this.feedback.set(`Removed custom mapping ${key}.`);
  }

  protected async loadPreset(event: Event): Promise<void> {
    const field = event.target as HTMLInputElement;
    const file = field.files?.item(0);
    field.value = '';
    if (!file || this.readingFile() || !this.scope.mayEdit()) return;
    const intent = this.scope.capture();
    if (!intent?.current()) return;
    if (file.size === 0 || file.size > MAX_GREEK_PRESET_BYTES) {
      this.feedback.set('Choose a nonempty Greek preset JSON file up to 16 KiB.');
      return;
    }
    this.readingFile.set(true);
    let entries: readonly GreekPaletteEntry[] | null = null;
    try {
      const bytes = await file.arrayBuffer();
      entries = parseGreekPalettePreset(new TextDecoder('utf-8', { fatal: true }).decode(bytes));
    } catch { /* Malformed or unavailable local file. */ }
    if (!intent.current()) return;
    this.readingFile.set(false);
    if (!entries) { this.feedback.set('Could not load this Greek preset. Check for version 1 and distinct valid keys.'); return; }
    this.customEntriesChange.emit(entries);
    this.feedback.set(`Loaded ${entries.length} custom ${entries.length === 1 ? 'mapping' : 'mappings'}.`);
  }

  protected downloadPreset(): void {
    const entries = this.customEntries();
    if (entries.length === 0 || !this.scope.mayEdit() || this.readingFile()) return;
    const url = URL.createObjectURL(new Blob([describeGreekPalettePreset(entries)], { type: 'application/json;charset=utf-8' }));
    try {
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = 'leviathantext-greek-preset.json';
      anchor.click();
    } finally { setTimeout(() => URL.revokeObjectURL(url), 0); }
  }
}
