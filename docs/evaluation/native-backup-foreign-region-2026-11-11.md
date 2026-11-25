# Native restore rejects uniquely foreign region links — November 11, 2026

Before publishing a verified backup, restore now refuses a line whose
region ID resolves to exactly one region on a different surface.
The check considers surfaces in all objects of the same project. It
does not choose among duplicate region IDs, change a missing or
unplaced reference, or impose frame equality between a line and its
own surface's region. Stored source data is left as read.

The generated baseline changed the destination database for both
same-object and cross-object foreign-region references. The repaired
refusals preserved source and destination SQLite, backup manifest, and
both cache files. Five controls retained acceptance: an unresolved
link, no region, a duplicated foreign region, a local-and-foreign
duplicate, and a local region with a line in another local frame.
All 86 focused tests and 3,288 audited backend tests passed; 18 were
intentionally excluded and the build recorded no warnings or errors.

Local receipts: `.artifacts/native-backup-foreign-region-2026-11-11/`
and `.artifacts/engineering-2026-11-11-native-foreign-region-final/`.
