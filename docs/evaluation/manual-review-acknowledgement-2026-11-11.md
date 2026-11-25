# Mounted review acknowledgements bind the reviewed revision

Accept, Dispute and Correct now check the returned review ID,
outcome and named reviewed L1 before acknowledging. The correction
field must be null for ordinary decisions. For Correct it must name
a valid revision distinct from the reviewed one.

A malformed response preserves the exact decision and ancestor in
the existing manual unknown workflow. Correct preserves the
submitted text, parent and unacknowledged flag in its existing
diplomatic-write journal. Both paths keep the editor locked without
a follow-up read or repeat. Valid responses retain normal refresh.
The response itself carries no correction text, so this check does
not verify the saved text or establish an authoritative outcome.

All seven new malformed cases failed on the test-only ChromeHeadless
baseline while 137 passed. The corrected focused run passed all 144,
including valid Accept and Correct, later edits, stale lists and
transport-loss retention. The exact `before-actual.log` and
`after-actual.log` are under
`.artifacts/experiments/manual-review-ack-2026-11-11/`.

The frozen checkpoint 6 package inputs predate this source change.
This check supplies no permission to replay.

The full ChromeHeadless suite passed 953 tests and the production
build passed with a 497.88 kB initial bundle:
`.artifacts/engineering-web-2026-11-11-review-ack/`.
