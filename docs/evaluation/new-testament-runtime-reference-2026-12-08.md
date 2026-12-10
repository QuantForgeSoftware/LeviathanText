# Runtime GNT reference selection

December 8, 2026. The app can now compare saved readings with a user-selected Greek New Testament base text without rebuilding. In **Identify a New Testament passage**, choose **GNT base text → Use my GNT reference**, enter an edition/version name and select a UTF-8 TSV file. The bundled Patriarchal edition remains the default. The custom selection applies to the current surface and clears when leaving it or changing accounts; it is not a shared server setting.

The selected text drives both passage identification and candidate additions, omissions and substitutions. Lookup results record its edition name, exact-byte SHA-256 and verse count. The input may be a subset of the NT; the reported coverage does not imply a full edition. The app sends this comparison input to its server, with existing project membership and read-only access checks. It never overwrites raw OCR or diplomatic text.

CLI `identify`, OCR `--new-testament`, and `assist`/`apply` accept `--reference <verses.tsv> --reference-name <edition>`. An applied review must use the exact reference bytes and edition name used during preparation. Changing either requires a new review. The full raw document remains separate from the assisted text. [Usage and TSV format](../../data/new-testament/README.md)

## Validation

A controlled John 1:18 reading differs from the bundled edition at `θεὸς` / `υἱὸς`. Supplying a named reference containing the observed reading changes the candidate comparison from one difference to agreement while preserving the same source text. This demonstrates configurable comparison, not a new textual-critical judgment or an improvement in OCR accuracy.

Checks cover reference identity, unchanged raw metadata, unresolved variants, coverage abstention, duplicate/out-of-order verse locations, invalid encoding, empty/oversized inputs, missing CLI options, API membership/read-only access, UI file loading and selection, stale results, mismatched result fingerprints, and clearing reference content on navigation. The bundled corpus still contains 7,958 verses with SHA-256 `2b4c19d9880b0af19130fb1c60cfdc3e69c52b682c8f72d453a0a2bac7d3bad0`.

| Check | Result |
| --- | --- |
| Application suite | 1,031 passed; 3 existing fitting-gated skips |
| CLI suite | 814 passed; 5 existing fitting-gated skips |
| New Testament API tests | 3 passed |
| Browser suite | 1,452 passed, seed 68776 |
| Production web build | Passed |
| Focused application / CLI / browser checks | 36 / 7 / 51 passed |

No OCR/provider calls or fitting runs were needed. Existing ImageSharp package advisories were emitted; dependencies were unchanged. The implementation and tests were self-reviewed, not independently adjudicated. [Counts, source hashes and log hashes](new-testament-runtime-reference-2026-12-08-counts.json)

The prior 789-image OCR/Morpheus results and the 23-side/29-locus lookup evaluation remain their original measurements using their recorded inputs and references. Runtime-reference tests are separate feature evidence. They do not establish accuracy for every alternate edition, a complete apparatus across witnesses, or automatic adjudication of authentic variants.
