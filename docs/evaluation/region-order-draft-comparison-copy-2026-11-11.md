# Region order draft comparison copy

Choose **Download region order draft** while a settled local region edit is mounted in the geometry editor. The download contains the proposed capture-local order and the full expected surface order, along with the original workspace, capture and frame identity. The file is named `leviathan-region-order-draft.json`.

The action uses the active verified workspace scope and checks the owner and source frame against the mounted geometry before preparing the copy. It checks the captured scope again before the download click. Pending or unresolved requests and unsettled gestures make the action unavailable. The file contains the versioned draft shape, bounded to 64 KiB, with at most 2,048 unique identifiers per order and 512 UTF-16 units per identifier.

Use the file for local comparison. Its values describe the draft at capture time, and later writes can change the server's order. The action creates no journal record or API request. A downloaded copy carries no submission or replay authority.

The focused spec checks exact file bytes after JSON decoding, the full expected order including an off-capture region, owner and busy refusals, and URL cleanup after an owner change during preparation. The first integrated run retained one failure: the generated preview URL could fail while the test awaited Blob decoding, so the second simulated click never began. The fixture now verifies both synchronous paths before decoding, with no production change. All 877 frontend tests and the production build passed. A native browser download was not exercised in this run.
