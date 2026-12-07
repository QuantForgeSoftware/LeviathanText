import { describeGreekPalettePreset, greekPaletteEntry, parseGreekPalettePreset } from './greek-palette-preset';

describe('Greek preset format', () => {
  it('round-trips mixed composed and decomposed Greek in exact code point and configured order', () => {
    const entries = [{ key: 'nomen', text: 'Ι̅Η̅Ϲ̅' }, { key: 'alpha', text: 'α\u0313\u0301\u0345 ἄ' }, { key: 'separator', text: ' · ' }];
    const encoded = describeGreekPalettePreset(entries);
    expect(JSON.parse(encoded)).toEqual({ format: 'leviathantext-greek-palette', version: 1, entries });
    expect(parseGreekPalettePreset(encoded)).toEqual(entries);
  });

  it('refuses field and envelope changes, duplicates, and oversized input', () => {
    const entry = { key: 'alpha', text: 'α' };
    for (const invalid of [[], [entry, entry], Array.from({ length: 25 }, (_, i) => ({ key: `key-${i}`, text: 'ω' })),
      [null], [{ ...entry, external: 'https://example.test/irrelevant' }]]) {
      expect(parseGreekPalettePreset(JSON.stringify({ format: 'leviathantext-greek-palette', version: 1, entries: invalid }))).toBeNull();
    }
    expect(parseGreekPalettePreset(describeGreekPalettePreset([entry]).replace('"version": 1', '"version": 2'))).toBeNull();
    expect(parseGreekPalettePreset('{')).toBeNull();
    expect(parseGreekPalettePreset(' '.repeat(16384) + describeGreekPalettePreset([entry]))).toBeNull();
  });

  it('excludes control and orphan marks without rewriting supported input', () => {
    const exact = 'α\u0314\u0300 ω\u0345';
    expect(greekPaletteEntry('a-1', exact)).toEqual({ key: 'a-1', text: exact });
    for (const invalid of ['\u0301α', 'α \u0301β', 'α\nβ', 'α\u202eβ', 'αaβ', 'α\ud800', ' ', 'α'.repeat(25)]) {
      expect(greekPaletteEntry('alpha', invalid)).toBeNull();
    }
    for (const key of ['-invalid', 'UPPER', 'abc\n', 'a'.repeat(17)]) expect(greekPaletteEntry(key, 'α')).toBeNull();
  });
});
