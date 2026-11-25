# Malformed annotation retraction acknowledgements stay unknown

The editor now binds a successful retraction response to the exact
submitted annotation ID and the server's newly generated retraction
ID format. An invalid response preserves the original target,
reviewer and L1 ancestor in the owner journal as unknown. It keeps
navigation and writes locked without reloading annotations or
resubmitting. A valid response still refreshes the active annotation
list, with stale list responses fenced as before.

Five generated cases covered a null response, missing or malformed
retraction ID, missing annotation ID and a different target. All five
failed on the test-only ChromeHeadless baseline, while 118 passed.
After the fix, all 123 focused tests passed, including the existing
valid response and stale-list controls.

Receipts are `before-actual.log` and `after-actual.log` under
`.artifacts/experiments/manual-retraction-ack-2026-11-11/`.
This source check provides no authoritative outcome or replay
permission. The sealed checkpoint 5 package predates the change.

The full ChromeHeadless suite passed 938 tests and the production
build passed with a 497.59 kB initial bundle. Full receipts:
`.artifacts/engineering-web-2026-11-11-retraction-ack/`.
