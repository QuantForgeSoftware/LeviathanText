# Permissive imaging qualification — November 6

**The ImageSharp replacement gate remains open. No production dependency or decoder changed.** A standalone experimental TIFF/QOI candidate is now available under `tools/LeviathanText.Imaging.Compatibility`, outside the production solution and graph. The TIFF compatibility screen fails; QOI matches the current public decoder on the registered tiny valid cases. Neither outcome establishes parser security, production readiness or cross-platform support.

## TIFF result and concrete blocking differences

The registered matrix contains **54 named cases, 51 distinct encoded-byte hashes**: the earlier ten TIFF and eight orientation fixtures, plus newly generated Pillow 12.2.0/libtiff images. Compressed `I;16B` saves normalize byte order and duplicate three `I;16` byte sequences; they are not independent confirmations. Sources were frozen before comparison. The unchanged public `ImageDecoder.Decode`, `DecodeBounded(...,24)` and `DecodeBand(...,1,2)` are compared with the isolated candidate using exact canonical `SKBitmap.GetPixel` RGBA bytes, dimensions and original-source SHA256. No lossy/color tolerance was declared or applied, including the retained JPEG-compressed TIFF.

- **40 exact full/bounded/band matches.** These include classic/BigTIFF, tiled, Group 4, LZW, Deflate, JPEG, PackBits, RGB/grayscale/CMYK, varied unassociated alpha, first page of multi-directory files and all eight stored orientations in the tested fixtures.
- **13 compatibility differences.** A Group 3/BlackIsZero bilevel fixture differs by up to 255. Eight named 16-bit grayscale fixtures and four palette fixtures differ by up to 1 per channel. Every compared frame/source checksum agrees; these are pixel differences, not source mutation or orientation changes.
- **One production refusal.** Production rejects the generated uncompressed 1-bit fixture. The first matrix intentionally records this as a baseline refusal rather than assigning an invented parity result; candidate output is not observed for that row in this matrix.

Independent Pillow/libtiff decoding matches the candidate on the Group 3 fixture and differs from production. This identifies a concrete baseline interpretation discrepancy requiring a dedicated public-decoder reproduction and source-bit oracle; it does not justify silently changing production output during dependency replacement. The palette candidate also matches Pillow, but that does not select a normalization rule automatically.

For the twelve named 16-bit/palette differences, independent arithmetic on the decoded 16-bit grayscale samples or the original 16-bit ColorMap entries explains the mismatch exactly: production matches `(sample*255+32767)/65535` (nearest normalized conversion), while the candidate RGBA interface matches `sample >> 8`. Floor-normalized conversion matches neither. Pillow's direct 16-bit→RGBA conversion clips values, so it was explicitly rejected as an 8-bit correctness oracle. Preserve the existing pixel contract or explicitly qualify a separately reviewed correction; do not relax the exact comparison tolerance after seeing these results.

Evidence: `.artifacts/experiments/permissive-tiff-v1/{registration-v1.json,results-v1.json,conversion-rules-v1.json,independent-pillow-diagnostic-v1.json}`. `source-archive-v1.json` maps every registered source/binary/input to an exact retained copy under `frozen-v1/`, before adding the separate QOI component. Original inputs/results remain unchanged.

## Experimental admission and ownership

`TiffPreflight` checks classic/BigTIFF byte order, first-directory ranges/counts, known field element sizes, duplicate tags, metadata references, source dimensions, samples/bits/planar layout, strip/tile counts and encoded ranges before calling BitMiracle. It never follows a second directory or modifies source bytes. The candidate resets orientation only on its in-memory first directory and copies LibTiff's already associated-alpha RGBA values into a premultiplied Skia bitmap. No process-global error handler/configuration is changed by the decoder.

Experimental limits are **64 MiB encoded,12000 per dimension,32 million pixels,512 first-directory fields,8 MiB aggregate referenced field data,65536 storage segments and 64 MiB decoded bytes per storage block**. They are intentionally narrower than production's 512 MiB/144 million-pixel envelope and are **not adopted as a silent compatibility restriction**. All source bytes, first-frame choices, coordinate behavior and checksums remain production-owned until the full replacement gate passes.

Bounded previews and bands currently decode the complete admitted first frame and then resize/subset. They do not provide true region decoding or codec-level scaling. A32 million-pixel TIFF can require a 128 MB managed raster plus a 128 MB native bitmap, encoded bytes, codec scratch and resampling intermediates. Tag/raster bounds do not prove a process-wide memory/CPU cap. Cancellation is checked before/after codec work and during destination rows, but cannot interrupt the codec's synchronous decode. Native faults, allocation failures before wrappers return, full malformed-input/fuzz qualification, maintenance/security ownership and other RIDs remain open.

The 38 TIFF regression observations include all orientations, first-frame/source identity, BigTIFF inline values/64-bit offsets, malformed/truncated/oversized directory/storage headers, cancellation/disposal, literal preview/band bounds, and 5000 deterministic header mutations that call preflight only. An initial test incorrectly assumed `SetErrorHandler(null)` disables LibTiff errors; documented behavior resets the default. The corrected controlled sentinel test verifies that decoding preserves the installed handler and restores test state. No production handler is changed. The first sandbox test runner could not bind its required local channel; its aborted receipt is preserved. Fresh native restore removed stale NU1900 network warnings, and the corrected tests passed.

## QOI result and remaining framing work

`BoundedQoiDecoder` independently implements the [official QOI1.0 specification](https://qoiformat.org/qoi-specification.pdf); no ImageSharp/vendor decoder code was copied. All six chunk forms, initial index/previous-pixel semantics, channel-delta wraparound, nonpremultiplied alpha, informative RGB/RGBA/colorspace fields and exact destination/source ownership are covered. The decoder uses the same experimental encoded/dimension/pixel ceiling, snapshots input bytes, checks cancellation per row, and disposes its bitmap on failed publication.

**33/33 registered valid cases match production exactly** in RGBA pixels, dimensions and source SHA: opaque/alpha gradients, alpha 0/128/255, index cycling, long runs,1×1 images, both channel flags and both colorspaces, plus the original QOI inventory input. These are tiny generated inputs, not natural collection qualification or independent-model evidence. Sixteen additional generated observations cover all chunk forms, wraparound, transparent initial index versus opaque initial run, truncation, overlong runs, trailing chunks/end markers, dimensions, cancellation and disposal.

The candidate requires an exact end marker/no trailing chunks. The valid-case screen does not establish that its malformed/trailing acceptance matches production; a separate differential must record those differences before adoption. Resource measurements and large-file corpus behavior remain open. The remaining PBM-family and TGA paths are untouched, so this TIFF/QOI tool cannot replace the whole fallback.

Evidence: `.artifacts/experiments/permissive-qoi-v1/{registration-v1.json,results-v1.json}` and the experimental regression TRX/logs under the TIFF evidence directory. The initial frozen prototype suite passes 54 tests (38 TIFF+16 QOI); the ownership correction below adds three controls for a current 57/57 pass (41 TIFF+16 QOI). The unchanged production Imaging suite passes 148 tests. Builds report 0 compiler warnings/errors; no fitting, model/provider invocation or training occurred.

## Dependencies, notices and rebuild

The tool pins BitMiracle.LibTiff.NET2.4.660 and the existing SkiaSharp 4.153.1; no production reference is added. BitMiracle has no NuGet dependencies. Its [official published license](https://bitmiracle.github.io/libtiff.net/help/articles/license.html) provides BSD-style redistribution terms and retains IJG/libtiff/ComponentAce notices; the [repository notice](https://raw.githubusercontent.com/BitMiracle/libtiff.net/master/license.txt) is retained verbatim with the tool. The package uses a license URL and does not embed the license text. Its nuspec copyright says 2008–2024, while the published page says 2008–2019 and repository notice 2008–2023; these source differences are recorded without rewriting vendor text. Preserve both package metadata and fetched notices. QOI's [reference implementation MIT notice](https://raw.githubusercontent.com/phoboslab/qoi/master/LICENSE) is retained as attribution; the decoder was written from the format description. Existing Skia/native notices and per-RID review remain required.

A fresh isolated NuGet audit is retained as evidence only; advisory absence does not establish that this parser is maintained, secure or covers modern libtiff defects. The six existing production ImageSharp advisories remain a release blocker. Stock LGPL-bearing Magick distributions were not added. No license-enforcement bypass, package source substitution, production removal or runtime upload occurred.

Rebuild the isolated project with `dotnet build tools/LeviathanText.Imaging.Compatibility/LeviathanText.Imaging.Compatibility.csproj -c Release`. Run its dedicated test project with all four no-fitting/no-corpus/no-locked/no-live environment flags set to 0 and the exact six-class exclusion filter from `scripts/verify-engineering.sh`. The prototype is not included in that script's production suite. Qualification harness source, exact binaries/input hashes and commands are retained in the evidence directories. No cross-platform result, complete engineering-suite rerun or performance acceptance is inferred from these focused checks.


## Independent review correction and framing differential

Independent review reproduced a real source-identity defect in the frozen TIFF prototype: the caller-owned `byte[]` was preflighted, then read by the codec, then hashed after decoding. Concurrent caller buffer reuse could change the admitted headers or bind earlier pixels to later source bytes. In the unchanged public `Decode` race, three of six registered mutation delays returned the original pixel with the mutated-byte hash. This was an experimental defect; no production decoder was changed or exposed to it.

The corrected public method checks cancellation and the 64 MiB encoded ceiling **before** creating an owned byte copy, then preflights, decodes and hashes that same owned sequence. The independent exact public-race replay reports **0/6 inconsistent identities**, versus 3/6 on the frozen original, without invoking a diagnostic callback. Three permanent generated controls separately mutate caller pixels/header after admission and verify the original frame/hash, and verify that an oversized refusal does not allocate another full encoded buffer. The internal callback is test-only; public race evidence remains separate. Both frozen original and repaired source versions remain retained. Input copying adds an admitted encoded-buffer allocation of up to 64 MiB; no speed/RSS acceptance is claimed from this repair.

A separate registered 16-case QOI framing differential now records two valid cases accepted by both decoders, thirteen malformed/dimension cases refused by both, and one explicit policy difference: the baseline accepts a byte after its end marker while the candidate refuses it. No predicate or tolerance was relaxed. The cases include truncated RGB/RGBA/luma and marker data, excessive run length, bad channel/colorspace values and bounded dimension refusals. This is tiny generated format evidence, not a comprehensive parser/security proof. Evidence: `.artifacts/experiments/permissive-qoi-framing-v1/{registration-v1.json,results-v1.json}`.

Independent race source/binaries/logs live under `.artifacts/experiments/permissive-imaging-independent-v1/`. The earlier `review-source-freeze-v1.json` and all frozen 54-case/QOI results remain historical and unchanged. A separately identified repaired-source freeze must be used for further qualification. TIFF's thirteen pixel discrepancies and production's six ImageSharp advisories remain unresolved.

The independent correction review is available in [the dedicated report](permissive-imaging-independent-review-2026-11-06.md). `review-source-freeze-v2.json` binds the repaired TIFF/QOI source, tests, notices and both reports; AdditionalFormats is a separate later prototype and is not covered by that review.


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

After the ownership repair, a separately registered unmeasured functional replay (`registration-v2.json`/`results-v2.json`) reproduced the complete original54-case JSON exactly, including its13 pixel differences and one baseline refusal. This confirms immutable-input behavior was preserved by the ownership repair; it does not close those compatibility gaps or repeat the resource campaign.
