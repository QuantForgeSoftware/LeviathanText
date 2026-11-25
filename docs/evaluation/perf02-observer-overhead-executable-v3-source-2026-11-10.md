# PERF-02 observer executable source v3

The root guard now captures the monotonic timestamp immediately when its retained launcher's first poll returns an actual exit status. Later polls and whole-group absence checks preserve that first observation. Before it publishes a positive root seal, it requires terminal preparation at or before the actual launcher exit observation, and the exit observation at or before root observation. The root seal binds all three timestamps alongside the terminal digest, actual exit code, reap, and group absence.

The v2 terminal work cap and ordered visit windows remain in effect. The absolute campaign ordering uses monotonic clocks. Per-request UTC fields check within-request elapsed consistency, while the quiet lease uses the root's own UTC and monotonic interval. These are separate checks.

The 15 generated controls passed. A fake retained launcher exits at a known poll. Subsequent polls cannot replace that timestamp. A terminal claiming preparation after the observed exit is refused even when its time lies inside the campaign cap. A later-than-root, missing or nonfinite launcher exit observation also fails. The predecessor source, its independent review and reproduction remain pinned.

The packet is at `.artifacts/experiments/perf02-observer-overhead-executable-source-2026-11-10-v3/`. It uses the same observer-only invocation and quiet-lease shape as the predecessor. All registered workload counts, time and RSS ceilings, response bytes and the overhead threshold are retained. No native observer execution occurred. Root must independently review the captured source and own a live quiet window before any launch.
