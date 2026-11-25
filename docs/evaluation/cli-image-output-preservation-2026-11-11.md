# Preserve source images during CLI output replacement

`image binarize`, `image dewarp` and `image segment` previously compared path strings and then opened the destination for truncation. A different symbolic or hardlinked path could reach the source pixels. The three commands now reject an output link or a path that resolves to the source directory entry. A distinct existing regular destination is still replaced. Each command writes an exclusive temporary file in the destination directory before replacing the output entry, so a hardlinked destination becomes a separate file and the source inode stays untouched. Binarize and dewarp still create missing parent directories. Segment still requires an existing parent.

Unix staging and replacement use private owner read/write permissions. Copying the previous group or other mode bits onto a new inode could give access to different principals when ownership or ACLs differ. The stricter mode applies even to previously shared outputs. The compiled Windows branch captures the existing destination DACL before writing, uses protected access rules for the staged file, rechecks the destination DACL, and requests strict metadata-preserving replacement. An unreadable or changed DACL or a replacement error fails the command without a permissive fallback. Windows runtime behavior, arbitrary concurrent ancestor replacement, and full metadata or ACL equivalence remain unqualified.

The macOS focused baseline retained 13 failures and 13 passes using the initial mode expectations. The separate private-mode baseline retained 18 failures and eight passes. The final candidate passed all 26 cases with zero build warnings or errors. The cases cover exact unchanged source bytes and mode, output symlinks and parent aliases, hardlink replacement, ordinary output overwrite, private replacement mode, and both parent-directory policies. The filter selected only generated non-model commands. No OCR model ran.

The three TRX digests are `dd36a70706abf97da2fe254243bde828a21ffd5314e707acbcfb5a71c66281e5`, `f6dd142d6eace4d9d94199d66f809dec961332e39430425546d52850e77a7c4f`, and `ea6b3c726d0842e005d7cc8fdefc07a5ace7ea295f5c6bc91de2e8e25de26bf3`. The original source-only packet, both baseline variants, and final candidate sources and receipts are retained under `.artifacts/experiments/cli-image-output-preservation-source-2026-11-11/`.

The integrated engineering gate passed 3,281 tests, with 18 intended
exclusions and zero build warnings or errors:
`.artifacts/engineering-2026-11-11-cli-image-output-final/`.
