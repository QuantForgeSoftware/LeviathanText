# Explicit layer selection in revision history

The revision history API now returns its typed query error when an
explicit layer is unknown, undefined, or combines multiple layer
names. The layer is still L1 when the parameter is omitted. A
defined name with different casing and a defined numeric selector
retain their prior behavior.

The generated TestServer baseline returned HTTP 500 for an unknown
name and HTTP 200 with empty history for an undefined number. Three
ordinary selectors passed on the baseline. The repaired focused
run passed all eight tests, including a multiple-name refusal and
the existing line-text import controls. The refusal is HTTP 422
with `stageContractViolation` scoped to `layer`.

Exact focused receipts are in
`.artifacts/experiments/revision-history-layer-2026-11-11/`.
The separate [CLI verification](cli-import-line-text-layer-2026-11-11.md)
checks invalid write options before opening the generated store.

The integrated gate passed 3,462 backend tests with 18 intentionally
not executed and zero build warnings or errors:
`.artifacts/engineering-2026-11-11-forensic-layer-contracts/`.
