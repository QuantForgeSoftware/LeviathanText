# PNM/TGA isolated qualification — November 6

**No production decoder, dependency or source capture changed. SEC-01 remains open.** The standalone `AdditionalFormats` project under `tools/LeviathanText.Imaging.Compatibility/` implements independently written Netpbm P1–P6 and TGA image-data prototypes. It references only the product's existing SkiaSharp version and is outside the production solution and the earlier TIFF/QOI project. The [TIFF/QOI qualification and open release gates](permissive-imaging-qualification-2026-11-06.md) still apply.

## Exact registered comparison

The generated matrix has **107 unique byte sequences:32 PNM and 75 TGA**. Every input, source, harness and managed binary was hash-pinned before evaluation. All images are tiny; the complete process has a 60-second limit, and no decompression-attack or corpus input was used. Comparison uses the actual public production `ImageDecoder.Decode` and exact canonical `SKBitmap.GetPixel` RGBA bytes, dimensions and original encoded SHA256. No pixel tolerance or dropped refusal was introduced.

| Family | Initial candidate | Qualified second candidate | Qualification limit |
|---|---|---|---|
| PNM,32 cases |18 exact,14 pixel differences|Unchanged:18 exact,14 differences|Source/sample/maximum/separator interpretation must be resolved explicitly |
| TGA,75 cases |35 exact,16 differences,24 baseline refusals|51 exact,24 baseline refusals|All baseline-accepted cases now match; nonzero-first palette entries are not accepted by baseline |

All recorded source hashes and compared frame dimensions agree. A baseline refusal is retained; the candidate is still evaluated independently. The candidate accepts all 24 TGA nonzero-first palette cases, but this is not automatically a production feature or proof of universal TGA compatibility.

The initial TGA15/16-bit sample expansion replicated high bits and differed by 1. The isolated second version uses nearest normalized conversion, `(value*255+15)/31`, preserving the existing output contract. An exhaustive literal 32-entry gray table is a permanent regression; the **same frozen 107 inputs** retain the original failure and demonstrate the correction. No changed source image or relaxed criterion made it pass.

Evidence: `.artifacts/experiments/permissive-other-formats-v1/{registration-v1.json,results-v1.json,registration-v2.json,results-v2.json}`. `source-archive-v1.json` retains the initial source/binaries/input bytes as independently checkable files before the arithmetic repair. The second harness explicitly includes source identity in its result classification; the first matrix's serialized source hashes were separately verified and all matched.

## Source oracles and canonical public-decoder reproductions

A separate oracle computes expected pixels from the original generated bit/numeric samples and the declared nearest normalized 8-bit contract. It does not use candidate or baseline outputs as targets. Thirty PNM cases have such an oracle; the CRLF separator probe and retained earlier inventory are explicitly excluded. Candidate matches 30/30, production 17/30. This identifies a baseline/profile issue rather than a justification for cloning legacy mistakes. The CRLF probe stays a separate delimiter-policy difference: strict Netpbm raster framing consumes one separator byte; treating CRLF as one newline requires explicit compatibility handling and can consume a genuine first raster LF if applied indiscriminately.

Fifteen additional **canonical tiny public-decoder reproductions**, with plain-text lines shorter than 70 characters, were pinned with literal source-derived expected pixels before either decoder ran. Candidate matches 15/15; production 7/15. Controls distinguish each issue from a generic decoder failure:

- Spaced and compact P1 encode the same nine bits. Production changes the first compact bit; candidate preserves the literal bit sequence.
- P2 Maxval 100 samples`0,50,100` become production`0,100,200`; nearest normalized target is`0,128,255`. Maxval 255 control is preserved. Maxval 1023 has a separate one-level normalization difference at its midpoint; this is a declared quantization-contract issue, not a catastrophic failure claim.
- P5/P6 big-endian 16-bit midpoint`32768` becomes 0 in production instead of 128 under the declared normalization. Equivalent 8-bit controls decode correctly.
- P5 raster bytes`35,10` after the required separator are genuine `#`/LF sample values. Production returns transparent-zero pixels while the plain-P2 control gives`35,10`; candidate preserves the literal binary samples with alpha 255.
- TGA first-palette-entry 0 control succeeds, while first-entry 5 with correctly offset indices is refused by production. Candidate returns the same red/blue pixels for both.
- An original explicit 8×4 bilevel source pattern is inverted by production's Group 3 route. The Group 4 control and isolated BitMiracle candidate match that same bit target. This repeats the TIFF observation without relying on a non-byte-aligned row or a decoder-generated target.

Evidence: `.artifacts/experiments/permissive-format-reproductions-v1/{registration-v1.json,results-v1.json}` and `permissive-other-formats-v1/pnm-source-oracle-v1.json`. These are concrete bugs/capability gaps and quantization-policy differences to resolve in a reviewed replacement design; they are not adopted product fixes, scholarly labels or recognition-accuracy results.

## Contracts implemented and remaining gaps

The Netpbm prototype reads plain/binary PBM, PGM and PPM, including 1–65535 maxima, big-endian 16-bit raw samples, comments, compact plain bits, packed row padding and first-image-only raw sequences. The checksum covers the complete owned encoded snapshot, including unused later images. Binary framing does not misclassify a genuine initial whitespace/`#` sample as header text. Numeric samples are normalized with explicit nearest integer arithmetic; no gamma conversion is performed. It is not a PAM/P7 implementation or a complete file validator. CRLF and broader malformed/trailing policy remain explicit compatibility questions.

The TGA prototype handles image types 1/2/3 and RLE9/10/11;15/16/24/32-bit truecolor;8/16-bit grayscale;8/16-bit palette indices and 15/16/24/32-bit entries; all four origin flags; bounded image ID/color-map ranges; and mixed run/raw packets. First-entry palette offsets are honored. Unused source-position fields do not create a larger bitmap. It **does not interpret TGA 2 extension/developer-area metadata**, including possible alpha/gamma interpretation changes, and refuses interleaving flags. Footer/ID probes do not establish those unimplemented semantics. Additional legal color-map/attribute combinations, malformed compressed data, metadata policy and other RIDs remain open.

Both components check cancellation/64 MiB encoded size before making an owned snapshot and apply 12000-per-dimension/32 million-pixel output limits. PNM caps the admitted header at 1 MiB; TGA palette arithmetic bounds entries/ranges before destination allocation. Native output is BGRA8888 with premultiplied alpha and explicit failed-publication disposal. Cancellation is checked between rows and while traversing long header/comment sections. These deliberately narrower experimental bounds are **not** silently substituted for production's 512 MiB/144 million-pixel envelope. They do not prove process-wide native scratch, CPU or RSS bounds. Scaled/band routes, actual large captures, packaged RID behavior and resource/performance acceptance are not implemented or inferred from full-frame tiny-image parity.

The separate generated regression project passes **40/40** controls:22 PNM and 18 TGA, including source hashes/first-frame semantics, origin mapping, sample endian/normalization, alpha, palette offsets, malformed ranges/packets, dimensional admission, cancellation and bitmap disposal. The initial ref-struct primary-constructor build failed; the corrected explicit-span-field implementation builds with 0 warnings/errors. Every test invocation set all four fitting/corpus/locked/live flags to 0 and used the exact six-class exclusion filter. No model/provider, training, source-label acceptance, production adoption, commit or push occurred.

## Primary specifications and next integration work

The PNM components were written from the Netpbm [PBM](https://netpbm.sourceforge.net/doc/pbm.html), [PGM](https://netpbm.sourceforge.net/doc/pgm.html) and [PPM](https://netpbm.sourceforge.net/doc/ppm.html) specifications. TGA was written from Truevision's original 1991 Version 2.0 specification, retained from [this archival PDF mirror](https://raw.githubusercontent.com/DEAKSoftware/Truevision-TGA/master/truevision-tga.pdf); the [Library of Congress format record](https://www.loc.gov/preservation/digital/formats/fdd/fdd000180.shtml) identifies the original specification and its archival copies. No vendor codec implementation was copied. The downloaded specification remains local research material; it is not shipped as a new software dependency.

Before integrating, independently review the source/oracles and resolve PNM/Group 3 corrections as explicit bug fixes, rather than changing the acceptance target to whatever either decoder emits. Preserve every currently working format, decide production resource-envelope and malformed/trailing behavior, implement Dimensions/DecodeBounded/DecodeBand through the same frame contract, measure resource/performance behavior, and qualify actual packaged platforms. TIFF's 16-bit/palette normalization differences and parser maintenance/security ownership still prevent removing ImageSharp. Existing advisory absence, these small generated controls and additional accepted palette files do not close that release gate.


## Relationship to the existing migration branch

The earlier [adapter/fork prototype](permissive-imaging-adapter-prototype-2026-11-05.md)
and [fork adoption review](permissive-imaging-fork-adoption-review-2026-11-06.md) already
record the named PNM/Group3 corrections, broad functional matrices, raw16-bit/alpha/BigTIFF
work and metadata/band/validation routes. The [A21 archive comparison](tiff-a21-archive-resource-comparison-2026-11-06.md)
still records a6MP latency regression and unresolved migration gates. That is the existing
migration branch; it is not superseded by this separate, smaller reference implementation.

This report's source oracles independently reconfirm earlier known behavior. They are not
newly discovered project bugs, newly approved exceptions, or a replacement for the mature
fork's broader evidence. The resource numbers concern only today's standalone prototypes,
not A21/V17. Reuse these independent fixtures/oracles and ownership controls in the existing
qualification workflow; do not silently substitute a parallel adapter or relabel historical
source/binary results. Production remains unchanged and SEC-01 remains open.
