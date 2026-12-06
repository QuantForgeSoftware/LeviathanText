# CSNTM benchmark supplement

LeviathanText’s edition draft led the fixed eScriptorium + Kraken workflow on both fresh manuscript sets. The largest gain was on Codex Bezae, where word division lowered full-page character error rate (CER) from 20.91% to 5.45% on the same saved readings. On Basel GA 1, the optical reading already supplied spaces. Line detection and matching the reference’s accent policy accounted for larger opportunities there. [Updated CSNTM report](CSNTM-LeviathanText-Neon-2026-12-04.pdf) · [Original comparison evidence](Stock-Kraken-comparison-evidence.zip)

The latest direct comparison covers four modern photographs of Codex Sinaiticus. LeviathanText with local mixed NOMIKOS scored **36.08%** strict full-page CER and stock eScriptorium + Kraken scored **80.26%**. On **48 supplied lines** from those photographs the scores were **31.42%** and **72.03%**. The gap persisted after removing any one side. The historical photographs test a second acquisition of the same manuscript. [Full-page comparison](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=87) · [Supplied-line comparison](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=88) · [Sensitivity by side and column](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=95)

## Comparison protocol

The fixed competitor is release-pinned eScriptorium v26.10, its bundled Kraken 7.1.1 layout detector and Annette von Stockhausen’s released GreekHTR NFD checkpoint. Use the original competitor readings in the comparison. LeviathanText’s entrants are its native page detector with Gemini 4 Neon or with NOMIKOS Calamari, using the ONNX weights published by Astha Gupta and Krrish Agarwalla for the stock NOMIKOS run. Every automatic workflow starts with the same unmarked photograph, then uses its own crop geometry and emitted reading order. Both applications receive the same reviewed geometry for supplied lines. [eScriptorium production methods](https://gitlab.com/scripta/escriptorium/-/blob/v26.10/app/apps/core/models.py#L1498-1675) · [Released GreekHTR checkpoint](https://zenodo.org/records/15837901) · [NOMIKOS attribution and integration](../../../README.md#nomikos-greek-handwriting-recognition)

Strict CER divides Unicode NFC Levenshtein edits by the number of reference scalars. It counts case, accents, breathings, punctuation and whitespace, including emitted line breaks in the full-page condition. Supplied-line totals sum the distance for each matching line ID. Full-page totals retain every emitted line, so omissions, merges, ordering and extra regions can affect the score. Report each witness separately and pool reference characters within a witness. The Bezae reference includes transcribed headings and marginal material. The Basel edition covers the biblical body. [Parker and Houghton’s Bezae edition](https://epapers.bham.ac.uk/id/eprint/2167/) · [Welsby’s Family 1 edition](https://itseeweb.cal.bham.ac.uk/iohannes/family1/)

## Fresh Codex Bezae

Four Greek sides, 81v–84v, supplied 132 reviewed body lines and 143 full-page reference rows. The frozen LeviathanText route used its projection detector and numbered image sheets for Neon. The combined optical and word-division responses were validated to preserve all source characters apart from inserted spaces. [Cambridge manuscript record](https://cudl.lib.cam.ac.uk/view/MS-NN-00002-00041/1) · [Source and run counts](Stock-Kraken-comparison-evidence.zip)

| Workflow | Supplied-line strict CER | Full-page strict CER |
| --- | ---: | ---: |
| LeviathanText + Neon, raw | 98.89% | 95.42% |
| LeviathanText + Neon, lowercase only | 19.10% | 20.91% |
| LeviathanText + Neon, lowercase and validated word division | **122 / 4,419 = 2.76%** | **258 / 4,734 = 5.45%** |
| LeviathanText + stock NOMIKOS | 2,800 / 4,419 = 63.36% | 3,591 / 4,734 = 75.86% |
| eScriptorium + stock Kraken | 2,727 / 4,419 = 61.71% | 2,481 / 4,734 = 52.41% |

The edition draft led the stock competitor on every side in both conditions. Word division saved 732 full-page edits beyond lowercasing. The eight combined image and division calls cost an estimated $0.66. The large gap between raw and edition output reflects the reference’s lowercase and spacing policy. [Exact counts and usage](Stock-Kraken-comparison-evidence.zip)

## Fresh Basel GA 1

Four Basel sides, 279r–280v, supplied 152 reviewed body lines. The LeviathanText route used projection, original-resolution Greek line crops, and a separate text-only division request. [Basel catalogue](https://www.e-codices.unifr.ch/en/searchresult/list/one/ubb/AN-IV-0002) · [Source and run counts](Stock-Kraken-comparison-evidence.zip)

| Workflow | Supplied-line strict CER | Full-page strict CER |
| --- | ---: | ---: |
| LeviathanText + Neon, raw | 1,978 / 5,879 = 33.65% | 2,317 / 6,027 = 38.44% |
| LeviathanText + Neon, lowercase only | 1,963 / 5,879 = 33.39% | 2,313 / 6,027 = 38.38% |
| LeviathanText + Neon, lowercase and validated word division | **1,963 / 5,879 = 33.39%** | **2,313 / 6,027 = 38.38%** |
| LeviathanText + stock NOMIKOS | 2,176 / 5,879 = 37.01% | 4,029 / 6,027 = 66.85% |
| eScriptorium + stock Kraken | 2,569 / 5,879 = 43.70% | 2,481 / 6,027 = 41.16% |

Neon led on all four supplied-line sets and three of four automatic pages. On Basel 280v, eScriptorium scored 42.99% and LeviathanText scored 44.83%. Removing any one page still left an aggregate full-page lead for LeviathanText of 1.29–4.20 percentage points. The division validator accepted zero space insertions across the 262 supplied and automatic crops. Three proposals fell back to the lowercase reading. [Per-side scores and boundary status](Stock-Kraken-comparison-evidence.zip)

## Earlier New Testament holdouts

These earlier results measured the same application workflows with their own geometry on automatic pages. Google AI Studio read numbered sheets from LeviathanText’s crops. The cases show why both recognition-only and full-page measurements matter. LeviathanText led clearly on the earlier Bezae set, while eScriptorium led the earlier Basel full-page trial by 0.17 percentage points. [Count evidence](Stock-Kraken-comparison-evidence.zip)

| Witness | Workflow | Supplied-line strict CER | Full-page strict CER |
| --- | --- | ---: | ---: |
| Bezae 60v–65v | LeviathanText + Neon edition draft | 4.00% | 8.18% |
| Bezae 60v–65v | LeviathanText + stock NOMIKOS | 78.03% | 82.93% |
| Bezae 60v–65v | eScriptorium + stock Kraken | 74.75% | 47.60% |
| Basel 267r–268v | LeviathanText + Neon edition draft | 30.61% | 39.87% |
| Basel 267r–268v | LeviathanText + stock NOMIKOS | 34.06% | 61.69% |
| Basel 267r–268v | eScriptorium + stock Kraken | 41.15% | 39.70% |

Bezae uses 6,126 supplied-line and 6,662 page-reference characters across six sides. Basel uses 5,942 supplied-line and 6,090 page-reference characters across four sides. The separate lowercase-only Neon control scored 22.50% full-page CER on Bezae and 48.18% on Basel. A later LeviathanText replay converted Greek lunate sigma to its standard or final form and lowered Bezae full-page CER from 8.18% to 7.02%. [Evidence](Stock-Kraken-comparison-evidence.zip) · [Unicode Greek and Coptic names list](https://www.unicode.org/Public/UCD/latest/charts/nameslist/0370/)

## LeviathanText word division

The local experiments start from the same fresh Bezae optical readings. Local Qwen and the character-context classifiers received OCR text. The combined Neon request also received the line images. The validator permits an insertion only when removing the proposed spaces recovers the source character for character. [Edition-draft commands](../../../README.md#lowercase-edition-drafts) · [Paired scores](Stock-Kraken-comparison-evidence.zip)

| LeviathanText word-division route on Bezae 81v–84v | Strict supplied lines | Strict full pages |
| --- | ---: | ---: |
| Lowercase only | 19.10% | 20.91% |
| Local Qwen | 12.15% | 15.48% |
| Local classifier fitted on 198 earlier lines | 10.68% | 12.67% |
| Local classifier fitted on 396 earlier lines | 9.80% | 11.83% |
| Direct Neon with word division | **2.76%** | **5.45%** |

Adding the second set of older training lines saved 39 supplied-line edits and 40 full-page edits. The larger local classifier improved three sides and regressed on 82v. A word-sequence bonus selected zero weight on the separate calibration set. The local passes incurred zero additional API fees. [Evidence](Stock-Kraken-comparison-evidence.zip)

An archived spacing rule would have skipped 24 of 34 metered text requests on fresh Basel and saved an estimated $0.388 of $0.558 in text usage. The rule uses lowercase-only when at least 75% of a page’s nonblank rows already have a space between Greek letters. All fresh Basel conditions met the threshold and had identical lowercase and divided drafts. The available fresh Bezae conditions fell below it. The replay used previously scored outputs, so a prospective trial should measure cost and error on later pages. [Evidence](Stock-Kraken-comparison-evidence.zip)

## LeviathanText Basel edition formatting

The fresh Basel scores below apply the convention only to saved LeviathanText output and use the same strict scorer and reference. The five-mark replay removes grave, acute, circumflex, and smooth and rough breathings while preserving letters, case, punctuation, spacing and other marks. The existing opt-in full Welsby profile also applies the edition’s punctuation and final-sigma conventions. These scores measure conformity to the published transcription. [Welsby’s stated transcription conventions](https://etheses.bham.ac.uk/id/eprint/3338/1/Welsby12PhD.pdf#page=14) · [LeviathanText Welsby profile](../../../README.md#welsbys-edition-of-john) · [Evidence](Stock-Kraken-comparison-evidence.zip)

| LeviathanText draft on Basel 279r–280v | Supplied-line CER | Full-page CER |
| --- | ---: | ---: |
| Saved Neon edition draft | 33.39% | 38.38% |
| Five-mark normalization applied to saved Neon | 11.79% | 20.86% |
| Full Welsby profile applied to saved Neon | 5.75% | 14.98% |

## LeviathanText line detection

On the fresh unmarked pages, projection matched 120 of 132 reviewed Bezae body lines and 94 of 152 Basel body lines. It emitted 127 Bezae rows and 110 Basel rows. The stock eScriptorium layout matched 132 and 152, and emitted 242 and 208 rows, respectively. A geometry match records coverage. Detected rows may also include headings, rubrics or marginal writing. [Geometry evidence](Stock-Kraken-comparison-evidence.zip)

The frozen LeviathanText 384-pixel row detector matched 127 of 152 Basel body lines on 279r–280v with 130 detections, recovering 33 more matches than projection. An offline rerun reproduced all 130 detections in the original order. [Geometry evidence](CSNTM-LeviathanText-Neon-2026-12-04-counts.json)

### Native detector with local OCR

Both LeviathanText layouts read the same four Basel photographs with the same NOMIKOS checkpoint within each pair. Strict full-page scoring used the same 6,027-character reference and kept every emitted line. The locally fitted checkpoint was frozen before the evaluation pages were sealed. Its training and validation folios were separate from the four evaluation pages. [Per-folio counts and model provenance](Basel-native-detector-offline-counts.json)

| LeviathanText OCR configuration | Projection | 384-pixel detector |
| --- | ---: | ---: |
| Stock NOMIKOS, as returned | 66.85% | 52.71% |
| Basel-fitted NOMIKOS, as returned | 52.73% | **26.03%** |
| Stock NOMIKOS, Welsby edition profile | 58.87% | 35.24% |
| Basel-fitted NOMIKOS, Welsby edition profile | 52.38% | **25.97%** |

The native layout reduced strict edits on every folio for both raw local checkpoints. With the fitted checkpoint and native layout, the optional Welsby profile saved a further four edits. The later direct Neon run with the native 384-pixel detector scored **37.96%** on these same four sides. Projection + Neon scored **38.38%** and stock eScriptorium + Kraken scored **41.16%**. The local trials incurred zero API fees. [Direct Neon run](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=2) · [Local edit counts](Basel-native-detector-offline-counts.json)

## Local NOMIKOS adaptation on the original Basel pages

A 54-second CPU pilot fitted LeviathanText’s local NOMIKOS model on 304 labeled lines from Basel 273r–276v and validated it on 152 lines from Basel 269r–270v. The paired evaluation on Basel 267r–268v used the reviewed polygons for supplied lines and LeviathanText projection for automatic pages. Each NOMIKOS pair used identical geometry and reading order. [Pinned NOMIKOS release](https://huggingface.co/nomikos-project/greek-htr-calamari/tree/f281965c2828df55f1b59cea70485cbec345bf86) · [Local model packaging](../../../README.md#private-nomikos-adaptations)

| Basel 267r–268v input | Stock NOMIKOS strict CER | Locally fitted NOMIKOS strict CER |
| --- | ---: | ---: |
| 152 supplied lines | 34.06% | **7.27%** |
| Full pages, 126 LeviathanText projection rows | 61.69% | **42.81%** |

The exported ONNX model reproduced the local fitted readings for all 278 rows. The native layout remains a target for improving the automatic result. The pilot and local OCR incurred zero API fees. [Evidence](Stock-Kraken-comparison-evidence.zip)

## Vienna application and raw-model results

Vienna Phil. gr. 130 is a Greek rhetoric manuscript. The application trial scored 72 supplied lines across 18 folio sides and automatic OCR on two unmarked sides, 86r and 86v. Each workflow used its own crop preparation. [Austrian National Library manuscript](https://viewer.onb.ac.at/13228923) · [Andersen et al. line annotations](https://doi.org/10.5281/zenodo.22850225) · [Count evidence](Stock-Kraken-comparison-evidence.zip)

| Application workflow | Supplied-line strict CER | Full-page strict CER |
| --- | ---: | ---: |
| LeviathanText + Neon | **41.83%** | **55.57%** |
| LeviathanText + stock NOMIKOS | 73.78% | 76.35% |
| eScriptorium + stock Kraken | 63.08% | 69.58% |

A separate model-selection test gave Gemini 4 Neon, GPT-6.2 Sol, GPT-6.2 Astra, Grok 4.7 and NOMIKOS the same 72 pre-cut line images from 18 folio sides. It totals 10,456 reference scalars. The cloud estimates cover the scored responses at the rates recorded for the study. The local NOMIKOS run incurred no API fee. [Model and usage evidence](Stock-Kraken-comparison-evidence.zip)

| Recognizer | Edits | Strict CER | Estimated hosted cost |
| --- | ---: | ---: | ---: |
| Gemini 4 Neon | 4,538 | **43.40%** | $0.65 |
| GPT-6.2 Sol | 6,101 | 58.35% | $0.33 |
| GPT-6.2 Astra | 6,542 | 62.57% | $1.26 |
| NOMIKOS Calamari | 7,507 | 71.80% | Local |
| Grok 4.7 | 8,748 | 83.66% | $0.30 |

Neon needed 1,563 fewer edits than Sol for an estimated $0.32 more. Sol beat Astra on 47 lines, Astra led on 21, and four tied. Grok returned empty text on 27 lines. The Neon estimate uses Studio totals and Google’s token counter. OpenAI model estimates use Codex-reported token usage priced at recorded API rates. Grok’s inference gateway supplied its reported cost. [Usage evidence](Stock-Kraken-comparison-evidence.zip)

## Direct Google usage

The fresh direct Bezae run used eight metered calls and cost an estimated $0.664. The fresh direct Basel run used 69 metered calls and cost an estimated $2.385, split between $1.34 for supplied lines and $1.04 for automatic pages. The estimates use provider-reported tokens and the recorded Standard rates. The local baselines and offline replays incurred zero API fees. [Usage evidence](Stock-Kraken-comparison-evidence.zip)

## Timed editorial review

The practical outcome is qualified-editor minutes per accepted page at a shared transcription standard. Use two independent masked readers and counterbalance each native workflow across readers and folios. Record layout-repair time, text correction time, unresolved readings and consequential errors separately. Real review timing remains open. Use the stock comparison when preparing the reader packets for this scope.

## Offline line recovery on 20 Basel folio sides

On GA 1, folio sides 267r–268v and 273r–280v, LeviathanText matched 630 of 760 reviewed lines with its learned detector. Fused-line splitting raised that to 666, edge recovery to 688, and periodic recovery to 756. Likely merges fell from 18 to two. The archived stock eScriptorium + Kraken output matched all 760 body lines and emitted 998 rows in total. Strict full-page CER counts every emitted row. [CSNTM report, page 11](CSNTM-LeviathanText-Neon-2026-12-04.pdf) · [Per-folio edits and provenance](CSNTM-LeviathanText-Neon-2026-12-04-counts.json)

| Workflow on the same 20 scans | Reference edits | Strict full-page CER |
| --- | ---: | ---: |
| LeviathanText learned layout, raw local NOMIKOS | 7,671 | 25.56% |
| LeviathanText with all three recovery stages, raw local NOMIKOS | 3,377 | 11.25% |
| LeviathanText learned layout, local NOMIKOS with Welsby | 7,642 | 25.46% |
| LeviathanText with all three recovery stages, local NOMIKOS with Welsby | 3,339 | **11.12%** |
| Stock eScriptorium + Kraken, archived output | 12,231 | 40.75% |

All scores use the same 30,016 reference scalars. Strict CER counts case, accents, punctuation, and whitespace. The Welsby score improved on 18 sides and tied on two. NOMIKOS was adapted using eight sides in this corpus, 273r–276v. Some photos informed layout development and calibration. The separate four-folio saved-Neon replay is on page 10 of the report. The 20-folio comparison made zero Neon requests. [CSNTM per-folio results](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=22)

At the normal 12-megapixel preview budget, LeviathanText improved from **672/760** to **751/760** matched lines and **20.87%** to **11.51%** with the same local NOMIKOS and Welsby profile. The separate full-resolution workflow with first-line recovery and 47 local slope corrections matched **758/760** at **10.44%** CER. On the four original Basel sides, archive-aware reuse with local fallback scored **8.94%** after Welsby and **28.79%** raw. The fully local OCR raw score on those crops was **13.22%**. These trials made zero new Neon requests. [CSNTM report, pages 12 and 14](CSNTM-LeviathanText-Neon-2026-12-04.pdf)

An experimental retry preserved the ordinary-budget layout and borrowed exact crops at confirmed edges from the same full-resolution scan. It reached **760/760** matched Basel lines, **10.71%** raw CER and **10.58%** with Welsby. A fused interior crop and three unassigned outputs remained. The rules stayed inactive on a genuine final-line omission in an independent Walters scan. The stock archive remains **760/760** and **40.75%** on the 20 Basel sides. [CSNTM report, page 23](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=23)

On all 760 supplied Basel lines, the Basel-adapted NOMIKOS scored **7.65%** raw and **7.49%** with the local Welsby profile. The same 456 supplied lines from the 12 sides outside recognition training scored **8.85%** raw and **8.64%** with Welsby. On those 12 automatic full pages, line recovery lowered LeviathanText with Welsby from **20.96%** to **11.28%**, against **40.74%** in the stock archive. Some scans informed layout development. [CSNTM report, page 29](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=29)

## Offline transfer and the trained detector

On 594 separate archival sides from seven witnesses, the original detector with recovery scored **67.73%** raw strict CER with published NOMIKOS and **54.96%** with the existing Basel-and-Bezae adaptation on the same crops. The validation-selected 640-pixel detector scored **60.93%** and **42.44%** with the two recognizers respectively. GA 036 favored the original layout with the adapted checkpoint. These are local-workflow results on the same full-resolution photos. [CSNTM report, pages 13–17](CSNTM-LeviathanText-Neon-2026-12-04.pdf) · [Counts and audit pins](CSNTM-LeviathanText-Neon-2026-12-04-counts.json)

A frozen geometry rule lowered strict CER from **31.32%** to **30.33%** on 82 separate GA 1319 and GA 1241 sides with the same adapted local NOMIKOS. All four pages it switched improved. Using the 640-pixel detector on the full cohort scored **26.86%** and increased errors on 19 sides. A separate image-only recovery trial reduced the 640-pixel workflow to **22.47%** on those 82 sides and to **42.26%** on the 594-side archive. It improved all 19 pages it changed outside its four development photos. Both trials made zero Neon requests. [CSNTM report, pages 18–19](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=18)

On five sides where page-wide recovery activated, two independent image-only inspections by software agents found **73/166 → 166/166** matched body-line centers. The second inspection found **61/166 → 156/166** three-point matches. Across the 19 changed transfer sides, a further opt-in slope trial reduced raw CER from **32.75%** to **28.01%** on the same local recognizer, using 397 explicit corrections on 14 sides. [CSNTM report, page 20](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=20)

At the ordinary 12-megapixel budget, the three layout policies used the same adapted local NOMIKOS and the same 676 sides. Page-wide recovery lowered strict full-page CER from **49.79% to 45.25%** with the original detector, **39.01% to 37.93%** with the 640-pixel detector, and **45.12% to 42.03%** with the guarded choice. Every changed side improved against its own policy baseline. [CSNTM report, page 21](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=21)

The two image-only inspections covered every side where the fixed 640-pixel page-wide recovery changed the layout. Both found 383 central matches before recovery and matched all the body centers they marked afterward, 645 in one review and 646 in the other. Wide-crop experiments on the GA 036 holdout reduced strict raw CER from **85.95% to 63.22%** with the 640-pixel detector after isolating the writing area. The same layout with the local lowercase edition scored **56.91%** against the unchanged reference. [CSNTM report, pages 24–25](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=24)

Isolating the writing width before learned detection cut strict raw CER from **33.64% to 26.31%** for the 640-pixel detector on 575 sides outside GA 036. Some folios still lost whole groups of lines. In the retrospective 676-side comparison, retaining the full-width result when isolation lost at least four crops and more than 15% of the full-width count lowered pooled CER to **29.60%** from **30.08%** with isolation alone. On 16 independently reviewed sides, the guarded result scored **14.51%** versus **14.42%** with full-width detection, so isolation is opt-in. [CSNTM report, page 26](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=26)

At the application’s 12-megapixel budget, guarded isolation and page-wide recovery reached **29.34%** on the same 676 sides, from **39.01%** at full width. On the separate 82 sides, they reached **18.63%**. Two independent image-only reviews of Duke 140v found **23/32 → 32/32** matched body lines, while OCR on the 23 shared lines emitted 62 fewer characters. The page gained 19 edits overall. A diagnostic replay that retained the common readings gave four fewer edits than isolation alone. [CSNTM report, page 27](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=27)

A local NOMIKOS pilot trained on 72 GA 036 lines reduced strict raw CER from **63.22% to 33.35%** on 89 held-out sides of that manuscript with the geometry held fixed. All 89 improved. On 90 sides of four other manuscripts, the pilot increased CER from **19.48% to 20.02%**. The package is private and manuscript-specific. [CSNTM report, page 28](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=28)

Training the detector on Basel, Bezae, GA 1582 and Walters GA 2372 lowered strict CER from **38.99% to 35.45%** on 676 archival sides when both 640-pixel models used the same layout stages. With guarded isolation and recovery enabled for both, the earlier detector scored **29.32%** and the four-manuscript detector scored **28.55%**. The latter improved 425 sides and worsened 232. [CSNTM report, page 30](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=30)

On Basel's 20 sides, local recovery reduced raw deletions from **6,425 to 1,791**. Insertions and substitutions both increased, while the overall score fell from **25.56% to 11.25%**. The stock output scored **40.75%** and matched all reviewed body lines. Its reported minimum-edit alignment included 5,128 substitutions involving diacritics alone. The folio-level plot shows line coverage separately from strict CER. [CSNTM report, page 31](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=31)

On eight additional sides from GA 1210 and GA 032, the four-manuscript detector scored **31.49%** using local NOMIKOS, compared with **37.88%** for the earlier detector and **55.51%** for stock eScriptorium + Kraken. Body-line matches were **205/208**, **186/208**, and **202/208**, respectively. The newer detector's GA 032 subtotal was worse than LeviathanText's earlier layout. [CSNTM report, page 32](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=32)

On 676 sides, 3- and 12-megapixel layout previews scored **29.22%** and **29.32%** with the same full-resolution local recognition. The smaller preview worsened 335 individual sides. CPU inference was faster on the measured crop workload than the tested Core ML and WebGPU paths. On 594 sides, prioritizing about a fifth of pages by low NOMIKOS confidence concentrated **28.27%** of character edits in that group. On 82 reserved sides it concentrated **33.10%**. [CSNTM report, pages 33–34](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=33)

On the same 20 Basel scans at 12 megapixels, the earlier guarded detector matched **746/760** and the four-manuscript guarded detector **738/760**, with Welsby CER of **12.54%** and **12.33%**. Both geometry sets required local fallback for all rows because neither matched an exact archived Neon batch. The earlier native-resolution recipe could reuse 109 archived rows on four sides. [CSNTM report, page 35](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=35)

With the same 594 photographs repeated under 49 conditions, including the neutral scan, line recovery reduced strict CER from **70.80% to 68.56%** with published NOMIKOS. Each of the 49 conditions improved. Separate comparisons tested Basel-and-Bezae adaptation in 27 conditions and the earlier 640-pixel detector and page-wide recovery in 13. [CSNTM report, page 36](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=36)

The GA 036 adaptation that rehearsed Basel and Bezae training lines scored **25.09%** on 664 eligible sides on fixed four-manuscript layouts, compared with **28.11%** for the initial checkpoint. On the 575 sides outside GA 036 it scored **24.19% versus 24.46%**. On GA 036, the manuscript-only adaptation had the better score of **32.85%**, compared with **34.11%** for rehearsal. [CSNTM report, page 37](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=37)

An experimental split of oversized interior crops improved Duke 128v and 146r. In a separate 668-scan geometry check, it recovered seven physical bands on GA 333 183v and generated a false split across columns on GA 1241 191r. The independent gutter controls showed that damaged and dark-fold scans still need care. Reducing ordinary padding on the corrected Duke crops worsened CER on all four tested sides. [CSNTM report, page 38](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=38)

On the same 17,042 local NOMIKOS crops, experimental wider CTC decoding lowered pooled strict CER from **29.34% to 28.94%**, and retrying the lowest-confidence quarter scored **29.22%**. Reused decoder buffers preserved every output and cut measured decoding time from 72.93 to 36.69 seconds. On four Duke sides, correcting the slope of the recovered split crops reduced strict CER from **53.54% to 49.29%**. [CSNTM report, pages 39–40](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=39)

Ten further unmarked sides have paired archived stock and local automatic results. The local workflow had lower aggregate CER on GA 1319, GA 1241 and Bezae. On the framed Duke 130r scan, the standard local workflow scored **70.34%** and stock scored **66.83%**. A separate slope trial after body recovery lowered local CER from **32.09% to 23.10%** on eight affected sides. [CSNTM report, pages 41–42](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=41)

The opt-in sloped body recovery command reached **33.74%** on the same framed Duke 130r scan with the same mixed NOMIKOS checkpoint. It matched **30 of 31** independently marked lines at the two-of-three-point threshold, from 18 with the standard local layout. Archived stock matched 26 at that threshold and 31 at the one-point threshold. The command generated separate PAGE and slope manifest files and left the existing layout available. [CSNTM report, page 43](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=43)

On 594 archival sides, the current detector with local NOMIKOS had lower strict CER than the earlier guarded layout under all 13 tested scan conditions. Applying blur solely to recognition pixels increased edits outside GA 036 and worsened CER on the separate 82 sides. The report lists the absolute score and separates the geometry effect from the optical effect. [CSNTM report, pages 44–45](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=44)

The optional sloped workflow improved all 47 changed stress exposures across three local NOMIKOS checkpoints. The 47 exposures represent 29 photos. In a separate source-only check, 104 of 105 marked line centers matched after recovery, up from 48. Six transformed GA 1320 cases still included writing from the facing leaf. A compatible saved crop on Basel 278v lowered strict errors from 188 to 164 without changing the other 37 readings. [CSNTM report, pages 46–47](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=46)

A 33-minute local workspace trial verified 132 complete workflows and preserved each synthetic correction and review across retries. On a copy with 132 projects, the project-scoped line API returned equivalent responses with a median of 1.14 ms, down from 129.98 ms for the global lookup. A separate browser replay verified the scoped request on an opened review line. In a 36-minute concurrent trial, all 98 synthetic corrections survived an API restart, including both intended writes after each of 24 shared-project version conflicts. [CSNTM report, page 48](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=48)

An optional width trim after sloped recovery reduced strict CER from **44.17% to 24.13%** on simulated scans of three GA 1320 sides held out from trim-rule tuning. All six changed exposures were simulated. The trim preserved the vertical crop extents and slope mapping. On GA 1256 image 1170, a separate experimental rule found nine body rows where the original layout had three fused bands. That image lacks a verified full reference for strict CER. [CSNTM report, page 49](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=49)

On the same 20 Basel sides and 49 scan conditions, the current guarded detector had lower raw strict CER in **45 of 49** conditions. On the 12 outside NOMIKOS fitting, it led in **41 of 49**. The earlier layout performed better under some strong rotations. The assessment used standard PAGE coordinate precision, matched the original unmodified-scan outputs and scored 1,960 detector and scan results independently. [CSNTM report, page 50](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=50)

Two archived direct Google runs produced different raw text for **86 of 143** byte-identical Basel crop images. Their recorded optical template matched, with batch sizes and sessions differing. Their saved strict full-page scores were **35.48% and 36.22%**. Replay checks the full ordered batch and optical settings, and can use local NOMIKOS when no unambiguous archived match exists. [CSNTM report, page 51](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=51)

Training the layout detector with ±1.25° versions of the same source photos improved strict CER on the 676 held-out photos rotated by −1.50° (**35.21% to 33.31%**) and +1.50° (**33.87% to 32.79%**). The same change worsened the unmodified photos (**28.55% to 28.72%**). On a simulated −1.50° scan of Basel 277v, the augmented layout matched 37 of 38 reviewed body lines, up from 31. The augmented detector remains experimental. [CSNTM report, page 52](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=52)

The opt-in fused-slope selector tries the alternate when it finds coherent writing slope and an oversized primary crop. It switches when the alternate emits at least as many crops and shortens the tallest crop. Strict CER on the 676 unmodified scans fell from **28.55% to 28.13%**. Across the unmodified and two rotated conditions it improved 157 of 198 switches and worsened 41. On the 20 unmodified Basel scans at 12 megapixels, it improved raw CER from **12.49% to 11.76%**, with the only switch on a side used in fitting. [CSNTM report, page 53](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=53)

The ordinary CLI reproduced the opt-in result on 82 held-out Sinai GA 1241 and GA 1319 sides in all three scan conditions. Strict CER on the original scans fell from **17.31% to 16.95%**, with all five switches improving. On the other 594 original scans, the production layout service verified 14,073 saved ordered PAGE polygons and scored **31.66% before and 31.22% with the option**. The separate 3- and 6-megapixel CLI checks on the 82 sides also improved CER. A local concurrency trial saved exactly one layout in each of 59 simultaneous pairs and preserved each result on retry. [CSNTM report, page 54](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=54)

## PAGE handoff to an existing eScriptorium document

The opt-in LeviathanText PAGE export sends machine readings into a separate transcription in an existing eScriptorium document. It restores the line IDs and registered image filename from the attached original PAGE. Four disposable cases used saved Neon raw or edition readings for Basel 279r and Bezae 81v. With override disabled, the stock parser preserved 142 of 142 existing line and review records, all four region types, and all 142 line types. It imported all 140 nonempty machine records and 4,905 case-sensitive scalars into their new transcriptions. The sealed Apple Silicon CLI reproduced the export on all four inputs. [LeviathanText export instructions](../../../README.md#send-machine-readings-back-to-escriptorium) · [Evidence](Stock-Kraken-comparison-evidence.zip)

## December 5–6 offline improvement study

Retaining healthy crops during an optional fused-line recovery lowered strict full-page CER from **28.13% to 28.09%** on 676 original scans. Sixteen sides improved and the rest tied. On simulated rotations, the option helped 73 affected sides and increased errors on 16. The existing stock eScriptorium and Kraken measurements remain the application comparator. [CSNTM report, pages 55–56](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=55)

On four Codex Alexandrinus sides, learned two-column detection with the optional tilted-gutter recovery lowered strict full-page CER from **81.03% to 42.89%** with mixed NOMIKOS. On 79r it recovered **102 of 102** reviewed body rows, up from 34 with ordinary learned columns. The score compares the complete automatic reading against the published IGNTP editorial reference. The new Alexandrinus and Boreelianus tests compare local LeviathanText options. [CSNTM report, pages 57–58 and 60](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=57)

On two reserved Alexandrinus sides, adapting NOMIKOS with rehearsal lowered supplied-line CER from **37.95% to 25.45%** and full-page CER from **46.51% to 36.86%** on unchanged automatic crops. On 676 original sides from nine other witnesses, the mixed model had lower overall CER (**28.13%** versus **28.78%**). Local insertion-only word division improved all ten Alexandrinus edition drafts and slightly increased errors on the nine-witness panel. The default local recognizer remains mixed NOMIKOS. [CSNTM report, pages 58, 60 and 62](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=58)

LeviathanText now keeps verified Neon batch receipts after interruption and can replay complete saved readings directly into an existing workspace. Across 15 input layouts from Basel, Walters, Sinai and Duke it restored **407 exact readings** to the original line IDs and preserved the seeded editorial revisions across retries. These checks made zero new Neon requests. [CSNTM report, pages 59 and 63](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=59) · [Strict counts](CSNTM-LeviathanText-Neon-2026-12-04-counts.json)

With a retrospective ceiling of **$0.30** on held-out Walters GA 2372, using saved low-confidence batches gave **32.63%** strict full-page CER, compared with **32.93%** for cheapest-first, **33.73%** for the mean uniform allocation and **38.98%** for NOMIKOS alone. Basel favored cheapest-first. The test reused all 224 original optical crop images across the two manuscripts and made zero new Neon requests. Historical cost reflects only the original requests. [CSNTM report, page 64](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=64)

On four new Codex Koridethi sides, automatic LeviathanText with mixed NOMIKOS scored **66.88%** strict full-page CER with the opt-in gutter recovery, compared with **77.76%** for full-width LeviathanText and **95.44%** for stock eScriptorium + Kraken. On 48 shared supplied lines, strict CER was **64.31%** for mixed NOMIKOS, **61.95%** for the partial adaptation blend and **123.90%** for stock. The benchmark uses the published ECM editorial reference. Its encoded case and marks can differ from the manuscript’s ink. [CSNTM report, page 66](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=66)

An editor-supplied gutter reached **216 of 221** ordered body rows on the same Koridethi sides. Full-page CER was **62.10%** with mixed NOMIKOS and **59.19%** with the partial adaptation blend at native layout resolution. The workspace verified all 228 emitted line polygons after saving and reloading the four layouts. [CSNTM report, page 67](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=67)

On three held-out manuscripts, reviewing the lowest-confidence fifth of supplied lines reached a mean **23.37%** of character edits, compared with **19.81%** for uniform selection. Prioritizing the longest readings reached **24.98%** and required reviewing more reference characters. The simulation assumes every error on a selected line is corrected. [CSNTM report, page 68](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=68)

### Four-column Codex Sinaiticus comparison

The four identical scans from the Lake photographic facsimile contain **768** body lines and **12,511** reference characters in the published IGNTP editorial transcription. Stock eScriptorium + Kraken won the pooled automatic comparison and led on three sides. Automatic LeviathanText led on 251v. [Historical scans](https://archive.org/details/per_the-ancient-biblical-manuscripts_codex-sinaiticus-new-te_helen-and-kirsopp-lake) · [IGNTP John transcription](https://itseeweb.cal.bham.ac.uk/iohannes/download.html)

| Workflow | 250v | 251v | 254r | 255r | Pooled strict full-page CER | Ordered source landmarks |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Stock eScriptorium + Kraken, automatic | 79.29% | 80.27% | 80.39% | 76.81% | **79.18%** | 45/139 |
| LeviathanText + mixed NOMIKOS, automatic | 81.76% | 77.89% | 97.41% | 93.98% | **87.76%** | 30/139 |
| LeviathanText + mixed NOMIKOS, three editor-marked gutters | 44.01% | 38.71% | 44.19% | 62.06% | **47.32%** | 131/139 |

The stock workflow reached **130 of 139** visual body landmarks before accounting for emitted reading order. Its strict CER uses the original application output. LeviathanText’s automatic two-column option also fell back to full-width crops on these four-column pages. Three editor-supplied gutters separated the writing columns and yielded **47.32%** with native layout and **46.26%** at a 0.9 MP detection preview. Both used original image pixels for OCR. The four native layouts and the mounted workspace preserved **689** source-frame polygons. The faint fourth column on 255r still missed rows. These pages supply visual landmarks for layout. Supplied-line CER requires independently frozen shared line polygons. [CSNTM report, page 69](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=69)

### Local decoding and runtime

An experimental Greek character prior reduced CER from **28.15% to 26.25%** on 672 archived layouts and from **48.72% to 43.20%** on 38 supplied Boreelianus lines. It raised current automatic Koridethi CER from **66.88% to 67.73%** on identical crops. The ordinary greedy decoder remains the default. The 12 annotated blank patches exposed false insertions in every decoder arm. [CSNTM report, page 70](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=70)

Project-scoped recognition lowered warmed median latency from **249.1 ms to 185.3 ms** for an editor on a 45-project test fixture. Both routes returned the same responses and persisted the same readings and confidence over 5,080 repeated line exposures. Direct PNG hashing reduced the tested Basel crop stage’s median managed allocation from **16.60 MB to 0.066 MB** and reproduced all 580 tested fingerprints. The crop stage’s observed latency variation exceeded its small median timing difference. [CSNTM report, page 71](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=71)

### Four more Sinaiticus folios

On held-out 256r, 257r, 257v and 258v, ordinary LeviathanText scored **73.32%** strict full-page CER and stock eScriptorium + Kraken scored **80.24%** on the same images. Three editor-marked gutters scored **49.01%**. Choosing four columns and accepting the workspace’s suggested positions scored **49.10%**. It recovered **102 of 111** reviewed marks in order, compared with **43** for stock and **40** for automatic LeviathanText. The underlying OCR and optical input photos were fixed across the LeviathanText choices. [CSNTM report, page 72](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=72)

Across all eight Sinaiticus sides, the pooled automatic comparison was **79.72%** for stock and **80.37%** for LeviathanText. The workspace suggestion with the column count supplied scored **48.06%**. Both folio groups use the same witness, historical imaging source and strict editorial scoring convention. No new paid OCR was used. [CSNTM report, same eight folios](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=69)

### Three-column Codex Vaticanus comparison

On the complete historical photograph of p. 1352, stock eScriptorium + Kraken scored **80.43%** strict full-page CER. Ordinary automatic LeviathanText scored **76.01%** and its automatic two-column option scored **66.57%**. With two editor-marked gutters, the three-column workflow scored **49.96%** and recovered all **21** sampled body marks in order. Stock found all **21** landmarks, with **14** preserved in its emitted order. The same mixed NOMIKOS weights and original pixels were used for all LeviathanText layout arms. [Sitterly’s 1914 photographic plate](https://archive.org/details/cu31924096083401/page/n102/mode/1up) · [CSNTM report, page 73](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=73)

On p. 1375, stock preserved **8 of 18** sampled marks in order and the operator-guided local workflow preserved **18 of 18**. The historical publication removed six rows at the top of each column, so this test covers only the visible geometry. The strict editorial reference for p. 1352 contains all 126 body rows, with accents, punctuation, case and line breaks scored. [Kenyon’s 1903 photographic plate](https://archive.org/details/ourbibleancientm00keny/page/n182/mode/1up) · [IGNTP John reference](https://itseeweb.cal.bham.ac.uk/iohannes/download.html)

### Supplied lines and scan changes in Sinaiticus

On **48 shared supplied lines** from the four held-out Sinaiticus sides, strict supplied-line CER was **85.99%** for stock eScriptorium + Kraken, **76.39%** for published NOMIKOS, **47.86%** for mixed NOMIKOS, and **44.75%** for the private partial-adaptation blend. The systems received identical source images, polygons, and baselines. All 192 line scores were independently verified. [CSNTM report, page 74](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=74)

On versions of those four photos with a simulated **+1.50°** rotation and reduced contrast, the automatic workflow scored **99.43%** strict full-page CER and the candidate workspace suggestions scored **50.49%** with the four-column count supplied. A separate detector-only contrast experiment on the earlier four sides improved CER but added out-of-body crops. The conservative add-only version kept all 689 crops, saved 54 edits, and matched no additional reviewed landmarks. [CSNTM report, page 75](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=75)

### PAGE layouts for a new recipient document

Stock eScriptorium imported the new standard PAGE 2019 output for one Vaticanus side and one Sinaiticus side. It preserved **323** registered line IDs, masks, baselines and their reading order, plus **nine** current diplomatic fixture readings. A separate native round trip validated **12** exported layouts and **1,867** lines against the official schema. The integer layouts kept every point, and the preview-derived layouts shifted by less than half a source pixel per axis. [CSNTM report, page 76](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=76) · [Export instructions](../../../README.md#export-a-layout-to-a-new-receiving-document)

### Strict scoring and a blind four-column comparison

Accents, punctuation, case, spaces and emitted line order count in the primary CER. A separate formatting sensitivity check retained the same output text and geometry. The ordering of the paired workflows held under every tested convention on the two supplied-line panels and the two full-page panels. On the Koridethi supplied lines, the combined formatting projection reduced the stock edit count from 788 to 692 and reduced the reference from 636 to 531 characters, increasing the reported ratio. [CSNTM report, page 77](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=77)

On four further Sinaiticus sides (252v, 253v, 258r and 259r), the automatic four-column option with local mixed NOMIKOS scored **46.58%** strict full-page CER. Stock eScriptorium + Kraken scored **79.39%** and LeviathanText’s earlier automatic option scored **81.19%** on the same photographs. The four-column option received no column count or gutter positions. It matched **104 of 111** reviewed body landmarks in reading order, compared with **37** for stock and **29** for the earlier local option. The paired primary set contains 12,985 reference characters from the same witness and historical imaging source. [CSNTM report, page 78](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=78) · [Strict counts](CSNTM-LeviathanText-Neon-2026-12-04-counts.json)

The same local option scored **47.58%**, versus **79.61%** for stock, across all 12 Sinaiticus sides. Eight sides were available during development or earlier validation. The automatic four-column option applies to single-page photos up to a width-to-height ratio of 4:3. Editor-marked gutters remain available for wider page frames. [CSNTM report, page 78](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=78)

In local workspace trials, project-scoped requests reduced median line-crop lookup from **48.02 ms to 13.23 ms** across 47 projects, ordinary layout from **177.23 ms to 77.88 ms** across 75 projects, and controlled review recording from **78.02 ms to 2.92 ms** across 96 projects. Paired requests produced equivalent reviewed responses and persisted geometry, and actual mounted-editor checks verified the new routes. [CSNTM report, page 79](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=79)

Sorting copies of the original stock readings by the marked columns lowered the separate Sinaiticus diagnostic from **79.39% to 55.29%**. The diagnostic preserved every line string and crop, including blanks and extra detections. Automatically emitted stock output remains the primary measurement. On 76 unique body marks that both automatic workflows reached, stock made **668** edits and mixed NOMIKOS made **539** against **1,215** reference characters. Each used its own automatic crops, and this subset favors lines both systems reached. [CSNTM report, page 80](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=80)

Archived replay on Basel 279r now publishes a complete review CSV in one step. Permission and file-size failures left no partial final file. Restoring permission or removing the quota allowed the same command to export all **27** exact saved readings without another workspace change. An injected late collision preserved the competing file. [CSNTM report, page 81](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=81)

### Three-column transfer to GA 053

On four original Bayerische Staatsbibliothek folios of the Luke catena, stock eScriptorium + Kraken led on positional coverage with **83/84** landmarks and preserved **41/84** in reading order. Ordinary LeviathanText recovered **28/84** in order. Selecting three columns and accepting the editable suggestions raised that to **70/84**. Manual gutter positions reached **71/84**. The four pages support geometry and reading-order scoring. Their mixed Gospel lemmata and scholia lack a verified full-page reference for CER. The same workspace option scored **50.53%** strict full-page CER on the separately verified Vaticanus p. 1352. [Library photographs](https://www.digitale-sammlungen.de/en/view/bsb00058830) · [CSNTM report, page 82](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=82)

The automatic four-column preflight returned the same decisions and evidence values across **1,364** measured previews while its warmed median fell from **16.17 ms to 7.86 ms**. On 150 real local NOMIKOS line exposures, coefficient preparation reduced median managed allocation from **60.68 MB to 40.48 MB**. The recognition text and confidence outputs were identical on those exposures. [CSNTM report, page 83](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=83)

The first automatic four-column check led the earlier local workflow under all eight repeated scan conditions on the earlier validation folios 256r, 257r, 257v and 258v. On simulated **+1.50° rotation and reduced contrast**, strict full-page CER fell from **99.43% to 50.84%**. The first check abstained on 258v under both simulated negative rotations. [CSNTM report, page 84](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=84)

The workspace rendered the same verified PNG and frame in one request on six mounted manuscript sides. On the original GA 053 235r JPEG, the ready time fell from **1,017 ms to 520 ms** in the paired browser check and all 91 saved line polygons remained exact. The persisted review queue also reproduced its earlier content and order on 540 matched checks while looking up each line’s latest reading in one pass. [CSNTM report, page 85](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=85)

The updated rule kept valid but sparse columns on 258v under both negative rotations. At the larger preview on the **−1.50°** variant, strict full-page CER fell from **95.88% to 65.58%** and ordered matches rose from **4 to 19 of 27**. On 255r at the smaller preview it recovered **23 of 31** reviewed marks in order, up from 9. The separate paper-width guard removed all 46 previous false four-column decisions across 144 camera-frame controls. [CSNTM report, page 86](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=86)

### Modern visible-light photographs of Sinaiticus

On four modern British Library photographs, automatic LeviathanText with mixed NOMIKOS scored **36.08%** strict full-page CER and stock eScriptorium + Kraken scored **80.26%**. Both received identical source images and were scored against 12,755 verified editorial reference characters. Stock placed **110/112** reviewed landmarks by position and preserved **40/112** in reading order. LeviathanText preserved **108/112** in order without a supplied column count or guides. [British Library John catalogue](https://searcharchives.bl.uk/catalog/041-002481772) · [CSNTM report, page 87](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=87)

On the three physical folios also included in the historical Lake panel, LeviathanText scored **49.56%** on the historical photographs and **37.31%** on the modern photographs. Stock scored **79.38%** and **80.64%** on the same two acquisitions. All 9,449 reference characters were identical across the three paired physical folios. The photos differ in color, size, framing and acquisition history. [CSNTM report, page 87](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=87)

On the same **48 supplied modern lines**, stock eScriptorium + Kraken scored **72.03%** strict CER, published NOMIKOS **73.18%**, mixed NOMIKOS **31.42%**, the partial blend **29.89%**, and the Alexandrinus rehearsal checkpoint **28.48%**. Stock’s standard PAGE importer preserved all 48 IDs, masks and baselines. On the same 752 fixed local automatic crops, the Alexandrinus checkpoint scored **30.80%** full-page CER, compared with **36.08%** for mixed NOMIKOS. The broader nine-witness panel still favored mixed NOMIKOS as the default. [CSNTM report, page 88](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=88)

On the same four modern pages, the local insertion-only edition draft lowered strict full-page CER from **35.59% to 33.35%** with mixed NOMIKOS and from **30.31% to 28.50%** with the Alexandrinus rehearsal checkpoint. The standard edition-draft validator accepted every proposal and retained each raw source reading separately. Rebuilding the spacing on a separate copy scored **28.12%** with the rehearsal checkpoint. The raw OCR comparisons use their emitted text and order. [CSNTM report, page 89](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=89)

The verified JPEG band reader returned exact PNGs for all **421** protected source excerpts from four original GA 053 photographs. Paired local imaging fell from **45.92 ms to 28.03 ms** at the median. A separate 24-crop process used **214.66 MB** of peak resident memory with full decoding and **80.05 MB** with band decoding. The code validates the registered frame from the same bytes used for the crop and verifies any recorded SHA-256. [CSNTM report, page 90](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=90)

In a separate body-row recovery experiment, Alexandrinus 80v already had a crop touching each of the 102 reviewed rows. Only **59/102** had distinct crops in order, and one crop enclosed 21 adjacent rows. Whole-body recovery separated **102/102** and lowered strict full-page CER from **65.10% to 46.64%**. On the three affected GA 053 columns, dense ordered row recovery improved from **83/126 to 126/126**. The Alexandrinus recovery replaced every original crop and remains experimental. [CSNTM report, page 91](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=91)

On the same automatic crops of all 12 historical Sinaiticus photographs, mixed NOMIKOS scored **47.58%**, the partial blend **44.92%**, and the Alexandrinus rehearsal checkpoint **43.62%** strict full-page CER. The rehearsal checkpoint improved each historical photograph and each of the four modern photographs relative to mixed NOMIKOS. The two acquisitions depict the same manuscript. The broader multi-witness result still supports mixed NOMIKOS as the default. [CSNTM report, page 92](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=92)

Across **288** paired protected API requests on GA 053, the exact PNG returned faster every time with the final API. Median time fell from **46.03 ms to 29.69 ms** with one reader and from **50.79 ms to 33.21 ms** with four concurrent readers. The full loopback measurement includes authorization, capture verification and delivery of the complete response. The database stayed identical. [CSNTM report, page 93](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=93)

The experimental Alexandrinus 80v recovery kept **37** proven single-line crops exactly and still separated **102/102** physical rows. Native strict full-page CER fell from **65.10%** with the ordinary layout and **46.64%** with full body replacement to **44.73%** with safe retention. At the smaller preview the result was **44.58%**. The three recovered GA 053 columns still matched **126/126**, and all 70 abstaining exposures in the gated comparison kept their existing crop geometry and order. The separate Boreelianus 200v control abstained in both columns at both preview sizes. These fixed-column experiments used local NOMIKOS. [CSNTM report, page 94](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=94)

Removing any one Sinaiticus side left a strict full-page advantage of **42.09–48.63 percentage points** on the modern photos and **29.53–36.07 points** on the blind historical photos. Both supplied panels favored mixed NOMIKOS in each writing column. The eight full-page observations cover seven physical leaves. The 96 supplied observations represent 84 physical rows, with 12 on 258v photographed twice. [CSNTM report, page 95](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=95)

On six GA 1187 and GA 1228 pages with fixed columns, ordinary layout recovered **288/288** marked body rows in order and emitted 18 additional crops. Seven contained additional writing, nine were body-stroke fragments, and two were uncertain. On the preselected review panel, the local queue placed **17/18** additional crops and one of 36 main-text controls in its first 18 entries. The geometry and all crops were preserved, including five with visible ink and empty OCR. [CSNTM report, page 96](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=96) · [GA 1187 source](https://www.loc.gov/item/00271078195-ms/) · [GA 1228 source](https://www.loc.gov/item/00271078596-ms/)

On eight frozen Sinaiticus 258v lines, four local checkpoints produced identical raw text before and after a padded PNG round trip. Tight unmasked and tight masked crops of the same dimensions gave different readings in all **32** checkpoint and line pairs. The Alexandrinus rehearsal model scored **47.97%** with ordinary padding and **60.16%** on the exact masked PNGs prepared for Neon. The test used local recognition throughout. [CSNTM report, page 97](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=97)

Across 96 supplied-line exposures, ordinary padding lowered strict CER by **6.49 to 13.67 percentage points** compared with tight masked crops across the four local model and acquisition groups. Padded PNG encoding preserved all **192** raw readings. The eight photographs depict **84** physical rows of one manuscript, including 12 lines on 258v visible in both acquisitions. This measures local NOMIKOS crop sensitivity. [CSNTM report, page 98](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=98)

The earlier pinned LeviathanText build completed **96 cycles** over four hours with three scheduled API restarts. An independent check of **288** disposable projects found all **24,384** raw readings, **960** editorial revisions and **480** controlled reviewer corrections exact. Five authenticated browser checkpoints verified 33 editor opens on the repeated manuscript set. This test measures workspace retention on three physical pages from GA 1187 and GA 1228. [CSNTM report, page 99](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=99)

The ordinary **12 px** vertical padding cap won on the frozen Sinaiticus development set. On the held-out witnesses, **16 px** improved Koridethi and Boreelianus but increased edits on Alexandrinus. **8 px** increased CER on all four witnesses. Across **386** supplied-line exposures, the normal crop reproduced every prior raw local reading, and the preset selection rule kept the 12 px default. [CSNTM report, page 100](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=100)

The final Mac build completed **30 cycles** over 90 minutes with two scheduled API restarts. All **90** standard PAGE exports preserved the source frame, manuscript reading order and recorded edits, and passed schema validation. The independent audit matched **29,880** raw readings, **660** editorial revisions and **330** controlled reviewer corrections. The mounted browser checked **60** exact crop images and four scoped accepts. All stale frame and stale revision tests preserved the stored data. [CSNTM report, page 101](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=101)

The last **132-minute** workspace trial verified **8,016** local NOMIKOS rows and **1,008** saved Neon readings exactly across **120** disposable projects. It preserved **96** controlled editorial revisions through two restarts. All **48** retries kept their versions, **48** existing CSV paths were preserved, and **24** required-split abstentions made no write. The browser checked **19** exact source excerpts across four checkpoints. [CSNTM report, page 102](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=102)

The full ten-hour run ended at **4:21 a.m. Central on December 6, 2026**. It incurred **$0** new Neon spend. The Mac build passed **4,475** backend tests and **1,322** browser tests. The three timed trials independently checked **498** disposable projects. The direct manuscript comparison retains stock eScriptorium + Kraken as the comparator. [Ten-hour results](CSNTM-LeviathanText-Neon-2026-12-04.pdf#page=103) · [Verified counts](CSNTM-LeviathanText-Neon-2026-12-04-counts.json)
