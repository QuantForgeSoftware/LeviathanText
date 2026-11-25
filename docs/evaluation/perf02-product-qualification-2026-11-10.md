# PERF-02 product harness qualification — November 10

**Partial engineering qualification; no API request, observer visit or performance campaign has run.** No speedup, RSS correction, index adoption or model acceptance is claimed. The original failed index campaigns and the November 7 source packet remain unchanged.

Root authorized independent source review, finite isolated compilation/metadata qualification and runtime preservation, then separately authorized the unchanged original-service verifier/hook rebuild and finite read-only verifier controls. Root owns subsequent execution admission and the shared plan/checklists.

## Evidence location and preservation

All new material is under `.artifacts/experiments/perf02-product-digest-qualification-2026-11-10-v1/` (called `Q/` below). The original packet's 35 source/input pins verify exactly and its 24 generated controls pass afresh in `Q/controls/generated-controls.log`. No main source/output, fixture, stored project or historical receipt was changed by this track.

`Q/pair-v2/` preserves the complete 170-file API output graph: 1,182,673,008 bytes. The first snapshot attempt refused before output creation because that exceeded the original 1 GiB copy cap; `Q/snapshot-refusal.json` retains that refusal. Root approved a **prospective 1.5 GiB snapshot-only copy cap**, preserving every file. The performance RSS abort remains exactly 1 GiB. APFS clones, both paired copies, all 43 Application source files and original graph hashes close successfully. The captured runtime follows root's initial Release build/engineering gate. The separately retained initial `LocalStore.before.cs.txt` is bound explicitly; the later native-restore source repair is not represented as part of these binaries.

## Findings, repairs and actual controls

| Finding | Retained negative evidence | Isolated repair and verification |
|---|---|---|
| Metadata source proof admitted empty source directories | `Q/method-controls/empty-source.json` and `result.json`: old comparator returns success without intervention source | Require `NativeAiProposalService.cs` in equal source sets. `Q/repaired-comparator-source/Program.cs`; warning-free rebuild; six actual generated comparisons pass in `Q/repaired-method-controls/result.json`: digest-only positive; unrelated method, same-arm, empty source, missing intervention file and unrelated source negatives. Target DLLs are read as PE/metadata, never loaded/executed. |
| Pair builder imported its own Application assembly | `Q/baseline-build-results/result.json` and `1.log`: compiler exits zero with **123 CS0436 warnings**, correctly refused by the driver | Exclude the exact own-output DLL reference. Repaired project/source freeze and warning-free build are under `Q/baseline-repaired-*`; reusable builder repair is `Q/snapshot-v3-source/pair_builder.py`. A tiny generated APFS-copy adapter control verifies no self/project reference and exact copied bytes. |
| Analyzer accepted changed latency files despite unchanged sealed stages | `Q/log-drift-reproducer/finding.json`: generated ON latency changed to 1 microsecond and old analyzer still reports both completion/overhead gates true | New `Q/harness-v3-source/` seals closed observations and the complete closed visit-file inventory. Analyzer requires exact result/stage correspondence, complete stage filenames/chain, exact request closure, and unchanged/missing/extra visit files before and after analysis. Commands, verifier output, physical database files, responses and telemetry are included; stages are validated separately. No execution policy/cadence/threshold was loosened. |

The narrow earlier log-binding repair (`Q/harness-v2-source/`, 33 controls) is retained. The expanded final repair is `Q/harness-v3-source/`; its controls include source-drift and watchdog failures from the original 24 plus request/RSS/managed/API-log drift, deleted files, unexpected OFF observer output, altered result, same-size mutation during analysis, extra visit/stage files, and command/API-cleanup closure mutations. All are generated controls; they are not actual API/performance observations. The tiny copy adapter invokes only owned `/bin/cp` on generated files.

## Compiled product pair

`Q/product-method-proof/actual-baseline-shared.json` compares **3,004 methods** and finds exactly one symbolic method-body difference:

`LeviathanText.Application.NativeAiProposalService::Digest [0;1]string(string)#0`

All other method operations, symbolic metadata/signatures, locals/maxstack and exception regions match. Exact C# sources differ only by the restored private Digest body and its required cryptography import. The baseline is rebuilt from captured current Application sources against captured graph references; no old Application binary is substituted. Compiler warnings were not suppressed.

`Q/pair-qualified.json` admits only `LeviathanText.Application.dll` and `.pdb` differences across the complete graph; all other 168 file hashes match. Original captured binaries are untouched; paired/runtime utility files are set read-only. Its `runtimeReady` describes **pair compilation/identity only**, not campaign admission. Qualified build/source paths supersede the retained failed preparation via explicit manifest fields.

- Baseline Application DLL: `c374ef48a6fd4c41ef0120c09b7e1618550cf2ed3b8b9d14f9aa86a33d8a7ccd`.
- Shared-digest Application DLL: `4477f3efd980068d183a6d6e6192dfb334a5d7bbce54766fd8e22243977269c1`.
- Compiled proof: `b92af7b39d44d166d5c0bf150e26f7063cab75682c50394b01fb65ab87e44226`.
- Pair manifest: `f4aade67d481ca1688c33020f591b0a6ba75cddc4cbcbcea1c73dfa9b23cfbf5`.

## Original verifier and hook

The historical temporary verifier/hook binaries no longer exist. Retained unchanged verifier/GeneratedFixture/original service and hook v3 sources were copied and rebuilt warning-free under `Q/utility-sources/` and `Q/utility-build-*`; commands, exact source/dependency pins and closures are in `Q/utility-build-plan.json` and `Q/utility-build-results/`. The original verifier service source is byte-identical to this pair's restored private-Digest service. It performs original-service read-only replay checks; generated fixture creation is not called.

`Q/verifier-registration.json` binds **217 pins**, including source/dependencies, dotnet host, hostfxr and the installed .NET 10.0.9 framework directory. Actual calls use `dotnet exec --fx-version 10.0.9`; no version is inferred from a historical report.

Two positive F1000 calls in `Q/verifier-results/result.json` complete total measured work **including owned cleanup/watchdog join** in 0.393443125 and 0.366614208 seconds, below the separately registered 15-second envelope each (12-second work allowance plus cleanup reserve). Both verify 1,000 issued/1,000 receipts and unchanged raw input hash/version with no writes. Five generated negatives in `Q/verifier-negative-controls/result.json` refuse changed attachment checksum, missing receipt, changed source text, zero version and missing generated-admission flag; each completes in 0.114–0.285 seconds and preserves its own input plus the original. These finite normal/refusal observations do not prove every possible OS failure can be cleaned within 15 seconds.

The rebuilt hook is still the unchanged one-second v3 source. Its build does not prove current API server-GC observations or observer overhead.

## Remaining execution gates

1. Root independent review of exact final source deltas/control receipts and the immutable pair/build/method/verifier closure.
2. Qualify an external owned-controller guard, including its total dispatch/cleanup cap and child-ownership/absence evidence; source-only/generator success is not this proof.
3. Bind the actual current API server-GC/configuration, host runtime and exact authoritative response schema/bytes through separately admitted finite qualification. The captured runtimeconfig specifies server GC; actual API observations have not run.
4. Admit the unchanged finite OFF/ON/ON/OFF observer screen only after root quiet release, fresh ≥50% reported free-memory and native-model-array `[]` checks, original verifier and exact state/output preservation. Any failed registered gate retains failure and blocks the product comparison.
5. Only then admit the fixed F1000 baseline/shared/shared/baseline diagnostic with unchanged request counts, cadence, no retries, 1 GiB RSS abort and full wall-clock/cleanup budgets.

No model/provider/training calls or credential-file discovery occurred. All four fitting/corpus/locked/live flags remain zero in compile/verification children. No broad .NET test command was used in this track.
