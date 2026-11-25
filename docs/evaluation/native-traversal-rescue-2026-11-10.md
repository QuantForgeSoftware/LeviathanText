# Native traversal diagnostics and rescue

The integrity audit now reports null object, surface, capture, region, and line inventories or entries while continuing to inspect valid siblings. It suppresses missing-reference findings when the relevant inventory is incomplete. A shared read-only helper supplies the same surviving traversal to bundle export and source-alias protection. The helper does not rewrite the supplied project.

A malformed traversal causes native rescue export with canonical `NativeJson.Save` project bytes, integrity findings, omission reasons, and a manifest. Convenience exports and images are omitted. The manifest reports unknown counts as null for incomplete capture, region, or line inventories and marks traversal completeness false. Valid sibling rows remain visible. This preserves the canonical native representation after forensic loading, including explicit nulls. Arbitrary whitespace or property formatting from an earlier serialized input is outside that preservation claim.

Ten generated baseline shapes threw during audit, covering null inventories and null entries at each traversal level. The candidate audits and rescues all ten, replacing a preexisting destination only with a complete staged ZIP. Separate controls retain valid sibling duplicate findings, refuse a destination that aliases a known source capture despite malformed siblings, preserve the source bytes, and leave no staged file. Existing healthy and earlier native rescue controls are included in the focused suite.

All 75 focused tests passed. Evidence is retained under `.artifacts/native-traversal-rescue-2026-11-10/`.
