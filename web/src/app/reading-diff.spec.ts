import { compareReadings } from './reading-diff';

describe('compareReadings', () => {
  it('uses original grapheme clusters and preserves disjoint changes', () => {
    const comparison = compareReadings('Ἀγω· νῦν!', 'Ἀγώ· νῦν;');
    expect(comparison.distance).toBe(2);
    expect(comparison.first.map(part => part.text).join('')).toBe('Ἀγω· νῦν!');
    expect(comparison.second.map(part => part.text).join('')).toBe('Ἀγώ· νῦν;');
    expect(comparison.first.filter(part => part.changed).map(part => part.text)).toEqual(['ω', '!']);
    expect(comparison.second.filter(part => part.changed).map(part => part.text)).toEqual(['ώ', ';']);
  });

  it('keeps a mark change attached to its base and aligns empty readings', () => {
    const different = compareReadings('βι\u0308\u0301ζ', 'βιζ');
    expect(different.distance).toBe(1);
    expect(different.first.filter(part => part.changed)).toEqual([{ text: 'ι\u0308\u0301', changed: true }]);
    expect(compareReadings('', 'αβ')).toEqual({
      first: [], second: [{ text: 'αβ', changed: true }], distance: 2,
    });
  });

  it('bounds long inputs and keeps the exact unusual characters at the two ends', () => {
    const shared = 'ϲ'.repeat(570);
    const comparison = compareReadings(shared + 'ω\u0345!', shared + 'Ω?');
    expect(comparison.distance).toBeNull();
    expect(comparison.first).toEqual([{ text: shared, changed: false }, { text: 'ω\u0345!', changed: true }]);
    expect(comparison.second).toEqual([{ text: shared, changed: false }, { text: 'Ω?', changed: true }]);
  });
});
