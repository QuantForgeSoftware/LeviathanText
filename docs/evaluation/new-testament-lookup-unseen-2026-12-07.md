# Greek New Testament lookup on unseen manuscripts

December 7, 2026. The offline lookup found an overlapping passage on **10 of 23** manuscript sides and gave both verse boundaries exactly on **six**. It abstained on the other 13. All 23 emitted readings remained byte-for-byte identical to the saved OCR text assembled in line order. Both the reference edition and the manuscript transcriptions are identified in the [count evidence](new-testament-lookup-unseen-2026-12-07-counts.json).

## Passage accuracy

The primary inputs are 23 physical sides from six manuscripts outside the lookup’s Bezae and Vienna pilot. All positive targets are in John. “Unseen” refers to the lookup. Some saved OCR used witness-adapted checkpoints. Each witness used a fixed local OCR arm selected from the earlier experiments before the lookup ran. The primary comparisons used 1,541 saved rows from native layouts, writing-area isolation, or established supplied crops, as recorded per page. No page was dropped after seeing the lookup result.

| Witness | Sides | Overlapping passage | Both boundaries exact | Abstained |
| --- | ---: | ---: | ---: | ---: |
| Sinaiticus (GA 01) | 4 | 2 | 2 | 2 |
| Alexandrinus (GA 02) | 4 | 3 | 2 | 1 |
| Washingtonianus (GA 032) | 4 | 0 | 0 | 4 |
| GA 1219 | 4 | 2 | 2 | 2 |
| GA 1241 | 3 | 1 | 0 | 2 |
| GA 1320 | 4 | 2 | 0 | 2 |
| **Total** | **23** | **10** | **6** | **13** |

An overlapping result names the correct book and shares at least one verse with the independently transcribed physical range. Seven results put both boundaries within one verse, including the six exact results. Three larger errors clipped up to six verses from a boundary. For example, Alexandrinus f. 68r returned John 3:26–4:13 for John 3:20–4:13. Every returned citation overlapped its target. The positive panel tests passage discrimination within John, and does not estimate accuracy across biblical books.

Gold boundaries came from original-hand text on the archived surfaces and the independently published IGNTP transcriptions. Two Alexandrinus boundaries needed an edition crosswalk. IGNTP John 1:44 at the end of f. 66v maps to Patriarchal John 1:45, and IGNTP John 1:45 at the start of f. 67r maps to Patriarchal John 1:46. Both mappings were fixed by the first or last manuscript words before replay. The corpus distributed with the lookup is the public-domain Patriarchal Greek New Testament with the later corrections included in eBible.org’s GRCBYZ edition. [IGNTP transcriptions and license](https://itseeweb.cal.bham.ac.uk/igntp/transcriptions.html) · [John TEI downloads](https://itseeweb.cal.bham.ac.uk/iohannes/download.html) · [Reference edition](../../data/new-testament/README.md)

Six non-New-Testament EPARCHOS control sides used 19 previously archived Nemotron supplied-line readings each. The lookup abstained on all six. The control collection contains material by Hierocles, Matthaeus Blastares, and Michael Psellos. A secondary replay with the earlier mixed NOMIKOS OCR for the same three GA 1241 sides again returned John 1:1–16 on f. 091v and abstained on the other two. Neither control changes the primary 23-side denominator. [EPARCHOS source and transcription provenance](https://doi.org/10.5281/zenodo.4095301)

## Known textual variants

The variant audit locked 29 independently transcribed differences from the Patriarchal reference before observing output. The checks cover additions, omissions, substitutions, and word order. The audit aligned saved OCR to the manuscript transcription at each locus using the surrounding text. An omission required evidence on both sides of the gap. A full flag captured the authentic distinguishing change at the right locus. A partial flag contained some authentic evidence mixed with OCR or alignment errors. This curated panel does not estimate the precision of all emitted differences.

| Witness group | Known loci | Identifiable in saved OCR | Fully flagged | Partially flagged |
| --- | ---: | ---: | ---: | ---: |
| Sinaiticus | 6 | 4 | 0 | 2 |
| Alexandrinus, GA 1219, and GA 1320 | 10 | 3 | 2 | 1 |
| GA 1241 and Washingtonianus | 13 | 4 | 0 | 0 |
| **Total** | **29** | **11** | **2** | **3** |

Of the 11 identifiable readings, two were fully flagged, two partially flagged, and seven went unflagged. Of the other 18 loci, seven showed incomplete or damaged variant readings, ten lacked sufficient evidence, and one had usable anchors but the OCR missed the reading. One additional mixed flag contained a known missing phrase even though its OCR neighbors prevented a clean omission classification. The separate agreement control at GA 1241 John 1:18 was beyond the returned range, so it could not test whether an agreeing reading was flagged.

- **Alexandrinus, John 2:12.** The lookup flagged the change distinguishing the manuscript’s `ἔμεινεν` from the edition’s `ἔμειναν`. [Alexandrinus transcription](https://itseeweb.cal.bham.ac.uk/iohannes/transcriptions/greek/NT_GRC_02_John.xml)
- **GA 1219, John 12:13.** It flagged the added `λέγοντες` and kept the original line break within the word in the output. [IGNTP source](https://itseeweb.cal.bham.ac.uk/iohannes/download.html)
- **Sinaiticus, John 13:10.** The saved reading supports the omission of `ἢ τοὺς πόδας`. The lookup surfaced the difference inside mixed edit blocks which also contained neighboring letters. [IGNTP source](https://itseeweb.cal.bham.ac.uk/iohannes/download.html)
- **GA 1320, John 18:7.** The reading `αὐτοῖς` survived in the exact output, and the lookup abstained on the page. The output contained no variant flag. [IGNTP source](https://itseeweb.cal.bham.ac.uk/iohannes/download.html)

The 10 matched primary sides yielded 1,579 difference blocks. These include OCR and alignment differences. In a diagnostic restricted to the known passage and two adjacent verses, GA 1241 f. 100r had 81.18% base-letter agreement with its own transcription and 72.99% with the Patriarchal edition. The edition gap can prevent lookup even where the OCR has usable readings.

## Replaying the evidence

The [count evidence](new-testament-lookup-unseen-2026-12-07-counts.json) records exact saved file, joined text, reference, and output hashes, the saved selectors for each input, the two edition crosswalks, signed boundary deltas, and variant decisions. On a checkout with the archived OCR, extract the selected strings in stored order, join them with LF and verify the resulting UTF-8 SHA-256. Replay that file with `leviathan new-testament identify reading.txt`. Compare the returned `text` byte-for-byte, then check `newTestament.match` and all observed variant offsets against the same text. The published counts omit manuscript images and full transcriptions.

All 32 inputs, including paired and negative controls, returned their exact source strings. The 1,621 emitted observed variant excerpts matched their UTF-16 spans. The lookup ran with networking denied, created no transcription store, and made **zero new OCR or Neon requests**. Neon cost was **$0**. The pinned stock eScriptorium + Kraken evidence archive retained its original SHA-256.
