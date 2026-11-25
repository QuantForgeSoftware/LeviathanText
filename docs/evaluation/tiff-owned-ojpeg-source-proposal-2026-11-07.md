# Owned small OJPEG source-only candidate

A wholly generated16×16 first-tile candidate is now available for independent byte review. It has **not been decoded, qualified as valid OJPEG, admitted into a cohort, or integrated into A20**. This closes a concrete construction step; the licensed valid-OJPEG acceptance gap remains open.

The primary [TIFF6 specification, §22 pp103–108](https://www.itu.int/itudoc/itu-t/com16/tiff-fx/docs/tiff6.pdf) describes a single-strip conversion whose strip pointer targets entropy data, while JPEGInterchangeFormat513 targets SOI and514 gives stream length. JPEGProc and per-component quantization/DC/AC table pointers remain required; adding513 alone is insufficient. [LibTIFF's TIFF Technical Note2](https://libtiff.gitlab.io/libtiff/specification/technote2.html) specifically warns that omitting auxiliary tables/strip pointers breaks the old scheme and documents its ambiguities. This is a historical decoder fixture experiment, not a proposal to emit Compression6 in production.

Artifact root `.artifacts/overnight-2026-11-07/ojpeg-owned-source-v1/` contains prospective `registration-v1.json`, a fixed-input pure Python `build_header.py`,9passing source-only `test_header.py` controls, and retained results. No image libraries, native codec, subprocesses, C# builds, network image downloads, providers, credentials or training were used. The code parses only known bounded source structure and performs no entropy decode. Its structural checks are deliberately narrow; they are not a general JPEG validator.

The source is the existing generated `sec01-independent-v1/fixtures/extension2/holdout-ycbcr-jpeg82-tiled.tif`, SHA256 `701d338f0590b905f4f2a015d3918160a6ed22b172d753abb90cd382a5823c72`. Its retained generator creates an RGB arithmetic pattern, then JPEG encodes it; generator and fixture pins are in `extension2-manifest.json`. No third-party photograph or image-specific licensing assumption is involved. All existing tiny standalone JPEG seeds found were3component; a grayscale variant would require a separately registered generation step.

The candidate reconstructs a byte-preserved complete JPEG stream from source JPEGTables and the first wholly in-bounds tile. It builds a new sorted firstIFD with Compression6,16×16 dimensions,8bit3component YCbCr2×2 geometry, explicit reference black/white, one strip, separate per-component table copies and513/514. It does not mutate a Compression7 tag. The pure tests recheck reproducibility, table pointer separation, TIFF bounds and JPEG/SOF framing refusals; all9passed. The independent inspection test is separate from the generator's IFD parser, but was authored by the same agent and is not peer qualification.

Current v2 pins:

- `build_header.py`: `664fa73885b6d40d579b1db12801a9e850766ab6825c1880819a827423b7ae98`.
- `UNQUALIFIED-owned-firsttile-ojpeg-v2.tif`: `695908209180efebe0c5ac1835aa6c0053f4a901192a6db25e0910e58cac2013`.
- `owned-firsttile-reference-pending-v2.jpg`: `0c670b715cc55d05feb478d72e6fa4f8219f321a1e66ccb720201ff478a5566d`.
- Retained v1 header/source snapshot is historical; v2 explicitly adds resolution/reference-black-white fields. Neither version was decoded.

Before any positive valid-OJPEG claim: independently review the IFD types/counts/table payloads, SOF/SOS consistency, entropy strip byte-count convention and exact full-frame geometry; register independent expected decoded pixels from the standalone JPEG before candidate execution; qualify the new TIFF with a bounded decoder in a coordinated window; then compare full pixels and test A20 firstIFD/SOF/size/ownership refusal gates. The original RGB formula is not decoded JPEG ground truth. A failed decoder result must remain retained, and must not motivate silent byte repair or widening caps. Native decoder provenance/security review remains separate from managed preopen checks.
