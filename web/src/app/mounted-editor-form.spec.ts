import { emptyAnnotationForm, formInteger, MountedAnnotationForm, sameAnnotationForm, sameOrientationForm, readableRevisionInventory } from './mounted-editor-form';

describe('Mounted raw editor form value contract', () => {
  it('compares every fixed annotation field exactly without normalization', () => {
    const baseline = { ...emptyAnnotationForm };
    for (const field of Object.keys(baseline) as (keyof MountedAnnotationForm)[]) {
      expect(sameAnnotationForm(baseline, { ...baseline, [field]: 'ἄ😀\n"\\changed' })).withContext(field).toBeFalse();
    }
    expect(sameAnnotationForm(baseline, { ...baseline })).toBeTrue();
    expect(sameAnnotationForm({ ...baseline, description: 'ἄ' }, { ...baseline, description: 'ἄ' })).toBeFalse();
  });
  it('compares both orientation values including surrounding raw whitespace', () => {
    expect(sameOrientationForm({ direction: 'ltr', script: 'Grek' }, { direction: 'rtl', script: 'Grek' })).toBeFalse();
    expect(sameOrientationForm({ direction: 'ltr', script: 'Grek' }, { direction: 'ltr', script: ' Grek ' })).toBeFalse();
    expect(sameOrientationForm({ direction: null, script: '' }, { direction: null, script: '' })).toBeTrue();
  });
  it('accepts complete nonnegative contract integers and retains lexical differences outside parsing', () => {
    expect(formInteger('0')).toBe(0); expect(formInteger('02')).toBe(2); expect(formInteger('2147483647')).toBe(2147483647);
    for (const token of ['', '-1', '+1', '1.5', '1e2', ' 1 ', '１２', 'NaN', '2147483648', '9007199254740992']) expect(formInteger(token)).withContext(token).toBeNull();
    expect(formInteger('0', 1)).toBeNull(); expect(formInteger('1', 1)).toBe(1);
  });
  it('requires digits through the real end of a numeric token, including terminal Unicode line separators', () => {
    for (const token of ['1\n', '1\r', '1\u2028', '1\u2029']) expect(formInteger(token)).withContext(JSON.stringify(token)).toBeNull();
  });
  it('refuses sparse optional revision arrays rather than treating holes as a complete empty inventory', () => {
    const sparse = new Array(1); expect(readableRevisionInventory(sparse)).toBeNull(); expect(Object.hasOwn(sparse, 0)).toBeFalse(); expect(sparse.length).toBe(1);
  });

});
