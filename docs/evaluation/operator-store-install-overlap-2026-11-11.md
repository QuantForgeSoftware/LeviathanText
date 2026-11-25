# Keep the operator store outside install moves

Install, update and rollback now refuse when the configured
`LEVIATHAN_STORE` path would move with the active application directory
or, during rollback, the selected backup. The default store path is
checked when the variable is unset. A stable ancestor symlink cannot
hide overlap. Read-only rollback listing still works.

In four actual generated baselines, the command exited zero and the
configured SQLite path disappeared: direct and aliased update, rollback
with the store under the active install, and rollback with it under the
selected backup. The moved file remained byte-exact at the new location.
The repaired commands all exit 2 before changing either tree and leave
the store byte-exact at its original configured path. A separate store
remains compatible with ordinary pinned update and rollback.

The check runs before staging or backup smoke and again before the
directory moves. Use an explicit, separate store path. It checks the
configured path at invocation and stable filesystem aliases; it does
not protect against a concurrent path replacement or inspect all files
that could be used as stores. Before/after receipts are in
`.artifacts/operator-store-install-overlap-2026-11-11/`.
