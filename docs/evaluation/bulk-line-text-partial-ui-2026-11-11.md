# Partial line-text CSV import in the project UI

The project page now distinguishes the bulk line-text endpoint's
partial HTTP 200 from an ordinary completed import. It shows applied
and skipped counts, the denied logical CSV record and the count of
later nonblank records the server did not attempt. Logical record 1
is the header, and a quoted newline stays within its record. The
denied record is separate from the later unattempted count.

The chosen file stays selected. The partial handler preserves the
submitted source and tells the user to inspect saved revisions before
submitting any records again. It issues no follow-up request. Invalid
partial counts produce an unavailable-outcome message. Published
partial feedback remains scoped to the original request and is
concealed after selection, layer or authorization changes. The
ordinary success path and the existing workspace access pause on
HTTP 403 retain their behavior.

The test-only ChromeHeadless baseline failed three cases and passed
44. The corrected focused run passed all 47, including stale
selection/layer/credential controls, exact one-request and file
preservation, and ordinary success. The receipts are
`before-actual.log` and `after-actual.log` under
`.artifacts/experiments/bulk-line-text-partial-ui-2026-11-11/`.
These generated client checks provide no authority to resume an
import or replay a submitted record.

The full ChromeHeadless gate passed 928 tests. The checkpoint 5
production build passed with a 497.23 kB initial bundle.
