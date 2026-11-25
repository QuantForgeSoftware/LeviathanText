/** Mounted-only raw form state. Never a journal, receipt, or reanchoring authority. */
export interface MountedAnnotationForm {
  kind: string; start: string; end: string; description: string; alternative: string; expansion: string;
  handLabel: string; sequenceId: string; sequenceIndex: string; orderBasis: string; gapExtent: string; estimatedCount: string;
}
export interface MountedOrientationForm { direction: string | null; script: string; }
export const emptyAnnotationForm: Readonly<MountedAnnotationForm> = Object.freeze({
  kind: 'Unclear', start: '0', end: '0', description: '', alternative: '', expansion: '', handLabel: '',
  sequenceId: '', sequenceIndex: '', orderBasis: 'Unknown', gapExtent: 'Unknown', estimatedCount: '1',
});
export function sameAnnotationForm(a: MountedAnnotationForm, b: MountedAnnotationForm): boolean {
  return a.kind === b.kind && a.start === b.start && a.end === b.end && a.description === b.description
    && a.alternative === b.alternative && a.expansion === b.expansion && a.handLabel === b.handLabel
    && a.sequenceId === b.sequenceId && a.sequenceIndex === b.sequenceIndex && a.orderBasis === b.orderBasis
    && a.gapExtent === b.gapExtent && a.estimatedCount === b.estimatedCount;
}
export function sameOrientationForm(a: MountedOrientationForm, b: MountedOrientationForm): boolean {
  return a.direction === b.direction && a.script === b.script;
}
/** Keep the original token separately; never coerce, truncate or clamp invalid input. */
export function formInteger(token: string, minimum = 0): number | null {
  if (token.length === 0) return null;
  for (let index = 0; index < token.length; index++) {
    const code = token.charCodeAt(index);
    if (code < 48 || code > 57) return null;
  }
  const value = Number(token);
  return Number.isSafeInteger(value) && value >= minimum && value <= 2147483647 ? value : null;
}

/** Read only the complete optional inventory, never a filtered subset or a
 * guessed empty history. Other payload fields retain their existing policy. */
export function readableRevisionInventory(value: unknown): readonly import('./api-client').RevisionPayload[] | null {
  if (!Array.isArray(value)) return null;
  for (let index = 0; index < value.length; index++) {
    if (!Object.hasOwn(value, index)) return null;
    const revision = value[index];
    if (revision === null || typeof revision !== 'object' || typeof revision.id !== 'string'
      || revision.id.length === 0 || typeof revision.text !== 'string'
      || !['L0RawRecognition', 'l0RawRecognition', 'L1Diplomatic', 'l1Diplomatic', 'L2Editorial', 'l2Editorial'].includes(revision.layer)) return null;
  }
  return value;
}
