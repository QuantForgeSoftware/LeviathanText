# Isolated imaging qualification

These projects are outside the production solution. They qualify replacements for the
ImageSharp fallback without changing production dependencies, source pixels or saved captures.
The replacement gate remains open. Read [the qualification report](../../docs/evaluation/permissive-imaging-qualification-2026-11-06.md)
and [independent review](../../docs/evaluation/permissive-imaging-independent-review-2026-11-06.md).

`LeviathanText.Imaging.Compatibility.csproj` contains a bounded BitMiracle TIFF prototype
and an independent QOI decoder. `AdditionalFormats/AdditionalFormats.csproj` independently
qualifies Netpbm P1–P6 and TGA image data. The TIFF/QOI project does not compile the separate
AdditionalFormats sources. Both reuse the product's Skia version; neither references
ImageSharp. Only isolated comparison harnesses reference the unchanged production decoder.

The prototype envelope is narrower than production: 64 MiB encoded, 12000 per dimension,
32 million pixels. TIFF has additional field/storage bounds; PNM caps header data at 1 MiB.
These limits have not been adopted in product behavior. TIFF still fully materializes its
admitted first frame for resize/band output, and its synchronous codec is not interruptible
mid-call. TGA extension/developer metadata and broader native/parser/platform resource
qualification remain open. No clean advisory scan is a parser-security certification.

Use the dedicated generated test projects with the exact no-fitting/no-corpus/no-locked/
no-live environment policy and six-class exclusion filter from `scripts/verify-engineering.sh`:

- `tools/LeviathanText.Imaging.Compatibility/tests/Compatibility.Tests.csproj`
- `tools/LeviathanText.Imaging.Compatibility/AdditionalFormats/tests/AdditionalFormats.Tests.csproj`

Do not run the mixed ML project or fitting suites for this work. The production engineering
entry point does not automatically discover these isolated test projects. Preserve its
unchanged production test/filter behavior.

Reports retain named cases, exact input/source/binary hashes, prior failures and both
baseline/candidate outputs. Source versions used for completed experiments are retained as
`.cs.txt` outside Compile globs. A candidate matching selected fixtures is not whole-format
or application adoption. In particular, TIFF normalization and PNM baseline/spec differences,
QOI trailing-data policy, large-file resource envelopes and RID evidence require explicit
resolution before a complete fallback replacement.

The existing migration branch and its broader corpus are documented in the [earlier adapter report](../../docs/evaluation/permissive-imaging-adapter-prototype-2026-11-05.md). This pared-down reference implementation supplies independent fixtures/oracles, not a successor to that fork or evidence that its performance matches these standalone measurements.
