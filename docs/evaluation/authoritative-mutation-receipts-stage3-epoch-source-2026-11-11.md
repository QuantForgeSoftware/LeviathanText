# Source model: receipt fencing across a coordinated restore

[Stage 2](authoritative-mutation-receipts-stage2-2026-11-10.md) prevents a
repeated publication when the independent reservation ledger survives a
primary restore. Its simultaneous-rollback counterexample remains intact.
This generated model asks what an additional, separately retained restore
authority could protect when both SQLite stores need replacing.

The authority advances an epoch and enters a hold before either store is
admitted. It releases the hold only when both stores are bound to its exact
workspace, epoch and staged pair. Signed intent evidence binds the epoch,
workspace, owner, operation identity and payload hash. An earlier intent
cannot be relabelled with the new epoch. The application could still allow an
explicitly new operation after the restore; there is no automatic
translation of old intent. While authority or binding is unavailable,
publication stays unknown or refused. Reservation alone remains unknown.

Independent review found that the first seven controls assumed writer
drain by assigning a counter; publication itself did not retain a writer
token. The separate successor has eight passing pure controls. A live
token prevents cutover; an ended token cannot commit after cutover, even
against an old store reference. The current token also refuses a different
store instance or payload. One negative control deliberately restores all
three histories and still records two different acknowledged revisions.
Earlier models and that limitation remain unchanged.

This is a sequential protocol model. A deployment would need an
independently retained monotonic authority, a durably coordinated hold,
an atomic writer admission and commit fence across every process and
stale handle, an exact staged-pair proof, and an operator policy for losing
the authority. Storing a marker beside the two databases does not satisfy
that separation. No real store, primary transaction, multi-host cutover,
client, API or production restore was exercised. Existing unknown writes
remain blocked. Source:
`.artifacts/experiments/receipt-restore-epoch-source-2026-11-11-v2/`.

## Generated SQLite derivative

A separate derivative exercised four controls on actual generated SQLite
files. Its writer holds an immediate transaction on the authority file
across the independently committed ledger reservation and the primary
revision/receipt commit. A second connection attempting restore during
that interval refuses while the primary bytes are unchanged; restore
can acquire the authority after the writer exits. This verifies lock
exclusion on the same local file.

The generated two-store restore holds publication with one staged binding,
releases only after both match, and rejects the old intent without changing
any restored file. A fresh intent writes only to the staged pair; the
historical pair stays exact. A lost reservation stays unknown, a missing
authority is not recreated, and a copy of all three older files still
permits two historical acknowledgements in the deliberate negative control.

Every writer and restore tool must use the same stable authority file.
Replacing its pathname or using a clone can create another SQLite lock
domain. A fifth generated control in the separate v2 derivative
demonstrated this failure: a replacement inode admitted a restore while
the old writer still held its original lock, and the old writer then
committed. No version of this prototype fences that deployment failure. It also
does not exercise actual application authorization, OS process death,
power loss, remote filesystems or production clients. See
`.artifacts/experiments/receipt-restore-epoch-sqlite-2026-11-11/`
and its preserved `-v2` successor.

## Actual local stable-file process death

The [first process-death observer](authoritative-mutation-receipts-stage3-process-death-2026-11-11.md)
remains unqualified. Its required process census was not verified.
The [separately admitted successor](authoritative-mutation-receipts-stage3-process-death-v2-2026-11-11.md)
verified census access before launch, completed the five generated
child roles, and independently matched seven SQLite snapshots. The
reservation survived one owned writer death, with no primary
publication. A coordinated restore then made the old intent stale.
This applies to one stable local authority inode; the earlier
replacement and all-three rollback counterexamples still stand.
