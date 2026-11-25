# Corpus overlap requires complete SHA-256 evidence

The corpus audit now groups capture checksums only when they declare SHA-256 and contain 64 hexadecimal characters. Algorithm and digest comparisons remain case-insensitive. Non-SHA algorithms, legacy unavailable values, malformed digests, and missing frames or checksums are ignored as image identity evidence. The audit reads native metadata and does not open or change capture files.

The four generated baselines joined a foreign algorithm to a valid SHA-256 pair, emitted a second match for a malformed digest, or threw on a missing frame or checksum. All four candidate cases retained the same valid SHA-256 overlap row and exact canonical native project. All 42 focused tests passed.

Evidence is retained under `.artifacts/corpus-overlap-checksum-evidence-2026-11-11/`.
