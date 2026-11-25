# L1 save and review correction authority after preparation

An L1 save and a review correction now dispatch with the workspace intent captured before the journal preparation. Immediately before dispatch, the editor checks that intent, the mounted line generation, and the existing journal witness. If a boundary invalidates preparation, it clears only that definitely-unsent mounted write marker. The original text, parent and undo stay mounted, and any recovery bytes already appended stay available. The handler makes no automatic retry or corrective journal write.

Two generated controls change the active generation during preparation and fail that storage write. In each baseline case the original intent was invalid, a fresh intent was valid, and the old text and parent reached the recording save or review facade. Both cases failed before the change. Afterward, both produced zero mutation calls, no pending or unknown mounted marker, and exact prior text, parent, undo and storage bytes. This is generated same-owner generation evidence. It does not establish that a production cross-account switch or real request occurred.

The focused manual and recovery Angular suites recorded two failures and 73 passes before the fix, then 75 passes. Logs are retained under `.artifacts/experiments/diplomatic-dispatch-authority-2026-11-11/`. Tests used local recording doubles in headless Karma.
