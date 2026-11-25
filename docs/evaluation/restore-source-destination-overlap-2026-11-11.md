# Preserve a backup when restoring it

`restore` now checks both its database destination and its derived-image
directory against the selected backup before preparing or staging a restore.
An ordinary stable ancestor symlink cannot hide a destination inside the
backup. The check follows a bounded number of links and refuses paths it
cannot resolve. This protects the selected backup; it does not establish
isolation against a concurrent path swap or another mount alias.

Actual CLI runs used generated local backups. The old CLI overwrote the
manifest when selected as a database destination, overwrote it through an
ancestor alias, and added derived files to a source backup named `images`
when the database destination was outside it. All three repaired commands
refused before staging and preserved exact manifest, SQLite and cache hashes.
A separate sibling restore succeeded, with byte-exact database output and
unchanged backup inventory.

The focused gate passed 129 tests. The integrated Release engineering gate
passed 3,161 tests, with 18 not executed and zero warnings or errors. Raw
before/after receipts are in `.artifacts/restore-source-overlap-2026-11-11/`.
