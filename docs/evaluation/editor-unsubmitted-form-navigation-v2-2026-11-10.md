# Mounted form preservation: reviewed second candidate

**Root-reviewed v2b is now integrated and verified: 825 main frontend tests pass, with 473,213 initial production asset bytes below the unchanged 500,000-byte warning threshold.** The earlier second isolated candidate passed 821 tests (74 new controls over the 747-case baseline); its source/build qualification remained unintegrated at that point. Final source/test/build pins are bound in `.artifacts/experiments/editor-unsubmitted-forms-2026-11-10/candidate-freeze-v2b.json` and `integration-closure.json`; the original 808/821-case candidates, source freezes and all negative receipts remain retained.

The [first candidate report](editor-unsubmitted-form-navigation-2026-11-10.md) describes the 14 raw fields, payload-present-only acknowledgement, explicit mounted-only discard, numeric token preservation, existing mutation locks and conservative revision fence. Root review then identified two additional seams. Generated native DOM before-controls reproduce **four failures/60 passes** against that first candidate: two fresh empty-L1 discard traps and two source-observation bypasses during unsettled resume. Those results are not retroactively repaired.

## Known-empty source and local discard

A current-intent fresh line response can establish that this view has no L1 revision only when it explicitly has empty/null diplomatic text, empty L1 history and a complete readable revision inventory without L1. A valid L0-only inventory is compatible with this known absence. Missing/null inventory, unknown/malformed rows, contradictory L1 inventory or unexplained nonempty diplomatic text remain unknown.

On a positively known-empty view, explicit discard may reset provably unsent forms to defaults and permit navigation. The source revision stays null and Add remains disabled: no ancestor, server receipt or L2 expected-empty authority is invented. Fresh metadata showing no L1 never releases an uncertain first save or recovered journal lock. Controls cover both empty/null text, L0-only inventory, unknown/contradictory inventories and recovered uncertainty while the known-empty predicate is true.

## Every fresh admission observes source identity synchronously

One explicit `admitFreshPayload` method now owns every fresh payload/history assignment: initial load, normal reconciliation, unsettled manual-workflow resume and unconfirmed L1 resume. It records observed source identity changes before control can progress. No computed/effect writes were introduced. A previously observed source change remains fenced across A→B→A and a later known annotation acknowledgement, even if the current form returns to its old acknowledged baseline.

Actual resume/acknowledgement controls exercise those formerly bypassing branches. They preserve original request payloads, unknown/pending/partial locks and journal evidence. This remembers observed fresh-response transitions; it does not detect an unobserved backup rollback, manufacture server continuity or map old ranges onto a new reading.

## Narrow optional-inventory read safety

An added malformed-inventory control exposed a pre-existing `latestL0` crash on a null revision entry. The actual failing receipt is retained as `candidate-v2-tests-v2.log`; `null-revision-existing-source-proof.json` binds the byte-identical original traversal before correction. The remaining 818 cases passed in that run; it is not a clean qualification receipt.

A shared read-only helper now returns either the original readable inventory or unavailable/null. It checks only the identity/text/layer fields needed by these readers and accepts no filtered valid subset. Null/nonobject/malformed entries or missing optional inventory do not become verified empty. L0 display/copy, known-empty classification, the existing L2-shortcut gate, acknowledged L2 lookup and captured editorial-base evidence reuse this decision. Raw payloads and journals are not repaired, filtered, normalized or rewritten. Other payload fields keep their existing policy; no general payload quarantine architecture was added.

Two actual DOM controls combine a valid L0 row with a null/nonobject row: the editor renders without the old crash, displays no partial L0 result, refuses L2 shortcut dispatch, preserves unsent expansion/note fields and leaves raw inventory/journal bytes unchanged. Existing valid L0-copy, actual-parent/expected-empty L2 and unavailable-history controls remain in the full suite.

## User copy, final verification and limits

The banner now says form changes are retained in the open editor and only unsent edits may be added/applied/discarded; pending results remain unresolved. It no longer calls already submitted held fields unsubmitted or suggests retrying them. Numeric guidance uses “whole numbers in their allowed ranges.” The existing ProjectsPage blocked-navigation notice now includes unsent form edits; its control logic is unchanged.

The earlier **821/821** isolated run and production build passed without warnings. The ten integration files are five existing files (LineEditor, three focused existing specs and the one-line ProjectsPage notice) and five new helper/spec files. Before integration every main baseline source hash was checked unchanged. Root conditionally approved the final v2b correction; only its ten explicit source/test paths were copied. The integrated main suite now passes 825/825 and production build, with no warnings or diff whitespace errors. `candidate-freeze-v2b.json`, `main-integration-source-pins.json` and `integration-closure.json` bind final sources/receipts. Exact original v2 source hashes remain available through `candidate-v2-frozen/` and `preserved-v2-source-map.json`; original source/control receipts were not retroactively changed.

Forms, source fences and known-empty observations remain mounted-only and are excluded from durable recovery-history downloads. Closing/reloading the editor can lose them. No server mutation was added to discard, and no pending/unknown/partial/recovered evidence is unlocked or deleted. L1/undo, source-range mapping, authoritative receipt resolution, branch adjudication and broader payload/deployment qualification retain their existing separate gates. All verification uses generated API doubles and native headless DOM events; no actual browser walkthrough, API/provider/model, training or external data ran.

## Final strict-scan qualification and corrected numeric assumption

Root found that `Array.every` skipped sparse holes in the optional-inventory helper. The final helper uses an explicit indexed own-entry scan, refuses a hole, and returns the original full array only when every entry is readable. It performs no filtering, repair or array copy. This is a helper edge case; JSON wire arrays cannot represent sparse holes.

A separate self-review initially suspected that the original JavaScript numeric regex accepted final line separators. Actual Chrome controls and a retained Node/V8 observation show the opposite: the original no-multiline regex already rejected all four tested terminal separators. That suspicion was a cross-language regex misunderstanding, not a reproduced defect or security finding. The explicit ASCII scan is an equivalent clarity change; no numeric vulnerability/failure is claimed.

The prospective 67-control before-cohort contains exactly **one failure/66 passes**, and that failure is sparse-array admission. Its pure numeric and native Unicode-separator cases already pass before the scan change. The final added controls bring the full isolated and integrated cohorts to **825 passes** (78 additions over the original 747-case baseline). All prior 808/821 and negative records remain retained with their original denominators.
