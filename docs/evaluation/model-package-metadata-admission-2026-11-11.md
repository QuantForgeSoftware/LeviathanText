# Model package metadata and staged registry verification

Catalog and loader now require one package-local checkpoint name before
constructing metadata or weight paths. Ordinary Unicode and dotted names
continue to work, and legacy discovery removes only the terminal
`.best.json` suffix. A linked package directory or recognized manifest,
metadata or weight leaf refuses before that file is read. The catalog skips
the candidate, and the loader reports an incompatible model. Configured
ancestor directories remain trusted. File inspection and later opening are
separate operations, so this is not a race-proof sandbox or a new
weight-format guarantee.

The exact metadata-only suite passed **16 tests**, including two catalog
positives with inert weights placeholders and generated linked and dangling
entries. No model construction or weight deserialization occurred. The
standard engineering allowlist was not expanded.

Registry download verifies SHA-256 by streaming the staged archive from
disk, then extracts from that same open read stream. This avoids allocating
an archive-sized byte array. The encoded and extracted limits, mandatory
checksum, cancellation, trust policy and staging cleanup remain. The
existing offline fake HTTP suite verified exact published content, digest
and length, plus prior refusal and cancellation behavior.

The full audited backend gate passed **2,922 tests**, 18 intentionally not
executed and zero build warnings/errors. Evidence:
`.artifacts/experiments/model-package-metadata-admission/focused/Metadata.trx`
and `.artifacts/engineering-2026-11-11-model-package-registry-final/`.
