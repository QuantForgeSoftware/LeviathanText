# Restore the stored unknown lock after reload

Sixteen actual browser checks passed on sealed checkpoint 3 in a fresh
generated Chrome profile. After the same single acknowledged L1 save
and single annotation with a withheld response, the user downloaded
local recovery history and reloaded the same browser target.

The new document checked the original account, project and line through
fresh 200 responses. It restored the stored unknown lock while leaving
the prior mounted-only form values absent. Add, Save and next-line
navigation remained blocked. Reload sent no extra editor write or
retry. Closed SQLite still held exactly one appended revision and one
annotation anchored to it.

The second download matched the first **byte for byte**: 9,648 bytes,
eight records, one exact stored manual-unknown marker, and no added or
altered records. The offline inspector independently matched the scope,
keys and raw UTF-16 units. Both files have SHA-256
`47e62b668be8fb3b9c31ee34904acedb3275c7a3d524020712bf5574c53d3865`.
All five workload children exited zero, and the group, profile and seven
recorded PIDs were absent. Terminal SHA-256:
`9e12a55ae5d5f58bac61fa308c485d91316ee0ff1ab3506e8d4f78142183665d`.

The [independent browser and file replay](checkpoint3-mounted-recovery-reload-independent-2026-11-11.md)
matched the exact sources and receipt chain. This generated reload proof
preserves an unknown outcome; it does not resolve it or permit replay.
