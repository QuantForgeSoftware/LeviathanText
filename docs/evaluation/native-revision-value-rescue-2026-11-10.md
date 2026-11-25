# Native rescue for missing revision text and authors

Integrity audit now reports revisions with null text, author, or author ID. A missing text value has an unknown scalar length. The audit skips only comparisons that depend on that text and still checks known lineage, scope, layer, and independently empty expansion ranges. An actual empty string retains its zero-length checks.

The six generated malformed L1 and L2 cases failed on the baseline. Null text produced false confidence, annotation, or expansion range findings. Null L1 text and null L1 author also threw during bundle export. The known empty-text and independent expansion control passed.

The candidate produced complete rescue ZIPs with exact canonical NativeJson, explicit nulls, and known revision counts. All 111 focused tests passed, including preserved lineage findings and the existing audit and rescue controls. Annotation authorship and non-null string values retain their existing semantics.

Evidence is retained under `.artifacts/native-revision-value-rescue-2026-11-10/`.
