# Integrity audit of local derivative frames — November 11, 2026

The project integrity audit now recognizes a line or region's exact
frame reference when a derivative on that surface claims it once. The
audit does not convert that reference to a capture ID or rewrite native
evidence. A legacy local capture ID still resolves. A frame that is
missing or belongs to another surface still produces the dangling-frame
finding.

The old audit returned both region and line findings for a generated
local derivative. That case failed on the old source; the three controls
passed. The repaired audit passed all 83 focused integrity and bundle
tests. The full engineering gate recorded 3,206 passed and 18
intentionally excluded across 15 result files, with no build warnings
or errors.

Local evidence: `.artifacts/integrity-local-derivative-frame-2026-11-11/`
and `.artifacts/engineering-2026-11-11-local-derivative-integrity-final/`.
