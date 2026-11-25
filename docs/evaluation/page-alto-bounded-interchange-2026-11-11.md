# PAGE direction loss and ALTO region geometry

PAGE import now adds one scoped loss entry for each explicitly declared,
unmapped region or line reading direction. Valid and absent declarations
keep their previous meaning. The retained source attachment contains the
original declaration; the importer does not infer direction or alter the
line text, polygon or baseline. Two focused controls previously found no
loss entry. All three pass after the repair.

ALTO now imports declared TextBlock polygons, Shape rectangles, and block
bounding boxes. A valid explicit Shape takes precedence over block bounds.
A malformed declared Shape yields empty region geometry and a scoped loss,
instead of silently substituting the bounds. No declaration still produces
empty region geometry without a loss. Output carries the stored nonempty
region polygon using invariant coordinates without the existing line
precision rule. Line import/export is unchanged.

Both generated ALTO baseline controls reproduced their missing geometry or
loss entries. All 15 focused ALTO tests pass. The audited gate with these
changes and TEI/EpiDoc publication passed **2,968 tests**, 18 intentionally
not executed and zero warnings/errors. This is the repository's bounded
profile, without vendor-schema or scholarly acceptance.

Receipts: `.artifacts/experiments/page-reading-direction-loss/focused/`,
`.artifacts/experiments/alto-region-geometry/focused/` and
`.artifacts/engineering-2026-11-11-tei-page-alto-final/`.
