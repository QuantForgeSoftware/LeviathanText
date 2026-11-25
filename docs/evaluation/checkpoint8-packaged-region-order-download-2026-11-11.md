# Checkpoint 8 native region-order comparison download

The sealed macOS arm64 package produced one real Chrome download from
the mounted **Download region order draft** button. The generated
primary capture showed two editable regions A and B. The user action
moved A after B locally. The exact 866-byte file retained draft order
B, A and full expected surface order A, off-frame region, B. The
downloaded scope and frame matched the generated account, actual
loopback origin and observed capture descriptor.

Chrome reported one start and completion for the mounted main frame.
The draft remained visible and editable after download. No region
write or project, capture, line or history refresh followed. The
pre-existing clean L1 journal key and value had identical SHA-256
digests before the move, before download and after download. The
closed generated project row remained byte-exact at version 2, with
unchanged membership and source artifacts. The repository inspector
reported `file-only` and `comparison-baseline-matches` for the
respective checks, with two moved capture slots and one off-frame slot.
Both results reported no known submission or replay authorization.

The first frozen run remains failed. Chrome downloaded its file,
and an independent replay confirmed the file, exact native row and
group absence. That run's verifier expected zero workspace draft keys.
The mounted L1 editor already had one before the order move. The first
browser receipt recorded only the count, so it could not prove exact
key and value preservation. The separately frozen second run verified
the exact scoped digests. The first owner exited 1 in session `45335`,
chunk `49ec85`; the second exited 0 in session `27886`, chunk
`b8bf63`. Detached replay of the second run verified 28 public files,
five child receipts and zero census rows for seven retained PIDs and
owned groups 84059 and 84072.

| Evidence | SHA-256 |
| --- | --- |
| C8 package manifest | `a33549c5bc8a62d96da7cc8dc503a2849646e5fd1a932f943e0ab2f137b76ead` |
| Second source freeze | `9a277ab36bdb816e8996073e9af3134bd9aae9cd4462ba8869f884a226d5ebaa` |
| Second probe registration | `f87a5f7f481b62de8524c7a340393d5e11f9724e822aba7cef5893b2a550c880` |
| Native Chrome download | `1fd5c96d004759a5219ebcf1af62a99fed3f10757dffd4c3093784dab0b6846e` |
| Terminal receipt | `7074bf96f28b9a344c76fe8904a429cc46ee52bdd28d1fe1e3cce7d5f657e7db` |
| Detached replay | `ec0ffe72e5b2cb4baaeb648ff88c51683a7f692f19923d2ba1adfd74e7549f05` |
| First-run independent retained failure | `127510012edab4d14bcb00bd84cc7f80b903f20e935aaf35c66ee37eb1491487` |

Retained under
`.artifacts/experiments/checkpoint8-packaged-region-order-download-source-2026-11-11-v2/`
and the first sibling without the `-v2` suffix. This generated
comparison-copy proof covers one active owner and one capture-local
reorder. Owner and busy refusals remain covered by the focused
frontend controls.
