# Native attachment checksum restore admission — November 6

## Prospective bounded invariant

`NativeAttachment` declares checksummed original content. PAGE/TEI/EpiDoc/legacy import, AI receipt and capture-relocation producers all compute SHA256 over UTF8(Content), not a second external-file lookup. Existing restore admission checks only nonnull attachment digest/content. A complete64hex claimed SHA256 for different content can therefore survive an otherwise checksum-valid backup.

Before product edits, generated actual forced-restore regressions will demonstrate whether this mismatch replaces a healthy destination DB and colliding image cache. Preserve the old source snapshots and full failing receipts.

Candidate policy: restore-only and read-only, verify syntactically complete64ASCIIhex Sha256 against exact UTF8(Content). Compare digest hex case-insensitively. Do not normalize NFC/NFD, BOMs, newlines or whitespace, parse source markup, inspect a remote image, modify retained content/digests, change global NativeJson/forensic parsing or introduce graph/link/duplicate rules. Keep empty/short/unavailable/nonhex legacy checksum strings eligible under the existing recovery policy; such eligibility is not integrity attestation. Null required fields remain handled by the earlier validator.

Require valid current and genuine minimal v7 stores, uppercasehex/emptycontent/polytonic/decomposed/BOM+newline/astralchunk-boundary and legacyunknown positives to restore byte-exactly. All mismatch cases must refuse before publication and preserve sourceDB, manifest, destinationDB, colliding/unrelatedcache and cachecount; no restorestagingdirectory remains. Hash content in bounded chunks to avoid a new full UTF8 copy of large retained documents; verify surrogate-boundary behavior against the current producer's UTF8 encoding.

Owner permits one new LocalStore call after required-values validation and a dedicated helper. Existing validator/globalJSON/CLIpublication logic remain unchanged. Focused verification uses generated stores only, sets fitting/corpus/locked/live flags0 and excludes the six inspected fitting classes; no training/model/provider calls. Main todo/plan are root-owned.

## Actual before/after evidence

Before product changes, the new26-case actual CLI selection produced10 expected-refusal failures and16 valid compatibility passes. All10 malformed forced restores returned exit0 and replaced both the healthy targetDB and same-named imagecache bytes. Five defects (changed content, wrongcomplete64hex digest, BOMdifference, CRLF/LFdifference, and NFC/NFDdifference) were each exercised in current schema9 and a genuine minimal schema7 store. Parsed failure diagnostics and exact before/after SHA256 values are retained in `actual-before-overwrites.json`; these are successful destructive publications, not a checksum-refusal or target sentinel-only result. The backup manifest was freshly recomputed and valid in every case.

After the narrow repair, all26 cases pass. Every malformed restore now returns1 and preserves sourceDB, backupmanifest, healthy destinationDB, collidingcache, unrelatedcache, cachecount and no leftover restorestagingdirectory. The16 positive cases restore sourceDB byte-for-byte for current9 and genuine minimum7: empty content, polytonic text with uppercase digest, exact BOM/newline/whitespace, decomposed Greek, a surrogate pair split across the encoder chunk boundary, and three preserved legacy digest encodings (empty, unavailablelabel, nonhex64characters). The source schema and stored content/digest remain byte-exact; restore neither migrates nor normalizes. Global forensic NativeJson still loads the same mismatch payloads.

A final combined generated selection includes the new26 plus existing47 backup/restore/nullcontainer/requiredvalue/enum cases: **73/73 passed,0skips**. The focused new selection passes26/26; both builds report0warnings/0errors. Every behavioral invocation sets fitting/corpus/locked/live-provider flags0 and includes the audited six-class exclusions. No syntheticfit, corpus, naturalimage, model/provider/LMStudio call was made.

## Implementation and producer compatibility

`NativeBackupAttachmentIntegrity` runs after the existing requiredvalue/container checks. It verifies only complete64ASCIIhex digest claims against exactUTF8Content. A bounded1024-char encoder with approximately3KiB stack output buffer retains surrogate state across chunks; IncrementalHash avoids allocating a second document-sized UTF8 buffer. This matches the current producer's `SHA256.HashData(Encoding.UTF8.GetBytes(content))`, including BOM/newline/NFC/NFD distinctions and case-insensitive hex comparison. Empty text produces the standard empty-input digest. It does not assert arbitrary input resource/OOM guarantees.

Static producer evidence: `ProjectService` PAGE/TEI/EpiDoc/legacy imports hash the same decoded source string retained as Content; TeiXml/EpiDoc return that original string without XML serialization. `NativeAiProposalService` receipt and `CaptureRelocation` evidence producers use the sameUTF8Content hash. The earlier committed `6c9265f` ProjectService has the same source-string hash semantics. Thus an external file's encoding/BOM is not silently introduced as an alternate native checksum basis. These source checks establish the documented producer convention; they are not exhaustive historical third-party producer qualification.

Product changes: new `src/LeviathanText.Infrastructure/NativeBackupAttachmentIntegrity.cs` and exactly one added LocalStore verification call after `NativeBackupRequiredValues.Verify`. The prior requiredvalue validator remains byte-identical. No global NativeJson, contract/schema, store publication, annotation/geometry, or sourcecontent rewrite. New permanent regression: `tests/LeviathanText.Cli.Tests/RestoreNativeAttachmentIntegrityCommandTests.cs`.

Private evidence under `.artifacts/experiments/native-attachment-integrity-v1/` includes source-before `.cs.before.txt` snapshots outside Compile globs, originalsourcehashes, before/after/compatibility TRX and logs,10actualoverwrite observations, and `verification-v1.json` with exact finalsource/testpins plus checked one-call delta. The earlier requiredvalue/enum artifacts and all pre-existing uncommitted changes remain intact. No commit or push.

## Remaining limits

A noncanonical/unknown legacy digest stays eligible by this deliberately bounded recovery policy, with no integrity attestation. Valid64hex checksum/content agreement is not a signed authenticity proof and does not validate source semantics. Geometry, revision links/ancestry/ranges, cross-object references, optionalmetadata policies, remote/image checksums, duplicateIDs and broader realhistorical/RID/resource coverage remain open. Root owns independent source/evidence review and any final integrated engineering gate; this report does not mark NATIVE-VERIFY-03 fully complete.
