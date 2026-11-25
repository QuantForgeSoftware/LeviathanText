# Retain IIIF manifest labels

The generated IIIF import parsed the declared manifest label
`Generated — Ἐπιγραφή` and then dropped it when saving the object.
The importer now stores the selected exact display value under
`iiif:label` in native object metadata. The label survives a SQLite
reload and canonical bundle export.

Two distinct manifest declarations with the same selected label remain
distinct. The label does not act as a source reference or an overlap key.
Capture identities, attribution and rights handling are unchanged. Canvas
labels are outside this change. The generated fixture fetched no image.

Seventeen focused IIIF and overlap controls passed. The integrated
Release gate passed 3,179 tests with 18 not executed and zero warnings
or errors. Baseline and candidate receipts are in
`.artifacts/iiif-manifest-label-2026-11-11/`.
