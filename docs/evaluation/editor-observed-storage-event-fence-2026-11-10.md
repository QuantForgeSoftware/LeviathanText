# Keep mounted evidence after an observed storage event

The editor now fences new writes when a storage event affects its exact admitted recovery scope in the same localStorage area. A clear of that area also fences the mounted scope. The editor ignores unrelated keys and sessionStorage, never reads event values, and does not adopt other records. Returning to the same bytes after an observed event does not release the fence.

Mounted text, raw forms, base and stored records stay intact. The editor cancels stale line continuations and keeps a previously dispatched write unresolved when it has no acknowledgement. It blocks new proposal writes and ignores late proposal refresh callbacks; a proposal child may still settle its own already-dispatched result. A clean editor can leave the line. When a forced navigation occurs while mounted work remains, the old editor is quarantined rather than reassigned.

Three generated DOM controls failed against the prior source and pass with the fence. They cover exact area/scope, an observed return to the earlier bytes, preserved NFD/astral submitted text after a late acknowledgement, exact local strings, and clean navigation. The full Angular suite passed 834 tests and the production build passed. [Independent source review and earlier design](workspace-cross-tab-journal-race-design-2026-11-10.md).

Storage events are asynchronous. The check neither guarantees cross-tab exclusion before an event arrives nor observes an unseen change that has already reversed. The [source-only journal witness](workspace-journal-witness-source-2026-11-10.md) is separate from this integration. No actual multi-tab browser or server acknowledgement workflow was run for this change.
