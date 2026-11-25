# Keep a submitted bulk CSV import unknown after transport loss

An import that has already been sent can commit before its response is lost. The collection page now uses the same unavailable outcome for a network failure, gateway failure, unreadable success body, or a response stream that ends without a body. It keeps the exact selected file and tells the operator to check saved revisions before any new submission. It does not refresh or send another import. Current documented preflight refusals retain their existing feedback; stale project, credential and layer results remain concealed.

The unchanged editor failed all four generated transport and completion cases while 34 adjacent controls passed. The full corrected browser suite passed 1,025 tests. The production build passed at 501.00 kB with the existing 500 kB warning budget. Exact source pins and logs are in `.artifacts/experiments/bulk-csv-unconfirmed-transport-2026-11-11/`.

This result establishes presentation and transport handling, not authoritative commit resolution. A separate real browser proof can distinguish one actual commit from a response that never reached the page.
