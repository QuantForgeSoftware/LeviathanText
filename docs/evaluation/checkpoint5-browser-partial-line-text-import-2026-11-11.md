# Partial line-text import in the packaged checkpoint 5 browser

The sealed macOS arm64 checkpoint 5 API and production UI passed one
generated shared-mode CSV upload in a fresh private Chrome profile.
The fixture trigger removed only the generated Annotator's project
membership in the transaction that saved the first revision.

The browser sent exactly one scoped CSV POST. The actual HTTP 200
reported one applied record, one skipped record, write access denied
at logical record 4 and two later records unattempted. The quoted
newline stayed in the committed reading. The mounted page displayed
those counts and kept the same selected File object and exact bytes.
The browser sent no import reprobe, replay or outside request. Four
actual served browser assets matched the package manifest.

Detached replay opened the closed generated SQLite store read-only.
Integrity passed, there were no sidecars, and project version
advanced exactly once from 2 to 3. The returned revision
`rev-56b4d3f49745` was the sole native append, with the original L1
parent, the submitted multiline reading and native author
`csv-import`. The exact project comparison preserved the second
line, earlier revisions, capture and source attachment. The
generated membership was absent and the retained fixture trigger
matched its scoped SQL.

Tool session 23657 exited zero, chunk `662a0f`. The owner and its
five workload children exited zero and were reaped. An independent
filtered census found none of the seven recorded PIDs or two
groups. The detached receipt binds 28 public files. The initial
auxiliary check of the already hash-verified smoke receipt expected
an integer session, while the receipt stores that session as a
string. A corrected read-only check matched session 79221, chunk
`b0e21d`, exit zero and the same package manifest/archive. The
browser workload ran once.

- Package archive SHA-256 `fd0af5cbca60a1f0d1d6eb58536a8379b030a67b8150bff13d3d1952b9d42daf`.
- Package manifest SHA-256 `f67e698921a2b4cb5c211fb21b3faeeb62dea15b2058d981b411e69f32c2ec64`.
- Terminal SHA-256 `4bff01606f04242d056cf00e3b668f4d3a96e151b87f2ade9b0aad856149c6b9`.
- Detached receipt SHA-256 `9cf29385a2651b2812d81a3fc6f8971262a91efc3c7537829cd79abaf90801a2`.

The source and receipts are under
`.artifacts/experiments/checkpoint5-packaged-partial-csv-browser-source-2026-11-11/`.
The trigger is disposable test schema. This one generated package
path provides no restore-policy, zero-commit browser, production
revocation-timing, or replay qualification.
