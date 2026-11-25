# Returned review decisions name the displayed L1 revision

New review packets carry the exact displayed L1 revision in each
generated row and in the downloaded `revision_id` column. Preview
and apply use the same exact target check as an ordinary review.
A stale, missing or malformed explicit ID leaves that row
unapplied. A repeated revision column refuses the file. Rows with
no usable current L1 can still show their crop and separate L2
reference. Their decisions cannot be applied. Legacy files without
the column retain their documented current-reading behavior.

Generated SQLite baseline cases showed four invalid explicit
targets were ignored and each correction committed. The valid
control passed. After the change, all 46 focused review tests
passed, including unchanged native state for refused rows, an
exact correction parent for the valid row, the legacy CSV path,
and exact revision fields in the generated template.

The separate [download byte check](review-packet-csv-newlines-2026-11-11.md)
explains the fixes for record breaks and quoted multiline fields.
Focused receipts and source hashes are in
`.artifacts/experiments/review-csv-revision-binding-2026-11-11/`.

The checkpoint 6 source gate passed 3,488 backend tests with 18
intentionally not executed and zero build warnings or errors.
