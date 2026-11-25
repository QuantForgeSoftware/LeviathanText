# Isolated geometry and reading-order recovery codec

The generated-only codec under `.artifacts/experiments/geometry-order-durable-recovery-source-2026-11-11/` implements the [durable recovery contract](../tasks/geometry-order-durable-recovery-contract-2026-11-11.md). It binds origin and storage area, workspace owner, project and surface, operation target, capture, frame, dimensions and source/display checksums. It preserves exact submitted geometry and expected geometry, and distinguishes capture-local submitted order from the complete expected surface or region order.

The decoder accepts canonical bounded UTF-8 records up to 64 KiB. A prepared or unknown marker reopens as unresolved. An acknowledged marker binds the exact operation ID and intent fingerprint, but remains a recorded assertion. The caller must provide current authorization and verified frame and target identity. A mismatch reveals no request data. No decoded result authorizes replay.

Eight generated Node controls passed. They cover exact byte round trips for all three operation shapes, identity and frame mismatches, marker and fingerprint mismatches, missing and duplicate order members, malformed bytes and bounds, and finite geometry. This standalone codec has no storage, application, browser or API integration.

A [separate browser-compatible successor](geometry-recovery-webcrypto-browser-persistence-2026-11-11.md)
matched the reference bytes in 12 generated Node controls. Its
actual private Chrome fixture retained exact native localStorage
strings through reload and returned no payload through the codec
for mismatched scope. The product still does not persist geometry
or order drafts through this codec.
