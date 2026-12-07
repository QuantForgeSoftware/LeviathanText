import { TestBed } from '@angular/core/testing';
import { ApiClient } from './api-client';
import { GreekCharacterPalette } from './greek-character-palette';
import { describeGreekPalettePreset, GreekPaletteEntry } from './greek-palette-preset';
import { WorkspaceAccess, WorkspaceAccessState } from './workspace-access-types';
import { provideWorkspaceTestAccess, TEST_WORKSPACE_OWNER, TEST_WORKSPACE_PROJECT_ID } from './workspace-testing.fixture.spec';

describe('Greek character palette custom mappings', () => {
  const exact = 'α\u0313\u0301\u0345';

  function setup(role = 'Annotator') {
    let state: WorkspaceAccessState = { status: 'active', generation: 0, reason: 'generated',
      principal: { ...TEST_WORKSPACE_OWNER, mode: 'account', role } };
    const listeners = new Set<(state: WorkspaceAccessState) => void>();
    const access: WorkspaceAccess = {
      isActive: () => state.status === 'active', state: () => state, owner: () => TEST_WORKSPACE_OWNER,
      projectId: () => TEST_WORKSPACE_PROJECT_ID, retry: () => {},
      subscribe: listener => { listeners.add(listener); listener(state); return () => listeners.delete(listener); },
      capture: () => {
        const active = state;
        return state.status === 'active' ? { credential: 'generated-marker', projectId: TEST_WORKSPACE_PROJECT_ID,
          generation: state.generation, current: () => active === state } : null;
      },
    };
    TestBed.configureTestingModule({ imports: [GreekCharacterPalette],
      providers: [provideWorkspaceTestAccess({ access }), { provide: ApiClient, useValue: {} }] });
    const fixture = TestBed.createComponent(GreekCharacterPalette);
    const emitted: string[] = [];
    let mappings: readonly GreekPaletteEntry[] = [];
    fixture.componentInstance.characterChosen.subscribe(text => emitted.push(text));
    fixture.componentInstance.customEntriesChange.subscribe(entries => { mappings = entries; fixture.componentRef.setInput('customEntries', entries); });
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    return { fixture, emitted, host, mappings: () => mappings, revoke() {
      state = { ...state, status: 'denied', principal: null, generation: state.generation + 1 };
      listeners.forEach(listener => listener(state));
    } };
  }

  function button(host: HTMLElement, text: string): HTMLButtonElement {
    return [...host.querySelectorAll('button')].find(item => item.textContent?.trim() === text)!;
  }

  function field(host: HTMLElement, name: string): HTMLInputElement {
    return [...host.querySelectorAll('label')].find(item => item.textContent?.trim() === name)!.querySelector('input')!;
  }

  function set(host: HTMLElement, key: string, text: string): void {
    field(host, 'New or replacement key').value = key;
    field(host, 'Greek text to insert').value = text;
    button(host, 'Set mapping').click();
  }

  function choose(host: HTMLElement, file: File): void {
    const picker = host.querySelector<HTMLInputElement>('input[type="file"]')!;
    const selected = new DataTransfer();
    selected.items.add(file);
    picker.files = selected.files;
    picker.dispatchEvent(new Event('change'));
  }

  it('sets, replaces and removes mappings without inserting when configuration changes', () => {
    const { fixture, host, mappings, emitted } = setup();
    set(host, 'alpha', exact);
    set(host, 'mark', '·');
    set(host, 'alpha', 'ἄ');
    fixture.detectChanges();
    expect(mappings()).toEqual([{ key: 'alpha', text: 'ἄ' }, { key: 'mark', text: '·' }]);
    host.querySelector<HTMLButtonElement>('[aria-label="Remove alpha mapping"]')!.click();
    fixture.detectChanges();
    expect(mappings()).toEqual([{ key: 'mark', text: '·' }]);
    expect(emitted).toEqual([]);
  });

  it('keeps modified and IME key events free, and inserts only on a local ordinary Enter', () => {
    const { fixture, host, emitted } = setup();
    set(host, 'alpha', exact);
    fixture.detectChanges();
    const key = field(host, 'Custom mapping key');
    key.value = 'ALPHA';
    for (const params of [{ ctrlKey: true }, { metaKey: true }, { altKey: true }, { shiftKey: true }, { repeat: true }, { isComposing: true }]) {
      const press = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true, ...params });
      key.dispatchEvent(press);
      expect(press.defaultPrevented).toBeFalse();
    }
    expect(emitted).toEqual([]);
    const enter = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true });
    key.dispatchEvent(enter);
    expect(enter.defaultPrevented).toBeTrue();
    expect(emitted).toEqual([exact]);
    expect(key.value).toBe('');
  });

  it('downloads JSON, imports it without text insertion, and retains the old preset on validation failure', async () => {
    const { fixture, host, mappings, emitted } = setup();
    set(host, 'alpha', exact);
    fixture.detectChanges();
    let data: Blob | undefined;
    spyOn(URL, 'createObjectURL').and.callFake(blob => { data = blob as Blob; return 'blob:generated-preset'; });
    spyOn(HTMLAnchorElement.prototype, 'click');
    button(host, 'Download Greek preset').click();
    const text = await data!.text();
    expect(text).toBe(describeGreekPalettePreset([{ key: 'alpha', text: exact }]));
    host.querySelector<HTMLButtonElement>('[aria-label="Remove alpha mapping"]')!.click();
    const saved = new File([text], 'saved-preset.json');
    spyOn(saved, 'arrayBuffer').and.resolveTo(new TextEncoder().encode(text).buffer);
    choose(host, saved);
    await saved.arrayBuffer();
    await fixture.whenStable(); fixture.detectChanges();
    expect(mappings()).toEqual([{ key: 'alpha', text: exact }]);
    const invalid = new File([new Uint8Array([0xff])], 'bad-utf8.json');
    spyOn(invalid, 'arrayBuffer').and.resolveTo(new Uint8Array([0xff]).buffer);
    choose(host, invalid);
    await invalid.arrayBuffer();
    await fixture.whenStable(); fixture.detectChanges();
    expect(host.textContent).toContain('Could not load this Greek preset');
    expect(mappings()).toEqual([{ key: 'alpha', text: exact }]);
    expect(emitted).toEqual([]);
  });

  it('throws away a pending file load after write access is revoked', async () => {
    const { fixture, host, mappings, revoke, emitted } = setup();
    const data = new TextEncoder().encode(describeGreekPalettePreset([{ key: 'alpha', text: exact }]));
    let deliver: ((bytes: ArrayBuffer) => void) | undefined;
    spyOn(File.prototype, 'arrayBuffer').and.returnValue(new Promise(resolve => deliver = resolve));
    choose(host, new File([data], 'pending.json'));
    revoke();
    deliver!(data.buffer);
    await fixture.whenStable(); fixture.detectChanges();
    expect(mappings()).toEqual([]);
    expect(emitted).toEqual([]);
    expect(host.querySelector('details')?.hidden).toBeTrue();
  });

  it('keeps the palette concealed and prevents action for a reader', () => {
    const { host, mappings, emitted } = setup('Reader');
    expect(host.querySelector('details')?.hidden).toBeTrue();
    set(host, 'alpha', exact);
    host.querySelector<HTMLButtonElement>('[aria-label="α"]')!.click();
    expect(mappings()).toEqual([]);
    expect(emitted).toEqual([]);
  });
});
