# ALTO fractional line geometry

The ALTO importer accepts subpixel line polygons and baselines. The exporter previously rounded those coordinates to one decimal place, even though the same adapter already preserves exact region coordinates. A generated import/export/reimport changed the first line point from (1.125, 2.375) to (1.1, 2.4).

The exporter now uses invariant round-trip formatting for line polygons and baselines, with the same separators and point order. The generated regression compares both arrays under a decimal-comma culture and verifies the exact line reading contributed by an ALTO SP. The earlier culture regression explicitly expected rounding, so its geometry assertions now compare the source values exactly. The parser, region geometry and ALTO space policy are unchanged. This verifies the repository's bounded adapter round trip.

The baseline recorded one generated failure. The initial full candidate run exposed the previous rounding expectation, which is retained in the receipt. All 328 Formats tests pass with the updated expectation. Logs and the frozen baseline source are retained under `.artifacts/alto-line-geometry-precision-2026-11-11/`.
