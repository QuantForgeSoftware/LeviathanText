# Manual request authority after local preparation

The shared manual entry point now checks the originally captured workspace intent and mounted line generation after preparing the journal marker. If either changed before dispatch, the editor clears only the still-unsent mounted marker for that operation. It preserves the original form and any append-only recovery bytes. A journal mismatch still activates the existing journal fence.

Two generated controls invalidate access inside local preparation and make the storage write fail. The baseline called the annotation or retraction API facade and retained a mounted unknown workflow in both cases. The scoped production transport already suppresses requests with invalidated intent, so the controls show incorrect mounted evidence and facade calls. The fix produces zero facade calls and no pending marker while preserving the original annotation form and exact storage inventory. These controls cover first dispatch only.

The focused Angular suite recorded two failures and 39 passes before the fix, then 41 passes. Logs are retained under `.artifacts/experiments/manual-first-dispatch-authority-2026-11-11/`. The tests used local recording doubles and headless Karma.
