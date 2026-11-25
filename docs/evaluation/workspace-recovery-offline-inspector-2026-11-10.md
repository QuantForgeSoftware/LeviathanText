# Inspect a downloaded recovery packet offline

Run the optional inspector from a LeviathanText source checkout on a private
file you are authorized to review.

```sh
python3 -I -B scripts/inspect-workspace-recovery.py /path/to/leviathan-recovery-history.json
```

It checks the v1 packet and each record's exact workspace scope and storage-key binding. The report lists roots, tips, missing parents, cycles and the count of unconfirmed operations per record. It does not print owner, project or transcription content. Its input SHA-256 covers the complete file; the per-record SHA-256 covers the exact retained raw string as UTF-16LE without a BOM, including whitespace and unpaired units. Keep the original file and the report private.

Treat the report as file structure, not identity or current server evidence. Multiple tips do not authorize choosing a branch. An absent parent may mean incomplete evidence. A zero unconfirmed-operation count does not prove that a save committed. This command does not read browser storage, select a record, import, modify, compact or replay anything. Unknown pending operations remain unknown. It cannot inspect legacy ownerless browser records.

The inspector refuses duplicate JSON keys to avoid interpreting ambiguous raw evidence, even though a historically stored raw string with duplicate keys can pass the browser's last-value JSON parse and be copied unchanged. It also refuses symlinks and non-regular files, malformed JSON and files beyond the fixed byte, count, depth and node limits. A refusal leaves the source untouched. Parsing a bounded file can allocate substantially more than its input size.

If the original packet's SHA-256 was recorded separately, add
`--trusted-sha256 <64-hex-digest>` to either mode. A mismatch refuses before
parsing. A match establishes that the exact file bytes match the separately
recorded digest; the digest's provenance and the current server state remain
separate. The read checks at most one byte beyond the opened file's observed
length, subject to the packet size limit.

Eleven generated tests cover graph structure, fixed bounds, confidentiality of report content, exact raw hashes and legacy mixed UTF-16 encodings. Both retained earlier Firefox downloads passed; the reports counted two and three records respectively, each with a single tip, and independently matched the original file hashes. No browser or application API was opened for this inspection. The independent review's Unicode and numeric compatibility findings were addressed prospectively; duplicate-key refusal is intentional.

## Stored marker summary

Run `python3 -I -B scripts/inspect-workspace-recovery.py --stored-markers /path/to/packet.json` to print only fixed marker categories and counts. The existing report remains the default. Both modes use the same bounded file, packet, scope, and record checks.

The counts describe occurrences across stored generations. One operation can contribute markers to several generations. Diplomatic records without an acknowledgement marker and manual pending or link-pending records count as prepared or unknown because stored bytes alone cannot establish dispatch. The acknowledged categories report only how a stored marker describes itself. Unrecognized marker shapes count separately. The summary emits no draft contents or record identifiers.

The `mountedEvidence` value is always `not-observable-from-packet`, including for an empty packet. Work held only in a live editor is outside the file, and zero markers cannot establish a settled or safe-to-retry state.

Both retained Firefox packets were also inspected in count-only mode. Each
reported zero stored marker occurrences and mounted evidence unobservable.
Their original file digests remained exact. Thirteen generated controls passed
including fixed categories, opaque marker shapes and default/refusal parity.
The optional hash check passes a fourteenth generated control and both
retained Firefox downloads in both modes using their previously recorded
hashes. Whitespace-only changes and malformed replacement bytes refuse as
hash mismatches without displaying or changing the file.

## Compare two downloaded packets

```sh
python3 -I -B scripts/inspect-workspace-recovery.py older.json --compare-to later.json
```

The reports must have the same exact workspace namespace, account,
project, surface, line and layer. Comparison matches record IDs only
inside that scope and compares the retained raw UTF-16 units exactly.
It reports counts for unchanged, changed, older-only and later-only
records and whether the later file retains all older records. Use
`--trusted-sha256` and `--trusted-comparison-sha256` to match separately
recorded file digests. The report prints no owner or record identifiers
and no transcription text.

The packet contains no browser origin or profile. Matching scope fields
does not establish a shared browser origin, profile, chronology or file
authenticity. The argument order determines the direction of comparison.
An empty original packet always satisfies record inclusion and provides
no records to verify. Record inclusion leaves missing parents, branch
choice, server outcomes and mounted work unresolved.
Preserve both files if their records differ and keep them private.
The two prior Firefox downloads compare as two exact older records
and one later-only record, with no changed or missing records.
Eighteen generated inspector tests pass. The JSON scanner also
enforces token limits before constructing Python containers.
