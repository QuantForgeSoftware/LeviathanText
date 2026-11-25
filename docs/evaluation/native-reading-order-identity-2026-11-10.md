# Native reading-order identity guard

Region and line order operations now check the IDs they actually touch across the project before saving. This also covers the capture-frame entry points, which delegate to the same order operations after checking the supplied snapshot and frame. Stale loaded orders keep the existing revision-conflict precedence. IDs wholly outside the touched list remain available for forensic inspection.

Six old generated SQLite cases exposed four ambiguous publications and two untyped errors for a line repeated in another region of the same surface. The repaired paths return typed FrameUnregistered errors and preserve exact native serialization, database bytes and version. Six compatible cases preserve stale refusal, unrelated duplicate evidence, unaffected slots and valid single receipt publication. The line order now rebuilds touched slots from one local ID index instead of rescanning the surface for each requested line.

The audited gate passed 2,739 checks, 18 intentionally not executed and zero build warnings or errors. The former TRX and exact test source pins are under `.artifacts/experiments/geometry-order-target-2026-11-10/before/`; the repaired outcomes are in `.artifacts/engineering-2026-11-10-reading-order-identity/`. No input repair, deduplication or external-order adjudication is performed.
