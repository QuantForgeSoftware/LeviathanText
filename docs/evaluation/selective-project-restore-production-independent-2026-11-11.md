# Production-schema selective project restore independent replay

The actual tool record reports session 97208, exit zero and chunk `8dc02a`. The retained terminal SHA-256 `c0beca8ac9892c671b37154b080f914efb7872d6d4eb9851b0aed523ba7b57a0` agrees with the enabled-run receipt and the separately closed inventory. Independent replay matched paths, lengths and digests of all 42 output files and found no links. The whole inventory was unchanged across replay. Root separately owns exact runtime and external process closure.

All 38 retained SQLite files passed integrity checks using immutable read-only connections. Each had production schema version 9 and the same exact SQLite schema definitions, including ten tables. The eleven refusal cases have physically retained before and after copies, with exact byte equality in every pair. Independent row checks reconstructed the expected candidate and snapshot modifications for all controls, including the pending A job, broken backup metadata, bad attachment/image checksum, B identity collision and B capture overlap.

The positive before database is byte-identical to the original live copy. Its snapshot is byte-identical to the original backup. The positive after database changed only the A project row, restoring the older canonical native JSON bytes and associated name/contract fields, while advancing the live SQLite version from 2 to 3. The original backup row was version 1. B's exact project row and every other table row matched the newer live copy, including the two users, memberships, and completed B job. The source capture and attachment SHA-256s, frame and current-revision references, cache marker and original store files matched retained evidence. Independently reproduced all twelve non-A projection digests and the original file inventory digest, accounting for SQLite nulls represented as empty objects by the probe's .NET projection serializer.

The result qualifies a generated one-row primitive on quiescent disposable copies using the production schema, serializer and backup verifier. A later live workflow would still need a defined policy for jobs and other references into the restored project, source and cache reconciliation, access decisions, concurrent writers and cutover. No restore command, second probe execution or application edit occurred during replay.

Root observed offline setup tool session 60541 exit zero and enabled
run/close session 97208 exit zero. The disabled baseline was compiled
only. The selected compiled CLI runtime matched all 164 files after
the observed 3,367-test engineering gate. Root independently joined all
eight stage launch and owner receipts and found none of their eight
recorded outer PIDs or eight owned groups in a later host census.
Terminal SHA-256:
`c0beca8ac9892c671b37154b080f914efb7872d6d4eb9851b0aed523ba7b57a0`.
