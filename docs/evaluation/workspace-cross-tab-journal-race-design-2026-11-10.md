# Cross-tab journal race design review

A healthy mounted editor should enter a sticky write fence as soon as it observes a change to its owned recovery journal. A unique newer tip from another tab is sufficient to fence. The event grants no authority to select, load, merge, clear, append to or replay the other tab's history. Keep the mounted text, base, undo, unsubmitted form fields, dirty flags, and any already-submitted request evidence.

Use a listener tied to the current mounted workspace generation and the actual local storage object. Match the exact encoded scope prefix from the draft store. An event from that storage area with a null key indicates a clear and fences the owned scope conservatively. Unrelated scoped keys, ownerless keys and other storage areas do not affect it. Process a relevant event synchronously once delivered. Ignore the event's old and new values. Dispose the listener with its mount and validate the current owner, project, surface, line, layer and mount generation before it can affect the editor.

Once an event or divergent read is observed, hold the fence even if later storage equals the original bytes. A temporary removal and restoration is still an observed boundary. Fresh authorization and line refresh are separate checks and do not clear the fence. A different mount generation must establish its own journal observation and cannot revive an older callback. A matching event delivered after remount cannot prove when the underlying change occurred, so fence conservatively when it matches the current scope.

Storage events are asynchronous across tabs and do not fire in the writing document. At a real mutation entry and immediately before HTTP subscription, compare a bounded read-only observation of the current scope against the mount's admitted observation. An exact witness should cover all scoped keys and raw bytes, not only the current tip. A changed ancestor can preserve the same tip. Reuse the draft store's stable scan and bounds. A verified own append advances the admitted witness only after it is observed as the exact expected append. Never advance it merely because the latest tip is unique. Keep this work out of template predicates. Missing, ambiguous, unavailable or invalid observations cannot authorize dispatch when they contradict the admitted history.

Separate permission to start a mutation from permission to continue one that already owns the pending slot. Recheck the journal fence and captured workspace generation at every asynchronous dispatch boundary, including the L2 expansion acknowledgement followed by annotation-link submission. If the fence trips after an HTTP request was already sent, preserve that request and any valid acknowledgement as evidence for the same captured operation. Do not treat cancellation or a dropped callback as proof of rollback. Block follow-up requests, reconciliation that clears mounted forms, and recovery appends from callbacks under the stale witness. The recovery download can remain a separately authorized read-only action.

| Generated control | Required observation |
| --- | --- |
| Same-scope sibling or unique child arrives on a mounted healthy editor | The event immediately fences all writes. Text, annotation and orientation forms remain unchanged. No tip is adopted and storage bytes remain untouched. |
| Same-scope change is visible before its event is delivered | A direct mutation handler invocation refuses on synchronous recheck. Disabling a button alone is insufficient. |
| An ancestor changes while the exact tip stays the same | The complete witness detects divergence before dispatch. |
| Relevant event, then exact storage restoration | The fence remains latched. Fresh read, reauthorization and same-scope ABA do not restore the old write authority. |
| Other scope, other storage area, ownerless key, local clear | Unrelated changes preserve the active editor. A clear from the bound local area fences its current owned scope. |
| Exact own append and otherwise unchanged journal | The editor advances its witness and retains normal editing. A raced append or failed verification preserves mounted work and prevents dispatch. |
| Owner, project or line A→B→A and late callback | Old mount tokens cannot clear a new fence, update its forms or start a request. A delayed matching storage event is handled conservatively. |
| Fence lands after first expansion request, before its acknowledgement | The returned L2 identity can be retained for that packet, while the annotation link remains unsent. |
| Fence lands during an already dispatched write | Preserve unresolved or acknowledged evidence without retry, auto-follow-up, journal overwrite or form loss. |
| Component destruction | Remove the listener and invalidate queued callbacks. |

This design fences changes the editor observes. An unseen A→B→A storage transition can leave an equal witness, and another tab can write between the last read and HTTP dispatch. The storage event and bounded scan cannot supply atomic cross-tab exclusion, server continuity or exactly-once semantics. Those would require a separately designed coordination protocol. This review used source only.
