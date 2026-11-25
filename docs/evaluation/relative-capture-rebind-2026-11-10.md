# Relocate checksummed legacy relative captures

The CLI accepts an explicit absolute working base for legacy relative image paths:

```sh
leviathan --store "$disposable_store" migrate rebind-images "$project" "$old_root" "$new_root" \
  --relative-base "$original_working_directory" --dry-run
```

The option interprets portable local relative spellings against the given base. Only paths under the selected old root qualify. Verify every reported capture and digest, then omit `--dry-run` to apply the same plan. The command verifies the moved bytes and, if available, the old source bytes. A relative capture requires a recorded SHA-256; a missing original is acceptable only with that digest and a matching destination. Remote references, foreign path spellings and paths outside the old root stay unchanged. Without the option, relative references are still skipped.

An applied relative relocation stores the original literal and explicit base in a checksummed v2 receipt. Existing absolute-only receipts keep their v1 format. The operation preserves frame, rights and capture IDs, leaves the source files untouched and uses one optimistic project save. It does not attest later path changes or infer a missing checksum from the working directory.

The former CLI could not accept the option: five new positive or exact-reason controls failed and 18 passed. The repaired suite includes positive dry run and apply with both present and hidden old source trees, atomic refusal for unknown or mismatched checksums, invalid option handling and preservation of unrelated paths. The complete audited gate passed 2,778 tests, 18 intentionally not executed and zero warnings/errors. The [earlier four-export proof](migration-relative-capture-cwd-actual-2026-11-10.md) independently establishes why choosing an explicit base and retaining the digest matter.

The first actual apply comparison required raw native JSON to differ only by
the path and receipt. It failed after the successful CLI apply because the
serializer materialized eleven defaults omitted by the legacy fixture. The
original comparison remains failed. A [separate two-call downstream proof](relative-capture-rebind-downstream-cli-actual-independent-2026-11-10.md)
used the exact retained post-apply database: from a working directory with a
decoy PNG, export included the exact moved PNG and complete version 2 graph.
An unavailable-checksum legacy rebind then refused without changing any
database bytes. This verifies downstream recovery from that graph and does
not establish a byte-minimal apply.
