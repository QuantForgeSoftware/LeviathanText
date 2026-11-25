# Geometry structure writes validate the acknowledgement fields they receive

Add checks for a valid new line ID, the submitted region when named,
the exact source frame, and the submitted polygon and baseline in
order. The implicit-region route may select or create a region. The
editor checks the returned region ID's grammar in that case.

Split checks that the two returned line IDs are valid, distinct and
absent from the captured surface line list. Its response contains no
geometry or original line ID. Merge checks the returned ID against the
selected first line, which the service retains. The response has no
second-line field. Delete returns a bodyless HTTP 204 and has no line
identity to validate. Its existing status and reload path are unchanged.

A malformed acknowledgement retains the exact captured request under
the existing unknown-outcome lock. Add also retains the box. No fresh
read, repeat write or discard follows. Valid acknowledgements continue
through the existing reload path.

The test-only ChromeHeadless baseline reproduced nine failures and
passed 47 tests. The corrected focused geometry and workspace boundary
suite passed all 102 tests, including valid explicit and implicit Add,
Split and Merge. The baseline and candidate logs are retained in
`.artifacts/experiments/geometry-structure-acknowledgement-source-2026-11-11/`.
These generated frontend controls cover acknowledgement handling. They
establish no general reconciliation rule for an uncertain write.
