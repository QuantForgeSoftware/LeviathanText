# Geometry and order writes validate the returned acknowledgement

The mounted geometry editor checks the returned line ID, source frame,
polygon and baseline against the exact submitted geometry. Point order and
coordinate values must match. Region and line ordering check the returned
surface or region ID and the complete saved sequence. The editor computes
that sequence from the captured baseline and the submitted permutation,
preserving the positions of entries outside the selected frame.

A mismatch follows the existing unknown-outcome path. The editor keeps its
original baseline, draft and captured request, and blocks Save and Reset.
It issues no fresh read or repeated write. The existing generation fence
still discards stale responses, and a valid acknowledgement advances the
baseline for the submitted state even when the user has made later edits.
Structure actions were outside this change.

The test-only ChromeHeadless baseline had 11 expected failures and 33
passes. The corrected focused suite passed all 90 tests. The generated
cases cover wrong scope, absent geometry, different or reordered points,
and omitted or moved off-frame entries. Positive controls include exact
geometry, full mixed-frame orders and later local edits. Existing positive
HTTP fixtures now return the same acknowledgement fields as the controller.

Logs are under
`.artifacts/experiments/geometry-write-acknowledgement-source-2026-11-11/`.
`before-actual.log` records the test-only baseline, `after.log` preserves
the first candidate run with four stale positive fixtures, and
`after-final.log` records the corrected suite. An initial sandboxed Chrome
attempt exited during the build and is retained in `before.log`.

These are generated frontend controls. They demonstrate the editor's
response handling and supply no authoritative outcome for an uncertain
write or permission to repeat it.

The integrated browser gate passed all 1,001 ChromeHeadless tests and the 499.51 kB production build.
