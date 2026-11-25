# Download a retained unknown operation

An isolated checkpoint 3 Chrome run made one L1 revision request and
one annotation request. The annotation committed, its response was
withheld from the browser, and the editor retained the unknown outcome.
Clicking the actual local recovery history control downloaded one
9,648-byte packet containing eight stored records. The editor stayed
locked; the browser made no repeat annotation request.

The offline inspector matched the exact download SHA-256
`ff8cfc1a554d7909ed065650ede9c1c9d7cf0d2bc81bd9d47522e02633f1d974`.
Independent replay matched the packet's exact generated workspace,
account, project, surface, line and layer to the closed store. One
stored manual-unknown marker retained the exact annotation request
and saved revision anchor. The packet also contained an earlier
prepared-or-unknown occurrence for that operation. The counts describe
stored generations; they are not counts of distinct server writes.

All 11 browser checks and five workload child exits passed. None of
the seven recorded process identities, the group or the generated
profile remained. Terminal SHA-256:
`344b9f190a3952c5a3e1a493db805fd2bf86f6b18bbc9cd3f26cce1cb1913539`.
Private generated receipts are in
`.artifacts/experiments/checkpoint3-mounted-recovery-download-browser-source-2026-11-11/`.

The packet records an unresolved operation as seen by the editor.
Independent server-side evidence establishes the commit only in this
generated test. The packet does not establish mounted-only fields,
resolve the outcome, or authorize replay.
