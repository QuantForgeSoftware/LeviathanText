# Native backup local revision cycles

Generated checksum-valid snapshots with a self-parent or two mutually parented revisions replaced the destination database under forced restore. Both snapshots used valid current L1 pointers and every parent edge stayed within the same line and layer, so the earlier scope and layer checks admitted them.

Backup and restore now refuse a cycle made entirely of uniquely identified revisions on the containing surface. The iterative walk checks each reachable local revision once and stops at missing or ambiguous references. Ordinary first revisions, branches and unresolved or ambiguous historical references keep their previous admission behavior. Native JSON loading and the independent integrity audit keep their existing policies.

The generated CLI baseline had two destructive replacements and thirteen passing controls. The repaired refusals preserve the exact source database, manifest and cache, and the exact destination database and cache. A valid branch and a possible cycle that would require choosing an ambiguous duplicate both restored exact snapshot bytes. Evidence is retained under `.artifacts/restore-local-revision-cycles-2026-11-11/`.
