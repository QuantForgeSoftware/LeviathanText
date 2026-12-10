# A 48-hour plan for LeviathanText with Gemini 4 Neon

Improve LeviathanText’s own page detection, optical recognition and edition drafts. The head-to-head benchmark uses eScriptorium v26.10 with the published GreekHTR NFD Kraken checkpoint as its sole competing workflow. Pin the release, checkpoint, preprocessing, layout and recognition settings for each cohort. Use the original eScriptorium output in the comparison and run each application with its native layout on full pages.

## Progress as of December 2, 2026

**Seven of eight original checkpoints are complete.** The initial study covered six Bezae and four Basel sides. The continuation added four fresh sides from each witness. The timed editorial review remains open.

- [x] **0–4 h** — Fix the source photographs, reference transcriptions, edition conventions, scoring scope and baseline versions before running the comparison.
- [x] **4–10 h** — Deliver a lowercase draft preview and export with provenance. Keep the raw optical reading available beside the edition draft. [Edition draft instructions](../../README.md#lowercase-edition-drafts)
- [x] **10–22 h** — Add validated word division. Record source-scalar offsets and require that removing the proposed insertions recovers the exact raw string. Fall back to the lowercase draft when a proposal fails validation. [Edition draft instructions](../../README.md#lowercase-edition-drafts)
- [x] **22–30 h** — Measure LeviathanText’s native layout on the same unmarked photographs used by the competing workflow. Audit missed, split, merged and reordered rows against reviewed line geometry.
- [x] **30–42 h** — Score supplied lines and full pages against the fixed references. Measure the effect of lowercase, validated spacing and edition conventions on LeviathanText’s saved optical text.
- [x] **30–42 h** — Score the fixed LeviathanText workflow on the fresh Basel and Bezae holdouts against stock eScriptorium + Kraken. Keep the two witnesses and both input conditions visible in the results.
- [x] **42–48 h** — Recompute strict scores independently and publish the CSNTM report with methods, source attribution and cost evidence. [CSNTM report](../evaluation/csntm-greek-htr-2026-12-01/Greek-manuscript-recognition-for-CSNTM.pdf) · [Methods and results](../evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md)
- [ ] **42–48 h, conditional on two qualified Greek readers** — Finalize masked packets for the two fixed workflows, counterbalance folio assignments and measure minutes per accepted page and critical errors.

The six original Bezae test sides, 60v–65v, gave **8.18%** strict full-page CER for the native LeviathanText edition draft, compared with **22.50%** for its lowercase-only output and **47.60%** for stock eScriptorium + Kraken. The edition draft exceeded the original two-percentage-point improvement target. [Earlier holdouts](../evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md#earlier-new-testament-holdouts)

### Fresh comparison

| Workflow | Bezae 81v–84v supplied | Bezae full page | Basel 279r–280v supplied | Basel full page |
| --- | ---: | ---: | ---: | ---: |
| LeviathanText + Neon with lowercase and validated word division | **2.76%** | **5.45%** | **33.39%** | **38.38%** |
| Stock eScriptorium + Kraken, GreekHTR NFD | 61.71% | 52.41% | 43.70% | 41.16% |

Strict NFC CER counts case, accents, punctuation, whitespace and page line breaks. The supplied condition uses the same reviewed line locations. The full-page condition starts from identical unmarked photographs and keeps each application's emitted line order. [CSNTM comparison and scoring protocol](../evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md)

### LeviathanText follow-through

- [x] Compare word-division results for the same Bezae optical text. The expanded local classifier lowered strict full-page CER from **20.91%** with lowercase alone to **11.83%** using saved text. The hosted Neon proposal had access to the image crops and scored **5.45%**. [Word-division results](../evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md#leviathantext-word-division)
- [x] Check pitch and breathing policy on the saved native LeviathanText Basel drafts. With the reference and strict scorer fixed, omitting five specified Greek pitch and breathing marks from the draft yielded **11.79%** supplied-line and **20.86%** full-page CER. The opt-in Welsby profile additionally applies that edition’s punctuation and sigma conventions. [LeviathanText edition profile](../../README.md#welsbys-edition-of-john)
- [x] Confirm the source-preservation path in the installed application. Keep the original reading, proposed word boundaries and exact source identity available for review. [Edition draft instructions](../../README.md#lowercase-edition-drafts)
- [ ] Improve native column separation and line recovery on Basel-like pages. The fresh Basel projection matched **94 of 152** reviewed body lines and had **29** likely merges. Tune a LeviathanText detector or crop rule on separate development pages, then freeze it before the next holdout. [Layout results](../evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md#leviathantext-line-detection)
- [ ] Evaluate LeviathanText-only crop and reading-order changes on fresh scans, including headings, facing-page ink and marginal writing. Keep every automatic output in full-page scoring and report body-line recovery, strict CER and edits by folio.
- [ ] Recheck per-page latency, provider token counts and cost after freezing a candidate. Use direct Google billing for hosted tests and preserve the **$5** reserve.
- [ ] Repeat the fixed-baseline comparison on an unseen witness before making a broader manuscript claim.

### December 3 offline verification

- [x] Reproduce all 130 frozen Basel detections and every ordered crop in the 18 image batches. Check for identical previously metered batches. None of the 48 archived direct batches checked matched a new ordered batch.
- [x] Compare the two native layouts using the same stock and Basel-fitted NOMIKOS checkpoints. The fitted model moved from **52.73%** strict full-page CER with projection to **26.03%** with the 384-pixel detector. The opt-in Welsby renderer brought the latter to **25.97%**. [Offline comparison](../evaluation/csntm-greek-htr-2026-12-01/Kraken-Neon-benchmark-supplement.md#native-detector-with-local-ocr)
- [x] Run targeted CLI, layout, mocked transport and scoring tests with external network access blocked. All 164 passed. Exercise the offline edition renderer over the frozen row order and verify the two fixed baselines from their archived readings.
- [x] Score direct Neon on the frozen 384-pixel detections after verifying Google credit above the $5 reserve. On December 4, LeviathanText scored **37.96%** strict full-page CER, compared with **38.38%** for projection + Neon and **41.16%** for stock eScriptorium + Kraken. [December 4 CSNTM report](../evaluation/csntm-greek-htr-2026-12-01/CSNTM-LeviathanText-Neon-2026-12-04.pdf)

## Next run protocol

- [ ] Record the release and checkpoint hash for eScriptorium + Kraken, the LeviathanText candidate revision and settings, and the photographed sides. Fix recognition and edition settings on development pages before opening holdout references.
- [ ] Compare strict full-page CER against the current LeviathanText workflow and the fixed competition. Report supplied-line CER beside it to show where a gain comes from recognition or formatting.
- [ ] Preserve raw predictions and edition revisions for inspection. Keep reference text in scoring and record skipped requests, failed proposals and accepted fallbacks.
- [ ] Verify the edit totals independently. Publish per-folio numbers and sampled review cases, including the largest remaining error and any regression.

## Source references

- **Codex Bezae.** The original evaluation covered 60v–65v, six Greek sides with 198 supplied lines, and the fresh comparison covered 81v–84v. Parker and Houghton’s edition uses lowercase Greek and supplies word divisions. [Greek edition](https://epapers.bham.ac.uk/id/eprint/2167/)
- **Basel GA 1.** The original comparison used 267r–268v and the fresh comparison used 279r–280v, each with 152 supplied lines. The reference is Alison Welsby’s edition of John in Family 1. [Basel catalogue](https://www.e-codices.unifr.ch/en/searchresult/list/one/ubb/AN-IV-0002) · [Welsby edition and XML](https://itseeweb.cal.bham.ac.uk/iohannes/family1/)
