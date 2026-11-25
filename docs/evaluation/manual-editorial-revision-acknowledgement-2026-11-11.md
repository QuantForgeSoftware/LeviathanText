# Manual editorial revision acknowledgements bind the response

The mounted editor now checks the first L2 write response before
acknowledging an editorial alternative or sending an abbreviation
link. The revision ID must match the contract grammar. The surface
must match the captured workflow, the layer must be L2Editorial, and
the response must report no merge. The two manual workflows use a
strict known parent or an expected-empty first append, so a merged
response does not fit either request.

An invalid response keeps the original workflow and ancestor locked as
unknown, without accepting the supplied revision ID, fetching metadata
to infer success, clearing the form or dispatching a second request.
The API response does not contain the committed parent or line. This
guard validates the existing acknowledgement fields and does not
establish an authoritative outcome or permit replay.

Eight generated cases exercised wrong layer, wrong surface, unexpected
merge and invalid revision identity across both workflows. The
test-only baseline failed all eight and passed 169 other tests. The
corrected focused run passed all 177, including existing valid
responses and abbreviation-link handling. The two preliminary
TypeScript-only fixture failures are retained separately.

The full ChromeHeadless suite passed all 922 tests, and the offline
production build passed with a 496.21 kB initial bundle. The full
receipts are in `.artifacts/engineering-web-2026-11-11-manual-editorial-ack/`.

Receipts are `before-exact.log` and `after-actual.log` under
`.artifacts/experiments/manual-editorial-revision-ack-2026-11-11/`.
The sealed checkpoint 4 package predates this source change.
