# Cross-source Greek resource overlap — November6

This is a physical-source identity check, not a new training run, pixel-identity proof or assignment of training/held-out status. The [TranscriboQuest intake](transcriboquest-intake-2026-11-06.md) and [minuscule audit](greek-minuscule-model-intake-2026-11-06.md) remain authoritative for original bytes and qualification. Two of the nine2025 raster pages have confirmed source identities already in the existing papyrus register.

| New source page | Existing record | Identity evidence | Existing published split |
|---|---|---|---|
| inv.04783 / P.inv.04783r | P02 ICDAR Greek Letters on Papyri | TM61140, Cologne inv.4783, P.KölnII76; same official catalogue URL | Test |
| P.Eleph.1 / P_13500_R_001 | P03 Hell-Date | TM5836, Berlin inv.13500; same institution/inventory and original image filename/URL | trainingset |

The prior audited P02 rights ledger row164 and Hell-Date metadata/data CSV row141 record these identities. Current Cologne catalogue explicitly grants CC BY4.0 for public photographs; this updates the earlier conflicting NC-text/BY-link photo evidence, without relicensing the P02 annotation deposit. Berlin conditions remain separately unresolved. Current annotation/image grants are independent; none becomes an unrestricted training release here.

Do not count these as independent new witnesses or let public per-dataset splits override a combined physical-object split. No evidence establishes that this project actually trained on these pages. The current bytes are not compared with old ICDAR/Hell-Date raster files; no pixel-equivalence claim. The MP3_1308.1 fragments and both inv.05604 frames also require conservative shared-family grouping pending scholarly concordance. Nine photographs do not establish nine independent manuscripts.

For2024, the five named codices are UppsalaGr.5, BnFsuppl.gr.352, BnFgrec1759, BnFsuppl.gr.384 and BAVPal.gr.175. None is the same named shelfmark as a witness in the pinned GreekHTR25-row manuscript list. In particular BnFgrec759 is distinct from BnFgrec1759, and Pal.gr.220 is distinct from Pal.gr.175. This negative list comparison does not establish a model-clean holdout: exact historical train/dev membership is still unknown, the list may not exhaust exposure, and textual passage overlap is separate from physical witness identity.

All inputs and two matched prior rows are pinned in [.artifacts/data/transcriboquest-model-overlap-2026-11-06/crosscheck.json](../../.artifacts/data/transcriboquest-model-overlap-2026-11-06/crosscheck.json). Original source manifests, labels, filenames, coordinates and public splits remain unchanged; a future reviewed combined release must record its own lineage and exposure policy.
