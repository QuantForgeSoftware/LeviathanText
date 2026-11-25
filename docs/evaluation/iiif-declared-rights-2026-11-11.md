# IIIF import retains the declared rights URI

IIIF Presentation 3 import now preserves the manifest's exact absolute rights URI in native object metadata under `iiif:rights`. The existing required statement supplies capture attribution independently. The metadata records what the manifest declares. [IIIF Presentation 3 rights](https://iiif.io/api/presentation/3.0/#rights)

The two generated baselines lost the URI with and without an attribution statement. The candidate retained the exact URI in both cases, preserved the absent-rights behavior, and kept capture attribution independent. Two manifests with a shared rights URI did not produce an overlap finding. The local source files and native serialization were preserved. All 14 focused tests passed. No image or rights URL was fetched.

Evidence is retained under `.artifacts/iiif-declared-rights-2026-11-11/`.
