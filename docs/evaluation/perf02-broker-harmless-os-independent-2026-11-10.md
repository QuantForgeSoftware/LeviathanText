# Independent review of the PERF-02 harmless OS qualifier

The source freeze and registration match the supplied hashes, and all 81 source pins verified. Admission should wait for the private hello framing correction and case evidence checks.

The pinned broker codec serializes the hello response as a 24-byte JSON body with a trailing newline. The fixed fixture expects the 23-byte form and returns exit 8 when it reads the real frame length. A pure reproduction passes the actual pinned broker response through the actual fixture with a memory-only channel. Update the fixed fixture response and retain this interoperability check with the successor packet.

The outer evidence verifier accepts all 15 synthetic case receipts with no case details and exit zero for every fixture group. That admits contradictory evidence for the KILL and nonzero fixture cases. The pinned guardian itself checks those details while exercising the controls. The outer verifier should also bind their expected exit and evidence shapes, including the denial connection count, preserved sentinel bytes, and expected FD observations. The same pure reproduction verifies that the current outer checker accepts the contradictory evidence. Reproducer and results are under `.artifacts/experiments/perf02-broker-harmless-os-independent-2026-11-10/`.

The launcher authenticates and parses each captured registration and approval buffer, and the guardian and fixture modules execute from those pinned bytes. The local 120-second alarm is armed before admission reads and stays active through publication. The launcher separately requires the invoking parent to cover outer Python startup and actual exit. The parent must seal the final observation and stream hashes together with actual exit, reap, and group absence.

The outer process retains signaling authority for its guardian group. The guardian retains each fixture handle, including the group of the reaped leader in the descendant case. The outer process observes fixture group absence without taking signaling authority. Fixed fixture self-expiration bounds the generated payload once its alarm is installed. A failed guardian with incomplete fixture closure leaves the campaign unqualified. The packet exercises only fixed generated fixtures, private IPC, and the registered loopback denial listener.

Review and reproductions used source and generated data. Native execution remains pending the successor packet and root review.
