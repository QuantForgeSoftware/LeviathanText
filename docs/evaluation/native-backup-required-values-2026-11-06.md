# Restore-only required native values — November 6

**Implemented and verified bounded NATIVE-VERIFY-03 progress.** A checksum-valid backup whose native payload deserializes can still contain explicit null required strings/objects or identities of the wrong entity kind. Before this change, eight generated `restore --force` cases returned success and replaced both a healthy destination SQLite database and its colliding image-cache file. The restored native graph remained unusable. This is actual publication/data-loss evidence, rather than a checksum refusal or sentinel-only preflight test.

`LocalStore.VerifyBackupDatabase` now calls `NativeBackupRequiredValues.Verify` after its existing traversal-container guard. The new helper is read-only and applies only to backup restore admission. Global `NativeJson.Load` and ordinary/forensic store loading are unchanged. The LocalStore source change is one added call; source comparison against the retained snapshot verifies the rest of that file is identical.

## Frozen bounded policy

Required strings must be present and non-null: project name, surface kind, capture image location, checksum algorithm/digest, attachment ID/name/media type/checksum/content, revision text and required author ID, geometry edit ID/author, and review/retraction ID/reviewer. The required capture frame/checksum and revision author objects must be non-null. Optional annotation authors may remain null; when present their required ID is checked.

Native IDs must have their declared entity kinds. Present reference IDs must have the declared grammar: fragment→surface; line→region; diplomatic/parent/anchored/expansion/corrected revision→revision; review→line/revision; retraction→annotation; geometry edit→line/region. Revision scope permits line or surface. Image references and placed frame references permit capture or derivative. Explicit unplaced region/line references remain permitted through the existing null/legacy-sentinel converter.

This is **kind validation, not link resolution**. It neither proves that referenced entities exist nor resolves ambiguous duplicate IDs. Empty strings, unknown/unavailable checksum algorithms, legacy null metadata scalar values, missing optional/defaulted collections and duplicate inner IDs remain unchanged and eligible under the existing recovery policy. No checksum-format, annotation-range, text normalization, scholarly content, revision-ancestry, frame registration, required model identity or full historical migration policy is added. Original payloads are never normalized, deduplicated, repaired or rewritten.

## Before/after evidence

The new Infrastructure class covers 21 explicit-null paths and 24 wrong-kind paths, plus three positive compatibility controls. Under the old verifier, all 45 malformed cases failed the expected-refusal assertion; all three positive cases passed. The new CLI class exercises eight representative malformed paths through the actual `Program.Main` restore publication path, with freshly recomputed valid backup-manifest checksums. All eight old runs returned exit0 and changed both the destination DB and same-named cache bytes. Exact before/after hashes are retained in `actual-before-overwrites.json`.

With the correction, the focused Infrastructure selection passes **115/115**: the new48 plus existing67 backup/container/unplaced cases. The focused CLI selection passes **35/35**: new8 plus prior27 backup/restore/null-container cases. All malformed forced restores now return refusal while preserving source DB bytes, manifest bytes, healthy destination DB bytes, colliding cache bytes, unrelated cache bytes, cache file count and absence of a leftover restore staging directory. Historical controls retain genuine v7 and schema-zero migration compatibility, while verification/publication themselves remain byte-preserving and do not migrate. Existing legacy duplicate identities and unplaced sentinels remain accepted.

No model, natural image/label, training, fitting, provider or LM Studio call was made. Each test invocation sets all four opt-ins to0: `LEVIATHANTEXT_RUN_FITTING`, `LEVIATHANTEXT_RUN_CORPUS`, `LEVIATHANTEXT_RUN_LOCKED`, `LEVIATHAN_OLLAMA_LIVE`. Tests use inspected class allowlists, never whole Application/API/ML/Pilot suites. Final selections additionally carry the audited six-class exclusion filter from `scripts/verify-engineering.sh`. Builds report no warnings/errors. A first sandbox test-host launch could not open its localhost socket and aborted before behavioral tests; that receipt is retained separately. Native reruns supply the authoritative behavioral receipts. An initial successful CLI selection accidentally named a nonexistent null-container class and therefore covered30 cases; the corrected final selection includes the actual `RestoreNullContainerCommandTests` class and passes35, with every class discovery count checked.

## Files and remaining qualification

Product: `src/LeviathanText.Infrastructure/NativeBackupRequiredValues.cs`, and one call in `LocalStore.VerifyBackupDatabase`.

Regressions: `tests/LeviathanText.Infrastructure.Tests/BackupNativeRequiredValueTests.cs`, `tests/LeviathanText.Cli.Tests/RestoreNativeRequiredValueCommandTests.cs`.

Receipts and immutable before-source snapshot: `.artifacts/experiments/native-verify-required-v1/`. `verification.json` records authoritative counts, exact source/test/report hashes, the one-call-only LocalStore comparison and the actual eight overwrite observations. No existing uncommitted work was staged, committed or pushed.

Keep NATIVE-VERIFY-03 open for separately specified logical-link/ancestry/range/geometry/attachment integrity and additional genuine historical-schema coverage. Global forensic loading compatibility remains its own policy decision. This bounded restore admission closes the demonstrated null-required-value/wrong-kind overwrite paths; it does not certify every stored graph or arbitrary corrupt database.
