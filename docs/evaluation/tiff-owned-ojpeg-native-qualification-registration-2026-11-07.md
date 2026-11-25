# Independent owned OJPEG byte review and native qualification registration

**Prepared only: zero native image-codec calls.** Exact source/input/native identities, pure controls, commands and failure gates are sealed before execution. Root must review the packet/guards and write the exact approval/deadline binding; there is no execution approval in this registration. No training, model, production, A20/A22 composition or performance campaign is included.

Registration: `.artifacts/experiments/sec01-owned-ojpeg-qualification-v1/native-registration-v2.json`, SHA256 `6be4289d86f7531621517e54a4a8069fdf6ba85d57fbb09581fb1b007b5e6907`. Controller `native-controller-v2.py` (SHA256 `678d88f2c8a128ac3eee01432fa6091443e9ff3aceefb764534bf6f70e80ddb7`) refuses without `native-root-binding-v2.json`. The earlier `802c6d73` registration/controller remains retained and unexecuted. The output location is fixed and must not already exist; no automatic retry, alternative input, byte repair or flag change is allowed.

## Independent source and byte review

The separate author's [construction proposal](tiff-owned-ojpeg-source-proposal-2026-11-07.md) and nine structural controls remain separate from native qualification. I inspected the frozen generator and independently parsed the source TIFF, candidate TIFF, complete JPEG, component tables, SOF/SOS and entropy spans without importing the generator or any codec. No new structural blocker was found.

The [TIFF6 specification, §22 pp103–108](https://www.itu.int/itudoc/itu-t/com16/tiff-fx/docs/tiff6.pdf) supports the single-strip entropy pointer, JIF pointer/length and process/component table organization. [Technical Note2](https://libtiff.gitlab.io/libtiff/specification/technote2.html) describes the old design's ambiguities and the incompatibility of merely supplying a JPEG stream pointer while omitting auxiliary tables/strip information. Neither source makes this inspected byte candidate a successfully decoded image.

Observed v2 facts are retained in `independent-byte-review-v1.json`:

- Candidate SHA256 `695908209180efebe0c5ac1835aa6c0053f4a901192a6db25e0910e58cac2013`; standalone JPEG `0c670b715cc55d05feb478d72e6fa4f8219f321a1e66ccb720201ff478a5566d`.
- One sorted Classic TIFF IFD, 16×16, 8-bit three-component YCbCr 2×2, orientation1, one strip; explicit process, resolution and reference fields.
- The complete JPEG is 733 bytes at JIF offset1112. Its entropy begins at relative605, hence strip offset1717; byte count126 excludes the final two-byte EOI.
- All nine per-component table payloads match their JPEG DQT/DHT selectors and have separate, bounded, nonoverlapping copies. JIF bytes exactly match the standalone JPEG. The JPEG also exactly reconstructs from the fixed owned source's tables plus first tile.

**The strip-count/EOI convention remains unqualified.** Even successful native JIF-based reading might not establish that the decoder actually relied on strip byte count. Do not silently add a no-JIF variant or claim normative/universal validity from this comparison. Any strip-driven control needs separate registration.

## Exact ordered native calls

Read-only Mach-O inspection resolves `/opt/homebrew/bin/djpeg` to installed jpeg-turbo3.2.0 and `/opt/homebrew/bin/tiff2rgba` to installed LibTIFF4.7.2. `native-dependency-freeze-v1.json` pins eight non-system executable/library files, UUIDs, sizes, declared dependencies, resolved paths, install receipts and inspection metadata. Codec invocation count in that inspection is zero. System shared-cache declarations/actual observations are explicit and are **not individually byte hashed**; this is not a whole-OS or all-native-security clearance.

1. Run the frozen absolute `djpeg` executable with `-strict -nosmooth -rgb -pnm -maxmemory 16m -outfile reference.ppm` and only the frozen standalone JPEG.
2. Require clean exit, exact observed loaded dependency identity, no codec diagnostics and a bounded 16×16 RGB8 P6 output. Seal its 768 top-left RGB bytes, hash and admission receipt **before** the OJPEG call. The original arithmetic RGB formula is not JPEG ground truth.
3. Run the frozen absolute `tiff2rgba` executable with `-M 16 -c none -n` and only the frozen OJPEG candidate, producing `ojpeg-rgb.tif`.
4. Require clean exit, native identity/closure and a bounded single-frame uncompressed contiguous RGB8 TIFF. Compare all 768 top-left RGB bytes exactly with the sealed reference. Preserve every output, diagnostic, return code, receipt and untouched slot on any failure.

The native [djpeg documentation](https://raw.githubusercontent.com/libjpeg-turbo/libjpeg-turbo/3.2.0/doc/usage.txt) describes these explicit RGB/PNM, non-smoothed and memory options. The [tiff2rgba documentation](https://libtiff.gitlab.io/libtiff/tools/tiff2rgba.html) describes uncompressed output, removal of alpha and its allocation setting. `16m` is 16,000,000 bytes for djpeg; `-M16` is a 16MiB allocation option for tiff2rgba. Neither is a total-process memory bound.

## Bounds, attribution and interpretation

Each owned process has 10s wall, 5s CPU, a128MiB cap applied to **observed RSS samples only**, 64KiB per individual log/output and disabled core files. A very fast child may finish before any sample: v2 reports the actual sample count and a null maximum when count0, rather than inventing a0-byte observation. A positive RSS observation was not an admission condition in v1 and is not silently added/removed in v2. Native functional qualification does not assert memory acceptance, a hard RSS bound or true peak. The whole controller has an independently joined 90s guard and at least12s visit/cleanup reserve. Native stdout/stderr are file backed; stdin is closed; CPU/file limits and kill/reap cleanup apply even on failure/interruption. The environment is a small fixed allowlist, with no inherited credential/environment dump. All source/input/non-system native pins are rechecked before/after children; known owned PIDs must be absent at completion.

`DYLD_PRINT_LIBRARIES=1` must produce expected child-PID/path/UUID observations, matched to exact non-system file hashes. Missing, unexpected, foreign-PID or byte/UUID-drift observations refuse qualification. System paths/UUIDs remain separately reported without a false individual-file-hash claim. The reference uses strict warnings and accepts no codec diagnostics. The candidate permits at most one exact predeclared OJPEG deprecation warning; every recovery/corruption/unexpected diagnostic refuses. No general warning suppression is used.

Pure parsers do no decompression, resampling, YCbCr conversion, alpha or row-orientation repair. They accept only the declared RGB8 profile; missing orientation can use only the explicit recorded TIFF default1. They handle exact source extents and strip rows and reject unsupported geometry/format. All RGB channels must match: max delta0 and differing scalar count0. Upsampling, color conversion or rounding may differ between valid decoders; a mismatch remains negative with descriptive deltas and **no tolerance change**. The two routes share installed libjpeg, so they do not establish independent entropy-decoder agreement.

Thirty-two independent pure parser/attribution controls pass; their receipt is `parser-controls-v3.log`. The earlier20 parser-only pass and a later three-failure test-fixture path-alias run remain retained. That failure was in generated test paths (`/var` versus canonical `/private/var`), fixed by canonicalizing the test fixture; no native image call occurred and no decoder behavior was changed. Final Python sources compile. The existing joined global guard was reused; root still reviews the complete new controller before any native invocation.

A positive `qualifiedNativeFixture` means only this fixed generated container decoded on the pinned local route with exact reference pixels, diagnostics, identities and cleanup. `containerDecoded` and `exactRgbMatch` remain distinct. `stripCountConventionIndependentlySettled` and `universalFormatValidityAsserted` remain false. No result changes A20/A22 admission, vendor security/licensing, performance, RID support, model accuracy or production adoption. Actual results and independent final review are still pending.

The prospective v2 change is limited to RSS observation reporting. Four new pure controls pass (`rss-controls-v1.log`) for zero/one/multiple samples, impossible inputs and explicit non-acceptance fields. Commands, inputs, flags, comparison tolerance and all original limits are unchanged; no native visit was used to choose the change. The controller compiles; actual source/loader/diagnostic/cleanup evidence remains pending root execution review.
