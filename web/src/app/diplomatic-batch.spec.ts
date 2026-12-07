import type { CaptureDisplayDescriptor, ProjectPayload } from './api-client';
import { confirmDiplomaticBatch, previewDiplomaticBatch } from './diplomatic-batch';

const checksum = { algorithm: 'sha256', digest: 'a'.repeat(64) } as const;
const display: CaptureDisplayDescriptor = {
  schemaVersion: 1, projectId: 'col-page', surfaceId: 'surf-page', captureId: 'cap-page', sourceFrameRef: 'cap-page',
  recordedSourceChecksum: checksum, recordedChecksumStatus: 'verified', observedSourceChecksum: checksum,
  sourceWidth: 600, sourceHeight: 700, displayWidth: 600, displayHeight: 700,
  scaleX: 1, scaleY: 1, orientation: 'raw', mediaType: 'image/png', derivativeId: 'display-page', displayChecksum: checksum,
};

const readings = ['  Ἀρχή, ', ''];
const order = ['ln-a', 'ln-b'];
function fixture(): ProjectPayload {
  return {
    id: display.projectId, name: 'Manuscript fixture', version: 5, objects: [{ id: 'obj-page', surfaces: [{
      id: display.surfaceId, kind: 'codex-page', captures: [{ id: display.captureId,
        frame: { imageRef: display.sourceFrameRef, imageChecksum: checksum } }],
      regions: [{ id: 'reg-a', readingOrderIndex: 0 }, { id: 'reg-b', readingOrderIndex: 1 }],
      lines: [
        { id: 'ln-b', regionId: 'reg-b', frameRef: display.captureId, baseline: [], polygon: [], diplomaticRevisionId: 'rev-prior' },
        { id: 'ln-a', regionId: 'reg-a', frameRef: display.captureId, baseline: [], polygon: [] },
      ],
      revisions: [{ id: 'rev-prior', scopeId: 'ln-b', layer: 'l1Diplomatic', text: 'λόγος·', author: { isModel: false } }],
    }] }],
  };
}

describe('Diplomatic batch exact reading confirmation', () => {
  it('uses manuscript order and requires exact text and parents after a lost response', () => {
    const project = fixture();
    const preview = previewDiplomaticBatch(project, display, order, 0, readings);
    expect(preview.rows.map(row => [row.lineId, row.before, row.text])).toEqual([
      ['ln-a', null, readings[0]], ['ln-b', 'λόγος·', ''],
    ]);

    project.version = 6;
    const surface = project.objects[0].surfaces[0];
    surface.lines[0].diplomaticRevisionId = 'rev-b';
    surface.lines[1].diplomaticRevisionId = 'rev-a';
    const [first, second] = [
      { id: 'rev-a', scopeId: 'ln-a', layer: 'l1Diplomatic', text: readings[0], author: { isModel: false } },
      { id: 'rev-b', scopeId: 'ln-b', layer: 'l1Diplomatic', parentRevisionId: 'rev-prior', text: '', author: { isModel: false } },
    ];
    surface.revisions!.push(first, second);
    const receipt = { version: 6, rows: [{ lineId: 'ln-a', revisionId: 'rev-a' }, { lineId: 'ln-b', revisionId: 'rev-b' }] };
    expect(confirmDiplomaticBatch(project, display, preview, receipt)).toBe(2);
    expect(confirmDiplomaticBatch(project, display, preview, null)).toBe(2);

    first.text = readings[0].normalize('NFC');
    expect(() => confirmDiplomaticBatch(project, display, preview, receipt)).toThrowError(/requires confirmation/);
    first.text = readings[0];
    second.parentRevisionId = 'rev-unrelated';
    expect(() => confirmDiplomaticBatch(project, display, preview, null)).toThrowError(/requires confirmation/);
  });

  it('requires the mounted order and the registered image frame', () => {
    const project = fixture();
    expect(() => previewDiplomaticBatch(project, display, [...order].reverse(), 0, readings)).toThrowError(/order changed/);
    project.objects[0].surfaces[0].lines[0].frameRef = 'cap-other';
    expect(() => previewDiplomaticBatch(project, display, order, 0, readings)).toThrowError(/primary image/);
  });
});
