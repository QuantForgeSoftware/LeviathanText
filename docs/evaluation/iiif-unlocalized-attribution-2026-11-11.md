# IIIF unlocalized attribution

The importer now retains an explicit `none` value when an IIIF Presentation
3 language map has no English display value. This applies to parsed labels
and required attribution. The existing English preference and legacy array
handling remain. The importer still selects one display value.

A generated CLI baseline printed the declared rights URI but dropped
the `requiredStatement.value.none` attribution. The repaired CLI
prints it separately and preserves it on the persisted capture. No image
fetch occurred. The [IIIF Presentation 3 specification](https://iiif.io/api/presentation/3.0/#language-of-property-values)
defines `none` for a value without a language.

Two CLI and eight application controls passed. The integrated Release
engineering gate passed 3,179 tests with 18 not executed and zero warnings
or errors. Generated evidence is retained in
`.artifacts/iiif-unlocalized-attribution-2026-11-11/`.
