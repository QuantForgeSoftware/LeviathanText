# ImageSharp fallback dimension inspection

The ImageSharp fallback for dimension inspection now requests the first frame and skips metadata. This matches the existing fallback preflight options. The change is limited to header inspection.

Generated valid multi-frame TIFF, PPM, and QOI files exercised the fallback. All three had the same dimensions as the previous Identify call and retained exact source bytes. The three baseline compatibility controls passed. All 59 focused candidate tests passed, including fallback pixels, dimension preflight, bitmap handoff ownership, and preview budgets.

The run did not reproduce an advisory or qualify an ImageSharp dependency change. SEC-01 remains open. Source and run evidence is retained under `.artifacts/experiments/imagesharp-dimensions-metadata-source-2026-11-11/`.
