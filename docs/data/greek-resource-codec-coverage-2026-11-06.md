# Greek resource codec coverage — 2026-11-06

Static label representability was checked for **every retained TranscriboQuest 2024/2025 line** against the **exact embedded codecs** of the downloaded ninth–twelfth-century minuscule NFC/NFD models. Many labels contain out-of-codec scalars even after matching normalization. These are **not accuracy measurements**, accepted labels, a proposed alphabet change, or proof that unusual symbols are transcription errors. No image/model decoding, inference, training, external calls or source correction occurred.

Inputs remain those acquired in the [TranscriboQuest intake](transcriboquest-intake-2026-11-06.md) and [minuscule model intake](greek-minuscule-model-intake-2026-11-06.md). The [source-overlap audit](greek-resource-overlap-2026-11-06.md) remains separate: representability does not establish independent witnesses or a clean benchmark split.

## Counting and whitespace policy

- Input is each original `line-source-records.json` record's `stringContentConcatenation`. All **874 records** were checked against their sole XML String CONTENT value and recorded scalar length. No tokens were joined with invented spaces; every retained line has exactly one String holding its supplied whole-line text.
- The codecs are the actual embedded maps from [NFC 15838142](https://zenodo.org/records/15838142), **205 distinct single-scalar keys**, and [NFD 15837901](https://zenodo.org/records/15837901), **121 keys**. Blank is not a target-text character. No C# runtime compatibility or model loading is implied.
- **Raw** preserves the original scalar sequence. **NFC/NFD** views apply only Python `unicodedata.normalize`, Unicode database **15.0.0**. No casefold, compatibility normalization, transliteration, glyph substitution, punctuation fold, whitespace trim/collapse/replacement, abbreviation expansion or source repair was applied.
- Nonempty means `text != ''`, not `text.strip() != ''`. Empty lines are reported separately and never counted as fully representable nonempty examples. Neither release has whitespace-only nonempty lines. The preserved whitespace occurrences are 1,473 in 2024 and 124 in 2025; none is OOV in these views.
- A fully representable line has every scalar in the specified codec. This is a **verbatim target-encoding test**. It does not establish CTC time-step sufficiency, correct preprocessing, sequence probability, post-decoding normalization equivalence or successful recognition.

## Matching model normalization

| Release / matching model view | All / nonempty / empty lines | Scalars in view | Fully representable nonempty lines | Nonempty lines containing OOV | OOV occurrences / classes |
|---|---:|---:|---:|---:|---:|
| 2024 / NFC model, NFC labels | 313 / 259 / 54 | 10,153 | **135 / 259** | 124 | **234 / 48** |
| 2024 / NFD model, NFD labels | 313 / 259 / 54 | 12,137 | **138 / 259** | 121 | **227 / 41** |
| 2025 / NFC model, NFC labels | 561 / 552 / 9 | 13,259 | **205 / 552** | 347 | **956 / 13** |
| 2025 / NFD model, NFD labels | 561 / 552 / 9 | 13,259 | **265 / 552** | 287 | **765 / 12** |

The NFD model's greater 2025 coverage is explained here by an actual alphabet difference: it includes bare Greek capital Ω, while the NFC codec does not. This is not evidence that the NFD recognizer has better CER. Both model families were published for medieval minuscule; the 2025 dataset consists of ancient papyrus hands and predominantly majuscule labels, an additional domain difference beyond codec membership.

## All raw and canonical views

Each cell reports **fully representable nonempty lines; OOV scalar occurrences / distinct classes**. The same source rows are used throughout; normalization does not create or delete line records.

| Release / codec | Raw labels | NFC labels | NFD labels |
|---|---|---|---|
| 2024 / NFC | 114; 383 / 59 | 135; 234 / 48 | 15; 1,810 / 48 |
| 2024 / NFD | 15; 1,976 / 125 | 15; 2,012 / 118 | 138; 227 / 41 |
| 2025 / NFC | 205; 956 / 13 | 205; 956 / 13 | 205; 956 / 13 |
| 2025 / NFD | 265; 765 / 12 | 265; 765 / 12 | 265; 765 / 12 |

2024 raw labels contain **10,189 scalars**; NFC changes 63 lines to 10,153 scalars and NFD changes 232 lines to 12,137 scalars. The substantial mismatch when using precomposed labels with the NFD codec demonstrates why model-specific normalization must be fixed before a comparison. This is not a reason to alter original files.

2025 raw/NFC/NFD scalar totals and aggregate coverage happen to match, but the views are **not byte/scalar-sequence identical**: one P.9875 line changes under both canonical forms because of combining-mark ordering. Its original order is retained in the intake. Identical aggregate counts do not certify normalization equality.

## Concrete unsupported symbols

All 2025 OOV classes under matching normalization are listed below. Counts are occurrences across all supplied lines, not percentages or independent examples.

| Scalar | Unicode identity | NFC OOV | NFD OOV |
|---|---|---:|---:|
| Ϲ | U+03F9 GREEK CAPITAL LUNATE SIGMA SYMBOL | 434 | 434 |
| Ω | U+03A9 GREEK CAPITAL LETTER OMEGA | 191 | 0 |
| Ѡ | U+0460 CYRILLIC CAPITAL LETTER OMEGA | 187 | 187 |
| Φ | U+03A6 GREEK CAPITAL LETTER PHI | 115 | 115 |
| Ψ | U+03A8 GREEK CAPITAL LETTER PSI | 13 | 13 |
| 𐅂 | U+10142 GREEK ACROPHONIC ATTIC ONE DRACHMA | 5 | 5 |
| ' | U+0027 APOSTROPHE | 4 | 4 |
| ⸎ | U+2E0E EDITORIAL CORONIS | 2 | 2 |
| ◌̇ | U+0307 COMBINING DOT ABOVE | 1 | 1 |
| ◌̣ | U+0323 COMBINING DOT BELOW | 1 | 1 |
| ᴰ / ᴱ / ᴵ | U+1D30 / U+1D31 / U+1D35 MODIFIER LETTER CAPITAL D/E/I | 1 each | 1 each |

The dotted circle in the table is display notation, not an added source character. **Cyrillic Ѡ was not changed to Greek Ω**, and lunate sigma was not changed to Σ/σ. The guidelines' conventions and existing intake flag about Cyrillic omega require scholarly review; codec absence is not evidence that the source should be corrected. Monetary symbols and supralinear letter stand-ins may be deliberate targets.

In 2024, frequent shared OOV classes include Greek koronis U+1FBD (21), em dash U+2014 (18), bullet operator U+2219 (18), superscript/modifier small o U+1D52 (14), modifier small s U+02E2 (12), modifier small e U+1D49 (12), Greek kappa symbol U+03F0 (10), grave accent U+0060 (9), macron U+00AF (9), Latin small ou U+0223 (8), Greek tonos U+0384 (8), modifier small a U+1D43 (8), finite-part integral U+2A0D (8), and Greek instrumental notation U+1D23B (7). Full 48-/41-class inventories include code point, Unicode name/category, occurrence count and up to five original line keys.

The publisher's 2024 guidelines deliberately use Georgian/Canadian-syllabic, Latin superscript and other symbols as abbreviation stand-ins. Names such as “APL symbol” or “integral” therefore identify Unicode encodings, **not an adjudication that a reader typed the wrong glyph**. No proposed proxy-to-Greek mapping is applied here.

## Practical implications and limits

Neither pretrained codec can encode all supplied TQ targets verbatim under its declared normalization. An external comparison must disclose OOV counts and scoring policy. Do not silently replace unknown characters, drop marks, reinterpret proxy symbols, expand the frozen alphabet, or exclude OOV lines and present the result as whole-dataset CER. An explicitly predeclared representable-only subset could answer a different question, with its full exclusion denominator and witness grouping retained; it is not a substitute for scoring the original population.

2024 fully representable counts also vary sharply by page: ms_2/369 has only **1/37** nonempty lines representable in either matching codec, whereas Pal.gr.175 verso has **27/30 NFC** and **29/30 NFD**. In 2025, the inv.05604 small image has **5/8 NFC** versus **8/8 NFD**, while the Menander exports contain many unsupported lunate sigma/proxy labels. Full per-line identifiers and flags are available; no such subset was promoted or evaluated.

These membership results do not resolve segmentation/reading-order correctness, normalization/transcription policy, private/pretrained exposure, ancient-versus-medieval handwriting generalization or rights. The 2025 annotation license conflict and source-specific photograph restrictions remain; 2024 CC BY annotation terms do not clear every photograph. There is no new accepted training target, train/dev/test assignment or model inference result.

## Artifacts and verification

Owned audit directory: `.artifacts/data/greek-resource-codec-coverage-2026-11-06/`.

- `audit.py`, `audit.log`, `summary.json` and **12 comparison JSON files** cover both years × both codecs × raw/NFC/NFD views. Each comparison retains per-line source XML/order/ID, scalar count, normalization-change flag and OOV code points without rewriting source text.
- `input-integrity.json` verifies **160 existing intake/model closure entries**, including both original closure receipts, before and after the audit. All bytes/digests matched, including the original model weights, original dataset files and retained line records. No original artifact or closure was changed.
- `verify_aggregate.py` separately recomputes all 12 aggregate results through direct Counter/set membership and verifies those 160 hashes again; `aggregate-verification.json` reports every check passing. The audit completed in approximately 0.56 seconds; this descriptive duration is not a performance benchmark or acceptance claim.
- `closure.json` hashes this report and the newly generated audit artifacts. The existing intake/model closure hashes remain unchanged and are recorded in the input integrity receipt.

Reverification is metadata-only: `python3 .artifacts/data/greek-resource-codec-coverage-2026-11-06/verify_aggregate.py`. The primary audit refuses to overwrite an existing `summary.json`; preserve this run and use a separately owned destination for a new version.
