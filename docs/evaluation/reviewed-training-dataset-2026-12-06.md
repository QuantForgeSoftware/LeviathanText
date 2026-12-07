# Reviewed training dataset preparation, December 6, 2026

The collection workspace can freeze a reviewed dataset from two to 12 selected pages, with limits of 1,200 candidate lines and 64 MiB. Assign selected pages by physical object to training or development. Keep related leaves and captures registered as one physical object, or assign their objects to the same partition when the collection represents them separately. The export rejects repeated source images and cross-partition reuse of recognized IIIF or PDF source identities.

The ZIP contains `dataset.json` and the exact checksummed local PNG or JPEG sources. The manifest records the project version, object and capture identities, original line polygons and baselines, text and exact revision IDs, and acceptance decision IDs. The export uses the current human L1 reading with a saved acceptance and agreement among its effective reviews. Exclusion counts identify unresolved, disputed, unreviewed, supplied, malformed or out-of-frame rows. Reserved or conflicting source split declarations refuse the affected selection.

The mounted test used three original manuscript sources with generated acceptance decisions in a disposable copy of the workspace. The counts document software behavior under those controlled decisions.

| Source | Assigned partition | Accepted labels | Other rows |
| --- | --- | ---: | ---: |
| Sinaiticus 250v | Training | 3 | 172 |
| Sinaiticus 256r | Training | 3 | 187 |
| Vaticanus 1352 | Development | 2 | 131 |
| Total | | 8 | 490 |

Both Sinaiticus pages belonged to one native object and received one split assignment. The Chrome download and the authorized reader's response were byte-identical. All three source checksums, original polygons and baselines, and selected text scalars matched their retained inputs.

## Validate or use a snapshot

```sh
leviathan validate reviewed-dataset /path/to/reviewed-dataset.zip
leviathan train lines /path/to/reviewed-dataset.zip --out /path/to/model --epochs 120
```

The validation command runs the same source checksum, geometry and native preprocessing path as `train lines`. It reports loaded train and development counts and development graphemes absent from the training alphabet. The mounted real-source sample loaded six training and two development lines. It reported one out-of-vocabulary occurrence on a development line. The existing trainer requires those occurrences to be resolved through suitable training data. A separate generated fixture passed the native loader with both partitions using the same alphabet.

The read-only CLI controls rejected altered image bytes, a split crossing one physical object, the same source group with different checksum casing across splits, a reserved partition, missing acceptance evidence and an unrelated ZIP member. Validation created no workspace database.

## Generated training smoke

A separate browser export with four generated training lines and two generated development lines passed the alphabet check. The native CPU trainer completed one epoch, wrote model and optimizer checkpoints, and recorded the input manifest digest. The existing local recognizer loaded that package and returned one OCR row containing one character from a separately drawn image held out of both splits. This verifies execution and checkpoint compatibility.

The real-source snapshot was validated without fitting. The full API suite passed 741 tests, with three optional layout-model cases skipped. The full Chrome suite passed 1,403 tests. The trials recorded zero stock runs and $0 in Neon spend. [Counts and verification hashes](reviewed-training-dataset-2026-12-06-counts.json) · [HTTP regressions](../../tests/LeviathanText.Api.Tests/ReviewedDatasetHttpTests.cs) · [Browser regressions](../../web/src/app/projects-reviewed-dataset.spec.ts)
