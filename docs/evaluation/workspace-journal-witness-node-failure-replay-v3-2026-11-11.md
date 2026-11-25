# Exact witness Node diagnostic failure replay v3

The failure-only reader is isolated under `.artifacts/experiments/editor-journal-witness-node-diagnostic-failure-source-2026-11-11-v3/`. Its source freeze SHA-256 is `71b91e3c2bf0a68f985f1687746c65c51406522c134a5c007d88d11650db4d06`. It reads the original v2 registration and leaves both earlier packets intact.

The reader requires a separately pinned actual failed guardian observation. That observation binds the exact entry and launcher invocation, launcher PID and observed group absence, ordered monotonic times, canonical workload and detached paths, and complete post-exit inventory digests. It binds the quiet lease and retained observer frames and reports whether coverage was observed, revoked, unavailable or interrupted by activity. A late cleanup stays visible in the failure disposition. The reader consumes the same bounded bytes it used for inventory hashing.

The report accounts for all fourteen visits and ten scheduled attempts per visit. A complete ordered progress prefix survives a torn or invalid later row. Attempts beyond the prefix carry no inferred result. Presence of a completion file or cleanup receipt describes retained evidence. The failure reader emits no timings and confers no qualification.

Seven generated controls passed, including alternate-tree rebinding, inventory change, launcher mismatch, impossible clocks, quiet revocation, and incomplete progress. A launcher identity that was never captured cannot support this replay. External quiet observation and fallback cleanup after guardian loss still require separate operational evidence. No timing or sampler ran.
