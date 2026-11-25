# Malformed abbreviation-link acknowledgement stays locked

An abbreviation expansion makes two writes. After the first write
acknowledges the L2 revision, the second creates the annotation linking
that revision to the submitted L1 anchor. The mounted editor previously
treated any successful HTTP emission from the second write as an
acknowledgement. It cleared the submitted fields, and a fresh read
showing the already-acknowledged L2 could then release the operation.

The editor now requires an annotation ID matching the contract grammar
and an anchor exactly equal to the submitted L1 anchor before handling
a link acknowledgement. A malformed body keeps the workflow partial
with the known L2 revision, exact submitted link and original ancestor.
The attempted link stays unconfirmed. The form stays mounted and the
client blocks both writes without another metadata read. A normal
acknowledgement keeps its existing behavior.

Five generated cases covered a null response, missing ID, invalid ID,
missing anchor and a different anchor. The test-only ChromeHeadless
baseline failed all five while 102 other tests passed. The corrected
focused run passed all 107 tests, including existing positive
acknowledgements and unchanged/newer form behavior. Two compile-only
fixture attempts preceded those exact results and are retained.

The full ChromeHeadless run passed 914 tests. The offline production
build succeeded (495.89 kB initial bundle) after the initial sandboxed
build worker aborted. Both build logs and the full test log are in
`.artifacts/engineering-web-2026-11-11-manual-expansion-ack/`.

The before and final logs are `before-actual.log` and
`after-final.log` under
`.artifacts/experiments/manual-expansion-link-ack-2026-11-11/`.
This check concerns the source client and its generated test fixtures.
It neither resolves the server outcome nor permits replay. The sealed
checkpoint 4 package predates this change.
