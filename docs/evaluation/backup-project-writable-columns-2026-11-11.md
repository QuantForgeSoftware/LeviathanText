# Backup admission checks writable project payload fields

Readable columns alone do not establish that a restored store can save a
project. Three generated legacy databases exposed one generated field each
for name, contract version, or native JSON. The payload and required reads
were valid, so the prior verifier accepted all three. SQLite does not permit
ordinary updates to those generated fields.

Backup verification now prepares a stock-shaped UPDATE for the three
payload fields under EXPLAIN on the read-only connection. It does not run
that update or alter any bytes. All three schemas refuse and retain their
exact file bytes. Normal historical shapes, version handling and conflict
checks remain compatible.

The audited gate passed **3,001 tests**, 18 intentionally not executed and
zero build warnings/errors. The three old failures and 40 other focused
passes are retained at
`.artifacts/experiments/backup-project-writable-columns-2026-11-11/`;
the full receipt is
`.artifacts/engineering-2026-11-11-backup-writable-columns-final/`.
