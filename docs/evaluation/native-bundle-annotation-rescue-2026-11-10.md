# Native bundle recovery for malformed annotation containers

Bundles now use the existing native rescue export when a surface has a null annotation list or a null annotation entry. The archive retains the exact native project, integrity findings, omission record and manifest. The manifest identifies the affected surface and records a null count for an unavailable annotation list. This recovery path skips derived exports and image payloads. The ordinary archive writer and the existing identity-only rescue format retain their previous output.

Eight generated NativeJson and PNG cases combined null lists or entries, unique or duplicated surface IDs, and both image options. Six baseline cases threw before publishing and preserved the previous destination. The two cases already covered by identity rescue exported the native project but omitted the annotation reason. All eight controls passed within the 29-test focused Release suite. They compared exact project and image bytes, verified the four recovery ZIP entries and checked removal of temporary archives. The focused suite also exercised ordinary bundles, identity rescue and the annotation integrity audit.

Baseline source, logs and pins are in `.artifacts/bundle-annotation-rescue-2026-11-10/`.
