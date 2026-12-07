# Selected PAGE and source archive, December 6, 2026

LeviathanText can download selected standard PAGE and exact source images together. The control saves one ZIP with the original registered image filenames, separate image and PAGE members, and the chosen collection order. The earlier PAGE-only download is also available from the same selection.

The compiled browser workspace used the archived Vaticanus 1352 and Sinaiticus 256r sources. One download produced a 10,072,486-byte package with two source PNGs and two PAGE files. The images matched their stored SHA-256 digests. Each PAGE file matched the corresponding individual standard PAGE export after normalizing the generation timestamps and passed the pinned PAGE 2019 schema. A separate authorized reader export passed the same checks.

The unmodified eScriptorium v26.10 upload validator and ZIP parser accepted that single file into an empty document. The stock database retained both exact source images in order, alongside the following geometry and readings.

| Page | Line polygons and baselines | Regions | Current diplomatic readings |
| --- | ---: | ---: | ---: |
| Vaticanus 1352 | 133 | 3 | 4 |
| Sinaiticus 256r | 190 | 4 | 5 |
| Total | 323 | 7 | 9 |

The exact external IDs and reading order matched. The unchecked third source stayed outside the package. The previous stock handoff supplied the PAGE archive and the selected images separately. This run supplied all three components in one file. It establishes format acceptance and source fidelity on these pages.

Source packaging uses the same collection read permissions as PAGE-only export and rechecks the project version before delivering the ZIP. The API controls covered stale frames and versions, unauthorized and foreign collection access, changed bytes, missing recorded checksums, remote paths, symlinks, oversized inputs, incompatible formats and colliding filenames. The source package is limited to 12 pages and 64 MiB. The mounted run verified zero private staging files left after download.

Eight focused API tests and seven focused Chrome tests passed. The full API suite passed 739 tests, with two optional layout-model cases skipped. The full browser suite passed 1,401 tests with seed 17453. All trials ran offline and cost $0 in Neon credits. [Counts and verification hashes](page-source-archive-2026-12-06-counts.json) · [Native regressions](../../tests/LeviathanText.Api.Tests/StandardPageLayoutHttpTests.cs) · [Browser regressions](../../web/src/app/projects-page-order.spec.ts)
