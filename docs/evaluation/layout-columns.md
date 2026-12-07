# Opt-in two-column manuscript layout

Use **Detect two columns** in the workspace or `layout detect --columns` in the CLI on pages
with a clear gutter. The ordinary detection command uses single-column layout.

## What it does

Projection and learned layout share a column-ink profile after binarization and content
trimming. The detector checks three conditions for a gutter.

- the low-ink run is at least 2.5% of the page width (minimum 4 px);
- its midpoint lies between 30% and 70% of the content width;
- both sides carry at least 15% of the inked columns.

Each side must then yield at least two lines. The saved layout has two editable regions and a
single reading-order sequence. Use `--rtl-columns` to place the right column first. Line and
region coordinates remain in the original image frame, including after preview resizing.

The CLI and API `?columns=true` use ordinary single-column layout when the gutter check fails.
The workspace uses `?columns=true&requireColumnSplit=true&frameRef=<primary capture ID>` so
an unsuccessful split leaves the page available for another layout attempt. Narrow and
irregular gutters can prevent a split.

For an indistinct gutter, choose **Set column gutter** in the workspace and place the guide
on the primary capture. The CLI accepts an original-image x coordinate with `--column-gutter X`
alongside `--columns --model <package>`. Both sides must have at least 5% of the original
width and at least two detected rows. The guide is snapped to the nearest preview pixel
when needed. A failed split leaves the page available for adjustment. On four Koridethi
sides, supplied gutter positions recovered 216 of 221 ordered body rows. [CSNTM evidence](csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=67)

Choose three or four columns in the same workspace control, or pass `--column-gutters X1,X2[,X3]` in increasing source order. **Suggest gutters** proposes editable positions on the displayed scan after you choose the column count. On four held-out Codex Sinaiticus sides, accepting the workspace’s suggestions recovered 102 of 111 reviewed body marks in order and scored 49.10% strict full-page CER. On four GA 053 sides, accepting the three-column suggestions recovered 70 of 84 landmarks in order. [CSNTM evidence, Sinaiticus](csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=72) · [GA 053](csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=82)

**Search for writing columns** checks four- and three-column candidates automatically before trying two columns. The CLI exposes `--check-four-columns` and `--check-three-columns` separately. The learned model must find enough lines in each slice to accept the result. On four additional Sinaiticus sides, the automatic four-column check matched 104 of 111 reviewed marks in order and lowered strict full-page CER from 81.19% to 46.58% with the same local OCR.

The three-column check can look for paired gaps between recurring writing rows after a full-width fallback. It can also reconsider a nearly vertical tilted split when one new gutter stays close to the whole established boundary. Each proposed column must pass the learned detector's line-count, crop-width and vertical-coverage checks. On six Greek, Latin and Arabic GA 460 sides at 12 megapixels, this increased position matches from 78 to 123 of 132. Stock eScriptorium + Kraken matched 111. [CSNTM comparison](csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=111)

The CLI option `--recover-column-lines` uses an additional preview of the same capture to corroborate a three-column split. It can now recover faint opening rows when established lines give a consistent spacing and four separate parts of the column show aligned ink. It rejects a continuous paper edge and preserves existing crop geometry and order. At 0.9 megapixels on 16 GA 053 sides, the added check raised physical position matches from 401 to 405 of 420. Stock matched 414 positions and preserved 228 in reading order. These are geometry measurements. [CSNTM comparison](csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=115)

## Evidence

`tests/LeviathanText.Layout.Tests/LayoutTests.cs` (`ProjectionColumnTests`):

- a synthetic 800×600 page with two columns of four bands yields 4 baseline lines and 8
  column-split lines, left column first, each side on the correct x-range, with contiguous
  order indices;
- a synthetic single column falls back to the unchanged method and line count;
- `RightToLeftColumns` places the right column first with contiguous order indices.

## Manuscript checks

Six original Gospel sides from GA 1228 and held-out GA 1187 contain 288 independently marked
body lines. The one-to-one check requires at least two of three marked points in the same
crop. [GA 1228 at the Library of Congress](https://www.loc.gov/item/00271078596-ms/) · [GA 1187 at the Library of Congress](https://www.loc.gov/item/00271078195-ms/)

| Layout | Matched lines | Emitted crops |
| --- | ---: | ---: |
| Learned, single column | 144/288 | 147 |
| Projection, two columns requested | 242/288 | 259 |
| Learned, two columns requested | 263/288 | 279 |

The learned option separated both columns on five sides and fell back on GA 1187 151v. Its
holdout coverage was 125/150, compared with 75/150 for the ordinary learned detector. Six
commentary pages were measured separately as layout controls.

On four Alexandrinus sides of John, the same local NOMIKOS checkpoint scored 81.03% strict
full-page CER with the ordinary learned layout, 51.18% with learned two-column detection, and
68.20% with projection two-column detection. The scores include all emitted lines and compare
them against the literal IGNTP editorial reference, with case, accents, punctuation and line
breaks counting. The learned option reduced errors on three sides and fell back on 79r.
[Getty facsimile](https://archive.org/details/codexalexandrinu01unse) · [IGNTP transcription](https://itseeweb.cal.bham.ac.uk/iohannes/transcriptions/greek/NT_GRC_02_John.xml)

## Tilted gutters

Add `--recover-tilted-gutter` with `--columns` and an explicit learned `--model`. If the ordinary
column detector falls back, the option looks for a consistent low-ink path through five or more
parts of the writing area and checks the number and order of lines on both sides. The saved
regions follow the estimated separator in the original image frame. When the absolute ink
profile finds no gutter, the option looks for evidence relative to local paper shade. Only
the gutter search uses the adjusted mask.

On Alexandrinus 79r, the ordinary column detector matched 34 of 102 reviewed lines. The
tilted-gutter option matched all 102 at both tested preview budgets. With the same local
NOMIKOS checkpoint, strict editorial-reference CER went from 74.51% to 41.07% at 12 MP and
41.00% at 0.9 MP. [Getty facsimile](https://archive.org/details/codexalexandrinu01unse) · [IGNTP transcription](https://itseeweb.cal.bham.ac.uk/iohannes/transcriptions/greek/NT_GRC_02_John.xml)

A separate 464-exposure check preserved all 138 existing splits. It produced zero false
splits across 216 single-column controls and improved body-line matching on 26 marked
exposures. These controls include repeated scan transformations and preview budgets.

Local contrast recovered a second Koridethi side that the first tilted pass left unsplit.
The combined automatic option scored 66.88% strict editorial CER on four sides with local
NOMIKOS, down from 72.16% for the first tilted pass. A further replay preserved all 201
confirmed splits across 488 control exposures. [CSNTM evidence](csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=67)
