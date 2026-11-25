# TEI export preserves retained graphic views

TEI export now includes additional distinct graphic URLs retained for a single-surface object. It preserves the existing capture views, their order, and their dimensions. Each additional view uses the retained source label. The native reference map does not store its dimensions, so those attributes are omitted. Objects with multiple surfaces retain their existing export behavior because their object-level references cannot identify the owning surface.

The generated SQLite baseline retained three URLs but exported only the primary view. The candidate exported and reparsed all three. The original markup, PNG, and canonical native project stayed exact. The multiple-surface control preserved the existing capture view. All 48 focused tests passed.

Evidence is retained under `.artifacts/tei-retained-graphic-views-2026-11-11/`.
