# Native restore verifies known review revision scope — November 11, 2026

The restore verifier now checks both the reviewed and corrected revision
links when they resolve uniquely within the surface. A revision from
another line scope cannot support the decision. The guard does not
choose among ambiguous or missing targets or change the decision's
outcome or text layer.

Two generated baselines returned success and replaced the destination
SQLite and cache despite a reviewed or corrected revision from another
line. The repair refuses both and preserves exact source, manifest,
destination and cache bytes. Eight controls retain acceptance, including
missing or duplicate links, a same-scope historical L2, Accept without a
correction and Dispute with a retained same-scope correction. All 90
focused and 3,364 full-gate tests passed, with 18 intentionally not
executed and zero build warnings or errors.

Local receipts: `.artifacts/native-backup-review-revision-scope-2026-11-11/`
and `.artifacts/engineering-2026-11-11-native-review-scope-final/`.
