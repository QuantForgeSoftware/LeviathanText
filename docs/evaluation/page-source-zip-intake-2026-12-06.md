# PAGE and images ZIP intake, December 6, 2026

**Import PAGE and images ZIP** previews the registered image basename, PAGE member, source dimensions, line count and page order. It accepts the numbered LeviathanText selected-page archive and the flat eScriptorium PAGE export with images. For the flat archive, the physical METS order and its image references must agree with the PAGE image basenames and raw dimensions.

One approval adds the ordered pages to the selected collection in a single project save. Each page gets its own native object, surface and capture. This keeps a selection drawn from different manuscripts from becoming one physical object. The collection retains the original image bytes and PAGE markup, one shared source manifest and, for the flat archive, the supplied METS file. Repeating the exact ZIP returns its saved page identities after the source files have been checked.

The browser admitted two real archives into separate disposable collections. The first was the existing LeviathanText source ZIP. The second came from the unmodified eScriptorium v26.10 PAGE exporter with images and untyped regions selected. Both contained Vaticanus GA 03 page 1352 followed by Sinaiticus GA 01 folio 256r.

| Input archive | Images with exact source bytes | Ordered regions | Line masks and baselines | Current diplomatic readings | Native version increase |
| --- | ---: | ---: | ---: | ---: | ---: |
| LeviathanText PAGE and images | 2 | 7 | 323 masks and 323 baselines | 9 | 1 |
| Stock eScriptorium PAGE and images | 2 | 7 | 323 masks and 323 baselines | 9 | 1 |

While the native archive was committing, Chrome withheld its successful response. Retrying returned the same two records. After an independent API restart, an authorized reader exported all four received pages. Every resulting PAGE file passed the cached 2019 schema. Image bytes, region and line order, masks, baselines and the current diplomatic readings matched the corresponding inputs.

Admission checks cover regular ZIP members, declared and extracted sizes, member CRCs, safe distinct filenames, PAGE dimensions and geometry, and the current writer's access. A mismatch on the second page leaves the collection unchanged. Concurrent exact requests committed once. Revoking access during image admission removed the staged files and preserved the collection. The full runs passed 770 API tests and 1,425 Chrome tests. The API run skipped three optional layout-model tests. The stock re-export used the pinned release, with zero external requests, new recognition runs or Neon spend. [Counts and verification hashes](page-source-zip-intake-2026-12-06-counts.json) · [HTTP controls](../../tests/LeviathanText.Api.Tests/PageSourceArchiveUploadHttpTests.cs) · [Browser controls](../../web/src/app/page-source-archive-panel.spec.ts)
