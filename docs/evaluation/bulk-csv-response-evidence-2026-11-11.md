# Bulk line CSV import checks acknowledgement evidence

The collection editor checks a returned import result before publishing success or refreshing the workspace. A valid result has nonnegative safe counts and exactly the API's capped sample of up to 50 row summaries. Sample statuses cannot exceed either total. A partial result also requires the exact write access stop reason, one or more prior applied rows, a possible logical stop position, and a nonnegative unattempted count. Blank logical records can still account for a gap before the stop.

A missing or contradictory response leaves the selected file in place. The collection shows that the outcome is unavailable and directs the operator to review saved revisions before any new submission. It does not refresh or submit again; a later emission from the same request cannot settle the result. The valid complete and partial feedback paths retain their existing behavior.

Five generated baseline tests failed and 27 passed. The corrected combined gate passed 1,020 ChromeHeadless tests, including the fifty-row cap, an empty response, and existing stale project, credential and layer controls. Logs and source pins are in `.artifacts/experiments/bulk-csv-response-evidence-2026-11-11/`. The earlier [checkpoint 5 actual partial upload](checkpoint5-browser-partial-line-text-import-2026-11-11.md) remains separate from these generated response controls.

This response check cannot prove what was committed when the acknowledgement is malformed. It does not provide an authoritative receipt or a durable import recovery lock.
