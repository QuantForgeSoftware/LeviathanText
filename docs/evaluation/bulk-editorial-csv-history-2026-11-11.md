# Bulk editorial CSV rows follow editorial revision history

The line-text importer passed the current diplomatic revision as the
parent of every row, including editorial rows. A generated TestServer
request on an existing diplomatic line reported zero applied and two
skipped. The ordinary L1 control passed.

The importer now supplies the diplomatic pointer only for L1 writes.
For other layers, the revision service selects the same-layer parent
in the current project snapshot. The same generated request appended
both editorial rows: the first had no editorial parent, and the
second named the first. Reconstructing the entire native project
matched the stored bytes after adding just those two revisions and
advancing the version twice. The declared L1 text remained unchanged.

Both focused API tests and the integrated 3,413-test backend gate
passed; 18 were intentionally not executed, with zero build warnings
or errors. The initial TestServer fixture used the wrong service
scope and failed before reaching the route; its separate receipt is
retained with the actual baseline and fixed runs under
`.artifacts/experiments/bulk-editorial-csv-chain-2026-11-11/`.
The full gate is `.artifacts/engineering-2026-11-11-editorial-csv/`.
