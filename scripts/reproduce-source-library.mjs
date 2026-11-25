// Reproduce Source Library OCR-Eval with its separately acquired, pinned scorer.
// No provider calls, model loading, training, or reference recovery.
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { gunzipSync } from 'node:zlib';
import { resolve, join } from 'node:path';
import { pathToFileURL } from 'node:url';

export const SCORER_SHA256 = 'c3d99cf6a17b76d726655fbdd4feba9c01b3be7298c1d74b1c084df489a8d2d7';
export const sha256 = bytes => createHash('sha256').update(bytes).digest('hex');
export function validateReferences(refs) {
  const seen = new Set();
  for (const r of refs) {
    if (!r.slug || seen.has(r.slug)) throw new Error('Missing/duplicate reference slug');
    seen.add(r.slug);
    if (r.text_included) {
      if (typeof r.reference_text !== 'string' || sha256(Buffer.from(r.reference_text)) !== r.reference_sha256)
        throw new Error(`Reference hash mismatch: ${r.slug}`);
    } else if (r.reference_text != null) throw new Error(`Unexpected withheld text: ${r.slug}`);
  }
}
export function deduplicate(runs) {
  const seen = new Map(), kept = [], duplicates = [];
  runs.forEach((r, index) => {
    const key = JSON.stringify([r.run_id, r.slug, r.model, r.run_index]);
    if ([r.run_id, r.slug, r.model].some(x => typeof x !== 'string') || !Number.isInteger(r.run_index))
      throw new Error(`Invalid row key at ${index}`);
    if (seen.has(key)) {
      const first = seen.get(key);
      if (runs[first].raw_text !== r.raw_text) throw new Error(`Conflicting duplicate at ${index}`);
      duplicates.push({ index, first, key });
    } else { seen.set(key, index); kept.push({ ...r, inputIndex: index }); }
  });
  return { kept, duplicates };
}
export function validatePrivateReferences(refs, overlay) {
  const originals = new Map(refs.map(r => [r.slug, r]));
  const recovered = new Map();
  if (!overlay || !Array.isArray(overlay.references)) throw new Error('Invalid private reference overlay');
  for (const r of overlay.references) {
    const original = originals.get(r.slug);
    if (!original || original.text_included || recovered.has(r.slug)) throw new Error('Invalid private reference identity');
    if (typeof r.reference_text !== 'string' || r.reference_sha256 !== original.reference_sha256 ||
        sha256(Buffer.from(r.reference_text)) !== original.reference_sha256)
      throw new Error(`Private reference hash mismatch: ${r.slug}`);
    if (typeof r.source_url !== 'string' || !r.source_url.startsWith('https://') ||
        r.source_url !== original.source_url || !r.provenance || typeof r.provenance !== 'object' ||
        Array.isArray(r.provenance) || !Object.keys(r.provenance).length)
      throw new Error(`Missing private recovery provenance: ${r.slug}`);
    recovered.set(r.slug, r.reference_text);
  }
  return recovered;
}
export function readPrivateReferences(refs, path, expectedSha256) {
  const bytes = readFileSync(path);
  if (!expectedSha256 || sha256(bytes) !== expectedSha256) throw new Error('Private overlay SHA-256 mismatch');
  return validatePrivateReferences(refs, JSON.parse(bytes));
}
export function summarize(rows) {
  const aligned = rows.filter(r => r.status === 'rescored' && r.score.aligned);
  const scored = rows.filter(r => r.status === 'rescored');
  const cells = new Map();
  for (const r of aligned) {
    if (!cells.has(r.slug)) cells.set(r.slug, []);
    cells.get(r.slug).push(r);
  }
  const mean = a => a.length ? a.reduce((x,y) => x+y, 0) / a.length : null;
  return {
    rows: rows.length, pages: new Set(rows.map(r => r.slug)).size,
    rescored: scored.length, withheld: rows.filter(r => r.status === 'reference-withheld').length,
    aligned: aligned.length, alignmentRateAmongScorable: scored.length ? aligned.length / scored.length : null,
    alignedRunMeanAccuracy: mean(aligned.map(r => r.score.charAccuracy)),
    alignedPageMacroAccuracy: mean([...cells.values()].map(c => mean(c.map(r => r.score.charAccuracy)))),
    alignedPageMacroWindowedAccuracy: mean([...cells.values()].map(c => mean(c.map(r => r.score.charAccuracyWindowed)))),
    // Explicitly a coverage-adjusted utility, not an unconditional OCR accuracy.
    zeroForUnalignedMeanUtility: scored.length ? scored.reduce((s,r) => s + (r.score.aligned ? r.score.charAccuracy : 0),0) / scored.length : null
  };
}
export function summarizeSourceModelGroups(rows) {
  const cells = new Map();
  for (const r of rows) {
    const key = JSON.stringify([r.source, r.model]);
    if (!cells.has(key)) cells.set(key, []);
    cells.get(key).push(r);
  }
  return Object.fromEntries([...cells.keys()].sort().map(key => {
    const cell = cells.get(key), {source, model} = cell[0];
    return [key, {source, model,
      all:summarize(cell),
      greek:summarize(cell.filter(r => r.script === 'greek')),
      greekCanonical:summarize(cell.filter(r => r.script === 'greek' && !r.non_canonical)),
      greekNoncanonical:summarize(cell.filter(r => r.script === 'greek' && r.non_canonical))
    }];
  }));
}
export function readVerifiedInputs(original) {
  // Verify publisher checksums on uncompressed logical paths before reading JSON.
  const checksums = readFileSync(join(original, 'checksums.txt'), 'utf8').trim().split(/\r?\n/);
  const verified = new Map();
  for (const line of checksums) {
    const m = line.match(/^([a-f0-9]{64})\s+\*?(.+)$/);
    if (!m || m[2].includes('..') || m[2].startsWith('/')) throw new Error('Invalid checksum path');
    const name = m[2].replaceAll('/', '__');
    if (verified.has(name)) throw new Error('Duplicate checksum path');
    let bytes;
    try { bytes = name === 'v0.3__runs.jsonl' ? gunzipSync(readFileSync(join(original, name + '.gz'))) : readFileSync(join(original, name)); }
    catch (e) { if (e.code !== 'ENOENT') throw e; bytes = gunzipSync(readFileSync(join(original, name + '.gz'))); }
    if (sha256(bytes) !== m[1]) throw new Error(`Publisher checksum mismatch: ${name}`);
    verified.set(name, bytes);
  }
  for (const required of ['v0.3__pages.jsonl', 'v0.3__references.jsonl', 'v0.3__runs.jsonl'])
    if (!verified.has(required)) throw new Error(`Missing required checksum: ${required}`);
  return verified;
}
export async function reproduce(original, scorer, out, privateOverlayPath = null, privateOverlaySha256 = null) {
  const scorerBytes = readFileSync(scorer);
  if (sha256(scorerBytes) !== SCORER_SHA256) throw new Error('Unpinned scorer; refusing executable import');
  const verified = readVerifiedInputs(original);
  const jsonl = bytes => bytes.toString('utf8').trim().split(/\r?\n/).map(JSON.parse);
  const refs = jsonl(verified.get('v0.3__references.jsonl'));
  validateReferences(refs);
  let recovered = new Map();
  if (privateOverlayPath) {
    recovered = readPrivateReferences(refs, privateOverlayPath, privateOverlaySha256);
  } else if (privateOverlaySha256) throw new Error('Private overlay path required');
  const pages = jsonl(verified.get('v0.3__pages.jsonl'));
  const pageMap = new Map(pages.map(p => [p.slug, p]));
  const refMap = new Map(refs.map(r => [r.slug, r]));
  if (pageMap.size !== pages.length) throw new Error('Duplicate page slug');
  const raw = jsonl(verified.get('v0.3__runs.jsonl'));
  const { kept, duplicates } = deduplicate(raw);
  const { scoreAgainstReference } = await import(pathToFileURL(resolve(scorer)).href);
  mkdirSync(out, { recursive: true });
  const rows = [];
  for (const r of kept) {
    const ref = refMap.get(r.slug), page = pageMap.get(r.slug);
    if (!ref || !page || typeof r.raw_text !== 'string') throw new Error(`Invalid join/output: ${r.slug}`);
    const referenceText = ref.text_included ? ref.reference_text : recovered.get(r.slug);
    const available = typeof referenceText === 'string';
    const row = {
      inputIndex:r.inputIndex, run_id:r.run_id, slug:r.slug, model:r.model, source:r.source,
      run_index:r.run_index, finish_reason:r.finish_reason, script:ref.script,
      non_canonical:ref.non_canonical, source_class:page.page_class.source_class,
      status:available ? 'rescored' : 'reference-withheld',
      referenceAccess:ref.text_included ? 'published' : recovered.has(r.slug) ? 'private-recovered' : 'withheld',
      published:{ aligned:r.aligned, cer:r.cer, char_accuracy:r.char_accuracy },
      score:available ? scoreAgainstReference(referenceText, r.raw_text, ref.script === 'chinese' ? 'cjk' : ref.script) : null
    };
    rows.push(row);
    if (rows.length % 100 === 0) console.error(`Rescored/accounted ${rows.length}/${kept.length}`);
  }
  const groups = summarizeSourceModelGroups(rows);
  const differences = rows.filter(r => r.score && (r.score.aligned !== r.published.aligned || (r.published.cer != null && Math.abs(r.score.cer-r.published.cer)>0.00011)));
  const summary = {
    protocol:'SOURCE-LIBRARY-OFFLINE-REPRODUCTION-1', record:23678708,
    wrapperSha256:sha256(readFileSync(new URL(import.meta.url))), nodeVersion:process.version,
    inputSha256:Object.fromEntries(['v0.3__pages.jsonl', 'v0.3__references.jsonl', 'v0.3__runs.jsonl'].map(name => [name, sha256(verified.get(name))])),
    upstreamCommit:'6a5456b9f41bdb4ce7a1f287d5aba22741bb0c82', scorerSha256:SCORER_SHA256,
    rawRows:raw.length, uniqueRows:kept.length, duplicateSurplus:duplicates.length,
    referencePages:refs.length, includedReferences:refs.filter(r => r.text_included).length,
    privateRecoveredReferences:recovered.size, privateOverlaySha256:privateOverlayPath ? privateOverlaySha256 : null,
    all:summarize(rows), greek:summarize(rows.filter(r => r.script === 'greek')),
    publishedScoreDifferences:differences.length, groups
  };
  writeFileSync(join(out, 'rescored.jsonl'), rows.map(r => JSON.stringify(r)).join('\n')+'\n');
  writeFileSync(join(out, 'duplicates.json'), JSON.stringify(duplicates,null,2));
  writeFileSync(join(out, 'published-differences.json'), JSON.stringify(differences,null,2));
  writeFileSync(join(out, 'summary.json'), JSON.stringify(summary,null,2));
  console.log(JSON.stringify({ ...summary, groups:undefined },null,2));
  return summary;
}
if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  if (![5, 7].includes(process.argv.length)) throw new Error('Usage: node scripts/reproduce-source-library.mjs ORIGINAL_DIR PINNED_METRICS_MJS OUTPUT_DIR [PRIVATE_OVERLAY_JSON SHA256]');
  await reproduce(...process.argv.slice(2));
}
