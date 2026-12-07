export interface GreekPaletteEntry {
  readonly key: string;
  readonly text: string;
}

export const MAX_GREEK_PALETTE_ENTRIES = 24;
export const MAX_GREEK_PRESET_BYTES = 16 * 1024;
const format = 'leviathantext-greek-palette';
const version = 1;

export function greekPaletteEntry(key: unknown, text: unknown): GreekPaletteEntry | null {
  if (typeof key !== 'string' || !/^[a-z0-9][a-z0-9-]{0,15}$/.test(key) || /[^a-z0-9-]/.test(key)
    || typeof text !== 'string' || !text.trim() || text.length > 48 || [...text].length > 24
    || /[^\p{Script=Greek}\p{M}\p{P}\p{Nd} ]/u.test(text)
    || /(?:^|[^\p{Script=Greek}\p{M}])\p{M}/u.test(text)) return null;
  return { key, text };
}

export function parseGreekPalettePreset(json: string): readonly GreekPaletteEntry[] | null {
  if (json.length > MAX_GREEK_PRESET_BYTES || new TextEncoder().encode(json).length > MAX_GREEK_PRESET_BYTES) return null;
  let parsed: unknown;
  try { parsed = JSON.parse(json); } catch { return null; }
  if (!isRecord(parsed) || Object.keys(parsed).length !== 3 || parsed['format'] !== format || parsed['version'] !== version) return null;
  const entries: unknown = parsed['entries'];
  if (!Array.isArray(entries) || entries.length < 1 || entries.length > MAX_GREEK_PALETTE_ENTRIES) return null;
  const result: GreekPaletteEntry[] = [];
  const keys = new Set<string>();
  for (const value of entries) {
    if (!isRecord(value) || Object.keys(value).length !== 2) return null;
    const entry = greekPaletteEntry(value['key'], value['text']);
    if (!entry || keys.has(entry.key)) return null;
    keys.add(entry.key);
    result.push(entry);
  }
  return result;
}

export function describeGreekPalettePreset(entries: readonly GreekPaletteEntry[]): string {
  return JSON.stringify({ format, version, entries }, null, 2) + '\n';
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}
