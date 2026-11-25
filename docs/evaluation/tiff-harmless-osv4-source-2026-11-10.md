# Harmless OS v4 source freeze

**Source-only revision; 11/11 pure controls pass, no OS v4 launch.** Resource v7 remains byte-identical, and OS v1–v3 source/freezes plus the failed actual OS v2 campaign remain preserved. Root/peer review and separate new admission are required.

New scope `.artifacts/experiments/sec01-owned-os-qualification-2026-11-10-v4/` contains the minimal fallback-cleanup correction, unchanged finite fixture behavior, tests/delta and `os-qualification-registration-v4.json`. Registration SHA256 is `5f704a6319bc65df84306452fffb65dd13435d8b5f0c7a8a30fd1712465648a6`; all 205 source/host/evidence pins verify. The resource v7 registration remains `978645025a2fb381549714aec5535e226847040e415cb3f47ae0c70e3ba35544`.

The independent qualification supervisor now polls/reaps its retained leader **before** the first group-absence observation. If the group still appears present, it polls/rechecks again before any extra KILL, closing the race where a leader exits during the first probe. Signals still target only the exact group created and retained by the controller. Successful fallback cleanup never changes a failed primary result to a qualification pass.

Two new pure controls model a zombie whose group cannot disappear before reaping and a leader exiting during the first probe. Both close without an extra KILL; the previous sticky-primary-failure control still passes. All prior source/readiness/setup/publication/bounded-stack controls also pass (11 total). No process or OS fixture is launched by them.

The original seven actual cases, ≤15-second complete per-case budget and ≤180-second complete campaign budget are unchanged. Bounded actual exception stack/type/message capture remains. The precise cause of the old PermissionError is unknown without its missing stack; this source correction is not asserted to explain that historical syscall failure.

No actual v4 approval file exists. Root must admit the exact new registration and independently observe the eventual qualification controller's whole exit/cleanup envelope before accepting its result. Decoder/resource/model/API work remains outside this harmless qualification.
