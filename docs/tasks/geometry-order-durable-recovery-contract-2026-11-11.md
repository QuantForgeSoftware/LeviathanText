# Geometry and reading-order durable recovery contract

**Narrow implementation update — November 24, 2026:** line-geometry, new-line creation, split/merge, line-order and region-order prepared/acknowledged evidence are now integrated with `GeometryEditor`. Line-geometry records are line-and-original-region scoped; new-line creation records are frame-and-original-region scoped; split/merge records are frame-scoped; line-order records are region-scoped; region-order records are surface-scoped. All are append-only localStorage entries bound to origin/area, workspace owner, project/surface/capture, exact source frame and checksums, and derivative. The exact submitted geometry/order or creation/restructure inventory, full expected baseline and, for order writes, predicted full result are preserved separately. A prepared record is written and read back before dispatch; dispatch is refused if that write cannot be verified. An acknowledgement record is written only after the API returns the exact target and submitted geometry/full order.

Recovered evidence is shown read-only only after a successful fresh authorized project read and exact raster/frame verification. All recovery snapshots are cleared on access/account boundaries and require the live owner, mounted frame owner and successful fresh-load generation before presentation. Line-geometry evidence is shown for the currently selected line; new-line evidence for the active original region or null association; split/merge evidence is frame-scoped; line-order evidence for the selected region; region-order evidence is surface-scoped. It is never hydrated into editable state and carries no replay authority. Transport loss remains a mounted unknown outcome; its earlier prepared record remains unresolved after reload. All async preparation paths revalidate owner, frame, local edit gates and attempt/scope generations; empty observable completion is unknown. All five stores reserve prospective key/record/byte capacity for both prepared and acknowledged records and re-inspect after writeback. localStorage still lacks atomic cross-tab admission, so concurrent overflow can invalidate a scope even though dispatch is blocked. A user-initiated download can copy currently visible evidence or every stored target in the exact owner/frame scope after the same owner/frame/raster gate, with a 4 MiB/128-per-kind bound, known-field projection and no credentials. Full export discovers encoded target scopes, delegates validation to the stores, refuses malformed/duplicate/oversized/unstable snapshots and displays the exact packet SHA-256; neither mode is an import or compaction. `scripts/inspect-geometry-recovery.py` validates both packet formats and reports aggregate counts without revealing identifiers, coordinates or inventory values, and never applies or settles a write. Relevant cross-tab localStorage changes now conceal recovered evidence and block writes/downloads until a bounded in-place re-inspection succeeds; storage-generation and per-download attempt fences prevent stale async completion. This is conservative invalidation, not atomic compare-and-set. Delete durability, durable unknown-result receipts, compaction, cross-tab serialization and live two-tab/browser qualification remain open. See the [implementation evidence](../evaluation/local-engineering-continuation-2026-11-24.md).

The proposal below remains the broader frozen contract.

GeometryEditor currently retains drafts and unresolved requests in the mounted component. SurfaceView passes the selected project, surface, capture display, and edit gate. Neither component loads or writes geometry or order records through the workspace draft journal. This proposal defines the evidence a future format would need before enabling durable recovery.

## Record scope

Bind every record to its browser storage origin and area, workspace namespace, account, project, surface, and capture. Record the exact source frame reference, capture checksum, source dimensions, and display derivative identity used to edit. Region and line identifiers must match the operation's original target. Region-order records are surface-scoped, line-order records include their region, and line-geometry records include their line and its original region association where one exists. Keep these distinctions explicit in the record type. A fresh authorized read must validate current membership and scope before any recovered evidence is offered to the operator. Unknown or changed source identity requires explicit reconciliation with the original frame evidence.

Preserve the exact submitted payload and expected baseline separately from later mounted edits.

| Operation | Submitted values | Expected values |
| --- | --- | --- |
| Line geometry | Target line, polygon, baseline, capture and frame | Original polygon and baseline, capture and frame |
| New line creation | Polygon, baseline, capture/frame and original region association | Full pre-dispatch surface line and region inventories |
| Split / merge | Target line geometry and split Y, or both merge-line IDs/geometries | Full pre-dispatch surface line inventory |
| Region reading order | Capture-local ordered region IDs | Full original surface region order |
| Line order | Target region and submitted capture-local ordered line IDs | Full original line order for that region |

Keep array order, scalar values, and identity bytes intact. Current capture subsets cannot reconstruct the original full-order preconditions. A missing expected baseline remains unresolved. An export should carry only exact-owner recovery evidence and exclude authentication or transport credentials.

## Operation state

- **Prepared** records the exact local intent and precondition. A mounted operation refused before dispatch is known unsent. A recovered prepared record on its own leaves delivery unresolved because execution could have stopped on either side of dispatch.
- **Acknowledged** requires the actual matching response from the same operation and scope. Retain the acknowledgement with its submitted payload and reconcile newer mounted edits separately.
- **Unknown** covers transport loss, revoked access during dispatch, or a recovered intent without a matching receipt. Fresh matching geometry or order helps comparison. It cannot prove which request committed.

After loss of access or authorization revocation, suspend writes and retain evidence under the original scope. A recovered record carries no replay authority. Never automatically retry, clear the record, rebind it to a new owner or frame, or dispatch a follow-up based on a matching fresh read. Authoritative reconciliation or a new explicit operation must use current access and fresh, exact preconditions.

## Current operator note

Keep the geometry editor mounted while geometry, region order, line order, or a structural write is unsaved or unconfirmed. Record the current capture and frame and preserve the mounted view before changing route, capture, or browser context. After an unconfirmed save, compare the submitted draft with a fresh authorized read and seek authoritative reconciliation before repeating it. Line geometry, new-line creation, split/merge, line order and region order now retain narrow read-only prepared/acknowledged evidence across reload, and the editor can download a bounded copy of the evidence currently visible for the exact owner/frame. That copy is not an import, receipt or replay authority. Delete and other mounted-only packets can still be lost. The line-editor recovery download covers its own journal scope.

## First generated test

Use one in-memory line-order fixture with a capture-local subset embedded in a larger region order. Round-trip exact submitted and full expected arrays through the proposed record representation, then restore the prepared record under the same owner with no acknowledgement. Assert that the original values remain visible as unresolved and that the API spy receives zero calls. Change the capture frame and assert that the record stays scoped to its original frame. This exercise needs only a generated storage double and recording API.
