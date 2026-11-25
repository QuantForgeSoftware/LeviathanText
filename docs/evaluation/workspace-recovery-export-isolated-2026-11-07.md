# Isolated bounded recovery-history export

An isolated candidate adds `WorkspaceDraftStore.exportRecovery(scope)` without changing the existing save/load/scan/legacy bodies. Current main store remains the preserved baseline SHA256 `3a2c9eab344a9000deb42ead0c3ba4c74d6b5d51903933776c9e7a572928231e`; root owns any later integration. Candidate source/types/helper and proof artifacts are under `.artifacts/experiments/workspace-recovery-export-v1/`.

The approved deterministic packet is `{format:"leviathan.workspace-recovery",version:1,scope,records:[{key,raw}]}`. Scope fields have fixed order, records use ordinal key order, and raw localStorage strings/keys round-trip unchanged. Every structurally valid exact-scope record is included, including multi-tip, multi-record cyclic and missing-ancestor histories. Existing self-parent structural refusal remains unchanged. No load/lineage selection, deletion, compaction, import, replay or owner reassignment occurs. Empty history is a zero-record packet and proves no save.

An internal helper counts well-formed JSON escaped UTF8 bytes incrementally and refuses above16MiB before constructing the packet. It does not allocate a full encoded packet. Existing512-record/4MiB aggregate/2MiB per-record/2048-key scan bounds remain unchanged. Reserved `usr-local`/`usr-bootstrap` aliases refuse only export; legacy save/load compatibility remains exact. Unrelated/legacy payloads are not read. Export additionally refuses duplicate key enumeration, then performs a second bounded stable scan and compares the complete exact key/raw set after serialization. This is observed stability, not cross-tab atomicity or ABA detection.

API:

```text
exportRecovery(scope):
  {ok:true,json:string,utf8Bytes:number,recordCount:number}
  | {ok:false,reason:fixed-code}
```

Fixed refusal codes are `storage-unavailable`, `scope-schema`, `owner-unavailable`, `storage-changed`, `storage-budget`, `invalid-record` and `packet-too-large`. Refusal never contains source payloads or arbitrary exception messages.

Qualification-v3 records **24 new pure controls**, **50 actual frozen original Jasmine store/lineage specs** and strict TypeScript, all passing with zero skips. New controls use independent JSON/UTF8 byte oracles, all UTF16 units, Greek NFC/NFD/astral/control/escape/newline strings, Unicode scope headers, exact2MiB record/4MiB source and16MiB packet boundaries, plus-one refusal, all six foreign-scope boundaries, forbidden/mismatched source, during/after-scan changes and reserved-owner save/load parity. The16MiB helper boundary uses an isolated synthetic packet payload outside store admission; it does not widen production record limits. Actual old compiled baseline lacks export. No timed resource claim follows.

Preserved supplemental v3 control failure used a whitespace-only scope identifier, which the existing validator correctly refused. That fixture was corrected to an interior line separator; candidate source did not change. Final tests are `export-controls-v4.log`; the prior negative log and qualification-v2 remain retained accurately as23pass/1fail.

Frozen candidate pins:

- Store: `f4d42d339e50b09847e45fde16130568523408a7b74ff23b74b5cfd04d4e5b53`.
- Packet helper: `211a0d41d00680aa6b46429c66efd53cd5643d2753c61a5146edb37075435a6f`.
- Types: `07419aa04bd2215d1bf5c76ae2e6cb9097b2b0180a0b4ebc9cfd1c7a288673f2`.
- Final new controls: `f577ae3bf72fb96ea1432a2a5f0b7f6f776cfd8989b73d8ad15910a543005221`.

Independent review is required before main adoption. Root's later Angular integration must require a fresh captured account/project capability and exact mounted scope, fence owner changes before Blob publication, release every owned URL and preserve pending-save locks. A packet is unauthenticated local preservation, not proof that a server committed a save or trusted import material. Browser demonstration and full integrated UI controls remain root-owned. No provider, model, training or main code change occurred here.
