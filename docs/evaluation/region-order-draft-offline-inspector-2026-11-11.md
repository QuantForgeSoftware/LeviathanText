# Inspect a region-order draft copy offline

From the checkout, use the editor's existing **Download region order draft** action, then run:

```bash
python3 scripts/inspect-region-order-draft.py /path/to/leviathan-region-order-draft.json
```

The inspector reports the exact file SHA-256 and counts of capture, full surface, off-capture and changed slots. It prints no region IDs, origin, account, frame values or credentials. It opens only a bounded ordinary file read-only; duplicate fields, bad scope and checksums, invalid order membership and symlinks refuse without changing the input.

An operator can optionally pass `--baseline /path/to/observed.json` for a separate, authorized local observation. That JSON contains exactly `scope`, `frame` (using the same shape as the download), and `surfaceOrder` (the observed full surface order). The comparison requires the exact original identity and baseline. It withholds even counts and hashes on a mismatch. The inspector cannot establish who produced the supplied baseline, whether it remains current, or whether an operation was sent. It never opens a project store or applies a draft.

Five focused controls and all 302 Python tests passed. A separate sandboxed suite attempt retained four existing generated loopback permission failures; the full rerun with loopback enabled passed. Source pins and logs are under `.artifacts/experiments/region-order-draft-offline-inspector-2026-11-11/`.

The inspector also accepted the exact file from the preserved first C8 download attempt in file-only mode (two changed capture slots, three full slots, one off-frame slot; SHA-256 `526e9b7c57680726ac72c6089aa0128e5e2467c66ee4cebf68a3d271b7e647fa`). That file check does not qualify the first run. The distinct corrected browser run independently verified the true native download and matching baseline.

A later read-only identity review found that the first inspector accepted
several origin spellings that Chrome rejects or serializes differently,
and refused the valid serialized port `0`. The checkout inspector now
checks serialized origin syntax, typed collection/surface/capture/region
IDs, the derivative digest and the product's source frame limits. It
retains valid bracketed IPv6, punycode, trailing-dot and nondefault port
examples. This is a shape check, not URL resolution, origin authentication
or a replacement for a fresh authorized baseline.

Seven focused and **304 full Python tests** passed. The inspector accepted
the exact successful native C8 download in file-only and baseline
comparison modes. The comparison was built independently from the actual
browser descriptor, generated account and closed native order, and
matched digest `1fd5c96d004759a5219ebcf1af62a99fed3f10757dffd4c3093784dab0b6846e`.
The historical C8 run remains bound to the earlier pinned inspector;
neither retained download was changed. New receipts are in
`.artifacts/experiments/region-order-draft-inspector-identity-2026-11-11/`.
