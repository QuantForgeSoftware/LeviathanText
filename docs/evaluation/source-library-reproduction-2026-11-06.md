# Source Library OCR-Eval reproduction — November 6, 2026

The owner-selected **13 Greek pages × 3 repetitions are complete** through LM Studio. All 39 requests returned normal final responses; both the runner and an independent `lms ps --json` verified that its model was unloaded. The existing Debug setting was left unchanged. No training, accepted transcription labels, product-model promotion or project-database changes occurred.

This reproduces the available deposited scoring and adds a **new local serving arm**. It does not reproduce the original hosted providers, their model implementations, or historical image bytes.

## Greek local result

Model: **Qwen3-VL-8B-Instruct, Q4_K_M**, with its matching F16 vision projector. The fixed source prompt asks for all visible Unicode text without commentary. Settings: temperature 0, top-p 1, seed 42, requested/reported context 32,768, maximum output 16,000 tokens, one request stream. Original current JPEG bytes were sent without client resizing/cropping; internal LM Studio image processing remains a serving-layer difference.

| Outcome | Result |
|---|---:|
| Selected requests / distinct pages | 39 / 13 |
| Normal final responses / failures / truncations | 39 / 0 / 0 |
| Reference-aligned outputs | 30 / 39 (76.92%) |
| Reference-aligned distinct pages | 10 / 13 |
| Printed-page alignment | 30 / 33 outputs; 10 / 11 pages |
| Manuscript-page alignment | 0 / 6 outputs; 0 / 2 pages |
| Conditional normalized passage accuracy, aligned pages only | 98.57% |
| Conditional windowed companion accuracy, aligned pages only | 98.32% |
| Pages with byte-identical outputs across all three repetitions | 13 / 13 |

**The high conditional accuracy applies only to the ten aligned printed pages.** Neither manuscript page passed the reference-alignment guard in any repetition. These are two pages of one 1555 Iliad witness, not two independent manuscripts. The third unaligned page is Dioscorides, whose reference follows a different edition; its mismatch cannot be assigned entirely to recognition error.

Source Library's metric folds Greek diacritics, case, final/lunate sigma, punctuation, digits and spaces, and permits free extra output inside a reference passage. It measures normalized passage matching, not literal diplomatic/full-page CER, accent fidelity or page completeness. The windowed score is a separate companion. Unaligned observations remain in coverage denominators and retain their numerical diagnostics. Stable repeated answers do not establish correct reading: the three unaligned pages were consistently unaligned.

The only Greek page labelled canonical is Iliad I; it and the lower-canonicity Iliad XIII page both failed alignment. This run cannot establish a memorization subsidy. There are no Greek papyrus or inscription images in this selected subset. It does not establish improvement over LeviathanText's P46 recognizer or justify manuscript-model adoption.

### Per-page diagnostics

All three outputs per page are byte-identical. Values below use the first observation; unaligned values are diagnostics rather than inclusion in the conditional headline.

| Page | Alignment | Normalized passage accuracy | Windowed companion |
|---|---|---:|---:|
| greek-dioscorides-ruel-106 | not aligned | 77.95% | 62.73% |
| greek-hero-pneumatica-178 | pass | 97.86% | 97.57% |
| greek-hero-pneumatica-266 | pass | 97.31% | 97.00% |
| greek-hero-pneumatica-306 | pass | 99.40% | 99.30% |
| greek-hero-pneumatica-60 | pass | 98.06% | 97.10% |
| greek-iliad-1 | not aligned | 71.95% | 53.85% |
| greek-iliad-13-idomeneus | not aligned | 61.42% | 54.91% |
| greek-philo-opificio-38 | pass | 99.34% | 99.34% |
| greek-philo-opificio-45 | pass | 98.46% | 98.27% |
| greek-philo-opificio-55 | pass | 98.56% | 98.56% |
| greek-simplicius-in-phys-150 | pass | 98.40% | 98.05% |
| greek-simplicius-in-phys-300 | pass | 99.15% | 98.97% |
| greek-simplicius-in-phys-500 | pass | 99.19% | 99.09% |

## Frozen inputs, continuation and cleanup

The original broader plan contained 132 slots, 44 pages × 3. After the first thirteen Greek requests completed, the owner selected the 39 Greek slots. Root interrupted the first non-Greek request and verified that the first owned model was unloaded. Its server completion is unknown and it was not retried. The original raw ledger remains unchanged; a separately hashed operator-corrected resume ledger records that interruption as `Cancelled`.

The reviewed continuation inherited all thirteen completed Greek responses unchanged and dispatched exactly 26 pristine `NotAttempted` Greek slots. It preserves all 132 global ledger rows, including the cancelled non-Greek request and 92 other out-of-scope unattempted slots. Only the selected 39 enter Greek quality denominators. Prior request bodies and response hashes were reverified; every inherited and out-of-scope row remains unchanged.

The continuation changed the client implementation and reloaded the same pinned model under a new serving identifier. Per-slot identifiers and parent hashes record that history. This is not an uninterrupted-session repeatability or isolated speed experiment. Shared-host work overlapped parts of collection, and the two clients measure elapsed time differently. Request-time sums by repetition were 1,398.30, 1,225.08 and 1,203.90 seconds; these are descriptive measurements, not a speedup claim.

All 44 current source JPEGs were acquired before selection. Compared with published metadata, 33 changed byte length and three changed dimensions. Eleven of thirteen Greek JPEGs changed byte length, although Greek dimensions match. The original dataset contains no image content hashes establishing equality to the historical bytes. Both current model/projector files were hashed; loaded-model metadata and actual projector-load log evidence identify the matching files.

The first owned model was `lt-source-library-ed32dd6ed58f`; the Greek continuation was `lt-source-library-e660aa87b7dd40c8a5532498eddf05a0`. Both were unloaded and independently checked. No foreign model or server was terminated.

## Deposited-output reproduction

[Source Library / Embassy of the Free Mind, Zenodo 23678708](https://zenodo.org/records/23678708) supplies 1,737 observations. Prescribed first-copy deduplication leaves 1,724; all thirteen surplus duplicate observations remain documented. The upstream scorer is pinned at commit `6a5456b9f41bdb4ce7a1f287d5aba22741bb0c82`, SHA256 `c3d99cf6a17b76d726655fbdd4feba9c01b3be7298c1d74b1c084df489a8d2d7`.

| Reference availability | Recomputed observations | Unscored observations | Aligned among recomputed |
|---|---:|---:|---:|
| Public deposit: 27 of 44 references | 1,037 | 687 | 900 |
| With nine privately recovered exact references: 36 of 44 | 1,401 | 323 | 1,132 |
| Greek subset, entirely public: 13 references | 539 | 0 | 465 |

Nine withheld passages were recovered from ordinary primary-source access and matched their original UTF-8 SHA256 values: eight Armenian and one Latin. Text remains in ignored private artifacts, not tracked files or LM Studio requests. Eight references remain unavailable: six Chinese access challenges, one Armenian punctuation mismatch, and one Hebrew edition with unresolved rights. No challenge bypass, invented repair or withheld-text redistribution occurred. The new Greek run needs none of those private passages.

Four archived scores disagree with pinned rescoring beyond rounding tolerance: two Greek first-copy rows whose identical later duplicates have different stored scores, and two Armenian rows. Preserve the recorded scores and discrepancies; the unstamped historical scorer state does not establish the exact cause. API and production-pipeline observations are grouped separately by `(source, model)`, retaining provider/prompt arm distinctions.

References carry their source attributions and the deposit's CC BY-SA 4.0 terms; other deposited files are CC BY 4.0. The external AGPL-3.0 scorer remains a separately acquired research artifact, not vendored product code. This corpus is **evaluation-only and must not enter training**. See the [protocol audit](source-library-protocol-audit-2026-11-06.md) and [private-recovery metadata](source-library-private-recovery-2026-11-06.md).

## Reproduction tools and verification

- [Replay driver](../../scripts/replay-source-library-lmstudio.py): default preflight only, explicit execution, frozen hashes, strict resume, selected scope, total child deadlines and unconditional owned-model cleanup. Cleanup after host loss or SIGKILL is not guaranteed.
- [Deposited-output scorer](../../scripts/reproduce-source-library.mjs): exact consumed checksums, reference/overlay hashes, prescribed deduplication and separate source/model groups.
- [Live replay scorer](../../scripts/score-source-library-replay.mjs): all 132 identities retained, selected 39 reported separately, missing outputs never invented and private/raw/error text omitted from score outputs.

**40 Python and 41 Node tests pass**, using generated fixtures and process/HTTP doubles; none performs fitting or real inference. Actual preflight additionally verified the frozen local inputs and all inherited request/response evidence without making model calls. Independent reviews retained demonstrated before/after regressions for cleanup, terminal-status forgery, scope validation and scoring denominators: [runner review](source-library-runner-independent-review-2026-11-06.md), [live-source review](source-library-live-review-2026-11-06.md), [scorer review](source-library-scorer-independent-review-2026-11-06.md).

Frozen local evidence: [.artifacts/vlm/source-library-reproduction-2026-11-06](../../.artifacts/vlm/source-library-reproduction-2026-11-06). Final archive outputs are `final-offline-public` and `final-offline-private`; Greek outputs are `final-live-greek-scored-v1`; collection and cleanup are `live-greek-reviewed-v1`. The executable replay copy hashes to `561be620cc98ba78626780a72348d933d20a046637837919a7e129ea68bd2447`. Final archive/live scorers hash to `4cb1f2dbd1be75f563a1ab8c5af21647f518b2ad6bd51ff17ba52e0057e4c50e` and `984e8aca260aa762eb6167966d747f02e03e02149aee8fddaa91ac0218dcd23c`.

Final Greek scoring command, after acquiring/fixing the named local artifacts:

```sh
node scripts/score-source-library-replay.mjs \
  .artifacts/vlm/source-library-reproduction-2026-11-06/original \
  .artifacts/vlm/source-library-audit-2026-11-06/metrics.mjs \
  .artifacts/vlm/source-library-reproduction-2026-11-06/live-greek-reviewed-v1/plan.json \
  .artifacts/vlm/source-library-reproduction-2026-11-06/live-greek-reviewed-v1/attempts.json \
  .artifacts/vlm/source-library-reproduction-2026-11-06/FRESH_GREEK_SCORE_DIRECTORY
```

Fresh clones do not include ignored model/data/image artifacts. Exact command arrays and source/image/model hashes are retained locally; current URLs alone cannot recover historical image equality.
