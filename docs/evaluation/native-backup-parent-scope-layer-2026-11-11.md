# Native backup revision parent scope and layer

A checksum-valid backup could replace a healthy database even if a revision named a parent on another line or another text layer. The revision contract defines a parent within one scope and layer. The transcription merge path stops at an edge that crosses either boundary, and the independent integrity audit reports it as a parent scope mismatch.

Backup and restore now refuse a parent that resolves uniquely on its containing surface and has a different scope or layer. The check reuses the surface revision lookup for current diplomatic pointers. Same-scope, same-layer edges and first revisions remain compatible. Unresolved and ambiguous parent references remain available to the independent audit. Import scoping can preserve a parent ID outside its mapped inventory. Cycles and other graph edges remain separate.

The generated forced-restore baseline had two destructive replacements and nine passing controls, including the existing current-pointer cohort. The repaired command retains the source database, manifest, source image, destination database and destination cache bytes on refusal, and publishes exact snapshot and cache bytes on compatible cases. Source, test and command receipts are retained under `.artifacts/restore-parent-scope-layer-2026-11-11/`.
