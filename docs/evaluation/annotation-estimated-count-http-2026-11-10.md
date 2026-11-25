# Estimated gap count preserved through annotation HTTP requests

The annotation endpoint now accepts and maps the frontend's `estimatedScalarCount`. The request record appends optional `int? EstimatedScalarCount=null` at its end; the POST mapper assigns that value to the existing domain field. No domain validation, count minimum, normalization or frontend policy changed.

The actual pre-fix HTTP control confirms the defect: a valid Lost/Estimated request carrying count2 returns422 because the DTO drops its value. Four controls yield one failure/three passes before repair. After the two additive API changes, **4/4 actual HTTP controls pass**. Both builds have zero warnings/errors.

The generated SQLite/TestServer fixture uses an NFD Greek L1 line `α\u0313β`, a separate L2 revision and a zero-width Lost range2..2. Count2 now returns200, persists exactly and is exposed by the annotation GET. Missing/explicit-null counts remain422 without native/version change; unknown extent remains200 without requiring a count. All L1/L2 text, IDs, current pointer and every non-annotation native field remain unchanged. The successful operation adds exactly one annotation and one project-version increment. Request bytes match between baseline and candidate.

Evidence under `.artifacts/annotation-estimated-count-http-2026-11-10/` includes the complete Program baseline, minimal source diff, both actual builds/TRX files, all four request/response/native snapshots per cohort and `closure.json`. Independent parsing verifies actual counters and complete native comparisons. Domain source also matches the prior independent reader capture. HTTP request/audit lifecycle is not claimed as whole DB byte equality.

All invocations use an explicit inspected API test-class selection, six audited fitting exclusions and fitting/corpus/locked/live flags0. Model directories are disposable/empty and provider request budgets are zero. No real network/provider/model/training action occurred. The immutable2557 backend copy completed before any rebuild; the resource quiet window was released before this work resumed.

Root's joint audited gate subsequently passes **2,583 cases**,18 intentional NotExecuted and zero warnings/errors, discovering all four new HTTP cases and22 image identity cases. Root independent review now passes: the exact two source hunks, three source pins, paired request bytes and complete native deltas/refusals match the retained evidence. It does not change scholarly label acceptance or broader annotation/receipt concurrency gates.
