# PERF-02 terminal output closure correction — November 10

**New isolated source only: 44 generated controls pass; no API/performance execution.** Root's independent reviewer reproduced four missing output-closure checks in the previously frozen v3 harness: an extra root file, a fifth visit directory, an altered terminal visit-result leaf and an appended valid-chain campaign stage all left the old analyzer reporting completion/observer success. Those failures and the earlier v3 freeze remain unchanged.

Original qualification: [product qualification](perf02-product-qualification-2026-11-10.md). Independent reproducers: `.artifacts/experiments/perf02-product-independent-review-2026-11-10/reproduce-output-closure.py` and `output-closure-findings.json`.

The replacement is `.artifacts/experiments/perf02-product-digest-qualification-2026-11-10-v1/harness-v4-source/`, with exact delta `source-delta-v4.diff` and source/control freeze `terminal-qualification-freeze-v4.json` beside it. The earlier `harness-v3-source/` and `qualification-freeze-v2.json` are preserved.

## Corrected contract

- `terminal_closure.py` seals the complete output tree, including every root/visit/stage file and every directory, including empty directories. Symlinks, special files, growth during hashing and prospectively bounded file/byte/directory counts refuse. The closure file itself is excluded to avoid self-reference; it becomes read-only.
- `analyze(root, externally_captured_terminal_sha256)` requires a separate exact terminal-closure hash. The analyzer cannot discover its own authority from the mutable result directory. It hashes and parses the same bounded closure buffer, checks the full tree before and after analysis, and includes the supplied hash in its report.
- Root directory entries must be exactly the four planned visits, stages, result and terminal closure. The successful root stage sequence is exactly registration, four visit-start/visit-closed pairs, cleanup and result. Each visit likewise has an exact fixed stage sequence, including every prepared/completed request.
- Each terminal visit-result payload must equal the corresponding campaign visit-closed and result payload. Completed status, no failure and exact attempted/completed request counts are checked explicitly. The existing full visit-file inventory and request/telemetry/command/cleanup checks remain.
- The controller CLI prints a terminal hash only after its closure is written and its post-publication deadline check passes. Deadline crossing during success publication leaves a retained failure marker and refuses; the closure tree no longer validates. This is generated source qualification, not proof against every OS stall.
- CLI analysis output must be outside the sealed result tree. Future shape: `analyze.py RESULT_DIRECTORY EXTERNALLY_CAPTURED_TERMINAL_SHA FRESH_EXTERNAL_REPORT_PATH`. Root must independently capture the controller's completion/hash/exit/cleanup evidence before permitting that hash to authorize analysis.

The fixed workload, observer gate, request counts, timing cadence, no-retry policy, source/runtime/fixture identities, GC policy and 1 GiB sampled-RSS abort remain unchanged.

## Controls and remaining gates

`controls/terminal-harness-controls-v3.log` contains **44 unique passing tests**, zero failures. The original 37 controls remain, followed by seven terminal/envelope controls. All four independently demonstrated mutations refuse the original external seal; independently resealed extra root/visit entries, terminal leaf corruption and appended stages still fail protocol/semantic checks. Missing/incorrect external hashes and changed closure bytes refuse. A doubled-clock deadline crossing during final publication retains refusal/failure.

The first 43-test run had one expected contract mismatch: an already failed deadline campaign had historically returned its retained failed result, whereas the new post-publication check also raised. The repair preserves the old failed-result behavior and enforces the new check on purported success. Its failed receipt remains `controls/terminal-harness-controls-v1.log`; the 43-pass intermediate and final 44-pass receipts are separate.

External owned-controller total/cleanup/child-absence qualification, actual API server-GC/configuration and exact response qualification, and fresh OFF/ON/ON/OFF observer overhead remain open. No actual controller/API/observer/performance invocation is authorized by the generated controls or terminal source freeze. Original failed index studies and the A/B runtime/method/verifier evidence are unchanged; no RSS repair or adoption is claimed.

## Root zero-duration review and prospective v5

Root's independent v4 review found that valid zero OFF latency medians would divide by zero in the observer ratio. No actual measurements had run. Fresh `harness-v5-source/` preserves v4 and reports `ratio:null`, `ratioAvailable:false`, fixed reason `zero-off-median` and `overheadGatePassed:false` whenever OFF median is zero. It retains the observations and invents neither precision, an epsilon denominator nor a successful equality claim. With a positive OFF median, the unchanged 1.10 gate applies; a measured zero ON numerator remains an available zero ratio.

Three generated full-driver cases cover zero OFF/positive ON, both zero, and positive OFF/zero ON. All **47 unique controls pass**, zero failures, in `controls/terminal-harness-controls-v5.log`. The exact prospective delta and new source/evidence freeze are `source-delta-v5.diff` and `terminal-qualification-freeze-v5.json`; v4 and all older receipts remain unchanged. This does not authorize an actual overhead visit.

The next source design is [the external ownership proposal](../tasks/perf02-external-controller-guard-proposal-2026-11-10.md). It explicitly avoids claiming that killing only the outer controller process group reaps the controller's separately created child sessions. Its supervisor/broker design, concrete transport and harmless process qualification still require review; no broker/API process was launched.
