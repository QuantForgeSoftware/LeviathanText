# SL-MSS-FRAME-1 asset cohort — 6 November 2026

The12-stimulus asset cohort is prepared and frozen. **No inference, training or label acceptance was performed.** The runtime/driver/resource registration and execution approval are separate gates. Original source JPEGs and all previous benchmark outcomes remain unchanged.

Manifest: `.artifacts/vlm/source-library-framing-2026-11-06/cohort/manifest.json`

SHA256: `ba7f9f830aa376b2e5376a3f89987fc12b9d22fcf06d25325416b1c2deac1ed5`

Separate public-reference file SHA256: `3ac44693d42037cf05ebd6f0f4b5b26db2eb8af96b4058fe685888a3a9d9e861`.

## Fixed screen order and geometry

Coordinates are original source pixels, integer half-open `[x0,y0,x1,y1)`. The full variant covers the exact source frame. No natural image was resized, padded, rotated, enhanced or re-encoded. Each ROI is a lossless RGB PNG crop from the explicitly pinned Pillow decode; mapping is `source_x=roi_x+x0`, `source_y=roi_y+y0`, unit scales. Actual LM Studio JPEG decoding can differ slightly from Pillow; no cross-decoder pixel-identity claim is made.

| Screen slot | Stimulus | Dimensions | Encoded bytes | Source rectangle |
|---:|---|---:|---:|---|
| 0 | `greek-iliad-1--full` | 5519×9135 | 7,391,813 | [0,0,5519,9135) |
| 1 | `greek-iliad-1--roi` | 3270×4240 | 15,270,857 | [780,2760,4050,7000) |
| 2 | `greek-iliad-13-idomeneus--roi` | 3350×6000 | 21,790,119 | [450,1250,3800,7250) |
| 3 | `greek-iliad-13-idomeneus--full` | 5243×9135 | 6,087,700 | [0,0,5243,9135) |
| 4 | `greek-hero-pneumatica-178--full` | 2041×3170 | 575,384 | [0,0,2041,3170) |
| 5 | `greek-hero-pneumatica-178--roi` | 1815×2490 | 3,329,617 | [170,290,1985,2780) |
| 6 | `greek-simplicius-in-phys-150--roi` | 1860×2220 | 3,695,942 | [280,260,2140,2480) |
| 7 | `greek-simplicius-in-phys-150--full` | 2279×3685 | 758,065 | [0,0,2279,3685) |
| 8 | `blank-uniform--full` | 5519×9135 | 168,313 | [0,0,5519,9135) |
| 9 | `blank-uniform--roi` | 3270×4240 | 48,945 | [780,2760,4050,7000) |
| 10 | `blank-textured--roi` | 3270×4240 | 2,442,569 | [780,2760,4050,7000) |
| 11 | `blank-textured--full` | 5519×9135 | 6,500,793 | [0,0,5519,9135) |

Directions alternate by matched source pair: full→ROI, ROI→full. A later admitted replication uses reverse screen order for repetition2, then original screen order for repetition3:12+24=36maximum. This asset seal is not authorization to bypass the all-screen-gates-before-replication rule.

## Image and reference provenance

Four natural full JPEGs are byte-identical copies of the frozen current Source Library snapshot: two Rouse358 manuscript pages plus Hero178 and Simplicius150 printed controls. Every source/derived encoded hash, RGB pixel hash, decoded dimensions, MIME and exact transform is in the manifest. The two print files already differed in encoded length from historical publisher metadata; this previously disclosed drift is preserved, not repaired. Fresh full controls use exactly the same current image bytes as the preceding local39-request run.

All files satisfy≤40,000,000encoded bytes and≤80,000,000decoded pixels. Largest encoded stimulus is21,790,119bytes; largest frame is50,416,065pixels. Four full originals are JPEG and the remaining eight stimuli are PNG. Only standard RGB/RGBA images with opaque source alpha were admitted. RGB conversion here drops verified255alpha only; no ICC/gamma color transform was applied. ROI metadata was omitted rather than carrying an orientation transform. Source metadata/bytes remain intact.

`references.json` separately preserves the four exact public reference strings, source URLs and UTF-8 SHA256 from the pinned publisher file. These are normalized literary passage targets, not accepted diplomatic L1 or whole-page transcriptions. Blank entries have `expectedEmpty=true` and no reference string; no vacuous empty-reference metric is created. The request-facing manifest contains reference hashes but no target strings. The driver must not forward source slugs, titles, verse hints or reference metadata into the prompt.

## Controlled page-sized blanks

Retained `tone-1-blank.png` and `grain-1-blank.png` from `.artifacts/vlm-benchmark/diverse-blank-v1/fixtures/` remain unchanged. Their480×96RGBA tiles are verified fully opaque. The two new5519×9135RGB blank canvases use exact periodic tiling: `RGB(x,y)=parentRGBA(x mod480,y mod96).RGB`. Tile edges are clipped at the canvas boundary, with no interpolation or natural-image upsampling. Their ROIs use the exact IliadI rectangle `[780,2760,4050,7000)`.

`asset-provenance-v2.json` pins original parent bytes/recipe/generator/Python/Pillow; `cohort-verification.json` additionally pins decoded parent RGB/RGBA and verifies **every generated canvas pixel** against that tile recipe. Uniform/textured labels describe generated backgrounds, not historical blank manuscript pages. These retained development families provide page-budget hallucination controls, not fresh independent blank confirmation. Full/ROI blank success requires a real final empty string under the separately declared ASCII-whitespace policy; a failed/missing response cannot pass.

## Visual review and retained corrections

Root/operator independently viewed the four actual crops and original IliadI, approved printv2, then required two manuscript margin corrections before any inference: IliadI left850→780 to preserve its large initial M; IliadXIII left550→450 and top1340→1250 to retain first-line accents/initials. Blank ROI followed the revised IliadI geometry. All v1/v2 proposals and actual previews remain retained. The finalv3 manuscripts, printv2 pixels and generated blank previews were approved before sealing.

This is non-specialist passage-containment/frame review, not adjudication of Greek readings or all glyph shapes. ManuscriptI includes unavoidable neighboring Latin near its initial, and cut non-target header fragments can remain at frame edges. Cropping changes competing context and visual-budget allocation together; it is not a pure resolution manipulation. No pure-Greek mask, exact ink segmentation, training line or reading-order target is claimed.

## Reproduction and closure

Owned scripts are `prepare-assets.py` (v2 assets), `revise-v3.py` (pre-inference visual-review correction) and `verify-and-seal.py`. They operate only on pinned local images/references and own fresh artifact destinations; existing outputs cause refusal. No model, provider, network or C# test is invoked. The source originals are never opened for writing.

Final pixel/reference verification passed20groups:12stimulus/source MIME-size-dimension/hash/exact-crop checks,2whole-canvas tile verifications and6reference/expected-empty checks. `cohort-verification.json` records the results and asset hashes. `cohort-source-closure.json` adds script/reference/report hashes. Source originals and all prior frozen benchmark artifacts remain unchanged.

## Independent prospective scorer/runtime source review

The explicit generated-fixture framing Node test file passed21/21 (`scorer-independent-tests.log`). Source review confirms exact integer10-percentage-point manuscript improvement and1-point print-loss boundaries, unchanged≤35%word guard, all12normal completions, actual ASCII-empty blank strings and separate runtime-evidence admission. Missing/truncated/failed outputs cannot make the gate pass. No actual scoring or model call was performed in this asset task.

The runtime metadata extractor was also read, not executed. Two source-derived gaps were reported and the root owner corrected them before execution registration: actual stored request JSON now checks model/prompt/MIME and base64-decoded image SHA against the manifest; raw log copying is restricted to referenced event/campaign-hparam files with source/copy stability hashes. Its model-identifier/timestamp/grid joins remain operator-audited evidence, not tensor/binary attestation. Referenced raw files can still contain unrelated earlier entries; this is file-level selection, not content redaction. No remaining material blocker was found in that declared scope.

## Completed screen: independent runtime closure

The12-slot screen completed and its numerical gate failed; no replication is authorized by this audit. An independent read-only parser verified all12owned identifier/timestamp joins against the three retained raw log files, every cited metadata line, actual request JSON model/prompt/single-user-message/single-image structure, MIME and base64-decoded image SHA, and plan/ledger/cohort pins. All12have **one preprocessed image entry, one bitmap, grid origin0/0 and no overview**. Batch indices/counts are complete and sum exactly to each grid's image tokens; processing batches are not spatial tiles.

The manuscript full→ROI grids are49×82→56×72 (4018→4032tokens) and48×84→47×85 (4032→3995tokens). Grid×32 derived raster dimensions are a patch16/merge2 interpretation, not a float-pixel-buffer dump or exact binary execution attestation. Verified backend snapshot hashes remain unchanged for all16recorded files; this is file identity, not proof of which machine instructions ran.

The automated runtime sidecar's `loadHparams=[]` is preserved unchanged. Manual recovery from the retained `.12.log` found bare hparam lines111764/111773/111774/111777/111779/111780 specifying `qwen3vl_merger`, nominal image_size768, patch16, merge2, min8192 and max4194304pixels. These lie in the contiguous fresh load section bracketed by timed13:17:18model-load lines106077/108719 and13:17:23loaded352-tensor F16projector line111784; line111791 confirms the multimodal projector path. The timestamp-only extractor omitted these untimestamped lines. This is explicit manually recovered provenance, not silently repaired machine evidence or fresh native introspection.

Receipts: `independent-screen-runtime-audit.json` (eightcheckgroups allpass;12per-slot records), `manual-fresh-load-metadata.json` (exact11line references/raw log hashes and16backend-file checks), and `audit-runtime-independent.py`/its log. No model/provider calls, inference, scoring, original asset changes or frozen proof edits occurred during this independent check. The four blank responses being explanatory prose rather than empty remain workflow failures; no claim of fabricated Greek follows from that result.
