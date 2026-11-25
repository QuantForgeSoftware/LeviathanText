# Base search validates folded queries and maps Unicode scalars

Base search now rejects a query that contains only whitespace after
removing combining marks. Validation runs before visiting any saved
revision, so it returns the same typed error for empty and populated
projects. The accepted query is folded once. Literal search still
matches an exact stored combining mark at its scalar offset.

The first generated baseline failed five cases: three raised an
untyped out-of-range error and two did not refuse the query. The
focused repair passed all ten tests. A separate baseline then showed
that final sigma and a supplementary case pair did not match the
existing base rule. The replacement shares canonical decomposition,
combining-mark removal and simple invariant case mapping between the
query and the stored text. It maps folded UTF-16 indexes back to the
original scalar range, including when a source scalar occupies two
UTF-16 units. Literal behavior and native bytes stayed exact.

The second baseline failed two of thirteen tests. The final focused
run passed all thirteen. The integrated gate passed 3,435 tests,
with 18 intentionally not executed and zero build warnings or errors.
These checkout changes were made after checkpoint 5 was frozen.
Local receipts are in
`.artifacts/experiments/base-search-folded-empty-2026-11-11/`,
`.artifacts/experiments/base-search-scalar-case-2026-11-11/`,
and `.artifacts/engineering-2026-11-11-search-folded-scalar/`.
