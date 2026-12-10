"""Render the independently verified sample evidence as a repository report."""
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
BASE = ROOT / '.artifacts/experiments/minimax-m4-hard20-2026-12-09'


def main():
    data = json.loads((HERE/'sample-counts.json').read_text())
    assert data['status'] == 'complete'
    summaries = data['summary']
    m4 = summaries['minimaxM4']['caseInsensitive']
    native = summaries['nativeCurrent']['caseInsensitive']
    win = data['pairedComparisons']['nativeCurrent']['caseInsensitive']
    lines = ['# MiniMax M4: 20 difficult manuscript pages', '',
             '**Completed: 20/20 pages, 1,073 line crops, using MiniMax M4 through OpenCode Go.**', '',
             f'M4 scored **{m4["cer"]:.2%} case-insensitive character error rate (CER)**, compared with '
             f'**{native["cer"]:.2%}** for current native recognition and '
             f'**{summaries["stock"]["caseInsensitive"]["cer"]:.2%}** for saved stock Kraken. '
             f'M4 improved {win["better"]} pages, tied {win["tie"]}, and worsened {win["worse"]} versus native recognition. '
             f'The pooled relative error reduction versus native was {(native["edits"]-m4["edits"])/native["edits"]:.2%}.', '',
             'This is a retrospective stress sample: the 20 highest remaining native CERs from the frozen 789-page benchmark, '
             'selected before M4 inference. It spans six manuscripts and is not a representative or unseen holdout.', '',
             '## Results', '', '| Workflow | Pages | Case-insensitive CER | Errors / reference scalars | Strict CER |',
             '|---|---:|---:|---:|---:|']
    for arm, label in [('minimaxM4','MiniMax M4 via OpenCode Go'),('nativeCurrent','Current native'),('stock','Stock Kraken')]:
        s = summaries[arm]
        lines.append(f'| {label} | {s["pages"]} | {s["caseInsensitive"]["cer"]:.2%} | '
                     f'{s["caseInsensitive"]["edits"]:,} / {s["caseInsensitive"]["referenceScalars"]:,} | {s["strict"]["cer"]:.2%} |')
    lines += ['', '| Rank | Page | M4 CER | Native CER | Kraken CER | Crops |', '|---:|---|---:|---:|---:|---:|']
    for c in data['cases']:
        s = c['scores']
        lines.append(f'| {c["rank"]} | {c["id"]} | {s["minimaxM4"]["caseInsensitive"]["cer"]:.2%} | '
                     f'{s["nativeCurrent"]["caseInsensitive"]["cer"]:.2%} | {s["stock"]["caseInsensitive"]["cer"]:.2%} | {c["rows"]} |')
    lines += ['', '## Frozen method', '',
              '- Model: `minimax-m4` through `https://opencode.ai/inference/go/openai/v1/chat/completions`. The live model catalogue confirmed image input and this endpoint. [OpenCode Go documentation](https://opencode.ai/docs/console/go/)',
              '- Reasoning effort: low; up to nine crops per request; 32,768 maximum completion tokens. Sampling parameters are left at the provider defaults.',
              '- Inputs: full-resolution lossless PNG crops from the current native line order, including the saved slope and baseline rectification. No fresh layout detection or score-based crop repair.',
              '- Prompt: preserve case, accents, breathings, punctuation, spaces and abbreviations as visibly written; return one string per image. Explicitly mark unreadable characters with U+FFFD or use an empty string for an unreadable line. Requests contained images and instructions only, with no reference transcription, passage label, native OCR or Kraken text.',
              '- Primary metric: NFC → Unicode 15 default full case fold → NFC, then Unicode scalar Levenshtein. Accents, punctuation, spaces and line breaks are retained. Strict NFC CER is secondary.',
              '- Every native crop is scored in order. No manual correction, editorial spacing pass, best-of response selection, or omitted difficult pages.',
              '- Baselines reuse the exact saved native and stock Kraken outputs, verified by hash and rescored against the same reference. No new Neon calls were made.', '',
              '## Requests and verification', '',
              f'The archive contains {data["requests"]} request receipts, of which {data["successfulRequests"]} produced valid transcription batches. '
              f'{data["invalidCompletions"]} HTTP-200 completions exhausted their token budget without a usable transcript. '
              f'HTTP statuses: {json.dumps(data["httpStatusCounts"],sort_keys=True)}. Earlier access failures are retained in the same audit trail. '
              'Successful batches are saved and reused without reissuing them.', '',
              'Provider-reported token totals across all attempts with usage receipts:', '',
              '```json', json.dumps(data['usage'],indent=2,sort_keys=True), '```', '',
              'These are token receipts, not a verified subscription charge. Go allowance and billing are distinct from list-price token estimates. '
              'The initial high-effort pilot exhausted 16,384 reasoning tokens without producing a transcript; a low-effort nine-crop pilot used 32,768, '
              'and a single-crop diagnostic used 8,192. Two automatic identical retries were interrupted; their final usage was not returned. '
              'The final protocol adds an explicit illegibility instruction. All completed sample batches use that same low-effort protocol. '
              'Page selection and crops stayed fixed throughout; no scores or references were used to tune the prompt.', '',
              f'Verification checked all {data["crops"]:,} crop hashes and source bindings, reconstructed all final readings from '
              f'{data["verification"]["responseBatchesVerified"]} raw response batches, and independently verified '
              f'{data["verification"]["independentScores"]} scores using C++ dynamic programming against Python bit-vector edit distance. '
              f'All {data["verification"]["publicationFilesUnchanged"]} existing benchmark publication files retained their hashes.', '',
              '## Limits and evidence', '',
              'Results measure recognition on frozen native crops. Existing missing lines, merged rows, extra crops or clipping still affect the score. '
              'A lower CER does not establish error-free transcription or complete source coverage. This run supplies no matched fresh Neon comparison.', '',
              '- [Structured results and hashes](sample-counts.json)',
              '- [Inference and resume script](run_sample.py)',
              '- [Independent scoring script](score_sample.py)',
              '- [Report renderer](write_report.py)', '',
              'The private selection, raw responses, PNG crops and per-page `ocr.json` / `transcription.txt` files are under '
              '`.artifacts/experiments/minimax-m4-hard20-2026-12-09/`. Credentials are not written to these artifacts.', '',
              'To reverify the completed run from the repository root:', '', '```sh',
              'python3 docs/evaluation/minimax-m4-hard20-2026-12-09/score_sample.py',
              'python3 docs/evaluation/minimax-m4-hard20-2026-12-09/write_report.py', '```', '']
    (HERE/'README.md').write_text('\n'.join(lines))


if __name__ == '__main__':
    main()
