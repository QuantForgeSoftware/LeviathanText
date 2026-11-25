# Automatic layout preserves its declared pixel frame — November 11, 2026

Automatic layout now records the decoded capture's `Frame.ImageRef`
on both the page region and the detected lines. The native capture ID
can differ from that reference when the raster is a derivative.
The source image, capture metadata, and generated geometry are preserved.

A generated 1200×800 two-bar PNG reproduced the original error:
the persisted region named `cap-cap1` instead of
`der-generated-frame`. The ordinary frame control passed. The candidate
passed 24 focused layout and image target controls, including exact
geometry parity and unchanged image bytes. The full gate passed 3,217
tests with 18 intentionally excluded and zero warnings or errors. No
model, provider, remote image, or cache was needed.

Local receipts: `.artifacts/layout-declared-frame-placement-2026-11-11/`
and `.artifacts/engineering-2026-11-11-layout-declared-frame-final/`.
