# Browser IIIF qualification, December 6, 2026

An administrator used the compiled browser workspace to preview and import local IIIF Presentation 2 and 3 manifests. Both generated two-page fixtures retained publisher order, identifiers, image and service references, and attribution or declared rights. Preview left both collections empty. The tests watched a loopback image sentinel, which received zero connections.

The browser then imported the exact archived GA 053 owner manifest used in the prior CLI intake. All 521 pages matched the frozen source and CLI order, labels, image and service references, and attribution and rights fields. The manuscript declares [Public Domain Mark 1.0](https://creativecommons.org/publicdomain/mark/1.0/).

| Control | Successful confirmations | Objects saved | Pages saved | Final project version |
| --- | ---: | ---: | ---: | ---: |
| Previous browser endpoint, exact file confirmed twice | 2 | 2 | 1,042 | 3 |
| Updated endpoint, first committed response dropped, then exact file retried after Chrome reload | 2 | 1 | 521 | 2 |
| Updated endpoint, two parallel confirmations in a separate collection | 2 | 1 | 521 | 2 |

After reload, Chrome listed all 521 pages in source order. The retry reported that the manifest was already in the collection. A direct replay returned the original object ID and every original surface and capture ID. The parallel control returned one new receipt and one reused receipt with identical IDs. The retry is scoped to the collection and the exact uploaded bytes. Earlier records without a browser source digest have no retry binding. The administrator host-path import continues to use its own route.

The API tests verified that an anonymous or nonadministrator request is rejected before the body is read, and that administrator access is checked again after reading. Rejection controls covered malformed UTF-8 JSON, declared and streamed size excess, over 1,000 canvases, a changed preview digest, unsupported image and service references, URLs with embedded credentials, and read-only deployment. Each rejected test left the destination collection without imported pages.

| Verification | Passed |
| --- | ---: |
| Native IIIF API tests | 11 |
| Native IIIF application tests | 8 |
| Native IIIF CLI tests | 3 |
| Focused Chrome tests | 4 |
| Full Chrome suite | 1,390 |

The production browser build passed. These trials used disposable stores and verified zero image fetches during preview and import. No stock eScriptorium or Kraken run was needed. Paid OCR calls and Neon spend were both zero. [Counts and check hashes](iiif-browser-intake-2026-12-06-counts.json) · [API regressions](../../tests/LeviathanText.Api.Tests/IiifUploadHttpTests.cs) · [Browser regressions](../../web/src/app/projects-iiif.spec.ts)
