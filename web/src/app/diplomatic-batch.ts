import type { CaptureDisplayDescriptor, DiplomaticBatchReceipt, DiplomaticBatchRow, ProjectPayload } from './api-client';

type Surface = ProjectPayload['objects'][number]['surfaces'][number];

export interface DiplomaticBatchPreview {
  version: number;
  rows: (DiplomaticBatchRow & { position: number; before: string | null })[];
}

export function orderedSurfaceLines(surface: Surface) {
  const regions = new Map((surface.regions ?? []).map(region => [region.id, region]));
  // This is the same stable sort used to export diplomatic text.
  const unranked = 2_147_483_647;
  return surface.lines.map(line => ({ line, region: line.regionId === null ? undefined : regions.get(line.regionId) }))
    .sort((a, b) => (a.region?.readingOrderIndex ?? unranked) - (b.region?.readingOrderIndex ?? unranked));
}

function snapshot(project: ProjectPayload, frame: CaptureDisplayDescriptor) {
  const surface = project.objects.flatMap(owner => owner.surfaces).find(page => page.id === frame.surfaceId);
  const capture = surface?.captures[0];
  const checksum = capture?.frame?.imageChecksum;
  if (!surface || project.id !== frame.projectId || capture?.id !== frame.captureId ||
      capture.frame?.imageRef !== frame.sourceFrameRef || checksum?.algorithm !== 'sha256' ||
      checksum.digest.toLowerCase() !== frame.observedSourceChecksum.digest.toLowerCase() || project.version === undefined)
    throw new Error('The current primary image needs confirmation before saving readings.');
  return { surface, version: project.version };
}

function diplomaticReading(surface: Surface, line: Surface['lines'][number]) {
  const id = line.diplomaticRevisionId;
  if (!id) return null;
  const candidates = surface.revisions?.filter(revision => revision.id === id) ?? [];
  const current = candidates[0];
  if (candidates.length !== 1 || current.scopeId !== line.id || current.layer.toLowerCase() !== 'l1diplomatic' ||
      typeof current.text !== 'string')
    throw new Error('The existing diplomatic revision needs confirmation.');
  return current as typeof current & { id: string; text: string };
}

export function previewDiplomaticBatch(project: ProjectPayload, frame: CaptureDisplayDescriptor,
                                       mountedOrder: readonly string[], start: number, readings: readonly string[]): DiplomaticBatchPreview {
  const { surface, version } = snapshot(project, frame);
  const ordered = orderedSurfaceLines(surface);
  if (ordered.length !== mountedOrder.length || ordered.some(({ line }, index) => line.id !== mountedOrder[index]))
    throw new Error('The line order changed. Reopen the page before previewing the readings.');
  const chosen = ordered.slice(start, start + readings.length);
  if (chosen.length !== readings.length || chosen.some(({ line }) => line.frameRef !== frame.sourceFrameRef))
    throw new Error('Choose consecutive lines on the current primary image.');
  return {
    version,
    rows: chosen.map(({ line }, index) => {
      const current = diplomaticReading(surface, line);
      return { lineId: line.id, position: start + index + 1, before: current?.text ?? null,
        parentRevisionId: current?.id ?? null, text: readings[index] };
    }),
  };
}

export function changedDiplomaticRows(preview: DiplomaticBatchPreview) {
  return preview.rows.filter(row => row.before !== row.text);
}

export function confirmDiplomaticBatch(project: ProjectPayload, frame: CaptureDisplayDescriptor,
                                       preview: DiplomaticBatchPreview, receipt: DiplomaticBatchReceipt | null): number {
  const { surface, version } = snapshot(project, frame);
  const expected = changedDiplomaticRows(preview);
  const revisions = new Map(receipt?.rows.map(row => [row.lineId, row.revisionId]));
  if (receipt
      ? receipt.version !== preview.version + 1 || version < receipt.version || revisions.size !== expected.length
        || receipt.rows.length !== expected.length
      : version !== preview.version + 1)
    throw new Error('The save outcome requires confirmation from the current page.');
  for (const row of expected) {
    const line = surface.lines.find(candidate => candidate.id === row.lineId);
    const current = line ? diplomaticReading(surface, line) : null;
    if (line?.frameRef !== frame.sourceFrameRef || current?.text !== row.text || current.author.isModel ||
        (current.parentRevisionId ?? null) !== row.parentRevisionId || receipt && revisions.get(row.lineId) !== current.id)
      throw new Error('The save outcome requires confirmation from the current page.');
  }
  return expected.length;
}
