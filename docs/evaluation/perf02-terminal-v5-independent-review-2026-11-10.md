# Independent PERF-02 terminal v5 review

No blocker was found in the scoped terminal/output-closure and zero-OFF observer-ratio corrections. All **37 freeze pins match before and after review**, and the unchanged v5 source passes **47 unique generated controls** independently, zero failures. Four independent reproductions of the prior v3 findings now refuse the original external seal; all four also refuse a newly generated seal on semantic/protocol grounds. No API, controller/native child, OS qualification or performance visit was dispatched.

Reviewer evidence is in `.artifacts/experiments/perf02-terminal-independent-2026-11-10/`: `pin-check-v1.json`, `generated47.stderr`, `reproduce-four-closures-v5.py`, `independent-four-findings-v5.json` and `independent-review.json`. The author v3/v4/v5 sources, original failed observations and freezes remain unchanged. This review checks the v5 terminal packet; it does not repeat or replace the earlier compiled-pair/framework/method/verifier qualification.

## Authority and all four findings

The complete output tree includes every file and directory, including empty directories. Only the exact top-level closure file is excluded to avoid recursive self-reference. Symlinks, special files, oversized inventories/files/aggregate bytes and observed size changes refuse. The seal is exclusive, fsynced and read-only. The analyzer requires the separately supplied external SHA256 and checks the hash and parsed closure from the same bounded buffer; it verifies the complete tree before and after analysis. Analysis output must be outside the sealed tree.

The independent generated controls invoke the author's actual `Campaign` serializer with fake operations. Their results are:

| Prior defect | Original external seal | New seal on modified tree |
| --- | --- | --- |
| Extra root file | `terminal-output-tree-drift` | `campaign-root-inventory` |
| Fifth visit directory/output | `terminal-output-tree-drift` | `campaign-root-inventory` |
| Terminal visit-result changed to failed/unclosed | `terminal-output-tree-drift` | `visit-terminal-result-drift` |
| Appended correctly chained unregistered campaign stage | `terminal-output-tree-drift` | `campaign-stage-set` |

The exact root stage sequence is registration, four visit-start/visit-closed pairs, cleanup and result. Each visit has the prescribed preparation/readiness/calibration, all request-prepared/completed pairs, closure/verification/inventory and terminal result stages. Stage filenames, indices and predecessor hashes are checked. Each terminal visit payload must equal both its campaign visit-closed payload and the final result's visit entry, with completed status, no failure and exact attempted/completed counts. This closes the terminal leaf's former lack of a subsequent chained hash without relying on the chain alone.

The original observer population remains four OFF/ON/ON/OFF visits × 25 requests, five warmups per visit; product remains baseline/shared/shared/baseline × 125, 25 warmups per visit. Timing cadence, no retry, fixed resource thresholds and product nonacceptance remain unchanged. The generated final-publication deadline crossing retains a failure marker that invalidates the former tree seal. CLI completion/hash publication follows the post-publication deadline check. This is not independent observation of that CLI's eventual OS exit.

## Zero-duration review

All three full-driver generated zero-duration cases pass. A zero OFF median produces `ratio:null`, `ratioAvailable:false`, reason `zero-off-median` and `overheadGatePassed:false`, even when ON is also zero. Positive OFF/zero ON preserves an available zero ratio and the unchanged 1.10 overhead gate. Negative/nonfinite request durations are already refused. No epsilon, invented precision, dropped observation or zero-denominator equality claim is introduced.

## Required external ownership qualification

Source closure does not admit actual observer/product visits. The controller's NativeOps children use separate sessions; killing only a controller process group cannot prove those children stopped. The [external ownership proposal](../tasks/perf02-external-controller-guard-proposal-2026-11-10.md) correctly requires a supervisor to retain ownership handles for every spawned recipe, authenticated confined IPC, exact captured-source/registration execution, a total deadline through controller exit/publication, and exclusive externally retained completion evidence. Its concrete transport/process/output limits and broker implementation remain unqualified.

Before any API visit, freeze and independently review that concrete implementation, repeat all generated controller/terminal controls with the broker adapter, then prospectively register a finite harmless OS qualification using only generated Python/framework children. Required separately observed cases are normal controller/child exit; controller error while an owned child remains; ignored TERM followed by KILL/reap; zero exit after a fired watchdog remaining failed; IPC loss; output cap; and deadline crossing during terminal publication. Every case must bind exact commands/interpreter/source, original slots, prospective process/output/wall/cleanup caps, direct retained ownership handles, controller stdout/terminal hash, actual exit/reap and before/after owned-process/group absence. Missing closure or exceeded caps must retain failure and unperformed slots; no retry/rescue or universal cleanup claim follows. This review does not supply an execution-enabled registration or claim those OS cases ran.

Root must capture the successful controller's terminal hash externally together with its actual exit/reap, cleanup and whole-lifetime deadline evidence, then use that hash to authorize analysis. A mutable result directory or printed pre-exit success cannot provide its own authority. Exact actual API response/server-GC qualification, fresh observer overhead, root quiet release, native model `[]` and ≥50% reported free memory remain separate admission gates. No RSS correction, historical index repair, speedup or production adoption is established.
