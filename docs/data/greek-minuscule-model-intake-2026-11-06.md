# Greek minuscule model intake — 2026-11-06

The two authorized public model releases are acquired and digest-verified under `.artifacts/data/greek-minuscule-2026-11-06/`. This is **static intake only**: no model loader, pickle deserializer, Torch/Core ML import, inference, fitting, training, corpus evaluation, runtime installation, or product registration was performed. The files are research artifacts, not supported LeviathanText model packages.

## Pinned acquisition and integrity

Both record API responses and `versions/latest` responses were retained. At acquisition on 2026-11-06 15:36–15:37 UTC, the latest pointers resolved to the requested IDs below. The API has no explicit `metadata.version` for either release; no version number is invented. Publication date is 2025-07-08. Publisher MD5 checks and exact byte sizes matched for **all four published files** (two weights and two cards). Local SHA-256 values are additional content fingerprints, not publisher signatures or authenticity attestations.

| Release | Weight file | Bytes | SHA-256 |
|---|---|---:|---|
| [NFC, 15838142](https://zenodo.org/records/15838142) | `15838142/greek_minuscule_s9-12_NFC.mlmodel` | 20,148,129 | `8bd7dbf64350fde6e87aef628e491bdcaa7a4403aafba7b713c40612bf982aef` |
| [NFD, 15837901](https://zenodo.org/records/15837901) | `15837901/greekmix_01.mlmodel` | 20,019,415 | `d6534abdd09e0570644804f8afe94e39732a7ee219a5165229d5609b39e213bf` |

| Card | Bytes | SHA-256 |
|---|---:|---|
| `15838142/metadata.json` | 2,373 | `0bf2adbf67dc1fbe00317bf61a0ffcba4f247c8a528d6d0a0303c31cce5e059e` |
| `15837901/metadata.json` | 1,549 | `2d7c730fcc1316df1a72cc4510ac5e74de2dc1e45f1ab43c9f80402f9f138791` |

Weight publisher checksums are respectively `md5:238dc9e0c1fb498cb4ceb410d28988e1` and `md5:ce737bb2158bdba6e470b84068a64b41`. The published payload totals **40,171,466 bytes** including the cards. `acquisition.json` records exact file URLs, sizes, checksums, timestamps and API response hashes; `acquire.py` refuses to overwrite existing artifacts and rejects changed latest IDs, unexpected file names, size mismatches or checksum mismatches. Downloads used HTTPS with certificate verification; no TLS bypass.

## File format and architecture, inspected without loading

Both weight files are **non-ZIP Core ML protobuf Model messages, specificationVersion 2**, with `description` (field 2) and `neuralNetwork` (field 500). Initial bytes are respectively `080212d17f0a150a05696e7075741a0c2a0a0a0401017800` and `080212d7ae010a150a05696e7075741a0c2a0a0a04010178`. There is no ZIP member extraction or pickle handling.

A small checked protobuf-wire reader inspected field boundaries, description strings, metadata maps and layer headers. It did not instantiate the graph or evaluate numerical tensors. Field interpretation is based on immutable [Apple Model.proto](https://github.com/apple/coremltools/blob/a207b1a3452eafe02f2d870f486287834af2c82d/mlmodel/format/Model.proto) and [NeuralNetwork.proto](https://github.com/apple/coremltools/blob/a207b1a3452eafe02f2d870f486287834af2c82d/mlmodel/format/NeuralNetwork.proto), copied with hashes under `upstream/`. This establishes container structure and metadata, not complete numerical validity or loadability.

Each model has **26 serialized layers**: 4 convolutions, 4 activations, 3 pooling layers, 4 bidirectional LSTMs, 1 inner-product layer, 1 softmax, and **9 custom layers** (8 `dropout`, 1 `reshape`). The embedded VGSL strings share a `[1,120,0,1 ...]` input specification (120-pixel height, variable width, one channel), convolution widths 13/13/9/9 and four `Lbx...200` blocks. They end in `O{O_20}1c206` (NFC) or `O{O_20}1c122` (NFD). The full exact strings and layer names/types are retained in `network-summary.json`.

Embedded metadata says `model_type=recognition`, `seg_type=baselines`, `one_channel_mode=L`, `legacy_polygons=false`, padding 16, whitespace normalization enabled, and the corresponding NFC/NFD normalization. These are recognition models, not separately shipped page/line segmentation models. Custom layers mean even a generic Core ML runtime must not be assumed to execute these files correctly. Current [Kraken loader source](https://github.com/mittagessen/kraken/blob/7186ce2a7142b0433e0938a139e6e687a9bb0188/kraken/lib/vgsl/model.py#L271) reconstructs VGSL, codec and layer weights from this representation. The pinned current loader documents the format; it does not establish the exact Kraken version that produced these 2025 files.

## Alphabet and normalization audit

| Property | NFC | NFD |
|---|---:|---:|
| Card entries / embedded codec keys | 205 / 205 | 121 / 121 |
| Unique entries / Unicode scalars | 205 / 205 | 121 / 121 |
| Multi-scalar keys / duplicate entries | 0 / 0 | 0 / 0 |
| Embedded positive codec IDs | 1–205, contiguous | 1–121, contiguous |
| Output classes, including inferred CTC blank slot 0 | 206 | 122 |
| Combining-mark scalar entries | 4 | 11 |

Card grapheme sets equal the embedded codec key sets exactly. Label IDs are taken from `codec`, not reconstructed from JSON ordering. All individual card entries are NFC-stable; all NFD entries are also NFD-stable. The NFC set contains **92 entries absent from NFD**, chiefly precomposed accented letters; NFD contains **8 entries absent from NFC** (U+0300, U+0301, U+0304, U+0308, U+0314, U+0342, U+0345 and capital Ω). They share 113 entries. Decomposing every NFC alphabet entry to NFD yields **exactly the same scalar set as the NFD alphabet**. This is alphabet-set equivalence after decomposition, not equal networks, logits, label IDs, supported arbitrary character sequences or accuracy.

`alphabet.json` for each record lists every character, code point and Unicode name; `embedded-codec.json` preserves actual ID mapping. `alphabet-comparison.json` records the set differences. The NFC alphabet still includes standalone combining overline, comma above, acute below and double macron; “NFC” does not mean every label is a precomposed Greek letter. Neither alphabet should replace an existing LeviathanText checkpoint label set.

The cards' reported accuracies (94.9956476688385% NFC, 95.08007764816284% NFD) exactly match the last embedded `val_accuracy` values. Embedded histories contain 57 and 97 metric entries respectively, with `completed_epochs` 57 and 97. These are **publisher validation histories**, not runs performed during intake. No exact split membership, witness-disjoint evaluation or confidence interval was established. The small numerical difference is not evidence that NFD generalizes better.

## Provenance, transcription policy and photograph rights

The [publisher repository](https://github.com/PatristicTextArchive/GreekHTR/tree/930a0eb79fba104418d8f3f13d3b2ef7b61758ae) is pinned at `930a0eb79fba104418d8f3f13d3b2ef7b61758ae` (2025-07-08). Its README calls the models previews and the dataset work in progress. The pinned complete tree has **8 entries and no `data/` payload or license-named file**. The attempted conventional `LICENSE` path returned 404; this does not negate the explicit Zenodo model licences. No manuscript image or GT archive was acquired.

The pinned [MssList](https://github.com/PatristicTextArchive/GreekHTR/blob/930a0eb79fba104418d8f3f13d3b2ef7b61758ae/MssList.md) has **25 manuscript rows, 248 listed images: 206 photos and 42 microfilm images**. This is an upstream inventory, not proven train/dev membership of these weights. The README specifically describes the preview model as **not trained on microfilm images**; do not count all 248 as model training images. Listed witnesses include Vat.gr.503/155/2079/1/218/1553/1613/2138/124/2050, Ott.gr.85, Pal.gr.220, Urb.gr.15, Athens EBE212/253, Ambrosiana B106sup, Cambridge Trinity B.08.07 and others. Transcriptions came from Vatican Greek Paleography and the Patristic Text Archive, then were manually corrected/amended.

The [transcription rules](https://github.com/PatristicTextArchive/GreekHTR/blob/930a0eb79fba104418d8f3f13d3b2ef7b61758ae/TranscriptionRules.md) are not a literal-visible-glyph contract: καί abbreviations are expanded; nomina sacra retain abbreviations in parentheses; some diphthong diacritics move to the second letter; trema plus breathing on iota drops trema; unreadable/deleted material uses brackets/underscore; additions use arrow notation; NFC collapses ano teleia to middle dot. These rules need explicit comparison with L1/L2 conventions before making labels or scoring predictions. No automatic editorial/Greek reading decision was made.

Both Zenodo models and cards declare **CC BY-SA 4.0**, attributed to Annette von Stockhausen, Berlin-Brandenburgische Akademie der Wissenschaften. Preserve attribution, licence link and change notices; adaptations require the applicable ShareAlike terms. The canonical [CC BY-SA 4.0 legal text](https://creativecommons.org/licenses/by-sa/4.0/legalcode.txt) is retained in `upstream/`. This is not a legal-clearance opinion. The publisher explicitly warns that photograph copyright may be claimed by holding libraries; IIIF availability and the model licence do **not** grant blanket permission for underlying photographs. Per-item image rights must be reviewed separately before acquisition or redistribution. The copied current Kraken source is Apache-2.0 and its complete upstream `LICENSE` is retained; source was consulted only, not installed or integrated.

## Current C# compatibility

Repository source references are pinned with local hashes in `local-source-references.json`. `MigrationInventory.cs` recognizes `.mlmodel` as an inventory extension only. Current `CrnnModel.cs` implements a different TorchSharp graph (two convolutions and one LSTM, default height 16), while `CheckpointStore.cs` and `ModelPackageWriter.cs` expect LeviathanText model/optimizer/metadata/manifest contracts. The downloaded files provide neither that architecture nor those package contracts. Renaming files, reusing the current label codec, or passing a Core ML protobuf to the existing TorchSharp loader would not establish compatibility.

Possible future work is an explicitly bounded Kraken inference adapter, or a separately reviewed architecture/weight conversion with exact preprocessing, CTC blank/codec semantics, Unicode and output-equivalence controls. No supported loading, conversion, native Core ML execution or dependency choice is claimed here.

## Benchmark recommendations — not executed or authorized by this intake

1. Treat this model family as pretrained external evidence. Obtain exact training/dev witness and folio membership from the publisher before claiming independent held-out results. The visible manuscript inventory is insufficient to rule out exposure.
2. Compare NFC and NFD on the same separately authorized, rights-cleared, witness-disjoint lines, with fixed raw source bytes/geometry and no training. Do not open existing locked tests or reuse previously selected development examples under this intake.
3. Preserve raw transcription and report both strict scalar CER and an explicitly declared canonical-normalized view; use matching model normalization and separately count out-of-codec targets. Do not silently expand abbreviations, strip marks or move editorial readings into L1 to improve a score.
4. Freeze preprocessing (120-pixel-height interpretation, grayscale, padding, baseline extraction), decoder and model digests before any future evaluation. Report line recognition separately from segmentation and page layout. Check no-microfilm/generalization and medieval-hand versus early majuscule/papyrus differences explicitly.
5. Current known local M01 EPARCHOS and M02 Stavronikita witnesses are not the same named witnesses in the pinned 25-row list, but that does not prove the full pretrained training history excludes them. PAGE/TEI compatibility or public availability alone does not establish a clean holdout.

## Audit artifacts and verification

`acquisition.json`, retained raw record/latest APIs, original metadata cards, `static-inspection.json`, `network-summary.json`, per-model alphabets/codecs/metadata/custom-layer inventories, `manuscript-list-summary.json`, immutable upstream schema/policy sources and their receipts are under the owned artifact directory. `closure.json` hashes every prior artifact plus this report and verifies all four acquired publisher checksums again. The lightweight inspectors use only Python standard-library byte/JSON/Unicode processing; an initial summarizer `__file__` setup error was corrected before producing summaries and is recorded in `inspection-notes.json`. No failing model execution occurred because none was attempted.
