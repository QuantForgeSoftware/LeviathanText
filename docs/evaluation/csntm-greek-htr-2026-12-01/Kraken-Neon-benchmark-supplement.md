# CSNTM benchmark supplement

The [primary report](Greek-manuscript-recognition-for-CSNTM.pdf) reports strict character error rate (CER) for automatic workflows using unmarked scans. The replays below measure how page selection and edition conventions affect the saved OCR. Separate experiments test layout on new scans and recognition with a locally trained Kraken checkpoint. Each table identifies the pages and scoring policy.

## Complete Google API development replay

The direct Google API rerun used the same numbered sheet format, prompt, Neon settings and validator for both layouts on Bezae 37v–40v. It waited until the primary holdout was already complete. It fills the development comparison across all four folios and has no effect on the original holdout selections or outcomes.

| Development layout with Neon | Detected rows | Strict edits / reference characters | Strict full-page CER | Estimated Google usage |
| --- | ---: | ---: | ---: | ---: |
| LeviathanText projection | 118 | 285 / 4,475 | **6.37%** | $0.28 |
| Kraken BLLA | 175 | 557 / 4,475 | 12.45% | $0.34 |

Both configurations used one completed call per folio. The validator rejected zero proposed readings. The sums of request times were 126 and 158 seconds. The independent scorer reproduced each full-page distance. [Direct replay inputs, output and receipts](Kraken-Neon-hybrid-evidence.zip) · [Google model rates](https://aistudio.google.com/docs/pricing#gemini-4-neon)

## Basel layout selection before the fresh holdout

Both layouts used the installed CLI with source-resolution PNGs and the same direct Google endpoint, masking, prompt and contiguous groups of up to eight rows. Each layout retained its own detected lines and reading order. A separate text-only word-division request used those same groups. The development set was fixed at Basel 269r, 269v and 270r before the new run. Selection used the lowest strict full-page CER and gave first preference in a tie to the workflow with fewer paid requests.

| Layout with Neon | Raw strict CER | Lowercase and validated word division | Metered calls | Metered usage estimate |
| --- | ---: | ---: | ---: | ---: |
| LeviathanText projection | 1,606 / 4,600 = 34.91% | **1,607 / 4,600 = 34.93%** | 25 | $0.85 |
| Kraken BLLA | 1,666 / 4,600 = 36.22% | 1,655 / 4,600 = 35.98% | 40 | $1.41 |

Projection was frozen before the fresh Basel photographs and line IDs were released. Applying Welsby's editorial conventions separately to the development drafts yielded 15.48% for projection and 7.96% for BLLA. The strict scores governed selection. One BLLA spacing attempt ended without usable output or provider usage, and its retry used the identical input. Estimates use Google's Standard rates and cover metered calls. [Selection seal, per-folio counts and usage](Fresh-holdout-evidence.zip) · [Google model rates](https://aistudio.google.com/docs/pricing#gemini-4-neon)

## Fresh Basel held-out scores

The four new Basel GA 1 sides, 279r–280v, contain 152 supplied body lines. The verified Welsby reference has 5,879 supplied-line scalars and 6,027 full-page scalars. The full-page workflows start from the same unmarked photographs and retain their emitted order. The supplied-line condition uses reviewed polygons and matches by source line ID. Strict NFC character error rate counts case, accents, punctuation, spaces, and line breaks. [Basel catalogue](https://www.e-codices.unifr.ch/en/searchresult/list/one/ubb/AN-IV-0002) · [Welsby edition](https://itseeweb.cal.bham.ac.uk/iohannes/family1/)

| Workflow | Supplied-line strict CER | Full-page strict CER |
| --- | ---: | ---: |
| LeviathanText + Neon, raw | 1,978 / 5,879 = 33.65% | 2,317 / 6,027 = 38.44% |
| LeviathanText + Neon, lowercase only | 1,963 / 5,879 = 33.39% | 2,313 / 6,027 = 38.38% |
| LeviathanText + Neon, lowercase and validated word division | 1,963 / 5,879 = 33.39% | 2,313 / 6,027 = 38.38% |
| LeviathanText + stock NOMIKOS | 2,176 / 5,879 = 37.01% | 4,029 / 6,027 = 66.85% |
| eScriptorium + pinned Kraken GreekHTR NFD | 2,569 / 5,879 = 43.70% | 2,481 / 6,027 = 41.16% |
| eScriptorium + earlier Basel-adapted Kraken | **507 / 5,879 = 8.62%** | **751 / 6,027 = 12.46%** |

Neon made 168 fewer full-page edits than the pinned eScriptorium workflow. The adapted Kraken checkpoint made 1,562 fewer full-page edits than the Neon draft. The validator accepted zero inserted spaces across the 262 crop readings. Three proposals fell back to the lowercase reading. The lowercase and word-divided outputs were identical. [Independent CER checks and per-row status counts](Fresh-holdout-evidence.zip)

Projection matched 94 of 152 reviewed Basel body lines and emitted 110 total rows, with 29 likely merges. BLLA matched all 152 and emitted 208 rows, with 13 likely merges. The historical body-column and red-ink rule would have excluded an assigned body crop on 279v. The crop contains both red rubric glyphs and dark body writing. [Frozen geometry and pigment audit](Fresh-holdout-evidence.zip)

Applying the Welsby convention gives Neon 5.75% supplied and 14.98% full-page CER. Pinned eScriptorium gives 20.68% and 16.18%. Basel-adapted Kraken gives 8.62% and 11.93%. This companion view uses the edition's treatment of sigma, Greek accents and breathings, and punctuation. [Welsby transcription policy, note 14](https://etheses.bham.ac.uk/id/eprint/3338/1/Welsby12PhD.pdf#page=14)

On the 152 supplied Basel lines, removing only Greek accents and breathings from both sides yielded 11.79% CER for the Neon draft and 8.62% for adapted Kraken. The same reference records 42 combining overlines. Aligning the normalized base letters recovered four overlines attached to the correct base in Neon and 15 in adapted Kraken. Pinned GreekHTR and stock NOMIKOS emitted zero combining overlines on these lines. Overline attachment counts agreed across minimum-distance alignments. [Mark sensitivity and per-folio counts](Fresh-holdout-evidence.zip)

Fresh optical recognition and word division used 69 metered direct Google requests. The four supplied-line runs cost an estimated $1.34 and the four full-page runs cost $1.04, or approximately $0.26 per automatic page. The text-only pass accounted for $0.56 of that combined estimate and delivered the same text as lowercasing alone. The local OCR runs incurred zero API fees. [Token receipts and prices](Fresh-holdout-evidence.zip) · [Google model rates](https://aistudio.google.com/docs/pricing#gemini-4-neon)

### Additional direct Neon test on Kraken layout

The follow-up ran on the first two preselected sides, 279r and 279v, before the reserve stopped further paid phases. Both workflows used the same installed direct Google reader and validator. The BLLA arm retained all 99 detected rows in eScriptorium order. Full-page scoring uses the same 3,153 NFC reference characters for each workflow. The previous four-side strict layout selection remains fixed. [Same-page counts, input pins and usage](Fresh-holdout-evidence.zip)

| Automatic workflow on 279r and 279v | Strict CER | Welsby-style CER |
| --- | ---: | ---: |
| LeviathanText projection + Neon edition draft | 34.51% | 8.75% |
| Kraken BLLA + Neon edition draft | 35.65% | **7.58%** |
| eScriptorium + pinned Kraken | 38.34% | 12.27% |
| eScriptorium + earlier Basel-adapted Kraken | **10.47%** | 9.74% |

The Kraken-layout Neon draft made 36 more strict edits than the projection draft and 85 fewer than the pinned eScriptorium workflow. It had 37 fewer Welsby-style edits than the projection draft. The validator accepted zero new spaces on these two sides. The 28 metered image and spacing requests cost an estimated $0.906. The corresponding fresh Bezae BLLA sheets were staged without a provider request. The older Bezae BLLA comparison remains in the main benchmark. [Requests, scores and staged-input counts](Fresh-holdout-evidence.zip)

### Two supplied-line examples

| Basel line | Welsby reference | Raw Neon | Word-divided draft | Strict draft edits |
| --- | --- | --- | --- | ---: |
| 279r first reviewed line | σαν αυτοισ οι γονεισ αυτου και ειπον οιδαμ | σαν αὐτοῖς οἱ γονεῖς αὐτοῦ καὶ εἶπον· οἴδαμεν· | σαν αὐτοῖς οἱ γονεῖς αὐτοῦ καὶ εἶπον· οἴδαμεν· | 15 / 42 |
| 279r line 38, largest remaining strict error | στευεισ εισ τον υιον του θυ̅ απεκριθη εκεινοσ | Empty reading | Empty reading | 45 / 45 |

The first example shows added accents, punctuation, and letters beyond the end of the reference line. The boundary validator's only permitted edit is insertion of spaces. [Welsby edition](https://itseeweb.cal.bham.ac.uk/iohannes/family1/)

### One fixed text-only control on local OCR

On the first two fresh Basel sides, 279r and 279v, the same installed direct Google text-only prompt and groups of up to eight rows were used on saved stock NOMIKOS and pinned eScriptorium readings. In the automatic condition each reader retained its own layout and order. Supplied-line scoring uses 3,079 reference scalars, and full-page scoring uses 3,153. [Fixed input plan and paired scores](Fresh-holdout-evidence.zip)

| Saved optical source | Input condition | Raw strict CER | Lowercase only | Lowercase plus Neon division |
| --- | --- | ---: | ---: | ---: |
| LeviathanText + NOMIKOS | Supplied | 38.71% | 38.42% | 37.61% |
| LeviathanText + NOMIKOS | Full page | 72.06% | 71.36% | 70.31% |
| eScriptorium + pinned Kraken | Supplied | 43.88% | 43.88% | 43.00% |
| eScriptorium + pinned Kraken | Full page | 38.34% | 38.34% | 37.77% |

Across the eight reader and input conditions, 118 inserted spaces passed validation and 32 proposals fell back to the lowercase reading. The 41 metered text requests cost an estimated $1.11. [Edit counts and usage receipts](Fresh-holdout-evidence.zip)

## Direct Google crop-size comparison

On Basel 269r–270v, the paired experiment changed the size and arrangement of the numbered crops. The four-column sheets capped crops at 602 × 43 pixels. The two-column sheets capped crops at 1,262 × 86 pixels. Both arms used the same original Kraken polygons, order, prompt, settings and references. [Frozen sheets manifest and paired scores](Kraken-Neon-hybrid-evidence.zip)

| Sheet | Raw strict CER | Lowercase with validated division | Welsby style | Estimated usage |
| --- | ---: | ---: | ---: | ---: |
| Four columns, 602 × 43 crop cap | 45.81% | 37.08% | 9.22% | $0.44 |
| Two columns, 1,262 × 86 crop cap | 40.53% | **36.98%** | **9.06%** | $0.36 |

Larger crops reduced raw CER by 5.28 percentage points and reduced the final strict edition CER by 0.10 points. The comparison shares 5,985 reference characters across four pages. Summed request times were 198 and 177 seconds. Each arm used one run per page, and crop size changed with sheet arrangement. [Google model rates](https://aistudio.google.com/docs/pricing#gemini-4-neon)

### Installed CLI on original-resolution line crops

The installed LeviathanText CLI ran its original-resolution line OCR and separate word-division calls through Google on the same four Basel pages. An initial outer pair and a subsequent inner pair cover all four. This comparison keeps the Kraken geometry, order and references fixed. Crop packaging, prompt grouping and the word-division stage differ from the sheet arms.

The CLI scored **35.69% strict full-page CER**, compared with 37.08% and 36.98% for the compact and larger sheets. Its raw CER was 35.97%, and its Welsby-style CER was 8.07%. The original-resolution draft beat the compact sheet on all four pages and the larger sheet on three. The 46 direct Google requests cost an estimated **$1.67** and took 614 summed seconds across OCR and word division. [Installed CLI replay and provider usage](Kraken-Neon-hybrid-evidence.zip)

### Selective original-resolution replay

A separate offline replay ranked compact-sheet rows by disagreement with pinned Kraken on the same geometry. It used the Welsby profile for ranking and replaced the top fifth of each folio with the already saved original-resolution reading. It replaced 40 of 192 rows. Strict page CER moved from 37.08% to **36.68%**, versus **36.80%** in the same-size random replay and **35.69%** in the full original-resolution workflow. Welsby-style CER moved from 9.22% to **8.72%**, versus 9.01% random and 8.07% full. A production run that sends only selected rows needs its own accuracy, cost and timing measurements. [Fixed positions and random replay](Kraken-Neon-hybrid-evidence.zip)

## Fresh Codex Bezae baseline and layout audit

The new Bezae cohort contains four previously unused photographed Greek sides, 81v–84v. Historical development selected projection for the separate Neon sheet replay before the new inputs were opened. The Parker and Houghton edition supplies 132 reviewed body lines and 143 full-page reference rows. The full page includes Greek headings and marginal material in the edition. The facing Latin is outside the Greek reference. The reference denominators are 4,419 NFC scalars for supplied lines and 4,734 for full pages, counting line breaks. [Cambridge Digital Library](https://cudl.lib.cam.ac.uk/view/MS-NN-00002-00041/1) · [Parker and Houghton edition](https://epapers.bham.ac.uk/id/eprint/2167/)

| Local workflow | Supplied-line strict CER | Full-page strict CER |
| --- | ---: | ---: |
| LeviathanText + stock NOMIKOS | 2,800 / 4,419 = 63.36% | 3,591 / 4,734 = 75.86% |
| eScriptorium + pinned Kraken GreekHTR NFD | 2,727 / 4,419 = 61.71% | 2,481 / 4,734 = 52.41% |
| eScriptorium + earlier Bezae-adapted Kraken | 465 / 4,419 = 10.52% | 1,220 / 4,734 = 25.77% |

The adapted checkpoint had already been frozen on other Greek sides and ran in the same pinned eScriptorium container. These were local runs with no API fee. On the unmarked photographs, eScriptorium's BLLA recovered all 132 reviewed body lines and emitted 242 total rows. LeviathanText projection matched 120 body lines and emitted 127 rows, including eight likely merged crops. The fixed Bezae frame retained all 132 BLLA body matches while excluding 31 detections. The same rule excluded zero detections on the two last pages, despite visible facing Latin. Both layout observations use frozen geometric matching and actual application order.

[Independent counts, exact model hashes and geometry evidence](Fresh-holdout-evidence.zip)

### Direct Google on fresh Bezae 81v–82v

The preselected first two Greek sides used the historical four-column projection sheets and the same direct Google model, prompt, and source-preserving validator as the paired Bezae development run. The supplied-line comparison covers 66 reviewed body lines. The automatic comparison retains each workflow's own layout and order. Both local baselines and the previously adapted Kraken checkpoint were scored on these exact two sides. [Source and comparison receipts](Fresh-holdout-evidence.zip)

| Workflow | Supplied-line strict CER, 2,119 scalars | Full-page strict CER, 2,291 scalars |
| --- | ---: | ---: |
| LeviathanText + Neon, raw | 2,094 / 2,119 = 98.82% | 2,188 / 2,291 = 95.50% |
| LeviathanText + Neon, lowercase only | 405 / 2,119 = 19.11% | 496 / 2,291 = 21.65% |
| LeviathanText + Neon, lowercase and validated word division | **89 / 2,119 = 4.20%** | **176 / 2,291 = 7.68%** |
| LeviathanText + stock NOMIKOS | 1,410 / 2,119 = 66.54% | 1,788 / 2,291 = 78.04% |
| eScriptorium + pinned Kraken | 1,348 / 2,119 = 63.61% | 1,077 / 2,291 = 47.01% |
| eScriptorium + earlier Bezae-adapted Kraken | 228 / 2,119 = 10.76% | 451 / 2,291 = 19.69% |

Word division saved 316 supplied-line edits and 320 full-page edits from the lowercase-only control. The edition draft made 275 fewer full-page edits than adapted Kraken on the same two sides. All four combined image and division requests returned valid line records and cost an estimated $0.324. [Exact paired counts and usage](Fresh-holdout-evidence.zip)

### How consistent was the direct comparison across pages?

On the initially released Bezae pair, the Neon edition draft had lower strict CER than either eScriptorium workflow on both pages and in both conditions. On Basel, Neon beat pinned Kraken on all four supplied-line sets and three of four automatic pages. Basel 280v was the exception, at 44.83% for Neon and 42.99% for pinned Kraken. The adapted Basel checkpoint had lower strict CER than Neon on every page in both conditions. Removing any one Basel page kept Neon’s aggregate full-page lead over pinned Kraken, with the margin ranging from 1.29 to 4.20 percentage points. [Per-folio counts and sensitivity](Fresh-holdout-evidence.zip)

### Completed direct Google comparison on Bezae 81v–84v

A later verified Google balance admitted the two remaining sides of the original four-side cohort. Both new sides used the frozen order, input sheets, model, and validator. The first pair’s results and receipts were retained. Supplied scoring counts 132 lines and 4,419 reference scalars. Full-page scoring counts 143 reference rows and 4,734 scalars. [Original cohort seal and exact counts](Fresh-holdout-evidence.zip)

| Workflow across the four sides | Supplied-line strict CER | Full-page strict CER |
| --- | ---: | ---: |
| LeviathanText + Neon, raw | 98.89% | 95.42% |
| LeviathanText + Neon, lowercase only | 19.10% | 20.91% |
| LeviathanText + Neon, lowercase and validated word division | **2.76%** | **5.45%** |
| LeviathanText + stock NOMIKOS | 63.36% | 75.86% |
| eScriptorium + pinned Kraken | 61.71% | 52.41% |
| eScriptorium + Bezae-adapted Kraken | 10.52% | 25.77% |

The Neon edition draft made 732 fewer full-page edits than the lowercase-only control and 962 fewer than adapted Kraken. It led both Kraken runs on all four sides in both conditions. The eight combined image-and-division requests cost an estimated $0.66. The exact score is tied to the Parker and Houghton reference policy for Greek case and word boundaries. [Scoring and direct Google usage](Fresh-holdout-evidence.zip)

### Basel pitch and breathing on the saved Neon drafts

On Basel 267r–268v, copying or clearing the selected combining marks from the adapted Kraken reading saved **1,217** strict edits across the earlier supplied and automatic conditions. Adding marks only where the recipient had none made no change. The transfer rule was frozen on those earlier sides and applied to Basel 279r–280v. It requires unambiguous adjacent equal Greek bases and changes only grave, acute, circumflex, smooth breathing, and rough breathing. The separate pitch-removal control omits those five marks from the Neon hypothesis. The fixed reference, strict scorer, base letters, punctuation, case, spaces, line breaks, and other marks are retained. [Frozen selection, transfer code and counts](Fresh-holdout-evidence.zip)

| Workflow on all four Basel sides | Supplied-line strict CER | Full-page strict CER |
| --- | ---: | ---: |
| Saved direct Neon draft | 33.39% | 38.38% |
| Frozen adapted-Kraken mark transfer | 12.86% | 33.48% |
| Remove five Greek pitch and breathing marks | 11.79% | 20.86% |
| eScriptorium + Basel-adapted Kraken | 8.62% | 12.46% |

The lower strict CER reflects a better match to the Welsby reference convention. This replay edits existing output to match that convention and leaves recognition of visible accents unmeasured. The full Welsby profile additionally changes punctuation and final sigma and is scored separately above. [Exact per-folio counts](Fresh-holdout-evidence.zip)

| Same two sides, 279r and 279v | Projection + Neon | Kraken BLLA + Neon |
| --- | ---: | ---: |
| Saved direct Neon draft | 34.51% | 35.65% |
| Frozen adapted-Kraken mark transfer | 31.40% | 15.57% |
| Remove five Greek pitch and breathing marks | 15.29% | 13.95% |

The matched layout comparison keeps both original automatic reading orders. The adapted Kraken donor and direct BLLA output share identical ordered geometry. With the same pitch-only removal, **Kraken layout + Neon scored 13.95%**, compared with **15.29%** for projection + Neon, **38.34%** for pinned Kraken, and **10.47%** for Basel-adapted Kraken. Both offline variants made zero hosted requests. The sealed Apple Silicon CLI also reproduced the separate full Welsby result on all 99 rows, with 239 edits over 3,153 reference characters (**7.58%**). [Two-side receipt and exact pairing](Fresh-holdout-evidence.zip)

### Using Kraken confidence to choose between the two drafts

On the 152 supplied Basel lines, the choice of which draft to use matters after applying the five-mark convention. The reference-selected better-of-two bound used normalized Neon on 41 lines and saved 99 strict edits against adapted Kraken alone (**8.62% to 6.94%**). The source-blind blank and text-extension rules selected adapted Kraken alone on the earlier pages. [Frozen fallback rules and exact counts](Fresh-holdout-evidence.zip)

A separate confidence rule used the mean character confidence saved by the pinned eScriptorium application. On the earlier 267r–268v pages, the selected cutoff of 0.95 saved two edits across ten replacements. On fresh Basel 279r–280v, the frozen rule used the normalized Neon draft below that cutoff where it contained at least eight Greek letters. It replaced **19 of 152 lines** and reduced strict CER from **8.62% to 8.03%**, saving 35 edits. Three sides improved and 279v added four edits. One side, 280v, accounted for 34 of the net edits saved. All results use the archived readings and the supplied geometry. [Native confidence, cutoff, and folio totals](Fresh-holdout-evidence.zip)

### Independent strict scoring and convention checks

The Apple Silicon release's scoring assembly recomputed the strict edit counts on 1,752 reference and prediction pairs. All 96 workflow, folio and input-scope groups agreed with the independent replay. A separate sensitivity check on the same pairs removes one category at a time from both strings. It tests Unicode case and sigma folding, decomposed combining marks, punctuation, and horizontal spaces. A fifth variant applies all four. All full-page variants retain line breaks. [Release scorer counts and convention protocol](Fresh-holdout-evidence.zip)

Removing only combining marks lowered full-page CER on Basel from 38.38% to **20.02%** for the Neon edition draft and from 12.46% to **11.56%** for adapted Kraken. Removing all four conventions gave 14.30% and 10.59%, respectively. On Bezae, the corresponding all-four full-page rates were 4.65% for the Neon edition draft and 20.03% for adapted Kraken. These variants change what counts as a reference character and rerun the alignment. Strict CER remains the primary comparison. [Per-page edit counts and denominators](Fresh-holdout-evidence.zip)

## Local recognition on the same Kraken layout

The installed LeviathanText CLI imported the actual eScriptorium BLLA polygons for both fresh cohorts. The matched-layout arms used exactly the same polygons and emitted order, with each application handling crop preprocessing. The adapted checkpoints were frozen on earlier pages. The test used four Bezae pages and four Basel pages with 4,734 and 6,027 reference scalars, respectively. These runs incurred no API fees. [CLI provenance and matched-geometry verification](Fresh-holdout-evidence.zip)

| Workflow | Bezae full-page strict CER | Basel full-page strict CER |
| --- | ---: | ---: |
| LeviathanText projection + stock NOMIKOS | 75.86% | 66.85% |
| Shared BLLA + stock NOMIKOS in LeviathanText | 72.33% | 43.87% |
| Shared BLLA + manuscript-adapted NOMIKOS in LeviathanText | 30.74% | 16.23% |
| Shared BLLA + pinned Kraken in eScriptorium | 52.41% | 41.16% |
| Shared BLLA + manuscript-adapted Kraken in eScriptorium | **25.77%** | **12.46%** |

On Bezae 81v–84v, the separate 90% right-edge replay retained 145 of 242 detections. Adapted NOMIKOS scored 24.29% and adapted Kraken scored 17.70% against the complete Greek reference. [Per-folio paired counts](Fresh-holdout-evidence.zip)

The earlier frozen mixed-manuscript learned detector also ran on all four Bezae sides and the separate 85v–86v pages. The same adapted Kraken read every detected rectangle using a baseline at 75% of its height. With the same recognizer, learned layout scored **18.84%** on 81v–84v and **25.19%** on 85v–86v. Unfiltered BLLA scored 25.77% and 31.04%, respectively. BLLA with the earlier 90% right-edge selection had the lowest strict CER on both sets, at **17.70% and 15.72%**. Each arm retained its layout’s own row order. [Paired counts, photo and detector pins](Fresh-holdout-evidence.zip)

### Observed automatic-page processing time

| Workflow | Basel 279r–280v, four pages | Bezae 81v–82v, two pages |
| --- | ---: | ---: |
| Installed LeviathanText + stock NOMIKOS | 3.49 s | 1.54 s |
| Pinned eScriptorium + Kraken | 89.10 s | 42.47 s |
| eScriptorium + manuscript-adapted Kraken | 85.22 s | 39.88 s |
| LeviathanText + direct Neon | 534.46 s | 83.51 s |

These sums describe the automatic condition on the listed pages. The local timers cover application page processing and recognition on the Mac. The Basel Neon timer begins with the prepared crop groups and includes its image and text-only passes. The Bezae timer covers each joint image and word-division request on a prepared contact sheet. The masked trial will measure staff time. [Timing receipts and stage definitions](Fresh-holdout-evidence.zip)

## Bezae target-leaf replay

The two Greek sides 85v–86v were sealed separately from the 81v–84v recognition trial. The 90% right-edge rule and a grayscale gutter detector were developed on older scans and frozen before release. The 90% rule removed 65 of 138 BLLA rows, including all 63 aligned to independently marked facing-side Latin ink. The old 95% rule removed zero rows. The grayscale gutter removed three rows, two aligned to facing ink. All three rules retained all 66 matched Greek body lines. [Geometry selection, holdout and image-role audit](Fresh-holdout-evidence.zip)

In a separate local CER replay, both eScriptorium recognizers used the same BLLA rows. Removing rows preserved the emitted order, recognition text, and the Greek edition's 2,068-character full-page reference. The installed LeviathanText CLI retained the same 37 and 36 rows when supplied those BLLA polygons and a right-edge fraction of 0.90. These trials incurred no API charges. [Local score receipt](Fresh-holdout-evidence.zip) · [Parker and Houghton edition](https://epapers.bham.ac.uk/id/eprint/2167/)

| eScriptorium workflow | Unfiltered | 95% right edge | 90% right edge |
| --- | ---: | ---: | ---: |
| Pinned Kraken GreekHTR NFD | 1,300 / 2,068 = 62.86% | 62.86% | **895 / 2,068 = 43.28%** |
| Previously Bezae-adapted Kraken | 642 / 2,068 = 31.04% | 31.04% | **325 / 2,068 = 15.72%** |

For the two evaluated scans, the 90% rule saved 405 pinned-recognizer edits and 317 adapted-recognizer edits. The right-edge parameter is opt-in. The measured cutoff applies to these scans. [Per-page counts and exact replay](Fresh-holdout-evidence.zip)

The projection detector already uses an adaptive ink-valley rule to split bands. On older Bezae pages, increasing the valley fraction from 0.15 to 0.20 recovered nine body assignments and reduced likely merges from 18 to 11. It added six unmatched bands and caused regressions on two pages. The archived gate stopped that candidate before any fresh trial. [Archived projection calibration](Fresh-holdout-evidence.zip)

## Sensitivity to individual folios

I recomputed the paired full-page CER after dropping each folio in turn. On Basel, the hybrid still led LeviathanText layout with Neon by **1.95–5.53 percentage points** and eScriptorium with Kraken by **3.36–4.07 points**. On Bezae, the hybrid still trailed LeviathanText layout with Neon by **4.63–7.28 points** and led eScriptorium with Kraken by **31.90–35.66 points**. Every comparison reused the remaining pages’ original denominators. The ranking held on all of these subsets of the same adjacent folios. [Per-folio scores and replay script](Kraken-Neon-hybrid-evidence.zip)

An exact paired resampling of whole folios gives a fuller view of page dependence. On Basel, the hybrid beat projection + Neon in **240 of 256** draws. The central 95% of sampled differences ran from 8.36 points in favor of the hybrid to 1.06 points in favor of projection. On Bezae, the hybrid beat projection in **one of 46,656** draws, which repeated 62v six times. It beat pinned eScriptorium in every draw for both manuscripts. These distributions describe the ten evaluated pages. Adjacent folios share a hand and capture conditions, and grouping nearby folios leaves two Basel and three Bezae units. [Exact distributions, adjacent-block calculation and replay](Kraken-Neon-hybrid-evidence.zip)

## Reading accuracy on assigned body rows

This diagnostic pairs each automatically detected row to at most one reviewed body line using only geometry. The scorer counts every unassigned body reference character as a deletion and omits unassigned automatic predictions. It uses the supplied-line reference scope and answers a different question from strict full-page CER. In particular, a single crop can contain text from more than one reference line.

| Witness | Body rows linked by projection | Body rows linked by Kraken | Projection + Neon CER | Kraken + Neon CER | Pinned eScriptorium + Kraken CER |
| --- | ---: | ---: | ---: | ---: | ---: |
| Bezae | 190 of 198 | 192 of 198 | 13.47% | **9.21%** | 43.73% |
| Basel GA 1 | 111 of 152 | 152 of 152 | 64.98% | **30.66%** | 33.46% |

On the subset linked by both layouts, Kraken + Neon also scored lower, with 7.03% versus 8.93% on 185 Bezae body lines and 30.30% versus 51.87% on 111 Basel body lines. On Bezae the full-page ranking favors the projection workflow. The body diagnostic removes headings, marginalia and other unmatched detections from the automatic output. [Fixed assignments and diagnostic scores](Kraken-Neon-hybrid-evidence.zip)

### Fresh automatic readings matched to reviewed body lines

The same geometric matching was applied to the fresh automatic output. It charges the full reference length for a missed body line and scores a matched crop against its single reviewed line. The common-line condition covers only the body lines assigned by both layouts. The primary full-page scores above compare joined output and reference order. [Frozen matches and independent scores](Fresh-holdout-evidence.zip)

| Fresh witness and workflow | All reviewed body lines | Lines assigned by both layouts |
| --- | ---: | ---: |
| Basel, LeviathanText + Neon | 86.44% | 77.79% |
| Basel, LeviathanText + stock NOMIKOS | 75.20% | 59.36% |
| Basel, eScriptorium + pinned Kraken | 34.56% | 35.20% |
| Basel, eScriptorium + adapted Kraken | **7.65%** | **7.41%** |
| Bezae 81v–82v, LeviathanText + Neon | 17.65% | **13.61%** |
| Bezae 81v–82v, LeviathanText + stock NOMIKOS | 83.86% | 83.07% |
| Bezae 81v–82v, eScriptorium + pinned Kraken | 43.32% | 43.07% |
| Bezae 81v–82v, eScriptorium + adapted Kraken | **16.14%** | 15.64% |

The Basel projection missed 58 supplied body rows representing 2,291 reference characters, leaving 94 lines assigned by both layouts. The Bezae pair lost four body rows representing 99 characters, leaving 62 common assignments. A merged crop can preserve adjacent words and still increase the single-line error count when those words are assigned to one physical row. This accounts for part of the contrast between body-line and full-page scores and matters for export of aligned transcriptions. [Per-folio assignments and merge counts](Fresh-holdout-evidence.zip)

## Page geometry

| Witness | Workflow | Original full page | Page or body region | Region plus second rule |
| --- | --- | ---: | ---: | ---: |
| Bezae | Kraken layout + Neon edition draft | 14.12% | 10.15% | 9.20% |
| Bezae | eScriptorium + Kraken | 47.60% | 43.89% | 43.23% |
| Basel GA 1 | Kraken layout + Neon edition draft | 36.03% | 31.41% | 29.89% |
| Basel GA 1 | eScriptorium + Kraken | 39.70% | 34.17% | 32.64% |

On Bezae folios 60v–65v, the first rule removes detections that start at or beyond 95% of the image width, where the facing Latin page can appear. The second moves detections in the top 12% ahead of the other rows. The two rules retained all previously matched Greek body detections. On six pages with 6,662 reference characters, the hybrid dropped from 941 to 613 edits. The earlier LeviathanText projection and Neon draft still had the lowest strict page CER, **8.18%**. The Bezae page rules were selected on separate development folios before verifying their effect on the holdout. [Primary hybrid evidence](Kraken-Neon-hybrid-evidence.zip)

On Basel folios 267r–268v, the first rule selects the continuous biblical body column. The second removes red-ink rubric detections from that column. Welsby’s reference covers the biblical body, so these rules can lower error by excluding material beyond the edition’s scope. On four pages with 6,090 reference characters, the hybrid dropped from 2,194 to 1,913 edits with the body rule and to 1,820 after rubric filtering. The Basel rules were developed after inspecting these pages. An independent Basel set is needed to test their transfer. [Family 1 edition](https://itseeweb.cal.bham.ac.uk/iohannes/family1/)

## Basel edition formatting

Welsby’s transcription policy represents all sigmas as σ and omits the manuscript’s accents, breathings and punctuation. The formatter applies those rules to the saved predictions and preserves other marks, including overlines, diaereses and iota subscripts. The supplied-line denominator is 5,942 characters and the full-page denominator is 6,090. [Welsby, transcription method, note 14](https://etheses.bham.ac.uk/id/eprint/3338/1/Welsby12PhD.pdf#page=14)

| Workflow | Supplied lines, strict | Supplied lines, Welsby style | Full page, strict | Full page, Welsby style |
| --- | ---: | ---: | ---: | ---: |
| LeviathanText layout + Neon edition draft | 30.61% | 3.90% | 39.87% | 16.08% |
| eScriptorium + Kraken | 41.15% | 18.04% | 39.70% | 15.19% |
| LeviathanText + NOMIKOS | 34.06% | 12.42% | 61.69% | 52.53% |
| Kraken layout + Neon edition draft | — | — | 36.03% | 9.47% |

Combining the Basel body region, rubric filter and Welsby formatter gave **3.56%** for the hybrid and **8.28%** for eScriptorium with Kraken. These post-holdout exploratory results measure conformity to this published edition. [Held-out references and original predictions](Greek-NT-held-out-evidence.zip)

LeviathanText provides an opt-in CLI profile for this presentation. [Welsby edition profile](../../../README.md#welsbys-edition-of-john)

```bash
leviathan image edition-draft raw.json welsby-draft.json --edition-profile welsby-john
```

### Formatting sensitivity on both manuscripts

The archived full pages were scored under all 16 combinations of symmetric lowercasing, Greek accent and breathing removal, punctuation removal and horizontal space removal. Each transformation applied to both the reference and each saved prediction. The comparison retains line breaks, sigma forms, overlines, diaereses and iota subscripts. The strict column remains the primary result.

| Manuscript | Workflow | Strict edits / reference scalars | Edits / reference scalars after all four changes |
| --- | --- | ---: | ---: |
| Basel | Projection + Neon | 2,428 / 6,090 | 979 / 5,093 |
| Basel | Kraken layout + Neon | 2,194 / 6,090 | 669 / 5,093 |
| Basel | eScriptorium + pinned Kraken | 2,418 / 6,090 | 942 / 5,093 |
| Basel | eScriptorium + adapted Kraken | 660 / 6,090 | 498 / 5,093 |
| Bezae | Projection + Neon | 545 / 6,662 | 470 / 5,697 |
| Bezae | Kraken layout + Neon | 941 / 6,662 | 830 / 5,697 |
| Bezae | eScriptorium + pinned Kraken | 3,171 / 6,662 | 2,313 / 5,697 |
| Bezae | eScriptorium + adapted Kraken | 1,717 / 6,662 | 1,215 / 5,697 |

The fully transformed rankings matched the strict rankings within each witness. Accent and breathing removal contributed the largest edit-count reduction for the two Basel Neon workflows and pinned Kraken when transformation effects were averaged across orders. Horizontal spacing contributed the largest reduction for both adapted Kraken runs and the pinned Bezae run. The two Bezae Neon drafts had fewer edits and slightly higher CER because the transformed denominator was smaller. [Exact transformations, 640 independently verified counts and attribution replay](Kraken-Neon-hybrid-evidence.zip)

## Bezae sigma formatting

A separate replay converted Greek lunate sigma (ϲ or Ϲ) to standard or final sigma in Greek words. The development selection favored the narrower rule when a second candidate that also handled ASCII C tied. On the holdout, the rule improved LeviathanText’s projection-based draft. The Kraken-layout Neon draft contained ASCII c and received zero replacements under the Greek-only rule. [Unicode Greek and Coptic chart](https://www.unicode.org/Public/UCD/latest/charts/nameslist/0370/)

| Workflow | Full page, strict | Full page, Greek lunate-sigma style |
| --- | ---: | ---: |
| LeviathanText layout + Neon edition draft | 8.18% | 7.02% |
| Kraken layout + Neon edition draft | 14.12% | 14.12% |
| eScriptorium + Kraken | 47.60% | 47.60% |

### Sigma profiles on the complete development set

The eight completed Google API development outputs support selecting a profile separately for each layout. A Greek-lunate rule gave the lowest development CER for the projection workflow at 5.14%. Allowing Latin `c` as sigma inside otherwise Greek words gave the lowest development CER for the hybrid at 11.17%. The profiles were frozen before scoring their effect on the original six held-out folios.

| Workflow on Bezae 60v–65v | Original full-page CER | Full-page CER with selected sigma profile |
| --- | ---: | ---: |
| LeviathanText projection + Neon | 8.18% | **7.02%** |
| Kraken layout + Neon | 14.12% | 13.10% |
| Kraken layout + Neon with the earlier target-leaf and header rules | 9.20% | 8.18% |

The combined 8.18% ties the original projection result at 545 edits over 6,662 characters. Projection with its own sigma profile remains ahead by 77 edits. LeviathanText exposes the two optional lowercase draft profiles and records the selected profile alongside the unmodified OCR and word-boundary offsets. The CLI replay reproduced all 822 archived readings after applying the selected rule. [CLI profiles](../../../README.md#codex-bezae-sigma-drafts) · [Development selection, composition and replay](Kraken-Neon-hybrid-evidence.zip)

## Neon word division on local OCR

Gemini 4 Neon received both local systems’ saved text for each folio and condition in Google AI Studio. LeviathanText accepted proposed spaces when reversing the insertions recovered the source exactly. The same OCR boxes and emitted row order entered all three variants.

| Witness | Condition | OCR source | Folios | Reference characters | Raw CER | Lowercase CER | With Neon spaces |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: |
| Bezae | Supplied lines | eScriptorium + Kraken | 4/6 | 4,174 | 73.77% | 73.72% | 73.31% |
| Bezae | Supplied lines | LeviathanText + NOMIKOS | 4/6 | 4,174 | 76.31% | 75.63% | 73.26% |
| Bezae | Full pages | eScriptorium + Kraken | 4/6 | 4,398 | 45.93% | 45.88% | 43.13% |
| Bezae | Full pages | LeviathanText + NOMIKOS | 4/6 | 4,398 | 81.15% | 78.22% | 77.42% |
| Basel GA 1 | Supplied lines | eScriptorium + Kraken | 3/4 | 4,379 | 40.49% | 40.51% | 39.71% |
| Basel GA 1 | Supplied lines | LeviathanText + NOMIKOS | 3/4 | 4,379 | 33.36% | 33.30% | 31.49% |
| Basel GA 1 | Full pages | eScriptorium + Kraken | 2/4 | 3,014 | 40.61% | 40.61% | 39.68% |
| Basel GA 1 | Full pages | LeviathanText + NOMIKOS | 2/4 | 3,014 | 65.33% | 64.27% | 61.58% |

Studio completed 13 of 20 folio-and-condition requests before its quota blocked the others. Each row uses the same completed folios for its raw, lowercase and Neon-assisted variants.

The validator rejected 11 proposed readings that could not be reproduced with spaces alone. Studio displayed 114,030 tokens across 13 accepted requests, each covering both local OCR outputs for a folio and condition. These totals describe provider usage. Actual charges and comparable wall-clock timings were unavailable.

### Completed coverage with the direct Google API

The seven pending conditions were completed through Google’s Gemini API using the installed LeviathanText command. It submitted each local recognizer’s own strings in batches of at most nine and applied the same space-only validation. The Studio trial had submitted both recognizers in a single prompt per folio and condition. The combined table gives full coverage of the original conditions. It combines the two request formats, whose effect was not isolated.

| Witness | Condition | Local reader | Studio + direct folios | Reference characters | Raw CER | Lowercase CER | With Neon spaces |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Bezae | Supplied lines | eScriptorium + Kraken | 4 + 2 | 6,126 | 74.75% | 74.70% | 74.40% |
| Bezae | Supplied lines | LeviathanText + NOMIKOS | 4 + 2 | 6,126 | 78.03% | 77.29% | 75.68% |
| Bezae | Full pages | eScriptorium + Kraken | 4 + 2 | 6,662 | 47.60% | 47.55% | 45.06% |
| Bezae | Full pages | LeviathanText + NOMIKOS | 4 + 2 | 6,662 | 82.93% | 80.17% | 79.65% |
| Basel GA 1 | Supplied lines | eScriptorium + Kraken | 3 + 1 | 5,942 | 41.15% | 41.16% | 40.27% |
| Basel GA 1 | Supplied lines | LeviathanText + NOMIKOS | 3 + 1 | 5,942 | 34.06% | 34.00% | 32.33% |
| Basel GA 1 | Full pages | eScriptorium + Kraken | 2 + 2 | 6,090 | 39.70% | 39.70% | 38.87% |
| Basel GA 1 | Full pages | LeviathanText + NOMIKOS | 2 + 2 | 6,090 | 61.69% | 60.62% | 58.52% |

Google reported 110,812 input, 15,446 generated and 77,572 thinking tokens across 65 calls. Standard rates give an estimated **$1.73** for the seven added pairs, covering both local recognizers. Provider call timings totaled 803.1 seconds in serial. Only the direct API batches have this usage breakdown. [Google Gemini 4 Neon pricing](https://aistudio.google.com/docs/pricing#gemini-4-neon) · [Direct and Studio scores by folio](Kraken-Neon-hybrid-evidence.zip)

## Offline word division

A local segmenter used 38,628 word forms from Ancient Greek Perseus (r2.17, CC BY-NC-SA 2.5). The settings were selected on the separate Bezae 37v–40v development folios. The segmenter inserted spaces into already recognized Neon text without another hosted request. [Universal Dependencies Greek Perseus](https://universaldependencies.org/treebanks/grc_perseus/index.html)

| Witness | Input | Reference characters | Lowercase CER | Offline word division |
| --- | --- | ---: | ---: | ---: |
| Bezae | Neon on supplied lines | 6,126 | 19.54% | 14.38% |
| Bezae | Neon with LeviathanText layout | 6,662 | 22.50% | 17.95% |
| Bezae | Neon with Kraken layout | 6,662 | 28.46% | 23.61% |
| Basel GA 1 | Neon on supplied lines | 5,942 | 40.74% | 38.03% |
| Basel GA 1 | Neon with LeviathanText layout | 6,090 | 48.18% | 46.29% |
| Basel GA 1 | Neon with Kraken layout | 6,090 | 44.94% | 42.87% |

A follow-up expanded the lexicon using one edition per work from seven nonbiblical authors in Perseus’s Canonical Greek Literature. It selected corpus weights and spacing rules on the same four development pages. On the original holdout, full-page offline word division then scored 15.22% with LeviathanText’s layout and 20.89% with Kraken’s layout on Bezae, and 43.99% and 40.34% respectively on Basel. This remains a retrospective research result and can be reproduced without a hosted word-division call. The pinned source manifests and noncommercial terms for the original treebank are included in the archive. [Canonical Greek Literature](https://github.com/PerseusDL/canonical-greekLit) · [Hybrid evidence](Kraken-Neon-hybrid-evidence.zip)

The expanded offline segmenter increased strict CER on all eight matched local-reader variants (two manuscripts, two input conditions and two local readers). Its tuning used cleaner Neon outputs. The local-reader replay supports using its draft only when the source recognizer and input style have been evaluated. [Offline local-reader controls](Kraken-Neon-hybrid-evidence.zip)

A follow-up added word frequencies and adjacent-word statistics from six books in Swete’s Septuagint. The selection used the earlier Bezae development folios, and the study inputs contained no New Testament transcriptions. On the original test pages the added statistics lowered full-page CER by another 0.73 percentage points for the hybrid and 0.70 points for LeviathanText layout on Bezae. On Basel, the reductions were 0.42 and 0.41 points respectively. The spacing pass used no hosted requests and preserved each source character. [Swete digitization and attribution](https://github.com/nathans/lxx-swete/tree/26bad3eb42bba98471d154c954e36a6f30a0279d)

| Witness | Layout for Neon | Previous offline spacing | Offline spacing with Swete | Hosted Neon spacing |
| --- | --- | ---: | ---: | ---: |
| Bezae | Kraken | 20.89% | 20.16% | 14.12% |
| Bezae | LeviathanText | 15.22% | 14.52% | 8.18% |
| Basel GA 1 | Kraken | 40.34% | 39.92% | 36.03% |
| Basel GA 1 | LeviathanText | 43.99% | 43.58% | 39.87% |

The offline pass increased CER on all eight local-reader conditions compared with their lowercase outputs. This experiment is scoped to saved Neon readings. The archive includes the source hashes and results from a chapter-level parsing trial and the verified verse-level trial, which produced the same Neon test scores. [Offline replay scripts and controls](Kraken-Neon-hybrid-evidence.zip)

### Supervised offline word division from disjoint folios

A local character-context classifier was fitted separately for Bezae and Basel using the same disjoint partitions as the manuscript-specific Kraken trials. Calibration reconstructed spaces on separate, clean edition lines. The calibration folios had no saved Neon OCR, so that stage did not model recognition substitutions.

| Witness and input | Lowercase only | Supervised offline | Saved Neon word division |
| --- | ---: | ---: | ---: |
| Bezae supplied lines | 19.54% | 11.39% | 4.00% |
| Bezae, LeviathanText layout | 22.50% | 14.80% | 8.18% |
| Bezae, Kraken layout | 28.46% | 20.64% | 14.12% |
| Basel supplied lines | 40.74% | 34.47% | 30.61% |
| Basel, LeviathanText layout | 48.18% | 43.09% | 39.87% |
| Basel, Kraken layout | 44.94% | 39.11% | 36.03% |

The classifier improved the aggregate over lowercase alone in all six cases without a hosted call. Three Basel folio results worsened. Saved Neon word division had lower CER on all 30 folio-and-input comparisons. The audit verified 3,786 inserted spaces across 1,197 input rows, with exact source text and geometry preserved. [Frozen protocol, audit and replay code](Kraken-Neon-hybrid-evidence.zip)

## Transfer to eight fresh pages

The geometry rules were frozen before scoring four new Bezae pages and four new Basel pages. This transfer check used local eScriptorium and Kraken output. Bezae rule 1 frames the target verso and rule 2 puts top-band detections first. Basel rule 1 selects the body column and rule 2 filters red rubric detections.

| Fresh pages | Reference characters | Original full page | Geometry rule 1 | Geometry rules 1 and 2 |
| --- | ---: | ---: | ---: | ---: |
| Bezae 68v–71v | 4,377 | 50.35% | 48.18% | 47.59% |
| Basel 269r–270v | 5,985 | 39.88% | 37.21% | 35.09% |
| Basel 269r–270v, Welsby style | 5,985 | 13.68% | 11.28% | 9.37% |

The Bezae rules retained all 124 matched body detections. The Basel rules retained 149 of 152. On 270v, body grouping lost two biblical detections and the red filter removed one crop containing both black text and red writing. The red signal can flag mixed crops for visual review. Automatic color exclusion remains an exploratory analysis. [Bezae scholarly edition](https://epapers.bham.ac.uk/id/eprint/2167/) · [Family 1 scholarly edition](https://itseeweb.cal.bham.ac.uk/iohannes/family1/)

## Learned line detection and red-ink review

A separate local pilot trained LeviathanText’s patch-row detector on the earlier annotated pages. Its threshold was selected on its own development split. It matched 124 of 132 reviewed body lines on the four new Bezae pages and 120 of 152 on four further Basel pages (271r–272v), compared with 106 and 92 for the projection detector. Kraken matched 124 and 152. The learned detector emitted 124 and 120 rows, compared with 195 and 209 for Kraken. These are geometry counts. Headings and marginal writing can be among the unmatched detections. [Evidence and training split](Kraken-Neon-hybrid-evidence.zip)

A separate Basel red-ink review cue flagged 94 of 593 crops across 12 pages. Only 57 flags survived all tested color and brightness changes. One flagged crop contained black biblical text together with red writing. The cue evidence preserves every line and records its box, pigment fraction and flags for inspection. [Cue audit](Kraken-Neon-hybrid-evidence.zip)

### Review cue for detections outside the Basel body frame

A frozen geometry cue asks the editor to review a detection whose entire box clears a guarded body frame. Training used 269r–272v, then the fixed rule ran on 273r–276v and 277r–278v. On the four untouched sides 277r–278v, 21 of 30 detections clear of the expanded reference body were flagged. All 152 assigned body rows stayed unflagged. The earlier body-column plus red-ink rules would have flagged eight crops with possible body overlap and three assigned body rows. The cue also left the mixed red and black body crop on 270v unflagged.

Across both disjoint checks, the cue flagged 94 of 123 boxes clear of the expanded body and left all 456 assigned body rows unflagged. Some aligned rubrics and marginal notes close to the body remain unflagged. This is a review prompt studied on one manuscript. [Freeze, per-folio scores and source audit](Kraken-Neon-hybrid-evidence.zip)

Transfer of the identical cue exposed its limits. It abstained on all four GA 1582 pages, which had fewer than its 28-detection minimum. On Bezae the cue flagged five rows that touched reviewed body boxes, all on damaged folio 64v. One of those rows matched the last biblical line. The Basel cue therefore remains specific to the tested Basel layout. [Cross-witness audit and standalone geometry replay](Kraken-Neon-hybrid-evidence.zip)

### Layout resolution and missed-line recovery

The next experiment held the training pages and seed constant and varied the image height for the row detector. The 384-pixel and 768-pixel models tied at 98.68% development F1, so the 384-pixel model advanced to four fresh pages. On folio 273v it returned only one body line, compared with 29 matched by the 256-pixel model. Kraken matched all 38 available body lines on that folio.

A separate recovery rule chose the larger detector when it produced up to 35% more rows and its row spacing was regular, then filled single-line gaps only when lower-threshold image detections supported the expected position. The rule was fixed on earlier pages before testing another four folios. The table gives matched body lines out of 152, followed by the total detections in parentheses.

| Fresh Basel pages | Projection | 256-pixel model | 384-pixel model | Gap recovery | Kraken BLLA |
| --- | ---: | ---: | ---: | ---: | ---: |
| 273r–274v | 102 (120) | 122 (125) | 109 (110) | — | 152 (211) |
| 275r–276v | 94 (118) | 104 (104) | 119 (120) | 113 (114) | 152 (199) |

Recovery matched nine more body lines than the 256-pixel model on 275r–276v. The 384-pixel detector matched six more than recovery. Kraken covered every reference line on both groups and produced additional regions that can include rubrics or marginalia. These counts measure layout coverage. Recognition CER would require a separate run on the resulting crops. [Source manifests, replay code and boxes](Kraken-Neon-hybrid-evidence.zip)

### Transfer to a different manuscript

The same frozen models and gap rule were tested on four sides of GA 1582 (Vatopedi 949), 226r–227v, a different minuscule hand photographed on monochrome microfilm. The four single-side images were cropped from archival spreads while retaining margins and the native pixel grid. Basel was the only source of training labels for these learned detectors. The external protocol fixed each method before the four pages were prepared. [Library of Congress microfilm](https://www.loc.gov/item/00271052406-ma/) · [Welsby’s Family 1 edition](https://itseeweb.cal.bham.ac.uk/iohannes/family1/)

| Detector on GA 1582 | Matched body lines | All detections |
| --- | ---: | ---: |
| Projection | 74 of 80 | 82 |
| 256-pixel learned model | 16 of 80 | 57 |
| 384-pixel learned model | 79 of 80 | 82 |
| Gap recovery | 47 of 80 | 67 |
| Kraken BLLA | 80 of 80 | 89 |

The larger row model matched five more body lines than projection with the same total detections. Kraken found all the body lines and returned seven additional regions compared with the larger model. The low-resolution model and the Basel-selected combination lost many body rows in this transfer. These counts concern geometry on a new witness and capture type. [Frozen protocol and geometry scores](Kraken-Neon-hybrid-evidence.zip)

### The same recognizer on three fresh Basel layouts

The frozen 384-pixel detector also ran at its earlier threshold of 0.85 on Basel 279r–280v. The pinned eScriptorium application used the same Basel-adapted Kraken checkpoint on these rectangles, on the saved LeviathanText projection rectangles, and on native BLLA geometry. The two rectangular layouts used a horizontal baseline at 75% of rectangle height. Each kept all emitted rows in the detector’s order. [Model pins, geometry and full-page edit counts](Fresh-holdout-evidence.zip)

| Layout with the same adapted local recognizer | Reviewed body lines matched | Total detections | Full-page strict CER |
| --- | ---: | ---: | ---: |
| LeviathanText projection | 94/152 | 110 | 65.21% |
| LeviathanText learned layout at 384 pixels | 127/152 | 130 | 24.76% |
| Kraken BLLA | 152/152 | 208 | **12.46%** |

The learned layout produced fewer errors than BLLA on 280r and 280v and more on 279r and 279v. It emitted 38 and 37 lines on the two wins and 27 and 28 on the other pages. This difference motivates a separate, fixed count gate on later pages. [Per-folio results](Fresh-holdout-evidence.zip)

### Prospective check on Basel 281r–282v

Before opening the four later sides, the count gate was fixed to select the learned layout when it returned 36 to 40 rows and BLLA otherwise. The official NTVMR photographs were aligned to the Welsby edition using the indexed passages and visible boundary lines. Two independent extractions from the edition agreed on all 152 body lines. Full-page scoring counts 5,891 NFC characters including line breaks. Both layouts were run with the same adapted Kraken checkpoint, with reference text kept out of the application runs. [Basel catalogue](https://www.e-codices.unifr.ch/en/searchresult/list/one/ubb/AN-IV-0002) · [Welsby edition](https://itseeweb.cal.bham.ac.uk/iohannes/family1/) · [Frozen gate, source pins and results](Fresh-holdout-evidence.zip)

| Layout with adapted Kraken | Strict full-page edits | Strict CER |
| --- | ---: | ---: |
| Always learned | 1,393 / 5,891 | 23.65% |
| Frozen count gate | 695 / 5,891 | 11.80% |
| Always BLLA | **600 / 5,891** | **10.19%** |

The gate selected the 36- and 38-row learned layouts on 281r and 281v. The learned layout made 73 and 22 more edits than BLLA on those two sides. BLLA led on all four prospective pages. The count gate therefore did not pass this test for the automatic workflow. [Exact per-folio counts and recognition receipts](Fresh-holdout-evidence.zip)

## Training Kraken on earlier Basel pages

The direct Kraken 7.2 pilot fine-tuned the GreekHTR NFD recognizer for two CPU epochs on 304 Basel reference lines from folios 267r–270v. The validation split was folios 271r–272v. The checkpoint was frozen before recognition on four later folios, 275r–276v. Both direct recognizers used the same label-free line geometry. The automatic comparison used identical, unfiltered BLLA detections in the order returned by eScriptorium with Kraken 7.1.1. This comparison uses later folios from the same manuscript. The primary Neon trial used 267r–268v. [GreekHTR model and terms](https://zenodo.org/records/15837901) · [Welsby’s Family 1 edition](https://itseeweb.cal.bham.ac.uk/iohannes/family1/)

| Test on Basel 275r–276v | Reference characters | Pinned Kraken | Fine-tuned Kraken | Pinned eScriptorium + Kraken |
| --- | ---: | ---: | ---: | ---: |
| Supplied lines, strict | 5,796 | 41.20% | **7.90%** | — |
| Full page, strict | 5,944 | 39.96% | **10.45%** | 39.94% |
| Supplied lines, Welsby style | 5,796 | 17.44% | **7.87%** | — |
| Full page, Welsby style | 5,944 | 14.25% | **9.83%** | 14.23% |

The fine-tuned recognizer improved strict edit distance on all 152 supplied lines. On full pages the unmodified direct recognizer matched eScriptorium’s base output exactly on 198 of 199 detected rows. The two CPU epochs took 418 seconds on the test Mac. The experiment used no hosted model calls. These scores show the effect of adapting to one manuscript and its editorial conventions. The archive includes the training protocol, model digest and per-folio counts. The weights remain local with the source material. [Adaptation receipts and replay code](Kraken-Neon-hybrid-evidence.zip)

### Direct comparison on the original Basel test pages

A second checkpoint used only 273r–276v for training and 269r–270v for validation. Neither stage read the four original evaluation scans, 267r–268v, or their labels. The two CPU epochs took 392 seconds on the Mac. The selected checkpoint processed the 152 supplied lines in 11.08 seconds and the saved 192 automatic BLLA crops in 8.69 seconds. These are direct recognition timings after layout. [Frozen training and inference receipts](Kraken-Neon-hybrid-evidence.zip)

| Workflow on Basel 267r–268v | Supplied lines, strict | Full page, strict | Supplied lines, Welsby style | Full page, Welsby style |
| --- | ---: | ---: | ---: | ---: |
| LeviathanText layout + Neon edition draft | 30.61% | 39.87% | **3.90%** | 16.08% |
| Kraken BLLA + Neon edition draft | — | 36.03% | — | **9.47%** |
| eScriptorium + pinned Kraken | 41.15% | 39.70% | 18.04% | 15.19% |
| eScriptorium + fine-tuned Kraken | **5.54%** | **10.84%** | 5.52% | 10.51% |

On full pages, the fine-tuned local recognizer used the exact same BLLA detections and unfiltered row order as the hybrid. It led the strict comparison by 25.19 percentage points. After applying the same Welsby profile to both workflows, the hybrid led by 1.04 points. The fine-tuned system used 304 manually labeled lines from the same manuscript and 152 validation lines. The Neon system used no manuscript-specific fine-tuning. Running the checkpoint in the pinned eScriptorium application matched all 344 adapted reading rows after NFC normalization. Its summed times were 44.91 seconds for supplied-line import and recognition and 85.41 seconds for automatic layout and recognition. [Paired same-page scores and application replay](Kraken-Neon-hybrid-evidence.zip)

### Direct comparison on the original Bezae test pages

A separate Bezae checkpoint trained on 198 supplied lines from 37v–40v and 68v–69v. It used 66 validation lines from 70v–71v. The two CPU epochs took 288 seconds. The six original evaluation folios, 60v–65v, entered inference and scoring only after the checkpoint was frozen. [Training split and per-folio data](Kraken-Neon-hybrid-evidence.zip)

| Workflow on Bezae 60v–65v | Supplied lines, strict | Full page, strict |
| --- | ---: | ---: |
| LeviathanText layout + Neon edition draft | **4.00%** | **8.18%** |
| Kraken BLLA + Neon edition draft | — | 14.12% |
| eScriptorium + pinned Kraken | 74.75% | 47.60% |
| eScriptorium + fine-tuned Kraken | 17.14% | 25.77% |

Fine-tuning reduced strict eScriptorium CER by 57.61 percentage points on supplied lines and 21.83 points on full pages. Neon led all strict configurations on the same Bezae images. The hybrid and adapted local automatic runs both retained the 329 BLLA detections, including headings and marginal content. The actual container replay took 74.69 seconds for supplied-line import and recognition and 137.05 seconds for automatic layout and recognition. The direct Kraken 7.2 replay differed by one NFC scalar on the 198 supplied lines and matched all 329 automatic rows. [Paired Bezae scores](Kraken-Neon-hybrid-evidence.zip)

### How many labeled sides helped Kraken

A controlled CPU pilot retrained the same pinned starting recognizer with one, two or four labeled sides from the existing disjoint training pools. Each size used two nested page selections per manuscript. The validation sets and original holdout inputs were fixed. The automatic results kept the same unfiltered BLLA rows. All scores below use strict Unicode-scalar CER.

| Labeled training sides | Basel supplied lines | Basel full pages | Bezae supplied lines | Bezae full pages |
| --- | ---: | ---: | ---: | ---: |
| Pinned checkpoint | 41.16% | 39.70% | 74.75% | 47.60% |
| 1 | 12.71–12.87% | 21.43–22.12% | 32.53–32.55% | 33.40–35.11% |
| 2 | 9.34–9.47% | 16.86–17.06% | 23.67–23.91% | 30.08–30.20% |
| 4 | 6.65–7.30% | 13.22–13.60% | 17.96–18.27% | 26.46–26.51% |
| Full pool (8 Basel, 6 Bezae) | 5.54% | 10.84% | 17.12% | 25.77% |

The full-pool line result for Bezae here is the direct pinned Kraken 7.2 replay. The application replay reported 17.14%. The two four-side Bezae selections share two folios because its training pool has six. These are observed ranges across the two page selections. The fitting times ranged from 65 to 119 seconds for one side and 191 to 248 seconds for four, excluding staff transcription time. [Frozen selections, fit times and per-folio edit counts](Kraken-Neon-hybrid-evidence.zip)

### Matched labeling budgets for LeviathanText + NOMIKOS

The same twelve training-side selections and disjoint validation sets were used to fit NOMIKOS for two epochs. The existing Calamari fine-tuning recipe and each subset’s training-only character inventory determined its private checkpoint. The actual LeviathanText CLI recognized all 5,226 crops across the matched runs.

| Labeled training sides | Basel supplied lines | Basel full pages | Bezae supplied lines | Bezae full pages |
| --- | ---: | ---: | ---: | ---: |
| 1 | 14.07–14.15% | 19.54–19.70% | 49.43–53.54% | 48.44–51.19% |
| 2 | 10.50–11.48% | 16.62–17.36% | 37.86–41.38% | 41.31–42.45% |
| 4 | 8.97–9.04% | 14.68–14.70% | 28.96–29.82% | 35.26–35.36% |
| Full pool (8 Basel, 6 Bezae) | 7.27% | 13.37% | 25.86% | 31.51% |

With one labeled Basel side, adapted NOMIKOS beat adapted Kraken on both full-page tracks by 1.89 and 2.41 points. The two-side full-page tracks split evenly. Kraken led both four-side tracks, every matched supplied-line comparison and all Bezae full-page tracks. The NOMIKOS fit took 12–20 seconds for one side and 50–67 seconds for four before export and OCR. The engines retained their own starting weights, training recipes and CPU thread settings. [Paired subset receipts and fit verification](Kraken-Neon-hybrid-evidence.zip)

### LeviathanText’s native CTC model trained from scratch

LeviathanText’s TorchSharp trainer used the same 304 Basel training lines and 152 validation lines. Four initial short runs returned only blank characters at epoch 16. A separate validation grid allowed up to 200 epochs and selected a luminance-preprocessed model at epoch 197, with **21.33%** strict validation CER.

On the original Basel holdout, the frozen model scored **19.91%** on 152 supplied lines and **25.07%** on full pages with all 192 Kraken detections. The same Basel training pool gave adapted Kraken 5.54% and 10.84%, respectively. The independent replay reproduced every native supplied-line edit count. The selected CTC run took 298 seconds on the Mac’s CPU. [Validation history, checkpoint hashes and independent scoring](Kraken-Neon-hybrid-evidence.zip)

The next grid held the training split fixed and tried three raster heights with fourfold width reduction, two seeds per configuration, and up to 500 epochs. Source validation selected a 48-pixel, 128-hidden-unit model before any new test inference. It scored **17.06%** on the 152 validation lines. This grid changes model capacity, preprocessing resolution and training duration together.

| Evaluation witness | Supplied strict CER, previous → selected | Full-page strict CER, previous → selected |
| --- | ---: | ---: |
| Original Basel | 19.91% → **17.08%** | 25.07% → **21.84%** |
| GA 2372 | 43.82% → **40.59%** | 42.60% → **38.38%** |
| GA 1210 | 59.31% → **57.63%** | 64.26% → **62.01%** |

The selected model improved on the previous native model on all three witnesses. Its Basel full-page CER remained higher than adapted Kraken and adapted NOMIKOS. Every page kept the same supplied geometry or unfiltered BLLA rows. [Fitting grid, selection and transfer ledger](Kraken-Neon-hybrid-evidence.zip)

An initialization check transferred the earlier native P01 model’s shared features and output classes into a model fitted on the same Basel labels. Its best strict validation CER was **30.46%**, compared with **37.57%** from scratch at the same 16-pixel architecture and expanded codec. The 48-pixel native model remained ahead at 17.06% validation CER. The P01 study stopped at its predefined source-validation gate. [Matched initialization and checkpoint receipts](Kraken-Neon-hybrid-evidence.zip)

Replaying the same Bezae target-leaf and header-order rules on the adapted local output lowered its page CER from 25.77% to 22.22%. On the original Basel pages, retaining the body column lowered adapted eScriptorium CER from 10.84% to 6.93%, or 5.75% after the red-ink exclusion. In Welsby style the two Basel rules yielded 5.42% for adapted eScriptorium and 3.56% for the hybrid. All rows and edits from the unfiltered comparison remain in the main table. [Region and formatting replay receipts](Kraken-Neon-hybrid-evidence.zip)

### Unseen manuscript recognition

The Basel checkpoint evaluated on 267r–268v was also replayed on GA 1582 without any further fitting. On the 80 supplied body lines its strict CER was **4.40%**, compared with **32.29%** for the pinned recognizer. Applying Welsby’s conventions to both lowered these to **4.22%** and **5.98%**. On the 89 automatic Kraken rows, strict CER was **8.70%** adapted and **29.49%** pinned. With the common Welsby profile the adapted and pinned full-page scores were **8.42%** and **8.31%**. The style control shows how much of the transfer gain the edition conventions explain on this different manuscript. [Frozen transfer, source geometry and scores](Kraken-Neon-hybrid-evidence.zip)

### Google comparison on the independent manuscript

GA 1582 gave a third witness with a different minuscule hand and monochrome microfilm scans. Google received label-free crops for all 80 supplied lines and the same 89 unfiltered Kraken BLLA detections used in the local automatic comparison. The Basel-adapted model used no GA 1582 training labels. Strict scoring shares 2,728 reference characters for supplied lines and 2,804 for automatic pages. [Library of Congress scans](https://www.loc.gov/item/00271052406-ma/) · [Paired scores and usage](Kraken-Neon-hybrid-evidence.zip)

| Workflow on GA 1582 | Strict supplied lines | Strict full page | Welsby supplied lines | Welsby full page |
| --- | ---: | ---: | ---: | ---: |
| Pinned Kraken | 32.29% | 29.49% | 5.98% | 8.31% |
| Basel-adapted Kraken | **4.40%** | **8.70%** | 4.22% | 8.42% |
| Neon edition draft | 31.12% | 31.35% | **3.34%** | **4.71%** |

The pinned full-page reading came from the actual eScriptorium application. Both local recognizers used direct Kraken on supplied lines. Neon’s eight direct requests cost an estimated **$0.40**. The strict winners and edition-style winners differ on the same photographed pages.

## Local NOMIKOS adaptation on the original Basel pages

A separate 54-second CPU pilot adapted the published NOMIKOS Calamari checkpoint on 304 labeled lines from Basel 273r–276v. Validation used 152 lines from 269r–270v. On 267r–268v the same frozen weights were evaluated with three geometry inputs. Each paired base and adapted result used the same boxes or polygons and order. [Pinned NOMIKOS source](https://huggingface.co/nomikos-project/greek-htr-calamari/tree/f281965c2828df55f1b59cea70485cbec345bf86)

| Basel 267r–268v input | Pinned NOMIKOS, strict | Adapted NOMIKOS, strict | Adapted NOMIKOS, Welsby style |
| --- | ---: | ---: | ---: |
| 152 supplied lines | 34.06% | **7.27%** | 7.17% |
| Full pages, 126 LeviathanText projection rows | 61.69% | 42.81% | 42.50% |
| Full pages, 192 Kraken BLLA rows | 40.15% | **13.37%** | 13.10% |

The same adapted recognizer scored 29.44 percentage points lower on the saved Kraken BLLA layout than on LeviathanText projection. On the exact same BLLA detections, adapted Kraken scored 10.84% strict and the Neon hybrid scored 36.03%. With the common Welsby profile, those workflows scored 10.51% and 9.47%, respectively. The adapted NOMIKOS model exported to ONNX and reproduced all 278 tested supplied and projected readings in an isolated copy of the app’s recognizer. Its 267-symbol codec requires different artifact pins from the released 259-symbol model. The experimental weights are local. [NOMIKOS receipts and replay source](Kraken-Neon-hybrid-evidence.zip)

A separate Bezae checkpoint used the same disjoint folios as the Bezae Kraken fit. The 34-second local run added only the NFC middle dot to the 259-class base codec. On 60v–65v strict supplied-line CER dropped from 78.03% to **25.86%**. On the same 329 automatic BLLA rows, full-page CER dropped from 70.26% to **31.51%**. Fine-tuned Kraken and both Neon layouts had lower full-page CER on these Bezae scans. The original app output and pinned model matched on all 198 supplied lines. The new explicit CLI package path reproduced all 871 adapted readings and boxes across both witnesses, with the model ID, weights digest, training receipt digest and attribution present in the JSON. [Bezae and CLI audit receipts](Kraken-Neon-hybrid-evidence.zip)

### Crop margins for the adapted NOMIKOS model

A local calibration compared LeviathanText’s padded rectangle, a larger vertical cap, the tight unmasked bounding box and the exact polygon mask. Each arm reused the same BLLA detections and model. Calibration selected tight bounds on Basel and the existing padding on Bezae. On Basel 267r–268v, strict full-page CER fell from 814 to 787 edits over 6,090 reference characters, or **13.37% to 12.92%**. Each of the four evaluation folios improved. Bezae retained the current crop and its 31.51% result. The experiment matched the installed CLI’s default geometry and text on all 815 checked rows. [Crop settings, freeze and per-folio results](Kraken-Neon-hybrid-evidence.zip)

### Character priors for adapted NOMIKOS

Plain CTC beam search increased calibration errors at widths 3, 8 and 16 on both manuscripts. In a separate run, a character trigram prior with backoff was fitted independently to each manuscript’s training transcriptions. A disjoint calibration set selected beam width 3 and prior weight 0.30 for each model before the settings were evaluated on the original ten folios. The model weights, default crop, BLLA detections and reading order were identical between the greedy and prior readings.

| Held-out full pages | Greedy strict CER | Strict CER with prior | Edits saved |
| --- | ---: | ---: | ---: |
| Basel 267r–268v | 13.37% (814/6,090) | **12.35% (752/6,090)** | 62 |
| Bezae 60v–65v | 31.51% (2,099/6,662) | **28.38% (1,891/6,662)** | 208 |

Strict CER improved on all ten folios. The prior still trails adapted Kraken on both manuscripts. The test used the default crop and did not combine the prior with Basel’s tighter crop. The alternate readings remain separate from the installed recognizer. [Training and calibration receipts, per-folio results and replay](Kraken-Neon-hybrid-evidence.zip)

#### Combining the frozen crop and prior on Basel

An offline factorial replay combined the already selected tight rectangle with the already selected CTC beam width of 3 and trigram prior weight of 0.30. The weights, line IDs, BLLA geometry and output order were identical across arms. The earlier 192 rows reproduced all three published controls. On the 208 fresh rows, default greedy reproduced the installed CLI line for line. [Pinned inputs, per-folio counts and replay](Fresh-holdout-evidence.zip)

| Adapted NOMIKOS workflow | Basel 267r–268v full-page strict CER | Basel 279r–280v full-page strict CER |
| --- | ---: | ---: |
| Default crop and greedy decoding | 13.37% | 16.23% |
| Default crop with trigram decoding | **12.35%** | 15.15% |
| Tight crop and greedy decoding | 12.92% | 15.43% |
| Tight crop with trigram decoding | 12.46% | **14.65%** |

The combined arm saved 95 edits over default on the fresh cohort and improved on both individual changes on each of its four folios. The prior alone made seven fewer edits than the combined arm on the older cohort. Manuscript-adapted Kraken scored 12.46% on the fresh cohort’s same BLLA geometry. These local results incurred no inference fees. [Counts and verification](Fresh-holdout-evidence.zip)

On fresh Bezae 81v–84v, the earlier calibration retained the default crop. The frozen trigram prior reduced strict full-page CER from **30.74% to 27.55%**, saving 151 edits across the same 242 BLLA rows. Every folio improved over the installed greedy reading. Adapted Kraken scored 25.77% on the same rows. The prior left 30 blank readings, compared with 23 for greedy NOMIKOS and 13 for adapted Kraken. [Fresh Bezae replay](Fresh-holdout-evidence.zip)

## Local model transfer to GA 2372

The two checkpoints adapted on Basel were also tested on four color folios of Walters W.528, GA 2372, a different Greek minuscule witness. The published Welsby transcription supplies 92 lines from John 3:4–4:3. None of these folios were used to fit or select either checkpoint. The paired readers used identical reviewed geometry for supplied lines and identical BLLA polygons in application order for full pages. The automatic run kept all 111 detections. [Walters images and attribution](https://www.thedigitalwalters.org/Data/WaltersManuscripts/html/W528/) · [Welsby transcriptions](https://itseeweb.cal.bham.ac.uk/iohannes/family1/)

| Local recognition workflow | Supplied strict CER | Full-page strict CER | Supplied Welsby style CER | Full-page Welsby style CER |
| --- | ---: | ---: | ---: | ---: |
| eScriptorium + pinned Kraken | 36.65% | 32.87% | 13.65% | 14.52% |
| eScriptorium + Basel-adapted Kraken | **8.03%** | **11.83%** | **8.00%** | 11.77% |
| LeviathanText + pinned NOMIKOS | 35.55% | 35.54% | 12.64% | 13.38% |
| LeviathanText + Basel-adapted NOMIKOS | 9.23% | 11.89% | 8.73% | **11.47%** |

The adapted models led under both scoring policies. Adapted Kraken had two fewer strict edits on full pages over 3,340 reference characters. Adapted NOMIKOS had ten fewer after applying the Welsby formatting rules to both predictions. This four-folio transfer study used local inference. The photographs and scholarly transcriptions remain with their credited sources. [Frozen protocol, geometry checks and per-folio scores](Kraken-Neon-hybrid-evidence.zip)

## Mixed training and independent transfer to GA 1210

A single NOMIKOS checkpoint combined the earlier Basel and Bezae training pools. Every four-line update used two lines from each witness. The predeclared selector averaged strict validation CER across the two source witnesses. It selected epoch two at 14.87% and sealed the checkpoint before opening the new witness. On the original source holdouts, the mixed checkpoint improved Bezae full-page CER from 31.51% to 28.44% relative to its specialist. Basel full-page CER moved from 13.37% to 13.35%, while supplied-line CER rose from 7.27% to 8.20%.

The independent witness is Sinai Greek 173, GA 1210, folios 231r–232v, covering John 19:23–20:7. Every reader used the same 88 supplied line polygons and the same 143 automatic Kraken polygons in application order. Strict and Welsby-style scoring used 2,851 supplied and 2,935 full-page reference characters. [Sinai photographs in the Library of Congress](https://www.loc.gov/item/00271078420-ms/) · [Welsby edition](https://itseeweb.cal.bham.ac.uk/iohannes/family1/)

| Local recognition workflow | Supplied strict CER | Full-page strict CER | Supplied Welsby style CER | Full-page Welsby style CER |
| --- | ---: | ---: | ---: | ---: |
| eScriptorium + pinned Kraken | 63.49% | 51.31% | 46.02% | 33.66% |
| eScriptorium + Basel-adapted Kraken | 21.19% | **26.24%** | 21.19% | **26.03%** |
| LeviathanText + pinned NOMIKOS | 42.20% | 49.20% | 23.25% | 31.79% |
| LeviathanText + Basel-only NOMIKOS | **15.92%** | 27.43% | **15.26%** | 26.41% |
| LeviathanText + Bezae-only NOMIKOS | 28.76% | 38.67% | 21.08% | 30.87% |
| LeviathanText + mixed NOMIKOS | 16.03% | 28.01% | 15.54% | 27.22% |

Basel-only NOMIKOS saved three supplied-line edits and seventeen full-page edits over the mixed checkpoint. Adapted Kraken saved another 35 edits over Basel-only NOMIKOS on full pages. The same rankings held when the Welsby rules were applied to both predictions and references. These results cover one previously unopened witness and the recorded recognition settings. [Preselection seal, exact geometry audit and per-folio counts](Kraken-Neon-hybrid-evidence.zip)

A local reranking pilot compared the three adapted NOMIKOS hypotheses using each model’s CTC forward likelihood for strings supported by all three codecs. The mixed model had 14.8671% macro strict CER on the 218 source validation lines. The best of twelve predeclared weight-and-margin settings tied it by retaining every line. The best setting that changed a line reached 14.8757%. The experiment stopped at its validation gate. [Grid, selection and replay code](Kraken-Neon-hybrid-evidence.zip)

## Independent majuscule transfer on Codex Washingtonianus

The local comparison used four folios of Washingtonianus, GA 032, 81r–82v, with John 11:48–12:30. The crops reproduce whole manuscript leaves from the public-domain Sanders photographic facsimile and exclude the later printed plate captions. IGNTP’s physical-line edition supplied 120 reviewed rows. All six checkpoints were fixed before revealing the exact folios. Full-page CER uses every one of the 131 automatic BLLA rows in the same order. [Smithsonian Libraries facsimile](https://library.si.edu/digital-library/book/facsimileofwashi02sand) · [IGNTP physical-line TEI](https://itseeweb.cal.bham.ac.uk/iohannes/transcriptions/greek/NT_GRC_032_John.xml)

| Local workflow on GA 032 | Supplied strict CER (3,876 chars) | Full-page strict CER (3,992 chars) |
| --- | ---: | ---: |
| eScriptorium + pinned Kraken | 89.73% | 58.59% |
| eScriptorium + Bezae-adapted Kraken | 50.77% | 40.86% |
| LeviathanText + pinned NOMIKOS | 63.60% | 56.94% |
| LeviathanText + Basel-only NOMIKOS | 53.97% | 51.25% |
| LeviathanText + Bezae-only NOMIKOS | 40.74% | 37.00% |
| LeviathanText + mixed NOMIKOS | **38.24%** | **36.10%** |

The mixed model saved 97 supplied-line edits and 36 full-page edits over Bezae-only NOMIKOS. It led the same six arms on this majuscule witness. On GA 1210, Basel-only NOMIKOS led the supplied-line comparison and Basel-adapted Kraken led full pages. The two transfer tests use separate scholarly editions and capture sources. [Exact model pins and matched application receipts](Kraken-Neon-hybrid-evidence.zip)

### Equal-budget Washingtonianus adaptation

Both engines started from their pinned released checkpoints and used the same 120 training lines on 66r–67v and 60 validation lines on 73r–73v. The original 81r–82v test shares no photographs, physical line IDs or verse milestones with either partition. Both fits used their established two-epoch recipes and froze the selected checkpoints before the new test inference.

| Workflow | Supplied strict CER | Full-page strict CER |
| --- | ---: | ---: |
| eScriptorium + Washingtonianus-adapted Kraken | **23.99%** (930/3,876) | **26.53%** (1,059/3,992) |
| LeviathanText + Washingtonianus-adapted NOMIKOS | 33.41% (1,295/3,876) | 31.04% (1,239/3,992) |

Kraken saved 365 supplied-line edits and 180 full-page edits over NOMIKOS with equal labeled-side budgets. The NOMIKOS fit used its existing 259-symbol codec. Its CPU fitting process took 36 seconds. Kraken’s fit took 354 seconds with a different training engine and configuration. The application predictions use the identical supplied and unfiltered BLLA geometry from the transfer trial. [Paired fit locks, actual application replay and strict edit counts](Kraken-Neon-hybrid-evidence.zip)

## Paired readings

These examples use the original supplied-line trial, in which each system had the reviewed line location. The Bezae example is the first line fixed for inspection. The Basel example has the largest remaining strict edit count after Neon word division. Text is quoted exactly from the benchmark archive.

### Codex Bezae, folio 60v line 1 (P60vC1L1-05)

| Field | Edition reference | Neon raw | Neon lowercase | Neon lowercase with validated word division |
| --- | --- | --- | --- | --- |
| Text | `ουκ εισιν γαρ δυο η τρεις συνηγμενοι` | `ΟΥΓΑΡΕΙCΙΝΔΥΟΗΤΡΕΙCCΥΝΗΓΜΕΝΟΙ` | `ουγαρειcινδυοητρειccυνηγμενοι` | `ου γαρ ειcιν δυο η τρειc cυνηγμενοι` |
| Strict edits | — | 36 | 14 | 11 |

Word division reduced the edit count from 14 to 11 after lowercasing. The raw string places γαρ before εισιν, and the draft preserves that reading order. It also retains Neon’s Latin `c` from the uppercase `C` in its source.

### Basel GA 1, folio 267v line 4 (P267vC1L4-01)

| Field | Edition reference | Neon raw | Neon lowercase | Neon lowercase with validated word division |
| --- | --- | --- | --- | --- |
| Text | `λεγει αυτω ραββι συ ει ο υιοσ του θυ̅ συ βασι` | `λέγειαὐτῶ·ῥαββί·σὺεἶὁυςτοῦθυ·σὺεἶὁβασι` | `λέγειαὐτῶ·ῥαββί·σὺεἶὁυςτοῦθυ·σὺεἶὁβασι` | `λέγει αὐτῶ· ῥαββί· σὺ εἶ ὁ υς τοῦ θυ· σὺ εἶ ὁ βασι` |
| Strict edits | — | 26 | 26 | 21 |

The validated spaces reduce the count from 26 to 21. The draft retains Neon’s accents, punctuation and character readings. The Welsby formatter measures the effect of applying the published convention to those marks. [Paired supplied-line records](Greek-NT-held-out-evidence.zip)


## Timed editorial review

The evidence archive includes two masked review packets. Each reader gets all ten folios once in a different order. For each folio, the two readers receive opposite workflow assignments. The forms record time spent on layout and text correction, unresolved readings, and critical errors. The packets identify the source photos and the edition policy. The coordinator’s assignment key is kept separately. Editorial timing requires the actual reviews. [Hybrid evidence and review packets](Kraken-Neon-hybrid-evidence.zip)


### Disagreement-based review queue

A separate queue ranked supplied lines using disagreement between the two manuscript-adapted local recognizers. It was frozen on the original pages and applied before opening the fresh scoring references. A high-error line has at least 20% strict CER in the adapted Kraken reading. The random expectation uses the same number of selected lines on each folio.

| Fresh cohort | Supplied lines queued | High-error lines caught by disagreement | Caught by Kraken confidence | Expected at random |
| --- | ---: | ---: | ---: | ---: |
| Bezae 81v–84v | 28 / 132 | 6 / 12 | 4 / 12 | 2.55 |
| Basel 279r–280v | 32 / 152 | 16 / 18 | 15 / 18 | 3.79 |

The confidence queue put blank readings first and then ranked by eScriptorium's stored mean character confidence. The replay reproduced the saved text, geometry, and order for all 284 supplied lines. Disagreement captured 412 of 972 edits, confidence captured 387, and the random expectation was 205.37. Disagreement left eight high-error lines and 560 edits outside its queue. The evidence measures review coverage. Editor time and corrected-page quality depend on the masked trial. [Frozen rankings and independent scores](Fresh-holdout-evidence.zip)

An offline check ranked the original supplied lines by disagreement between the saved Neon edition draft and the adapted eScriptorium reading. The ranking used only OCR outputs. It selected the most discrepant fifth of each folio, rounded up to 74 of 350 lines, then evaluated the queue against the scholarly references.

| Scoring policy | Neon edits in selected lines | Share of edits captured | Same-size random expectation |
| --- | ---: | ---: | ---: |
| Strict | 548 of 2,064 | 26.55% | 21.07% |
| Common edition conventions | 165 of 409 | 40.34% | 21.12% |

With the edition conventions applied, only five lines met the predefined high-error threshold of 20% CER. The disagreement queue included three. These are edit counts on archived readings. The masked review packets support timing and critical-error measurement when staff perform a review. [Frozen queue, counts and independent verifier](Kraken-Neon-hybrid-evidence.zip)


On the eight fresh sides, a separate paired replay ranked the most discrepant fifth of each folio using the saved Neon draft and the manuscript-adapted Kraken reading. On Basel, 32 queued lines caught **14 of 18** lines with at least 20% strict CER in adapted Kraken, compared with **3.79 expected** from same-size random review. Yet the saved Neon reading was closer to the strict reference on only one of the 152 lines. Even choosing the better saved reading on every line would save just six edits, lowering supplied-line CER from **8.62% to 8.52%**. On Bezae, all 132 Neon draft lines were below the 20% threshold. Adapted Kraken was closer on seven lines and could save at most ten edits across the saved drafts. This measures how well disagreement surfaces trouble and how much the saved alternative can contribute. [Fresh paired counts and queue protocol](Fresh-holdout-evidence.zip)

### Local corroboration of alternate letters

A retrospective check proposed a single base-letter substitution only where adapted Kraken and adapted NOMIKOS agreed against Neon at a uniquely aligned position, with two matching letters on both sides. The rule kept case, punctuation and spacing. It used only the three OCR outputs and applied to supplied geometry and full pages on the identical BLLA detections.

| Manuscript | Supplied strict CER, original → alternate | Full-page strict CER, original → alternate | Full-page strict outcomes |
| --- | ---: | ---: | ---: |
| Bezae | 4.00% → **3.59%** | 14.12% → 14.05% | 1 improved, 4 worsened, 1 unchanged |
| Basel | 30.61% → 30.34% | 36.03% → 35.75% | 4 improved |

The Basel Welsby-style score stayed at 3.90% on supplied lines and 9.47% on full pages. Bezae’s supplied-line sigma-style score moved from 2.89% to 2.92%. These are small aggregate changes, with introduced errors on Bezae. The alternate letters are suitable for review alongside the original reading. [Fixed rule and per-folio counts](Kraken-Neon-hybrid-evidence.zip)

## On-device word division for saved Neon text

Gemma 4 12B IT and Qwen2.5 14B Instruct each received the saved Neon image OCR as text on eight separate development pages. The source was identical for both local arms. The validator accepted a proposal only when removing the proposed spaces recovered every original character. Qwen had the lowest average strict CER across the two witnesses on development and was frozen before scoring the original ten pages.

| Full-page output on the original BLLA rows | Bezae strict CER | Basel strict CER | Basel Welsby style CER |
| --- | ---: | ---: | ---: |
| Saved Neon OCR lowercased | 28.46% | 44.94% | 19.79% |
| Same OCR with local Qwen word division | 22.92% | 39.85% | 13.61% |
| Archived Neon proposal from the crop sheets | **14.12%** | **36.03%** | **9.47%** |

Qwen saved 369 edits on Bezae and 310 on Basel relative to lowercasing. The CLI used the lowercase reading for 61 invalid line proposals and three batches that returned unparseable responses. The 521 rows took 396 summed seconds of local requests. The hosted proposals were saved from the original image-sheet requests, which had access to the crops. The local requests saw only OCR text. [LM Studio native chat interface](https://lmstudio.ai/docs/developer/rest/chat) · [Frozen development selection, paired scores and replay](Kraken-Neon-hybrid-evidence.zip)

On fresh Basel 279r–280v, the frozen Qwen route and Google spacing both received the same saved Neon OCR text. Qwen scored 34.21% strict CER on supplied lines and 39.11% on full pages, compared with 33.39% and 38.38% for both the lowercase-only and Google spacing drafts. Qwen inserted 95 accepted spaces, with five batch fallbacks and twenty rejected row proposals. Its 34 local requests took 343 summed seconds and incurred no API fees. [Same-source comparisons and local runtime checks](Fresh-holdout-evidence.zip)

### Local supervised word division on fresh Bezae

The frozen character-context classifier trained on 198 earlier lines. A separate calibration grid on archived optical readings from 60v–65v chose the same 0.34 threshold as clean-text calibration. The fresh validation then used the same raw Neon optical readings on 81v–84v and the installed insertion-only validator. No fitted weights or features changed. [Fixed splits, recalibration and scoring](Fresh-holdout-evidence.zip)

| Word-division route on the same fresh optical reading | Strict supplied lines | Strict full pages |
| --- | ---: | ---: |
| Lowercase only | 19.10% | 20.91% |
| Frozen local Qwen | 12.15% | 15.48% |
| Frozen local classifier | 10.68% | 12.67% |
| Local classifier with 396 earlier fit lines | 9.80% | 11.83% |
| Direct Neon word division | **2.76%** | **5.45%** |

The original local classifier accepted 466 inserted spaces on the supplied lines and 477 on the automatically detected rows. Adding 198 older training lines saved a further 39 supplied-line edits and 40 full-page edits overall. The expanded classifier improved three of four sides and made more edits on 82v in both conditions. A separate clean-text calibration fixed the expanded model before it produced draft proposals. Qwen recorded one batch fallback among 37 local batches. All local methods read the saved optical text and made no hosted requests. Neon’s archived division came from the combined image-and-division call. [Training splits, per-folio counts and local runtime](Fresh-holdout-evidence.zip)

On the supplied lines, 556 missing reference boundaries could be aligned unambiguously between identical neighboring base letters. Direct Neon recovered all 556 and made another 85 insertions that the alignment could not classify. The original local classifier recovered 395 eligible boundaries, inserted 68 classified false breaks, and made three unclassifiable proposals. The diagnostic folds Greek sigma forms only for the boundary alignment. Strict CER retains the published policy. [Proposed-boundary checks](Fresh-holdout-evidence.zip)


A separate local sequence decoder tried rewarding complete words found in the frozen classifier's training vocabulary. On 66 older calibration lines, the independent classifier made 71 edits, compared with 72 for the best nonzero bonus. Calibration selected zero bonus, and the sealed replay retained the exact strict edit totals on all eight fresh folio and scope groups. [Sequence calibration and counts](Fresh-holdout-evidence.zip)

### Choosing when to request word division

A retrospective replay selected a 75% threshold on archived development pages. It uses lowercase-only on pages where at least 75% of nonblank source rows already contain an ordinary space between Greek letters. Otherwise it retains the word-divided draft. The archived development comparison applied a strict CER guard to each page. [Threshold selection and exact edit checks](Fresh-holdout-evidence.zip)

Every fresh Basel condition was above the threshold, and its saved lowercase and Google drafts were identical. The rule would have skipped 24 of 34 metered text requests, counting only complete eight-row groups. Those groups represented $0.388 of the $0.558 archived text usage. The available fresh Bezae conditions were below the threshold and retained their measured word-division gain. Their model calls combined optical recognition and word division in one request. The fresh aggregate results were already known before the replay, so the estimate comes from saved outputs. [Per-page decisions and provider estimates](Fresh-holdout-evidence.zip)

## Local image OCR development check

Gemma 4 12B IT ran locally on eight Bezae and Basel development pages. It received the existing BLLA crops in single-column groups of eight and returned raw and word-divided readings. The synthetic control had two edits in 31 typeset Greek characters, and both blank rows returned empty. On manuscript images, 287 of 367 row assignments passed validation, or **78.20%**, and the strict full-page CER was **58.59%** on Bezae and **71.73%** on Basel. Unparseable groups counted as empty readings. The trial stopped at the frozen development gate, which required at least 95% valid assignments and at most 55% mean strict CER across witnesses. [Exact crops manifest, model pins and application receipts](Kraken-Neon-hybrid-evidence.zip)

Qwen3-VL-8B Instruct passed the same development gate with 96.73% valid assignments and 54.03% mean strict CER. It then read all 350 supplied and 521 unfiltered BLLA crops from the original evaluation. The printed control had six edits over 31 characters and both blank readings were empty. On manuscript input, 842 of 871 row assignments passed structural validation.

| Original test input | Raw strict CER | Lowercase strict CER | Lowercase plus Qwen word division |
| --- | ---: | ---: | ---: |
| Bezae supplied lines | 97.55% | **32.88%** | 40.08% |
| Bezae full pages | 83.92% | **39.33%** | 42.89% |
| Basel supplied lines | 64.24% | **62.22%** | 63.90% |
| Basel full pages | 68.51% | **66.77%** | 67.19% |

Lowercasing gave the lowest Qwen CER in each condition. Its proposed spaces raised CER even when the validator could reconstruct the original characters exactly. The separate text-only Qwen2.5 word-division trial started from Neon’s OCR and had different results. This image trial took 1,307 summed seconds in local LM Studio requests. [Frozen controls, paired scores and replay](Kraken-Neon-hybrid-evidence.zip)

## Nemotron on the original Bezae and Basel scans

Pinned mlx-vlm 0.8.0 ran Nemotron 3.5 Parse locally on the original 350 supplied crops and 521 unfiltered BLLA crops. A second pass applied the Greek decoder LoRA selected in the earlier cross-manuscript pilot. That checkpoint used only its original training manuscripts. Both passes used identical PNGs and the six-token Parse prompt. [Earlier Nemotron fine-tuning pilot](../nemotron-greek-lora-pilot-2026-11-30.md)

| Nemotron configuration | Bezae supplied strict CER | Bezae full-page strict CER | Basel supplied strict CER | Basel full-page strict CER |
| --- | ---: | ---: | ---: | ---: |
| Pinned base | 97.65% | 94.27% | 65.47% | 68.65% |
| Frozen Greek LoRA | **68.63%** | **72.86%** | **63.99%** | **68.39%** |

The adapter saved 1,426 Bezae full-page edits and 16 Basel full-page edits. Both versions had higher full-page CER than the pinned eScriptorium and Neon workflows. Base produced valid output on all 871 manuscript rows. The adapter completed all 350 supplied lines and 516 of 521 automatic rows. Its five truncated automatic lines count as empty readings. It also reached the 512-token cap on the two blank controls. The base blank readings were empty on white and ten characters on gray. Blank controls are outside the manuscript CER. Summed model-pass times were 50 and 71 seconds, including controls. [Paired counts, blanks and independent verifier](Kraken-Neon-hybrid-evidence.zip)

### Manuscript-specific Nemotron with blank training

Two new LoRA arms used 502 training lines from the same disjoint Basel and Bezae pools as the earlier local recognizer fits. Each arm saw the same training examples and optimizer updates. The blank-aware arm added an immediate stop-token objective on 126 generated blank images. The control assigned zero weight to that objective.

Epoch two of the blank-aware arm passed the frozen selection gate. It stopped immediately on all 24 independently generated validation blanks and returned valid nonempty text on all 218 validation lines. Its mean strict CER across the two validation witnesses was 47.49%. The matched control’s epoch two scored 47.56% and stopped immediately on zero of the 24 blanks.

| Original held-out input | Historical Greek LoRA strict CER | Manuscript-specific blank-aware LoRA strict CER |
| --- | ---: | ---: |
| Bezae supplied lines | 68.63% | **45.85%** |
| Bezae full pages | 72.86% | **48.21%** |
| Basel supplied lines | 63.99% | **46.45%** |
| Basel full pages | 68.39% | **49.18%** |

The selected model returned valid output on all 871 manuscript crops. It also emitted an immediate stop token with empty text on the two historical blank images outside training and selection. The original held-out pass took 65 seconds. The new training improved the earlier adapter and repaired its blank behavior on these controls. The original Neon hybrid and pinned eScriptorium still had lower full-page CER on both witnesses. The held-out comparison changes both training data and checkpoint, so the matched control measures the blank objective on source validation. [Source-only selection and held-out verification](Kraken-Neon-hybrid-evidence.zip)

On the independent GA 1210 witness, strict CER for the new adapter was **58.33% supplied** and **60.48% full-page**. The corresponding base scores were 74.68% and 73.49%. The historical LoRA scored 73.69% and 75.20%. The new adapter produced valid outputs on all 231 crops. Basel-adapted eScriptorium led the full-page comparison at 26.24%. [GA 1210 paired transfer counts](Kraken-Neon-hybrid-evidence.zip)

On the separate majuscule GA 032 witness, the model was locked before the exact test folios were disclosed. The new adapter scored **51.42% supplied** and **52.15% full-page**. The base scored 98.43% and 95.04%. The historical LoRA scored 68.45% and 70.47%. The new adapter returned valid responses on all 251 crops, including nine empty automatic readings. Its 52.15% strict full-page CER beat pinned Kraken and pinned NOMIKOS on the same BLLA rows, while mixed NOMIKOS and both relevant adapted Kraken runs had lower CER. [GA 032 crop parity and independent scores](Kraken-Neon-hybrid-evidence.zip)

### Fresh direct MLX transfer

The same frozen blank-aware Nemotron checkpoint and pinned base model processed 284 supplied lines and 450 unfiltered BLLA crops on Bezae 81v–84v and Basel 279r–280v. Both arms used the same lossless crop bytes, six-token prompt, and mlx-vlm 0.8.0. The local comparison rows below use the same reviewed geometry and automatic BLLA order for the same photos. [Runtime pins and independent edit counts](Fresh-holdout-evidence.zip)

| Workflow | Bezae supplied | Bezae full page | Basel supplied | Basel full page |
| --- | ---: | ---: | ---: | ---: |
| Nemotron 3.5 Parse base | 93.32% | 97.68% | 70.68% | 72.59% |
| Frozen blank-aware Nemotron LoRA | 39.06% | 50.51% | 50.26% | 51.82% |
| Manuscript-adapted NOMIKOS | 21.70% | 30.74% | 10.14% | 16.23% |
| Manuscript-adapted Kraken | **10.52%** | **25.77%** | **8.62%** | **12.46%** |

The two truncated automatic LoRA readings counted as empty in strict CER. On the historical gray blank control the base emitted text and the LoRA returned an empty reading. Model-pass wall times were 46 seconds for the base and 62 seconds for the LoRA. [Crop parity, controls and runtime receipts](Fresh-holdout-evidence.zip)

### PaddleOCR-VL-1.6 on the same crops

The unquantized publisher checkpoint ran offline using the native model implementation in pinned `mlx-vlm` 0.8.0 and the publisher’s `OCR:` prompt. It used the same 734 lossless crops and two blank controls as the Nemotron replay. Strict CER was **91.47% supplied and 100.17% full-page** on Bezae and **97.84% supplied and 89.61% full-page** on Basel. The published model supports Greek in its general OCR language list. On these manuscripts the adapted local models achieved much lower CER. [PaddleOCR-VL-1.6 model card](https://huggingface.co/PaddlePaddle/PaddleOCR-VL-1.6) · [Publisher language list](https://github.com/PaddlePaddle/PaddleOCR/blob/main/docs/version3.x/algorithm/PaddleOCR-VL/PaddleOCR-VL.en.md) · [Paired crop and score receipts](Fresh-holdout-evidence.zip)

The pass took 157 seconds. Both blank controls returned empty. Thirty-eight manuscript outputs reached the 512-token ceiling and counted as empty. The same scoring policy counts a truncated line in the denominator. These tests made no hosted requests. [Run and scoring receipts](Fresh-holdout-evidence.zip)

### Chandra OCR 2 on the same crops

Datalab’s publisher checkpoint ran unquantized on pinned `mlx-vlm` 0.8.0, using the publisher’s plain OCR prompt. The offline run used the same 734 manuscript crops and two blank controls as the Nemotron and PaddleOCR replays. A fixed HTML-to-text step retained the extracted reading order. The adapted Kraken workflow had lower CER on both manuscripts in both conditions. [Datalab Chandra OCR 2 checkpoint](https://huggingface.co/datalab-to/chandra-ocr-2/tree/af93b47dba1b47b6640c86ccf487ed2260ab9a09) · [Publisher license](https://huggingface.co/datalab-to/chandra-ocr-2/blob/af93b47dba1b47b6640c86ccf487ed2260ab9a09/LICENSE) · [Run and scoring receipts](Fresh-holdout-evidence.zip)

| Witness | Supplied-line strict CER | Full-page strict CER |
| --- | ---: | ---: |
| Bezae 81v–84v | 91.58% | 100.42% |
| Basel 279r–280v | 67.90% | 105.31% |

The local pass took 20 minutes and 23 seconds and made no hosted requests. Eighteen readings reached the token ceiling and counted as empty. Both blank controls yielded text and stayed outside CER. [Exact counts, input pins and attribution](Fresh-holdout-evidence.zip)

### Tesseract Ancient Greek on the same crops

Tesseract 5.5.3 ran offline in single-line LSTM mode with two official Ancient Greek `grc` checkpoints. The fast checkpoint matched the Mac’s installed language file byte for byte. Both recognized the same 734 manuscript crops as the direct MLX trials, with automatic output kept in Kraken BLLA row order. [Tesseract language data](https://github.com/tesseract-ocr/tessdoc/blob/main/Data-Files.md) · [Frozen checkpoints and counts](Fresh-holdout-evidence.zip)

| Checkpoint | Bezae supplied | Bezae full page | Basel supplied | Basel full page |
| --- | ---: | ---: | ---: | ---: |
| tessdata_fast | 89.48% | 91.74% | 79.50% | 74.86% |
| tessdata_best | 85.90% | 84.58% | 77.99% | 74.30% |

The fast and best passes took 41.8 and 47.8 seconds on the Mac, respectively. Each returned some text on both blank controls outside CER. The manuscript-adapted Kraken model had lower strict CER in all four comparisons. The local runs used no hosted requests. [Exact per-folio scores and checkpoint licenses](Fresh-holdout-evidence.zip)

## Selective Neon for a Basel edition draft

A separate offline experiment replayed saved Neon readings only where two local NOMIKOS models disagreed most. Calibration on Basel 269r–270v selected 25% of rows for the Welsby edition profile. No selection rule met the strict CER gate. The selected rule was frozen before examining its results on 267r–268v.

| Full-page workflow on 192 identical BLLA rows | Strict CER | Welsby style CER |
| --- | ---: | ---: |
| All Basel-adapted NOMIKOS | **13.37%** | 13.10% |
| Saved Neon on 48 rows picked by local disagreement | 16.88% | 11.76% |
| Saved Neon on 48 random rows, mean of 256 paired replays | 18.98% | 12.18% |
| All archived Neon | 36.03% | **9.47%** |

The disagreement rule saved 82 Welsby-style edits out of the 221 saved by all-Neon. It added 214 strict edits relative to all-local. Calling Neon on only those 48 rows would require a separate measurement of accuracy, spend and latency. This replay used readings from the original complete-page requests. [Frozen selection, matched-count random control and independent edit checks](Kraken-Neon-hybrid-evidence.zip)

### Fresh Basel supplied-line replay

On fresh Basel 279r–280v, the prior frozen disagreement queue selected 32 of 152 supplied lines from the two adapted local recognizers. The replay used saved Neon readings only for those source IDs. All arms used the same 5,879-character reference. The two applications used their own crop preprocessing on the reviewed geometry. [Frozen queue, input receipts and exact expectation](Fresh-holdout-evidence.zip)

| Replacement rule | Strict CER | Welsby style CER |
| --- | ---: | ---: |
| All adapted Kraken | **8.62%** | 8.62% |
| Saved Neon on 32 lines selected by disagreement | 12.25% | 7.06% |
| Exact random expectation at the same per-folio sizes | 13.84% | 8.02% |
| All saved Neon | 33.39% | **5.75%** |

The selected rows captured 92 of the 169 edits saved by all-Neon after Welsby formatting. The strict replay added 213 edits relative to all Kraken. This offline replay used previously metered OCR from complete crop groups. [Per-line tests and model comparison](Fresh-holdout-evidence.zip)


## Direct Google usage for the follow-up experiments

The estimates below use provider-reported input, output and thinking tokens and the posted Standard rates. They cover these additional API runs. Historical Studio totals are recorded separately.

| Experiment | Direct Google calls | Estimated usage |
| --- | ---: | ---: |
| Local-reader text controls | 65 | $1.73 |
| Bezae development layouts | 8 | $0.62 |
| Basel crop-size sheets | 8 | $0.80 |
| Basel original-resolution OCR and spacing | 46 | $1.67 |
| GA 1582 supplied and automatic sheets | 8 | $0.40 |
| **Total** | **135** | **$5.22** |

[Google Gemini 4 Neon rates](https://aistudio.google.com/docs/pricing#gemini-4-neon) · [Usage reconciliation](Kraken-Neon-hybrid-evidence.zip)

### December 2 confirmation usage

| Direct Google phase | Metered calls | Estimated usage |
| --- | ---: | ---: |
| Paired Basel development | 65 | $2.257 |
| Fresh Basel supplied lines and full pages | 69 | $2.385 |
| Fixed local-reader text controls | 41 | $1.110 |
| Fresh Bezae supplied lines and full pages | 8 | $0.664 |
| Additional fresh Basel BLLA optical and spacing, 279r and 279v | 28 | $0.906 |
| **Total** | **211** | **$7.322** |

The metered totals sum input, output, and thinking tokens at the posted Standard rates. One development spacing attempt returned without usable usage information. [Confirmation usage reconciliation](Fresh-holdout-evidence.zip) · [Google Gemini 4 Neon rates](https://aistudio.google.com/docs/pricing#gemini-4-neon)

## PAGE handoff to an existing eScriptorium document

The test used the saved Neon raw reading and the saved edition draft for Basel 279r and Bezae 81v. Each of the four cases used a separate disposable project with the source photograph and supplied geometry. The two previews were loaded as machine-only inputs with distinct identities. No reference text or new model requests entered the interchange test. [Counts and format receipts](Fresh-holdout-evidence.zip)

The generic LeviathanText PAGE export emitted geometry and the current diplomatic layer. The machine-only fixtures therefore produced geometry-only XML. The output referenced the local absolute image path. The pinned eScriptorium v26.10 parser looked up the exact image filename and imported zero rows from those files. It also identifies the existing lines by exact external IDs. The explicit handoff restores those IDs from the original attached PAGE, sets the registered filename, and exports a selected model’s raw readings. A saved edition preview can be carried as a distinct machine input, as in this test. [CLI handoff instructions](../../../README.md#send-machine-readings-back-to-escriptorium)

| Check on four populated destination pages | Result |
| --- | ---: |
| Original line records, order, masks and baselines preserved | 142/142 |
| Pre-existing separate review records preserved | 142/142 |
| Existing line and region types preserved | 142/142 lines, 4/4 regions |
| Case-sensitive Unicode scalars imported into the new machine transcription | 4,905/4,905 |
| Nonempty machine transcription records imported | 140/140 |

Each explicitly blank Basel row remained present in PAGE and had no machine transcription record in eScriptorium. The destination tests used override disabled and distinct new transcription names, with synthetic sentinel text in the original layer. In a second four-case trial with conflicting source types, the handoff also retained all 142 existing line types and all four region types. Directly transferring those conflicting types changed every destination type. The source PAGE 2019 XML was checked against the official schema and through the pinned upload form before import. A separately installed, sealed Apple Silicon package reproduced the same geometry, readings and model metadata on all four files. Match a uniquely named destination photograph with the original layout or export its current PAGE again if the layout has changed. The tests measure file and record preservation. Human review timing remains open. [Counts and verification receipts](Fresh-holdout-evidence.zip) · [Official PAGE 2019 schema](https://www.primaresearch.org/schema/PAGE/gts/pagecontent/2019-07-15/pagecontent.xsd)

## Overline-only transfer from a local Kraken reader

A fixed offline replay inserted a Kraken combining overline only when both recognizers shared the same Greek base and an adjacent matching Greek letter on every minimum-edit base alignment. It kept all other scalars, the Neon row count and row order. The model was adapted using Basel 273r–276v, with validation on 269r–270v. The table shows secondary results on three previously scored four-page cohorts. The rule saw no reference text when proposing a mark. [Fixed rule, exact counts and replay](Fresh-holdout-evidence.zip)

| Supplied lines | Correct overlines, Neon → transfer | Strict CER, Neon → transfer | Welsby style, Neon → transfer |
| --- | ---: | ---: | ---: |
| Basel 267r–268v, 152 lines | 0 → 23 of 68 | 30.61% → 30.44% | 3.90% → 3.58% |
| Basel 279r–280v, 152 lines | 4 → 18 of 42 | 33.39% → 33.36% | 5.75% → 5.56% |
| GA 1582 226r–227v, 80 lines | 2 → 9 of 26 | 31.12% → 31.01% | 3.34% → 3.15% |

Using the separately generated Basel page layouts, the rule added no marks in either cohort. Running the same adapted Kraken in the pinned application on the exact 110 frozen fresh Neon projection rectangles added three marks. Strict full-page CER stayed at 38.38% and Welsby-style CER moved from 14.98% to 14.95%. The donor needed a synthetic baseline within each rectangle and used Kraken’s crop rendering. On the single shared BLLA layout for GA 1582, strict full-page CER stayed at 31.35% and Welsby-style CER moved from 4.71% to 4.67%. These replays incurred no Google charges. [Full-page counts and local replay receipts](Fresh-holdout-evidence.zip)

The separate blank-only rule used a local reading only where an identical row had empty Neon output. It filled one of two empty Basel supplied lines, saving 21 strict edits. It filled one of four empty rows in the two automatic Basel BLLA pages and added two strict edits. The Bezae supplied and GA 1582 supplied and automatic sets had no eligible empty readings. This replay shows the limits of filling blank automatic rows without review. [Exact row matching and edit counts](Fresh-holdout-evidence.zip)
