# PAGE and legacy imports pin observed local images

PAGE and legacy OCR imports now use the existing bounded private image snapshot to record SHA-256 and dimensions from the same observed bytes. They keep their established path resolution and dimension fallbacks when observation is unavailable. The checksum describes the captured observation, while the path can still change later.

In both generated baselines, bundle export included a valid replacement PNG at the original path because the imported checksum was unavailable. The candidate includes the original image byte-for-byte and omits the replacement with a checksum mismatch finding. The native project and markup stay exact through both exports. The generated legacy fixture uses ALTO.

The four fallback controls preserved declared dimensions and the unavailable checksum for invalid PAGE and ALTO images or missing PAGE images. Missing legacy images still return the established input error. All 48 focused tests passed. Evidence is retained under `.artifacts/page-legacy-source-checksum-2026-11-11/`.
