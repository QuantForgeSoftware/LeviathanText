# Preserve mounted evidence when the journal changes during comparison

Both comparison actions check the mounted journal before changing the draft
base, undo, or text. The earlier focused run reproduced two failures: choosing
the latest text replaced the mounted Unicode draft and cleared undo; keeping
the draft as a replacement still cleared undo. Both now fence before applying
the choice when an exact raw change is visible, even before a storage event.

Fresh responses that would reconcile mounted text also check the journal.
One earlier test reproduced an ordinary late read updating the mounted text,
base and undo after an unseen-by-event raw change. A second read after a known
write acknowledgement updated the text and cleared the mounted pending
acknowledgement. Both now fence, preserve the original loaded ancestor and
exact text, and retain the known acknowledgement as acknowledged, not as an
unconfirmed or replayable write.

The same callback check covers a resumed mounted editor and L2 acknowledgement
reconciliation. Initial line loading still admits and classifies its own
stable recovery observation. This is an observed raw/event boundary; it
cannot detect a change that reverts between observations or establish
transactional browser storage. It does not alter server commit behavior.

All **865 frontend tests** and production build passed, with 480.32 kB of
initial assets. Earlier before/after receipts are under
`.artifacts/experiments/editor-comparison-witness-2026-11-11/` and
`.artifacts/experiments/editor-reconcile-witness-2026-11-11/`.
No actual two-tab or mounted browser acceptance is claimed.
