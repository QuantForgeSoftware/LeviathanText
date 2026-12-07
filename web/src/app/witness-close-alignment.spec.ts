import { alignWitness } from './witness-alignment';
import { suggestWitnessPairs } from './witness-close-alignment';

describe('optional close witness matches', () => {
  const suggest = (reference: string[], saved: string[]) => suggestWitnessPairs(reference, saved, alignWitness(reference, saved));

  it('adds only a reciprocal close pair while leaving exact matches in the exact preview', () => {
    const reference = ['αὐτὸς ἐστιν ὁ σωτήρ', 'κελευσον με ελθειν προς σα', 'Ω'];
    const saved = ['αὐτὸς ἐστιν ὁ σωτήρ', 'κελευσον με ἐλθειν προς σε', 'Ω'];
    const exact = alignWitness(reference, saved);
    expect(exact.reference.map(row => row.pair)).toEqual([0, null, 2]);
    const proposal = suggestWitnessPairs(reference, saved, exact);
    expect(proposal.reference.map(row => row.pair)).toEqual([null, 1, null]);
    expect(proposal.saved.map(row => row.pair)).toEqual([null, 1, null]);
    expect(proposal.paired).toBe(1);
    expect(reference[1]).toBe('κελευσον με ελθειν προς σα');
    expect(saved[1]).toBe('κελευσον με ἐλθειν προς σε');
  });

  it('withholds duplicates, exact alternatives, and distinct rivals inside the margin', () => {
    const reference = ['abcdefghijklmnopqrst', 'abcdefghijklmnopqrst'];
    const close = 'abcdefghijklmnopqrxt';
    let result = suggest(reference, [close]);
    expect(result.reference).toEqual([{ pair: null, possible: true }, { pair: null, possible: true }]);
    expect(result.saved).toEqual([{ pair: null, possible: true }]);
    result = suggest(reference, [reference[0], close]);
    expect(result.paired).toBe(0);
    result = suggest([reference[0]], [close, 'abcdefghijklmnopqrxy']);
    expect(result.reference).toEqual([{ pair: null, possible: true }]);
    expect(result.saved.filter(row => row.possible).length).toBe(2);
  });

  it('withholds both crossing proposals and prevents close pairs from crossing an exact anchor', () => {
    const a = 'abcdefghijklmnopqrst', closeA = 'abcdefghijklmnopqrxt';
    const b = 'αβγδεζηθικλμνξοπρστυ', closeB = 'αβγδεζηθικλμνξοπρσφψ';
    const crossing = suggest([a, b], [closeB, closeA]);
    expect(crossing.paired).toBe(0);
    expect(crossing.reference.every(row => row.possible)).toBeTrue();
    const anchored = suggest([a, 'exact anchor', b], [closeB, 'exact anchor', closeA]);
    expect(anchored.paired).toBe(0);
    expect(anchored.reference.every(row => !row.possible)).toBeTrue();
  });

  it('drops the approximate pass completely when its work budget is exceeded', () => {
    const reference = ['abcdefghijklmnopqrst', 'exact anchor', ...Array.from({ length: 60 }, (_, i) => 'α'.repeat(220) + i)];
    const saved = ['abcdefghijklmnopqrxt', 'exact anchor', ...Array.from({ length: 60 }, (_, i) => 'α'.repeat(220) + (i + 71))];
    const exact = alignWitness(reference, saved);
    const result = suggestWitnessPairs(reference, saved, exact);
    expect(exact.paired).toBe(1);
    expect(result.limited).toBeTrue();
    expect(result.paired).toBe(0);
    expect(result.reference.every(row => !row.possible && row.pair === null)).toBeTrue();
  });
});
