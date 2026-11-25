# Caret annotation shortcuts keep malformed acknowledgements unknown

Mark unclear, insert lost gap and insert word boundary now validate
the returned annotation ID and anchor before releasing the pending
write. An exact submitted L1 anchor must match the response. If the
shortcut already submitted a null anchor, the response must name a
valid server-selected revision ID. This preserves the existing
server-bound path without recording that returned ID as a submitted
anchor or adopting it into the draft journal.

Malformed responses preserve the exact shortcut request and L1
ancestor in the owner journal and keep the editor locked as unknown.
The handler sends no follow-up read or repeat request. Valid
acknowledgements keep their established refresh behavior.

Six generated malformed cases failed on the test-only ChromeHeadless
baseline while 185 passed. The corrected focused run passed all 191
tests, including the two existing null-anchor modes, scalar-caret
targeting, read-only role checks and the earlier annotation guards.
Receipts are `before-actual.log` and `after-actual.log` under
`.artifacts/experiments/manual-shortcut-annotation-ack-2026-11-11/`.
The sealed checkpoint 5 package predates this source change. This
check provides no authoritative outcome or replay permission.

The full ChromeHeadless suite passed 946 tests and the production
build passed with a 497.48 kB initial bundle. Full receipts:
`.artifacts/engineering-web-2026-11-11-shortcut-annotation-ack/`.
