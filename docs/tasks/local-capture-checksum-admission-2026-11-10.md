# Check existing local captures before layout and recognition

Layout and recognition currently invoke the resolver only when the capture file is missing. An existing file bypasses the resolver's declared SHA-256 admission. Reuse that exact local check in both existing-file branches before opening the decoder or entering the recognition factories. Retain existing capture selection and resolution of missing paths. Preserve compatibility for unknown and unavailable checksums, and accept complete matching SHA-256 in either case.

The baseline uses a generated PNG and disposable SQLite project. The same tests exercise both entry points with and without an injected resolver. Layout refusal must preserve the raw native row, version and image. Compatibility controls exercise layout publication. A typed label-factory sentinel checks recognition ordering without creating a model. Verification covers the bytes observed at admission. A later decoder opens the path independently.
