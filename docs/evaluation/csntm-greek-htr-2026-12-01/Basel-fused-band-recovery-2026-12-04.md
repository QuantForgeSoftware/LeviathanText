# Basel fused-band recovery

LeviathanText recovered reading order and coverage on Basel GA 1, folios 279r–280v, by reusing saved Gemini 4 Neon readings. Strict full-page character error rate fell from **37.96% to 33.67%** across the four folios. The original projection and stock eScriptorium + Kraken results were **38.38%** and **41.16%**. The replay used zero model requests. [December 4 CSNTM report](CSNTM-LeviathanText-Neon-2026-12-04.pdf) · [Exact counts and input hashes](Basel-fused-band-recovery-2026-12-04-counts.json)

## What went wrong

- **279r.** The learned detector produced overlapping crops 1,137 and 559 pixels tall near the foot of the text, against a median crop height of 112 pixels. The larger crop also overlapped preceding narrow crops. The saved readings repeated text around body lines 25–26 and 33–35, and missed the first and last body lines. Projection supplied an upper crop covering the first line and smaller crops through the lower region.
- **279v.** The learned detector produced overlapping crops 288 and 1,290 pixels tall, against a median of 111 pixels. The smaller crop covered body lines 27–28, and the following crop read those lines again. Projection separated more of that region into smaller crops.
- **280r and 280v.** The tallest learned crop on each folio was 134 pixels and the median was 111. The rule kept the learned crops and readings in their original order.

The line-band decoder creates a crop from each contiguous run of rows above its probability threshold and expands that run to cover a full line. When a run spans multiple lines, proportional expansion can make it overlap neighboring bands. The saved text showed omissions and repetition in those crops. The earlier Neon word-division pass had accepted no new boundaries on either affected folio.

## Strict full-page scores

All workflows use the same case-sensitive NFC scalar distance against the same sealed reference. Accents, punctuation, spaces and line breaks count. The saved-readings recovery copies whole rows, including empty readings on retained crops. The stock workflow is the original eScriptorium v26.10 with its bundled Kraken 7.1.1 and BLLA detector and published GreekHTR NFD recognizer.

| Folio | Reference characters | Learned + Neon | Projection + Neon | Recovered LeviathanText + Neon | Stock eScriptorium + Kraken |
| --- | ---: | ---: | ---: | ---: | ---: |
| 279r | 1,561 | 47.73% | 35.30% | **35.04%** | 35.94% |
| 279v | 1,592 | 36.37% | 33.73% | **32.54%** | 40.70% |
| 280r | 1,462 | **33.65%** | 40.49% | **33.65%** | 45.49% |
| 280v | 1,412 | **33.43%** | 44.83% | **33.43%** | 42.99% |
| All four | 6,027 | 37.96% | 38.38% | **33.67%** | 41.16% |

Across all four pages, recovery reduced the distance from 2,288 to 2,029 edits. Projection required 2,313 edits and stock eScriptorium + Kraken required 2,481.

The existing Welsby edition profile produces a separate draft with that edition’s accent, punctuation and sigma conventions. With the same strict scorer and reference, the recovered draft scored **6.92%**, the learned-only draft scored **11.08%**, and the projection draft scored **14.98%**. These editorial results use the same saved Neon readings.

## Reproduce the recovery

`image recover-layout learned.json projection.json recovered.json` reads files from the same scan and coordinate frame, writes a new file, and records both source hashes and selected row indices. Feed it saved readings with matching edition profiles. `layout detect --model <layout-package> --recover-fused-bands` applies the same geometry rule ahead of OCR. In the replay, the project CLI reproduced every selected box on the four original full-resolution scans. The released .NET scorer independently reproduced all 28 measured distances.

The rule was developed after observing these four folios. The results establish the effect of replaying the saved text on this set. A broader accuracy claim requires an unseen manuscript test.
