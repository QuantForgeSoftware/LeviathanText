# Native forensic messages for known foreign history

November 11, 2026

The native integrity audit previously described two locally unresolved references as missing even when a unique incompatible target was stored on another surface. The existing `dangling-parent` message now identifies a uniquely foreign parent with conflicting scope or layer. The existing `dangling-retraction` message now identifies an annotation stored only on another surface. Codes, issue scopes, counts, and traversal order are preserved. [Integrity audit](../../src/LeviathanText.Application/ProjectIntegrity.cs)

The audit checks local claims first. It creates separate project-wide indices only when it encounters a local miss. Each index requires complete object, surface, and relevant revision or annotation inventories. Null entries or lists therefore preserve the prior wording for the affected edge. A null annotation inventory does not prevent a definite revision finding, and the inverse also holds. Unresolved and multiply claimed targets, a same-scope same-layer foreign parent, and local claims retain prior behavior. Matching surface ID strings do not conflate two stored surface occurrences. This diagnostic change leaves restore admission and local ancestry traversal untouched.

The unchanged audit failed five of ten generated fixtures on wording. The candidate passed all ten and 73 neighboring integrity, container, and forensic rescue controls. The generated fixtures check existing issue code and scope order, duplicate and null conditions, and exact canonical NativeJson round-trip bytes after the audit. [Generated tests](../../tests/LeviathanText.Application.Tests/ProjectIntegrityForeignHistoryTests.cs) [Receipts and source hashes](../../.artifacts/forensic-foreign-history-2026-11-11/)

The combined engineering gate passed 3,462 tests, with 18
intentionally not executed and zero warnings or errors.
