# CSNTM benchmark supplement

LeviathanText’s edition draft led the fixed eScriptorium + Kraken workflow on both fresh manuscript sets. The largest gain was on Codex Bezae, where word division lowered full-page character error rate (CER) from 20.91% to 5.45% on the same saved readings. On Basel GA 1, the optical reading already supplied spaces. Line detection and matching the reference’s accent policy accounted for larger opportunities there. [CSNTM report](Greek-manuscript-recognition-for-CSNTM.pdf) · [Count evidence](Stock-Kraken-comparison-evidence.zip)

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

The frozen LeviathanText 384-pixel row detector matched 127 of 152 Basel body lines on 279r–280v with 130 detections, recovering 33 more matches than projection. The next OCR comparison should use the native LeviathanText recognizer on those emitted rows and repeat the layout and OCR test on a separate holdout. [Geometry evidence](Stock-Kraken-comparison-evidence.zip)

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

## PAGE handoff to an existing eScriptorium document

The opt-in LeviathanText PAGE export sends machine readings into a separate transcription in an existing eScriptorium document. It restores the line IDs and registered image filename from the attached original PAGE. Four disposable cases used saved Neon raw or edition readings for Basel 279r and Bezae 81v. With override disabled, the stock parser preserved 142 of 142 existing line and review records, all four region types, and all 142 line types. It imported all 140 nonempty machine records and 4,905 case-sensitive scalars into their new transcriptions. The sealed Apple Silicon CLI reproduced the export on all four inputs. [LeviathanText export instructions](../../../README.md#send-machine-readings-back-to-escriptorium) · [Evidence](Stock-Kraken-comparison-evidence.zip)
