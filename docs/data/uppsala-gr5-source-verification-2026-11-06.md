# Uppsala Gr.5: source verification and corrected page mapping — November 6

The three TranscriboQuest2024 `ms_1` images have a strong visual/source association with **f.149r, f.149v and f.150r**, not the earlier provisional f.148v/149r/149v assignment. Filename numbers are consistent with zero-based manifest-array positions; they must not be treated as equal one-based canvas IDs. The original dataset images/XML and the earlier provisional evidence remain unchanged.

The current [official IIIF manifest](https://www.manuscripta.se/iiif/100005/manifest.json) marks its images with [Public Domain Mark1.0](https://creativecommons.org/publicdomain/mark/1.0/) and requests attribution to Uppsala University Library. This is the provider's public-domain marking, not CC BY/CC0 or an independent legal determination. The [official catalogue](https://www.manuscripta.se/ms/100005) identifies the Greek parchment ascetic miscellany, late tenth century. The separate TranscriboQuest2024 annotation grant remains CC BY4.0 as recorded in the original intake; this photo-source check does not adjudicate annotation accuracy, proxy conventions or other institutions' terms.

| Retained dataset image | Actual IIIF canvas ID | Zero-based array index | Provider folio label |
|---|---|---:|---|
|`ms_1/304_7f656_default.jpg`|`c-305.json`|304|f.149r|
|`ms_1/305_7a47d_default.jpg`|`c-306.json`|305|f.149v|
|`ms_1/306_aa236_default.jpg`|`c-307.json`|306|f.150r|

Four ordinary full-size JPEGs, canvases304–307, were fetched to test the initial equality hypothesis and bracket the corrected candidates. All are4080×4132. The first hypothesis (dataset number equals canvas number) fails conspicuously: it pairs different leaf sides. Root then inspected the complete corrected three-pair contact sheet: main text/heading shapes, page damage, facing-page fragments, ruler and holding-tool positions correspond throughout each pair. A complete3×4 small-frame difference matrix provides supporting diagnostics, including the wrong-neighbor controls; it is not an automatic scholarly acceptance threshold.

None of the downloaded files is byte- or pixel-identical to its retained dataset partner. For the corrected pairs, full-resolution mean absolute RGB differences are approximately 1.74–2.19 out of 255 per channel. Their cause is not established; do not silently replace source JPEGs, assert original-byte identity, transfer geometry without review or recompute source checksums as if these were the same capture revision. The images have a strong same-content/frame correspondence, not cryptographic pixel identity. The initial failed comparisons are retained alongside the corrected crosswalk.

Evidence: `.artifacts/data/uppsala-gr5-verification-2026-11-06/` contains the freshly retrieved manifest, bounded TLS-verified fetch receipts, original3-pair failed hypothesis (`verification.json`), fourth-image receipt, `corrected-crosswalk-v1.json`, full source-image hashes and diagnostic comparison previews. The initial Python system-CA attempt failed certificate verification without downloading a file; the retry used the installed certifi CA bundle with hostname/certificate checks enabled. TLS verification was never disabled. Only four images were acquired; no contact or bulk harvesting occurred.

No transcription, line geometry, accepted label, split assignment, external model execution or training occurred. These pages still require the Greek review under DATA-TQ-03, source/frame qualification and a model-exposure/leakage policy before training or confirmation. Photo provenance alone does not establish that a minuscule comparator has never seen this witness. DATA-TQ-02 remains open for the2025 annotation-grant conflict and unresolved restricted-image permissions.
