# Selected-page named layout batch, December 6, 2026

An editor can explicitly queue one named layout profile for up to 12 blank pages of the same kind. The job records the profile name and version and binds each primary capture ID, frame ID and source SHA-256. The Worker loads the recorded weights, metadata and recovery recipe from its local configuration and checks the original image bytes before layout detection.

Chrome queued the Vienna profile for both sides of folio 94 using one profile-list read and one named queue request. It made zero preview requests during the queue action and displayed both Worker results. Independent single-page previews and explicit single-page saves on the same inputs gave the comparison geometry.

| Original image | Worker lines | Worker regions | Preview polygons and saved native geometry |
| --- | ---: | ---: | --- |
| Vienna 0094r | 52 | 1 | Exact match |
| Vienna 0094v | 58 | 1 | Exact match |

The comparison covered line polygons, baselines, region polygons and reading order. The unchecked 0086r page and both selected capture bindings were preserved. Repeating the exact queue request returned the original job ID. Changing the selection under the same request key returned HTTP 409.

The controlled failures exercised a named profile version mismatch, a registered source mismatch, a changed Worker recovery setting, changed bytes in a disposable capture, and layout already present at enqueue or added before execution. The Worker reported the affected page or profile and preserved its saved geometry. The original manuscript images and trained package files matched their input hashes.

| Identical white image control | Preview lines | Worker result | Saved regions | Project version |
| --- | ---: | --- | ---: | --- |
| Before the zero-line guard | 0 | `lines=0` | 1 | 2 → 3 |
| With the zero-line guard | 0 | `no-lines` | 0 | 2 → 2 |

The final Worker retained the exact blank page and capture. The full API suite passed 742 tests with three optional layout-model cases skipped. All 107 Worker tests and 1,406 Chrome tests passed. The checks used zero stock runs, hosted requests and Neon credits. [Counts and verification hashes](named-layout-batch-2026-12-06-counts.json) · [API regressions](../../tests/LeviathanText.Api.Tests/NamedLayoutJobHttpTests.cs) · [Worker regressions](../../tests/LeviathanText.Worker.Tests/LayoutProjectHandlerTests.cs) · [Browser regressions](../../web/src/app/projects-named-layout.spec.ts)
