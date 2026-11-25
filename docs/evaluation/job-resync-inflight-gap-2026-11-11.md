# JOB-01 trailing authoritative refresh

The Jobs panel keeps one selected-job HTTP request in flight. Resync markers arriving during that request now set one trailing demand. The superseded response cannot publish its row. When the request ends, one fresh authoritative read follows if the original watch and credential remain current. A watch or credential change, manual or terminal refresh, and current authorization refusal cancel queued demand. SSE payloads remain advisory.

The focused test-only ChromeHeadless baseline reproduced the gap. After a burst, the panel published the older Pending snapshot, issued only one request, and failed to display Running. One test failed and 12 passed. The first sandboxed command exited 134 before executing tests and is retained separately. The same focused ChromeHeadless command passed all 13 tests after the web-only change. The regression also checks that a 20-marker burst produces a single follow-up and that watch replacement, credential rotation, terminal refresh and authorization refusal suppress superseded work.

Artifacts are under `.artifacts/experiments/job-resync-inflight-gap-2026-11-11/`. The root owns the subsequent full web gate. No backend code changed.

The full frontend gate passed **897** ChromeHeadless tests. The
production build completed with a 494.63 kB initial bundle. Receipts:
`.artifacts/engineering-web-2026-11-11-job-resync/`.
