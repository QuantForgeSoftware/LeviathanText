# Native rescue for duplicate revision IDs within a surface

Bundle export now detects duplicate revision IDs in the surface that supplies the revision lookup. It emits a native rescue ZIP with the canonical project bytes and a `revision-id` omission reason. Both revisions remain in the project, and the existing integrity finding remains visible.

All four same-surface baseline exports threw an argument exception when building the revision dictionary. Identical and different readings both failed, with image inclusion on or off. All four candidate cases produced complete rescue ZIPs. The cross-surface control still reports a duplicate in the integrity audit and produces a full bundle, consistent with the convenience exporters' surface-local lookup.

The first candidate run exposed an existing destination-preservation test that used duplicate revisions to force an error. The fixture now uses a separate export failure after staging opens and still checks exact destination bytes and staged-file cleanup. All 116 focused tests passed. Evidence is retained under `.artifacts/native-duplicate-revision-rescue-2026-11-10/`.
