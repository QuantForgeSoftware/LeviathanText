# Mounted L1 Save validates its acknowledgement before refreshing

The editor now checks the returned revision ID, surface, L1 layer
and merge flag before acknowledging Save. A named parent may receive
a real merged result. A first revision against an expected-empty
history requires a false merge flag. A result ID must be valid and
distinct from the submitted parent.

A malformed response keeps the original submitted text, named or
empty parent, loaded ancestor and any later edits under the existing
unknown-outcome lock. It triggers no metadata read or repeated write.
A valid response still uses the established fresh-read and
reconciliation path. A later current head can differ from the
acknowledged result. The response omits the actual parent and text.

Seven new malformed cases failed on the test-only ChromeHeadless
baseline while 210 tests passed. The corrected focused run passed
all 217, including expected-empty success, named-parent merged
success, later typing, and old-intent and journal fences. One
compile-only generated fixture typing attempt is retained separately.

The exact baseline and final logs are `before-actual.log` and
`after-final.log` under
`.artifacts/experiments/manual-l1-save-ack-2026-11-11/`.
The checkpoint 7 source gate passed 981 ChromeHeadless tests and its
production build (498.73 kB). Checkpoint 6 predates this change.
This check supplies no authoritative outcome or permission to replay.
