# Witness text alignment preview, December 6, 2026

Open **Align a reference text** on a page with a verified capture. Choose a UTF-8 text file with one reference reading per line, then choose **Preview alignment**. Select the saved diplomatic track or a named OCR model. The preview compares canonical Unicode equivalents and counts case, accents, punctuation and spaces. It proposes a pair only when every longest exact alignment in page order contains that pair. The reference and page tables show the rows that remain ambiguous or unmatched.

The mounted check used the original Alexandrinus GA 02 folio 70r image, its two saved regions and 102 reviewed body rows. The 102 cached NOMIKOS half-ensemble readings were loaded as L0 against their archived line masks in a disposable project. The reference file retained the independently prepared line readings. The duplicate control repeated one of its two exact readings.

| Reference file | Input lines | Exact pairs | Ambiguous reference lines | Unmatched reference lines |
| --- | ---: | ---: | ---: | ---: |
| Reviewed body text | 102 | 2 | 0 | 100 |
| Reviewed body text with one exact line repeated | 103 | 1 | 2 | 100 |

The reviewed file paired page lines 35 and 92. The repeated reference made both copies of line 35 ambiguous, and page line 92 remained paired. Its crop used that line's stable native identifier and exact raw coordinates on the existing 1,686 × 2,048 preview of the 2,744 × 3,333 source. Opening the crop focused it, and closing it returned focus to the same line. Moving to the next surface cleared the file, results and crop. Removing the reader's membership denied the next scoped read and concealed the results.

This run measures exact-match coverage and review behavior on one folio. Readers still have 100 unmatched lines in both references. Each preview used one authorized local page read. File selection, OCR track switching and crop display use local browser data. The eight focused tests and all 1,416 tests in the Chrome suite passed. The native project was unchanged, and the browser sent zero write requests, OCR requests and external requests. Stock eScriptorium + Kraken stayed unchanged. Neon spend was $0. [Counts and verification hashes](witness-alignment-2026-12-06-counts.json) · [Browser and alignment controls](../../web/src/app/witness-alignment.spec.ts)
