# Optional close witness alignment, December 6, 2026

**Align a reference text** still opens in exact mode. Choose **Suggest close matches** to view additional pairs as **Possible match** and inspect their source crops. The original lines remain visible on both sides of each suggestion. Switching pages resets the preview to exact matching.

The candidate keeps the forced exact pairs as anchors. It compares the remaining lines within each gap, using scalar edit distance on both the original NFC text and a comparison that removes combining marks and whitespace. Both comparisons retain case and punctuation. A pair needs a clear margin over alternatives in both directions. Duplicate comparison keys and crossing proposals remain unresolved. When the optional pass reaches its work limit, the exact preview remains available.

The thresholds were selected on Alexandrinus 69v and sealed before validation. The tuning side yielded one exact pair and 100 correct approximate pairs among 102 reviewed reference rows. The held checks used archived NOMIKOS half-ensemble OCR on identified supplied masks and independently prepared line references. The two held sides used the same frozen thresholds. The complete TypeScript replay and mounted browser both reproduced the held pair mappings.

| Held manuscript side | Reviewed lines | Exact pairs | Correct possible pairs | Wrong possible pairs | Ambiguous reference lines | Unmatched reference lines |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Alexandrinus GA 02, 79r | 102 | 0 | 83 | 0 | 2 | 17 |
| Walters GA 2372, 194v supplied subset | 23 | 0 | 23 | 0 | 0 | 0 |

Repeating one Alexandrinus reference withheld both copies and left 82 correct possible pairs, zero wrong proposals and four ambiguous rows. Both held crops opened the corresponding saved physical line. Navigation cleared the local text file and results. Removing the reader's membership caused the next scoped read to return 403 and concealed the preview. Each preview read the local page once. Toggling the aid and opening crops made zero additional requests. The native project stayed unchanged. The checks made zero OCR or external requests, kept the stock workflow unchanged and spent $0 on Neon.

The two held cases measure proposal accuracy against known supplied-line IDs. A reader still verifies each possible match against the manuscript. Training exports continue to use accepted native diplomatic revisions under their existing eligibility rules. Thirteen focused tests and all 1,421 Chrome tests passed. [Counts and verification hashes](witness-close-alignment-2026-12-06-counts.json) · [Matching and work-limit controls](../../web/src/app/witness-close-alignment.spec.ts) · [Access and crop controls](../../web/src/app/witness-alignment.spec.ts)
