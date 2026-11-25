# Recognition frame preflight — November 11, 2026

Surface recognition uses one raster. Before resolving it or preparing a
model, it now refuses any crop-bearing line whose frame is not the
primary capture's exact declared frame. The check uses the same geometry
selection as cropping and does not add multi-frame recognition or a
guessed transform. An exact primary or derivative frame and the existing
empty-geometry path remain compatible.

Five generated cases failed before the repair: four reached the inert
label-factory sentinel and one reached an injected HTTP refusal. None
opened a model, and the injected handler made no network request. The
candidate passed all eight new cases and 25 adjacent preflight and
checksum controls. The cases preserve project and image bytes and show
that the repaired refusals do not write a cache, call the store, or
touch the transport. The full engineering gate passed 3,237 with 18
intentional exclusions and zero build warnings or errors.

Local receipts: `.artifacts/recognition-frame-preflight-2026-11-11/`
and `.artifacts/engineering-2026-11-11-recognition-frame-final/`.
