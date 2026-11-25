# Ordinary annotation Add keeps malformed acknowledgements unknown

The ordinary annotation form now verifies the annotation ID and
exact submitted L1 anchor before acknowledging a successful
response. It shares that check with the abbreviation link. A
malformed response keeps the original form, ancestor and submitted
body in the owner journal as unknown. The editor does not reload
annotations, clear the form or release the lock. Valid responses
continue to clear unchanged submitted fields while preserving newer
edits.

Five generated cases covered null, missing ID, invalid ID, missing
anchor and a different anchor. The test-only ChromeHeadless baseline
failed all five and passed 184. After the fix, all 189 focused tests
passed, including valid ordinary and expansion form responses. The
exact logs are `before-actual.log` and `after-actual.log` under
`.artifacts/experiments/manual-ordinary-annotation-ack-2026-11-11/`.

This source-client change leaves the separate keyboard shortcut and
retraction paths outside its scope. The sealed checkpoint 5 package
predates this change. The check supplies no authoritative outcome
or permission to replay.

The full ChromeHeadless suite passed 933 tests and the offline
production build passed with a 497.46 kB initial bundle:
`.artifacts/engineering-web-2026-11-11-ordinary-annotation-ack/`.
