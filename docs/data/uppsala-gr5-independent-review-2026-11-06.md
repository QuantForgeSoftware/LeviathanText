# Independent Uppsala Gr.5 source check — November 6

**The corrected three-page association is confirmed at source-content/frame level.** Dataset prefixes 304/305/306 correspond to manifest array positions 304/305/306, whose one-based canvas IDs are 305/306/307 and provider labels are f.149r/f.149v/f.150r. The earlier equality between dataset number and canvas number is wrong for these three images. This does not establish a universal filename convention beyond the checked cases.

| Dataset image prefix | Manifest array index | Canvas ID suffix | Provider folio |
|---|---:|---|---|
|304|304|c-305.json|f.149r|
|305|305|c-306.json|f.149v|
|306|306|c-307.json|f.150r|

The reviewer inspected root's complete corrected three-pair sheet, then independently regenerated a full-page grid directly from the three checked dataset JPEGs and four checked source JPEGs (canvases 304–307). Each corrected pair strongly corresponds across text-line and large-initial/circle patterns, headings, page edge/damage shapes, facing-page fragments, ruler and metal holding-tool positions. Dataset 304/canvas 305 share the decorated dotted heading area and right-side ruler/horizontal holder; dataset 305/canvas 306 share the left-side ruler, top/bottom holders and distinct text/page pattern; dataset 306/canvas 307 share the right-side setup and another distinct text/large-circle pattern. Neighboring candidates visibly differ, including the superficially similar left-page/right-page setups. No Greek wording was transcribed, corrected or accepted during this visual comparison.

Local mechanical checks independently verify:

- exact manifest SHA and its three array positions, canvas IDs and folio labels;
- all four retrieved image receipts against the corresponding manifest image-resource URL, final URL, HTTP 200/image-JPEG status, byte size and actual encoded SHA;
- all six corrected dataset/source image hashes and their 4080×4132 decoded dimensions;
- the full-resolution per-channel mean/max RGB differences, exactly matching the recorded values;
- a complete independently recomputed 3×4 reduced-frame diagnostic matrix, where each corrected source is the closest of the four candidates.

The comparison matrix supports visual association and is not an automatic acceptance threshold. Every corrected pair still differs in encoded bytes **and decoded pixels**. Per-channel mean absolute RGB deltas range 1.74–2.19 out of 255, with maxima 33–37. Their cause is not identified. Do not replace originals/checksums, declare capture-revision identity, or transfer line geometry without its own qualification. The earlier failed hypothesis and all original inputs remain unchanged.

## Rights scope and remaining gates

The retained official [IIIF manifest](https://www.manuscripta.se/iiif/100005/manifest.json), fetched by root on November 6, contains the provider statement `https://creativecommons.org/publicdomain/mark/1.0/` and attribution `Uppsala University Library`. No contradictory license is present on the selected canvas/image annotation/image resource nodes. This confirms the manifest-level public-domain marking for these associated provider images; it is not a new CC BY/CC0 grant or an independent legal determination. The separate TranscriboQuest 2024 annotation grant and other institutions' image terms remain separate source evidence. This review does not resolve the 2025 annotation-license conflict.

Photo-source concordance does not adjudicate Greek targets, proxy conventions, empty lines, crop coordinates, actual eligible counts, model exposure or witness-disjoint splits. DATA-TQ-03 and the relevant review/rights gates remain pending. No OCR, source edit, accepted label, geometry transfer, split assignment, model/provider/LM Studio call, training, external contact or new network acquisition was made by this reviewer.

Independent evidence: `.artifacts/data/uppsala-gr5-verification-2026-11-06/independent-review/` contains the local verification script, checked pixel/hash metadata, independently generated full-page grid and final closure pins. The original [root report](uppsala-gr5-source-verification-2026-11-06.md) and corrected crosswalk remain the main source-association record; root owns global checklist updates.
