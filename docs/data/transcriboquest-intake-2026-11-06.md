# TranscriboQuest Greek intake — 6 November 2026

Status: downloaded and structurally audited; **no accepted training labels, splits, inference or fitting**. Original publisher archives, XML and raster bytes remain unchanged. The 2025 collection is quarantined for conflicting license declarations. The 2024 annotations have a consistent CC BY 4.0 declaration, but photograph reuse is not cleared; one inspected Vatican image explicitly bears a copyright/all-rights-reserved watermark.

## Exact releases and acquisition

The requested 2025 record 17061998 is an older release. The publisher's latest relation resolved to [17062972](https://zenodo.org/records/17062972) (concept 17061663, relation index 8, last release true). The 2024 release is [13758190](https://zenodo.org/records/13758190) (concept 13757105, relation index 2). These indices are API version relationships, not invented metadata version strings. Latest resolution and retrieval receipts were captured on 2026-11-06, rather than assuming these records remain latest indefinitely.

Public Zenodo API file URLs supplied both ZIPs, both guidelines PDFs, README files and publisher YAML files. All eight files matched publisher MD5 and byte length; SHA256 was additionally recorded. TLS validation remained enabled. Full URLs, acquisition time, metadata hashes and digests are in [acquisition-receipt.json](../../.artifacts/data/transcriboquest-2026-11-06/acquisition-receipt.json).

| Release | data.zip bytes | SHA256 |
|---|---:|---|
| 2025, 17062972 | 28,135,857 | `4dfcf9da5b0bac40d726d48c3f159afefef76fb9a8a7ff1cdb07f4fb890a6ed8` |
| 2024, 13758190 | 13,131,637 | `7ece1813526a904ba9073183a930025ba143b42e56832d36d28f03b463cb23e7` |

The artifact root is [.artifacts/data/transcriboquest-2026-11-06](../../.artifacts/data/transcriboquest-2026-11-06). `intake.py`, `inspect_nested.py` and `audit.py` document the intake. Acquisition deliberately refuses existing receipt/partial paths; replay acquisition requires a fresh destination. Audits may reread the preserved extracted data. No script supplied inside either dataset was executed.

## Archive admission and measured contents

Before extraction, every archive member was checked for absolute/parent/drive/backslash/NUL paths, normalization/case collisions, encryption, symlinks and other special entries. Limits were 10,000 entries, depth 12, 128 MiB per entry, 512 MiB expanded per archive and 1,000-fold compression ratio. Nested 2025 extraction additionally had a 512 MiB aggregate cap and refused deeper ZIPs. Reading every extracted member checked ZIP CRC; manifests retain SHA256. These are archive-admission bounds, not a general sandbox or proof that every decoder is safe.

The 2025 outer ZIP contains seven nested export ZIPs (28,134,025 expanded bytes including the nested archives). Their extraction yielded 28,131,189 bytes. The 2024 ZIP directly expands to 13,457,738 bytes. No unsafe entry or cap violation was observed.

| Actual contents | 2025 | 2024 |
|---|---:|---:|
| Raster pages | 9 | 9 |
| ALTO XML / METS XML | 9 / 7 | 9 / 5 |
| TextLine elements | 561 | 313 |
| Nonempty / empty lines | 552 / 9 | 259 / 54 |
| Raw String CONTENT Unicode scalars | 13,259 | 10,189 |
| Lines different under NFC | 1 | 63 |
| Lines different under NFD | 1 | 232 |
| Image joins: exact / NFC basename | 9 / 0 | 7 / 2 |

Every TextLine has exactly one String CONTENT element, which holds the complete supplied line rather than a single word. Counts above measure XML nodes and raw text, not quality-approved examples. The 2025 README's approximate twenty pages and YAML's 300 lines do not describe the measured archive's nine raster pages and 561 line elements. The 2024 empty lines are all in `ms_2/369.xml`; empty strings must not become accepted blank-image negatives automatically.

Every raster joined to one ALTO document; no unused raster or dimension mismatch was found. All ALTO measurement units are pixels. The two 2024 ms_3 joins require NFC-equivalent precomposed/decomposed names (`Diogène_Laërce…`); originals were not renamed. No byte-identical raster duplicates were found within or across these two downloads. This does not establish independence from other corpora or from different crops/encodings of the same witness.

## Page inventory and source identity

| Collection / original XML basename | Lines | Nonempty |
|---|---:|---:|
| 2025 inv_04783 / P.inv. 04783r | 11 | 11 |
| 2025 MP3 1308.1 fr.5/6 / papyrus 1 | 38 | 36 |
| 2025 MP3 1308.1 fr.5/6 / papyrus 2 | 70 | 70 |
| 2025 MP3 1308.1 fr.10 | 93 | 93 |
| 2025 MP3 1308.1 fr.11 bis | 96 | 96 |
| 2025 P.9875 / P._9875_Kol._26.pdf_page_1 | 80 | 80 |
| 2025 P.Eleph.1 / P_13500_R_001 | 50 | 47 |
| 2025 inv.05604 / 5604_2R | 114 | 111 |
| 2025 inv.05604 / P.inv. 05604_1r | 9 | 8 |
| 2024 ms_1 / 304, 305, 306 | 25, 25, 26 | 25, 25, 26 |
| 2024 ms_2 / 369 | 91 | 37 |
| 2024 ms_3 / Diogène…15, 16 | 21, 24 | 21, 24 |
| 2024 ms_4 / anthology1 | 43 | 43 |
| 2024 ms_5 / Pal.gr.175…1r, 1v | 28, 30 | 28, 30 |

These are publisher folder/file identities, not a scholarly concordance. MP3 1308.1 fragments must be considered related pending witness review; the two inv.05604 images likewise share an inventory designation. The README's inv.20941 versus archive inv.04783 needs clarification. The P.9875 filename explicitly indicates a PDF-derived page; the original photograph/edition, transformations and rights chain remain unverified.

The 2024 README maps ms_1 to U. Library Gr.5, ms_2 to Par.suppl.gr.352, ms_3 to Par.Graec.1759, ms_4 to Par.suppl.gr.384 and ms_5 to Pal.gr.175. Pages within each codex must not be randomly separated into training/evaluation sets without a leakage policy. METS records supply local image/XML links, with no external source URLs found by the audit. Missing EXIF artist/copyright fields do not confer reuse rights. Repeated ALTO dummy page IDs require document-scoped identity; TextLine IDs were distinct across the inspected pages. Future intake keys must include release/export/image identity.

## Rights findings

2025 [record metadata](https://zenodo.org/api/records/17062972) declares GPL-3.0-or-later; the accompanying YAML declares CC BY 4.0, and the README gives a generic Creative Commons statement pointing at older record 17061902. This is a conflict requiring publisher clarification, not a license election made by this audit. Photograph rights require a separate source-by-source check even if annotation terms are clarified.

2024 record, README and YAML consistently declare CC BY 4.0. Direct visual inspection of `ms_5/Pal.gr.175_0009_fa_0001r_s.jpg` nevertheless shows Biblioteca Apostolica Vaticana copyright and a prominent ALL RIGHTS RESERVED watermark. The archive-level annotation grant cannot be treated as proof of unrestricted photograph licensing. No attribution was removed and no image was republished by this intake.

## Coordinates, visual inspection and transcription policy

The original 2025 `pkoln_inv05604/P.inv. 05604_1r.jpg` was visually inspected in its raw 1319×934 frame. Empty line `eSc_line_39e905bf` has HPOS=1308, VPOS=309, WIDTH=19, HEIGHT=115: its right edge is 1327, eight pixels beyond the image. Its baseline is `1327 309 1319 338 1308 371 1309 424`; the initial point also exceeds the frame. The polygon did not trigger the bounds audit. Visually this is a fragmented papyrus reaching the cropped right edge; whether this empty segmentation represents detector noise or untranscribed/cropped marks is unresolved. No clamping, deletion or blank-label acceptance occurred. The top supplied token `ΤΗΣΓΕΝΕΣΕΩΣ` appears provisionally consistent with the visible top band; this is not specialist reading approval.

The 2024 Vatican recto was also visually inspected: minuscule text, red rubric, marginal material, stamp and modern watermark are present. Its 28 supplied lines are nonempty and structurally in bounds. The supplied title line is provisionally locatable near the top, but token accuracy, coverage of marginalia and reading order were not adjudicated. Images were viewed directly; no crops/rescaling or overlays were saved.

Guideline PDF text was extracted locally without OCR. The 2024 policy deliberately uses Georgian/Canadian-syllabic and other Unicode symbols as abbreviation stand-ins, Latin superscripts for Greek superscript letters, and punctuation normalization. The 2025 guidelines retain several such conventions and discuss allographs, superscripts and expunction dots. Consequently an unusual script codepoint is a review flag, not automatically an annotation error.

Specific frozen flags include 187 Cyrillic capital omega `Ѡ` (U+0460) in 2025, versus the guidelines' Greek capital omega entry; two Latin `A` instances in monetary notation have an apparent guideline analogue; modifier capitals D/E/I occur in supralinear contexts. In 2024, `ȣ`, Georgian `ჯ`, Canadian syllabics and Latin superscripts are consistent with documented stand-in categories. The 2025 single NFC-different line is P.9875 `eSc_line_155a4d09`, containing both combining dot above and below; preserve source ordering pending an explicit normalization policy. Raw tokens and complete scalar inventories are retained, not silently NFC-converted or transliterated.

## Promotion gates and concrete questions

1. Resolve the exact 2025 annotation license and each source photograph's rights; confirm Vatican photograph permission separately.
2. Reconcile the 2025 advertised size with this release's contents and identify inv.04783/20941 and every image's source institution/edition/derivative history.
3. Specialist-review transcription conventions: Cyrillic omega versus Greek omega, money signs, supralinear letters, abbreviation stand-ins, combining marks and punctuation. Do not expand abbreviations or convert glyph proxies into L2 automatically.
4. Decide whether the nine 2025 and 54 2024 empty lines are intentionally untranscribed, noise or genuine blank negatives; review the specific out-of-bounds line before any geometry acceptance.
5. Verify line/polygon/text correspondence and marginal/main-text ordering, then establish witness-aware grouping and external-dataset overlap checks. No train/dev/test assignment has been made.

The final integrity receipt is [final-verification.json](../../.artifacts/data/transcriboquest-2026-11-06/final-verification.json); detailed page/frame/token evidence is in each year's `audit.json` and `line-source-records.json`. Structural success does not approve readings, labels, photo reuse, or model training.

## Institutional provenance addendum — 6 November 2026

A subsequent metadata-only check resolves the suspected dating contradiction for inv.05604: **the official catalogue identifies a first-century-BCE literary papyrus, not a biblical Genesis witness**. The isolated supplied token `ΤΗΣΓΕΝΕΣΕΩΣ` was not used to infer text identity, dialect or date. The catalogue association is especially strong because its two displayed raster dimensions exactly equal the two dataset images. This verifies catalogue-level provenance; no additional source images were downloaded or compared, and no reading was adjudicated.

| Dataset identity | Verified primary institutional record | Date, material and association | Rights qualification |
|---|---|---|---|
| inv.05604, both images | [Cologne tm59146](https://papyri.uni-koeln.de/stueck/tm59146) | First century BCE; papyrus roll; recto Apollodor/Epicharm/Meropis, P.Köln III126. Catalogue image dimensions 3110×5360 and 1319×934 match both archive rasters. Physical object 26×33cm. | Object page expressly grants CC BY4.0 for metadata and publicly accessible images, credited to Universität zu Köln's Institut für Altertumskunde. This helps source-photo licensing for this object; it does not resolve the conflicting 2025 annotation license. |
| inv.04783 | [Current Cologne tm61140](https://papyri.uni-koeln.de/stueck/tm61140), [old II76 card](https://uni-koeln.de/phil-fak/ifa/NRWakademie/papyrologie/Karte/II_076.html) | First century BCE; Homer, Iliad XV625–630 and650–657; recto, blank verso;9.5×6.8cm, former G.Henle collection, unknown find provenance. Current catalogue image dimensions2532×1758 match the archive raster. | Current object page expressly grants CC BY4.0 for metadata/public images with institutional credit, independently verified rather than extrapolated from inv.05604. The README inv.20941 discrepancy remains. |
| P.9875 | [Berlin02776](https://berlpap.smb.museum/02776/) | Fourth century BCE; papyrus roll; Timotheos of Miletus, The Persians. Excavated by Ludwig Borchardt at Abusir in1902; six columns, with official digital grouping cols2–6 consistent with the supplied filename's identity. | [Berlin usage policy](https://berlpap.smb.museum/nutzungshinweise/) permits study access but says the displayed versions should not be published; publication-quality files are requested separately and commercial use is referred to BPK. No blanket training/redistribution clearance established. |
| P.13500 = P.Eleph.1 | [Berlin03734](https://berlpap.smb.museum/03734/) | One object, not two independent witnesses. Greek marriage-contract double document; papyrus sheet,34catalogued lines;17July–15August310BCE; excavated at Elephantine by Otto Rubensohn in1906. Catalogue date retained as stated; bibliographic calendar discussions were not adjudicated. The export has50segmented lines, so catalogue line count is not an expected ALTO equality. | Same Berlin image policy. The CC BY link beside the catalogue's DDbDP transcription applies to that text source and must not be reassigned to photographs. |
| MP3 1308.1 fragments5/6,10,11 | [Sorbonne Virtualia](https://papyrologie.sorbonne-universite.fr/virtualia/) | Institution identifies Menander, Les Sicyoniens as Inv.Sorb.72+2272+2273 = MP3 1308.1, in roll reconstructions. [Institution-hosted research, table1 p194](https://www.college-de-france.fr/sites/default/files/media/document/2025-07/studpap7-bd.pdf) dates this roll to third century BCE. The named archive fragments have not been individually concorded to each Sorbonne subinventory. | [Sorbonne photo policy](https://papyrologie.sorbonne-universite.fr/la-collection/conditions-dutilisation-des-photos/) states CC BY-NC4.0 and asks for correct inventory attribution, visible institutional photo credit, advance publication notice and a copy. Virtualia separately conditions composites on permissions from all contributing collections. Exact dataset image derivation still needs checking. |

The bounded retrieval saved only HTML metadata and rights pages, with URLs, times, byte counts and SHA256 in `provenance/retrieval-receipt.json`. The third-century-BCE date is also explicitly displayed in the [MultiPal scholarly teaching entry](https://www.multipal.fr/en/palaeography/documents/241/) (papyrus, Greek, Sorbonne repository); this is corroboration, not an independent fragment concordance. No new PDF, image, training or model retrieval was needed for the addendum.

For these catalogue-associated witnesses, the checked dates are compatible with the publisher's fourth–first-century-BCE range. That finding does not verify every image's identity or every date in the dataset by visual or textual scholarship. Retain the original questions about inventory mismatch, source derivatives and fragment identity, while removing any unsupported inference that the word *genesis* establishes late-antique biblical content. New rights findings strengthen the source-specific gate: Cologne inv.05604 has an explicit permissive image grant; Sorbonne is noncommercial; Berlin publication/reuse remains restricted or permission-dependent. No publisher or institution was contacted.

### Practical photo-rights subsets and 2024 follow-up

**Three 2025 Cologne raster pages** (one inv.04783 and two inv.05604) now have object-specific official CC BY4.0 public-image statements, with all three catalogue dimensions matching the archive. Exact-image byte equivalence to institutional originals has not been checked because no new images were downloaded. All three supplied annotation sets remain within the unresolved 2025 license conflict. **The six other 2025 raster pages** (four Sorbonne MP3 pages and two Berlin pages) remain restricted or pending exact asset terms; they are not folded into this permissive photo subset.

For 2024, the official [Gr.5 catalogue](https://www.manuscripta.se/ms/100005) describes a Greek ascetic miscellany on parchment, Constantinople, late tenth century. Its [exact IIIF manifest](https://www.manuscripta.se/iiif/100005/manifest.json) supplies the **Public Domain Mark1.0**, attribution Uppsala University Library. This is a public-domain marking, not CC BY or CC0. Canvas indices304/305/306 are f.148v/149r/149v, all4080×4132, matching the three ms_1 file number prefixes and dimensions; the existing JPEG comments say they were generated by IIPImage. This supports a **promising three-page photo subset** alongside the consistent 2024 CC BY annotations. It is still a provisional filename/index/dimension concordance, not pixel-identity or transcription validation; exact folio association should be confirmed before promotion. The manifest was saved, but none of its image URLs was fetched.

For BnF/Gallica, the ms_3 filename supplies ARK `btv1b8470453h`; that record returned403 during this bounded check, so object-specific terms and the other BnF witnesses remain unverified. The current [official Gallica conditions](https://gallica.bnf.fr/accueil/fr/html/conditions-dutilisation-de-gallica), read through the web index, distinguish noncommercial from licensed commercial reuse and separately address AI use; they do not establish a blanket CC BY photo grant. No permissive BnF subset is declared. The saved curl receipt retains both403 failures. No additional archive/image download or institutional contact occurred.


## Later source-image verification and folio correction

The [direct Uppsala source check](uppsala-gr5-source-verification-2026-11-06.md) supersedes the provisional filename/index/folio associations above. Retained filenames304/305/306 match the content of one-based canvases305/306/307, provider labels f.149r/149v/150r. They are consistent with zero-based array positions. Four downloaded ordinary IIIF images bracket this correction; matching pairs are visually concordant in the full frame but not byte/pixel-identical. Provider Public Domain Mark1.0 and attribution are reverified; no originals, XML, geometry or targets were edited or accepted, and no training ran. Keep DATA-TQ-02/03 and leakage/rights gates open.
